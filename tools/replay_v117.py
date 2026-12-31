"""V1.1.7: replay the nine recorded runs in the packaged Windows player and verify what it reports.

The runs are recorded by tools/v117_record_traces.py (evidence/v117/balance/).
python tools/replay_v117.py --release --out evidence/v117/replays/final

The checks of texts, score details and the player log are those of tools/replay_v116.py. New for p1.1.7: how the run started
(kinds and number of dice, trait, a trait takes no slot) and that the eight-sided dice really rolled and scored 7 and 8.
"""
import argparse
import hashlib
import json
import re
import shutil
import subprocess
import tempfile
import zipfile
from pathlib import Path

from PIL import Image

if __package__:
    from . import package_v117 as pack
    from .replay_v116 import (DIFFICULTIES, MENU_PAGES, PHASE_LABEL, PLAY_PAGES, PURCHASES, SHOP_PICKERS, WINDOW_SIZE,
                              check_player_log, milestones, theme_schedule, trace_difficulty)
    from .replay_v116 import check_frame_text as check_frame_text_v116
else:
    import package_v117 as pack
    from replay_v116 import (DIFFICULTIES, MENU_PAGES, PHASE_LABEL, PLAY_PAGES, PURCHASES, SHOP_PICKERS, WINDOW_SIZE,
                             check_player_log, milestones, theme_schedule, trace_difficulty)
    from replay_v116 import check_frame_text as check_frame_text_v116

evidence = pack.delivery.evidence
ref = evidence.ref
THEMES = pack.PLAYER_THEMES
WINDOWS = pack.TOP + "-win-x64.zip"
STARTING_SETS = tuple(evidence.SET_TRAITS)
BALANCE = Path(f"evidence/{pack.LINE}/balance")
CACHE = f"artifacts/cache/{pack.LINE}/replay"
INDEX_SCHEMA = pack.LINE + "-replay-index-1"
MARKS = ("d8-bought", "face-upgraded", "d8-face-upgraded", "d8-rolled-7", "d8-rolled-8", "d8-scored-7", "d8-scored-8")
START_FIELDS = ("startDiceKinds", "startTraitId", "startSlots", "startSlotsUsed", "startCards")

# The release routes in the order they are recorded and replayed: tier, starting set, how far, and the conditions the recording
# must meet (names of BalanceSim `seeds --need`). `won` is the end of the main line, `plain-opening` lets the settlement tests
# of PlayMode play the first three stages of the same recording.
ROUTES = (
    ("D1", "std", "main", ("won", "plain-opening")),
    ("D3", "std", "main", ("won",)),
    ("D1", "std", "endless", ("won", "merge-full", "diamond-upgrade")),
    ("D1", "oct", "main", ("won", "d8-bought", "d8-face-upgraded", "d8-rolled-7", "d8-rolled-8", "d8-scored-7", "d8-scored-8")),
    ("D1", "red", "through-three", ()),
    ("D1", "elite", "through-three", ()),
    ("D1", "ladder", "through-three", ()),
    ("D1", "pairs", "through-three", ()),
    ("D1", "gold", "through-three", ()),
)


def route_name(tier, starting_set, route):
    return f"{tier}_{starting_set}_{route}"


PREFIX = "p" + pack.VERSION[1:].replace(".", "")  # p117: the rules the recordings are of


def trace_file(name):
    return f"{PREFIX}_{name}.json"


DIFF_NAME = PREFIX + "_config_diff.json"
MANIFEST_NAME = PREFIX + "_traces.json"
DIFF = BALANCE / DIFF_NAME
RELEASE_TRACES = tuple(BALANCE / trace_file(route_name(*row[:3])) for row in ROUTES)
BASE = "fc8c471b0f37635d8a60faafab8164af33099dbf"  # p1.1.6-rc.1 as shipped
BASE_SHA256 = "c964283a0d4e4fa79f1396bf35549d92f6c3affc796a756d5c2109d2f5971f76"


def config_diff(root, config=None):
    """Every value of the configuration that differs from the release before (BASE), under JSON pointers. A missing key is
    distinguished from a null."""
    old = subprocess.check_output(["git", "show", BASE + ":" + pack.delivery.CONFIG], cwd=root)
    if hashlib.sha256(old).hexdigest() != BASE_SHA256:
        raise ValueError("The baseline differs from its release hash")
    new = (config or root / pack.delivery.CONFIG).read_bytes()
    rows = []
    absent = object()

    def compare(path, a, b):
        if isinstance(a, dict) and isinstance(b, dict):
            for k in sorted(a.keys() | b.keys()):
                compare(path + "/" + k.replace("~", "~0").replace("/", "~1"), a.get(k, absent), b.get(k, absent))
        elif isinstance(a, list) and isinstance(b, list) and len(a) == len(b):
            for i, (left, right) in enumerate(zip(a, b)):
                compare(path + "/" + str(i), left, right)
        elif type(a) is not type(b) or a != b:
            row = {"path": path}
            if a is not absent:
                row["before"] = a
            if b is not absent:
                row["after"] = b
            rows.append(row)

    compare("", json.loads(old), json.loads(new))
    return {"baselineCommit": BASE, "beforeSha256": BASE_SHA256, "afterSha256": hashlib.sha256(new).hexdigest(),
            "changes": rows}


