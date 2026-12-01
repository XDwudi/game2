"""Compare the raw V114 PERF10 frame series for a shader update, an AA step, or both."""
import argparse
import csv
from decimal import Decimal, InvalidOperation
import hashlib
import json
import math
from pathlib import Path

MATCH = ("unity", "os", "cpu", "gpu", "api", "width", "height", "canvasScale",
         "cameraSize", "quality", "qualityLevel", "warmup", "frames", "scenario", "clock")
AA_IDENTITY = ("pipelineGuid", "rendererGuid", "cameraPath", "cameraPose", "uiCameraPath",
               "cameraAAQuality", "dieShaderSha256")
# These states are produced by the Unity PERF10 RenderGraph check.
AA_STATES = {
    "off": (1, 1, False, "None", False),
    "msaa4": (4, 4, False, "None", False),
    "smaa": (1, 1, True, "SubpixelMorphologicalAntiAliasing", True),
}
LIMIT = Decimal("0.5")
CSV_ROUNDING = Decimal("0.00000051")  # PERF10 emits raw milliseconds with six decimal places.


def load_sample(path):
    path = Path(path)
    report = json.loads(path.read_text(encoding="utf-8-sig"))
    raw = path.parent / report["rawFile"]
    with raw.open(encoding="utf-8-sig", newline="") as stream:
        rows = list(csv.DictReader(stream))
    if len(rows) != report["frames"] or len(rows) < 360:
        raise ValueError(f"{path}: incomplete frame series ({len(rows)} rows)")
    if any(int(row["frame"]) != i or row["focused"] != "1" for i, row in enumerate(rows)):
        raise ValueError(f"{path}: missing, out-of-order, or unfocused frame")
    wall = [Decimal(row["wall_ms"]) for row in rows]
    if any(not value.is_finite() or value <= 0 for value in wall):
        raise ValueError(f"{path}: invalid wall interval")
    wall.sort()
    # Match Unity Quantile: one-based nearest rank, including the lower P50 for an even count.
    median = wall[math.ceil(.5 * len(wall)) - 1]
    p95 = wall[math.ceil(.95 * len(wall)) - 1]
    for field, quantile in (("wallMedianMs", median), ("wallP95Ms", p95)):
        recorded = Decimal(str(report[field]))
        if not recorded.is_finite() or abs(recorded - quantile) > CSV_ROUNDING:
            raise ValueError(f"{path}: {field} does not agree with raw {raw.name}")
    return report, median, p95


def matching(before, after, fields):
    mismatch = [k for k in fields if before[k] != after[k]]
    if mismatch:
        raise ValueError("Capture conditions differ: " + ", ".join(mismatch))


def valid_color_pair(report, camera, path):
    expected_samples = report[camera + "Samples"]
    rows = []
    for phase in ("Opaque", "Transparent"):
        rec = report.get(camera + phase)
        pass_name = "draw" + phase.lower() + "objects"
        if not isinstance(rec, dict) or not isinstance(rec.get("pass"), str) or "".join(
                char for char in rec["pass"].lower() if char.isalnum()) != pass_name:
            raise ValueError(f"{path}: missing {camera} {phase} RenderGraph pass")
        for key in ("resourceIndex", "width", "height", "nativeSamples", "colorSamples"):
            if type(rec.get(key)) is not int or rec[key] < 1:
                raise ValueError(f"{path}: invalid {camera} {phase} {key}")
        if (not isinstance(rec.get("colorName"), str) or not rec["colorName"].strip()
                or not isinstance(rec.get("format"), str) or not rec["format"].strip()
                or rec["format"].lower() == "none" or rec["nativeSamples"] != expected_samples
                or rec["colorSamples"] != expected_samples or report.get(camera + "Attachment") != rec["colorName"]):
            raise ValueError(f"{path}: inconsistent {camera} {phase} color attachment or sample count")
        if camera == "world" and (rec["width"],rec["height"]) != (report["width"],report["height"]):
            raise ValueError(f"{path}: unexpected world color attachment dimensions")
        rows.append(rec)
    for key in ("resourceIndex", "colorName", "width", "height", "format"):
        if rows[0][key] != rows[1][key]:
            raise ValueError(f"{path}: opaque/transparent {camera} {key} differs")


