"""The nine recorded runs of p1.1.7, their recorder and the checks of a replay. No test here starts a player or the simulator.

Seeds and lengths follow the configuration (tools/v117_record_traces.py), so they are read from the list of recordings and not
repeated here.
"""
import contextlib
import copy
import hashlib
import io
import json
import subprocess
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest.mock import patch

from PIL import Image

from tools import replay_v117 as replay
from tools import v117_record_traces as recorder

pack = replay.pack
evidence = replay.evidence
ROOT = pack.ROOT
# V1.1.8 (docs/specs/v118/TEST_CHANGES.md): the game files moved on to tools/v118_config.py. The recordings and the list of
# differences of p1.1.7 belong to the configuration that shipped, so they are compared with that commit's file. The recordings
# of the active configuration are checked by tests/test_v118_replay.py.
SHIPPED = "5ed382d3ca4c33901af4f5131d199c58a4a31d6c"  # p1.1.7-rc.1
SHIPPED_FOLDER = tempfile.TemporaryDirectory()
CONFIG = Path(SHIPPED_FOLDER.name).resolve() / "P0Config.json"
CONFIG.write_bytes(subprocess.check_output(["git", "show", SHIPPED + ":" + pack.delivery.CONFIG], cwd=ROOT))


def git(root, *args):
    subprocess.run(["git", "-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid", "-c", "core.autocrlf=false",
                    "-c", "commit.gpgsign=false", *args], cwd=root, check=True, capture_output=True)


class Recorded(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.config = evidence.load(CONFIG)
        cls.names = [replay.route_name(*row[:3]) for row in replay.ROUTES]
        cls.paths = [ROOT / path for path in replay.RELEASE_TRACES]
        cls.traces = [replay.validated_trace(path, cls.config) for path in cls.paths]
        cls.by_name = dict(zip(cls.names, cls.traces))

    def assert_invalid(self, trace, message=None):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder, "trace.json")
            path.write_text(json.dumps(trace), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, message or ""):
                replay.validated_trace(path, self.config)


