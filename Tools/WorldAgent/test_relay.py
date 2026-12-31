"""Offline contract tests. No environment credentials, microphone, API calls or real audio."""
import json
import unittest
import relay


class Contract(unittest.TestCase):
    def test_guard(self):
        self.assertEqual(relay.handler({}, None)["statusCode"], 403)

    def test_follow_up(self):
        def fake(path, payload, content_type):
            self.assertEqual(path, "responses")
            data = json.loads(payload)
            self.assertFalse(data["store"])
            scene = json.loads(data["input"])
            self.assertEqual(scene["focus"], "piece")
            self.assertEqual(scene["objects"][0]["pose"][2], 1.4)
            self.assertEqual(scene["prompt"], "Slide it away from my chair and shrink it")
            return {"status":"completed", "output":[{"type":"message","content":[
                {"type":"output_text","text":"shift piece 0 0 .2\nscale piece .8"}]}]}
        snapshot = {"requestId":"a"*32, "revision":3, "focus":"piece",
                    "prompt":"Slide it away from my chair and shrink it",
                    "objects":[{"id":"piece","pose":[0,0,1.4,0,0,0,1,1,1]}]}
        self.assertEqual(relay.generate(snapshot, "fixture", fake),
                         "world "+"a"*32+" 3\nshift piece 0 0 .2\nscale piece .8\ncommit")
        with self.assertRaises(RuntimeError):
            relay.generate(snapshot,"fixture",lambda *_: {"status":"incomplete"})

    def test_speech_envelope_only(self):
        def fake(path, payload, content_type):
            self.assertEqual(path, "audio/transcriptions")
            self.assertIn(b'filename="voice.wav"', payload)
            self.assertIn("multipart/form-data", content_type)
            return {"text":"fixture"}
        self.assertEqual(relay.transcribe(b"RIFF0000WAVE","fixture",fake),"fixture")
        with self.assertRaises(ValueError):
            relay.transcribe(b"invalid","fixture",fake)


if __name__ == "__main__":
    unittest.main()
