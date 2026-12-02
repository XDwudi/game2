"""Review V1.1.4 player copy in two committed Git trees. Run from the repository.

python tools/v114_text_audit.py --base cd0dd745 --head HEAD --output cache/t02 --strict
The companion indexes an independently reviewed pair of source trees and editorial rows.
It contains no duplicate source code. New or amended producers require explicit review.
"""
import argparse
from bisect import bisect_right
from collections import Counter, defaultdict
from difflib import SequenceMatcher
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys

# Allows verification of a staged copy from the same repository.
ROOT = Path(subprocess.check_output(["git", "rev-parse", "--show-toplevel"], text=True).strip())
sys.path.insert(0, str(ROOT / "tools"))
from v11_glossary_check import CSharpStrings, CJK

ASSETS = "DicePrototype/Assets"
CONFIG = ASSETS + "/Game/Data/P0Config.json"
CARDS = ASSETS + "/Resources/Data/CardText114.json"
FLOOR = ASSETS + "/Resources/MenuArt17/floor.json"
TEXT = "docs/specs/v114/TEXT_CHANGES.md"
FACE = "docs/specs/v114/CARD_FACE_TEXT.md"
BOLD_CHARS = ASSETS + "/Game/Fonts/Themes/bold_chars.txt"
SCOPE = re.compile(r"^\s*(?:(?:public|private|protected|internal|static|override|virtual|sealed|unsafe|async|new|readonly|partial)\s+)+(?:[\w<>,?\[\].]+\s+)+(\w+)\s*(?:<[^>]+>)?\s*\(")
SINK = re.compile(r"\b(?:UiKit\.(?:Text|Button|ActionButton|FlatButton)|PickerText114|Art07AttachTooltip|Section|Line|Row|Primary16|ShopButton14|FitLine13|Art07DetailSection)\s*\(|\.text\s*(?:\+=|=)")
NON_PRODUCT = ("/Tests/", "/Editor/", "/Verification/", "/Validation~/", "/GoldenScores")
SERIALIZED = {".unity", ".prefab", ".asset", ".mat", ".uxml", ".txt", ".csv", ".xml", ".bytes"}


def git(*arguments, data=None):
    return subprocess.check_output(["git", *arguments], cwd=ROOT, input=data)


def commit(ref):
    return git("rev-parse", "--verify", "--end-of-options", ref + "^{commit}").decode().strip()


def changed(left, right):
    raw = git("diff", "--no-renames", "--name-only", "-z", left, right, "--", ASSETS)
    return {path.decode() for path in raw.split(b"\0") if path}


def category(path):
    if any(x in path for x in NON_PRODUCT) or path.endswith("/GameApp.Debug.cs"):
        return None
    suffix = Path(path).suffix
    if suffix in {".cs", ".json"}:
        return suffix
    return "serialized" if suffix in SERIALIZED else None


def contents(ref, paths):
    """One Git process per revision. Missing paths remain distinct from empty blobs."""
    paths = sorted(set(paths))
    if not paths:
        return {}
    keys = [f"{ref}:{p}".encode() for p in paths]
    result = git("cat-file", "--batch", data=b"\n".join(keys) + b"\n")
    out = {}
    i = 0
    for path in paths:
        end = result.index(b"\n", i)
        header = result[i:end]
        i = end + 1
        if header.endswith(b" missing"):
            out[path] = None
        else:
            sha, kind, length = header.split()
            if kind != b"blob":
                raise ValueError(f"Expected a blob at {path}, got {kind!r}")
            n = int(length)
            out[path] = result[i:i + n]
            i += n + 1
    return out


def string(blob):
    return (blob or b"").decode("utf-8-sig")


def tokens(source):
    scope = "<file>"
    starts, scopes = [], []
    i = 0
    for line in source.splitlines(keepends=True):
        match = SCOPE.match(line)
        if match:
            scope = match[1]
        starts.append(i)
        scopes.append(scope)
        i += len(line)
    return Counter((scopes[bisect_right(starts, at)-1], value)
                   for at, value in CSharpStrings(source).scan())


def delta(old, new):
    before, after = tokens(old), tokens(new)
    return sorted((scope, value, before[scope, value], after[scope, value])
                  for scope, value in before.keys() | after.keys()
                  if before[scope, value] != after[scope, value])