def expected_start(config, starting_set):
    """How the configuration says a run of this set starts, in the fields a trace and the player's report have."""
    row = next(s for s in config["startingSets"] if s["id"] == starting_set)
    return {"startDiceKinds": [evidence.die_kind(d) for d in row["dice"]], "startTraitId": row.get("traitControllerId") or "",
            "startSlots": row["initialControllerSlots"], "startSlotsUsed": 0, "startCards": len(row.get("startControllerIds") or [])}


def trait_name(config, starting_set):
    trait = expected_start(config, starting_set)["startTraitId"]
    return next(c["displayName"] for c in config["controllers"] if c["id"] == trait) if trait else ""


def marks(trace):
    return [f"{i}:{mark}" for i, step in enumerate(trace["steps"]) for mark in step.get("marks", [])]


def validated_trace(path, config=None):
    """A complete recording of `trace --w9 --full`. With `config` (its parsed content) the start is compared with it as well."""
    trace = pack.delivery.read_json(path)
    steps = trace.get("steps", [])
    if (trace.get("configVersion") != pack.VERSION or not isinstance(steps, list) or len(steps) < 2
            or any(not isinstance(step, dict) for step in steps) or steps[0].get("kind") != "NewRun"
            or type(trace.get("seed")) is not int or not 0 <= trace["seed"] <= 0xffffffff
            or steps[0].get("seed") != trace["seed"] or not re.fullmatch("[a-f0-9]{64}", trace.get("configSha256", ""))):
        raise ValueError(f"Expected a validated {pack.VERSION} trace (BalanceSim trace --w9 --full)")
    if (trace_difficulty(trace) not in DIFFICULTIES or trace.get("difficultyId") != trace_difficulty(trace)
            or trace.get("startingSetId") not in STARTING_SETS or trace["startingSetId"] != (steps[0].get("startingSetId") or "std")
            or (trace["startingSetId"] != "std" and trace_difficulty(trace) != "D1")):
        raise ValueError("Invalid NewRun difficulty or starting set")
    if (any(key not in trace for key in START_FIELDS) or trace["startTraitId"] != evidence.SET_TRAITS[trace["startingSetId"]]
            or not trace["startDiceKinds"] or not set(trace["startDiceKinds"]) <= set(evidence.DIE_KINDS)
            or (trace["startSlotsUsed"], trace["startCards"]) != (0, 0) or trace["startSlots"] < 1
            or config is not None and {key: trace[key] for key in START_FIELDS} != expected_start(config, trace["startingSetId"])):
        raise ValueError("The recorded run does not start as its set does (dice, trait, card slots)")
    terminal = trace.get("terminalPhase")
    route = trace.get("route")
    if (terminal not in {"main": ("RunWon", "RunFailed"), "through-three": ("StagePreview",),
                         "endless": ("EndlessEnded",)}.get(route, ())
            or steps[-1].get("phase") != terminal or steps[-1].get("stage") != trace.get("finalStage")
            or type(trace.get("endlessStoppedAt")) is not int):
        raise ValueError("Trace does not end at the declared checkpoint")
    check_capture_labels(trace, terminal, route)
    check_steps(trace, terminal, route)
    return trace


def check_capture_labels(trace, terminal, route):
    labels = trace.get("captureLabels")
    if (not isinstance(labels, list) or labels[:len(MENU_PAGES)] != list(MENU_PAGES)
            or not all(isinstance(label, str) and re.fullmatch(r"[A-Za-z0-9-]+", label) for label in labels)
            or len(set(labels)) != len(labels) or not labels[-2].startswith(terminal + "-")
            or labels[-1] != "final-" + terminal or type(trace.get("finalStage")) is not int or trace["finalStage"] < 3):
        raise ValueError("Missing Core replay capture sequence or final stage; regenerate with --full")
    supplemental = set(MENU_PAGES) | set(SHOP_PICKERS) | {
        "pause", "play-pending", "play-locked", "play-scoring", "score-details", "score-steps", "loot", *PURCHASES, "endless-entry"}
    if (any(label not in supplemental and not PHASE_LABEL.fullmatch(label) for label in labels[:-1])
            or [label for label in labels[:-2] if label.startswith(("RunWon-", "RunFailed-", "EndlessEnded-"))]
               != (["RunWon-boss"] if route == "endless" else [])
            or any(label not in labels for label in (*PLAY_PAGES, "score-details", "score-steps"))
            or labels.index("score-details") <= labels.index("play-scoring")
            or labels.index("score-steps") != labels.index("score-details") + 1
            or [labels.index(label) for label in PLAY_PAGES] != sorted(labels.index(label) for label in PLAY_PAGES)
            or labels.index("pause") != labels.index("HandReady-normal") + 1
            or labels[labels.index("Shop-normal") + 1:labels.index("Shop-normal") + 3] != list(SHOP_PICKERS)
            or labels.index("loot") != labels.index("Shop-boss") + 1):
        raise ValueError("Missing or misordered page, play state, settlement or boss loot")
    events = [v.partition(":")[2] for v in milestones(trace)]
    if [v for v in labels if v in (*PURCHASES, "endless-entry")] != list(dict.fromkeys(events)):
        raise ValueError("Missing or unexpected milestone capture")


