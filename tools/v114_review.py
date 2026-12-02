"""Build the local CP1 review page from real phase-paired Unity GameView captures."""
import argparse
from datetime import datetime, timedelta, timezone
from functools import lru_cache
import hashlib
from html import escape
import json
import os
from pathlib import Path
import re
import shutil
from urllib.parse import quote
from xml.etree import ElementTree

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
CACHE = ROOT / "artifacts/cache/v114"
DOCS = ROOT / "docs/specs/v114"
SIZES = ("1280x720", "1366x768", "1600x900", "1920x1080", "2560x1440", "3840x2160",
         "1280x800", "1920x1200", "2560x1600", "2560x1080", "3440x1440")
PAIR_SIZES = ("1920x1080", "1280x720")
ZOOM_SIZES = ("1280x720", "1920x1080", "2560x1440", "3840x2160")
IDS = "C02 C09 C29 C41 C45 C47 C54 C56 C64 C100 C115 C137".split()
DICE = {"04-pool": "骰池", "05-locked-row": "提交栏", "06-inspect": "查看骰子", "07-eight-finishes": "八种骰面", "08-shop": "商店右栏", "09-shop-under-dialog": "弹窗下的商店骰子", "10-weight-five": "权重 5 的黄金面"}
MENU = {"01-menu-empty": "无存档", "02-new-run": "新局弹窗的托盘", "03-menu-saved": "有存档"}
PICK = {"study": "指定升级", "custom-upgrades": "自选改造", "face-S1": "选择骰子", "face-S2": "选择骰面", "face-S3": "确认改造"}
ACTIONS = dict(zip(("01-ready", "02-rolling", "03-rolled", "04-pending", "05-locked", "06-unlock"),
                   ("准备", "投掷中", "掷后", "选中", "锁定", "可撤回")))
DRAG = {"01-picked": "拿起", "02-moving": "移动中让位", "03-landed": "放下"}
ALBUM_CASES = {"cp1-dice": "PLAY_V114_CAPTURE01_", "interaction": "PLAY_V114_CAPTURE02_",
               "w4": "PLAY_V114_CP1_Cards_", "w5": "PLAY_V114_CP1_Picker_",
               "c56-tour": "PLAY_V114_CARD03_C56OneBlueSubmissionChangesAllFourOwnedViews"}
SIGNATURES = {"D09": "骰子的画法与八种状态", "M03": "封面构图", "C06": "卡面、浮窗与详情",
              "C10": "拖动回馈", "P05": "指定升级与自选改造", "T03": "附录 A、细则与界面文字",
              "S08": "分辨率与小字清晰度", "IMPORT": "是否将 512 与多级渐远纹理推广到其余插画"}


def read(path):
    return json.loads(path.read_text("utf-8-sig"))


def digest(path):
    with path.open("rb") as source:
        hashed = hashlib.sha256()
        for chunk in iter(lambda: source.read(1 << 20), b""):
            hashed.update(chunk)
        return hashed.hexdigest()


def plain(path):
    try:
        return path.resolve().relative_to(ROOT.resolve()).as_posix()
    except ValueError:
        return str(path)


def text_cell(s):
    return escape(s.strip().replace("\x60", "")).replace("&lt;br&gt;", "<br>").replace("&lt;br/&gt;", "<br>")


def render_tables(markdown):
    result, rows, sections = [], [], 0
    def flush():
        if len(rows) >= 2:
            result.append("<div class=scroll><table><thead><tr>" + "".join("<th>"+text_cell(v)+"</th>" for v in rows[0]) + "</tr></thead><tbody>")
            for row in rows[2:]:
                result.append("<tr>"+"".join("<td>"+text_cell(v)+"</td>" for v in row)+"</tr>")
            result.append("</tbody></table></div>")
        count = max(0, len(rows) - 2)
        rows.clear()
        return count
    for line in markdown.splitlines():
        if line.startswith("|") and line.endswith("|"):
            rows.append(line[1:-1].split("|"))
        else:
            sections += flush()
            if line.startswith("### "):
                result.append("<h4>"+escape(line[4:])+"</h4>")
            elif line.strip() and line.strip() != "---":
                result.append("<p>"+text_cell(line).replace("**","")+"</p>")
    sections += flush()
    return "".join(result), sections


def tables_from(markdown):
    # Sentinel closes the last Markdown table and counts its rows.
    return render_tables(markdown.rstrip() + "\n\n---")


