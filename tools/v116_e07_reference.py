"""Reference of the v1.1.6 acceptance E07 control replay (docs/specs/v116/RULES_DELTA.md 13.1, A30).

The p1.1.5 side of E07: the two 24-stage traces the p1.1.5 release replayed from its unpacked build are replayed by the
p1.1.5 release code (RELEASE_COMMIT) on its own configuration, and the canonical state after every command is reduced to
a SHA-256 by DicePrototype/Assets/Game/Tests/EditMode/Session/E07ControlReplay.cs - the same file the game's test uses
on the current code under the control configuration. The reference also carries the p1.1.5 values the control takes
back (the unique list, the C151 values, the five target lists), read from the release commit's P0Config.json.

    python tools/v116_e07_reference.py write   # build against the release commit, replay, write the reference
    python tools/v116_e07_reference.py check   # the same, then fail if the file on disk differs

Needs git (on PATH) and the .NET SDK (dotnet). The release code is taken with `git archive` into a temporary folder
outside the repository and built there; nothing of the working tree's rules code is compiled.
"""
import hashlib
import io
import json
import os
import shutil
import subprocess
import sys
import tarfile
import tempfile
from pathlib import Path

sys.dont_write_bytecode = True

ROOT = Path(__file__).resolve().parents[1]
RELEASE_COMMIT = "ad76e25c7"  # p1.1.5-rc.1 (docs/STATE.md)
OUT = ROOT / "DicePrototype" / "Assets" / "Game" / "Data" / "E07ControlReplayV116.json"
CANONICALISER = "DicePrototype/Assets/Game/Tests/EditMode/Session/E07ControlReplay.cs"
CONFIG = "DicePrototype/Assets/Game/Data/P0Config.json"
TRACES = [("evidence/v115/balance/trace_p115_D1_5000.json", "D1"), ("evidence/v115/balance/trace_p115_D3_5000.json", "D3")]
SCHEMA = "v116-e07-control-1"

PROGRAM = r"""
using System;
using System.IO;
using System.Text;
using System.Text.Json;
using DiceCraft.Core;
using DiceCraft.Tests;

public static class Program
{
    // args: config, output, trace...
    public static int Main(string[] args)
    {
        var cfg = JsonSerializer.Deserialize<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(args[0])), new JsonSerializerOptions { IncludeFields = true });
        var o = new StringBuilder();
        for (int i = 2; i < args.Length; i++)
        {
            var session = new GameSession(cfg, new MemorySaveStore());
            var steps = E07ControlReplay.Run(session, File.ReadAllText(args[i]));
            var st = session.State;
            o.Append("TRACE\t").Append(steps.Count).Append('\t').Append(st.phase).Append('\t').Append(st.stage.stageId).Append('\t').Append(st.difficultyId).Append('\n');
            foreach (var s in steps) o.Append(s.index).Append('\t').Append(s.kind).Append('\t').Append(s.outcome.Replace('\t', ' ').Replace('\n', ' ')).Append('\t').Append(s.hash).Append('\n');
        }
        File.WriteAllText(args[1], o.ToString(), new UTF8Encoding(false));
        return 0;
    }
}
"""

PROJECT = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems><Nullable>disable</Nullable><ImplicitUsings>disable</ImplicitUsings><AssemblyName>E07Reference</AssemblyName></PropertyGroup>
  <ItemGroup>
    <Compile Include="release/DicePrototype/Assets/Game/Core/Rules/*.cs" />
    <Compile Include="release/DicePrototype/Assets/Game/Core/Session/*.cs" />
    <Compile Include="E07ControlReplay.cs" />
    <Compile Include="Program.cs" />
  </ItemGroup>
