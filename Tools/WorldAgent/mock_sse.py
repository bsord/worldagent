"""Offline deterministic SSE fixture. No prompt interpretation, model or network."""
import json
import math
import time


def records():
    # Open surface with successively sampled horizontal sections, global indices.
    for i in range(8):
        vertices, faces = [], []
        for row in range(0 if i == 0 else i+1, i+2):
            for col in range(6):
                a = math.tau * col / 6 + row * .21
                r = 112 + 32*math.cos(row*.91)
                vertices.append([round(r*math.cos(a)), 50*row-200, round(r*math.sin(a))])
        for j in range(6):
            a = 6*i+j
            b = 6*i+(j+1)%6
            faces.extend([[a,a+6,b+6],[a,b+6,b]])
        yield dict(seq=i, v=vertices, f=faces, last=i==7)


def fragments(delay=0):
    for record in records():
        if delay:
            time.sleep(delay)
        line = json.dumps(record, separators=(",",":"))+"\n"
        for i in range(0,len(line),41):
            yield line[i:i+41]


def stream_events(deltas):
    yield {"type":"response.created"}
    text = ""
    common = dict(item_id="fixture", content_index=0, output_index=0)
    for delta in deltas:
        text += delta
        yield dict(common, type="response.output_text.delta", delta=delta)
    yield dict(common, type="response.output_text.done", text=text)
    yield {"type":"response.completed","response":{"status":"completed","output":[
        {"type":"message","role":"assistant","status":"completed","id":"fixture",
         "content":[{"type":"output_text","text":text}]}]}}


class MockSSE:
    """Pull the next event only when the consumer reads beyond the previous one."""
    def __init__(self, events):
        self.lines = self._lines(events)

    @staticmethod
    def _lines(events):
        for index,event in enumerate(events):
            event = dict({"sequence_number":index}, **event)
            yield b"event: "+event["type"].encode()+b"\n"
            yield b"data: "+json.dumps(event).encode()+b"\n"
            yield b"\n"

    def readline(self, limit):
        return next(self.lines,b"")[:limit]