class TraceTests(Recorded):
    def test_the_difference_list_rebuilds_the_configuration_from_the_shipped_one(self):
        before = json.loads(subprocess.check_output(["git", "show", replay.BASE + ":" + pack.delivery.CONFIG], cwd=ROOT))
        diff = evidence.load(ROOT / replay.DIFF)
        self.assertEqual(diff, replay.config_diff(ROOT, CONFIG))
        self.assertEqual(hashlib.sha256(CONFIG.read_bytes()).hexdigest(), diff["afterSha256"])
        paths = [row["path"] for row in diff["changes"]]
        self.assertEqual(len(paths), len(set(paths)))
        self.assertIn("/startingSets", paths)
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
        self.assertEqual(before, self.config)

    def test_the_nine_recordings_belong_to_the_configuration_and_show_what_they_are_for(self):
        self.assertEqual(9, len(self.names))
        replay.require_routes(self.traces)
        self.assertEqual({hashlib.sha256(CONFIG.read_bytes()).hexdigest()}, {t["configSha256"] for t in self.traces})
        for name, trace in self.by_name.items():
            terminal = {"main": "RunWon", "endless": "EndlessEnded", "through-three": "StagePreview"}[trace["route"]]
            with self.subTest(route=name):
                self.assertEqual(terminal, trace["terminalPhase"])
        oct_marks = {m.partition(":")[2] for m in replay.marks(self.by_name["D1_oct_main"])}
        self.assertLessEqual({"d8-bought", "d8-face-upgraded", "d8-rolled-7", "d8-rolled-8", "d8-scored-7", "d8-scored-8"}, oct_marks)
        # The first route in all six themes, every other one in the default theme.
        self.assertEqual([replay.THEMES] + [("default",)] * 8, replay.theme_schedule(self.traces))

    def test_release_replays_exactly_the_nine_recordings(self):
        diff, read = replay.config_diff, pack.delivery.read_json
        live = pack.ROOT / pack.delivery.CONFIG   # p1.2.0 since V1.2 (T-224): the shipped configuration is read in its place
        with patch.object(replay, "collect", return_value={}) as collect, patch("builtins.print"), \
                patch("sys.argv", ["replay", "--release", "--out", "evidence/v117/replays/unittest"]):
            replay.main()
        self.assertEqual(self.paths, collect.call_args.args[1])
        self.assertIs(True, collect.call_args.kwargs["release"])
        output = io.StringIO()
        with patch("sys.argv", ["replay", "--check-inputs"]), contextlib.redirect_stdout(output), \
                patch.object(replay, "config_diff", side_effect=lambda root: diff(root, CONFIG)), \
                patch.object(pack.delivery, "read_json", side_effect=lambda path: read(CONFIG if path == live else path)), \
                patch.object(subprocess, "run", wraps=subprocess.run) as run, patch.object(replay, "collect", side_effect=AssertionError("no replay")):
            replay.main()
        self.assertEqual({"git"}, {call.args[0][0] for call in run.call_args_list}, "only Git is asked for the old configuration")
        self.assertEqual([replay.ref(ROOT, path) for path in (*self.paths, ROOT / replay.DIFF)], json.loads(output.getvalue()))

    def test_a_missing_repeated_or_moved_route_blocks_the_release(self):
        for i in range(9):
            for traces in (self.traces[:i] + self.traces[i + 1:], self.traces[:i] + self.traces[i:i + 1] + self.traces[i:]):
                with self.subTest(i=i, count=len(traces)), self.assertRaisesRegex(ValueError, "nine recorded routes"):
                    replay.require_routes(traces)
        with self.assertRaisesRegex(ValueError, "nine recorded routes"):
            replay.require_routes(self.traces[::-1])

    def test_a_route_without_its_conditions_blocks_the_release(self):
        def without(name, change):
            traces = copy.deepcopy(self.traces)
            change(traces[self.names.index(name)])
            return traces

        def drop(field, value):
            def change(trace):
                for step in trace["steps"]:
                    if field == "marks" and "marks" in step:
                        step["marks"] = [m for m in step["marks"] if m != value]
                    elif step.get(field) == value:
                        del step[field]
            return change

        cases = [("D1_std_endless", "purchase", v) for v in replay.PURCHASES]
        cases += [("D1_oct_main", "marks", v) for v in ("d8-bought", "d8-face-upgraded", "d8-rolled-7", "d8-rolled-8", "d8-scored-7", "d8-scored-8")]
        for name, field, value in cases:
            with self.subTest(route=name, missing=value), self.assertRaisesRegex(ValueError, f"{name} does not show: .*{value}"):
                replay.require_routes(without(name, drop(field, value)))
        for name in ("D1_std_main", "D3_std_main", "D1_oct_main"):
            with self.subTest(lost=name), self.assertRaisesRegex(ValueError, f"{name} does not show: .*won"):
                replay.require_routes(without(name, lambda trace: trace.update(terminalPhase="RunFailed")))

    def test_changed_openings_are_refused(self):
        red = self.by_name["D1_red_through-three"]
        for key, value in [("configVersion", "p1.1.6"), ("configSha256", "short"), ("startingSetId", "std"), ("startingSetId", "blue"), ("difficultyId", "D3"),
                           ("finalStage", 3), ("route", "main"), ("terminalPhase", "RunWon"), ("endlessStoppedAt", 1), ("seed", red["seed"] + 1)]:
            with self.subTest(field=key, value=value):
                self.assert_invalid({**red, key: value})
        for field, value in [("kind", "NewRun"), ("kind", "DebugEndlessStage"), ("stage", 12), ("stateHash", ""), ("marks", []), ("marks", ["d8-bought"])]:
            damaged = copy.deepcopy(red)
            damaged["steps"][1][field] = value
            with self.subTest(step=field, value=value):
                self.assert_invalid(damaged)
        damaged = copy.deepcopy(red)
        damaged["steps"] = [step for step in damaged["steps"] if not (step["stage"] == 3 and step["kind"] == "Continue")]
        self.assert_invalid(damaged)

    def test_the_start_must_be_the_one_of_the_configuration(self):
        for name in ("D1_std_main", "D1_red_through-three", "D1_oct_main"):
            trace = self.by_name[name]
            changes = [("startDiceKinds", ["d6"] * len(trace["startDiceKinds"]) if name == "D1_oct_main" else ["d8"] * 5),
                       ("startDiceKinds", trace["startDiceKinds"][1:]), ("startDiceKinds", []), ("startTraitId", "C01"),
                       ("startSlots", trace["startSlots"] + 1), ("startSlotsUsed", 1), ("startCards", 1)]
            for field, value in changes:
                with self.subTest(route=name, field=field, value=value):
                    self.assert_invalid({**trace, field: value}, "does not start as its set does")
            for field in replay.START_FIELDS:
                self.assert_invalid({k: v for k, v in trace.items() if k != field}, "does not start as its set does")

    def test_no_page_milestone_or_mark_may_be_missing_or_invented(self):
        trace = self.by_name["D1_std_endless"]
        for label in (*replay.MENU_PAGES, *replay.PLAY_PAGES, *replay.PURCHASES, "score-details", "score-steps", "endless-entry",
                      "RunWon-boss", "EndlessEnded-boss"):
            with self.subTest(label=label):
                self.assert_invalid({**trace, "captureLabels": [s for s in trace["captureLabels"] if s != label]})
        at = {event.partition(":")[2]: int(event.partition(":")[0]) for event in replay.milestones(trace)}
        self.assertEqual({"merge-full", "diamond-upgrade", "endless-entry"}, set(at))
        for i, key, value in [(at["merge-full"], "kind", "Sell"), (at["diamond-upgrade"], "purchase", "cash"), (at["endless-entry"], "kind", "LeaveShop"),
                              (at["endless-entry"] - 1, "phase", "StageSettlement"), (at["endless-entry"], "phase", "StagePreview")]:
            damaged = copy.deepcopy(trace)
            damaged["steps"][i][key] = value
            with self.subTest(step=i, key=key):
                self.assert_invalid(damaged)
        self.assert_invalid({**trace, "endlessStoppedAt": trace["endlessStoppedAt"] + 1})
        oct_run = self.by_name["D1_oct_main"]
        for wrong in ("d8-bought", "d8-scored-7", "unknown"):
            damaged = copy.deepcopy(oct_run)
            damaged["steps"][next(i for i, s in enumerate(damaged["steps"]) if s["kind"] == "StartStage")]["marks"] = [wrong]
            with self.subTest(mark=wrong):
                self.assert_invalid(damaged, "Unknown or misplaced mark")

    def test_release_index_binds_the_frozen_recordings_in_order(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory).resolve()
            for path in (*replay.RELEASE_TRACES, replay.DIFF, Path(pack.delivery.CONFIG)):
                (root / path).parent.mkdir(parents=True, exist_ok=True)
                (root / path).write_bytes((ROOT / path).read_bytes())
            git(root, "init", "-q")
            git(root, "add", ".")
            git(root, "commit", "-q", "-m", "Frozen fixture")
            commit = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=root, text=True).strip()
            expected = [replay.ref(root, root / path) for path in (*replay.RELEASE_TRACES, replay.DIFF)]
            self.assertEqual(expected, replay.frozen_inputs(root, commit))
            proof = {"sha256": "a" * 64, "identity": {"sourceCommit": commit}, "buildGuid": "b" * 32, "members": 1}
            index = {"schema": replay.INDEX_SCHEMA, "windowsPackageSha256": proof["sha256"], "sourceCommit": commit, "buildGuid": proof["buildGuid"],
                     "verifiedExtractedFiles": 1, "configDiff": expected[-1]}
            groups = [{"trace": item} for item in expected[:-1]]
            first = groups[0]["trace"]
            path = root / "index.json"
            for rows in (groups[:-1], groups[1:], groups + groups[:1], groups[::-1], [{"trace": {**first, "path": "another.json"}}, *groups[1:]],
                         [{"trace": {**first, "sha256": "0" * 64}}, *groups[1:]]):
                path.write_text(json.dumps({**index, "traces": rows}), "utf-8")
                with self.assertRaisesRegex(ValueError, "nine frozen traces"):
                    replay.verify_index(root, path, proof, release=True)
            for change in ({"schema": "v116-replay-index-1"}, {"windowsPackageSha256": "0" * 64}, {"sourceCommit": "0" * 40}, {"buildGuid": "0" * 32},
                           {"verifiedExtractedFiles": 2}, {"configDiff": first}, {"traces": []}):
                path.write_text(json.dumps({**index, "traces": groups, **change}), "utf-8")
                with self.subTest(change=change), self.assertRaisesRegex(ValueError, "Incomplete or stale"):
                    replay.verify_index(root, path, proof, release=True)
            # One diagnostic trace reaches the check of its runs without a look at the frozen inputs.
            path.write_text(json.dumps({**index, "traces": [{**groups[0], "difficultyId": "D1", "runs": []}]}), "utf-8")
            with patch.object(replay, "frozen_inputs", side_effect=AssertionError("diagnostic input")), self.assertRaisesRegex(ValueError, "theme group"):
                replay.verify_index(root, path, proof)


