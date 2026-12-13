"""W5A: does `verify` notice a wrong reading of the p1.1.6 rules? Six deliberate errors in tools/balance_sim/Fast.cs.

usage: python mutations.py build   -> for each mutation: edit Fast.cs, build into artifacts/cache/v116/w5a/bin_mut<k>, undo the edit
       python mutations.py report  -> read artifacts/cache/v116/w5a/out/mut<k>.log and print mismatches per mutation

Fast.cs is left exactly as it was (checked by comparing the bytes before and after). Nothing here is part of the simulator.
The verify runs themselves are started by the queue (qB.jobs.txt): verify --n 20000 per mutated build.
"""
import io
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
FAST = ROOT / "tools" / "balance_sim" / "Fast.cs"
WORK = ROOT / "artifacts" / "cache" / "v116" / "w5a"

MUTATIONS = [
    ("mut1", "diamond growth read as 4 x value and halved afterwards (2.4-a says: halve the grown part first)",
     "if (two && Q.gRead[a] > 0) { full = full * Q.gRead[a] / 100; half = half * Q.gRead[a] / 100; }",
     "if (two && Q.gRead[a] > 0) { half = (half - src.state.growth / 2) * Q.gRead[a] / 100 + src.state.growth * Q.gRead[a] / 100 / 2; full = full * Q.gRead[a] / 100; }"),
    ("mut2", "C146 bonuses of a diamond and a one-star copy added up (7-d says: the largest)",
     "(cnt2[146] > 0 ? Math.Max(P.D.p146bonus, cnt[146] > cnt2[146] ? 1 : 0) : cnt[146] > 0 ? 1 : 0)",
     "(cnt2[146] * P.D.p146bonus + (cnt[146] - cnt2[146]))"),
    ("mut3", "a one-star mimic of a diamond C53 reads the diamond table (2.5-e says: the table of its own star)",
     "double f = (pos >= 0 ? (s == 2 ? P.D : P).c53units[pos] : units) / 2.0;",
     "double f = (pos >= 0 ? (stars.Contains(2) ? P.D : P).c53units[pos] : units) / 2.0;"),
    ("mut4", "C158 without its cap (6.1)",
     "int repCounted = Math.Min(repeated, P.p158max);",
     "int repCounted = repeated;"),
    ("mut5", "only the first enchantment of a card counts (11-b says: each kind once)",
     "byte enchant = (byte)((src.HasEnchantment(ControllerRules.BaseEnchantmentId) ? 1 : 0) | (src.HasEnchantment(ControllerRules.ScoreEnchantmentId) ? 2 : 0));",
     "byte enchant = (byte)((src.enchantmentId == ControllerRules.BaseEnchantmentId ? 1 : 0) | (src.enchantmentId == ControllerRules.ScoreEnchantmentId ? 2 : 0));"),
    ("mut6", "a diamond scored as four one-star sources where it must be one: C49 halves once per one-star unit",
     "if (on[49] && c[5] == 0) X = Split(X, P.p49half, cnt[49] - cnt2[49], D.p49half, cnt2[49]);",
     "if (on[49] && c[5] == 0) X = Split(X, P.p49half, cnt[49] - cnt2[49], D.p49half, 4 * cnt2[49]);"),
]


def build():
    original = io.open(FAST, encoding="utf-8", newline="").read()
    try:
        for tag, what, old, new in MUTATIONS:
            if original.count(old) != 1:
                raise SystemExit(f"{tag}: the line to change occurs {original.count(old)} times")
            io.open(FAST, "w", encoding="utf-8", newline="").write(original.replace(old, new))
            out = WORK / ("bin_" + tag)
            r = subprocess.run(["dotnet", "build", str(ROOT / "tools" / "balance_sim" / "BalanceSim.csproj"), "-c", "Release", "-o", str(out), "-nologo", "-v", "q"], capture_output=True, text=True)
            print(tag, "build exit", r.returncode, "-", what)
            if r.returncode != 0:
                print(r.stdout[-1500:])
    finally:
        io.open(FAST, "w", encoding="utf-8", newline="").write(original)
    assert io.open(FAST, encoding="utf-8", newline="").read() == original
    print("Fast.cs restored")


def report():
    for tag, what, _, _ in MUTATIONS:
        log = WORK / "out" / (tag + ".log")
        if not log.exists():
            print(tag, "no log"); continue
        text = log.read_text(encoding="utf-8", errors="replace")
        m = re.search(r"verify: (\d+) random submissions, mismatches=(\d+)", text)
        c = re.search(r"C53 expectations: .*mismatches=(\d+)", text)
        print(f"{tag}: cases {m.group(1) if m else '?'} mismatches {m.group(2) if m else '?'}; C53 expectation mismatches {c.group(1) if c else '?'} - {what}")


if __name__ == "__main__":
    {"build": build, "report": report}[sys.argv[1]]()
