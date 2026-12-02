"""Rebuild the six-theme HTML review from the repository root.

python tools/v114_theme_review.py --before a2eaa6cb --after <frozen-commit> --strict

The default output is artifacts/cache/v114/theme-rollout/review/index.html.
Each theme has 87 scene/crop IDs at 720p and 1080p. Default before images come
from the signed CP1 original captures. All six current columns require a real
receipt for the supplied after commit. Optional --checks COMMIT XML arguments
add source-bound growth/material results; "inputs" records historical NUnit
snapshots separately. The frozen gate supplies the 11-size resolution pages.
Local links that exceed conservative Windows path lengths use a verified
content-addressed hard link or byte-for-byte copy next to the HTML.
"""
import argparse
from datetime import datetime, timedelta, timezone
import hashlib
from html import escape
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
from urllib.parse import quote
import xml.etree.ElementTree as ET

from PIL import Image

if __package__:
    from . import v114_review as cp1, v114_theme_albums as albums, v114_resolution as resolution
    from .v114_text_audit import contents
else:
    import v114_review as cp1, v114_theme_albums as albums
    import v114_resolution as resolution
    from v114_text_audit import contents


ROOT = cp1.ROOT
THEMES = {"default":"默认", "swiss":"瑞士现代主义", "sancai":"唐三彩陶坊",
          "comic":"爆彩连环漫画", "deco":"黑金装饰艺术", "glass":"彩绘玻璃"}
PHASES = {"before":"改前", "after":"当前候选"}
SIGNED_PAGE = "48710f805e74bc6e435e7698a13982192b7251decbd085f2d2549a2bfaab22c8"
SIGNED_INDEX = "19259316052be5eee2217d71db2e7b2b8b14ca88edd90a54190e481d095f3303"
FORMATS = {"cp1-dice":"%Y%m%d-%H%M%S-%f", "w4":"%Y%m%dT%H%M%S%fZ",
           "w5":"%Y%m%dT%H%M%S%fZ", "interaction":"%Y%m%d-%H%M%S"}
GROUPS = {"W2 骰子":"cp1-dice", "W3 封面":"cp1-dice", "W4 卡牌":"w4",
          "W5 商店弹窗":"w5", "W6 操作栏":"interaction", "W6 拖动":"interaction"}
ERRORS = (OSError, ValueError, KeyError, TypeError, IndexError, ET.ParseError, subprocess.CalledProcessError)


def inventory():
    cards = {}
    for mode, title in (("Table","桌面"),("Shop","货架"),("Compact","紧凑"),("Tile","图块")):
        for state, subtitle in (("plain","无附魔"),("enchanted","带附魔")):
            cards[f"{mode}-{state}"] = f"{title} · {subtitle}"
    for card in cp1.IDS:
        for state, subtitle in (("plain","无附魔"),("enchanted","带附魔")):
            for surface, title in (("hover","浮窗"),("detail","详情")):
                cards[f"{card}-{state}-{surface}"] = f"{card} · {subtitle} · {title}"
    def with_crops(frames):
        result = {}
        for key, title in frames.items():
            result[key] = title
            if key[:2] in {"01","02","03","04","05","06","10"}:
                result[key+"-native-crop"] = title+" · 原像素局部"
        return result
    return {"W2 骰子":with_crops(cp1.DICE),"W3 封面":with_crops(cp1.MENU),"W4 卡牌":cards,
            "W5 商店弹窗":cp1.PICK, "W6 操作栏":{"actions/"+k:v for k,v in cp1.ACTIONS.items()},
            "W6 拖动":{"drag/"+k:v for k,v in cp1.DRAG.items()}}


SCENES = inventory()


def within(folder, relative):
    path = (folder / relative).resolve()
    if Path(relative).is_absolute() or not path.is_relative_to(folder.resolve()):
        raise ValueError(f"Invalid relative evidence path: {relative}")
    return path


def checked_file(path, expected):
    if not re.fullmatch("[0-9a-f]{64}",expected) or albums.sha(albums.archive_path(path)) != expected:
        raise ValueError(f"SHA-256 differs: {path.name}")
    return path