def display_changes(base, head, paths):
    if not paths:
        return Counter()
    lines = git("diff", "--no-color", "--no-renames", "--unified=0", base, head, "--", *paths).decode().splitlines()
    hits = Counter()
    path = None
    for line in lines:
        if line.startswith("diff --git "):
            path = line.partition(" b/")[2]
        elif line.startswith(("---", "+++")):
            continue
        elif line[:1] in {"+", "-"} and not line[1:].lstrip().startswith("//") and SINK.search(line[1:]):
            hits[path] += 1
    return hits


def source_drift(actual, reviewed):
    if actual == reviewed:
        return None
    a, b = string(reviewed), string(actual)
    wording = delta(a, b)
    lines = []
    # Show novel wording or a changed number/producer even when literals stay identical.
    old, new = a.splitlines(), b.splitlines()
    for op, left, lend, right, rend in SequenceMatcher(None, old, new, autojunk=False).get_opcodes():
        if op != "equal":
            if lend > left:
                lines.append(f"-{left+1} " + old[left].strip()[:190])
            if rend > right:
                lines.append(f"+{right+1} " + new[right].strip()[:190])
            if len(lines) >= 6:
                break
    return {"literalChanges": len(wording), "examples": [list(v) for v in wording[:5]],
            "firstChangedLines": lines}


def leaves(value, prefix=""):
    if isinstance(value, dict):
        for key, item in value.items():
            yield from leaves(item, f"{prefix}.{key}" if prefix else key)
    elif isinstance(value, list):
        seen = set()
        for i, item in enumerate(value):
            key = item.get("id", item.get("stageId", i)) if isinstance(item, dict) else i
            if key in seen:
                raise ValueError(f"Duplicate item {prefix}[{key}]")
            seen.add(key)
            yield from leaves(item, f"{prefix}[{key}]")
    else:
        yield prefix, value


def empty_containers(value, prefix=""):
    if not isinstance(value, (dict, list)):
        return
    if not value:
        yield prefix, type(value).__name__
    elif isinstance(value, dict):
        for key, item in value.items():
            yield from empty_containers(item, prefix + "." + key if prefix else key)
    else:
        for i, item in enumerate(value):
            key = item.get("id", item.get("stageId", i)) if isinstance(item, dict) else i
            yield from empty_containers(item, f"{prefix}[{key}]")


def tables(text):
    rows = defaultdict(list)
    for line in text.splitlines():
        if line.startswith("| ") and line.endswith(" |"):
            row = [v.strip() for v in line[1:-1].split("|")]
            rows[row[0]].append(row)
    return rows


def one(data, cid, cond):
    found = [r for key, rows in data.items() if key.split()[0] == cid for r in rows if cond(r)]
    if len(found) != 1:
        raise ValueError(f"{cid} matches {len(found)} editorial rows")
    return found[0]


def config_contract(blobs, old_config, sample_ids):
    """Reconstruct sample fields from baseline data and the actual editorial columns."""
    old = json.loads(old_config)
    cards = {card["id"]:card for card in old["controllers"]}
    face_rows = tables(string(blobs[FACE]))
    spec = string(blobs[TEXT])
    tip_rows = tables(spec.partition("### 道具、服务")[0])
    terms = tables(spec.partition("### 术语与旧入口")[2].partition("以下")[0])
    catalog = json.loads(blobs[CARDS])
    ids = [card["id"] for card in catalog["cards"]]
    if sorted(ids) != sorted(sample_ids) or catalog["menuOnly"]["id"] != "C48":
        raise ValueError("CardText114 sample scope differs from CP1 twelve plus menu-only C48")
    expected = {}
    for cid in ids + ["C48"]:
        base = cards[cid]
        face = one(face_rows, cid, lambda r: len(r) == 5 and r[1] == base["displayName"])
        expected_card = {"id":cid, "faceValue":face[2], "faceText":face[3]}
        if cid in ids:
            if base["details"]:
                tip = one(tip_rows, cid, lambda r: len(r) == 5 and r[1] == base["details"] and r[4])
                expected_card.update({f:[] if tip[i] == "—" else tip[i].split("<br>")
                                      for i, f in [(2, "tips"), (3, "more")]})
            else:
                expected_card.update(tips=[], more=[])
            short = [r for r in terms[cid] if len(r) == 4]
            if short and (len(short) != 1 or short[0][1] != base["shortText"] or not short[0][3]):
                raise ValueError(f"{cid} ambiguous terminology or different before text")
            expected_card["effect"] = short[0][2] if short else base["shortText"]
            actual = next(card for card in catalog["cards"] if card["id"] == cid)
            prefix = f"cards[{cid}]"
        else:
            actual = catalog["menuOnly"]
            prefix = "menuOnly"
        if actual != expected_card:
            fields = sorted(k for k in actual.keys() | expected_card.keys() if actual.get(k) != expected_card.get(k))
            raise ValueError(f"{cid} sample mismatches {fields} or field presence")
        expected.update({(CARDS, k):v for k,v in leaves(expected_card, prefix)})
    loot = next(c for c in old["lootKinds"] if c["id"] == "L5")
    row = one(tables(spec.partition("### 首领减益")[0]), "L5",
              lambda r: len(r) == 5 and r[1] == loot["details"] and r[4])
    expected[CONFIG, "lootKinds[L5].details"] = "。".join(row[2].split("<br>")+row[3].split("<br>"))+"。"
    expected[CONFIG, "configVersion"] = "p1.1.4"
    return expected


