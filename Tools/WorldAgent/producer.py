"""Local QW1 client. Data only. No model service, shell commands or network discovery."""
import argparse
import json
import math
import re
import socket
import time
from contextlib import closing


class Producer:
    def __init__(self, port):
        self.sock = socket.create_connection(("127.0.0.1", port), timeout=6)
        self.reader = self.sock.makefile("rb")
        self.preview = None
        self.revision = None

    def close(self):
        self.reader.close()
        self.sock.close()

    def _round_trip(self, frame):
        self.sock.sendall(frame)
        return self.reader.readline(65537)

    def exchange(self, *tokens):
        line = "QW1 " + " ".join(map(str, tokens))
        if len(line) > 65535 or not line.isascii() or not line.isprintable():
            raise ValueError("Invalid local frame")
        raw = self._round_trip(line.encode("ascii") + b"\n")
        if not raw.endswith(b"\n"):
            raise ConnectionError("No complete reply. Reconnect and check state before retrying.")
        result = json.loads(raw)
        self.preview = result["preview"]
        self.revision = result["revision"]
        if not result["ok"]:
            raise ValueError(result["message"])
        return result

    def state(self):
        return self.exchange("STATE")

    def begin(self, part, color, pose, expected_revision, surface=None):
        return self.exchange("BEGIN", expected_revision, part, color, *pose, *([] if surface is None else [surface]))

    def _header(self):
        p = self.preview
        if not p:
            raise ValueError("No active transaction")
        return p["requestId"], self.revision, p["id"], p["next"]

    def cancel(self):
        return self.exchange("CANCEL", *self._header())

    def submit(self, vertices, triangles, *, final=False):
        coords = [format(x, ".8g") for v in vertices for x in v]
        indices = [i for t in triangles for i in t]
        return self.exchange("COMMIT" if final else "PATCH", *self._header(),
                             len(vertices), len(triangles), *coords, *indices)


# Two offline algorithmic demonstrations. Each next row is computed after the
# previous acknowledgement. They never interpret text.
def batches(wrapped, count=32):
    columns = 13 if wrapped else 17
    spans = columns if wrapped else columns-1

    def row(k):
        v = k / count
        for j in range(columns):
            u = j / spans
            if wrapped:
                a = math.tau*u + v*1.1
                radius = .145 + .042*math.cos(4*a - v*7)
                yield radius*math.cos(a), .45*(v-.5), radius*math.sin(a)
            else:
                yield .47*(.5-u), .38*(v-.5)+.09*math.sin(math.pi*u), .095*math.sin(9*u+5*v)

    for k in range(count):
        points = list(row(0)) if k == 0 else []
        points.extend(row(k+1))
        faces = []
        for j in range(spans):
            a, b = columns*k+j, columns*k+(j+1)%columns
            if wrapped:
                a, b = b, a
            faces.extend([(a,b,a+columns), (b,b+columns,a+columns)])
        yield points, faces, k == count-1


def demo(client, prefix="external", delay=.075):
    if not re.fullmatch("[a-z0-9_-]{1,26}", prefix):
        raise ValueError("Use 1 to 26 lowercase letters, digits, dashes or underscores.")
    result = client.state()
    ids = [prefix+"_twist", prefix+"_wave"]
    if any(o["id"] in ids for o in result["objects"]):
        raise ValueError("Existing demo ID. Use another --prefix or restart Play.")
    for wrapped, part in zip((True, False), ids):
        pose = [-.32 if wrapped else .32, 0, 1.3, 0, 0, 0, 1, 1, 1]
        result = client.begin(part, "ED9937" if wrapped else "57B9CB", pose, result["revision"])
        for points, faces, final in batches(wrapped):
            result = client.submit(points, faces, final=final)
            if not final:
                print(part, result["preview"]["next"], result["preview"]["vertices"], flush=True)
                time.sleep(delay)
            else:
                print(json.dumps(result), flush=True)
    return result


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("port", type=int)
    cli.add_argument("action", choices=["state", "demo"])
    cli.add_argument("--prefix", default="external")
    cli.add_argument("--wait", type=int, choices=range(11), default=0, help="Seconds to refocus the Game view")
    args = cli.parse_args()
    time.sleep(args.wait)
    with closing(Producer(args.port)) as client:
        if args.action == "state":
            print(json.dumps(client.state(), indent=2))
        else:
            demo(client, args.prefix)
