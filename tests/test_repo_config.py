import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


class RepositoryConfigTests(unittest.TestCase):
    def test_dependabot_covers_all_dependencies_with_four_day_cooldown(self):
        text = (ROOT / ".github" / "dependabot.yml").read_text(encoding="utf-8")
        for ecosystem in ("nuget", "dotnet-sdk", "github-actions"):
            self.assertIn(f"package-ecosystem: {ecosystem}", text)
        self.assertEqual(3, text.count("default-days: 4"))
        self.assertEqual(3, text.count("cooldown:"))

    def test_global_json_pins_dotnet_sdk_for_dependabot(self):
        data = json.loads((ROOT / "global.json").read_text(encoding="utf-8"))
        self.assertRegex(data["sdk"]["version"], r"^\d+\.\d+\.\d+$")
        self.assertFalse(data["sdk"]["allowPrerelease"])

    def test_assembly_versions_stay_compatible_with_release_version_scheme(self):
        text = (ROOT / "Directory.Build.props").read_text(encoding="utf-8")
        self.assertIn("<AssemblyVersion", text)
        self.assertIn("<FileVersion", text)
        for line in text.splitlines():
            if "<AssemblyVersion" in line or "<FileVersion" in line:
                version = line.split(">")[1].split("<")[0]
                for part in version.split("."):
                    self.assertLessEqual(int(part), 65535)

    def test_release_workflow_creates_release_for_date_tags(self):
        text = (ROOT / ".github" / "workflows" / "release.yml").read_text(encoding="utf-8")
        self.assertIn('"[0-9]*.[0-9]*.[0-9]*.[0-9]*"', text)
        self.assertIn(r"^[0-9]{8}\.[0-9]{6}\.0\.0$", text)
        self.assertIn("gh release create", text)
        self.assertIn("scripts/package.py", text)
        self.assertIn("SHA256SUMS.txt", text)

    def test_ci_workflow_runs_all_test_suites(self):
        text = (ROOT / ".github" / "workflows" / "ci.yml").read_text(encoding="utf-8")
        self.assertIn("dotnet test", text)
        self.assertIn("python3 -m unittest discover", text)
        self.assertIn("tests/release-script-test.sh", text)

    def test_actions_are_pinned_to_commit_shas(self):
        for workflow in ("ci.yml", "release.yml"):
            text = (ROOT / ".github" / "workflows" / workflow).read_text(encoding="utf-8")
            for line in text.splitlines():
                if "uses: actions/" in line:
                    reference = line.split("uses:", 1)[1].strip().split()[0]
                    self.assertRegex(reference, r"^actions/[a-z-]+@[0-9a-f]{40}$", line)


if __name__ == "__main__":
    unittest.main()
