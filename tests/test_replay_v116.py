"""Exercise E07 and Q03 on the recorded Core inputs. No test here launches a Player."""
import copy
import hashlib
import json
import os
import subprocess
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest.mock import patch

from tools import replay_v116 as replay

# V1.1.7 (package S1; docs/specs/v117/TEST_CHANGES.md): the game files moved on to tools/v117_config.py. The recorded traces
# and the E07 difference list belong to the configuration that shipped, so they are compared with that commit's file.
SHIPPED = "fc8c471b0f37635d8a60faafab8164af33099dbf"  # p1.1.6-rc.1


class TraceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.root = replay.pack.ROOT
        cls.balance = cls.root / replay.BALANCE
        cls.paths = [cls.balance / name for name in (
            "w9_D1_std_5000_main.json", "w9_D3_std_5000_main.json", "w9_D1_std_5347_endless.json",
            *(f"w9_D1_{key}_5000_through-three.json" for key in replay.STARTING_SETS[1:]))]
        cls.traces = [replay.validated_trace(p) for p in cls.paths]
        cls.config = subprocess.check_output(["git", "show", SHIPPED + ":" + replay.pack.delivery.CONFIG], cwd=cls.root)

    def assert_invalid(self, trace):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder, "trace.json")
            path.write_text(json.dumps(trace), encoding="utf-8")
            with self.assertRaises(ValueError):
                replay.validated_trace(path)

    def test_diff_reconstructs_entire_release_config_from_exact_baseline(self):
        before = json.loads(subprocess.check_output(
            ["git", "show", replay.BASE + ":" + replay.pack.delivery.CONFIG], cwd=self.root))
        diff = replay.pack.delivery.read_json(self.root / replay.DIFF)
        with tempfile.TemporaryDirectory() as folder:
            shipped = Path(folder, replay.pack.delivery.CONFIG)
            shipped.parent.mkdir(parents=True)
            shipped.write_bytes(self.config)
            git = subprocess.check_output(["git", "rev-parse", "--absolute-git-dir"], cwd=self.root, text=True).strip()
            with patch.dict(os.environ, GIT_DIR=git):
                self.assertEqual(diff, replay.config_diff(Path(folder)))
        self.assertEqual(len(diff["changes"]), 255)
        for row in diff["changes"]:
            parts = row["path"].split("/")[1:]
            current = before
            for key in parts[:-1]:
                current = current[int(key)] if isinstance(current, list) else current[key]
            key = int(parts[-1]) if isinstance(current, list) else parts[-1]
            if "before" in row:
                self.assertEqual(current[key], row["before"])
            else:
                self.assertNotIn(key, current)
            if "after" in row:
                current[key] = row["after"]
            else:
                del current[key]
        self.assertEqual(before, json.loads(self.config))

    def test_release_inputs_match_current_config_and_cover_all_paths(self):
        traces = self.traces
        replay.require_routes(traces, ("D1", "D3"))
        self.assertEqual({t["configSha256"] for t in traces},
                         {hashlib.sha256(self.config).hexdigest()})
        self.assertEqual([len(t["steps"]) for t in traces], [322, 435, 519, 34, 39, 31, 56, 33])
        self.assertEqual(replay.milestones(traces[2]), ["140:merge-full", "198:diamond-upgrade", "373:endless-entry"])
        self.assertEqual(traces[2]["endlessStoppedAt"], 3)
        scheduled = replay.theme_schedule(traces)
        self.assertEqual(scheduled, [replay.THEMES] + [("default",)] * 7)
        self.assertEqual(sum(len(s) * len(t["captureLabels"]) for s, t in zip(scheduled, traces)), 409)
        self.assertEqual(replay.theme_schedule(list(reversed(traces))), list(reversed(scheduled)))
        with patch.object(replay, "collect", return_value={}) as collect, \
             patch("sys.argv", ["replay", "--release", "--out", "evidence/v116/replays/unittest"]), \
             patch("builtins.print"):
            replay.main()
            self.assertEqual(collect.call_args.args[1], self.paths)
            self.assertEqual(collect.call_args.kwargs["required_wins"], ("D1", "D3"))

    def test_missing_opening_main_win_endless_or_same_run_pair_blocks_release(self):
        for i in range(len(self.traces)):
            with self.subTest(missing=i), self.assertRaises(ValueError):
                replay.require_routes(self.traces[:i] + self.traces[i + 1:], ("D1", "D3"))
        # Both main wins include a diamond upgrade, but it must also accompany a full-slot merge.
        split = copy.deepcopy(self.traces)
        del split[2]["steps"][198]["purchase"]
        with self.assertRaisesRegex(ValueError, "same run"):
            replay.require_routes(split, ("D1", "D3"))

    def test_release_index_requires_frozen_paths_order_and_hashes_but_diagnostics_allow_a_subset(self):
        commit = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=self.root, text=True).strip()
        expected = [replay.ref(self.root, path) for path in self.paths + [self.root / replay.DIFF]]
        self.assertEqual(replay.frozen_inputs(self.root, commit), expected)
        proof = dict(sha256="a"*64, identity=dict(sourceCommit=commit), buildGuid="b"*32, members=1)
        index = dict(schema="v116-replay-index-1", windowsPackageSha256=proof["sha256"],
                     sourceCommit=commit, buildGuid=proof["buildGuid"], verifiedExtractedFiles=1,
                     configDiff=expected[-1])
        groups = [dict(trace=item) for item in expected[:-1]]
        first = groups[0]["trace"]
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "index.json"
            for rows in (groups[:-1], groups + groups[:1], groups[::-1],
                         [dict(trace=dict(first, path="another.json")), *groups[1:]],
                         [dict(trace=dict(first, sha256="0"*64)), *groups[1:]]):
                path.write_text(json.dumps(dict(index, traces=rows)), "utf-8")
                with self.assertRaisesRegex(ValueError, "eight frozen traces"):
                    replay.verify_index(self.root, path, proof, required_wins=("D1", "D3"))
            # A single diagnostic trace may reach the normal run-evidence check without consulting Git.
            path.write_text(json.dumps(dict(index, traces=[dict(groups[0], difficultyId="D1", runs=[])])), "utf-8")
            with patch.object(replay, "frozen_inputs", side_effect=AssertionError("diagnostic input")):
                with self.assertRaisesRegex(ValueError, "theme group"):
                    replay.verify_index(self.root, path, proof)

    def test_stale_difficulty_set_or_truncated_opening_is_not_an_opening(self):
        for key, value in [("startingSetId", "std"), ("difficultyId", "D3"),
                           ("finalStage", 3), ("route", "main"), ("terminalPhase", "RunWon")]:
            with self.subTest(field=key):
                self.assert_invalid(dict(self.traces[3], **{key: value}))
        for field, value in [("kind", "NewRun"), ("kind", "DebugEndlessStage"), ("stage", 12), ("stateHash", "")]:
            damaged = copy.deepcopy(self.traces[3])
            damaged["steps"][1][field] = value
            self.assert_invalid(damaged)
        damaged = copy.deepcopy(self.traces[4])
        damaged["steps"] = [step for step in damaged["steps"] if not (step["stage"] == 3 and step["kind"] == "Continue")]
        self.assert_invalid(damaged)

    def test_no_missing_legacy_or_new_frames_and_no_fake_entry_or_purchase(self):
        trace = self.traces[2]
        for label in (*replay.MENU_PAGES, *replay.PLAY_PAGES, *replay.PURCHASES,
                      "score-details", "score-steps", "endless-entry", "RunWon-boss", "EndlessEnded-boss"):
            with self.subTest(label=label):
                self.assert_invalid(dict(trace, captureLabels=[s for s in trace["captureLabels"] if s != label]))
        for i, key, value in [(140, "kind", "Sell"), (198, "purchase", "cash"), (373, "kind", "LeaveShop"),
                              (372, "phase", "StageSettlement"), (373, "phase", "StagePreview")]:
            damaged = copy.deepcopy(trace)
            damaged["steps"][i][key] = value
            self.assert_invalid(damaged)
        self.assert_invalid(dict(trace, endlessStoppedAt=2))

    def test_all_actual_hashes_and_formal_records_are_required(self):
        for i, trace in enumerate(self.traces):
            standard_before = [0, 2, 0, 1, 1, 1, 1, 1][i]
            standard_after = 3 if i == 1 else 1
            tour = {"startingSetId": trace["startingSetId"], "difficultyId": trace["difficultyId"],
                    "route": trace["route"], "clearedTierBefore": standard_before, "clearedTierAfter": standard_after,
                    "setTierBefore": 2 if i == 1 else 0, "setTierAfter": standard_after if i < 3 else 0,
                    "endlessStoppedAt": 3 if i == 2 else 0, "endlessRecord": 2 if i == 2 else 0,
                    "milestones": replay.milestones(trace), "stateHashes": [s["stateHash"] for s in trace["steps"]]}
            replay.check_outcomes(tour, trace)
            for field in tour:
                with self.subTest(i=i, field=field), self.assertRaises(ValueError):
                    replay.check_outcomes(dict(tour, **{field: None}), trace)
            altered = list(tour["stateHashes"])
            altered[1] = altered[0]
            with self.assertRaisesRegex(ValueError, "step hashes"):
                replay.check_outcomes(dict(tour, stateHashes=altered), trace)
            if tour["milestones"]:
                with self.assertRaisesRegex(ValueError, "milestones"):
                    replay.check_outcomes(dict(tour, milestones=tour["milestones"][1:]), trace)

    def test_only_explicit_isolated_unlocks_are_written(self):
        for tier, key, expected in [("D1", "std", 0), ("D3", "std", 2), ("D1", "elite", 1)]:
            with tempfile.TemporaryDirectory() as folder:
                replay.prepare_saves(Path(folder), tier, key)
                path = Path(folder, "saves", "formal-records.json")
                if expected:
                    self.assertEqual(json.loads(path.read_bytes()),
                                     {"schema": 1, "highestDifficultyCleared": expected,
                                      "historicalHighestHandScore": "0"})
                else:
                    self.assertFalse(path.exists())

    def test_player_only_terms_catch_new_ids_and_phase_and_accept_thousandths(self):
        patterns = dict(replay.player_text_patterns(self.root))
        self.assertTrue(patterns["content ID"].search("奖励 L7"))
        self.assertTrue(patterns["internal phase"].search("EndlessEnded"))
        self.assertTrue(replay.SCORE_STEP.fullmatch("加成：10 × 1.375 → 13.75"))
        self.assertFalse(replay.SCORE_STEP.fullmatch("加成：10 × 11/8 → 13.75"))

    def test_k_binding_is_only_exempt_in_the_corresponding_complete_button_label(self):
        def check(path, text):
            image = "00-HandReady-normal.png"
            tour = {"textFrames": [{"image": image, "fields": [{"path": path, "text": text}]}]}
            return replay.check_frame_text(self.root, tour, [image], "default")

        settings = "ModalLayer/Dialog/SettingsPage2/Viewport/Content/BindRoll/Label"
        for name, text in (("Roll", "掷骰 [K]"), ("Roll", "重掷 · 剩 0 [K]"), ("Roll", "重掷·剩 2 [K]"),
                           ("Confirm", "锁定 [K]"), ("Confirm", "锁定 3 颗 [K]"),
                           ("Submit", "提交 [K]"), ("Submit", "提交 10 颗 [K]")):
            self.assertEqual(check("Screen/" + name + "/Label", text), 1)
        self.assertEqual(check(settings, "K"), 1)
        for path, text in (("Screen/Title", "K"), ("Screen/Help", "锁定 [K]"),
                           ("Screen/Roll/Label", "容量 K"), ("Screen/Roll/Label", "正文 [K]"),
                           ("Screen/Confirm/Label", "提交 [K]"), ("Screen/Submit/Label", "提交 [K] K"),
                           ("Screen/Submit/Label", "提交 [K] [K]"), ("Screen/Lock/Label", "锁定 [K]"),
                           ("Screen/Roll/Detail/Label", "掷骰 [K]"), ("Other/Screen/Roll/Label", "掷骰 [K]"),
                           ("Screen/BindRoll/Label", "K"), (settings, "快捷键 K")):
            with self.subTest(path=path, text=text), self.assertRaisesRegex(ValueError, "dev-variable"):
                check(path, text)

    def test_log_rejects_presentation_fallback_even_without_an_exception(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "Player.log"
            path.write_text("Initialize engine\nClean exit", encoding="utf-8-sig")
            replay.check_player_log(path, "swiss")
            for line, error in (("UnityEngine.Debug:LogWarning 表现降级为最终结果：回执异常", "Presentation fallback"),
                                ("W15_MISSING_ART glass/illustration_L7 default", "Missing release art"),
                                ("V11 missing theme title font: glass", "Missing release art"),
                                ("System.InvalidOperationException: failed", "Unity exception")):
                path.write_text("Initialize engine\n" + line + "\nClean exit", encoding="utf-8-sig")
                with self.subTest(line=line), self.assertRaisesRegex(ValueError, error):
                    replay.check_player_log(path, "swiss")

    def test_resume_rehashes_original_archive_and_extracted_tree_including_unlisted_files(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder).resolve()
            archive = root / replay.WINDOWS
            member = replay.pack.TOP + "/DicePrototype.exe"
            with zipfile.ZipFile(archive, "w") as z:
                z.writestr(member, b"boundary fixture only")
            proof = {"platform": "windows", "package": replay.WINDOWS, "sha256": replay.pack.delivery.sha(archive),
                     "bytes": archive.stat().st_size, "members": 1,
                     "files": {member: replay.pack.digest(b"boundary fixture only")}}
            target = root / "v116-extracted-abc123"
            exe = replay.extract_verified(archive, proof, target)
            self.assertEqual(replay.reopen_verified(archive, proof, root, target.name), exe)
            with self.assertRaises(ValueError):
                replay.reopen_verified(archive, proof, root, "../" + target.name)
            (exe.parent / "extra.dll").write_bytes(b"extra")
            with self.assertRaisesRegex(ValueError, "files changed"):
                replay.reopen_verified(archive, proof, root, target.name)
            archive.write_bytes(b"changed")
            with self.assertRaisesRegex(ValueError, "archive"):
                replay.reopen_verified(archive, proof, root, target.name)

    def test_resume_never_copies_a_failed_or_changed_run(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder).resolve()
            prior, fresh = root / "old" / "swiss", root / "new" / "swiss"
            for path in (prior, fresh):
                path.mkdir(parents=True)
            for name in ("tour.json", "Player.log", "01.png"):
                (prior / name).write_bytes(name.encode("ascii"))
            row = {"report": replay.ref(root, prior / "tour.json"), "playerLog": replay.ref(root, prior / "Player.log"),
                   "images": [replay.ref(root, prior / "01.png")]}
            args = root, prior, fresh, row, {}, self.paths[0], self.traces[0], "fixture"
            with patch.object(replay, "check_run", side_effect=ValueError("old run failed")):
                with self.assertRaisesRegex(ValueError, "old run failed"):
                    replay.recover_run(*args)
            with patch.object(replay, "check_run", return_value=dict(row, changed=True)):
                with self.assertRaisesRegex(ValueError, "Changed replay evidence"):
                    replay.recover_run(*args)
            self.assertEqual(list(fresh.iterdir()), [])
            with patch.object(replay, "check_run", return_value=row):
                replay.recover_run(*args)
            self.assertEqual({p.name: p.read_bytes() for p in prior.iterdir()},
                             {p.name: p.read_bytes() for p in fresh.iterdir()})


if __name__ == "__main__":
    unittest.main()
