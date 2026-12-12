"""W0B：起始骰组的裸起手精确动态规划（p1.1.5 计分，任意面表，4/5/6 颗骰）。

由 tools/balance_sim/opening_dp.py 的副本推广而来（原件不动；副本另存为 opening_dp_orig_copy.py，
只在自检里用它复现旧规则下的期望分）。任务书：docs/specs/v116/briefs/W0B_OPENING_SETS.md。

规则模型（p1.1.5，RULES_DELTA v115 §2、§3；全部数值读 P0Config.json）
------------------------------------------------------------------
* 每颗骰子有自己的 6 面表，每面 (点数, 是否红面)；各面等概率（配置里 baseWeight 都是 1）。
* 每手最多掷 totalRollsPerHand 次；每次掷完把任意几颗未锁骰锁定（锁定不可逆），锁定数不超过
  提交栏格数 initialSubmitCapacity；随时可以提交已锁定的骰子（至少 1 颗）；最后一次掷完必须提交。
  锁满提交栏或没有未锁骰时不能再掷。
* 得分 = floor(B × H × R × M)，A = 0（没有黄金面、没有加成卡）：
  B = 提交点数和 + bonusPerUnusedRoll × 剩余投掷次数；
  H = max(1, 同点牌型 + 顺子 + 散点 + 颜色 + 顺水推舟)，全部 0 级（深蓝的全蓝等级另设）；
  R = redRewards[最大同点红组颗数]；M = 精兵简政（C103）的一档因子。
* 顺子：最长连续点数段 L ≥ Lreq，Lreq = max(C29.minimumStraightLength, minStraightLength − k × C29.lengthReductionPerSource)。
* 顺水推舟（C83）：有顺子时 H 加 growthStart（不算成长）。

策略与指标
----------
* 期望分：每手独立、期望分最大的精确策略（Fraction 精确）。平局取法同旧脚本（子集字典序、先提交后继续掷）。
* 凑顺子 / 凑 N 个相同：以“最终提交里含有该结构”的概率最大为目标的精确策略。
* 过关：每关 submissionsPerStage 手独立同分布、都用期望分最大的策略，得分和 ≥ 目标的概率（浮点卷积）。
  这是近似：真实玩家会按目标调整策略；第 3 关首领的减益、第 2 关高压关的挑战目标都没有算。
"""
from __future__ import annotations

import bisect
import itertools
import json
import sys
import time
from collections import Counter, defaultdict
from fractions import Fraction
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[4]
CONFIG = ROOT / "DicePrototype" / "Assets" / "Game" / "Data" / "P0Config.json"


def load_cfg():
    return json.loads(CONFIG.read_text(encoding="utf-8-sig"))


# ---------------------------------------------------------------- scoring (p1.1.5, card-less + three fixed effects)

def longest_run(pips):
    best = run = 0
    prev = None
    for v in sorted(set(pips)):
        run = run + 1 if prev is not None and v == prev + 1 else 1
        best = max(best, run)
        prev = v
    return best


