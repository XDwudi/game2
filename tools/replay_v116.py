"""V1.1.6 W9, E07 and Q03. Verify full main runs, six openings and endless play.

Record with BalanceSim trace --full --w9 [--through-three | --endless].
python tools/replay_v116.py --release --out evidence/v116/replays/final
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
    from . import package_v116 as pack
else:
    import package_v116 as pack

THEMES = pack.PLAYER_THEMES
WINDOWS = pack.TOP + "-win-x64.zip"
WINDOW_SIZE = (1920, 1080)
MENU_PAGES = ("menu", "handbook", "settings", "new-run", "stage-preview")
SHOP_PICKERS = {
    "study114": ("指定升级", "StudyDetail114/StudyTitle114"),
    "custom-upgrade114": ("自选改造", "CustomDetail114/CustomTitle114"),
}
PLAY_PAGES = ("HandReady-normal", "pause", "Selecting-normal", "play-pending", "play-locked", "play-scoring",
              "StageSettlement-normal", "Shop-normal", *SHOP_PICKERS, "HandReady-boss", "StageSettlement-boss", "Shop-boss", "loot")
PHASE_LABEL = re.compile(r"(?:HandReady|Selecting|StagePreview|StageSettlement|Shop|RunWon|RunFailed|EndlessEnded)-(?:normal|pressure|boss)")
ERROR_LINE = re.compile(r"^\s*(?:Unhandled (?:exception|Exception)|(?:[\w.]+\.)?\w*Exception\s*:|"
                        r"Assertion failed\b|Crash!!!)", re.MULTILINE)
DIFFICULTIES = ("D1", "D2", "D3", "D4", "D5")
STARTING_SETS = ("std", "red", "blue", "ladder", "elite", "crowd")
PURCHASES = ("merge-full", "diamond-upgrade")
BALANCE = Path("evidence/v116/balance")
DIFF = BALANCE / "w9_config_diff.json"
RELEASE_TRACES = tuple(BALANCE / name for name in (
    "w9_D1_std_5000_main.json",
    "w9_D3_std_5000_main.json",
    "w9_D1_std_5347_endless.json",
    "w9_D1_red_5000_through-three.json",
    "w9_D1_blue_5000_through-three.json",
    "w9_D1_ladder_5000_through-three.json",
    "w9_D1_elite_5000_through-three.json",
    "w9_D1_crowd_5000_through-three.json",
))
BASE = "ad76e25c7f65a6156e31ab942a97bfde000feb8d"
BASE_SHA256 = "3f9df7c1842c2140c9869ee7290f5ed03fca8772122b2e67d9ac3ce48bbe3650"


def config_diff(root):
    """Lossless old/new values under JSON pointers. A missing key is distinguished from a null."""
    old = subprocess.check_output(["git", "show", BASE + ":" + pack.delivery.CONFIG], cwd=root)
    if hashlib.sha256(old).hexdigest() != BASE_SHA256:
        raise ValueError("The p1.1.5 baseline differs from its release hash")
    new = (root / pack.delivery.CONFIG).read_bytes()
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


def ref(root, path):
    return {"path": path.relative_to(root).as_posix(), "sha256": pack.delivery.sha(path)}


SCORE_FRACTION = r"[≈−-]?\s*\d[\d,]*\s*[/／]\s*\d[\d,]*"
# GameApp.Play11.FixedAction114 can compress the separator on the reroll label.
# Only a whole action caption or the binding field itself can carry the user's K.
ACTION_KEYS = {
    "Screen/Roll/Label": re.compile(r"(?:掷骰|重掷(?: · |·)剩 [0-9]+) \[K\]"),
    "Screen/Confirm/Label": re.compile(r"锁定(?: [1-9][0-9]* 颗)? \[K\]"),
    "Screen/Submit/Label": re.compile(r"提交(?: [1-9][0-9]* 颗)? \[K\]"),
}
BIND_KEY = re.compile(r"ModalLayer/Dialog/SettingsPage2/Viewport/Content/Bind(?:Roll|Lock|Submit|Clear|Handbook)/Label")


def player_text_patterns(root):
    # These captures show ordinary game pages. The separately accessible version page
    # and copyable diagnostic records have a different text contract.
    rules = pack.delivery.read_json(root / "tools/v11_text/glossary_rules.json")["rules"]
    config = pack.delivery.read_json(root / pack.delivery.CONFIG)
    ids = [re.escape(row["id"]) for group in ("handDefinitions", "colorDefinitions", "enchantments")
           for row in config[group]]
    checks = [(r["id"], re.compile(r["regex"])) for r in rules
              if r["id"] in {"dev-item-id", "dev-die-id", "dev-face-id", "dev-card-id",
                             "dev-variable", "dev-enum", "dev-version", "dev-exception"}]
    checks.extend([
        ("content ID", re.compile(r"(?<![A-Za-z0-9_])(?:[IOUB]\d{2}|L[1-7]|"
                                  r"(?:OFFER|STAGE|CYCLE|GIFT|RUN)_[A-Za-z0-9_]+)(?![A-Za-z0-9_])")),
        ("internal phase", re.compile(r"(?<![A-Za-z0-9_])(?:HandReady|StagePreview|Selecting|StageSettlement|"
                                      r"Shop|RunFailed|RunWon|EndlessEnded)(?![A-Za-z0-9_])")),
        ("config ID", re.compile(r"(?<![A-Za-z0-9_])(?:" + "|".join(ids) + r")(?![A-Za-z0-9_])")),
        ("art version", re.compile(r"(?<![A-Za-z0-9_])art\d+\.\d+\.\d+(?![A-Za-z0-9_])")),
        ("score fraction", re.compile(r"(?:×\s*(?:[\u3400-\u9fff]+\s+)?|倍率[：:]?\s*)" + SCORE_FRACTION)),
    ])
    return checks


# Committed score details use PlayerNumberFormat.Unlimited: grouped, unabridged decimal
# values, including a rounded value marked with ≈. The drawer and reader share one hand.
SCORE_VALUE = r"≈?[−-]?[0-9]+(?:,[0-9]{3})*(?:\.[0-9]{1,3})?"
SCORE_FORMULA = re.compile(rf"基础\s+{SCORE_VALUE}(?:\s+×\s+[^×=\n]+?\s+{SCORE_VALUE})+"
                           rf"\s*=\s*{SCORE_VALUE}（最后去掉小数）")
SCORE_STEP = re.compile(rf"[^：\n]+：\s*{SCORE_VALUE}\s+×\s+(?P<factor>{SCORE_VALUE})\s+→\s+{SCORE_VALUE}")


def check_score_focus(frame, theme, image, page):
    # Ordinary TMP export may include offscreen siblings. The recorder marks the exact TMP
    # whose glyphs it checked in the scroll viewport during this image's own capture.
    focus = frame.get("scoreFocus")
    if not isinstance(focus, dict) or not all(isinstance(focus.get(k), str) for k in ("path", "text", "handId")):
        raise ValueError(f"Missing same-frame score focus: {theme}/{image}")
    path, text, hand = focus["path"], focus["text"], focus["handId"]
    matching = [field["text"] for field in frame["fields"] if field["path"] == path]
    if matching != [text] or not re.fullmatch(r"H[0-9]{4,}", hand):
        raise ValueError(f"Score focus differs from its rendered field or hand: {theme}/{image} {path}")
    if page == "score-details":
        valid = (path.endswith("/ScoreDrawerTable/Viewport/Content/Formula") and SCORE_FORMULA.fullmatch(text.strip()))
    else:
        step = SCORE_STEP.fullmatch(text.strip())
        valid = (re.search(r"(?:^|/)ScoreDetail/Viewport/Content/GlobalStep(?:0|[1-9][0-9]*)$", path)
                 and step and step["factor"] != "1")
    if not valid:
        raise ValueError(f"Unexpected focused score field or value: {theme}/{image} {path}: {text}")
    return hand


def check_frame_text(root, tour, names, theme):
    checks = player_text_patterns(root)
    frames = tour.get("textFrames")
    if not isinstance(frames, list) or len(frames) != len(names):
        raise ValueError("Missing player text frames: " + theme)
    count = 0
    score_hands = {}
    for image, frame in zip(names, frames):
        if not isinstance(frame, dict) or frame.get("image") != image:
            raise ValueError(f"Player text frame differs from screenshot: {theme}/{image}")
        fields = frame.get("fields")
        if not isinstance(fields, list) or not fields:
            raise ValueError(f"Empty player text frame: {theme}/{image}")
        multiplier_rows = set()
        for field in fields:
            if not isinstance(field, dict) or not all(isinstance(field.get(key), str) and field[key].strip()
                                                     for key in ("path", "text")):
                raise ValueError(f"Invalid player text field: {theme}/{image}")
            parent, _, component = field["path"].rpartition("/")
            if component in ("Title", "Label", "Caption") and field["text"].strip().rstrip("：:").endswith("倍率"):
                multiplier_rows.add(parent)
        for field in fields:
            path, value = field["path"], field["text"]
            parent, _, component = path.rpartition("/")
            if (re.fullmatch(SCORE_FRACTION, value.strip()) and
                    (re.search(r"(?:^|/)(?:Multiplier|(?:Random)?Factor\d+|Formula|ReceiptFactors)(?:/|$)", path)
                     or parent in multiplier_rows and component in ("Value", "Amount"))):
                raise ValueError(f"score fraction in player text: {theme}/{image} {path}: {value}")
            if path in ACTION_KEYS and ACTION_KEYS[path].fullmatch(value):
                value = value.removesuffix(" [K]")
            elif value == "K" and BIND_KEY.fullmatch(path):
                value = ""
            for rule, pattern in checks:
                if pattern.search(value):
                    raise ValueError(f"{rule} in player text: {theme}/{image} {field['path']}: {field['text']}")
            count += 1
        page = re.fullmatch(r"[0-9]+-(score-details|score-steps)\.png", image)
        if page:
            score_hands[page[1]] = check_score_focus(frame, theme, image, page[1])
        label = image.partition("-")[2].removesuffix(".png")
        if label in SHOP_PICKERS:
            title, detail = SHOP_PICKERS[label]
            titles = [field["text"] for field in fields if field["path"] == "ModalLayer/Dialog/DialogTitle"]
            if (len(titles) != 1 or not re.fullmatch(title + r" · 本店还剩 [0-9]+ 次", titles[0])
                    or not any(field["path"] == "ModalLayer/Dialog/" + detail for field in fields)):
                raise ValueError(f"Missing rendered shop picker title or selected option: {theme}/{image}")
    if score_hands and (set(score_hands) != {"score-details", "score-steps"} or len(set(score_hands.values())) != 1):
        raise ValueError("Score drawer and step reader do not share a captured hand: " + theme)
    return count


def validated_trace(path):
    trace = pack.delivery.read_json(path)
    steps = trace.get("steps", [])
    if (trace.get("configVersion") != pack.VERSION or not isinstance(steps, list) or len(steps) < 2
            or any(not isinstance(step, dict) for step in steps) or steps[0].get("kind") != "NewRun"
            or type(trace.get("seed")) is not int or not 0 <= trace["seed"] <= 0xffffffff
            or steps[0].get("seed") != trace["seed"] or not re.fullmatch("[a-f0-9]{64}", trace.get("configSha256", ""))):
        raise ValueError("Expected a validated p1.1.6 trace (BalanceSim trace --w9 --full)")
    if (trace_difficulty(trace) not in DIFFICULTIES or trace.get("difficultyId") != trace_difficulty(trace)
            or trace.get("startingSetId") not in STARTING_SETS or trace["startingSetId"] != (steps[0].get("startingSetId") or "std")
            or (trace["startingSetId"] != "std" and trace_difficulty(trace) != "D1")):
        raise ValueError("Invalid NewRun difficulty or starting set for W9")
    terminal = trace.get("terminalPhase")
    route = trace.get("route")
    if (terminal not in {"main": ("RunWon", "RunFailed"), "through-three": ("StagePreview",),
                         "endless": ("EndlessEnded",)}.get(route, ())
            or steps[-1].get("phase") != terminal or steps[-1].get("stage") != trace.get("finalStage")
            or type(trace.get("endlessStoppedAt")) is not int):
        raise ValueError("Trace does not end at the declared W9 checkpoint")
    labels = trace.get("captureLabels")
    if (not isinstance(labels, list) or labels[:len(MENU_PAGES)] != list(MENU_PAGES)
            or not all(isinstance(label, str) and re.fullmatch(r"[A-Za-z0-9-]+", label) for label in labels)
            or len(set(labels)) != len(labels) or not labels[-2].startswith(trace["terminalPhase"] + "-")
            or labels[-1] != "final-" + trace["terminalPhase"] or type(trace.get("finalStage")) is not int
            or trace["finalStage"] < 3):
        raise ValueError("Missing Core replay capture sequence or final stage; regenerate with --full")
    supplemental = set(MENU_PAGES) | set(SHOP_PICKERS) | {
        "pause", "play-pending", "play-locked", "play-scoring", "score-details", "score-steps", "loot",
        *PURCHASES, "endless-entry"}
    if (any(label not in supplemental and not PHASE_LABEL.fullmatch(label) for label in labels[:-1])
            or [label for label in labels[:-2] if label.startswith(("RunWon-", "RunFailed-", "EndlessEnded-"))]
               != (["RunWon-boss"] if route == "endless" else [])
            or any(label not in labels for label in PLAY_PAGES)
            or "score-details" not in labels or "score-steps" not in labels
            or labels.index("score-details") <= labels.index("play-scoring")
            or labels.index("score-steps") != labels.index("score-details") + 1
            or [labels.index(label) for label in PLAY_PAGES] != sorted(labels.index(label) for label in PLAY_PAGES)
            or labels.index("pause") != labels.index("HandReady-normal") + 1
            or labels[labels.index("Shop-normal") + 1:labels.index("Shop-normal") + 3] != list(SHOP_PICKERS)
            or labels.index("loot") != labels.index("Shop-boss") + 1):
        raise ValueError("Missing or misordered F-THEME-02 page, play state, settlement or boss loot")
    kinds = [step.get("kind") for step in steps]
    if (not {"StartStage", "Roll", "ConfirmLocks", "Submit", "Continue", "LeaveShop"}.issubset(kinds)
            or kinds.count("NewRun") != 1 or set(kinds) & {"ApplyDebugScene", "DebugEndlessStage"}
            or not any(step.get("dieIds") for step in steps if step.get("kind") == "ConfirmLocks")):
        raise ValueError("F-THEME-02 playback needs real stage, selected dice, submission, settlement and shop commands")
    for i, step in enumerate(steps):
        if (not re.fullmatch("[a-f0-9]{64}", step.get("stateHash", "")) or type(step.get("stage")) is not int
                or not isinstance(step.get("phase"), str) or not step["phase"]
                or ("purchase" in step and (step["purchase"] not in PURCHASES or step["kind"] != "Buy"
                                            or not step.get("offerId") or step["phase"] != "Shop"))):
            raise ValueError(f"Unbound Core state or purchase at step {i}")
    if (steps[0]["phase"] != "StagePreview" or steps[0]["stage"] != 1
            or [s["stage"] for s in steps if s["kind"] == "StartStage"] !=
               list(range(1, 4 if route == "through-three" else 1 + trace["finalStage"]))
            or not any(s["stage"] == 3 and s["phase"] == "Shop" and s["kind"] == "Continue" for s in steps)):
        raise ValueError("Missing stage starts or first boss clear")
    events = [v.partition(":")[2] for v in milestones(trace)]
    if [v for v in labels if v in (*PURCHASES, "endless-entry")] != list(dict.fromkeys(events)):
        raise ValueError("Missing or unexpected W9 milestone capture")
    if (route == "through-three" and (trace["finalStage"] != 4 or kinds[-1] != "LeaveShop")
            or terminal == "RunWon" and trace["finalStage"] != 24
            or kinds.count("EnterEndless") != int(route == "endless")
            or route != "endless" and trace["endlessStoppedAt"] != 0):
        raise ValueError("Invalid W9 route length or endpoint")
    if route == "endless":
        enter = kinds.index("EnterEndless")
        if (steps[enter - 1]["phase"] != "RunWon" or steps[enter]["phase"] != "Shop"
                or steps[enter]["stage"] != 24 or trace["endlessStoppedAt"] < 1
                or trace["finalStage"] != 24 + trace["endlessStoppedAt"]
                or labels.index("endless-entry") != labels.index("RunWon-boss") + 1):
            raise ValueError("Endless route needs a main win, the final shop and the exact stopping stage")
    return trace


def trace_difficulty(trace):
    return trace["steps"][0].get("difficultyId", "D1")


def milestones(trace):
    return [f"{i}:" + (step.get("purchase") or "endless-entry") for i, step in enumerate(trace["steps"])
            if step.get("purchase") or step["kind"] == "EnterEndless"]


def require_routes(traces, required_wins):
    wins = {trace_difficulty(t) for t in traces if t["startingSetId"] == "std" and t["terminalPhase"] == "RunWon"}
    if not set(required_wins).issubset(wins):
        raise ValueError("Missing winning Windows replay for: " + ", ".join(sorted(set(required_wins) - wins)))
    if {t["startingSetId"] for t in traces} != set(STARTING_SETS):
        raise ValueError("Q03 needs all six starting sets through the first boss")
    if not any(t["terminalPhase"] == "EndlessEnded" for t in traces):
        raise ValueError("Q03 needs a win followed by endless play until failure")
    if not any(set(PURCHASES).issubset({s.get("purchase") for s in t["steps"]}) for t in traces):
        raise ValueError("Q03 needs a full shelf merge and a diamond upgrade in the same run")


def prepare_saves(directory, difficulty, starting_set):
    saves = directory / "saves"
    saves.mkdir()
    # The additional D1 sets unlock only after clearing standard D1. As in V115,
    # seed the isolated legacy record and let the actual Player migrate it.
    before = DIFFICULTIES.index(difficulty) if starting_set == "std" else 1
    if before:
        record = {"schema": 1, "historicalHighestHandScore": "0", "highestDifficultyCleared": before}
        (saves / "formal-records.json").write_bytes((json.dumps(record, separators=(",", ":")) + "\n").encode("utf-8"))


def theme_schedule(traces):
    full_matrix = next((i for i, trace in enumerate(traces) if trace_difficulty(trace) == "D1"
                        and trace["startingSetId"] == "std" and trace["terminalPhase"] == "RunWon"), None)
    return [THEMES if i == full_matrix else (THEMES[0],) for i in range(len(traces))]


def extract_verified(archive_path, proof, directory):
    if archive_path.stat().st_size != proof["bytes"] or pack.delivery.sha(archive_path) != proof["sha256"]:
        raise ValueError("Windows ZIP differs from package receipt")
    expected = proof["files"]
    if proof["members"] != len(expected) or proof["package"] != WINDOWS or proof["platform"] != "windows":
        raise ValueError("Invalid Windows package receipt")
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
                while chunk := src.read(1024 * 1024):
                    dst.write(chunk)
            if pack.delivery.sha(path) != expected[name]:
                raise ValueError("Extracted player file differs: " + name)
    exe = directory / pack.TOP / "DicePrototype.exe"
    if not exe.is_file():
        raise ValueError("Missing extracted Windows player")
    return exe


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


def check_player_log(log, theme):
    text = log.read_text(encoding="utf-8-sig", errors="replace")
    if not text.strip() or ERROR_LINE.search(text):
        raise ValueError("Empty player log or Unity exception: " + theme)
    if "表现降级为最终结果" in text:
        raise ValueError("Presentation fallback in Player.log for " + theme)
    for marker in ("W15_MISSING_ART ", "V11 missing theme title font: "):
        if marker in text:
            raise ValueError("Missing release art or title font in Player.log for " + theme + ": " + marker.strip())


def check_run(root, theme, directory, proof, trace_path, trace, data_path):
    # The release capture entry point writes its replay report as tour.json.
    raw = directory / "tour.json"
    log = directory / "Player.log"
    tour = pack.delivery.read_json(raw)
    steps = len(trace["steps"]) - 1
    if (tour.get("schema") != "v11-windows-replay-1" or tour.get("status") != "completed" or tour.get("error") != ""
            or tour.get("theme") != theme or tour.get("buildGuid") != proof["buildGuid"]
            or tour.get("unityVersion") != proof["identity"]["unityEditorVersion"]
            or trace["configSha256"] != proof["identity"]["contentConfigSha256"]
            or tour.get("rulesVersion") != pack.VERSION or tour.get("rulesVersion") != proof["identity"]["contentConfigVersion"]
            or tour.get("artVersion") != pack.delivery.ART_VERSION or tour.get("artVersion") != proof["identity"]["artVersion"]
            or json.loads(tour["buildIdentity"]) != proof["identity"] or tour.get("isEditor") is not False
            or tour.get("platform") != "WindowsPlayer" or tour.get("traceSha256") != pack.delivery.sha(trace_path)
            or Path(tour["playerDataPath"]).as_posix().casefold() != data_path.replace("\\", "/").casefold()
            or tour.get("terminalPhase") != trace["terminalPhase"] or tour.get("traceSteps") != steps
            or tour.get("stepsSent") != steps or tour.get("logErrors") != 0 or tour.get("finalStage") != trace["finalStage"]):
        raise ValueError("V116-Z03 actual theme, player identity, logs or completed trace differs: " + theme)
    outcomes = check_outcomes(tour, trace)
    title_atlas = {key: tour.get("titleAtlas" + key) for key in
                   ("Format", "Readable", "Width", "Height", "MipCount", "TextureBytes", "RuntimeBytes")}
    sizes = ("Width", "Height", "MipCount", "TextureBytes", "RuntimeBytes")
    if (type(title_atlas["Readable"]) is not bool or not isinstance(title_atlas["Format"], str)
            or any(type(title_atlas[key]) is not int or title_atlas[key] < 0 for key in sizes)):
        raise ValueError("Invalid Windows title atlas measurement: " + theme)
    if theme in pack.THEMES:
        if not title_atlas["Format"].strip() or any(title_atlas[key] == 0 for key in sizes[:-1]):
            raise ValueError("Missing Windows title atlas measurement: " + theme)
        # RuntimeBytes is the Unity profiler counter. A release player may report zero when it is unavailable.
        title_atlas["RuntimeBytesStatus"] = "reported" if title_atlas["RuntimeBytes"] else "unavailable"
    elif title_atlas["Format"] or title_atlas["Readable"] or any(title_atlas[key] for key in sizes):
        raise ValueError("Unexpected theme-specific title atlas: " + theme)
    else:
        title_atlas["RuntimeBytesStatus"] = "noTitleAtlas"
    check_player_log(log, theme)
    names = tour["images"]
    if names != [f"{i:02d}-{label}.png" for i, label in enumerate(trace["captureLabels"])]:
        raise ValueError("Windows screenshots differ from phases reached by the Core replay: " + theme)
    if (tour.get("screenWidth"), tour.get("screenHeight")) != WINDOW_SIZE:
        raise ValueError("Windows replay did not run in the requested 1920x1080 window: " + theme)
    text_count = check_frame_text(root, tour, names, theme)
    pictures = []
    # The terminal phase and final-* consciously show the same result; Shop-boss can be the loot picker.
    # Compare genuinely different page types, including the new modal and live interaction captures.
    different = set(MENU_PAGES) | set(SHOP_PICKERS) | {"pause", "play-pending", "play-locked", "play-scoring", "score-details", "score-steps",
                                   "HandReady-normal", "Shop-normal", "StageSettlement-normal", "loot", *PURCHASES,
                                   "endless-entry", trace["captureLabels"][-1]}
    key_pages = {name for name, label in zip(names, trace["captureLabels"]) if label in different}
    visible_pages = set()
    for name in names:
        if Path(name).name != name or not name.endswith(".png"):
            raise ValueError("Unexpected screenshot name")
        path = directory / name
        with Image.open(path) as img:
            if img.format != "PNG" or img.size != WINDOW_SIZE:
                raise ValueError("Screenshot dimensions differ from actual GameView: " + name)
            img.verify()
        with Image.open(path) as img:
            frame = img.convert("RGB")
            if all(low == high for low, high in frame.getextrema()):
                raise ValueError("Uniform screenshot: " + name)
            if name in key_pages:
                pixels = pack.digest(frame.tobytes())
                if pixels in visible_pages:
                    raise ValueError("Different F-THEME-02 pages must show different frames: " + theme + "/" + name)
                visible_pages.add(pixels)
        pictures.append(ref(root, path))
    return {"theme": theme, "exitCode": 0, "report": ref(root, raw), "playerLog": ref(root, log),
            "images": pictures, "textFieldCount": text_count, "steps": steps,
            "terminalPhase": tour["terminalPhase"], "titleAtlas": title_atlas, **outcomes}


def frozen_inputs(root, commit):
    """Read the exact trace and E07 bytes tracked at the player build's source commit."""
    if not re.fullmatch(r"[0-9a-f]{40}", commit):
        raise ValueError("Expected a full frozen source commit for Q03")
    files = []
    for path in (*RELEASE_TRACES, DIFF):
        name = path.as_posix()
        raw = subprocess.check_output(["git", "show", commit + ":" + name], cwd=root)
        files.append({"path": name, "sha256": hashlib.sha256(raw).hexdigest()})
    return files