def required_images(group, manifest, size, already_verified=False):
    data = cp1.read(albums.archive_path(manifest))
    if group == "interaction":
        filenames = [(r["group"]+"/"+r["name"]+".png",r) for r in data["frames"]]
    else:
        filenames = [(r.get("file") or r["name"],r) for r in data["images"]]
    expected = {key+".png" for title, scenes in SCENES.items() if GROUPS[title] == group for key in scenes}
    if len(filenames) != len(expected) or {name for name,_ in filenames} != expected:
        raise ValueError(f"{group} scene IDs, completeness or multiplicity differ")
    dimensions = tuple(map(int,size.split("x")))
    result = {}
    for name,row in filenames:
        path = within(manifest.parent,name)
        if not already_verified:
            checked_file(path,row["sha256"])
        if not already_verified or name.endswith("-native-crop.png"):
            with Image.open(albums.archive_path(path)) as im:
                expected_size = dimensions
                if name.endswith("-native-crop.png"):
                    x,y,w,h = map(int,row["crop"].split(","))
                    if min(x,y) < 0 or min(w,h) < 1 or x+w>dimensions[0] or y+h>dimensions[1]:
                        raise ValueError(f"Invalid native crop: {name}")
                    expected_size = (w,h)
                if im.format != "PNG" or im.size != expected_size:
                    raise ValueError(f"Wrong PNG dimensions: {name}")
                im.verify()
        result[name[:-4]] = path
    return result


def in_case(manifest, group, xml):
    matching = [c for c in ET.parse(xml).iter("test-case") if c.get("name","").startswith(cp1.ALBUM_CASES[group])]
    if len(matching)!=1 or matching[0].get("result")!="Passed":
        raise ValueError(f"{group} needs exactly one passing test")
    start, end = (datetime.fromisoformat(matching[0].get(k).replace("Z","+00:00")) for k in ("start-time","end-time"))
    stamp = datetime.strptime(manifest.parent.name,FORMATS[group]).replace(tzinfo=timezone.utc)
    if not start <= stamp < end+timedelta(seconds=1):
        raise ValueError(f"{group} capture is outside the bound NUnit test")


def load_attempt(attempt, head, theme, size, stage):
    receipt_file = attempt / "receipt.json"
    r = cp1.read(receipt_file)
    if (r["stage"],r["head"],r["theme"],r["size"]) != (stage,head,theme,size):
        raise ValueError("Receipt stage, SHA, theme or window differs")
    xml = within(attempt,r["xml"])
    bound = within(attempt,r["binding"])
    checked_file(bound,r["bindingSha256"])
    config = "DicePrototype/Assets/Game/Data/P0Config.json"
    inputs = {row["path"]:row["sha256"] for row in cp1.read(bound)["started"]["files"]}
    if not albums.nunit(xml):
        raise ValueError("Expected all four passing capture tests")
    frames = {}
    links = [receipt_file,xml,bound]
    # Validate names and the exact fixture time before letting the shared collector open its PNGs.
    for entry in r["manifests"]:
        group = entry["group"]
        path = within(attempt,entry["path"])
        checked_file(path,entry["sha256"])
        parts = path.relative_to(attempt).parts
        if len(parts)!=9 or parts[:3]!=("images",head,theme) or parts[4]!=group or parts[6]!=size:
            raise ValueError("Manifest stored outside its source/theme/group/GameView")
        data = cp1.read(albums.archive_path(path))
        if data.get("phase",parts[5])!=parts[5] or parts[5] not in ("before","sample"):
            raise ValueError("Runtime fixture variant does not match its own directory")
        if group!="interaction" and (data.get("configHash") or data.get("configSha256"))!=inputs[config]:
            raise ValueError("Capture used a different config than the bound window")
        in_case(path,group,xml)
        frames[group] = required_images(group,path,size,already_verified=True)
        links.append(path)
    rows = albums.manifests(attempt,head,theme,size)
    if rows != r["manifests"]:
        raise ValueError("Original manifests differ from the window receipt")
    albums.validate_binding(attempt,r,rows,ROOT)
    if set(frames)!=set(FORMATS):
        raise ValueError("Missing capture group")
    return frames, links


