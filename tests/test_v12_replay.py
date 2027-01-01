"""The nine recordings the packaged p1.2.0 replays. No test here starts a player or the simulator.

The rules changed, so the runs are new ones: `tools/v12_record_traces.py` chose the seeds and recorded every run twice.
"""
import json
import unittest
from pathlib import Path

from tools import replay_v12 as replay
from tools import v12_record_traces as recorder

ROOT = Path(__file__).resolve().parents[1]
CONFIG = ROOT / replay.pack.delivery.CONFIG


def load(path):
    return json.loads((ROOT / path).read_text(encoding="utf-8"))


class V12ReplayTests(unittest.TestCase):
    def test_the_recordings_are_complete_and_belong_to_the_active_configuration(self):
        listed = recorder.check(ROOT, CONFIG, ROOT / replay.BALANCE)
        self.assertEqual([replay.route_name(*row[:3]) for row in replay.ROUTES], [row["route"] for row in listed["routes"]])
        self.assertEqual("tools/v12_record_traces.py", listed["tool"])
        self.assertEqual("p1.2.0", listed["configVersion"])

    def test_every_recording_names_the_rules_and_the_set_it_was_played_with(self):
        self.assertEqual(9, len(replay.RELEASE_TRACES))
        for path, (tier, starting_set, route, _) in zip(replay.RELEASE_TRACES, replay.ROUTES):
            with self.subTest(path.name):
                self.assertEqual(f"p120_{tier}_{starting_set}_{route}.json", path.name)
                self.assertEqual("evidence/v12/balance", path.parent.as_posix())
                trace = load(path)
                self.assertEqual(("p1.2.0", tier, starting_set, route),
                                 (trace["configVersion"], trace["difficultyId"], trace["startingSetId"], trace["route"]))
                self.assertGreater(len(trace["steps"]), 20)


if __name__ == "__main__":
    unittest.main()