def check_steps(trace, terminal, route):
    steps, labels = trace["steps"], trace["captureLabels"]
    kinds = [step.get("kind") for step in steps]
    if (not {"StartStage", "Roll", "ConfirmLocks", "Submit", "Continue", "LeaveShop"}.issubset(kinds)
            or kinds.count("NewRun") != 1 or set(kinds) & {"ApplyDebugScene", "DebugEndlessStage"}
            or not any(step.get("dieIds") for step in steps if step.get("kind") == "ConfirmLocks")):
        raise ValueError("Playback needs real stage, selected dice, submission, settlement and shop commands")
    senders = {"d8-bought": {"Buy"}, "face-upgraded": {"Buy", "CustomDieUpgrade"}, "d8-face-upgraded": {"Buy", "CustomDieUpgrade"},
               "d8-rolled-7": {"Roll"}, "d8-rolled-8": {"Roll"}, "d8-scored-7": {"Submit"}, "d8-scored-8": {"Submit"}}
    for i, step in enumerate(steps):
        found = step.get("marks", [])
        if (not re.fullmatch("[a-f0-9]{64}", step.get("stateHash", "")) or type(step.get("stage")) is not int
                or not isinstance(step.get("phase"), str) or not step["phase"]
                or ("purchase" in step and (step["purchase"] not in PURCHASES or step["kind"] != "Buy"
                                            or not step.get("offerId") or step["phase"] != "Shop"))):
            raise ValueError(f"Unbound Core state or purchase at step {i}")
        if (not isinstance(found, list) or ("marks" in step and not found) or len(set(found)) != len(found)
                or any(step["kind"] not in senders.get(mark, ()) for mark in found)):
            raise ValueError(f"Unknown or misplaced mark at step {i}")
    if (steps[0]["phase"] != "StagePreview" or steps[0]["stage"] != 1
            or [s["stage"] for s in steps if s["kind"] == "StartStage"] !=
               list(range(1, 4 if route == "through-three" else 1 + trace["finalStage"]))
            or not any(s["stage"] == 3 and s["phase"] == "Shop" and s["kind"] == "Continue" for s in steps)):
        raise ValueError("Missing stage starts or first boss clear")
    if (route == "through-three" and (trace["finalStage"] != 4 or kinds[-1] != "LeaveShop")
            or terminal == "RunWon" and trace["finalStage"] != 24
            or kinds.count("EnterEndless") != int(route == "endless")
            or route != "endless" and trace["endlessStoppedAt"] != 0):
        raise ValueError("Invalid route length or endpoint")
    if route == "endless":
        enter = kinds.index("EnterEndless")
        if (steps[enter - 1]["phase"] != "RunWon" or steps[enter]["phase"] != "Shop"
                or steps[enter]["stage"] != 24 or trace["endlessStoppedAt"] < 1
                or trace["finalStage"] != 24 + trace["endlessStoppedAt"]
                or labels.index("endless-entry") != labels.index("RunWon-boss") + 1):
            raise ValueError("Endless route needs a main win, the final shop and the exact stopping stage")


def met_conditions(trace):
    """What a recording shows, in the names of `seeds --need` (plain-opening is the recorder's own and is not derived here)."""
    has = {step["purchase"] for step in trace["steps"] if step.get("purchase")} | {m.partition(":")[2] for m in marks(trace)}
    if trace["terminalPhase"] in ("RunWon", "EndlessEnded"):
        has.add("won")
    return has


def require_routes(traces):
    """The nine recordings are exactly the release routes, in order, and each shows what it is recorded for."""
    if [(trace_difficulty(t), t["startingSetId"], t["route"]) for t in traces] != [row[:3] for row in ROUTES]:
        raise ValueError("The release needs its nine recorded routes in order: " + ", ".join(route_name(*r[:3]) for r in ROUTES))
    for trace, (*key, need) in zip(traces, ROUTES):
        missing = set(need) - {"plain-opening"} - met_conditions(trace)
        if missing:
            raise ValueError(f"{route_name(*key)} does not show: " + ", ".join(sorted(missing)))