def signed_default(cp1_dir):
    path = checked_file(cp1_dir/"index.html",SIGNED_PAGE)
    index = cp1.read(checked_file(cp1_dir/"evidence-index.json",SIGNED_INDEX))
    if index["paired"]!=243 or len(index["pairs"])!=243:
        raise ValueError("Incomplete signed CP1 index")
    for digest,record in index["files"].items():
        asset = within(cp1_dir,record["asset"])
        if asset != cp1_dir/"assets"/(digest+".png"):
            raise ValueError("Signed CP1 asset name differs from its SHA-256")
        checked_file(asset,digest)
    return path.read_text(encoding="utf8"), index


def signed_before(cp1_dir, size, signed):
    page,index = signed
    run = index["capture_runs"]["before/"+size]
    xml = checked_file(within(ROOT,run["xml"]),run["xml_sha256"])
    binding = checked_file(within(ROOT,run["binding"]),run["binding_sha256"])
    frames = {}
    links = [xml,binding]
    for group in FORMATS:
        manifest = cp1.bound_album(cp1_dir.parent/group/"before"/size,group,xml)
        if albums.sha(manifest) not in page:
            raise ValueError("Manifest SHA-256 is absent from the signed page")
        frames[group] = required_images(group,manifest,size)
        links.append(manifest)
    return frames,links


class Page:
    def __init__(self, out, cp1_dir):
        self.out = out
        self.cache = cp1_dir.parent
        self.capture_runs = {}
        self.missing = 0
        self.paired = 0
        self.available = {"before":0,"after":0}
        self.issues = []
        self.shortened = {}

    def relative_url(self,path):
        return quote(os.path.relpath(path,self.out.parent).replace("\\","/"),safe="/:")

    def url(self,path):
        if len(str(path.absolute()))<225:
            return self.relative_url(path)
        if path not in self.shortened:
            source = albums.archive_path(path)
            digest = albums.sha(source)
            folder = self.out.parent/"files"
            folder.mkdir(parents=True,exist_ok=True)
            dest = folder/(digest+path.suffix)
            if not dest.is_file() or albums.sha(dest)!=digest:
                with tempfile.TemporaryDirectory(dir=folder) as temp:
                    candidate = Path(temp)/dest.name
                    try:
                        os.link(source,candidate)
                    except OSError:
                        shutil.copyfile(source,candidate)
                    checked_file(candidate,digest)
                    os.replace(candidate,dest)
            self.shortened[path] = self.relative_url(dest)
        return self.shortened[path]

    def source_link(self,path,label):
        return '<a href="'+self.url(path)+'">'+escape(label)+'</a>'

    def figure(self,path,label):
        if not path:
            return '<p class="empty">'+escape(label)+' · 待补</p>'
        url = self.url(path)
        origin = self.relative_url(path)
        return f'<a href="{url}" data-original="{origin}" title="打开原图"><img loading="lazy" src="{url}" alt="{escape(label)}"></a>'

    def cell(self,matrix,head,theme,size,stage):
        parent = matrix/stage/head/theme/size
        problems = []
        for attempt in sorted(parent.glob("*/"),reverse=True):
            if not (attempt/"receipt.json").is_file():
                problems.append(attempt.name+" 尚无完成收据")
                continue
            try:
                result = load_attempt(attempt,head,theme,size,stage)
                self.issues.extend(problems)
                return result
            except ERRORS as exc:
                problems.append(attempt.name+" "+str(exc))
        self.issues.extend(f"{theme} {size} {stage} · {e}" for e in problems)
        return {}, []

    def window(self,theme,size,old,new):
        result = [f'<section><h3>{escape(size)}</h3>']
        for label,(groups,links) in zip(PHASES.values(),(old,new)):
            source = " · ".join(self.source_link(p,p.name if p.name!="manifest.json" else
                next((g for g in FORMATS if g in p.parts),p.name)) for p in links)
            result.append("<p>"+label+" · "+(source if groups else "待补完整窗口收据")+"</p>")
        for name,scenes in SCENES.items():
            left = old[0].get(GROUPS[name],{})
            right = new[0].get(GROUPS[name],{})
            complete = sum(k in left and k in right for k in scenes)
            self.paired += complete
            self.missing += len(scenes)-complete
            self.available["before"] += sum(k in left for k in scenes)
            self.available["after"] += sum(k in right for k in scenes)
            result.append(f'<details><summary>{name} · {complete}/{len(scenes)} 组配对</summary>')
            if left or right:
                result.append('<div class="key"><b>改前</b><b>当前候选</b></div>')
                for key,title in scenes.items():
                    result.append('<article><h4>'+escape(title)+'</h4><div class="pair">'+
                                      self.figure(left.get(key),"改前 "+title)+self.figure(right.get(key),"当前 "+title)+'</div></article>')
            else:
                result.append("<p>两侧均待采集。</p>")
            result.append("</details>")
        return "".join(result)+"</section>"