class Rules:
    """p1.1.5 计分（无卡）加可选的固定开局效果。"""

    def __init__(self, cfg, colour_levels=None, c29=0, c83=False, c103=False, permanent=5, hand_levels=None):
        hands = {h["id"]: h for h in cfg["handDefinitions"]}
        hl = hand_levels or {}
        self.mult = {hid: h["baseMult100"] + h["incrementPerLevel100"] * hl.get(hid, 0) for hid, h in hands.items()}
        self.prio = {hid: h["structuralPriority"] for hid, h in hands.items()}
        cl = colour_levels or {}
        self.colour = {c["id"]: c["baseAdd100"] + c["addPerLevel100"] * cl.get(c["id"], 0) for c in cfg["colorDefinitions"]}
        self.red_table = {r["count"]: r["factor100"] for r in cfg["redRewards"]}
        self.red_max = max(self.red_table)
        self.bonus = cfg["bonusPerUnusedRoll"]
        ctl = {c["id"]: c["parameters"] for c in cfg["controllers"]}
        p29 = ctl["C29"]
        self.need = max(p29["minimumStraightLength"], cfg["minStraightLength"] - c29 * p29["lengthReductionPerSource"])
        self.c83_add = ctl["C83"]["growthStart"] if c83 else 0
        self.factor = Fraction(1)
        if c103:
            p = ctl["C103"]
            if permanent <= p["strictMaxOwnedPermanentDice"]:
                self.factor = Fraction(p["strictScoreMultiplier100"], 100)
            elif permanent <= p["maxOwnedPermanentDice"]:
                self.factor = Fraction(p["scoreMultiplier100"], 100)
            elif permanent <= p["looseMaxOwnedPermanentDice"]:
                self.factor = Fraction(p["looseScoreMultiplier100"], 100)
        self.desc = {"colourLevels": dict(cl), "c29Sources": c29, "c83": c83, "c103": c103, "permanent": permanent,
                     "straightRequiredLength": self.need, "c83HandAdd100": self.c83_add, "c103Factor": str(self.factor)}

    def classify(self, faces):
        """faces: 序列 (pip, red)。返回 dict：primary、chosen、straight、colour、redGroup、H100、R100。"""
        pips = [f[0] for f in faces]
        n = len(pips)
        counts = Counter(pips)
        vals = counts.values()
        max_same = max(vals)
        pair_kinds = sum(1 for v in vals if v >= 2)
        trip_kinds = sum(1 for v in vals if v >= 3)
        matched = []
        if max_same >= 2: matched.append("pair")
        if pair_kinds >= 2: matched.append("two_pair")
        if max_same >= 3: matched.append("trips")
        if any(a >= 3 and any(kb != ka and b >= 2 for kb, b in counts.items()) for ka, a in counts.items()):
            matched.append("full_house")
        if pair_kinds >= 3: matched.append("three_pair")
        if max_same >= 4: matched.append("quads")
        if trip_kinds >= 2: matched.append("two_trips")
        if max_same >= 5: matched.append("five_kind")
        if pair_kinds >= 4: matched.append("four_pair")
        if max_same >= 6: matched.append("six_kind")
        if max_same >= 7: matched.append("seven_kind")
        if max_same >= 8: matched.append("eight_kind")
        chosen = max(matched, key=lambda h: (self.mult[h], self.prio[h])) if matched else None
        group = self.mult[chosen] if chosen else 0
        L = longest_run(pips)
        straight_hit = L >= self.need
        structural = matched + (["straight"] if straight_hit else [])
        primary = max(structural, key=lambda h: self.prio[h]) if structural else "scatter"
        scatter = self.mult["scatter"] if primary == "scatter" else 0
        nred = sum(1 for f in faces if f[1])
        colour = "all_red" if nred == n else "all_blue" if nred == 0 else None
        col = self.colour[colour] if colour else 0
        H = max(100, group + (self.mult["straight"] if straight_hit else 0) + scatter + col
                + (self.c83_add if straight_hit else 0))
        reds = Counter(f[0] for f in faces if f[1])
        rg = max(reds.values()) if reds else 0
        R = self.red_table[min(rg, self.red_max)]
        return {"primary": primary, "chosen": chosen, "straight": straight_hit, "runLength": L, "colour": colour,
                "redGroup": rg, "H100": H, "R100": R, "maxSame": max_same}

    def score(self, faces, unused):
        if not faces:
            return 0
        c = self.classify(faces)
        B = sum(f[0] for f in faces) + self.bonus * unused
        v = Fraction(B * c["H100"] * c["R100"], 10000) * self.factor
        return v.numerator // v.denominator


# ---------------------------------------------------------------- dice sets

def std_face(p, red_pips=(1, 4)):
    return (p, p in red_pips)


def die(pips, red_pips=(1, 4), all_blue=False):
    return tuple((p, False) if all_blue else std_face(p, red_pips) for p in pips)


STD = (1, 2, 3, 4, 5, 6)