def valid_aa(report, path):
    for key in (*AA_IDENTITY, "shader", "source", "config", "runtimeMvid"):
        if not isinstance(report.get(key), str) or not report[key].strip():
            raise ValueError(f"{path}: missing {key} identity")
    for key in ("msaa", "worldSamples", "uiSamples"):
        if type(report.get(key)) is not int:
            raise ValueError(f"{path}: invalid {key} sample count")
    for key in ("cameraAllowMSAA", "toneNeutral", "cameraPost", "smaaOutput"):
        if type(report.get(key)) is not bool:
            raise ValueError(f"{path}: missing or invalid evidence for {key}")
    mode = report.get("aaMode")
    observed = tuple(report[k] for k in ("msaa", "worldSamples", "cameraPost", "cameraAA", "smaaOutput"))
    if mode not in AA_STATES or observed != AA_STATES[mode]:
        raise ValueError(f"{path}: aaMode {mode!r} does not match the world camera and render graph")
    if (report["uiSamples"] != 4 or report["uiCameraPath"] == report["cameraPath"]
            or not report["cameraAllowMSAA"] or not report["toneNeutral"]):
        raise ValueError(f"{path}: independent 4x UI, MSAA-enabled main camera and neutral color are required")
    for camera in ("world", "ui"):
        valid_color_pair(report, camera, path)
    digest = report["dieShaderSha256"]
    if len(digest) != 64 or any(c not in "0123456789abcdef" for c in digest):
        raise ValueError(f"{path}: invalid dieShaderSha256")
    # PERF10 emits this screenshot after timing and before opening the UI layer for inspection.
    expected = report.get("worldPngSha256")
    shot = path.parent / "world.png"
    if not isinstance(expected, str) or hashlib.sha256(shot.read_bytes()).hexdigest() != expected.lower():
        raise ValueError(f"{path}: world.png does not match its captured hash")


def compare(before_path, after_path, requested="auto"):
    before_path, after_path = Path(before_path), Path(after_path)
    before, median_a, p95_a = load_sample(before_path)
    after, median_b, p95_b = load_sample(after_path)
    matching(before, after, MATCH)
    a, b = before.get("aaMode"), after.get("aaMode")
    if a == "unverified" or b == "unverified":
        raise ValueError("PERF10 could not verify the camera state")
    digest_a, digest_b = before.get("dieShaderSha256"), after.get("dieShaderSha256")
    shader_changed = before["shader"] != after["shader"] or (digest_a and digest_b and digest_a != digest_b)
    aa_changed = before["msaa"] != after["msaa"] or (a is not None and b is not None and a != b)
    # The legacy JSON has no post-AA observation. A new SMAA capture with the same asset sample count
    # cannot be described as a shader-only update against such a legacy capture.
    if shader_changed and ((a is None and b == "smaa") or (b is None and a == "smaa")):
        aa_changed = True
    if not shader_changed and not aa_changed:
        raise ValueError("No observed change in shader or antialiasing mode")
    kind = "combined" if shader_changed and aa_changed else "shader" if shader_changed else "aa"
    if requested not in ("auto", kind):
        raise ValueError(f"Requested {requested}, observed {kind} comparison")
    if kind == "aa":
        valid_aa(before, before_path)
        valid_aa(after, after_path)
        matching(before, after, (*AA_IDENTITY, "config", "runtimeMvid"))
        if a != "off" or b not in ("msaa4", "smaa"):
            raise ValueError("An isolated AA comparison requires off -> msaa4 or off -> smaa")
    delta = median_b - median_a
    return {"comparison": kind, "isolatedAA": kind == "aa",
            "aaEvidence": "verified-render-graph-pair" if kind == "aa" else "no-isolated-aa-conclusion",
            "before": str(before_path), "after": str(after_path),
            "shader": [before["shader"], after["shader"]], "aaMode": [a, b],
            "source": [before.get("source"), after.get("source")],
            "runtimeMvid": [before.get("runtimeMvid"), after.get("runtimeMvid")],
            "baselineMsaa": before["msaa"], "sampleMsaa": after["msaa"],
            "baselineMedianMs": float(median_a), "sampleMedianMs": float(median_b),
            "baselineP95Ms": float(p95_a), "sampleP95Ms": float(p95_b), "medianDeltaMs": float(delta),
            "cpuSamples": [before["cpuSamples"], after["cpuSamples"]],
            "gpuSamples": [before["gpuSamples"], after["gpuSamples"]],
            "thresholdMs": float(LIMIT), "passed": delta <= LIMIT}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before", type=Path, help="Baseline sample.json")
    parser.add_argument("after", type=Path, help="Updated sample.json")
    parser.add_argument("--comparison", choices=("auto", "shader", "aa", "combined"), default="auto",
                        help="Require the indicated comparison; 'aa' enforces an isolated measurement")
    args = parser.parse_args()
    try:
        result = compare(args.before, args.after, args.comparison)
    except (OSError, ValueError, KeyError, InvalidOperation) as error:
        parser.error(str(error))
    print(json.dumps(result, indent=2))
    return 0 if result["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