def bound_cases(xml, head):
    binding = xml.with_suffix(".binding.json")
    data = cp1.read(binding)
    if within(ROOT,data["report"]["path"])!=xml:
        raise ValueError("NUnit binding names a different report")
    checked_file(xml,data["report"]["sha256"])
    start,end = data["started"],data["finished"]
    if start["assemblies"]!=end["assemblies"] or start["files"]!=end["files"]:
        raise ValueError("Inputs or assemblies changed during the supplemental run")
    paths = {r["path"]:r["sha256"] for r in start["files"]}
    # These cases use the real Core, config, visual code and fixtures. Compare the source
    # blobs in one Git batch to avoid accepting a same-named test built from different code.
    selected = [p for p in paths if (p.startswith("DicePrototype/Assets/Game/") and
               (p.endswith((".cs",".shader")) or p.endswith("/P0Config.json"))) or
               p=="DicePrototype/Assets/Resources/Data/CardText114.json"]
    required = {"DicePrototype/Assets/Game/Data/P0Config.json","DicePrototype/Assets/Resources/Data/CardText114.json",
                "DicePrototype/Assets/Game/Tests/PlayMode/V114GrowthJourneyPlayModeTests.cs",
                "DicePrototype/Assets/Game/Tests/PlayMode/V114ThemeRolloutPlayModeTests.cs"}
    if not required.issubset(selected):
        raise ValueError("Missing mandatory test or configuration inputs")
    if head:
        blobs = contents(head,selected)
        if any(blobs[p] is None or paths[p]!=hashlib.sha256(blobs[p]).hexdigest() for p in selected):
            raise ValueError("Bound code, shaders or config differ from the supplied commit")
    assemblies = {r["name"]:r["mvid"] for r in start["assemblies"]}
    return ET.parse(xml),assemblies