class DiceSet:
    def __init__(self, name, dice, cap, rolls):
        types = []
        ids = []
        for d in dice:
            d = tuple(d)
            if d not in types:
                types.append(d)
            ids.append(types.index(d))
        self.name = name
        self.types = tuple(types)
        self.dice = tuple(sorted(ids))
        self.cap = cap
        self.rolls = rolls
        self.n = len(dice)
        self._outcomes = {}
        self._subs = {}
        self._remove = {}
        self.face_dist = [tuple((f, Fraction(c, 6)) for f, c in sorted(Counter(t).items())) for t in self.types]

    def outcomes(self, unlocked):
        """掷 unlocked（类型编号的排序元组）的全部无序结果：[(排序的 ((类型, 面), …), Fraction)]。"""
        hit = self._outcomes.get(unlocked)
        if hit is not None:
            return hit
        acc = defaultdict(Fraction)
        for combo in itertools.product(*(self.face_dist[t] for t in unlocked)):
            p = Fraction(1)
            for _, q in combo:
                p *= q
            key = tuple(sorted((t, f) for t, (f, _) in zip(unlocked, combo)))
            acc[key] += p
        out = tuple(sorted(acc.items()))
        assert sum(p for _, p in out) == 1
        self._outcomes[unlocked] = out
        return out

    def subs(self, combo):
        hit = self._subs.get(combo)
        if hit is None:
            hit = self._subs[combo] = tuple(sorted({s for k in range(len(combo) + 1) for s in itertools.combinations(combo, k)}))
        return hit

    def remove(self, unlocked, sub):
        key = (unlocked, sub)
        hit = self._remove.get(key)
        if hit is None:
            c = Counter(unlocked)
            c.subtract(t for t, _ in sub)
            hit = self._remove[key] = tuple(sorted(c.elements()))
        return hit


class Solver:
    """terminal(locked_faces, unused) -> Fraction/int；求最大化其期望的精确策略。"""

    def __init__(self, ds: DiceSet, terminal):
        self.ds = ds
        self.terminal_fn = terminal
        self._t, self._w, self._b, self._d = {}, {}, {}, {}

    def terminal(self, locked, unused):
        key = (locked, unused)
        v = self._t.get(key)
        if v is None:
            v = self._t[key] = self.terminal_fn(locked, unused)
        return v

    def roll_value(self, locked, unlocked, r):
        key = (locked, unlocked, r)
        v = self._w.get(key)
        if v is None:
            v = sum((p * self.best(locked, unlocked, combo, r - 1)[0] for combo, p in self.ds.outcomes(unlocked)), Fraction(0))
            self._w[key] = v
        return v

    def best(self, locked, unlocked, combo, remaining):
        key = (locked, unlocked, combo, remaining)
        hit = self._b.get(key)
        if hit is not None:
            return hit
        cap = self.ds.cap
        bv, bc = None, None
        for s in self.ds.subs(combo):
            if len(locked) + len(s) > cap:
                continue
            new = tuple(sorted(locked + tuple(f for _, f in s)))
            rest = self.ds.remove(unlocked, s)
            if new:
                v = self.terminal(new, remaining)
                if bv is None or v > bv:
                    bv, bc = v, (new, rest, 0)
            if remaining > 0 and len(new) < cap and rest:
                v = self.roll_value(new, rest, remaining)
                if bv is None or v > bv:
                    bv, bc = v, (new, rest, 1)
        self._b[key] = (bv, bc)
        return bv, bc

    def value(self):
        return self.roll_value((), self.ds.dice, self.ds.rolls)

    def final_distribution(self, locked=(), unlocked=None, r=None):
        if unlocked is None:
            unlocked, r = self.ds.dice, self.ds.rolls
        key = (locked, unlocked, r)
        d = self._d.get(key)
        if d is not None:
            return d
        acc = defaultdict(Fraction)
        for combo, p in self.ds.outcomes(unlocked):
            _, (new, rest, act) = self.best(locked, unlocked, combo, r - 1)
            if act == 0:
                acc[(new, r - 1)] += p
            else:
                for k, q in self.final_distribution(new, rest, r - 1).items():
                    acc[k] += p * q
        d = self._d[key] = dict(acc)
        return d


# ---------------------------------------------------------------- metrics

def pass_probability(dist, target, hands):
    one = sorted((s, float(p)) for s, p in dist.items())
    total = {0: 1.0}
    for _ in range(hands - 1):
        nxt = defaultdict(float)
        for a, pa in total.items():
            for b, pb in one:
                nxt[a + b] += pa * pb
        total = nxt
    scores = [s for s, _ in one]
    tail = [0.0] * (len(one) + 1)
    for i in range(len(one) - 1, -1, -1):
        tail[i] = tail[i + 1] + one[i][1]
    return sum(pa * tail[bisect.bisect_left(scores, target - a)] for a, pa in total.items())


def straight_terminal(length):
    return lambda locked, unused: Fraction(1 if longest_run([f[0] for f in locked]) >= length else 0)


