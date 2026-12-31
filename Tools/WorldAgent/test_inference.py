"""Offline protocol and failure tests. No live provider or key entry."""
from contextlib import closing, nullcontext, redirect_stdout
import io
import json
from pathlib import Path
import subprocess
import sys
import time
import unittest
from unittest.mock import patch

import infer
from candidate_stream import InvalidStream, TOKEN_LIMIT, request_body
from mock_sse import MockSSE, fragments, records, stream_events
from producer import Producer


class Stdio(Producer):
    # Same command builder and acknowledgement parser over anonymous pipes.
    def __init__(self):
        self.preview = self.revision = None

    def _round_trip(self, frame):
        host.stdin.write(frame)
        host.stdin.flush()
        return host.stdout.readline(65537)

    def close(self):
        pass


def client():
    return Producer(port) if port else Stdio()


def line(record):
    return json.dumps(record,separators=(",",":"))+"\n"


def fixture(deltas):
    return MockSSE(stream_events(deltas))


class Contract(unittest.TestCase):
    def setUp(self):
        self.tool = client()
        self.addCleanup(self.tool.close)
        self.before = self.tool.state()
        self.part = "model_"+str(self.before["revision"])

    def build(self, reader, progress=lambda *_: None):
        return infer.transaction(self.tool, reader, self.before, self.part, time.perf_counter(), progress)

    def unchanged(self):
        self.assertEqual(self.tool.state(),self.before)

    def test_surface_state(self):
        self.tool.begin(self.part,"FFFFFF",[0,0,1,0,0,0,1,1,1],self.before["revision"],surface="wood")
        self.tool.submit([(0,0,0),(.1,0,0),(0,.1,0)],[(0,1,2)])
        result=self.tool.submit([(.1,.1,0)],[(2,1,3)],final=True)
        self.assertEqual(next(o["surface"] for o in result["objects"] if o["id"]==self.part),"wood")

    def test_streaming_proof(self):
        accepted = []
        def source():
            for i,record in enumerate(records()):
                # Fail if the adapter requests another record before the previous ACK.
                self.assertEqual(accepted,list(range(1,i+1)))
                yield from line(record)
        def progress(n,nv,nf,first):
            accepted.append(n)
            self.assertEqual(self.tool.preview["next"],n)
            self.assertEqual(self.tool.revision,self.before["revision"])
            self.assertGreater(first,0)
        result = self.build(fixture(source()),progress)
        self.assertEqual(accepted,list(range(1,8)))
        self.assertEqual((result["batches"],result["vertices"],result["triangles"]),(8,54,96))
        self.assertEqual(result["revision"],self.before["revision"]+1)
        print("Single-character deltas",result,flush=True)

    def test_lines_in_one_delta_without_final_lf(self):
        response = self.build(fixture(["".join(map(line,records())).rstrip()]))
        self.assertEqual(response["batches"],8)

    def test_invalid_after_preview(self):
        first = line(next(records()))
        good = list(records())[1]
        invalid = [
            "not JSON\n", "[]\n", "\n", '{"seq":1', first,
            line(dict(good,seq=2)),line(dict(good,seq=True)),line(dict(good,last=1)),
            line(dict(good,cmd="STATE")),line(dict(good,url="unused")),line(dict(good,path="unused")),
            line(dict(good,f=[[0,2,999]])),line(dict(good,f=[[1,2,2]])),
            line(dict(good,v=[[False,0,0]])),line(dict(good,v=[[0,0,1.0]])),
            line(dict(good,v=[[401,0,0]])),line(dict(good,v=[[0,0,0]]*33)),
            line(dict(good,f=[[0,1,2]]*65)),line(good).replace('"seq":1','"seq":1,"seq":1'),
            "9"*4097, "9"*24577, line(dict(good,last=True))+first,
            line(dict(good,f=[[0,6,7]])), # winding rejected by C#
            line(dict(good,last=True,v=good["v"]+[[1,2,3]])), # unused vertex on final
        ]
        for bad in invalid:
            with self.subTest(value=bad[:25]):
                with self.assertRaises(ValueError):
                    self.build(fixture([first,bad]))
                self.unchanged()

    def test_sanitized_diagnostics_after_preview(self):
        sentinel = "UNTRUSTED_DO_NOT_PRINT"
        cases = [
            (dict(type="response.incomplete",response={"incomplete_details":{"reason":reason}}),label)
            for reason,label in [("max_output_tokens","output token limit"),
                                 ("content_filter","content filter"),(sentinel,"reason unavailable")]]
        cases.extend([
            (dict(type="error", code="rate_limit_exceeded"),"Provider stream error (rate limit)"),
            (dict(type="error", code=sentinel),"Provider stream error"),
            (dict(type="response.failed", response={"error":{"code":"server_error"}}),
             "Provider response failed (server error)"),
            (dict(type="response.failed",response={"error":{"code":sentinel}}),"Provider response failed"),
            (dict(type="response.refusal.delta"),"Provider refusal"),
            (dict(type="response.refusal.done"),"Provider refusal"),
            (dict(type="response.content_part.added",part={"type":"refusal"}),"Provider refusal"),
            (dict(type="response.reasoning_summary_text.delta"),"Unsupported reasoning event"),
            (dict(type="response.output_text.annotation.added"),"Unsupported text annotation"),
            (dict(type=sentinel),"Unsupported streaming event")])
        for event,label in cases:
            with self.subTest(label=label):
                data = list(stream_events(fragments()))[:-1]
                data.append(dict(event,message=sentinel,delta=sentinel))
                previews = []
                with self.assertRaises(InvalidStream) as caught:
                    self.build(MockSSE(data),lambda n,*_: previews.append(n))
                self.assertEqual(previews,list(range(1,8)))
                self.assertIn(label,str(caught.exception))
                self.assertNotIn(sentinel,str(caught.exception))
                self.unchanged()

    def test_partial_failure_and_final_confirmation(self):
        data = list(stream_events(fragments()))
        cases = [data[:-1],data[:-2], data[:-1]+[dict(type="response.failed")],
                 data[:-1]+[dict(type="response.incomplete")],
                 data[:-1]+[dict(type="response.refusal.delta")],
                 data[:-1]+[dict(type="response.completed",response={"status":"incomplete"})],
                 data[:-2]+[dict(data[-2],text="other"),data[-1]],
                 data[:-1]+[dict(data[-1],response={"status":"completed","output":[]})],
                 data[:-2]+[dict(data[-2],sequence_number=0)]]
        for events in cases:
            with self.assertRaises(InvalidStream):
                self.build(MockSSE(events))
            self.unchanged()
        with self.assertRaises(InvalidStream):
            self.build(fixture([line(next(records()))]))
        for raw in (b"data: {}\n", b"data: "+b"x"*65536+b"\n\n", b"data: not-json\n\n"):
            with self.assertRaises(InvalidStream):
                self.build(io.BytesIO(raw))
        self.unchanged()

    def test_interrupt_and_source_disconnect(self):
        for failure in (KeyboardInterrupt,ConnectionResetError,TimeoutError):
            def broken():
                yield line(next(records()))
                self.assertEqual(self.tool.preview["next"],1)
                raise failure()
            with self.assertRaises(failure):
                self.build(fixture(broken()))
            self.unchanged()

    def test_ack_and_stale_revision(self):
        submit = self.tool.submit
        def wrong(*args,**kwargs):
            ack = submit(*args,**kwargs)
            ack["revision"] += 1
            return ack
        with patch.object(self.tool,"submit",wrong):
            with self.assertRaises(InvalidStream):
                self.build(fixture(fragments()))
        self.unchanged()
        with self.assertRaises(ValueError):
            infer.transaction(self.tool,fixture(fragments()),dict(self.before,revision=99),
                              self.part,time.perf_counter(),lambda *_: None)
        self.unchanged()

    def test_gates_and_body_without_network(self):
        body = json.loads(request_body("untrusted text"))
        self.assertTrue(body["stream"])
        self.assertFalse(body["store"])
        self.assertEqual(body["tools"],[])
        self.assertEqual(body["max_output_tokens"],TOKEN_LIMIT)
        self.assertEqual(body["input"],"untrusted text")
        for opts in (["--provider","openai"],["--allow-paid"],["--model",infer.CANDIDATE]):
            with patch.object(sys,"argv",["infer.py","1234",*opts]), patch("builtins.input",side_effect=AssertionError):
                with self.assertRaises(InvalidStream):
                    infer.main()

    def test_app_request(self):
        if port:
            self.skipTest("App simulation uses pipes")
        import private_file
        opts = ["infer.py","1234","--id",self.part,"--from-app","--provider","openai",
                "--model",infer.CANDIDATE,"--allow-paid","--use-key-file"]
        marker = object()
        def publish():
            host.stdin.write(b"TEST_OFFER\n")
            host.stdin.flush()
        with patch.object(sys,"argv",opts), patch.object(infer,"Producer",return_value=self.tool), \
                patch.object(infer,"private_entry",side_effect=AssertionError), \
                patch.object(private_file,"load",return_value=marker) as load, \
                patch.object(infer,"candidate_stream",return_value=nullcontext(fixture(fragments()))) as send, \
                patch("builtins.input",side_effect=["NO","SEND"]), redirect_stdout(io.StringIO()):
            publish()
            with self.assertRaises(InvalidStream):
                infer.main()
            load.assert_not_called()
            send.assert_not_called()
            self.unchanged()
            publish()
            infer.main()
            load.assert_called_once_with()
            send.assert_called_once_with("Synthetic ridge",marker)
            self.assertEqual(self.tool.state()["revision"],self.before["revision"]+1)

    def test_batch_limits(self):
        valid = next(records())
        for n,nv,nf in [(15,0,0),(0,192,0),(0,0,384)]:
            with self.assertRaises(InvalidStream):
                infer.validate(dict(valid,seq=n),n,nv,nf)

    def test_lost_commit_ack_is_not_retried(self):
        submit = self.tool.submit
        def lose(*args,**kwargs):
            ack = submit(*args,**kwargs)
            if kwargs.get("final"):
                raise ConnectionError()
            return ack
        with patch.object(self.tool,"submit",lose):
            with self.assertRaises(ConnectionError):
                self.build(fixture(fragments()))
        self.assertEqual(self.tool.state()["revision"],self.before["revision"]+1)

    def test_socket_disconnect(self):
        if not port:
            self.skipTest("Socket test runs in -Loopback mode")
        def cut(*_):
            self.tool.close()
            raise ConnectionError()
        with self.assertRaises(ConnectionError):
            self.build(fixture(fragments()),cut)
        with closing(client()) as next_client:
            self.assertEqual(next_client.state(),self.before)


if __name__ == "__main__":
    mode, mono, exe = sys.argv[1:]
    with subprocess.Popen([mono,exe]+(["--stdio"] if mode=="stdio" else []),
                          stdin=subprocess.PIPE,stdout=subprocess.PIPE) as host:
        try:
            port = None
            if mode=="loopback":
                port = int(host.stdout.readline().decode("utf-8-sig").split()[1])
            with closing(client()) as tool:
                snapshot = infer.preflight(tool,"baseline")
                initial = infer.transaction(tool,fixture(fragments()),snapshot,"baseline",
                                            time.perf_counter(),lambda *_: None)
                print("First run",mode,initial,flush=True)
            suite = unittest.defaultTestLoader.loadTestsFromTestCase(Contract)
            ok = unittest.TextTestRunner(verbosity=2).run(suite).wasSuccessful()
            if ok and port:
                demo=subprocess.check_output([sys.executable,"-B",str(Path(__file__).with_name("infer.py")),
                                              str(port),"--id","cli_test"],timeout=10)
                print(demo.decode().strip())
        finally:
            host.stdin.close()
            host.wait(timeout=6)
        if not ok or host.returncode:
            sys.exit(1)

