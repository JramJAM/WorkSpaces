import hashlib
import unittest
from unittest.mock import patch
import release


class ReleaseTests(unittest.TestCase):
    @patch("release.api")
    def test_guard(self, api):
        for visibility in ("private", "internal", None, "public"):
            api.return_value = dict(visibility=visibility, full_name=release.REPO,
                                    default_branch="main", sha="a")
            if visibility == "public":
                release.guard("20261228", "a")
            else:
                self.assertRaises(ValueError, release.guard, "20261228", "a")
        self.assertRaises(ValueError, release.guard, "20260230", "a")
        self.assertRaises(ValueError, release.guard, "20261228", "b")

    @patch("release.gh", return_value=b'[[{"name":"20261228","tag_name":"20261228","draft":false}]]')
    def test_published_is_protected(self, gh):
        self.assertRaises(ValueError, release.existing, "20261228", "marker")

    @patch("release.gh", return_value=b"package")
    def test_pair(self, gh):
        assets = [dict(name=name, state="uploaded", url="url") for name in ("win", "linux")]
        expected = dict.fromkeys(("win", "linux"), hashlib.sha256(b"package").hexdigest())
        release.verify(dict(assets=assets), expected)
        self.assertRaises(ValueError, release.verify, dict(assets=assets[:1]), expected)
        gh.return_value = b"corrupt"
        self.assertRaises(ValueError, release.verify, dict(assets=assets), expected)
