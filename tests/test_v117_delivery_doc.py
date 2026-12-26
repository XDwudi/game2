"""Every command of docs/specs/v117/DELIVERY.md exists and takes the parameters the document gives it."""
import functools
import os
import re
import subprocess
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DOC = "docs/specs/v117/DELIVERY.md"
# These two have no parser of their own: what they accept is read from their source.
WITHOUT_HELP = {"tools/v117_golden.py": {"verify", "write", "check", "coverage"}}


@functools.lru_cache(maxsize=None)
def help_text(script, *command):
    done = subprocess.run([sys.executable, script, *command, "--help"], cwd=ROOT, capture_output=True, text=True, encoding="utf-8",
                          env={**os.environ, "PYTHONIOENCODING": "utf-8"})
    if done.returncode:
        raise AssertionError(f"{script} {' '.join(command)}: {done.stderr}")
    return done.stdout


def refuse_unknown(script, words):
    """What is wrong with the words after the script, "" when the script takes them."""
    if script in WITHOUT_HELP:
        return "" if words and set(words) <= WITHOUT_HELP[script] else f"unknown mode {words}"
    top = help_text(script)
    commands = re.search(r"\{([a-z,-]+)\} \.\.\.", top)
    command = ()
    if commands:
        if not words or words[0] not in commands[1].split(","):
            return f"unknown command {words[:1]}"
        command, words = (words[0],), words[1:]
    usage = help_text(script, *command)
    known = set(re.findall(r"(?<![\w-])--[a-z][\w-]*", usage))
    for word in words:
        if word.startswith("--") and word not in known:
            return f"unknown option {word}"
    required = re.sub(r"\[[^\[\]]*(?:\[[^\[\]]*\][^\[\]]*)*\]", "", usage.split("\n\n")[0].partition(":")[2])
    if "|" not in required:
        for option in re.findall(r"(?<![\w-])--[a-z][\w-]*", required):
            if option not in words:
                return f"missing {option}"
    return ""


class DeliveryDocumentTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.doc = (ROOT / DOC).read_text("utf-8")
        cls.blocks = re.findall(r"```powershell\n(.*?)```", cls.doc, re.S)
        cls.code = "\n".join(cls.blocks) + "\n" + "\n".join(re.findall(r"`([^`\n]+)`", re.sub(r"```.*?```", "", cls.doc, flags=re.S)))

    def test_every_python_tool_takes_the_parameters_given(self):
        lines = re.findall(r"^\s*python (tools/\S+\.py)(.*)$", self.code, re.M)
        self.assertGreaterEqual(len(lines), 20)
        for script, rest in lines:
            with self.subTest(command=script + rest):
                self.assertTrue((ROOT / script).is_file())
                self.assertEqual("", refuse_unknown(script, rest.split()))
        named = {script for script, _ in lines}
        for tool in ("v117_config", "v117_golden", "v117_player_texts", "v117_record_traces", "v117_delivery", "v114_resolution",
                     "package_v117", "replay_v117", "publish_v117_release"):
            self.assertIn(f"tools/{tool}.py", named)

    def test_the_check_finds_a_wrong_command(self):
        for script, words, message in (("tools/v117_delivery.py", ["freeze"], "unknown command"), ("tools/v117_delivery.py", ["gate", "--edit", "x"], "missing --play-1080"),
                                       ("tools/package_v117.py", ["--platform", "windows", "--report", "x"], "unknown option --report"),
                                       ("tools/v117_golden.py", ["build"], "unknown mode")):
            self.assertIn(message, refuse_unknown(script, words))

    def test_unity_entry_points_scripts_and_paths_exist(self):
        methods = set(re.findall(r"-executeMethod (DiceCraft\.[\w.]+)", self.code))
        self.assertEqual({"DiceCraft.Editor.V072BatchTests.Discover", "DiceCraft.Editor.V072BatchTests.RunEditMode", "DiceCraft.Editor.PrototypeBuild.BuildActiveProfile"}, methods)
        for name in methods:
            owner, method = name.split(".")[-2:]
            source = (ROOT / f"DicePrototype/Assets/Game/Editor/{owner}.cs").read_text("utf-8-sig")
            self.assertRegex(source, rf"public static void {method}\(\)")
        for profile in re.findall(r"-activeBuildProfile (\S+)", self.code):
            self.assertTrue((ROOT / "DicePrototype" / profile).is_file(), profile)
        script = (ROOT / "tools/unity_windowed_tests.ps1").read_text("utf-8-sig")
        for line in re.findall(r"powershell -File tools/unity_windowed_tests\.ps1 (.*)", self.code):
            for option in re.findall(r"(?<!\S)-(\w+)", line):
                self.assertIn(f"${option}", script)
        self.assertTrue((ROOT / "evidence/v06/review/PdbAudit/PdbAudit.csproj").is_file())
        for target in re.findall(r"\]\(([^)#]+)\)", self.doc):
            self.assertTrue((ROOT / DOC).parent.joinpath(target).is_file(), target)

    def test_the_names_the_document_promises_are_those_of_the_tools(self):
        from tools import package_v117 as pack
        from tools import publish_v117_release as publish
        for name in (pack.GATE, "Releases/p1.1.7/DicePrototype-p1.1.7-win-x64.zip", "Releases/p1.1.7/DicePrototype-p1.1.7-macos-universal.zip",
                     publish.REPLAYS, publish.REVIEW, publish.APPROVALS, publish.NOTES, publish.TAG, publish.BRANCH, pack.PACKAGES, pack.README):
            self.assertIn(name, self.doc)
        self.assertEqual({"win-x64", "macos-universal"}, {row[-1] for row in pack.TARGET.values()})


if __name__ == "__main__":
    unittest.main()
