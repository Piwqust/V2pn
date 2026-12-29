"""Offline checks for packaging. Run with python tools/test_stage_cores.py."""
import hashlib
import json
import os
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch
import zipfile

from stage_cores import stage


class StageCoresTests(unittest.TestCase):
    def setUp(self):
        work = tempfile.TemporaryDirectory()
        self.addCleanup(work.cleanup)
        self.root = Path(work.name)
        self.sing = self.root / "bin/sing_box/sing-box.exe"
        self.meta = self.root / "bin/mihomo/mihomo.exe"
        for binary in (self.sing, self.meta):
            binary.parent.mkdir(parents=True)
            binary.write_bytes(b"old")
        env = patch.dict(os.environ, {"V2PN_CORE_CACHE": work.name})
        env.start()
        self.addCleanup(env.stop)
        self.pins = {}
        self.write_zip("sing-box", "box", {"box/sing-box.exe": b"sing", "box/libcronet.dll": b"library",
                                           "box/LICENSE": b"license", "box/other.exe": b"skip"})
        self.write_zip("mihomo", "meta", {"mihomo-windows-amd64-v1.exe": b"meta"})

    def write_zip(self, key, name, files):
        path = self.root / (name + ".zip")
        with zipfile.ZipFile(path, "w") as archive:
            for filename, data in files.items():
                archive.writestr(filename, data)
        self.pins[key] = {"url": "https://example.invalid/" + path.name,
                          "sha256": hashlib.sha256(path.read_bytes()).hexdigest()}

    def apply(self):
        with patch.object(Path, "read_text", return_value=json.dumps({"win-x64": self.pins})):
            stage("win-x64", self.root)

    def test_only_the_expected_files_are_staged(self):
        self.apply()
        self.assertEqual(self.sing.read_bytes(), b"sing")
        self.assertEqual(self.sing.with_name("libcronet.dll").read_bytes(), b"library")
        self.assertEqual(self.meta.read_bytes(), b"meta")
        self.assertFalse(self.sing.with_name("other.exe").exists())

    def test_bad_second_digest_rejects_both_before_writing(self):
        (self.root / "meta.zip").write_bytes(b"changed")
        with self.assertRaisesRegex(ValueError, "SHA-256"):
            self.apply()
        self.assertEqual(self.sing.read_bytes(), b"old")
        self.assertEqual(self.meta.read_bytes(), b"old")

    def test_missing_offline_asset_is_an_error(self):
        (self.root / "box.zip").unlink()
        with self.assertRaises(FileNotFoundError):
            self.apply()
        self.assertEqual(self.sing.read_bytes(), b"old")


if __name__ == "__main__":
    unittest.main()
