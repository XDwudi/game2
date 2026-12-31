"""The nine recordings the packaged p1.1.8 replays. No test here starts a player or the simulator.

V1.1.8 changed no rule. The proof is here: played again with the texts of p1.1.8, every run of p1.1.7 comes out the same step by
step, with the same state after each step.
"""
import json
import sys
import tempfile
import unittest
from pathlib import Path

from tools import replay_v117, replay_v118 as replay
from tools import v118_record_traces as recorder

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
import v113_config
import v118_config

CONFIG = ROOT / replay.pack.delivery.CONFIG


def load(path):
    return json.loads((ROOT / path).read_text(encoding="utf-8"))


class V118ReplayTests(unittest.TestCase):
    def test_the_recordings_are_complete_and_belong_to_the_active_configuration(self):
        with tempfile.TemporaryDirectory() as directory:   # the configuration that shipped; the active one is p1.2.0 (v12 T-217)
            config = Path(directory) / CONFIG.name
            config.write_text(v113_config.render(v118_config.build()[0]), encoding="utf-8", newline="\n")
            listed = recorder.check(ROOT, config, ROOT / replay.BALANCE)
        self.assertEqual([replay.route_name(*row[:3]) for row in replay.ROUTES], [row["route"] for row in listed["routes"]])
        self.assertEqual("tools/v118_record_traces.py", listed["tool"])

    def test_every_run_is_the_one_of_p117_step_by_step(self):
        self.assertEqual(9, len(replay.RELEASE_TRACES))
        for new, old in zip(replay.RELEASE_TRACES, replay_v117.RELEASE_TRACES):
            with self.subTest(new.name):
                self.assertEqual(new.name, old.name)
                now, before = load(new), load(old)
                self.assertNotEqual(before.pop("configSha256"), now.pop("configSha256"))
                self.assertGreater(len(now["steps"]), 20)
                self.assertEqual(before, now)


if __name__ == "__main__":
    unittest.main()