def unlock_record(difficulty, starting_set):
    """The records a player would need to start this run, as p1.1.6 wrote them: the reader of p1.1.7 also has to carry them
    over. RULES_DELTA v117 4-f, 4-g: tier n of the standard set opens with its tier n - 1, and the six other sets open with
    any cleared tier of the standard set. The first tier of the standard set needs nothing: None."""
    before = DIFFICULTIES.index(difficulty) if starting_set == "std" else 1
    if not before:
        return None
    sets = {name: {"highestDifficultyCleared": before if name == "std" else 0, "endless": {}}
            for name in ("std", "red", "blue", "ladder", "elite", "crowd")}
    record = {"schema": 2, "historicalHighestHandScore": "0", "highestDifficultyCleared": before, "sets": sets}
    return json.dumps(record, separators=(",", ":")) + "\n"


def prepare_saves(directory, difficulty, starting_set):
    saves = directory / "saves"
    saves.mkdir()
    record = unlock_record(difficulty, starting_set)
    if record:
        (saves / "formal-records.json").write_bytes(record.encode("utf-8"))


# ids of p1.1.7 that no player text may show: faces of an eight-sided die, kinds of dice, starting sets, a trait's source id.
NEW_IDS = (("die face ID", re.compile(r"(?<![A-Za-z0-9_])E0[1-8](?![A-Za-z0-9_])")),
           ("die kind ID", re.compile(r"(?<![A-Za-z0-9_])d[68](?![A-Za-z0-9_])")),
           ("starting set ID", re.compile(r"(?<![A-Za-z0-9_])(?:" + "|".join(STARTING_SETS) + r")(?![A-Za-z0-9_])")),
           ("trait source ID", re.compile(r"(?<![A-Za-z0-9_])TRAIT(?![A-Za-z0-9_])")))


def check_frame_text(root, tour, names, theme):
    count = check_frame_text_v116(root, tour, names, theme)
    for image, frame in zip(names, tour["textFrames"]):
        for field in frame["fields"]:
            for rule, pattern in NEW_IDS:
                if pattern.search(field["text"]):
                    raise ValueError(f"{rule} in player text: {theme}/{image} {field['path']}: {field['text']}")
    return count


def frame_text(tour, label):
    frames = [f for f in tour["textFrames"] if f["image"].partition("-")[2] == label + ".png"]
    if len(frames) != 1:
        raise ValueError("Missing the page " + label)
    return ["".join(field["text"].split()) for field in frames[0]["fields"]]


def check_start(tour, trace, config):
    """The start of the run as the player held it and as its pages showed it, and the marks of the eight-sided dice."""
    expected = expected_start(config, trace["startingSetId"])
    actual = {key: tour.get(key) for key in START_FIELDS}
    if actual != expected or actual != {key: trace[key] for key in START_FIELDS}:
        raise ValueError(f"Replay started differently: expected {expected}, got {actual}")
    name = trait_name(config, trace["startingSetId"])
    if tour.get("traitCard") != name or (name not in tour.get("newRunTrait", "")) or bool(tour.get("newRunTrait")) != bool(name):
        raise ValueError(f"The trait shown is not {name or '(none)'}: {tour.get('newRunTrait')!r}, {tour.get('traitCard')!r}")
    for label in ("new-run", "HandReady-normal") if name else ():
        if not any(name in text for text in frame_text(tour, label)):
            raise ValueError(f"The trait {name} is not printed on the page {label}")
    used, slots = tour.get("shopSlotsUsed"), tour.get("shopSlots")
    if (type(used) is not int or type(slots) is not int or not 0 <= used <= slots or slots < expected["startSlots"]
            or not re.search(rf"(?<!\d){used}/{slots}(?!\d)", tour.get("shopCapacity", ""))):
        raise ValueError(f"The first shop does not show the card slots in use: {tour.get('shopCapacity')!r}")
    if tour.get("marks") != marks(trace):
        raise ValueError("The eight-sided dice did something else than in the recording")
    return {**expected, "trait": name, "shopCapacity": tour["shopCapacity"], "marks": tour["marks"]}


def check_outcomes(tour, trace):
    tier = DIFFICULTIES.index(trace_difficulty(trace))
    starting_set = trace["startingSetId"]
    cleared = trace["terminalPhase"] in ("RunWon", "EndlessEnded")
    expected = {
        "clearedTierBefore": tier if starting_set == "std" else 1,
        "clearedTierAfter": tier + int(cleared) if starting_set == "std" else 1,
        "setTierBefore": tier, "setTierAfter": tier + int(cleared),
        "endlessStoppedAt": trace["endlessStoppedAt"], "endlessRecord": max(0, trace["endlessStoppedAt"] - 1),
        "difficultyId": trace_difficulty(trace), "startingSetId": starting_set,
        "route": trace["route"], "milestones": milestones(trace),
    }
    for key, value in expected.items():
        if type(tour.get(key)) is not type(value) or tour[key] != value:
            raise ValueError(f"Replay {key} differs: expected {value!r}, got {tour.get(key)!r}")
    if tour.get("stateHashes") != [s["stateHash"] for s in trace["steps"]]:
        raise ValueError("Windows step hashes differ from the Core trace")
    return expected


