"""One manual text request to the existing local polygon bridge. Offline by default."""
import argparse
import base64
import json
import re
import sys
import time
from contextlib import closing
from candidate_stream import (CANDIDATE, TOKEN_LIMIT, MAX_LINE, MAX_BATCHES, InvalidStream,
                              candidate_stream, decode, private_entry, require, text_deltas)
from mock_sse import MockSSE, fragments, stream_events
from producer import Producer


def records(deltas):
    pending = ""
    for delta in deltas:
        pending += delta
        while "\n" in pending:
            line, pending = pending.split("\n", 1)
            require(0 < len(line) <= MAX_LINE, "Blank or oversized batch")
            yield decode(line)
        require(len(pending) <= MAX_LINE, "Oversized partial batch")
    # text_deltas only ends normally after a verified completion event.
    if pending:
        yield decode(pending)


def validate(record, seq, nv, nf):
    require(type(record) is dict and set(record)=={"seq","v","f","last"}, "Wrong batch schema")
    require(type(record["seq"]) is int and record["seq"] == seq and seq < MAX_BATCHES, "Batch order")
    last = record["last"]
    require(type(last) is bool and (seq > 0 if last else seq+1 < MAX_BATCHES),
            "Need two to sixteen batches")
    points, faces = record["v"], record["f"]
    require(type(points) is list and type(faces) is list and len(points)<=32 and 1<=len(faces)<=64
            and nv+len(points)<=192 and nf+len(faces)<=384, "Geometry budget")
    for p in points:
        require(type(p) is list and len(p)==3 and all(type(x) is int and -400<=x<=400 for x in p),
                "Expected integer millimetres")
    for f in faces:
        require(type(f) is list and len(f)==3 and all(type(i) is int and 0<=i<nv+len(points) for i in f)
                and len(set(f))==3, "Bad triangle indices")
    return [[x/1000 for x in p] for p in points], faces, last


def transaction(client, reader, scene, part, started, progress):
    """Only the trusted client owns IDs, revision, command, pose, color and commit."""
    rev = scene["revision"]
    usage = {}
    deadline = started+45
    seq = nv = nf = 0
    deferred = token = first = None
    committing = False
    try:
        for record in records(text_deltas(reader, deadline, usage)):
            require(deferred is None, "Data after last batch")
            points, faces, last = validate(record, seq, nv, nf)
            require(time.perf_counter()<deadline, "Request timed out")
            if last:
                # A failed, truncated or refused stream must never commit, even if
                # the model already printed a syntactically valid last record.
                deferred = points, faces
                continue
            if seq == 0:
                start = client.begin(part, "72BFD9", [0,0,1.25,0,0,0,1,1,1],rev)
                header = start["preview"]
                token = header["requestId"]
                require(start["revision"]==rev and header["id"]==part and header["next"]==0
                        and re.fullmatch("[a-f0-9]{32}", token), "Begin acknowledgement mismatch")
            reply = client.submit(points, faces)
            seq += 1
            nv += len(points)
            nf += len(faces)
            require(reply["message"]=="accepted" and reply["revision"]==rev and reply["preview"]==
                    {"id":part,"next":seq,"requestId":token,"vertices":nv,"triangles":nf},
                    "Patch acknowledgement mismatch")
            if first is None:
                first = (time.perf_counter()-started)*1000
            progress(seq,nv,nf,first)
        require(deferred is not None and first is not None, "Missing final batch")
        require(time.perf_counter()<deadline, "Request timed out")
        points,faces = deferred
        committing = True
        result = client.submit(points, faces, final=True)
        require(result["message"]=="committed" and result["preview"] is None and
                result["revision"]==rev+1 and result["focus"]==part and
                any(obj["id"]==part and obj["vertices"]==nv+len(points)
                    and obj["triangles"]==nf+len(faces) for obj in result["objects"]),
                "Check state before retrying")
        return dict(part=part,revision=rev+1,batches=seq+1,vertices=nv+len(points),triangles=nf+len(faces),
                    first_ack_ms=round(first,2),commit_ack_ms=round((time.perf_counter()-started)*1000,2),
                    usage=usage)
    finally:
        # Never retry or assume rollback if COMMIT may have reached the receiver.
        if not committing and client.preview:
            try:
                client.cancel()
            except Exception:
                client.close()