class UnlockTests(unittest.TestCase):
    def test_only_the_records_a_run_needs_are_written(self):
        for tier, key, expected in [("D1", "std", 0), ("D3", "std", 2), ("D1", "elite", 1), ("D1", "oct", 1)]:
            with self.subTest(tier=tier, key=key), tempfile.TemporaryDirectory() as folder:
                replay.prepare_saves(Path(folder), tier, key)
                path = Path(folder, "saves", "formal-records.json")
                self.assertEqual(bool(expected), path.exists())
                if expected:
                    record = json.loads(path.read_bytes())
                    self.assertEqual((2, expected), (record["schema"], record["highestDifficultyCleared"]))
                    # As p1.1.6 left it, with the two sets that no longer exist.
                    self.assertEqual({"std": expected, "red": 0, "blue": 0, "ladder": 0, "elite": 0, "crowd": 0},
                                     {k: v["highestDifficultyCleared"] for k, v in record["sets"].items()})


class PlayerReportTests(Recorded):
    """A complete report of the replay of one recording, written by hand, and the refusal of every single wrong part."""

    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name).resolve()
        for name in (pack.delivery.CONFIG, pack.delivery.GOLDEN, pack.delivery.GOLDEN_FUNCTIONS, "tools/v11_text/glossary_rules.json"):
            (self.root / name).parent.mkdir(parents=True, exist_ok=True)
            (self.root / name).write_bytes((CONFIG if name == pack.delivery.CONFIG else ROOT / name).read_bytes())
        self.folder = self.root / "run"
        self.folder.mkdir()
        identity = pack.delivery.build_identity(self.root, "a" * 40)   # of the configuration that shipped
        self.proof = {"identity": identity, "buildGuid": "b" * 32}

    def report(self, name):
        trace, path = self.by_name[name], self.paths[self.names.index(name)]
        start = replay.expected_start(self.config, trace["startingSetId"])
        trait = replay.trait_name(self.config, trace["startingSetId"])
        tier = replay.DIFFICULTIES.index(trace["difficultyId"])
        std, won = trace["startingSetId"] == "std", trace["terminalPhase"] != "StagePreview"
        images = [f"{i:02d}-{label}.png" for i, label in enumerate(trace["captureLabels"])]
        frames = []
        for image, label in zip(images, trace["captureLabels"]):
            fields, focus = [{"path": "Screen/Title", "text": "一页文字"}], None
            if label in ("new-run", "HandReady-normal") and trait:
                fields.append({"path": "Screen/Trait", "text": "特性 " + trait})
            if label in replay.SHOP_PICKERS:
                title, detail = replay.SHOP_PICKERS[label]
                fields += [{"path": "ModalLayer/Dialog/DialogTitle", "text": title + " · 本店还剩 1 次"}, {"path": "ModalLayer/Dialog/" + detail, "text": "一项"}]
            if label == "score-details":
                focus = {"path": "Screen/ScoreDrawerTable/Viewport/Content/Formula", "text": "基础 20 × 倍率 3 = 60（最后去掉小数）", "handId": "H0001"}
            if label == "score-steps":
                focus = {"path": "Screen/ScoreDetail/Viewport/Content/GlobalStep1", "text": "牌型：20 × 3 → 60", "handId": "H0001"}
            if focus:
                fields.append({"path": focus["path"], "text": focus["text"]})
            frames.append({"image": image, "fields": fields, **({"scoreFocus": focus} if focus else {})})
        steps = len(trace["steps"]) - 1
        return {"schema": "v11-windows-replay-1", "status": "completed", "error": "", "theme": "default", "buildGuid": self.proof["buildGuid"],
                "unityVersion": pack.delivery.UNITY, "rulesVersion": pack.VERSION, "artVersion": pack.delivery.ART_VERSION,
                "buildIdentity": json.dumps(self.proof["identity"]), "isEditor": False, "platform": "WindowsPlayer", "traceSha256": pack.delivery.sha(path),
                "playerDataPath": "C:/Player/DicePrototype_Data", "terminalPhase": trace["terminalPhase"], "traceSteps": steps, "stepsSent": steps,
                "logErrors": 0, "finalStage": trace["finalStage"], "screenWidth": 1920, "screenHeight": 1080, "images": images, "textFrames": frames,
                "clearedTierBefore": tier if std else 1, "clearedTierAfter": tier + won if std else 1, "setTierBefore": tier, "setTierAfter": tier + won,
                "endlessStoppedAt": trace["endlessStoppedAt"], "endlessRecord": max(0, trace["endlessStoppedAt"] - 1),
                "difficultyId": trace["difficultyId"], "startingSetId": trace["startingSetId"], "route": trace["route"], "milestones": replay.milestones(trace),
                "stateHashes": [s["stateHash"] for s in trace["steps"]], "titleAtlasFormat": "", "titleAtlasReadable": False,
                **{"titleAtlas" + key: 0 for key in ("Width", "Height", "MipCount", "TextureBytes", "RuntimeBytes")},
                **start, "traitCard": trait, "newRunTrait": "特性 " + trait if trait else "", "shopSlotsUsed": 2, "shopSlots": start["startSlots"],
                "shopCapacity": f"卡牌 2/{start['startSlots']}", "marks": replay.marks(trace)}

    def check(self, name, tour):
        (self.folder / "tour.json").write_text(json.dumps(tour), "utf-8")
        trace = self.by_name[name]
        return replay.check_run(self.root, "default", self.folder, self.proof, self.paths[self.names.index(name)], trace, "C:/Player/DicePrototype_Data")

    def test_a_complete_report_passes_and_each_wrong_part_is_refused(self):
        name = "D1_red_through-three"
        good = self.report(name)
        (self.folder / "Player.log").write_text("Initialize engine\nClean exit", "utf-8")
        for i, image in enumerate(good["images"]):
            picture = Image.new("RGB", replay.WINDOW_SIZE, (i, 20, 30))
            picture.putpixel((i, 0), (200, 200, 200))
            picture.save(self.folder / image, compress_level=1)
        row = self.check(name, good)
        self.assertEqual(("default", "StagePreview", replay.trait_name(self.config, "red")), (row["theme"], row["terminalPhase"], row["start"]["trait"]))
        self.assertEqual(len(good["images"]), len(row["images"]))
        for message, change in (
                ("player identity", {"rulesVersion": "p1.1.6"}), ("player identity", {"artVersion": "art1.1.6"}), ("player identity", {"buildGuid": "c" * 32}),
                ("player identity", {"traceSha256": "0" * 64}), ("player identity", {"stepsSent": 3}), ("player identity", {"logErrors": 1}),
                ("player identity", {"isEditor": True}), ("player identity", {"status": "failed"}), ("player identity", {"finalStage": 3}),
                ("setTierAfter", {"setTierAfter": 1}), ("step hashes", {"stateHashes": good["stateHashes"][::-1]}),
                ("differ from phases", {"images": good["images"][1:]}), ("1920x1080", {"screenHeight": 720}),
                ("text frames", {"textFrames": good["textFrames"][1:]}), ("started differently", {"startSlotsUsed": 1})):
            with self.subTest(change=message), self.assertRaisesRegex(ValueError, message):
                self.check(name, {**good, **change})
        (self.folder / good["images"][1]).write_bytes((self.folder / good["images"][0]).read_bytes())
        with self.assertRaisesRegex(ValueError, "different frames"):
            self.check(name, good)
        (self.folder / "Player.log").write_text("Initialize engine\n表现降级为最终结果\nClean exit", "utf-8")
        with self.assertRaisesRegex(ValueError, "Presentation fallback"):
            self.check(name, good)

    def test_every_route_needs_its_own_outcome(self):
        for name, trace in self.by_name.items():
            tour = self.report(name)
            replay.check_outcomes(tour, trace)
            for field in ("startingSetId", "difficultyId", "route", "clearedTierBefore", "clearedTierAfter", "setTierBefore", "setTierAfter",
                          "endlessStoppedAt", "endlessRecord", "milestones", "stateHashes"):
                with self.subTest(route=name, field=field), self.assertRaises(ValueError):
                    replay.check_outcomes({**tour, field: None}, trace)

    def test_dice_trait_slots_and_marks_of_every_route(self):
        for name, trace in self.by_name.items():
            tour, trait = self.report(name), replay.trait_name(self.config, trace["startingSetId"])
            result = replay.check_start(tour, trace, self.config)
            self.assertEqual((trait, trace["startDiceKinds"]), (result["trait"], result["startDiceKinds"]))
            wrong = [("started differently", {"startDiceKinds": ["d8" if k == "d6" else "d6" for k in trace["startDiceKinds"]]}),
                     ("started differently", {"startDiceKinds": trace["startDiceKinds"] + ["d6"]}), ("started differently", {"startTraitId": "C01"}),
                     ("started differently", {"startSlotsUsed": 1}), ("started differently", {"startSlots": trace["startSlots"] + 1}),
                     ("trait shown", {"traitCard": "另一张卡"}), ("card slots in use", {"shopCapacity": "卡牌 3/9"}),
                     ("card slots in use", {"shopCapacity": f"卡牌 12/{trace['startSlots']}"}), ("card slots in use", {"shopSlotsUsed": trace["startSlots"] + 1}),
                     ("something else", {"marks": [*tour["marks"], "1:d8-bought"]})]
            if trait:
                bare = [{**f, "fields": f["fields"][:1]} if f["image"].endswith("HandReady-normal.png") else f for f in tour["textFrames"]]
                wrong += [("trait shown", {"newRunTrait": ""}), ("trait shown", {"newRunTrait": "特性"}), ("not printed on the page HandReady", {"textFrames": bare})]
            else:
                wrong += [("trait shown", {"newRunTrait": "特性 红运当头"})]
            if tour["marks"]:
                wrong.append(("something else", {"marks": tour["marks"][1:]}))
            for message, change in wrong:
                with self.subTest(route=name, change=change if len(str(change)) < 200 else message), self.assertRaisesRegex(ValueError, message):
                    replay.check_start({**tour, **change}, trace, self.config)

    def test_new_ids_never_reach_the_player(self):
        image = "00-HandReady-normal.png"

        def check(text):
            return replay.check_frame_text(self.root, {"textFrames": [{"image": image, "fields": [{"path": "Screen/Title", "text": text}]}]}, [image], "default")

        for text in ("八面骰 第 8 面", "成双骰组", "掷出 7 点", "E 08", "standard"):
            self.assertEqual(1, check(text))
        for text, rule in (("E08", "die face ID"), ("换成 d8", "die kind ID"), ("oct 骰组", "starting set ID"), ("来自 TRAIT", "trait source ID"),
                           ("奖励 L7", "content ID"), ("EndlessEnded", "internal phase")):
            with self.subTest(text=text), self.assertRaisesRegex(ValueError, rule):
                check(text)