def kind_terminal(k):
    return lambda locked, unused: Fraction(1 if max(Counter(f[0] for f in locked).values()) >= k else 0)


def ev_block(ds, rules, cfg):
    solver = Solver(ds, rules.score)
    t0 = time.time()
    ev = solver.value()
    finals = solver.final_distribution()
    dist = defaultdict(Fraction)
    prim = defaultdict(Fraction)
    sh = defaultdict(Fraction)
    for (locked, unused), p in finals.items():
        s = rules.score(locked, unused)
        dist[s] += p
        c = rules.classify(locked)
        name = c["primary"] if c["primary"] in ("straight", "scatter") or not c["straight"] else c["primary"] + "+straight"
        prim[name] += p
        if c["straight"]: sh["straight"] += p
        if c["colour"] == "all_red": sh["all_red"] += p
        if c["colour"] == "all_blue": sh["all_blue"] += p
        if c["redGroup"] >= 3: sh["red_group_3plus"] += p
        if c["redGroup"] >= 2: sh["red_group_2plus"] += p
        if len(locked) < min(ds.cap, ds.n): sh["short_submit"] += p
        sh["mean_submitted"] += p * len(locked)
        sh["mean_unused_rolls"] += p * unused
    assert sum(finals.values()) == 1
    assert sum(dist.values()) == 1
    check = sum((s * p for s, p in dist.items()), Fraction(0))
    assert check == ev, (check, ev)
    hands = cfg["submissionsPerStage"]
    stages = {}
    for d in ("D1", "D3"):
        targets = [int(t) for t in next(x for x in cfg["difficulties"] if x["id"] == d)["normalTargets"][:3]]
        ps = [pass_probability(dist, t, hands) for t in targets]
        allp = 1.0
        for q in ps:
            allp *= q
        stages[d] = {"targets": targets, "pass": ps, "passAll3": allp}
    keys = ("straight", "all_red", "all_blue", "red_group_2plus", "red_group_3plus", "short_submit", "mean_submitted", "mean_unused_rolls")
    sdist = sorted(dist.items())
    cum, med = Fraction(0), None
    for s, p in sdist:
        cum += p
        if med is None and cum >= Fraction(1, 2):
            med = s
    return {
        "ev": float(ev), "evExact": f"{ev.numerator}/{ev.denominator}",
        "median": med, "min": sdist[0][0], "max": sdist[-1][0],
        "handShares": {k: float(v) for k, v in sorted(prim.items(), key=lambda kv: -kv[1])},
        "shares": {k: float(sh[k]) for k in keys},
        "stages": stages,
        "seconds": round(time.time() - t0, 1),
        "scoredHands": len(solver._t),
    }, solver


def prob_block(ds, cache):
    """凑顺子（5 连、4 连）与凑 N 个相同的最大命中率；只与骰子与投掷次数有关，按骰面表缓存。"""
    key = (ds.types, ds.dice, ds.cap, ds.rolls)
    if key in cache:
        return cache[key]
    t0 = time.time()
    k = min(5, ds.n, ds.cap)
    out = {}
    for name, term in (("straight5", straight_terminal(5)), ("straight4", straight_terminal(4)), (f"kind{k}", kind_terminal(k))):
        v = Solver(ds, term).value()
        out[name] = float(v)
        out[name + "Exact"] = f"{v.numerator}/{v.denominator}"
    out["kindN"] = k
    out["seconds"] = round(time.time() - t0, 1)
    cache[key] = out
    return out


# ---------------------------------------------------------------- the sets of the brief

