"""Compare two on-device V114 ten-dice captures using their raw frame intervals."""
import argparse
import csv
import json
import math
from pathlib import Path

MATCH = ("unity", "os", "cpu", "gpu", "api", "width", "height", "canvasScale",
         "cameraSize", "quality", "qualityLevel", "warmup", "frames", "scenario", "clock")


def load_sample(path):
    path = Path(path)
    report = json.loads(path.read_text(encoding="utf-8-sig"))
    with (path.parent / report["rawFile"]).open(encoding="utf-8-sig", newline="") as stream:
        rows = list(csv.DictReader(stream))
    if len(rows) != report["frames"] or len(rows) < 360:
        raise ValueError(f"{path}: incomplete frame series ({len(rows)} rows)")
    if any(int(row["frame"]) != i or row["focused"] != "1" for i, row in enumerate(rows)):
        raise ValueError(f"{path}: missing, out-of-order, or unfocused frame")
    wall = sorted(float(row["wall_ms"]) for row in rows)
    if any(not math.isfinite(value) or value <= 0 for value in wall):
        raise ValueError(f"{path}: invalid wall interval")
    return report, wall[math.ceil(.5 * len(wall)) - 1], wall[math.ceil(.95 * len(wall)) - 1]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before", type=Path, help="Baseline sample.json")
    parser.add_argument("after", type=Path, help="Updated sample.json")
    args = parser.parse_args()
    before, median_a, p95_a = load_sample(args.before)
    after, median_b, p95_b = load_sample(args.after)
    mismatch = [k for k in MATCH if before[k] != after[k]]
    if mismatch:
        raise ValueError("Capture conditions differ: " + ", ".join(mismatch))
    if before["shader"] == after["shader"] and before["msaa"] == after["msaa"]:
        raise ValueError("Capture pair has the same shader and MSAA settings")
    delta = median_b - median_a
    print(json.dumps({"before": str(args.before), "after": str(args.after),
                      "baselineMsaa": before["msaa"], "sampleMsaa": after["msaa"],
                      "baselineMedianMs": median_a, "sampleMedianMs": median_b,
                      "baselineP95Ms": p95_a, "sampleP95Ms": p95_b, "medianDeltaMs": delta,
                      "cpuSamples": [before["cpuSamples"], after["cpuSamples"]],
                      "gpuSamples": [before["gpuSamples"], after["gpuSamples"]],
                      "thresholdMs": .5, "passed": delta <= .5}, indent=2))
    return 0 if delta <= .5 else 1


if __name__ == "__main__":
    raise SystemExit(main())

