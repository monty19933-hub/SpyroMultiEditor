#!/usr/bin/env python3
"""Spyro Multi-Editor's release identity in the release scripts, without building or publishing anything: the
product selection (tools/ReleaseProduct.sh) leaves Spyro Editor's values as they were and gives the Multi-Editor its
own; the version read from the App project; no beta channel; versions from 0.1; the changelog contract; the
generated docs up to date and naming the Multi-Editor's app and folders."""
import os
import re
import subprocess
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
PROJECT = ROOT / "src/Spyro.Editor.App/Spyro.Editor.App.csproj"
CLEAN = {k: v for k, v in os.environ.items() if not k.startswith("SPYRO_")}
SELECT = ('set -e; ROOT_DIR="$1"; source "$ROOT_DIR/tools/ReleaseProduct.sh"; PUBLIC_RELEASE_VERSION=6; BETA_RELEASE_NUMBER=6; '
          'source "$ROOT_DIR/tools/Read-ReleaseVersion.sh" "$2"; source "$ROOT_DIR/tools/ReleaseChannel.sh"; '
          'printf "%s\\n" "$RELEASE_CHANNEL" "$PUBLIC_RELEASE_NAME" "$PUBLIC_RELEASE_SLUG" "$PROJECT_VERSION" "[$PREVIOUS_PUBLIC_RELEASE_NAME]" '
          '"$RELEASE_IDENTITY_VERSION" "$PRODUCT_MAC_APP" "$PRODUCT_MAC_BUNDLE_ID" "$PRODUCT_WIN_LAUNCHER" "$PRODUCT_CHANGELOG" "${RELEASE_PUBLISH_PROPERTIES[*]}"')


def select(**env):
    return subprocess.run(["bash", "-c", SELECT, "test", str(ROOT), str(PROJECT)], env={**CLEAN, **env}, capture_output=True, text=True)