def build_sets(cfg):
    cap = cfg["initialSubmitCapacity"]
    rolls = cfg["totalRollsPerHand"]
    std = die(STD)
    sets = {
        "S0": DiceSet("S0 标准", [std] * 5, cap, rolls),
        "S1": DiceSet("S1 赤红(1/4/6 红)", [die(STD, (1, 4, 6))] * 5, cap, rolls),
        "S1a": DiceSet("S1a 赤红备选(1/2/4 红)", [die(STD, (1, 2, 4))] * 5, cap, rolls),
        "S2": DiceSet("S2 深蓝(全蓝面)", [die(STD, all_blue=True)] * 5, cap, rolls),
        "S3": DiceSet("S3 阶梯", [die((1, 1, 2, 2, 3, 3)), die((2, 2, 3, 3, 4, 4)), die((3, 3, 4, 4, 5, 5)),
                                 die((4, 4, 5, 5, 6, 6)), std], cap, rolls),
        "S3a": DiceSet("S3a 阶梯备选", [std, std, std, die((1, 2, 3, 1, 2, 3)), die((4, 5, 6, 4, 5, 6))], cap, rolls),
        "S4": DiceSet("S4 精兵(4 颗)", [std] * 4, cap, rolls),
        "S5": DiceSet("S5 人海(6 颗)", [std] * 6, cap, rolls),
    }
    rows = [
        ("S0", "S0", {}),
        ("S1", "S1", {}),
        ("S1a", "S1a", {}),
        ("S2-L0", "S2", {"colour_levels": {"all_blue": 0}}),
        ("S2-L1", "S2", {"colour_levels": {"all_blue": 1}}),
        ("S2-L2", "S2", {"colour_levels": {"all_blue": 2}}),
        ("S2-L3", "S2", {"colour_levels": {"all_blue": 3}}),
        ("S3", "S3", {}),
        ("S3+C83", "S3", {"c83": True}),
        ("S3+C29", "S3", {"c29": 1}),
        ("S3a", "S3a", {}),
        ("S3a+C83", "S3a", {"c83": True}),
        ("S3a+C29", "S3a", {"c29": 1}),
        ("S4", "S4", {}),
        ("S4+C103", "S4", {"c103": True}),
        ("S5", "S5", {}),
    ]
    return sets, rows


def main():
    out = sys.stdout
    cfg = load_cfg()
    sets, rows = build_sets(cfg)
    only = set(sys.argv[1:])
    results = {"config": {"path": "DicePrototype/Assets/Game/Data/P0Config.json", "configVersion": cfg["configVersion"],
                          "sha256": __import__("hashlib").sha256(CONFIG.read_bytes()).hexdigest(),
                          "totalRollsPerHand": cfg["totalRollsPerHand"], "submissionsPerStage": cfg["submissionsPerStage"],
                          "initialSubmitCapacity": cfg["initialSubmitCapacity"], "bonusPerUnusedRoll": cfg["bonusPerUnusedRoll"]},
               "sets": {}, "rows": {}}
    prob_cache = {}
    solvers = {}
    for sid, ds in sets.items():
        results["sets"][sid] = {"name": ds.name, "dice": [[list(f) for f in ds.types[t]] for t in ds.dice],
                                "capacity": ds.cap, "rolls": ds.rolls}
    for row, sid, kw in rows:
        if only and row not in only:
            continue
        ds = sets[sid]
        rules = Rules(cfg, permanent=ds.n, **kw)
        block, solver = ev_block(ds, rules, cfg)
        solvers[row] = (rules, solver)
        pb = prob_block(ds, prob_cache)
        results["rows"][row] = {"set": sid, "effects": rules.desc, "optimal": block, "hitRates": pb}
        print(f"{row:8s} EV {block['ev']:8.2f}  D1 all3 {block['stages']['D1']['passAll3']*100:6.2f}%  "
              f"D3 all3 {block['stages']['D3']['passAll3']*100:6.2f}%  str5 {pb['straight5']*100:6.2f}%  str4 {pb['straight4']*100:6.2f}%  "
              f"kind{pb['kindN']} {pb['kind' + str(pb['kindN'])]*100:6.2f}%  ({block['seconds']}s + {pb['seconds']}s)", file=out, flush=True)
    if "S0" in results["rows"]:
        base = results["rows"]["S0"]["optimal"]
        for row, r in results["rows"].items():
            o = r["optimal"]
            r["ratioToS0"] = {"ev": o["ev"] / base["ev"],
                              "passAll3D1": o["stages"]["D1"]["passAll3"] / base["stages"]["D1"]["passAll3"],
                              "passAll3D3": o["stages"]["D3"]["passAll3"] / base["stages"]["D3"]["passAll3"]}
    if not only:
        (HERE / "results.json").write_text(json.dumps(results, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        # Every hand the EV solvers scored, for the full cross-check against tools/v115_golden.py.
        dump = {}
        for row, (rules, solver) in solvers.items():
            dump[row] = [[[list(f) for f in locked], unused, int(v)] for (locked, unused), v in solver._t.items()]
        (HERE / "scored_hands.json").write_text(json.dumps(dump), encoding="utf-8")
    return results


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