def supplemental_checks(page, xml, source, after):
    doc,assemblies = bound_cases(xml,source)
    sections = []
    for case in doc.iter("test-case"):
        name = case.get("name","")
        if not name.startswith(("PLAY_V114_CARD02_","PLAY_V114_CARD03_","PLAY_V114_THEMES_")):
            continue
        label = escape(name)+" · "+escape(case.get("result",""))
        material = re.fullmatch(r'PLAY_V114_THEMES_D09_EightVisibleLegendStates\("([a-z]+)"\)',name)
        if material and source and case.get("result")=="Passed":
            theme = material[1]
            # This directory is written by the test itself. Never select a sibling just by
            # its timestamp or borrow the same theme from another Unity invocation.
            matches = [Path(line.strip()) for line in (case.findtext("output") or "").splitlines()
                       if re.fullmatch(r".+[\\/]"+source+r"[\\/]"+theme+r"[\\/]\d+x\d+[\\/]\d+T\d+Z",line.strip())]
            if len(matches)!=1 or not matches[0].resolve().is_relative_to(ROOT):
                raise ValueError("No unique in-project D09 source in "+name)
            folder = matches[0].resolve()
            record = folder/"visible-dice.txt"
            lines = record.read_text(encoding="utf-8-sig").splitlines()
            header = dict(item.split("=",1) for item in lines[0].split())
            if (header["source"],header["theme"],header["config"],header["runtime"],header["tests"]) != (
                    source,theme,"p1.1.4",assemblies["DiceCraft.Runtime"],assemblies["DiceCraft.PlayModeTests"]):
                raise ValueError("D09 material report has a different source, theme or assembly")
            images = {}
            for line in lines[1:]:
                found = re.fullmatch(r"(on|hidden|restored) sha256=([a-f0-9]{64})",line)
                if found:
                    image = checked_file(folder/(found[1]+".png"),found[2])
                    if found[1] in images:
                        raise ValueError("Duplicate D09 capture")
                    with Image.open(image) as png:
                        if png.format!="PNG" or "x".join(map(str,png.size))!=folder.parent.name:
                            raise ValueError("Wrong D09 resolution")
                        png.verify()
                    images[found[1]] = image
            if set(images)!={"on","hidden","restored"}:
                raise ValueError("Incomplete D09 image set")
            refs = " · ".join(page.source_link(images[k],n) for k,n in
                              (("on","显示"),("hidden","隐藏"),("restored","恢复")))
            label += " · "+refs+" · "+page.source_link(record,"逐格像素")
        sections.append("<li>"+label+"</li>")
    if not sections:
        raise ValueError("The supplied NUnit contains no rollout or growth check")
    caption = "与候选源码一致的专项" if source==after else "历史开发回归"
    identity = source or ("当轮 Runtime MVID "+assemblies["DiceCraft.Runtime"]+" · Tests MVID "+assemblies["DiceCraft.PlayModeTests"])
    return (f'<details><summary>{caption} · {escape(xml.name)} · {len(sections)} 项</summary><p><code>{escape(identity)}</code> · '+
            page.source_link(xml,"原始 NUnit")+" · "+page.source_link(xml.with_suffix(".binding.json"),"输入与程序集绑定")+
            "</p><ul>"+"".join(sections)+"</ul></details>")


def resolution_gallery(page, gate_file, head):
    gate = cp1.read(gate_file)
    if gate.get("schema")!="v114-build-gate-1" or gate.get("sourceCommit")!=head:
        raise ValueError("Resolution gate belongs to a different release commit")
    refs = {r["path"]:r["sha256"] for r in gate["files"]}
    def bound(path):
        return checked_file(path,refs[path.relative_to(ROOT).as_posix()])
    matrix = within(ROOT,gate["matrix"]["path"])
    bound(checked_file(matrix,gate["matrix"]["sha256"]))
    index = cp1.read(matrix)
    if index["schema"]!="v114-theme-matrices-1" or set(index["reports"])!=set(THEMES):
        raise ValueError("Six named theme reports are required")
    sections = []
    for theme,title in THEMES.items():
        record = index["reports"][theme]
        report_file = bound(checked_file(within(ROOT,record["path"]),record["sha256"]))
        report = cp1.read(report_file)
        launches = cp1.read(bound(report_file.parent/"launches.json"))
        if (report["theme"]!=theme or report["status"]!="PASS" or not report["complete_matrix"]
                or set(launches)!=set(resolution.SIZES)):
            raise ValueError("Incomplete or mismatched resolution matrix: "+theme)
        rows = []
        for size in resolution.SIZES:
            launch = launches[size]
            if (launch["git"],launch["phase"],launch["theme"])!=(head,"after",theme):
                raise ValueError("Wrong resolution source/theme/phase: "+size)
            folder = report_file.parent/size
            shots = {}
            for name in resolution.PAGES:
                frame = cp1.read(bound(folder/(name+".json")))
                image = bound(folder/(name+".png"))
                if (frame["theme"]!=theme or frame["page"]!=name or frame["screenshotSha256"]!=refs[image.relative_to(ROOT).as_posix()]
                        or (frame["width"],frame["height"])!=tuple(map(int,size.split("x")))):
                    raise ValueError("Resolution frame identity differs: "+str(image))
                shots[name] = image
            rows.append("<details><summary>"+size+" · 15 页</summary><div class='pair'>"+
                        page.figure(shots["03-play-ready"],"对局")+page.figure(shots["10-shop"],"商店")+
                        "</div><p>"+" · ".join(page.source_link(p,n) for n,p in shots.items())+"</p></details>")
        sections.append("<details><summary>"+title+" · 11 档</summary><p>"+page.source_link(report_file,"巡检报告")+"</p>"+
                        "".join(rows)+"</details>")
    return "<p>"+page.source_link(gate_file,"冻结构建门禁")+" · "+page.source_link(matrix,"六套分辨率索引")+"</p>"+"".join(sections)