def verify_rows(labels, approved, candidate):
    return [label for label in labels if len(approved.get(label, [])) != 1 or
            candidate.get(label) != approved[label] or not all(approved[label][0][1:])]


def reviewed_asset_issue(old, new, record):
    """Check the reviewed field changes as well as the actual base and candidate Git blobs."""
    if record["kind"] in ("new-material", "new-sprite-mapping"):
        if old is not None or new is None:
            return "review only covers addition of the recorded asset"
        for key, value in record["fields"].items():
            if new.splitlines().count(f"  {key}: {value}".encode()) != 1:
                return "asset name or serialized reference differs from review"
    elif old is None or new is None:
        return "missing serialized asset"
    elif record["kind"] == "replacement":
        left, right = (record[key].encode() for key in ("before", "after"))
        if old.count(left) != record["occurrences"] or old.replace(left, right) != new:
            return "serialized fields or their counts differ from review"
    elif record["kind"] == "bold-atlas":
        letters = rb"^    m_Unicode: (\d+)$"
        glyphs = rb"^  - m_Index: (\d+)$"
        old_chars, new_chars = (set(map(int, re.findall(letters, content, re.M))) for content in (old, new))
        if ("".join(chr(i) for i in sorted(new_chars - old_chars)) != record["added"] or old_chars - new_chars):
            return "bold atlas Unicode additions or removals differ from review"
        for index, content in enumerate((old, new)):
            atlas = re.search(rb"^  _typelessdata: ([\da-fA-F]+)$", content, re.M)
            if atlas is None:
                return "missing serialized atlas pixels"
            pixels = bytes.fromhex(atlas[1].decode("ascii"))
            if (len(re.findall(glyphs, content, re.M)) != record["glyphCounts"][index] or
                    len(pixels) != record["atlasBytes"] or
                    hashlib.sha256(pixels).hexdigest() != record["atlasPixelSha256"][index]):
                return "bold atlas glyph count or pixel data differs from review"
    else:
        return "unclassified serialized review method"
    for data, key in ((old, "baseBlob"), (new, "headBlob")):
        digest = None if data is None else git("hash-object", "--stdin", data=data).decode().strip()
        if digest != record[key]:
            return "serialized object bytes differ from reviewed pair"
    return None


def serialized_issue(path, old, new, reviewed, font_input, reviewed_assets=None):
    if path in (reviewed_assets or {}):
        return reviewed_asset_issue(old, new, reviewed_assets[path])
    if path != BOLD_CHARS:
        return "inspect serialized player-visible content" if old != new or new != reviewed else None
    if font_input["path"] != path or old is None or new is None:
        return "missing reviewed bold character input"
    # Match both complete Git blobs, including order, encoding and line endings.
    for blob, key in ((old, "baseBlob"), (new, "headBlob")):
        if git("hash-object", "--stdin", data=blob).decode().strip() != font_input[key]:
            return "bold character input differs from reviewed blob"
    before = set(string(old).removesuffix("\n"))
    after = set(string(new).removesuffix("\n"))
    if (len(before), len(after), "".join(sorted(after - before)), "".join(sorted(before - after))) != (
            font_input["baseCount"], font_input["headCount"], font_input["added"], font_input["removed"]):
        return "bold character changes differ from reviewed counts or characters"
    return None


