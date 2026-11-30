import tempfile
import unittest
from pathlib import Path
from unittest.mock import Mock

from fake_releases import Handler, versions


class ReleaseRoutesTest(unittest.TestCase):
    def test_latest_stays_on_stable_when_newer_betas_exist(self):
        with tempfile.TemporaryDirectory() as root:
            expected = ["1.5.0", "1.5.1-beta.2", "1.6.0-beta.1"]
            for version in reversed(expected):
                folder = Path(root) / version
                folder.mkdir()
                (folder / "release.json").write_bytes(version.encode())
            self.assertEqual(versions(root), expected)

            handler = Handler.__new__(Handler)
            handler.root = root
            handler.reply = Mock()

            handler.path = "/releases/latest/download/release.json"
            handler.do_GET()
            handler.reply.assert_called_once_with(200, b"1.5.0", "application/octet-stream")

            handler.reply.reset_mock()
            handler.path = "/releases/download/v1.6.0-beta.1/release.json"
            handler.do_GET()
            handler.reply.assert_called_once_with(200, b"1.6.0-beta.1", "application/octet-stream")