CSS = """body{font:16px/1.6 system-ui,sans-serif;color:#292522;background:#faf8f3;max-width:1160px;margin:auto;padding:24px}
h1,h2,h3,h4{line-height:1.3} small,code{overflow-wrap:anywhere} a{color:#175873;text-underline-offset:3px}
nav{display:flex;flex-wrap:wrap;gap:16px}section{padding-bottom:16px}details{border-top:1px solid #c9c2b5;padding:10px 0}
summary{cursor:pointer;font-weight:600}h4{margin:8px 0}.pair,.key{display:grid;grid-template-columns:1fr 1fr;gap:10px}
.key{position:sticky;top:0;background:#faf8f3}.pair img{display:block;max-width:100%;height:auto}
.empty{padding:14px;text-align:center;background:#efebe3;margin:0}article{padding:9px 0 18px}"""


def build(args):
    out, matrix, cp1_dir = args.out.resolve(), args.matrix.resolve(), args.cp1.resolve()
    if out.suffix.lower()!=".html" or any(out.is_relative_to(p) for p in (matrix,cp1_dir)):
        raise ValueError("Use a separate HTML file outside the capture matrix and signed CP1 directory")
    before, after = (albums.git(ROOT,"rev-parse","--verify",s+"^{commit}") for s in (args.before,args.after))
    if before==after:
        raise ValueError("Reference and rollout commits must differ")
    page = Page(out,cp1_dir)
    invalid = False
    try:
        signed = signed_default(cp1_dir)
        cp1_link = (page.source_link(cp1_dir/"index.html","已签 CP1 默认样例 · 243 组")+" · "+
                    page.source_link(cp1_dir/"evidence-index.json","签字时截图索引"))
    except ERRORS as exc:
        signed = None
        cp1_link = "CP1 页或索引与签字散列不符"
        page.issues.append(str(exc))
    nav = " ".join(f'<a href="#{k}">{v}</a>' for k,v in THEMES.items())
    sections = []
    for theme,title in THEMES.items():
        sections.append(f'<h2 id="{theme}">{title}</h2>')
        for size in albums.SIZES:
            if theme=="default":
                try:
                    old = signed_before(cp1_dir,size,signed) if signed else ({},[])
                except ERRORS as exc:
                    old = {},[]
                    page.issues.append(f"默认改前 {size} · {exc}")
            else:
                old = page.cell(matrix,before,theme,size,"before")
            new = page.cell(matrix,after,theme,size,"after")
            sections.append(page.window(theme,size,old,new))
    growth = []
    if signed:
        for size in albums.SIZES:
            try:
                run = signed[1]["capture_runs"]["sample/"+size]
                for key in ("xml","binding"):
                    checked_file(within(ROOT,run[key]),run[key+"_sha256"])
                page.capture_runs = {"sample":{size:run["xml"]}}
                row = cp1.Review.growth_supplement(page)
                if not row:
                    raise ValueError("缺少匹配的八幅成长实图")
                growth.append(row)
            except ERRORS as exc:
                page.issues.append(f"C56 {size} · {exc}")
                growth.append(f"<p>C56 {size} 的成长取证待补。</p>")
    sections.append("<h2>成长与文字</h2><p>下列 C56 画面来自签字时默认风格。"
                    "每档对照同一张卡的未成长与已成长分支。</p>"+("".join(growth) or "<p>待补已绑定的成长画面。</p>"))
    sections.append("<p>各主题的当前成长专项通过与否，以该候选的 NUnit 为准。"
                    "四组相册中的卡牌浮窗与详情可在上方逐图查看。</p><p>"+
                    page.source_link(cp1.DOCS/"CARD_FACE_TEXT.md","150 张卡面附录")+" · "+
                    page.source_link(cp1.DOCS/"TEXT_CHANGES.md","细则与界面文字表")+"</p>")
    sections.append("<h2>成长、卡面与八种材质的专项实测</h2>")
    if not args.checks:
        sections.append("<p>尚未附本轮专项 NUnit。收齐专项后在此核对实际结果及图鉴的显示、隐藏、恢复原图。</p>")
    for revision,filename in args.checks:
        try:
            revision = None if revision=="inputs" else albums.git(ROOT,"rev-parse","--verify",revision+"^{commit}")
            sections.append(supplemental_checks(page,Path(filename).resolve(),revision,after))
        except ERRORS as exc:
            page.issues.append(f"{filename} · {exc}")
            invalid = True
            sections.append("<p>"+escape(str(filename))+" 的专项来源未通过核对。</p>")
    sections.append("<h2>十一档分辨率</h2>")
    if args.gate.is_file():
        try:
            sections.append(resolution_gallery(page,args.gate.resolve(),after))
        except ERRORS as exc:
            page.issues.append("分辨率 · "+str(exc))
            invalid = True
            sections.append("<p>本次冻结门禁与六主题原图尚未匹配。</p>")
    else:
        sections.append("<p>待补该候选的六套冻结巡检。每套 11 个窗口，各 15 页。</p>")
    if signed:
        sections.append('<p><a href="'+page.url(cp1_dir/"index.html")+'#s6">查看签字时默认风格的分辨率对照</a></p>')
    if page.issues:
        sections.append("<h2>收据核对记录</h2><ul>"+"".join("<li>"+escape(s)+"</li>" for s in page.issues)+"</ul>")
    decision = page.source_link(cp1.DOCS/"CP1_DECISION.md","用户签署记录")
    html = ('<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">'
            '<title>V1.1.4 六种风格实图审阅</title><style>'+CSS+'</style><main><h1>V1.1.4 六种风格实图审阅</h1>'+
            f'<p><strong>{page.paired}/{page.paired+page.missing} 组同位实图已配对</strong> · 每组可点开两份原始 PNG。</p>'+
            f'<p>已核对改前 {page.available["before"]} 幅、当前候选 {page.available["after"]} 幅。</p>'+
            f'<p>五套推广改前 <code>{before}</code><br>当前候选 <code>{after}</code></p>'+
            '<p>默认风格改前图来自 CP1 所用的原版窗口。签字时的改后样例可单独查阅。</p><p>'+cp1_link+' · '+decision+
            '</p><nav>'+nav+'</nav>'+"".join(sections)+'</main></html>')
    out.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(dir=out.parent) as temp:
        pending = Path(temp)/"index.html"
        pending.write_text(html,encoding="utf8")
        os.replace(pending,out)
    print(f"{page.paired} paired / {page.paired+page.missing}; {len(page.issues)} receipt notes; {out}")
    return 2 if args.strict and (page.missing or not signed or invalid) else 0


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--before",required=True,help="Reference commit (five themed checkouts)")
    parser.add_argument("--after",required=True,help="One exact candidate commit for all six current themes")
    parser.add_argument("--matrix",type=Path,default=cp1.CACHE/"theme-rollout/matrix")
    parser.add_argument("--cp1",type=Path,default=cp1.CACHE/"review")
    parser.add_argument("--out",type=Path,default=cp1.CACHE/"theme-rollout/review/index.html")
    parser.add_argument("--checks",action="append",nargs=2,metavar=("COMMIT","NUNIT"),default=[],
                        help="Supplemental checks; use 'inputs' for historical XML bound only to its recorded inputs")
    parser.add_argument("--gate",type=Path,default=ROOT/"evidence/v114/unity/build-gate.json",
                        help="Link checked release matrix images once their frozen gate exists")
    parser.add_argument("--strict",action="store_true",help="Return 2 if any current or reference scene is missing")
    return build(parser.parse_args())


if __name__ == "__main__":
    raise SystemExit(main())