def run(base, head, review):
    rb, rh = commit(review["base"]), commit(review["head"])
    paths = changed(base, head) | changed(rb, base) | changed(rh, head) | changed(rb, rh)
    paths = {p for p in paths if category(p)} | {BOLD_CHARS}
    docs = {TEXT, FACE, CONFIG, CARDS}
    versions = {rev:contents(rev, paths | docs) for rev in {rb, rh, base, head}}
    before, after = versions[base], versions[head]
    approved_old, approved = versions[rb], versions[rh]
    out = {"base":base, "head":head, "reviewBase":rb, "reviewHead":rh, "sources":[], "configuration":{},
           "unresolved":[], "requiresRuntime":review["requiresRuntime"], "scope":review["scope"]}
    previous = commit(review["followupBase"])
    followup = review["sourceFollowup"]
    source_diffs = {p for p in changed(previous, rh) if category(p) == ".cs"}
    out["sourceFollowup"] = []
    earlier = contents(previous, source_diffs)
    for path in sorted(source_diffs | followup.keys()):
        entry = followup.get(path)
        if path not in source_diffs or entry is None:
            out["unresolved"].append({"file":path, "reason":"missing or obsolete follow-up source review"})
            continue
        rows = delta(string(earlier[path]), string(approved[path]))
        if [list(row) for row in rows] != entry["literals"]:
            out["unresolved"].append({"file":path, "reason":"follow-up literal changes differ from review"})
        out["sourceFollowup"].append({"file":path, **entry})
    out["serializedReviews"] = {}
    labels = {label for group in review["readers"] for label in group["rows"]}
    reviewed_rows = tables(string(approved[TEXT]))
    for row in review["requiredRows"]:
        reviewed_rows[row[0]] = [row]
    bad_rows = verify_rows(labels, reviewed_rows, tables(string(after[TEXT])))
    out["editorialRows"] = {"unique":len(labels), "changedOrMissing":bad_rows}
    for label in bad_rows:
        out["unresolved"].append({"editorialRow":label})
    path_to_group = {name:g for g in review["readers"] for name in g["files"]}
    source_paths = sorted(p for p in paths if category(p) == ".cs")
    sinks = display_changes(base, head, source_paths)
    summary = defaultdict(Counter)
    baseline_inputs = {CONFIG, CARDS, FLOOR}
    contract_valid = True
    try:
        expected = config_contract(after, before[CONFIG], review["sampleIds"])
        for (file, field), value in expected.items():
            if file == CONFIG and dict(leaves(json.loads(after[CONFIG]))).get(field) != value:
                out["unresolved"].append({"file":file, "field":field, "reason":"value differs from editorial table"})
    except (ValueError, KeyError, IndexError, TypeError, StopIteration) as exc:
        expected = {}
        contract_valid = False
        out["unresolved"].append({"configurationContract":str(exc)})
    for path in sorted(paths):
        kind = category(path)
        if kind == ".cs":
            rows = delta(string(before[path]), string(after[path]))
            group = path_to_group.get(path.split("/")[-1])
            # Full source binding also catches untouched literals that now show another quote,
            # arithmetic change, branch, consumer, target, helper or keyboard binding.
            for side, real, known in [("base", before, approved_old), ("head", after, approved)]:
                drift = source_drift(real[path], known[path])
                if drift is not None:
                    out["unresolved"].append({"file":path, "side":side, "reason":"changed source or value producer", **drift})
            if before[path] == after[path]:
                continue
            if group is None:
                out["unresolved"].append({"file":path, "reason":"missing source reader classification"})
            title = group["reader"] if group else "未归类"
            summary[title].update(files=1, literalChanges=len(rows), cjkChanges=sum(bool(CJK.search(v)) for _,v,_,_ in rows), changedSinkLines=sinks[path])
        elif kind == "serialized":
            issue = serialized_issue(path, before[path], after[path], approved[path],
                                     review["boldCharacterInput"], review["serializedReviews"])
            if issue:
                out["unresolved"].append({"file":path, "reason":issue})
            elif path == BOLD_CHARS:
                out["boldCharacterInput"] = review["boldCharacterInput"]
            elif path in review["serializedReviews"]:
                out["serializedReviews"][path] = review["serializedReviews"][path]["review"]
        else:
            old_data = json.loads(before[path] or b"{}")
            new_data = json.loads(after[path] or b"{}")
            old = dict(leaves(old_data))
            new = dict(leaves(new_data))
            # The catalog is already compared as complete dictionaries, including empty tips/more.
            # Other JSON inputs can acquire empty fields with no corresponding scalar leaf.
            if path != CARDS:
                gaps = set(empty_containers(old_data)) ^ set(empty_containers(new_data))
                for field, kind_name in sorted(gaps):
                    if field:
                        out["unresolved"].append({"file":path, "field":field, "containerChanged":kind_name})
            if path in baseline_inputs and before[path] != approved_old[path]:
                out["unresolved"].append({"file":path, "reason":"different configuration baseline"})
            if path == FLOOR and after[path] != approved[path]:
                out["unresolved"].append({"file":path, "reason":"tray themes or corners differ from reviewed input"})
            counters = Counter()
            for field in sorted(old.keys() | new.keys()):
                if field in old and field in new and old[field] == new[field]:
                    continue
                if (path, field) in expected and field in new and new[field] == expected[path,field]:
                    counters["editorial"] += 1
                elif not contract_valid and path in (CARDS, CONFIG):
                    counters["unverifiedAfterContractError"] += 1
                elif path == FLOOR and re.fullmatch(r"trays\[\d+\]\.(?:theme|corners\[\d+\]\.[xy])", field):
                    counters["floorGeometryOrTheme"] += 1
                else:
                    out["unresolved"].append({"file":path, "field":field, "before":old.get(field), "after":new.get(field)})
                    counters["unclassified"] += 1
            if path not in baseline_inputs and before[path] != after[path] and not counters:
                out["unresolved"].append({"file":path, "reason":"unclassified JSON structure"})
            if counters:
                out["configuration"][path] = dict(counters)
    for group in review["readers"]:
        if group["reader"] in summary:
            out["sources"].append({"reader":group["reader"], **summary[group["reader"]],
                                   "review":group["review"], "rows":group["rows"]})
    out["formatFragments"] = review["formatFragments"]
    out["status"] = "REVIEW-REQUIRED" if out["unresolved"] else "SOURCE-RECONCILED"
    return out


