"""Replay only copied numeric diagnostic lines using a synthetic SSE envelope."""
import base64
import json
import re
import subprocess
import sys
from mock_sse import MockSSE, stream_events


def unique(pairs):
    if len(dict(pairs)) != len(pairs):
        raise ValueError()
    return dict(pairs)


def replay_input(lines):
    records = []
    request = None
    for raw in lines:
        line = raw.strip()
        if not line:
            break
        prefix = "[Mesh batch] "
        if len(records) >= 16 or len(line) > 4600 or not line.startswith(prefix):
            raise ValueError()
        item = json.loads(line[len(prefix):], object_pairs_hook=unique)
        if type(item) is not dict or set(item) != {"id","seq","data"}:
            raise ValueError()
        if not re.fullmatch("[0-9a-f]{32}",item["id"]):
            raise ValueError()
        request = request or item["id"]
        row = item["data"]
        if item["id"] != request or type(item["seq"]) is not int or item["seq"] != len(records):
            raise ValueError()
        # Pre-intent historical records are replayed verbatim as open geometry.
        if not records and type(row) is dict:
            row.setdefault("solid",False)
            if type(row["solid"]) is not bool:
                raise ValueError()
        keys = {"seq","v","f","last"} if records else {"seq","v","f","last","solid"}
        if not records and type(row) is dict and "surface" in row:
            if row["surface"] not in ("plain","stone","wood","grass","sand","brick","metal"):
                raise ValueError("Invalid surface")
            keys.add("surface")
        if type(row) is not dict or set(row) != keys or type(row["last"]) is not bool:
            raise ValueError()
        if type(row["seq"]) is not int or row["seq"] != len(records):
            raise ValueError()
        for field,limit in (("v",32),("f",64)):
            if type(row[field]) is not list or len(row[field]) > limit:
                raise ValueError()
            for xyz in row[field]:
                if type(xyz) is not list or len(xyz) != 3 or any(type(x) is not int for x in xyz):
                    raise ValueError()
        records.append(json.dumps(row,separators=(",",":"))+"\n")
    if not records:
        raise ValueError()
    body = b"".join(MockSSE(stream_events(records)).lines)
    return b"200|"+base64.b64encode(body)+b"\n"


if __name__ == "__main__":
    print("Offline only. Enter [Mesh batch] lines for one request, starting at seq 0. Blank line ends input.",flush=True)
    try:
        payload = replay_input(sys.stdin)
    except (ValueError, TypeError, RecursionError):
        sys.exit("Expected consecutive numeric batch diagnostics from one request.")
    subprocess.run(sys.argv[1:],input=payload,check=True)
