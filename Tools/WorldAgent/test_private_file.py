"""Synthetic files only. Always replace the location before invoking the loader."""
from contextlib import nullcontext, redirect_stdout, redirect_stderr
import io
from pathlib import Path
import sys
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

import infer
import private_file as pf


class PrivateFile(unittest.TestCase):
    def setUp(self):
        def replace(obj, name, **kw):
            edit = patch.object(obj, name, **kw)
            self.addCleanup(edit.stop)
            return edit.start()
        temp = TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.path = Path(temp.name) / "synthetic.txt"
        self.location = replace(pf, "location",return_value=self.path)
        self.manual = replace(infer, "private_entry",return_value=object())
        self.bridge = replace(infer, "Producer").return_value
        self.provider = replace(infer, "candidate_stream",return_value=nullcontext(None))
        self.output = io.StringIO()
        for context in (redirect_stdout,redirect_stderr):
            capture = context(self.output)
            capture.__enter__()
            self.addCleanup(capture.__exit__,None,None,None)
        self.args = ["infer.py","1234","--provider","openai","--model",infer.CANDIDATE,"--allow-paid"]

    def test_single_line(self):
        for raw in (b"synthetic",b"synthetic\n",b"\xef\xbb\xbfsynthetic\r\n",b"x"*512):
            self.path.write_bytes(raw)
            self.assertEqual(pf.load(),"x"*512 if len(raw)==512 else "synthetic")
            self.assertEqual(self.path.read_bytes(),raw)
        self.assertEqual(self.output.getvalue(),"")

    def test_missing_invalid(self):
        with self.assertRaises(pf.InvalidStream):
            pf.load()
        self.assertFalse(self.path.exists())
        for data in (b"",b"synthetic\nsecond",b"synthetic\n\n",b"synthetic ",b"synthetic\x00",
                     b"\xff",b"x"*513,b"x"*10000):
            self.path.write_bytes(data)
            with self.assertRaises(pf.InvalidStream) as caught:
                pf.load()
            self.assertNotIn("synthetic",str(caught.exception))
            self.assertEqual(self.path.read_bytes(),data)
        self.assertEqual(self.output.getvalue(),"")

    def test_link_checks(self):
        for count,attrib in ((2,0),(1,pf.stat.FILE_ATTRIBUTE_REPARSE_POINT)):
            with patch.object(pf,"location") as location:
                info = location.return_value.lstat.return_value
                info.st_mode, info.st_nlink, info.st_file_attributes = 0o100600,count,attrib
                location.return_value.parent.lstat.return_value.st_file_attributes = 0
                with self.assertRaises(pf.InvalidStream):
                    pf.load()
                location.return_value.open.assert_not_called()

    def test_no_implicit_load(self):
        for args in (["infer.py","1234"],self.args[:-1]):
            with patch.object(sys,"argv",args+["--use-key-file"]), self.assertRaises(pf.InvalidStream):
                infer.main()
        with patch.object(sys,"argv",self.args+["--use-key-file"]), patch("builtins.input",side_effect=["draft","no"]), self.assertRaises(pf.InvalidStream):
            infer.main()
        self.location.assert_not_called()
        self.bridge.state.assert_not_called()
        self.provider.assert_not_called()
        self.manual.assert_not_called()

    def test_manual_and_preflight(self):
        with patch("builtins.input",side_effect=["draft","SEND"]*2), patch.object(infer,"preflight") as check, patch.object(infer,"transaction",return_value={}):
            with patch.object(sys,"argv",self.args):
                infer.main()
            self.manual.assert_called_once_with()
            self.provider.assert_called_once_with("draft",self.manual.return_value)
            check.side_effect = pf.InvalidStream("busy")
            with patch.object(sys,"argv",self.args+["--use-key-file"]), self.assertRaises(pf.InvalidStream):
                infer.main()
            self.location.assert_not_called()
            self.provider.assert_called_once()

    def test_cli_and_app_file(self):
        self.path.write_bytes(b"synthetic\r\n")
        self.bridge.exchange.return_value = dict(draft="ZHJhZnQ=",revision=1)
        self.bridge.state.return_value = dict(preview=None,objects=[],revision=1)
        for flags,answers in [([],["draft","SEND"]),(["--from-app","--hold"],["SEND"])]:
            with patch.object(sys,"argv",self.args+["--use-key-file"]+flags), patch("builtins.input",side_effect=answers), patch.object(infer,"transaction",return_value={}):
                infer.main()
            self.provider.assert_called_once_with("draft","synthetic")
            self.provider.reset_mock()
        self.manual.assert_not_called()
        self.assertEqual(self.location.call_count,2)
        self.assertNotIn("synthetic",self.output.getvalue())

    def test_invalid_file_no_fallback(self):
        self.path.write_bytes(b"synthetic\nsecond")
        with patch.object(sys,"argv",self.args+["--use-key-file"]), patch("builtins.input",side_effect=["draft","SEND"]), patch.object(infer,"preflight"), self.assertRaises(SystemExit) as caught:
            infer.run()
        self.assertNotIn("synthetic",str(caught.exception)+self.output.getvalue())
        self.provider.assert_not_called()
        self.manual.assert_not_called()


if __name__ == "__main__":
    unittest.main()