def preflight(client, part):
    require(re.fullmatch("[a-z0-9_-]{1,32}",part), "Use a short lowercase ID")
    scene = client.state()
    objects = scene["objects"]
    require(scene["preview"] is None and len(objects)<24 and all(o["id"]!=part for o in objects),
            "Bridge busy, full or ID already used")
    require(sum(o["vertices"] for o in objects)+192<=12000 and
            sum(o["triangles"] for o in objects)+384<=16000, "Insufficient scene budget")
    return scene


def progress(seq,nv,nf,first):
    timing = f" / first preview acknowledgement {first:.1f} ms" if seq==1 else ""
    print(f"Accepted {seq} / {nv} vertices / {nf} faces{timing}",flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    parser.add_argument("port", type=int)
    parser.add_argument("--id", default="draft_1")
    parser.add_argument("--provider", choices=("mock","openai"), default="mock")
    parser.add_argument("--model", choices=[CANDIDATE])
    parser.add_argument("--allow-paid", action="store_true")
    parser.add_argument("--from-app", action="store_true", help="Collect one F8 draft from Unity")
    parser.add_argument("--use-key-file", action="store_true",
                        help="Use the private plaintext file after SEND")
    parser.add_argument("--hold", action="store_true", help="Wait for Enter before closing the app console")
    parser.add_argument("--wait",type=int,choices=range(11),default=0)
    args = parser.parse_args()
    live = args.provider=="openai"
    require(live or not args.use_key_file, "Key file requires explicit live mode")
    require(1<=args.port<=65535, "Invalid loopback port")
    require((live and args.allow_paid and args.model==CANDIDATE) or
            (not live and not args.allow_paid and args.model is None),
            "Live mode requires explicit provider, model and paid opt-in together")
    draft_revision = None
    if args.from_app:
        with closing(Producer(args.port)) as source:
            preflight(source,args.id)
            try:
                offer = source.exchange("DRAFT")
                prompt = base64.b64decode(offer["draft"],validate=True).decode("utf-8")
                draft_revision = offer["revision"]
            except Exception:
                raise InvalidStream("No shared draft. Stop local and use F8 twice") from None
            require(type(draft_revision) is int and 0<len(prompt)<=600 and
                    len(prompt.encode())<=1600 and prompt.isprintable() and prompt.strip(),
                    "Invalid app draft")
            print("Review local draft (escaped):",ascii(prompt))
    if live:
        print(f"Candidate OpenAI {CANDIDATE}. One billable request, max {TOKEN_LIMIT} output tokens.")
        print("Only the typed description and fixed instructions go to OpenAI.")
        if not args.from_app:
            prompt = input("Object description (no sensitive information): ").strip()
        require(0<len(prompt)<=600 and len(prompt.encode())<=1600 and prompt.isprintable(),
                "Use a short, printable description")
        require(input("Type SEND to approve this paid request: ")=="SEND","Cancelled before request")
        if not args.use_key_file:
            key = private_entry()
    else:
        print("OFFLINE MOCK / fixed fixture, no language understanding or provider request.")
    time.sleep(args.wait)
    with closing(Producer(args.port)) as client:
        scene = preflight(client,args.id)
        require(not args.from_app or scene["revision"] == draft_revision, "Draft revision changed")
        if live and args.use_key_file:
            from private_file import load
            key = load()
        started = time.perf_counter()
        if live:
            with candidate_stream(prompt,key) as reader:
                result = transaction(client,reader,scene,args.id,started,progress)
        else:
            reader = MockSSE(stream_events(fragments(.22)))
            result = transaction(client,reader,scene,args.id,started,progress)
    print(json.dumps(result))


def run():
    try:
        main()
    except (KeyboardInterrupt, EOFError):
        sys.exit("Stopped. Check local scene state before retrying.")
    except InvalidStream as error:
        sys.exit(f"{error}. Check scene state before retrying.")
    except TimeoutError:
        sys.exit("Bridge or provider timed out. Check scene state before retrying.")
    except ConnectionError:
        sys.exit("Bridge or provider connection lost. Check scene state before retrying.")
    except Exception:
        # Do not echo request headers, prompt, raw model output or provider errors.
        sys.exit("Bridge or provider failure. Check scene state before retrying.")


if __name__=="__main__":
    if "--hold" not in sys.argv:
        run()
    else:
        code = 0
        try:
            run()
        except SystemExit as error:
            if isinstance(error.code, str):
                print(error.code, file=sys.stderr)
                code = 1
            else:
                code = error.code
        try:
            input("Press Enter to close this window.")
        except (KeyboardInterrupt, EOFError):
            pass
        sys.exit(code)

