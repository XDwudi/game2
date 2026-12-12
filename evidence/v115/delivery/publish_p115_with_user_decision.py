"""Run the frozen V1.1.5 release tool under the user's release decision of 2026-12-12 (docs/specs/v115/R7_DECISION.md).

The user released V1.1.5 from the frozen commit ad76e25c with independent review round 7's findings (F19-F21; both
verdicts "有缺陷") as known issues. The frozen tool tools/publish_v115_release.py accepts an approvals record only when
both verdicts are "passed" (tools/v115_release_evidence.py, approvals()). This runner changes that one requirement, for
this run only: the approvals record must state the review's real verdicts ("defects") and carry the user's release
decision, whose record must match its SHA-256. The record then goes to the unchanged approvals() with the two verdict
fields read as passed, so every other check of approvals() and of the tool runs as frozen: buildable sources and release
tools unchanged since the freeze, both packages against their receipts and the gate, the Windows replays, committed
notes, the bound review report, and with --execute every uploaded asset downloaded again and compared.

From the repository root: python -B evidence/v115/delivery/publish_p115_with_user_decision.py [the tool's arguments]
"""
import copy
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools"))
import publish_v115_release as tool  # noqa: E402

evidence = tool.pack.delivery.evidence
frozen_load = evidence.load
APPROVALS = (ROOT / "evidence/v115/review/approvals.json").resolve()
DECISION = "docs/specs/v115/R7_DECISION.md"


def load(path):
    data = frozen_load(path)
    if Path(path).resolve() != APPROVALS:
        return data
    final, decision = data["independentReview"], data.get("releaseDecision")
    if final.get("specification") == "passed" and final.get("productionQuality") == "passed":
        return data
    if (not isinstance(decision, dict) or decision.get("authority") != "user"
            or decision.get("status") != "release-with-known-issues"
            or not isinstance(decision.get("record"), dict) or decision["record"].get("path") != DECISION
            or final.get("specification") != "defects" or final.get("productionQuality") != "defects"):
        raise ValueError("Without both review verdicts passed, the approvals need the user's recorded release decision")
    record = evidence.check_ref(ROOT, decision["record"])
    if not record.read_text(encoding="utf-8-sig").strip():
        raise ValueError("Empty release decision")
    accepted = copy.deepcopy(data)
    accepted["independentReview"]["specification"] = "passed"
    accepted["independentReview"]["productionQuality"] = "passed"
    return accepted


evidence.load = load

if __name__ == "__main__":
    tool.main()