def verify_index(root, index_path, proof, *, required_wins=()):
    index = pack.delivery.read_json(index_path)
    groups = index.get("traces")
    if (index.get("schema") != "v116-replay-index-1" or index.get("windowsPackageSha256") != proof["sha256"]
            or index.get("sourceCommit") != proof["identity"]["sourceCommit"] or index.get("buildGuid") != proof["buildGuid"]
            or index.get("verifiedExtractedFiles") != proof["members"]
            or index.get("configDiff") != ref(root, root / DIFF)
            or not isinstance(groups, list) or not groups):
        raise ValueError("Incomplete or stale Windows replay index")
    if required_wins:
        recorded = [group["trace"] for group in groups] + [index["configDiff"]]
        if recorded != frozen_inputs(root, index["sourceCommit"]):
            raise ValueError("Release replay index must bind the eight frozen traces and E07 configuration diff in order")
    inputs = []
    for group in groups:
        trace_path = pack.contained(root, group["trace"]["path"])
        if ref(root, trace_path) != group["trace"]:
            raise ValueError("Replay command trace has changed")
        inputs.append((trace_path, validated_trace(trace_path)))
    if required_wins:
        require_routes([trace for _, trace in inputs], required_wins)
        if pack.delivery.read_json(root / DIFF) != config_diff(root):
            raise ValueError("E07 release configuration difference list is stale")
    schedules = theme_schedule([trace for _, trace in inputs])
    for number, (group, (trace_path, trace), themes) in enumerate(zip(groups, inputs, schedules), 1):
        folder = index_path.parent / f"trace-{number:02d}"
        if (group.get("difficultyId") != trace_difficulty(trace)
                or [row["theme"] for row in group["runs"]] != list(themes)):
            raise ValueError(f"Incomplete or stale Windows replay theme group: {folder.name}")
        menus = set()
        for row in group["runs"]:
            theme = row["theme"]
            actual = check_run(root, theme, folder / theme, proof, trace_path, trace, index["playerDataPath"])
            if actual != row:
                raise ValueError(f"Changed Windows run evidence: {folder.name}/{theme}")
            menu = pack.contained(root, row["images"][0]["path"])
            with Image.open(menu) as img:
                pixels = pack.digest(img.convert("RGB").tobytes())
            if pixels in menus:
                raise ValueError("Two different themes produced identical menu pixels: " + theme)
            menus.add(pixels)
    return ref(root, index_path)