class MultiEditorRelease(unittest.TestCase):
    def test_spyro_editor_unchanged(self):
        r = select()
        self.assertEqual(r.returncode, 0, r.stderr)
        lines = r.stdout.splitlines()
        self.assertEqual(lines[2], "SpyroEditor-V" + lines[1].removeprefix("Spyro Editor "))
        self.assertTrue(lines[1].startswith("Spyro Editor ") and lines[5] == "stable:" + lines[1].removeprefix("Spyro Editor "))
        self.assertEqual(lines[6:10], ["Spyro Editor.app", "local.spyro.editor", "Launch Spyro Editor.bat", str(ROOT / "CHANGELOG.md")])
        self.assertNotIn("SpyroProduct", lines[10])

    def test_multi_editor_identity(self):
        r = select(SPYRO_PRODUCT="MultiEditor")
        self.assertEqual(r.returncode, 0, r.stderr)
        lines = r.stdout.splitlines()
        self.assertEqual(lines[:10], ["stable", "Spyro Multi-Editor 2.1.2", "SpyroMultiEditor-V2.1.2", "2.1.2", "[Spyro Multi-Editor 2.1.1]", "stable:MultiEditor:2.1.2",
                                      "Spyro Multi-Editor.app", "local.spyro.multieditor", "Launch Spyro Multi-Editor.bat",
                                      str(ROOT / "docs/multi-editor/CHANGELOG.md")])
        self.assertIn("-p:SpyroProduct=MultiEditor", lines[10])
        self.assertIn("-p:StableReleaseVersion=2.1.2", lines[10])

    def test_multi_editor_has_no_beta_channel(self):
        r = select(SPYRO_PRODUCT="MultiEditor", SPYRO_EDITOR_RELEASE_CHANNEL="beta")
        self.assertNotEqual(r.returncode, 0)
        self.assertIn("no beta channel", r.stderr)

    def test_versions(self):
        # (The previous release is 2.1.1: a version must come after it, and a patch release has three parts inside too.)
        for public, internal, ok in [("2.0", "2.0.0", False), ("2.0.1", "2.0.1", False), ("2.1", "2.1.0", False), ("2.1.1", "2.1.1", False), ("2.1.2", "2.1.2", True), ("2.1.2", "2.1.1", False), ("2.2", "2.2.0", True), ("1.0.4", "1.0.4", False), ("1.0.3", "1.0.3", False),
                                     ("1.0", "1.0.0", False), ("0.2", "0.2.0", False), ("2.0.1", "2.0.1.0", False), ("2.0.1", "2.0.0", False), ("1.0.0", "1.0.0", False),
                                     ("0.0", "0.0.0", False), ("0.1.0", "0.1.0", False), ("00.1", "0.1.0", False)]:
            with self.subTest(public=public):
                r = select(SPYRO_PRODUCT="MultiEditor", SPYRO_EDITOR_STABLE_VERSION=public, SPYRO_EDITOR_STABLE_INTERNAL_VERSION=internal)
                self.assertEqual(r.returncode == 0, ok, r.stderr)
        r = select(SPYRO_EDITOR_RELEASE_CHANNEL="stable", SPYRO_EDITOR_STABLE_VERSION="0.1", SPYRO_EDITOR_STABLE_INTERNAL_VERSION="0.1.0")
        self.assertNotEqual(r.returncode, 0, "Spyro Editor still has no 0.x")

    def test_unknown_product(self):
        self.assertNotEqual(select(SPYRO_PRODUCT="Spyro3").returncode, 0)

    def test_changelog_contract(self):
        lines = (ROOT / "docs/multi-editor/CHANGELOG.md").read_text(encoding="utf-8").splitlines()
        self.assertEqual(lines[0], "# Spyro Multi-Editor 2.1.2")
        self.assertEqual(lines[1], "")
        self.assertEqual(lines[2], "## Changes since Spyro Multi-Editor 2.1.1")
        self.assertEqual(sum(l.startswith("# Spyro Multi-Editor ") for l in lines), 1)
        self.assertEqual(sum(l.startswith("# Spyro Editor ") for l in lines), 0)
        self.assertTrue(any(l.startswith("- ") for l in lines[3:]))

    def test_release_notes_fit_github(self):
        # The packaged changelog is the GitHub release's notes, which GitHub refuses over 125,000 characters; the
        # root CHANGELOG.md's top section becomes the next release's notes.
        self.assertLessEqual(len((ROOT / "docs/multi-editor/CHANGELOG.md").read_text(encoding="utf-8")), 125000)
        root = (ROOT / "CHANGELOG.md").read_text(encoding="utf-8")
        self.assertTrue(root.startswith("# Spyro Multi-Editor "))
        top = root[:root.find("\n# ", 1)] if "\n# " in root else root
        self.assertLessEqual(len(top), 125000)
        self.assertTrue(top.split("\n")[2].startswith("## Changes since Spyro Multi-Editor "))
        # The packaged notes are the root's top section under the release's own heading.
        packaged = (ROOT / "docs/multi-editor/CHANGELOG.md").read_text(encoding="utf-8")
        self.assertEqual(packaged.split("\n", 1)[1], top.split("\n", 1)[1].rstrip("\n") + "\n")

    def test_docs_current_and_named(self):
        r = subprocess.run(["python3", str(ROOT / "tools/Make-SpyroMultiEditorDocs.py"), "--check"], env=CLEAN, capture_output=True, text=True)
        self.assertEqual(r.returncode, 0, r.stderr)
        guide = (ROOT / "docs/multi-editor/release-user-guide.md").read_text(encoding="utf-8")
        limits = (ROOT / "docs/multi-editor/known-limitations.md").read_text(encoding="utf-8")
        readme = (ROOT / ".github/README.md").read_text(encoding="utf-8")
        for text in (guide, limits, readme):
            self.assertIn("Spyro Multi-Editor 2.1.2", text)
            self.assertNotRegex(text, r"/Users/|[A-Za-z]:\\Users\\")
        self.assertIn("`2.1.2`", guide)
        self.assertIn("Copy a Spyro Editor Project In", guide)
        self.assertNotIn("**Spyro Editor.app**", guide)
        self.assertIn("SpyroMultiEditor", readme)
        self.assertIn("Copy a Spyro Editor Project In", readme)


if __name__ == "__main__":
    unittest.main()
