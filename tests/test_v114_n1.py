import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
GENERATOR = ROOT / "tools/v114_config.py"
RELEASED_SHA = "3f7b0721ada18dba6c63cb9293f090f27f5d94dba073cbfacfc37fe17bd70bf7"


class V114SpecialDiceTextTests(unittest.TestCase):
    def test_sample_and_full_cli_preserve_rank_text_and_detect_an_old_candidate(self):
        def run(script, *args, success=True):
            result = subprocess.run([sys.executable, str(script), *map(str, args)], cwd=ROOT,
                                    capture_output=True, text=True)
            self.assertEqual(result.returncode, 0 if success else 1, result.stdout + result.stderr)

        def loot(config):
            return next(entry for entry in config["lootKinds"] if entry["id"] == "L5")

        with tempfile.TemporaryDirectory() as directory:
            out = Path(directory)
            published, sample, full = (out / name for name in ("p113.json", "cp1.json", "p114.json"))
            run(ROOT / "tools/v113_config.py", "--out", published)
            self.assertEqual(hashlib.sha256(published.read_bytes()).hexdigest(), RELEASED_SHA)
            baseline = json.loads(published.read_bytes())
            run(GENERATOR, "--cp1-config-out", sample)
            run(GENERATOR, "--out", full)
            for candidate in (sample, full):
                run(GENERATOR, "--check-n1", candidate)
                run(GENERATOR, "--diff-rules", candidate)
            cp1, complete = (json.loads(p.read_bytes()) for p in (sample, full))
            details = loot(cp1)["details"]
            self.assertEqual(loot(complete)["details"], details)
            for clause in ("出现最多、第二多、第三多", "并列时大点数优先", "种类不够就沿用最后一名", "永久骰已满 8 颗", "不占同点骰的名次"):
                self.assertIn(clause, details)
            self.assertEqual(complete["configVersion"], "p1.1.4")
            self.assertEqual(cp1["configVersion"], "p1.1.4")
            self.assertEqual(cp1["saveSchemaVersion"], 10)
            cp1["configVersion"] = baseline["configVersion"]
            sample.write_text(json.dumps(cp1, ensure_ascii=False), encoding="utf-8")
            run(GENERATOR, "--check-n1", sample, success=False)
            loot(cp1)["details"] = loot(baseline)["details"]
            self.assertEqual(cp1, baseline, "Only the candidate identity and L5 details may differ at CP1.")
            loot(complete)["details"] = loot(baseline)["details"]
            full.write_text(json.dumps(complete, ensure_ascii=False), encoding="utf-8")
            run(GENERATOR, "--check-n1", full, success=False)