def reopen_verified(archive, proof, cache, name):
    """Resume only in the original verified extraction, with every byte rechecked."""
    if not re.fullmatch(r"v116-extracted-[a-z0-9_]+", name):
        raise ValueError("Unexpected extraction directory")
    folder = pack.contained(cache, name)
    if (folder != cache / name or not folder.is_dir()
            or archive.stat().st_size != proof["bytes"] or pack.delivery.sha(archive) != proof["sha256"]
            or proof["members"] != len(proof["files"]) or proof["package"] != WINDOWS or proof["platform"] != "windows"):
        raise ValueError("Windows replay resume archive or extraction differs")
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


def collect(root, trace_paths, out, timeout, *, required_wins=(), resume=None):
    traces = [validated_trace(path) for path in trace_paths]
    if not traces:
        raise ValueError("At least one replay trace is required")
    if required_wins:
        require_routes(traces, required_wins)
    if pack.delivery.read_json(root / DIFF) != config_diff(root):
        raise ValueError("E07 release configuration difference list is stale")
    trace_refs = [ref(root, path) for path in trace_paths]
    proof = pack.delivery.read_json(root / "evidence/v116/packages" / (WINDOWS + ".json"))
    build = pack.delivery.read_json(pack.contained(root, proof["buildReport"]["path"]))
    gate = pack.delivery.read_json(root / pack.GATE)
    if (proof.get("schema") != "v116-player-package-1" or proof["buildGuid"] != build["buildGuid"]
            or proof["identity"] != pack.verify_gate(root, gate, build)
            or proof["buildReport"] != ref(root, pack.contained(root, proof["buildReport"]["path"]))):
        raise ValueError("Windows replay input differs from the gated package")
    if required_wins and trace_refs + [ref(root, root / DIFF)] != frozen_inputs(root, proof["identity"]["sourceCommit"]):
        raise ValueError("Release replay inputs differ from the frozen player source")
    if out.exists():
        index_path = out / "index.json"
        groups = pack.delivery.read_json(index_path).get("traces", []) if index_path.is_file() else []
        if [group["trace"] for group in groups] != trace_refs:
            raise FileExistsError("Existing replay output belongs to a different or incomplete run: " + str(out))
        return verify_index(root, index_path, proof, required_wins=required_wins)
    cache = root / "artifacts/cache/v116"
    cache.mkdir(parents=True, exist_ok=True)
    out.parent.mkdir(parents=True, exist_ok=True)
    archive = root / "Releases" / pack.VERSION / WINDOWS
    identity = {"windowsPackageSha256": proof["sha256"], "buildGuid": proof["buildGuid"],
                "sourceCommit": proof["identity"]["sourceCommit"], "traces": trace_refs,
                "configDiff": ref(root, root / DIFF), "driverSha256": pack.delivery.sha(Path(__file__))}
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
        exe = extract_verified(archive, proof, Path(tempfile.mkdtemp(prefix="v116-extracted-", dir=cache)))
    # Keep the extraction and verified checkpoints in the local cache. A failed run
    # can be investigated and resumed without changing its output directory.
    attempt = Path(tempfile.mkdtemp(prefix=out.name + ".attempt-", dir=out.parent))
    print("W9 output:", attempt.relative_to(root), flush=True)
    completed = {"input": identity, "extraction": exe.parent.parent.name, "runs": {}}
    checkpoint_path = cache / (attempt.name + ".json")

    def save_progress():
        temp = checkpoint_path.with_suffix(".tmp")
        temp.write_text(json.dumps(completed, ensure_ascii=False, indent=2), encoding="utf-8")
        temp.replace(checkpoint_path)

    def run_player():
        data_path = (exe.parent / "DicePrototype_Data").as_posix()
        groups = []
        for number, (trace_path, trace, trace_ref, themes) in enumerate(
                zip(trace_paths, traces, trace_refs, theme_schedule(traces)), 1):
            difficulty = trace_difficulty(trace)
            runs = []
            for theme in themes:
                key = f"trace-{number:02d}/{theme}"
                folder = attempt / key
                folder.mkdir(parents=True)
                if key in prior:
                    print("W9 rechecking", key, flush=True)
                    recover_run(root, resume / key, folder, prior[key], proof, trace_path, trace, data_path)
                else:
                    print("W9 starting", key, trace_path.name, flush=True)
                    prepare_saves(folder, difficulty, trace["startingSetId"])
                    command = [str(exe), "-screen-fullscreen", "0", "-screen-width", "1920", "-screen-height", "1080",
                               "-logFile", str(folder / "Player.log"), "--art073-capture", str(folder),
                               "--art073-trace", str(trace_path), "--v11-replay-theme", theme]
                    subprocess.run(command, cwd=exe.parent, timeout=timeout, check=True)
                runs.append(check_run(root, theme, folder, proof, trace_path, trace, data_path))
                completed["runs"][key] = runs[-1]
                save_progress()
                print("W9 verified", key, flush=True)
            groups.append({"trace": trace_ref, "difficultyId": difficulty, "runs": runs})
        index = {"schema": "v116-replay-index-1", "windowsPackageSha256": proof["sha256"],
                 "sourceCommit": proof["identity"]["sourceCommit"], "buildGuid": proof["buildGuid"],
                 "playerDataPath": data_path, "verifiedExtractedFiles": proof["members"],
                 "traces": groups, "configDiff": ref(root, root / DIFF)}
        target = attempt / "index.json"
        target.write_text(json.dumps(index, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        verify_index(root, target, proof, required_wins=required_wins)
        # Rebase the already verified references before publishing the directory in a single rename.
        for group in groups:
            for row in group["runs"]:
                for entry in [row["report"], row["playerLog"], *row["images"]]:
                    relative = pack.contained(root, entry["path"]).relative_to(attempt)
                    entry["path"] = (out / relative).relative_to(root).as_posix()
        target.write_text(json.dumps(index, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        attempt.rename(out)
        return verify_index(root, out / "index.json", proof, required_wins=required_wins)

    save_progress()
    return run_player()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--trace", action="append", help="Diagnostic subset of traces, repeatable")
    mode.add_argument("--release", action="store_true", help="All three Q03 paths plus the two E07 full wins")
    mode.add_argument("--config-diff", action="store_true", help="Write E07 JSON pointer differences")
    parser.add_argument("--out", help="New repository-relative evidence directory")
    parser.add_argument("--resume", help="Previous .attempt- directory for this --out and identical inputs")
    parser.add_argument("--timeout", type=float, default=7200, help="Seconds per full theme replay")
    args = parser.parse_args()
    if args.config_diff:
        path = pack.ROOT / DIFF
        path.write_text(json.dumps(config_diff(pack.ROOT), ensure_ascii=False, indent=2) + "\n",
                        encoding="utf-8", newline="\n")
        print(json.dumps(ref(pack.ROOT, path)))
        return
    if not args.out:
        parser.error("--out required for Player replays")
    if args.release:
        paths = [pack.ROOT / path for path in RELEASE_TRACES]
    else:
        paths = [pack.contained(pack.ROOT, path) for path in args.trace]
    print(json.dumps(collect(pack.ROOT, paths, pack.contained(pack.ROOT, args.out), args.timeout,
                             resume=pack.contained(pack.ROOT, args.resume) if args.resume else None,
                             required_wins=("D1", "D3") if args.release else ())))


if __name__ == "__main__":
    main()