def check_title_atlas(tour, theme):
    atlas = {key: tour.get("titleAtlas" + key) for key in
             ("Format", "Readable", "Width", "Height", "MipCount", "TextureBytes", "RuntimeBytes")}
    sizes = ("Width", "Height", "MipCount", "TextureBytes", "RuntimeBytes")
    if (type(atlas["Readable"]) is not bool or not isinstance(atlas["Format"], str)
            or any(type(atlas[key]) is not int or atlas[key] < 0 for key in sizes)):
        raise ValueError("Invalid Windows title atlas measurement: " + theme)
    if theme in pack.THEMES:
        if not atlas["Format"].strip() or any(atlas[key] == 0 for key in sizes[:-1]):
            raise ValueError("Missing Windows title atlas measurement: " + theme)
        # RuntimeBytes is the Unity profiler counter. A release player may report zero when it is unavailable.
        atlas["RuntimeBytesStatus"] = "reported" if atlas["RuntimeBytes"] else "unavailable"
    elif atlas["Format"] or atlas["Readable"] or any(atlas[key] for key in sizes):
        raise ValueError("Unexpected theme-specific title atlas: " + theme)
    else:
        atlas["RuntimeBytesStatus"] = "noTitleAtlas"
    return atlas


def check_pictures(root, theme, directory, names, trace):
    pictures = []
    # The terminal phase and final-* consciously show the same result; Shop-boss can be the loot picker.
    # Compare genuinely different page types, including the modals and live interaction captures.
    different = set(MENU_PAGES) | set(SHOP_PICKERS) | {
        "pause", "play-pending", "play-locked", "play-scoring", "score-details", "score-steps", "HandReady-normal", "Shop-normal",
        "StageSettlement-normal", "loot", *PURCHASES, "endless-entry", trace["captureLabels"][-1]}
    visible_pages = set()
    for name, label in zip(names, trace["captureLabels"]):
        path = directory / name
        if Path(name).name != name or not name.endswith(".png"):
            raise ValueError("Unexpected screenshot name")
        with Image.open(path) as img:
            if img.format != "PNG" or img.size != WINDOW_SIZE:
                raise ValueError("Screenshot dimensions differ from actual GameView: " + name)
            img.verify()
        with Image.open(path) as img:
            frame = img.convert("RGB")
            if all(low == high for low, high in frame.getextrema()):
                raise ValueError("Uniform screenshot: " + name)
            if label in different:
                pixels = pack.digest(frame.tobytes())
                if pixels in visible_pages:
                    raise ValueError("Different pages must show different frames: " + theme + "/" + name)
                visible_pages.add(pixels)
        pictures.append(ref(root, path))
    return pictures


def check_run(root, theme, directory, proof, trace_path, trace, data_path):
    # The release capture entry point writes its replay report as tour.json.
    raw = directory / "tour.json"
    log = directory / "Player.log"
    tour = pack.delivery.read_json(raw)
    identity = proof["identity"]
    steps = len(trace["steps"]) - 1
    if (tour.get("schema") != "v11-windows-replay-1" or tour.get("status") != "completed" or tour.get("error") != ""
            or tour.get("theme") != theme or tour.get("buildGuid") != proof["buildGuid"]
            or tour.get("unityVersion") != identity["unityEditorVersion"] or trace["configSha256"] != identity["contentConfigSha256"]
            or tour.get("rulesVersion") != pack.VERSION or tour.get("rulesVersion") != identity["contentConfigVersion"]
            or tour.get("artVersion") != pack.delivery.ART_VERSION or tour.get("artVersion") != identity["artVersion"]
            or json.loads(tour["buildIdentity"]) != identity or tour.get("isEditor") is not False
            or tour.get("platform") != "WindowsPlayer" or tour.get("traceSha256") != pack.delivery.sha(trace_path)
            or Path(tour["playerDataPath"]).as_posix().casefold() != data_path.replace("\\", "/").casefold()
            or tour.get("terminalPhase") != trace["terminalPhase"] or tour.get("traceSteps") != steps
            or tour.get("stepsSent") != steps or tour.get("logErrors") != 0 or tour.get("finalStage") != trace["finalStage"]):
        raise ValueError("Actual theme, player identity, logs or completed trace differs: " + theme)
    outcomes = check_outcomes(tour, trace)
    title_atlas = check_title_atlas(tour, theme)
    check_player_log(log, theme)
    names = tour["images"]
    if names != [f"{i:02d}-{label}.png" for i, label in enumerate(trace["captureLabels"])]:
        raise ValueError("Windows screenshots differ from phases reached by the Core replay: " + theme)
    if (tour.get("screenWidth"), tour.get("screenHeight")) != WINDOW_SIZE:
        raise ValueError("Windows replay did not run in the requested 1920x1080 window: " + theme)
    text_count = check_frame_text(root, tour, names, theme)
    start = check_start(tour, trace, pack.delivery.read_json(root / pack.delivery.CONFIG))
    return {"theme": theme, "exitCode": 0, "report": ref(root, raw), "playerLog": ref(root, log),
            "images": check_pictures(root, theme, directory, names, trace), "textFieldCount": text_count, "steps": steps,
            "terminalPhase": tour["terminalPhase"], "titleAtlas": title_atlas, "start": start, **outcomes}


