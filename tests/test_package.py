import importlib.util
import re
import shutil
import tempfile
import unittest
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SCRIPT = ROOT / "scripts" / "package.py"
MANIFEST = ROOT / "src" / "MetacriticScore.Plugin" / "extension.yaml"


def load_package_module():
    spec = importlib.util.spec_from_file_location("package_script", SCRIPT)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(module)
    return module


class PackageScriptTests(unittest.TestCase):
    def setUp(self):
        self.module = load_package_module()
        self.temp_dir = Path(tempfile.mkdtemp(prefix="metacritic-package-test-"))
        self.build_dir = self.temp_dir / "build"
        self.build_dir.mkdir()
        for name in (
            "MetacriticScore.Plugin.dll",
            "MetacriticScore.Core.dll",
            "icon.png",
            "Playnite.SDK.dll",
            "unrelated.dll",
        ):
            (self.build_dir / name).write_bytes(b"test-" + name.encode())
        (self.build_dir / "MetacriticScore.Plugin.pdb").write_bytes(b"pdb")
        self.manifest = self.temp_dir / "extension.yaml"
        shutil.copyfile(MANIFEST, self.manifest)
        self.output_dir = self.temp_dir / "dist"

    def tearDown(self):
        shutil.rmtree(self.temp_dir, ignore_errors=True)

    def build(self, version="20261218.230055.0.0"):
        return self.module.build_package(
            version=version,
            output_dir=self.output_dir,
            build_dir=self.build_dir,
            manifest_path=self.manifest,
        )

    def test_package_contains_only_plugin_files_with_stamped_manifest(self):
        package = self.build()

        self.assertEqual("MetacriticScore_20261218.230055.0.0.pext", package.name)
        with zipfile.ZipFile(package) as archive:
            names = set(archive.namelist())
            self.assertEqual(
                {
                    "extension.yaml",
                    "icon.png",
                    "MetacriticScore.Plugin.dll",
                    "MetacriticScore.Core.dll",
                    "MetacriticScore.Plugin.pdb",
                },
                names,
            )
            self.assertNotIn("Playnite.SDK.dll", names)
            self.assertNotIn("unrelated.dll", names)
            manifest = archive.read("extension.yaml").decode("utf-8")

        self.assertIn("Version: 20261218.230055.0.0", manifest)
        self.assertIn("Name: Metacritic Score", manifest)
        self.assertIn("Author: Simon Erhardt", manifest)
        self.assertIn("Type: MetadataProvider", manifest)
        self.assertIn("Module: MetacriticScore.Plugin.dll", manifest)

    def test_package_can_be_rebuilt_and_overwrites_previous_file(self):
        first = self.build()
        second = self.build()

        self.assertEqual(first, second)
        with zipfile.ZipFile(second) as archive:
            self.assertEqual(1, archive.namelist().count("extension.yaml"))

    def test_rejects_invalid_version(self):
        with self.assertRaises(ValueError):
            self.build(version="not-a-version")
        with self.assertRaises(ValueError):
            self.build(version="1")

    def test_requires_plugin_binary_and_icon(self):
        (self.build_dir / "MetacriticScore.Core.dll").unlink()
        with self.assertRaises(FileNotFoundError):
            self.build()

    def test_rejects_manifest_with_wrong_module(self):
        text = self.manifest.read_text(encoding="utf-8").replace(
            "Module: MetacriticScore.Plugin.dll", "Module: Wrong.dll"
        )
        self.manifest.write_text(text, encoding="utf-8")
        with self.assertRaises(ValueError):
            self.build()

    def test_repository_manifest_matches_required_metadata(self):
        text = MANIFEST.read_text(encoding="utf-8")
        self.assertIn("Id: MetacriticScore_Playnite_Plugin", text)
        self.assertIn("Name: Metacritic Score", text)
        self.assertIn("Author: Simon Erhardt", text)
        self.assertIn("Module: MetacriticScore.Plugin.dll", text)
        self.assertIn("Type: MetadataProvider", text)
        self.assertIn("Icon: icon.png", text)
        version = re.search(r"^Version:\s*(.+?)\s*$", text, flags=re.MULTILINE)
        self.assertIsNotNone(version)
        self.assertRegex(version.group(1), r"^\d+(?:\.\d+){1,3}$")
        self.assertTrue((ROOT / "assets" / "logo.png").is_file())


if __name__ == "__main__":
    unittest.main()