class ResumeTests(Recorded):
    def test_every_script_that_judges_a_run_is_part_of_the_input(self):
        tools = ROOT / "tools"
        code = ("import sys, pathlib; tools = pathlib.Path(sys.argv[1]); sys.path.insert(0, str(tools)); import replay_v117; "
                "files = {pathlib.Path(m.__file__).resolve() for m in list(sys.modules.values()) if getattr(m, '__file__', None)}; "
                "print('\\n'.join(f.relative_to(tools.parent).as_posix() for f in files if tools.parent in f.parents))")
        done = subprocess.run([sys.executable, "-c", code, str(tools)], capture_output=True, text=True, check=True, cwd=tempfile.gettempdir())
        self.assertEqual({"tools/" + name for name in replay.DRIVERS}, set(done.stdout.split()))
        real, now = replay.pack.delivery.sha, replay.driver_digests()
        self.assertEqual(set(replay.DRIVERS), set(now))
        for name in replay.DRIVERS:
            with self.subTest(name=name), patch.object(replay.pack.delivery, "sha", side_effect=lambda path: "0" * 64 if path == tools / name else real(path)):
                self.assertNotEqual(now, replay.driver_digests())

    def test_the_archive_and_every_extracted_file_are_read_again(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder).resolve()
            archive = root / replay.WINDOWS
            member = pack.TOP + "/DicePrototype.exe"
            with zipfile.ZipFile(archive, "w") as z:
                z.writestr(member, b"boundary fixture only")
            proof = {"platform": "windows", "package": replay.WINDOWS, "sha256": pack.delivery.sha(archive), "bytes": archive.stat().st_size,
                     "members": 1, "files": {member: pack.digest(b"boundary fixture only")}}
            target = root / "v117-extracted-abc123"
            exe = replay.extract_verified(archive, proof, target)
            self.assertEqual(exe, replay.reopen_verified(archive, proof, root, target.name))
            for name in ("../" + target.name, "v116-extracted-abc123"):
                with self.assertRaisesRegex(ValueError, "extraction directory"):
                    replay.reopen_verified(archive, proof, root, name)
            (exe.parent / "extra.dll").write_bytes(b"extra")
            with self.assertRaisesRegex(ValueError, "files changed"):
                replay.reopen_verified(archive, proof, root, target.name)
            archive.write_bytes(b"changed")
            with self.assertRaisesRegex(ValueError, "Windows ZIP differs"):
                replay.reopen_verified(archive, proof, root, target.name)

    def test_a_failed_or_changed_run_is_never_copied(self):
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
            with patch.object(replay, "check_run", side_effect=ValueError("old run failed")), self.assertRaisesRegex(ValueError, "old run failed"):
                replay.recover_run(*args)
            with patch.object(replay, "check_run", return_value=dict(row, changed=True)), self.assertRaisesRegex(ValueError, "Changed replay evidence"):
                replay.recover_run(*args)
            self.assertEqual([], list(fresh.iterdir()))
            with patch.object(replay, "check_run", return_value=row):
                replay.recover_run(*args)
            self.assertEqual({p.name: p.read_bytes() for p in prior.iterdir()}, {p.name: p.read_bytes() for p in fresh.iterdir()})


