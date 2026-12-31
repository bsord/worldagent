"""Offline two-process integration checks. Launch only the compiled test host."""
import json
import subprocess
import sys
from pathlib import Path
from contextlib import closing
from producer import Producer, batches

POSE = [0,0,1.2,0,0,0,1,1,1]


def check(port):
    with closing(Producer(port)) as client:
        assert client.state()["objects"] == []
        # Each generator is pulled only after the last PATCH reply was read.
        for wrapped, part in [(True, "twist"), (False, "wave")]:
            base = client.revision
            client.begin(part,"9090FF",POSE,base)
            for i,(vertices,faces,final) in enumerate(batches(wrapped)):
                before = client.preview
                assert before["next"] == i
                assert before["vertices"] == (0 if i == 0 else (i+1)*(13 if wrapped else 17))
                result = client.submit(vertices,faces,final=final)
                assert result["revision"] == base+int(final)
                if not final:
                    assert result["preview"]["next"] == i+1
                    assert len(result["objects"]) == base
            assert result["focus"] == part and not result["preview"]
            print("COMMIT",json.dumps(result["objects"][-1]))
        saved = client.state()
        assert saved["revision"] == 2
        assert [(o["vertices"],o["triangles"]) for o in saved["objects"]] == [(429,832),(561,1024)]

        def start():
            client.begin("scratch","13BA9C",POSE,2)
            client.submit([(0,0,0),(0,.2,0),(.2,0,0)],[(0,1,2)])
            assert client.preview["next"] == 1

        def reject(action, reason):
            try:
                action()
            except ValueError as error:
                assert reason in str(error), error
            else:
                raise AssertionError(reason)
            assert client.state() == saved
            print("REJECT",reason,"/ committed state unchanged")

        reject(lambda: client.begin("bad","FFFFFF",POSE,1),"Stale revision")
        reject(lambda: client.begin("wave","FFFFFF",POSE,2),"Occupied ID")
        start()
        old = client._header()
        reject(lambda: client.exchange("PATCH",*old[:3],3,0,1,0,1,2),"sequence")
        start()
        reject(lambda: client.exchange("CANCEL",*old),"Wrong stream")
        start()
        reject(lambda: client.submit([], [(2,1,3)], final=True),"Face index")
        start()
        reject(lambda: client.submit([(.2,.2,0)],[(1,2,3)]),"winding")
        start()
        reject(lambda: client.submit([(0,0,0)]*257,[(0,1,2)]),"batch sizes")
        start()
        reject(lambda: client.submit([(float("nan"),0,0)],[(2,1,3)]),"Invalid number")
        start()
        reject(lambda: client.exchange("PATCH",*client._header(),0,1,1,2,0),"winding")
        start()
        assert client.cancel()["message"]=="cancelled" and client.state()==saved
        print("CANCEL / committed state unchanged")
        start()
        client.sock.sendall(b"QW1 PATCH incomplete")
    with closing(Producer(port)) as next_client:
        assert next_client.state()==saved
        next_client.begin("post_drop","111111",POSE,2)
        next_client.cancel()
        assert next_client.state()==saved
        print("DISCONNECT / partial frame dropped, new transaction available, committed state unchanged")
        next_client.sock.sendall(b"x"*65536)
        try:
            assert next_client.sock.recv(1)==b""
        except ConnectionResetError:
            pass
    with closing(Producer(port)) as final:
        assert final.state()==saved
        print("OVERSIZE / connection closed, state unchanged")
        final.begin("idle","112233",POSE,2)
        final.submit([(0,0,0),(0,.2,0),(.2,0,0)],[(0,1,2)])
        final.sock.settimeout(13)
        assert final.sock.recv(1)==b""
    with closing(Producer(port)) as final:
        assert final.state()==saved
        print("TIMEOUT / preview removed, committed state unchanged")

    # Run the exact standalone CLI users will run, in its own process.
    cli = Path(__file__).with_name("producer.py")
    output = subprocess.check_output([sys.executable, "-B", str(cli), str(port), "demo"], timeout=15)
    assert len(output.splitlines()) == 64
    with closing(Producer(port)) as client:
        state = client.state()
        assert state["revision"] == 4 and state["focus"] == "external_wave"
        assert state["objects"][:2] == saved["objects"]
        assert {o["id"] for o in state["objects"][2:]} == {"external_twist","external_wave"}
        print("CLI / two additional commits, original objects preserved")


if __name__ == "__main__":
    with subprocess.Popen(sys.argv[1:],stdin=subprocess.PIPE,stdout=subprocess.PIPE) as host:
        try:
            line=host.stdout.readline().decode("utf-8-sig").strip()
            if not line.startswith("PORT "):
                raise RuntimeError("Host failed: "+line)
            check(int(line.split()[1]))
        finally:
            host.communicate(b"stop\n",timeout=6)
        assert host.returncode == 0
    print("Separate Python producer and C# host passed.")
