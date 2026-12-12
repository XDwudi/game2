"""从 results.json 生成 RESULTS.md 用的表格（tables.md）。"""
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
res = json.loads((HERE / "results.json").read_text(encoding="utf-8"))
sc = json.loads((HERE / "selfcheck_results.json").read_text(encoding="utf-8"))
rows = res["rows"]
pct = lambda x: f"{x * 100:.1f}%"  # noqa: E731
L = []
L.append("| 行 | 骰组 / 开局效果 | 每手期望分 | 比 S0 | 中位数 | D1 三关连过 | 比 S0 | D3 三关连过 | 比 S0 | 5 连顺 | 4 连顺 | N 个相同 |")
L.append("| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |")
EFF = {"S2-L0": "全蓝 0 级", "S2-L1": "全蓝 1 级", "S2-L2": "全蓝 2 级（方案）", "S2-L3": "全蓝 3 级", "S3+C83": "+顺水推舟", "S3+C29": "+简单顺子",
       "S3a+C83": "+顺水推舟", "S3a+C29": "+简单顺子", "S4+C103": "+精兵简政 ×3"}
for row, r in rows.items():
    o, h, q = r["optimal"], r["hitRates"], r["ratioToS0"]
    name = res["sets"][r["set"]]["name"] + ("，" + EFF[row] if row in EFF else "")
    k = h["kindN"]
    L.append(f"| {row} | {name} | {o['ev']:.1f} | {q['ev']:.2f} | {o['median']} | {pct(o['stages']['D1']['passAll3'])} | {q['passAll3D1']:.2f} | "
             f"{pct(o['stages']['D3']['passAll3'])} | {q['passAll3D3']:.2f} | {pct(h['straight5'])} | {pct(h['straight4'])} | {k} 个 {pct(h['kind' + str(k)])} |")
L.append("")
d1 = rows["S0"]["optimal"]["stages"]["D1"]["targets"]
d3 = rows["S0"]["optimal"]["stages"]["D3"]["targets"]
L.append(f"| 行 | D1 第1关 ≥{d1[0]} | D1 第2关 ≥{d1[1]} | D1 第3关 ≥{d1[2]} | D1 三关 | D3 第1关 ≥{d3[0]} | D3 第2关 ≥{d3[1]} | D3 第3关 ≥{d3[2]} | D3 三关 |")
L.append("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |")
for row, r in rows.items():
    s = r["optimal"]["stages"]
    L.append(f"| {row} | " + " | ".join(pct(x) for x in s["D1"]["pass"]) + f" | {pct(s['D1']['passAll3'])} | "
             + " | ".join(pct(x) for x in s["D3"]["pass"]) + f" | {pct(s['D3']['passAll3'])} |")
L.append("")
names = {"scatter": "散点", "pair": "一对", "two_pair": "两对", "trips": "三条", "full_house": "葫芦", "quads": "四条", "five_kind": "五个相同",
         "straight": "顺子", "pair+straight": "一对+顺子", "two_pair+straight": "两对+顺子", "trips+straight": "三条+顺子"}
keys = ["scatter", "pair", "two_pair", "trips", "full_house", "quads", "five_kind", "straight"]
L.append("| 行 | " + " | ".join(names[k] for k in keys) + " | 含顺子 | 全红 | 全蓝 | 红组≥2 | 红组≥3 | 没交满 | 平均提交颗数 | 平均剩余投掷 |")
L.append("| --- | " + " | ".join("---:" for _ in keys) + " | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |")
for row, r in rows.items():
    o = r["optimal"]
    hs, sh = o["handShares"], o["shares"]
    extra = set(hs) - set(keys)
    assert not extra or all(hs[e] < 1e-12 for e in extra), (row, extra)
    L.append(f"| {row} | " + " | ".join(pct(hs.get(k, 0.0)) for k in keys) + " | " + " | ".join(
        pct(sh[k]) for k in ("straight", "all_red", "all_blue", "red_group_2plus", "red_group_3plus", "short_submit"))
        + f" | {sh['mean_submitted']:.2f} | {sh['mean_unused_rolls']:.2f} |")
(HERE / "tables.md").write_text("\n".join(L) + "\n", encoding="utf-8")
sys.stdout.reconfigure(encoding="utf-8")
print("\n".join(L))
print(sc["randomCardless"]["primaryHandsSeen"], sc["randomWithEffects"]["primaryHandsSeen"])
for r in rows:
    print(r, rows[r]["optimal"]["handShares"])