def frozen_inputs(root, commit):
    """The exact trace and configuration difference bytes tracked at the player build's source commit."""
    if not re.fullmatch(r"[0-9a-f]{40}", commit):
        raise ValueError("Expected a full frozen source commit for the replays")
    files = []
    for path in (*RELEASE_TRACES, DIFF):
        raw = subprocess.check_output(["git", "show", commit + ":" + path.as_posix()], cwd=root)
        files.append({"path": path.as_posix(), "sha256": hashlib.sha256(raw).hexdigest()})
    return files


def check_config_diff(root):
    if pack.delivery.read_json(root / DIFF) != config_diff(root):
        raise ValueError("The list of configuration differences is stale; run the recorder of this release")


def verify_index(root, index_path, proof, *, release=False):
    index = pack.delivery.read_json(index_path)
    groups = index.get("traces")
    if (index.get("schema") != INDEX_SCHEMA or index.get("windowsPackageSha256") != proof["sha256"]
            or index.get("sourceCommit") != proof["identity"]["sourceCommit"] or index.get("buildGuid") != proof["buildGuid"]
            or index.get("verifiedExtractedFiles") != proof["members"]
            or index.get("configDiff") != ref(root, root / DIFF)
            or not isinstance(groups, list) or not groups):
        raise ValueError("Incomplete or stale Windows replay index")
    if release and [group["trace"] for group in groups] + [index["configDiff"]] != frozen_inputs(root, index["sourceCommit"]):
        raise ValueError("Release replay index must bind the nine frozen traces and the configuration differences in order")
    config = pack.delivery.read_json(root / pack.delivery.CONFIG)
    inputs = []
    for group in groups:
        trace_path = pack.contained(root, group["trace"]["path"])
        if ref(root, trace_path) != group["trace"]:
            raise ValueError("Replay command trace has changed")
        inputs.append((trace_path, validated_trace(trace_path, config)))
    if release:
        require_routes([trace for _, trace in inputs])
        check_config_diff(root)
    schedules = theme_schedule([trace for _, trace in inputs])
    for number, (group, (trace_path, trace), themes) in enumerate(zip(groups, inputs, schedules), 1):
        folder = index_path.parent / f"trace-{number:02d}"
        if (group.get("difficultyId") != trace_difficulty(trace)
                or [row["theme"] for row in group["runs"]] != list(themes)):
            raise ValueError(f"Incomplete or stale Windows replay theme group: {folder.name}")
        menus = set()
        for row in group["runs"]:
            theme = row["theme"]
            if check_run(root, theme, folder / theme, proof, trace_path, trace, index["playerDataPath"]) != row:
                raise ValueError(f"Changed Windows run evidence: {folder.name}/{theme}")
            with Image.open(pack.contained(root, row["images"][0]["path"])) as img:
                pixels = pack.digest(img.convert("RGB").tobytes())
            if pixels in menus:
                raise ValueError("Two different themes produced identical menu pixels: " + theme)
            menus.add(pixels)
    return ref(root, index_path)


def check_receipt(archive_path, proof):
    if archive_path.stat().st_size != proof["bytes"] or pack.delivery.sha(archive_path) != proof["sha256"]:
        raise ValueError("Windows ZIP differs from package receipt")
    if proof["members"] != len(proof["files"]) or proof["package"] != WINDOWS or proof["platform"] != "windows":
        raise ValueError("Invalid Windows package receipt")


def extract_verified(archive_path, proof, directory):
    check_receipt(archive_path, proof)
    expected = proof["files"]
    with zipfile.ZipFile(archive_path) as z:
        names = z.namelist()
        if len(names) != len(set(n.casefold() for n in names)) or set(names) != set(expected):
            raise ValueError("Windows archive contains duplicate or unexpected members")
        for name in names:
            if not name.startswith(pack.TOP + "/") or "\\" in name or ":" in name or any(p in ("", ".", "..") for p in name.split("/")):
                raise ValueError("Unexpected ZIP path: " + name)
            path = pack.contained(directory, name)
            path.parent.mkdir(parents=True, exist_ok=True)
            with z.open(name) as src, path.open("xb") as dst:
                shutil.copyfileobj(src, dst, 1024 * 1024)
            if pack.delivery.sha(path) != expected[name]:
                raise ValueError("Extracted player file differs: " + name)
    exe = directory / pack.TOP / "DicePrototype.exe"
    if not exe.is_file():
        raise ValueError("Missing extracted Windows player")
    return exe