</Project>
"""


def git(*args, binary=False):
    exe = shutil.which("git")
    if exe is None:
        raise SystemExit("git is not on PATH")
    out = subprocess.run([exe, "-C", str(ROOT), "-c", "maintenance.auto=false", "-c", "gc.auto=0", *args], check=True, capture_output=True)
    return out.stdout if binary else out.stdout.decode("utf-8").strip()


def text_hash(text):
    """The same as E07ControlReplay.FileHash: SHA-256 of the UTF-8 text with every CRLF read as LF."""
    return hashlib.sha256(text.replace("\r\n", "\n").encode("utf-8")).hexdigest()


def read_text(rel):
    return (ROOT / rel).read_bytes().decode("utf-8-sig")


def replay(commit):
    """Builds E07ControlReplay.cs against the release code in a temporary folder and replays the traces there."""
    work = Path(tempfile.mkdtemp(prefix="e07ref-"))
    try:
        tar = git("archive", "--format=tar", commit, "DicePrototype/Assets/Game/Core/Rules", "DicePrototype/Assets/Game/Core/Session", CONFIG, binary=True)
        with tarfile.open(fileobj=io.BytesIO(tar)) as t:
            t.extractall(work / "release", filter="data")
        shutil.copyfile(ROOT / CANONICALISER, work / "E07ControlReplay.cs")
        (work / "Program.cs").write_text(PROGRAM, encoding="utf-8")
        (work / "E07Reference.csproj").write_text(PROJECT, encoding="utf-8")
        env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1", DOTNET_NOLOGO="1")
        build = subprocess.run(["dotnet", "build", str(work / "E07Reference.csproj"), "-c", "Release", "-o", str(work / "bin"), "-v", "q", "-nologo"], env=env, capture_output=True, text=True)
        if build.returncode != 0:
            raise SystemExit("build failed:\n" + build.stdout[-4000:] + build.stderr[-2000:])
        traces = [str(ROOT / rel) for rel, _ in TRACES]
        run = subprocess.run(["dotnet", str(work / "bin" / "E07Reference.dll"), str(work / "release" / CONFIG), str(work / "out.txt"), *traces], env=env, capture_output=True, text=True)
        if run.returncode != 0:
            raise SystemExit("replay failed:\n" + run.stdout[-4000:] + run.stderr[-4000:])
        lines = (work / "out.txt").read_text(encoding="utf-8").splitlines()
    finally:
        shutil.rmtree(work, ignore_errors=True)
    results, current = [], None
    for line in lines:
        cells = line.split("\t")
        if cells[0] == "TRACE":
            current = {"stepCount": int(cells[1]), "finalPhase": cells[2], "finalStageId": cells[3], "difficultyId": cells[4], "steps": []}
            results.append(current)
        else:
            current["steps"].append({"kind": cells[1], "outcome": cells[2], "hash": cells[3]})
            if int(cells[0]) != len(current["steps"]):
                raise SystemExit("step numbers out of order")
    return results


def build():
    commit = git("rev-parse", "--verify", RELEASE_COMMIT + "^{commit}")
    config_text = git("show", commit + ":" + CONFIG, binary=True).decode("utf-8-sig")
    config = json.loads(config_text)
    if config.get("configVersion") != "p1.1.5":
        raise SystemExit("the release commit's configuration is not p1.1.5")
    c151 = next(c for c in config["controllers"] if c["id"] == "C151")["parameters"]
    control = {
        "uniqueControllerIds": config["shop"]["uniqueControllerIds"],
        "C151": {k: c151[k] for k in ("additivePerEmptyOrdinarySlot100", "multiplierPerEmptyOrdinarySlot100")},
        "normalTargets": {d["id"]: d["normalTargets"] for d in config["difficulties"]},
    }
    replays = replay(commit)
    traces = []
    for (rel, difficulty), result in zip(TRACES, replays):
        if result["difficultyId"] != difficulty or result["stepCount"] != len(result["steps"]):
            raise SystemExit("unexpected replay of " + rel)
        if any(s["outcome"] != "ok" for s in result["steps"]):
            raise SystemExit("the release code refused a command of " + rel)
        traces.append({"file": rel, "sha256": text_hash(read_text(rel)), **result})
    return {
        "schema": SCHEMA,
        "rule": "docs/specs/v116/RULES_DELTA.md 13.1 A30 (acceptance E07, approved 2026-12-15)",
        "source": {
            "commit": commit,
            "config": CONFIG,
            "configSha256": text_hash(config_text),
            "canonicaliser": CANONICALISER,
            "canonicaliserSha256": text_hash(read_text(CANONICALISER)),
            "tool": "tools/v116_e07_reference.py",
        },
        "control": control,
        "traces": traces,
    }


def render(data):
    """JSON with one step per line, so a change shows as a short diff."""
    head = {k: v for k, v in data.items() if k != "traces"}
    text = json.dumps(head, ensure_ascii=False, indent=1)[:-2] + ',\n "traces": [\n'
    blocks = []
    for t in data["traces"]:
        meta = {k: v for k, v in t.items() if k != "steps"}
        steps = ",\n".join("   " + json.dumps(s, ensure_ascii=False, separators=(",", ":")) for s in t["steps"])
        blocks.append("  " + json.dumps(meta, ensure_ascii=False, separators=(",", ":"))[:-1] + ',"steps":[\n' + steps + "\n  ]}")
    return text + ",\n".join(blocks) + "\n ]\n}\n"


def main(argv):
    if len(argv) != 2 or argv[1] not in ("write", "check"):
        print(__doc__)
        return 2
    text = render(build())
    json.loads(text)
    if argv[1] == "write":
        OUT.write_text(text, encoding="utf-8", newline="\n")
        print("wrote", OUT.relative_to(ROOT), "-", ", ".join("%s %d steps" % (Path(r).name, len(t["steps"])) for (r, _), t in zip(TRACES, json.loads(text)["traces"])))
        return 0
    on_disk = OUT.read_text(encoding="utf-8") if OUT.exists() else ""
    if on_disk != text:
        print("E07 reference differs from a fresh build:", OUT.relative_to(ROOT))
        return 1
    print("E07 reference matches a fresh build")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