class FakeSimulator:
    """Answers with the recordings that are there, moved to the asked configuration."""

    def __init__(self, traces, unusable=(), change_second=None):
        self.traces, self.unusable, self.change_second, self.recorded, self.asked = traces, set(unusable), change_second, [], []

    def choose(self, name, first, count, threads):
        self.asked.append((name, first, count))
        seed = None if name in self.unusable else self.traces[name]["seed"]
        return {"seed": seed, "tried": [{}], "first": first, "need": list(recorder.ROUTES[name][3])}

    def record(self, name, seed, out):
        self.recorded.append((name, seed))
        trace = self.traces[name]
        if name == self.change_second and out.parent.name == "second":
            trace = {**trace, "policy": "another"}
        out.write_text(json.dumps(trace), "utf-8")


class RecorderTests(Recorded):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.folder = Path(temp.name).resolve()
        self.enterContext(patch.object(recorder, "WORK", str(self.folder / "work")))
        self.enterContext(contextlib.redirect_stdout(io.StringIO()))

    def record(self, sim, config=CONFIG, out=None, first_seeds=recorder.FIRST_SEEDS):
        with patch.object(recorder.Simulator, "build", return_value=sim):
            return recorder.record(ROOT, config, out or self.folder / "out", threads=2, count=4, first_seeds=first_seeds)

    def test_the_tracked_files_are_complete_and_current(self):
        listed = recorder.check(ROOT, CONFIG, ROOT / replay.BALANCE)
        self.assertEqual(self.names, [row["route"] for row in listed["routes"]])
        for row, need in zip(listed["routes"], replay.ROUTES):
            self.assertGreaterEqual(row["seed"], row["firstSeed"])
            self.assertEqual(list(need[3]), row["need"])

    def test_nine_routes_are_recorded_twice_and_listed(self):
        sim = FakeSimulator(self.by_name)
        listed = self.record(sim)
        self.assertEqual(sorted(self.names * 2), sorted(name for name, _ in sim.recorded))
        self.assertEqual({name: recorder.FIRST_SEEDS.get(name, 5000) for name in self.names}, {name: first for name, first, _ in sim.asked})
        self.assertEqual({*(replay.trace_file(n) for n in self.names), replay.DIFF_NAME, replay.MANIFEST_NAME}, {p.name for p in (self.folder / "out").iterdir()})
        self.assertEqual(listed, evidence.load(self.folder / "out" / replay.MANIFEST_NAME))

    def test_another_configuration_is_recorded_elsewhere(self):
        config = copy.deepcopy(self.config)
        for row in config["startingSets"][1:]:
            row["initialControllerSlots"] += 1
            row["maxOrdinaryControllerSlots"] += 1
        path = self.folder / "config.json"
        path.write_text(json.dumps(config, ensure_ascii=False), "utf-8")
        with self.assertRaisesRegex(ValueError, "does not start as its set does"):
            self.record(FakeSimulator(self.by_name), config=path)
        moved = {name: {**t, "configSha256": pack.delivery.sha(path), "startSlots": t["startSlots"] + (t["startingSetId"] != "std")} for name, t in self.by_name.items()}
        listed = self.record(FakeSimulator(moved), config=path)
        self.assertEqual(pack.delivery.sha(path), listed["configSha256"])
        self.assertNotEqual(listed["configSha256"], evidence.load(ROOT / replay.BALANCE / replay.MANIFEST_NAME)["configSha256"])
        with self.assertRaises(ValueError):
            recorder.check(ROOT, CONFIG, self.folder / "out")

    def test_nothing_is_written_when_a_seed_is_missing_or_two_recordings_differ(self):
        with self.assertRaisesRegex(ValueError, "D1_oct_main: none of the .* raise --max-seeds"):
            self.record(FakeSimulator(self.by_name, unusable=["D1_oct_main"]))
        with self.assertRaisesRegex(ValueError, "D3_std_main: two recordings"):
            self.record(FakeSimulator(self.by_name, change_second="D3_std_main"))
        lost = {**self.by_name, "D1_std_main": {**self.by_name["D1_std_main"], "configSha256": "0" * 64}}
        with self.assertRaisesRegex(ValueError, "another configuration"):
            self.record(FakeSimulator(lost))
        self.assertFalse((self.folder / "out").exists())

    def test_changed_extra_or_stale_files_are_found(self):
        out = self.folder / "out"
        self.record(FakeSimulator(self.by_name))
        recorder.check(ROOT, CONFIG, out)
        path = out / replay.trace_file("D1_gold_through-three")
        original = path.read_bytes()
        path.write_bytes(original + b"\n")
        with self.assertRaisesRegex(ValueError, "differs from the files"):
            recorder.check(ROOT, CONFIG, out)
        path.write_bytes(original)
        (out / "p117_D1_blue_through-three.json").write_bytes(original)
        with self.assertRaisesRegex(ValueError, "belong to no route"):
            recorder.check(ROOT, CONFIG, out)
        (out / "p117_D1_blue_through-three.json").unlink()
        diff = evidence.load(out / replay.DIFF_NAME)
        (out / replay.DIFF_NAME).write_text(json.dumps({**diff, "changes": diff["changes"][1:]}), "utf-8")
        with self.assertRaisesRegex(ValueError, "differences is stale"):
            recorder.check(ROOT, CONFIG, out)

    def test_first_seed_option(self):
        self.assertEqual(("D1_std_main", 6000), recorder.seed_option("D1_std_main=6000"))
        for value in ("D1_blue_main=5000", "D1_std_main", "D1_std_main=-1", "D1_std_main=4294967296"):
            with self.assertRaises(recorder.argparse.ArgumentTypeError):
                recorder.seed_option(value)


if __name__ == "__main__":
    unittest.main()