def reopen_verified(archive, proof, cache, name):
    """Resume only in the original verified extraction, with every byte rechecked."""
    if not re.fullmatch(r"v117-extracted-[a-z0-9_]+", name):
        raise ValueError("Unexpected extraction directory")
    folder = pack.contained(cache, name)
    if folder != cache / name or not folder.is_dir():
        raise ValueError("Windows replay resume extraction is missing")
    check_receipt(archive, proof)
    actual = {}
    for path in folder.rglob("*"):
        if path.is_symlink() or path.resolve() != path:
            raise ValueError("Indirect path in old extraction")
        if path.is_file():
            actual[path.relative_to(folder).as_posix()] = pack.delivery.sha(path)
    if actual != proof["files"] or pack.TOP + "/DicePrototype.exe" not in actual:
        raise ValueError("Extracted files changed since the interrupted replay")
    return folder / pack.TOP / "DicePrototype.exe"


def recover_run(root, prior, folder, saved, proof, trace_path, trace, data_path):
    # Do not reuse a tour merely because it wrote a report. Only recorded successes
    # (process exited 0, all checks passed) can be copied; retain every prior attempt.
    actual = check_run(root, prior.name, prior, proof, trace_path, trace, data_path)
    if actual != saved:
        raise ValueError("Changed replay evidence in checkpoint")
    for record in [actual["report"], actual["playerLog"], *actual["images"]]:
        src = pack.contained(root, record["path"])
        if src.parent != prior:
            raise ValueError("Unexpected checkpoint source")
        dst = folder / src.name
        shutil.copyfile(src, dst)
        if pack.delivery.sha(dst) != record["sha256"]:
            raise ValueError("Checkpoint copy differs from verified original")


def verified_package(root):
    """The receipt of the Windows package, checked against the gate and its build."""
    proof = pack.delivery.read_json(root / pack.PACKAGES / (WINDOWS + ".json"))
    build_path = pack.contained(root, proof["buildReport"]["path"])
    build = pack.delivery.read_json(build_path)
    gate = pack.delivery.read_json(root / pack.GATE)
    if (proof.get("schema") != pack.PACKAGE_SCHEMA or proof["buildGuid"] != build["buildGuid"]
            or proof["identity"] != pack.verify_gate(root, gate, build) or proof["buildReport"] != ref(root, build_path)):
        raise ValueError("Windows replay input differs from the gated package")
    return proof


# This script and every script of the repository it imports, directly or not; test_replay_v117 compares the list with a real import.
DRIVERS = ("replay_v116.py", "replay_v117.py", "package_v10.py", "package_v116.py", "package_v117.py", "v116_delivery.py", "v117_delivery.py",
           "v116_release_evidence.py", "v117_release_evidence.py", "v117_player_texts.py", "v11_build_report.py", "v11_macos_seal.py",
           "quality_check.py", "macos/v071/package_checks.py")


def driver_digests():
    """A run is resumed only by the scripts that began it."""
    here = Path(__file__).resolve().parent
    return {name: pack.delivery.sha(here / name) for name in DRIVERS}