def editorial_focus(face_section, detail_section):
    """Quote the current editorial source at the decision point. Missing or ambiguous text needs review."""
    opening = detail_section.split("### 14 张容易误读的卡", 1)[1].split("### 术语与旧入口", 1)[0]
    details = detail_section.split("### 道具、服务、骰面改造与战利品", 1)[0]
    def row(section, code, width):
        found = [line[1:-1].split("|") for line in section.splitlines()
                 if line.startswith("| " + code + " ") and line.endswith("|")]
        if len(found) != 1 or len(found[0]) != width:
            raise ValueError(code + " 审阅行缺失或不唯一")
        return [text_cell(value) for value in found[0]]
    def focus(title, original, proposed, reason):
        return f"<p><strong>{title}</strong><br>原稿　{original}<br>拟用　{proposed}<br>核对　{reason}</p>"
    c05 = row(opening,"C05",4)
    c85 = row(opening,"C85",4)
    f85, f123 = (row(face_section,code,5) for code in ("C85","C123"))
    c120, c121 = (row(details,code,5) for code in ("C120","C121"))
    short = re.findall(r"C123 的角标短句写[^。]*?建议短句“([^”]+)”", opening)
    if len(short) != 1:
        raise ValueError("C123 待确认的卡面短句缺失或不唯一")
    return ("<aside id=wording-focus><h3>文字签署重点</h3>"
            "<p>这五张属于签署后推广的稿件。可以逐项注明采纳、改写的具体文字或保留待议。完整三表在下方。</p>"
            + focus(c85[0]+" · 浮窗首句",f85[3]+"，附录备注“"+f85[4]+"”",c85[2],c85[3])
            + focus(f123[0]+" "+f123[1]+" · 卡面短句",f123[3],text_cell(short[0]),row(details,"C123",5)[2])
            + focus(c05[0]+" · 浮窗首句",c05[1],c05[2],c05[3])
            + focus("C120 拔苗助长、C121 大事化小 · 选面范围",
                    row(face_section,"C120",5)[3]+" / "+row(face_section,"C121",5)[3],
                    c120[2]+" / "+c121[2],"两张卡都要逐颗永久骰选面，再分别处理上限或下限。") + "</aside>")


def bound_album(parent, group, xml):
    """Find the album written by this actual test, even when later W1 runs used the old shader."""
    binding_path = xml.with_suffix(".binding.json")
    binding = read(binding_path)
    if digest(xml) != binding["report"]["sha256"] or (ROOT / binding["report"]["path"]).resolve() != xml.resolve():
        raise ValueError("NUnit 与源码绑定中的报告不符")
    cases = [case for case in ElementTree.parse(xml).iter("test-case")
             if case.get("name", "").startswith(ALBUM_CASES[group])]
    if len(cases) != 1 or cases[0].get("result") != "Passed":
        raise ValueError(f"{xml.name} 未包含该组唯一且通过的采集用例")
    case = cases[0]
    start, finish = [datetime.fromisoformat(case.attrib[field].replace("Z", "+00:00"))
                     for field in ("start-time", "end-time")]
    # NUnit timestamps have whole-second precision. The capture generators use UTC, down to milliseconds.
    matches = []
    formats = {"interaction": "%Y%m%d-%H%M%S", "cp1-dice": "%Y%m%d-%H%M%S-%f",
               "w4": "%Y%m%dT%H%M%S%fZ", "w5": "%Y%m%dT%H%M%S%fZ", "c56-tour": "%Y%m%dT%H%M%S%fZ"}
    for manifest in parent.glob("*/manifest.json"):
        try:
            timestamp = datetime.strptime(manifest.parent.name, formats[group]).replace(tzinfo=timezone.utc)
        except ValueError:
            continue
        if start <= timestamp < finish + timedelta(seconds=1):
            matches.append(manifest)
    if len(matches) != 1:
        raise ValueError(f"{xml.name} 对应该组 {len(matches)} 份画面清单，应为一份")
    album = read(matches[0])
    runtime = album.get("runtimeMvid", album.get("runtime"))
    tests = album.get("testsMvid", album.get("tests"))
    for phase in ("started", "finished"):
        assemblies = {a["name"]: a["mvid"] for a in binding[phase]["assemblies"]}
        if not runtime or not tests or (runtime, tests) != (assemblies["DiceCraft.Runtime"], assemblies["DiceCraft.PlayModeTests"]):
            raise ValueError(f"{xml.name} 的程序集与画面清单不符")
    return matches[0]