def release_literal_rows(old, new):
    """A readable, counted inventory per method, including literals removed by a new UI path."""
    rows = defaultdict(lambda: [[], []])
    for method, text, before, after in delta(string(old), string(new)):
        if not CJK.search(text):
            continue
        value = text.replace("&", "&amp;").replace("|", "&#124;").replace(" ", "␠").replace("\r", "&#13;").replace("\n", "↵")
        for entries, count in zip(rows[method], (before, after)):
            if count:
                entries.append(f"{value} ×{count}" if count > 1 else value)
    return {key:["<br>".join(items) or "—" for items in row] for key,row in rows.items()}


def run_release(base, head, review, release):
    import v114_config
    cp1 = commit(review["head"])
    out = run(base, cp1, review)
    out["head"], out["releaseReference"] = head, commit(release["source"])
    files = {p for p in changed(cp1,head) | changed(cp1,out["releaseReference"]) if category(p)}
    scope = files | {CONFIG,CARDS,TEXT,FACE}
    before = contents(cp1, scope)
    after = contents(head, scope)
    approved = contents(out["releaseReference"], scope)
    table = tables(string(after[TEXT]))
    prod = contents(base,[CONFIG])
    try:
        cfg, catalog = v114_config.full_text(json.loads(prod[CONFIG]), string(after[TEXT]), string(after[FACE]))
        for path, data in ((CONFIG,cfg),(CARDS,catalog)):
            actual = json.loads(after[path])
            if actual != data:
                a, b = dict(leaves(actual)), dict(leaves(data))
                fields = [k for k in sorted(a.keys()|b.keys()) if a.get(k)!=b.get(k)]
                out["unresolved"].append({"file":path,"reason":"differs from signed fields, ordering or structure","fields":fields})
            out["configuration"][path] = {"cards":len(catalog["cards"]),"verifiedFields":len(dict(leaves(data)))}
    except (ValueError, KeyError, IndexError, TypeError, StopIteration) as exc:
        out["unresolved"].append({"releaseConfiguration":str(exc)})
    out["releaseSources"] = []
    for path in sorted(files | release["files"].keys()):
        if path in (CONFIG,CARDS):
            continue
        note = release["files"].get(path)
        if path not in files or not note:
            out["unresolved"].append({"file":path,"reason":"missing or obsolete production reader assessment"})
            continue
        if after[path] != approved[path]:
            out["unresolved"].append({"file":path,"reason":"changed since production assessment"})
            continue
        if category(path) == ".cs":
            rows = release_literal_rows(before[path],after[path])
            for method, values in rows.items():
                key = Path(path).name + " / " + method
                if not any(len(row)==4 and row[1:3]==values and row[3] for row in table[key]):
                    out["unresolved"].append({"file":path,"method":method,"reason":"different old/new literal counts, spelling, or missing reason"})
        else:
            rows = {}
        out["releaseSources"].append({"file":path,"review":note,"literalMethods":len(rows)})
    # Edits to either signed table also need an editorial assessment even if a particular
    # changed row is not currently rendered. The literal inventory is checked separately above.
    for path in (TEXT,FACE):
        def signature(s):
            return [line for line in string(s).partition("## 推广源码逐字对照")[0].splitlines() if line.startswith("| ")]
        if signature(after[path]) != signature(approved[path]):
            out["unresolved"].append({"file":path,"reason":"production text table has unreviewed edits"})
    out["status"] = "REVIEW-REQUIRED" if out["unresolved"] else "SOURCE-RECONCILED"
    return out


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base", default="cd0dd745")
    parser.add_argument("--head", default="HEAD")
    parser.add_argument("--output", required=True, type=Path, help="Directory for assessment.json and review.md")
    parser.add_argument("--strict", action="store_true", help="Return 2 for unresolved source findings")
    args = parser.parse_args()
    contract = json.loads(Path(__file__).with_name("v114_text_review.json").read_bytes())
    base, head = commit(args.base), commit(args.head)
    candidate = json.loads(contents(head,[CARDS])[CARDS] or b'{"cards":[]}')
    if len(candidate["cards"]) > len(contract["sampleIds"]):
        release = json.loads(Path(__file__).with_name("v114_text_release_review.json").read_bytes())
        out = run_release(base,head,contract,release)
    else:
        out = run(base,head,contract)
    args.output.mkdir(parents=True, exist_ok=True)
    (args.output/"assessment.json").write_text(json.dumps(out, ensure_ascii=False, indent=2)+"\n", encoding="utf8")
    lines = ["# V114-T02 玩家文字源码复核", "", f"{out['base']} → {out['head']}", "", out["status"], "",
             "| 界面 | 文件 | 字面差异 | 含中文 | 显示调用改行 | 复核内容 |", "|---|---:|---:|---:|---:|---|"]
    for group in out["sources"]:
        lines.append("| {reader} | {files} | {literalChanges} | {cjkChanges} | {changedSinkLines} | {review} |".format(**group))
    lines += ["", "## 配置与编辑表", "",
              f"已核对 {out['editorialRows']['unique']} 种界面编辑表行。各卡的附录文字再按 ID、字段和原文比对。", ""]
    lines += [f"- {Path(path).name}  "+", ".join(f"{name} = {n}" for name,n in counts.items())
              for path, counts in out["configuration"].items()]
    if "boldCharacterInput" in out:
        font = out["boldCharacterInput"]
        lines.append(f"- 粗体字表 {font['baseCount']} → {font['headCount']} 字。新增 {font['added']}，移除 {font['removed']}。")
    lines += ["", "## 后续源码和序列化字段复核", ""]
    lines += [f"- `{row['file']}`　{row['review']}" for row in out["sourceFollowup"]]
    lines += [f"- `{path}`　{reason}" for path,reason in out["serializedReviews"].items()]
    lines += [f"- `{row['file']}`　{row['review']}" for row in out.get("releaseSources", [])]
    lines += ["", "## 数字、热键与格式片段", "", "| 所在界面 | 片段数 | 读法与取值 |", "|---|---:|---|"]
    lines += ["| "+" | ".join(row)+" |" for row in out["formatFragments"]]
    lines += ["", "## 未归类或有差异", ""]
    lines += [json.dumps(item, ensure_ascii=False) for item in out["unresolved"]] or ["无。"]
    lines += ["", "## 待实机核实", "", *["- "+item for item in out["requiresRuntime"]]]
    (args.output/"review.md").write_text("\n".join(lines)+"\n", encoding="utf8")
    print(f"{out['status']}: {len(out['unresolved'])} unresolved; {args.output}")
    return 2 if args.strict and out["unresolved"] else 0


if __name__ == "__main__":
    sys.exit(main())