def collect(root, trace_paths, out, timeout, *, release=False, resume=None):
    config = pack.delivery.read_json(root / pack.delivery.CONFIG)
    traces = [validated_trace(path, config) for path in trace_paths]
    if not traces:
        raise ValueError("At least one replay trace is required")
    if release:
        require_routes(traces)
    check_config_diff(root)
    trace_refs = [ref(root, path) for path in trace_paths]
    proof = verified_package(root)
    if release and trace_refs + [ref(root, root / DIFF)] != frozen_inputs(root, proof["identity"]["sourceCommit"]):
        raise ValueError("Release replay inputs differ from the frozen player source")
    if out.exists():
        index_path = out / "index.json"
        groups = pack.delivery.read_json(index_path).get("traces", []) if index_path.is_file() else []
        if [group["trace"] for group in groups] != trace_refs:
            raise FileExistsError("Existing replay output belongs to a different or incomplete run: " + str(out))
        return verify_index(root, index_path, proof, release=release)
    cache = root / CACHE
    cache.mkdir(parents=True, exist_ok=True)
    out.parent.mkdir(parents=True, exist_ok=True)
    archive = root / "Releases" / pack.RELEASE / WINDOWS
    identity = {"windowsPackageSha256": proof["sha256"], "buildGuid": proof["buildGuid"],
                "sourceCommit": proof["identity"]["sourceCommit"], "traces": trace_refs,
                "configDiff": ref(root, root / DIFF), "driverSha256": driver_digests()}
    prior = {}
    if resume is not None:
        if resume.parent != out.parent or not resume.name.startswith(out.name + ".attempt-"):
            raise ValueError("Expected a previous diagnostic folder beside --out")
        checkpoint = pack.delivery.read_json(cache / (resume.name + ".json"))
        if checkpoint["input"] != identity:
            raise ValueError("Cannot resume with different build, script, trace, or configuration")
        prior = checkpoint["runs"]
        exe = reopen_verified(archive, proof, cache, checkpoint["extraction"])
    else:
        exe = extract_verified(archive, proof, Path(tempfile.mkdtemp(prefix="v117-extracted-", dir=cache)))
    # Keep the extraction and verified checkpoints in the local cache. A failed run
    # can be investigated and resumed without changing its output directory.
    attempt = Path(tempfile.mkdtemp(prefix=out.name + ".attempt-", dir=out.parent))
    print("Replay output:", attempt.relative_to(root), flush=True)
    completed = {"input": identity, "extraction": exe.parent.parent.name, "runs": {}}
    checkpoint_path = cache / (attempt.name + ".json")

    def save_progress():
        temp = checkpoint_path.with_suffix(".tmp")
        temp.write_text(json.dumps(completed, ensure_ascii=False, indent=2), encoding="utf-8")
        temp.replace(checkpoint_path)

    save_progress()
    data_path = (exe.parent / "DicePrototype_Data").as_posix()
    groups = []
    for number, (trace_path, trace, trace_ref, themes) in enumerate(zip(trace_paths, traces, trace_refs, theme_schedule(traces)), 1):
        difficulty = trace_difficulty(trace)
        runs = []
        for theme in themes:
            key = f"trace-{number:02d}/{theme}"
            folder = attempt / key
            folder.mkdir(parents=True)
            if key in prior:
                print("Rechecking", key, flush=True)
                recover_run(root, resume / key, folder, prior[key], proof, trace_path, trace, data_path)
            else:
                print("Starting", key, trace_path.name, flush=True)
                prepare_saves(folder, difficulty, trace["startingSetId"])
                command = [str(exe), "-screen-fullscreen", "0", "-screen-width", "1920", "-screen-height", "1080",
                           "-logFile", str(folder / "Player.log"), "--art073-capture", str(folder),
                           "--art073-trace", str(trace_path), "--v11-replay-theme", theme]
                subprocess.run(command, cwd=exe.parent, timeout=timeout, check=True)
            runs.append(check_run(root, theme, folder, proof, trace_path, trace, data_path))
            completed["runs"][key] = runs[-1]
            save_progress()
            print("Verified", key, flush=True)
        groups.append({"trace": trace_ref, "difficultyId": difficulty, "runs": runs})
    index = {"schema": INDEX_SCHEMA, "windowsPackageSha256": proof["sha256"],
             "sourceCommit": proof["identity"]["sourceCommit"], "buildGuid": proof["buildGuid"],
             "playerDataPath": data_path, "verifiedExtractedFiles": proof["members"],
             "traces": groups, "configDiff": ref(root, root / DIFF)}
    target = attempt / "index.json"
    evidence.write_json(target, index)
    verify_index(root, target, proof, release=release)
    # Rebase the already verified references before publishing the directory in a single rename.
    for group in groups:
        for row in group["runs"]:
            for record in [row["report"], row["playerLog"], *row["images"]]:
                relative = pack.contained(root, record["path"]).relative_to(attempt)
                record["path"] = (out / relative).relative_to(root).as_posix()
    evidence.write_json(target, index)
    attempt.rename(out)
    return verify_index(root, out / "index.json", proof, release=release)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--trace", action="append", help="Diagnostic subset of traces, repeatable")
    mode.add_argument("--release", action="store_true", help="The nine release routes: the first tier in six themes, the others in the default one")
    mode.add_argument("--check-inputs", action="store_true", help="Check the nine recordings and the configuration differences; starts nothing")
    parser.add_argument("--out", help="New repository-relative evidence directory")
    parser.add_argument("--resume", help="Previous .attempt- directory for this --out and identical inputs")
    parser.add_argument("--timeout", type=float, default=7200, help="Seconds per full theme replay")
    args = parser.parse_args()
    if args.check_inputs:
        config = pack.delivery.read_json(pack.ROOT / pack.delivery.CONFIG)
        require_routes([validated_trace(pack.ROOT / path, config) for path in RELEASE_TRACES])
        check_config_diff(pack.ROOT)
        print(json.dumps([ref(pack.ROOT, pack.ROOT / path) for path in (*RELEASE_TRACES, DIFF)], indent=2))
        return
    if not args.out:
        parser.error("--out required for Player replays")
    if args.release:
        paths = [pack.ROOT / path for path in RELEASE_TRACES]
    else:
        paths = [pack.contained(pack.ROOT, path) for path in args.trace]
    print(json.dumps(collect(pack.ROOT, paths, pack.contained(pack.ROOT, args.out), args.timeout, release=args.release,
                             resume=pack.contained(pack.ROOT, args.resume) if args.resume else None)))


if __name__ == "__main__":
    main()