class Review:
    def __init__(self, cache, out, base_run, sample_run, capture_runs=None):
        self.cache, self.out = cache, out
        self.runs = {"before": base_run, "sample": sample_run}
        self.capture_runs = capture_runs
        self.album_bindings = {}
        self.files, self.errors, self.sources, self.pairs, self.snapshots = {}, [], {}, [], {}
        (out/"assets").mkdir(parents=True, exist_ok=True)

    def link(self, path):
        try:
            return quote(os.path.relpath(path, self.out).replace("\\", "/"), safe="/:-")
        except ValueError:  # Local source and optional report destination are on different Windows drives.
            return path.resolve().as_uri()

    def source_link(self, path, label):
        return '<a href="'+self.link(path)+'">'+escape(label)+'</a>'

    def picture(self, path, size=None, expected=None, provenance=None):
        if not path or not path.is_file():
            return None
        cache_key = (path, size, expected)
        if cache_key in self.snapshots:
            return self.snapshots[cache_key]
        try:
            sha = digest(path)
            if expected and expected.lower() != sha:
                raise ValueError("SHA-256 与采集清单不符")
            with Image.open(path) as shot:
                if shot.format != "PNG" or (size and shot.size != tuple(map(int,size.split("x")))):
                    raise ValueError(f"截图尺寸或格式不符，实际 {shot.size} / {shot.format}")
                shot.verify()
            asset = self.out/"assets"/(sha+".png")
            if not asset.exists() or digest(asset) != sha:
                shutil.copyfile(path, asset)
            self.files[sha] = {"file": plain(path), "asset": asset.relative_to(self.out).as_posix(), "source": plain(provenance) if provenance else None}
            self.snapshots[cache_key] = asset
            return asset
        except (ValueError, OSError) as exc:
            self.errors.append(f"{plain(path)} — {exc}")
            return None

    def manifest(self, group, phase, size):
        key = (group, phase, size)
        if key in self.sources:
            return self.sources[key]
        parent = self.cache/group/phase/size
        result = (None, {})
        if self.capture_runs is None:
            matches = sorted(parent.glob("*/manifest.json"), reverse=True)
        else:
            try:
                xml = ROOT / self.capture_runs[phase][size]
                matches = [bound_album(parent, group, xml)]
                binding = xml.with_suffix(".binding.json")
                self.album_bindings[phase+"/"+size] = {"xml":plain(xml), "xml_sha256":digest(xml),
                                                       "binding":plain(binding), "binding_sha256":digest(binding)}
            except (OSError, KeyError, TypeError, ValueError, ElementTree.ParseError) as exc:
                self.errors.append(f"{group}/{phase}/{size} 的采集轮次无法核对 — {exc}")
                matches = []
        if matches:
            path = matches[0]  # Never fill an incomplete current session with older frames.
            try:
                data = read(path)
                if data.get("phase", phase) != phase or group == "cp1-dice" and data.get("completed") is not True:
                    raise ValueError("当前轮尚未完成或阶段不符")
                if data.get("width") is not None and (data["width"],data["height"]) != tuple(map(int,size.split("x"))):
                    raise ValueError("清单窗口与所选分辨率不符")
                if not data.get("unity") or not any(data.get(k) for k in ("runtime","runtimeHash","runtimeMvid")):
                    raise ValueError("缺少 Unity 或运行程序集标识")
                if group in ("w4", "w5"):
                    hashes = (data.get(key) for key in ("runtimeHash", "testHash", "configHash"))
                    if not all(isinstance(value, str) and re.fullmatch(r"[a-fA-F0-9]{64}", value) for value in hashes):
                        raise ValueError("实例采集缺少实际程序集或配置哈希")
                items = {}
                for item in data.get("images", data.get("frames", [])):
                    name = item.get("file", item.get("name", ""))
                    if group == "interaction":
                        name = item["group"]+"/"+name.removesuffix(".png")+".png"
                    if not name or not re.fullmatch(r"[\w./-]+\.png",name) or ".." in Path(name).parts:
                        raise ValueError("截图记录含无效路径")
                    if name in items or not re.fullmatch(r"[0-9a-fA-F]{64}",item.get("sha256","")):
                        raise ValueError("截图哈希缺失或路径重复")
                    items[name] = item["sha256"]
                for pkg, count in (("w4",56),("w5",5),("interaction",9)):
                    if group == pkg and len(items) != count:
                        raise ValueError(f"当前轮只有 {len(items)} / {count} 张")
                result = (path, items)
            except (OSError, KeyError, ValueError) as exc:
                self.errors.append(f"{plain(path)} — {exc}")
        self.sources[key]=result
        return result

    def from_manifest(self, group, phase, size, name):
        manifest, items = self.manifest(group, phase, size)
        filename = name+".png"
        if filename not in items:
            return None
        return self.picture(manifest.parent/filename, size, items[filename], manifest)

    def render_pic(self, item, label):
        if not item:
            return '<div class=missing>缺少该侧实图</div>'
        return '<a href="'+self.link(item)+'"><img loading=lazy src="'+self.link(item)+'" alt="'+escape(label,quote=True)+'"></a>'

    def pair(self, label, before, sample):
        self.pairs.append({"label":label,"before":bool(before),"sample":bool(sample)})
        return '<div class=pair><div class=caption>'+escape(label)+'</div><figure>'+self.render_pic(before,label+" · 基线")+'<figcaption>变更前</figcaption></figure><figure>'+self.render_pic(sample,label+" · 样例")+'<figcaption>默认风格样例</figcaption></figure></div>'

    def captures(self, group, labels, size):
        return "".join(self.pair(lbl+" · "+size,*(self.from_manifest(group,phase,size,name) for phase in ("before","sample"))) for name,lbl in labels.items())

    def resolution(self, phase):
        return self.cache/"resolution"/("after" if phase=="sample" else phase)/self.runs[phase]

    @lru_cache(maxsize=None)
    def res_image(self, phase, size, name):
        folder = self.resolution(phase)
        frame = folder/size/(name+".json")
        shot = folder/size/(name+".png")
        if not frame.exists() or not shot.exists():
            return None
        try:
            d = read(frame)
            launches = read(folder/"launches.json")
            evidence = launches[size]["evidence"]
            if (d["width"],d["height"])!=tuple(map(int,size.split("x"))) or d["page"]!=name or not launches[size]["correct_view"]:
                raise ValueError("画面或 GameView 尺寸不符")
            if digest(ROOT/evidence["binding"])!=evidence["binding_sha256"] or digest(ROOT/evidence["xml"])!=evidence["xml_sha256"]:
                raise ValueError("NUnit 运行绑定不符")
            if not re.fullmatch(r"[0-9a-fA-F]{64}",d.get("screenshotSha256","")):
                raise ValueError("量测元数据缺少同帧 PNG 哈希")
            return self.picture(shot,size,expected=d["screenshotSha256"],provenance=frame)
        except (ValueError, OSError, KeyError) as exc:
            self.errors.append(f"{plain(frame)} — {exc}")
            return None

    def montage(self, phase):
        image=Image.new("RGB",(876,len(SIZES)*150),(244,242,237))
        draw=ImageDraw.Draw(image)
        present=0
        for row,size in enumerate(SIZES):
            draw.text((9,row*150+65),size,fill="#292622")
            for col,page in enumerate(("04-play-rolled","10-shop")):
                img=self.res_image(phase,size,page)
                if img:
                    with Image.open(img) as shot:
                        shot.thumbnail((362,142),Image.Resampling.LANCZOS)
                        image.paste(shot.convert("RGB"),(115+col*380,row*150+(150-shot.height)//2))
                    present+=1
                else:
                    draw.text((120+col*380,row*150+65),"missing",fill="#90523f")
        if not present:
            return None
        name=self.out/(phase+"-resolution.png")
        image.save(name)
        return name

    def crop_edge(self,phase,size,kind):
        folder=self.resolution(phase)
        # Refer to the same named object, page and local anchor on both sides.
        # Crop coordinates follow its own ink profile; no guessed screens or unrelated props.
        pairs=self.edge_pairs(size,kind)
        if not pairs: return None
        page,target,a,b=pairs
        record=a if phase=="before" else b
        file=self.res_image(phase,size,page)
        if not file:return None
        with Image.open(file) as shot:
            x,y=int(record["x"]),shot.height-1-int(record["y"])
            clip=shot.crop((x-6,y-12,x+50,y+12)).resize((224,96),Image.Resampling.NEAREST)
        name=self.out/(phase+"-"+size+"-"+kind+"-edge.png")
        clip.save(name)
        return name

    @staticmethod
    def attributed_edges(page, kind):
        rows = {}
        for edge in read(page)["edges"]:
            control = edge.get("withoutSurface", [])
            n = len(control)
            if (edge.get("measurementVersion") != 2 or n < 4 or len(edge.get("withoutForeground", [])) != n
                    or len(edge.get("foregroundDifference", [])) != n):
                continue
            if edge["path"].split("/", 1)[0] != kind or edge.get("lane") not in (1, 2, 3):
                continue
            if edge["transition"] < 0 or len(control) != len(edge["luminance"]):
                continue
            if 0 <= edge.get("bandStart", -1) < edge.get("bandEnd", -1) < len(control):
                rows[(edge["path"], edge["lane"])] = edge
        return rows

    def edge_pairs(self,size,kind):
        for page in ("04-play-rolled","10-shop","00-menu"):
            aa=self.resolution("before")/size/(page+".json")
            bb=self.resolution("sample")/size/(page+".json")
            if not aa.exists() or not bb.exists():continue
            try:
                rows=[self.attributed_edges(f,kind) for f in (aa,bb)]
                shared=sorted(set(rows[0])&set(rows[1]),key=lambda edge:(edge[0],abs(edge[1]-2),edge[1]))
                if shared:
                    key=shared[0]
                    return page,key[0],rows[0][key],rows[1][key]
            except (OSError,KeyError,ValueError) as exc:self.errors.append(str(exc))
        return None

    def overview(self):
        lines=[self.pair("11 档对局与商店，点图查看拼图",self.montage("before"),self.montage("sample"))]
        for size in SIZES:
            lines.append("<details><summary>"+size+" · 对局与商店</summary>")
            for page,title in (("04-play-rolled","对局"),("10-shop","商店")):
                lines.append(self.pair(size+" · "+title,*(self.res_image(p,size,page) for p in ("before","sample"))))
            lines.append("</details>")
        lines.append("<h3>墨线局部</h3><p>按同一画面、对象和边线位置截取，四倍最近邻放大。</p>")
        for size in ZOOM_SIZES:
            for kind,label in (("panel","面板"),("button","按钮"),("card","卡框")):
                lines.append(self.pair(size+" · "+label,*(self.crop_edge(p,size,kind) for p in ("before","sample"))))
        comparison=self.cache/"resolution"/"cp1-compare"
        estimates=comparison/"illustrations.json"
        lines.append("<h3>插画导入与内存</h3>")
        try:
            est=read(estimates)
            self.errors.extend(est.get("integrity",[]))
            lines.append("<p>"+self.source_link(estimates,"查看逐张纹理估算")+"。Profiler 驻留字节来自编辑器。包内纹理载荷按各 mip 的格式和块数估计，压缩发行包差值须另以同设置构建核实。</p><table><tr><th>12 张合计<th>变更前<th>样例<th>差值")
            for key,title in (("profiler_bytes","编辑器纹理对象字节"),("gpu_payload_bytes","预计包内纹理载荷字节")):
                a,b=est["bytes"].get("before_"+key),est["bytes"].get("after_"+key)
                lines.append("<tr><td>"+title+"<td>"+str(a)+"<td>"+str(b)+"<td>"+(str(b-a) if a is not None and b is not None else "缺测"))
            lines.append("</table>")
        except (ValueError,KeyError,OSError):
            lines.append("<p class=note>尚无两轮插画载荷与内存估算。</p>")
            self.errors.append("分辨率插画估算缺失")
        for size in ZOOM_SIZES:
            lines.append("<details><summary>"+size+" · 12 张插画局部</summary>")
            for card in IDS:
                imgs=[]
                for phase in ("before","sample"):
                    # Stringent source check: crop the paired real 14-illustrations frame directly.
                    img=self.res_image(phase,size,"14-illustrations")
                    if img:
                        with Image.open(img) as shot:
                            scale=min(shot.width/1920,shot.height/1080)
                            idx=IDS.index(card)
                            x=(shot.width-1920*scale)/2+(100+idx%6*300)*scale
                            y=(shot.height-1080*scale)/2+(180+idx//6*398)*scale
                            tile=shot.crop(tuple(round(q) for q in (x,y,x+176*scale,y+176*scale)))
                            tile=tile.resize((tile.width*2,tile.height*2),Image.Resampling.NEAREST)
                        img=self.out/(phase+"-"+size+"-"+card+".png")
                        tile.save(img)
                    imgs.append(img)
                lines.append(self.pair(size+" · "+card,*imgs))
            lines.append("</details>")
        for phase in ("before","sample"):
            report=self.resolution(phase)/"report.json"
            if report.exists():
                obj=read(report)
                complete = (obj.get("complete_matrix") is True and set(obj.get("scope", [])) == set(SIZES)
                            and all(obj.get("measurements", {}).get(size, {}).get("pages") == 15 for size in SIZES))
                if not complete:
                    self.errors.append(f"{plain(report)} 未完成 11 档各 15 页的窗口化巡检")
                self.errors.extend(plain(report)+" — "+issue for issue in obj.get("integrity", []))
                if phase == "sample" and (obj.get("status") != "PASS" or obj.get("findings")):
                    self.errors.append(f"{plain(report)} 的样例巡检仍有未处理项")
                lines.append("<details><summary>"+("基线" if phase=="before" else "样例")+"巡检 · "+escape(obj.get("status","未知"))+"</summary>")
                lines.append("<p>"+self.source_link(report,"完整报告")+"</p><ul>")
                items=obj.get("integrity",[])+obj.get("findings",[])
                lines.extend("<li>"+escape(s)+"</li>" for s in items)
                for key,note in obj.get("resolved",{}).items():
                    if isinstance(note,dict):
                        summary = escape(key+" → "+note.get("reason",""))
                        record = escape(json.dumps(note, ensure_ascii=False, sort_keys=True, indent=2))
                        lines.append(f"<li><details><summary>{summary}</summary><pre>{record}</pre></details></li>")
                    else:
                        lines.append("<li>"+escape(f"{key} → {note}")+"</li>")
                lines.append("</ul></details>")
            else:self.errors.append(plain(report)+" 缺失")
        return "".join(lines)

    def text_tables(self):
        a=DOCS/"CARD_FACE_TEXT.md"; b=DOCS/"TEXT_CHANGES.md"
        if not a.exists() or not b.exists():self.errors.append("文字原表缺失");return "<p>缺少原表。</p>"
        aa=a.read_text("utf-8");bb=b.read_text("utf-8")
        selected=(("附录 A · 卡面文字",aa.split("## 2 卡牌表",1)[1].split("\n## ",1)[0],a,150),
                  ("细则改动",bb.split("## 细则表",1)[1].split("## 界面文字表",1)[0],b,None),
                  ("界面文字改动",bb.split("## 界面文字表",1)[1].split("## 签署",1)[0],b,None))
        try:
            parts=[editorial_focus(selected[0][1],selected[1][1])]
        except (IndexError, ValueError) as exc:
            self.errors.append("文字签署重点需复核 "+str(exc))
            parts=["<p>文字签署重点缺少来源。请打开下方原稿复核。</p>"]
        for name,section,path,required in selected:
            rendered,count=tables_from(section)
            if not count or required and count!=required:self.errors.append(name+" 行数异常 "+str(count))
            parts.append("<details><summary>"+name+" · "+str(count)+" 行</summary><p>"+self.source_link(path,"原稿")+" · SHA-256 <code>"+digest(path)+"</code></p>"+rendered+"</details>")
        return "".join(parts)

    def growth_supplement(self):
        runs = self.capture_runs or {}
        views = {"table":"对局卡", "shop":"商店图块", "hover":"图块浮窗", "result":"整局结果"}
        sections = []
        for size in PAIR_SIZES:
            report = runs.get("growth", {}).get(size) or runs.get("sample", {}).get(size)
            if not report:
                continue
            try:
                xml = ROOT / report
                manifest = bound_album(self.cache/"c56-tour"/size, "c56-tour", xml)
                data = read(manifest)
                binding = read(xml.with_suffix(".binding.json"))
                if (data["completed"] is not True or data["test"] != ALBUM_CASES["c56-tour"]
                    or f"{data['width']}x{data['height']}" != size or len(data["frames"]) != 8):
                    continue
                for end in ("started", "finished"):
                    assemblies = {a["name"]: a["dllSha256"] for a in binding[end]["assemblies"]}
                    files = {a["path"]: a["sha256"] for a in binding[end]["files"]}
                    if (data["runtimeHash"] != assemblies["DiceCraft.Runtime"] or data["testHash"] != assemblies["DiceCraft.PlayModeTests"]
                        or data["configHash"] != files["DicePrototype/Assets/Game/Data/P0Config.json"]
                        or data["cardTextHash"] != files["DicePrototype/Assets/Resources/Data/CardText114.json"]):
                        raise ValueError("成长取证的程序集或配置不匹配")
                frames = {(f["branch"],f["view"]):f for f in data["frames"]}
                owners = {(f["runId"],f["instanceId"],f["acquiredSerial"]) for f in frames.values()}
                if len(owners) != 1:
                    continue
                links = []
                for branch,amount in (("control","+1"),("grown","+1.4")):
                    for view,title in views.items():
                        f = frames[branch,view]
                        file = manifest.parent / f"{branch}-{view}.png"
                        expected = ("加成 " if view in ("table","hover") else "") + amount
                        if (f["file"] != file.name or digest(file) != f["sha256"] or f["label"] != expected
                            or (f["growth"],f["currentHundredths"]) != ((0,100) if branch == "control" else (40,140))
                            or (view == "hover" and f["growthLabel"] != ("已成长 +0" if branch == "control" else "已成长 +0.4"))):
                            raise ValueError("成长画面或读数不匹配")
                        with Image.open(file) as shot:
                            if shot.format != "PNG" or shot.size != (data["width"],data["height"]):
                                raise ValueError("成长画面格式或窗口不匹配")
                            shot.verify()
                        links.append(self.source_link(file,title+" "+amount))
                refs = self.source_link(xml,"专项 NUnit")+" · "+self.source_link(manifest,"原始清单")
                sections.append("<details><summary>C56 同一实例成长 · "+size+" · 8 张实拍</summary><p>"+refs+"</p><p>"+" · ".join(links)+"</p></details>")
            except (OSError,KeyError,TypeError,ValueError,ElementTree.ParseError):
                continue
        return "".join(sections)

    def build(self):
        sections={}
        sections["骰子"]= "".join(self.captures("cp1-dice",DICE,s) for s in PAIR_SIZES)
        sections["封面"]= "".join(self.captures("cp1-dice",MENU,s) for s in PAIR_SIZES)
        card_labels={m+"-"+suffix:display+" · "+en for m,display in (("Table","桌面"),("Shop","商店"),("Compact","紧凑"),("Tile","图块"))
                     for suffix,en in (("plain","无附魔"),("enchanted","带附魔"))}
        parts=[]
        for size in PAIR_SIZES:
            parts.append(self.captures("w4",card_labels,size))
            for card in IDS:
                labels={card+"-"+tag+"-"+state:card+" · "+en+" · "+lbl for tag,en in (("plain","无附魔"),("enchanted","带附魔"))
                        for state,lbl in (("hover","浮窗"),("detail","详情"))}
                parts.append("<details><summary>"+card+" · "+size+" · 浮窗和详情</summary>"+self.captures("w4",labels,size)+"</details>")
        sections["卡牌"]="".join(parts)
        sections["商店弹窗"]="".join(self.captures("w5",PICK,s) for s in PAIR_SIZES)
        for name,subset,labels in (("操作栏","actions",ACTIONS),("卡牌拖动","drag",DRAG)):
            sections[name]="".join(self.captures("interaction",{subset+"/"+k:v for k,v in labels.items()},s) for s in PAIR_SIZES)
        sections["分辨率"]=self.overview()
        sections["三份文字表"]=self.text_tables()
        sections["人工签署"]="<table><tr><th>验收项<th>决定内容<th>状态"+ "".join("<tr><td>"+key+"<td>"+label+"<td>待用户签署" for key,label in SIGNATURES.items())+"</table>"
        links=[]
        for (pkg,phase,size),(path,_) in self.sources.items():
            if path:links.append("<li>"+self.source_link(path,pkg+" / "+phase+" / "+size)+" · <code>"+digest(path)+"</code></li>")
        extras=[]
        for group in ("w4","w5","actions","drag"):
            for size in PAIR_SIZES:
                for path in sorted((self.cache/group/size).glob("*.png")):
                    extras.append("<li>"+self.source_link(path,group+" / "+size+" / "+path.stem)+"</li>")
        refs="<p>"+self.source_link(self.out/"evidence-index.json","逐图记录、配对状态与来源")+" · "+self.source_link(DOCS/"RESOLUTION_NOTES.md","源素材核验、字体定义与估算")+"</p>"
        if self.errors:
            refs+="<p>下列来源或实测记录仍须补齐，完整审阅门禁尚未通过。</p>"
        extra="<details><summary>专项用例附图 · "+str(len(extras))+" 张</summary><p>可打开单独查看。前后配对采用上方带图像哈希的采集清单。</p><ul>"+"".join(extras)+"</ul></details>"
        sections["来源与缺项"]="<ul>"+"".join(links)+"</ul>"+refs+extra+"<ul>"+"".join("<li>"+escape(msg)+"</li>" for msg in sorted(set(self.errors)))+"</ul>"+self.growth_supplement()
        paired=sum(x["before"] and x["sample"] for x in self.pairs)
        header="<h1>V1.1.4 · CP1 审阅</h1><p>默认风格在 Windows 窗口化 Unity GameView 中的基线与样例。"
        header+=f"同位前后对照 {paired} / {len(self.pairs)} 组。图缺一侧时会保留空位。4K 与超宽未在真机验证。</p>"
        html="<html lang=zh-CN><meta charset=utf-8><meta name=viewport content='width=device-width, initial-scale=1'><title>V1.1.4 · CP1 审阅</title><style>"+STYLE+"</style><main>"+header
        html+="<nav>"+"".join('<a href="#s'+str(i)+'">'+escape(t)+'</a>' for i,t in enumerate(sections))+"</nav>"
        html+="".join('<section id="s'+str(i)+'"><h2>'+name+'</h2>'+content+'</section>' for i,(name,content) in enumerate(sections.items()))+"</main></html>"
        (self.out/"index.html").write_text("<!doctype html>"+html,"utf-8")
        index={"schema":"v114-cp1-review-1","paired":paired,"expected":len(self.pairs),"pairs":self.pairs,"files":self.files,
               "issues":sorted(set(self.errors)),"user_decision":"pending","resolution_runs":self.runs,
               "capture_runs":self.album_bindings}
        (self.out/"evidence-index.json").write_text(json.dumps(index,ensure_ascii=False,indent=2)+"\n","utf-8")
        return index


STYLE = """
*{box-sizing:border-box}body{margin:0;background:#f5f3ee;color:#252421;font:16px/1.55 -apple-system,BlinkMacSystemFont,'Segoe UI','Microsoft YaHei',sans-serif}
main{max-width:1480px;margin:0 auto;padding:2rem}h1,h2,h3{line-height:1.18}h1{font-size:2.4rem}h2{margin:2.8rem 0 .8rem}h3{margin-top:2rem}nav{display:flex;gap:1rem;flex-wrap:wrap;border-block:1px solid #b1ada3;padding:1rem 0}
a{color:#285746}figure{margin:0;min-width:0}.pair{display:grid;grid-template-columns:1fr 1fr;gap:.4rem 1rem;margin:1rem 0 1.5rem}.caption{grid-column:1/-1;font-weight:650}
figure img{background:#fff;display:block;width:auto;max-width:100%;max-height:520px;margin:auto}figure a,.missing{display:grid;align-items:center;min-height:56px;background:#e8e5de}
figcaption{font-size:.82rem;color:#5c5b54}.missing,.note{color:#7b4129}.missing{padding:1rem;text-align:center}details{margin:.55rem 0;background:white;border:1px solid #dbd7ce;border-radius:4px;padding:.6rem .9rem}
summary{cursor:pointer;font-weight:600}.scroll{overflow:auto}table{border-collapse:collapse;width:100%;background:white;margin:.6rem 0}th,td{border:1px solid #d3d0c9;padding:.45rem .6rem;text-align:left;vertical-align:top}th{background:#efede8}code{font-size:.8rem;overflow-wrap:anywhere}
@media(max-width:700px){main{padding:1rem}.pair{gap:.2rem .4rem}figure img{width:100%}}
"""


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache",type=Path,default=CACHE)
    parser.add_argument("--out",type=Path)
    parser.add_argument("--before-run",default="cp1",help="Folder ID under resolution/before")
    parser.add_argument("--sample-run",default="cp1",help="Folder ID under resolution/after")
    parser.add_argument("--capture-runs",type=Path,help="JSON mapping before/sample and window size to NUnit XML paths; optional growth mapping for separate C56 runs")
    parser.add_argument("--require-complete",action="store_true",help="Return nonzero on any missing pair or invalid evidence")
    args=parser.parse_args()
    out=args.out or args.cache/"review"
    signed=ROOT/"evidence/v114/review/approvals.json"
    if signed.is_file():
        decision=read(signed).get("cp1",{})
        pack=decision.get("reviewPack",{}).get("path")
        if decision.get("status")=="approved" and pack and (out/"index.html").resolve()==(ROOT/pack).resolve():
            parser.error("此目录的页面与截图索引已经签署。请用 --out 指定新审阅目录。")
    capture_path=args.capture_runs or args.cache/"review-inputs.json"
    capture_runs=read(capture_path) if args.capture_runs or capture_path.exists() else None
    review=Review(args.cache.resolve(),out.resolve(),args.before_run,args.sample_run,capture_runs)
    if args.require_complete and capture_runs is None:
        review.errors.append("完整审阅需要在 review-inputs.json 或 --capture-runs 中指明 W10 和默认样例的 NUnit 报告")
    result=review.build()
    print(f"{out/'index.html'}  |  {result['paired']}/{result['expected']} paired  |  {len(result['issues'])} source/measurement issues  |  user signature pending")
    return int(args.require_complete and (result["paired"]!=result["expected"] or bool(result["issues"])))


if __name__=="__main__":
    raise SystemExit(main())
