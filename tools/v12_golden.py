"""Independent p1.2.0 reference scorer, rule functions, golden vectors and the bulk comparison file
(docs/specs/v12/RULES_DELTA.md; hand-over package docs/specs/v12/briefs/G1_GOLDEN.md).

Written from the rules text and the configuration data only. It never reads or runs the game's C# code, its tests or the
balance simulator, nor the reports written against them. It starts from tools/v117_golden.py (the previous reference,
written the same way). New here, from the p1.2.0 text:

* the four set cards C142, C69, C146, C57 (section 2) and the nineteen link cards (section 3) in the scorer (marked "v12");
* the ladder set: one more submit slot, five dice with two pips each (section 4);
* the pure functions of sections 3.4, 3.5, 3.7, 4 and 5 (GoldenFunctionsV12.json);
* old samples: every vector of p1.1.6 and p1.1.7 is computed again. What changed is in GoldenRescoredV12.json.

    python tools/v12_golden.py verify            # rules contract, old samples, build, hand checks, coverage
    python tools/v12_golden.py write             # verify, then write the three GoldenXxxV12.json files
    python tools/v12_golden.py check             # verify, then fail if the files on disk differ from `write`
    python tools/v12_golden.py coverage          # print the clause -> sample id table (docs/specs/v12/G1_NOTES.md)
    python tools/v12_golden.py readings          # print the open readings with the samples that depend on them
    python tools/v12_golden.py old               # print the old-sample report
    python tools/v12_golden.py bulk --out F --cases 36000 --seed N [--jobs 4]     # the bulk comparison file (never committed)
    python tools/v12_golden.py bulk-coverage F   # print the RULES_DELTA 10.1 table of a bulk file

Every card number is read from P0Config.json (p1.2.0). The hand-computed values inside the samples are written with the
numbers of the text; when the calibration changes a number, `verify` names every hand value that has to be worked out again.
Readings chosen where the text leaves room are in OPEN_READINGS (copied into the file headers, see docs/specs/v12/G1_NOTES.md).
"""
import copy
import hashlib
import json
import multiprocessing
import sys
from collections import Counter, OrderedDict
from contextlib import contextmanager
from fractions import Fraction
from pathlib import Path

sys.dont_write_bytecode = True

ROOT = Path(__file__).resolve().parents[1]
TOOLS = ROOT / "tools"
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))

import v116_golden as base  # noqa: E402  (helpers and the unchanged pure functions)
import v117_golden as v117  # noqa: E402  (the previous reference: dice kinds, the trait, the sample shorthand, face functions)
import v12_config  # noqa: E402  (only baseline(): the shipped p1.1.7 configuration)
from v116_golden import (ALWAYS, BASE_ENCHANT_ID, BASE_GROWTH, COND_GROWTH, DIAMOND_ONLY_SCORING, FACE_CARDS, GOLD_ABILITY_ID,  # noqa: E402
                         ADD_FIXED, ADD_GROWTH, GROWTH, HAND_GROWTH, ITEM_FACTOR_ID, LIFETIME_PERMANENT, LIFETIME_TEMPORARY, MULT_ENCHANT_ID,
                         MULT_FIXED, MULT_GROWTH, NEW_GROWTH, PLAN_GROWTH, REMOVED, SCORING, SMALL_HANDS, STARS, card_params, enchants_of,
                         final_score, halve_add, halve_factor, halve_hand_mult, level_after, longest_run, modifier_of, occupied_slots,
                         required_length, resolve_sources, stage_budgets, star_of, straight_members)
from v117_golden import (GROWING_TRAITS, KINDS, TRAIT_CARDS, TRAIT_ID, Rng, automatic_tags, canonical, cards_of, compress, dice_of,  # noqa: E402
                         face_id, face_ids, flip_pip, kind_of_die, load, max_pip, opposite_face, random_faces, require, standard_faces,
                         trait_of, trait_source)

DATA = ROOT / "DicePrototype" / "Assets" / "Game" / "Data"
CONFIG = DATA / "P0Config.json"
SCORES = DATA / "GoldenScoresV12.json"
FUNCTIONS_FILE = DATA / "GoldenFunctionsV12.json"
RESCORED = DATA / "GoldenRescoredV12.json"
OLD_V116, OLD_V117, OLD_FUNCTIONS = DATA / "GoldenScoresV116.json", DATA / "GoldenScoresV117.json", DATA / "GoldenFunctionsV117.json"
CONFIG_VERSION = "p1.2.0"
SCHEMA, FUNCTIONS_SCHEMA, RESCORED_SCHEMA = "v12-golden-1", "v12-functions-1", "v12-rescored-1"
RANDOM_CASES, RANDOM_SEED = 300, 20261230

# Sections 2 and 3: the 23 cards whose rule changed, with the clause that changed them. C07 and C18 change only through
# C102 and C104.
CHANGED = OrderedDict((
    ("C142", "2-a"), ("C69", "2-b"), ("C146", "2-d"), ("C57", "2-e"),
    ("C108", "3.1"), ("C70", "3.1"), ("C50", "3.1"), ("C76", "3.1"), ("C06", "3.1"), ("C27", "3.1"),
    ("C49", "3.2"), ("C153", "3.2"), ("C91", "3.2"), ("C19", "3.2"), ("C105", "3.2"), ("C148", "3.2"),
    ("C102", "3.3-a"), ("C104", "3.3-b"), ("C63", "3.3-c"), ("C137", "3.4"), ("C135", "3.5"), ("C46", "3.6"), ("C161", "3.7")))

# Section 4: the starting set of a trait, its slots (start, most) and what the set adds to the submit capacity (4-b, 4-c).
SET_OF_TRAIT = {None: ("std", 5, 7, 0), "C25": ("red", 3, 5, 0), "C103": ("elite", 2, 4, 0), "C83": ("ladder", 2, 5, 1),
                "C86": ("pairs", 3, 5, 0), "C89": ("gold", 2, 5, 0), "C81": ("oct", 2, 4, 0)}


def load_config():
    return load(CONFIG)


# ---- the scorer -----------------------------------------------------------------------------------------------------

def score(inp, cfg, drop_effect=None):
    """Score one frozen submission. The ten steps are those of tools/v117_golden.py; the p1.2.0 changes are marked "v12".
    Returns (expected, info). `drop_effect` removes one effect code of the modifier; it exists for coverage analysis only."""
    ctl = {c["id"]: c for c in cfg["controllers"]}
    retired_cards = set(cfg.get("removedControllerIds", [])) | REMOVED
    for c in inp["controllers"]:
        require(c["definitionId"] not in retired_cards, f"retired controller {c['definitionId']!r} (RULES_DELTA v113 §6.1): illegal input")
        require(c["definitionId"] in ctl, f"unknown controller {c['definitionId']!r}")
        require(star_of(c) in STARS, f"star {star_of(c)!r} (RULES_DELTA v116 §2.1-c)")
    par = lambda cid: ctl[cid]["parameters"]  # noqa: E731  (the one-star parameters)
    param_cache = {}

    def P(s):
        """v116 §2.2-a: the parameters this source reads (its diamondParameters when it reads two stars)."""
        key = (s["ability"], s["star"])
        if key not in param_cache:
            d = dict(ctl[key[0]]["parameters"])
            if key[1] == 2:
                d.update(ctl[key[0]].get("diamondParameters", {}))
            param_cache[key] = d
        return param_cache[key]
    hands = {h["id"]: h for h in cfg["handDefinitions"]}
    colors_def = {c["id"]: c for c in cfg["colorDefinitions"]}
    instances = inp["controllers"]
    modifier_id = inp["modifierId"] or ""
    modifier = modifier_of(cfg, modifier_id)
    fx = set(modifier["effects"]) if modifier else set()
    fx.discard(drop_effect)
    amount = modifier["amount"] if modifier else 0
    disabled = set(inp["disabledControllerIds"])
    item_mult = inp["scoreItemMultiplier"]
    require(item_mult in (0, 2), "scoreItemMultiplier must be 0 or 2")
    require(not (inp["redWave"] and inp["blueWave"]), "red wave and blue wave cannot both be active")

    # v117 3-c: the trait is the leftmost source. It is not an instance, so no mimic binding, count, slot, rarity or disabled
    # list below can see it.
    trait = trait_source(inp)
    require(TRAIT_ID not in {c["instanceId"] for c in instances} | disabled, "TRAIT is reserved for the trait (v117 3-c)")
    sources = ([trait] if trait else []) + resolve_sources(instances, inp.get("bindings"), disabled)
    count = Counter(s["ability"] for s in sources if s["ability"])
    has = lambda cid: count[cid] > 0  # noqa: E731

    def growth_value(s):
        """v111 §5 / §5.1, v115 §6.1: growthStart + catch-up (always 0 for the p1.1.5 categories) + event growth;
        GrowthHalf reads the event part halved (floored). A mimic reads the state of the card it copies."""
        grown = int(s["state"]["growth"])
        if "GrowthHalf" in fx:
            grown //= 2
        return par(s["ability"])["growthStart"] + int(s["state"]["growthCatchup"]) + grown

    def reading(s):
        """v116 §2.3-b / 2.3-f, 2.4-a: a diamond growth card reads growthReadingMultiplier100 / 100 (= 4) times the one-star
        reading, GrowthHalf already applied to the grown part of that one-star reading. One star: the reading itself."""
        g = growth_value(s)
        m = P(s).get("growthReadingMultiplier100")
        if s["star"] == 2 and m is not None:
            value = Fraction(g * m, 100)
            require(value.denominator == 1, "diamond growth reading is not whole")
            return int(value)
        return g

    # Submitted dice. A shorthand die without face data carries the colour and gold of the face that is up. v117 2.1: the kind
    # comes from the face ids, the opposite face from the kind.
    kinds_submitted = [kind_of_die(d) for d in inp["dice"]]
    kinds_pool = [kind_of_die(d) for d in inp["pool"]]
    dice = []
    for d in inp["dice"]:
        faces = {f["faceId"]: f for f in d["faces"]}
        up = faces.get(d["faceId"])
        require(d["lifetime"] in (LIFETIME_PERMANENT, LIFETIME_TEMPORARY), f"unknown die lifetime {d['lifetime']!r}")
        dice.append({"p": d["pip"], "c": up["color"] if up else d["color"], "gold": up["gold"] if up else d["gold"],
                     "glass": d["glass"], "mono_color": bool(faces) and len({f["color"] for f in d["faces"]}) == 1,
                     "mono_pip": bool(faces) and len({f["pip"] for f in d["faces"]}) == 1,
                     "opposite": faces[opposite_face(d["faceId"])]["pip"] if up else 0,
                     "weight": d.get("upFaceWeight", 1),
                     "die_id": d["dieId"], "face_id": d["faceId"], "faces": d["faces"], "up": up})
    n = len(dice)
    require(n >= 1, "empty submission")

    # Step 1 (v112 §4.8): PipFlip first, on submitted and pool dice; then the pip-changing cards. Faces keep their print.
    # v117 2.4-a: every die flips within its own kind.
    flip = "PipFlip" in fx
    pips = [flip_pip(d["p"], k) if flip else d["p"] for d, k in zip(dice, kinds_submitted)]
    cols = [d["c"] for d in dice]
    # DIAMOND_PARAMS C12: the dice 不要奇数 changes (odd after PipFlip) score +20 each per diamond source.
    odd_before = [p % 2 == 1 for p in pips]
    changed_odd = has("C12") and any(p % 2 for p in pips)
    if has("C12"):
        pips = [p + par("C12")["oddToEvenAdd"] if p % 2 else p for p in pips]
    if has("C03"):
        cols[par("C03")["index"]] = "red"
    if inp["redWave"]:
        cols = ["red"] * n
    if inp["blueWave"]:
        cols = ["blue"] * n
    red_n = cols.count("red")

    # Step 2: same-pip hands, straight, structural primary hand. LevelsDown / ZeroLevels change the levels read here,
    # scatter's level included (v115 §7).
    counts = Counter(pips)
    max_same = max(counts.values())
    pair_kinds = sum(1 for v in counts.values() if v >= 2)
    trip_kinds = sum(1 for v in counts.values() if v >= 3)
    matched = []
    if max_same >= 2: matched.append("pair")
    if pair_kinds >= 2: matched.append("two_pair")
    if max_same >= 3: matched.append("trips")
    if any(a >= 3 and any(kb != ka and b >= 2 for kb, b in counts.items()) for ka, a in counts.items()): matched.append("full_house")
    if pair_kinds >= 3: matched.append("three_pair")
    if max_same >= 4: matched.append("quads")
    if trip_kinds >= 2: matched.append("two_trips")
    if max_same >= 5: matched.append("five_kind")
    if pair_kinds >= 4: matched.append("four_pair")
    if max_same >= 6: matched.append("six_kind")
    if max_same >= 7: matched.append("seven_kind")
    if max_same >= 8: matched.append("eight_kind")
    if "SmallHandsOnly" in fx:
        matched = [h for h in matched if h in SMALL_HANDS]
    levels = {e["handId"]: e["level"] for e in inp["handLevels"]}
    color_levels = {e["handId"]: e["level"] for e in inp["colorLevels"]}
    zero = "ZeroLevels" in fx
    down = amount if "LevelsDown" in fx else 0
    level = lambda hid: 0 if zero else level_after(levels.get(hid, 0), down)  # noqa: E731
    color_level = lambda cid: 0 if zero else level_after(color_levels.get(cid, 0), down)  # noqa: E731
    mult = lambda hid: hands[hid]["baseMult100"] + hands[hid]["incrementPerLevel100"] * level(hid)  # noqa: E731
    chosen = max(matched, key=lambda h: (mult(h), hands[h]["structuralPriority"])) if matched else None
    group = mult(chosen) if chosen else 0
    # v115 §3.1: Lreq from the effective C29 sources, L the longest run of distinct effective pips (sealed dice included).
    # One judgement serves every reader: the primary hand, C29, C43, C83, C142, C159 and NoRepeatHand.
    c29_stars = Counter(s["star"] for s in sources if s["ability"] == "C29")
    need = required_length(cfg, c29_stars[1], c29_stars[2])
    run_length = longest_run(pips)
    straight_hit = run_length >= need
    straight = mult("straight") if straight_hit else 0
    structural = matched + (["straight"] if straight_hit else [])
    primary = max(structural, key=lambda h: hands[h]["structuralPriority"]) if structural else "scatter"
    # v115 §2.1: the scatter term is the scatter row at its level when the primary hand is scatter, otherwise 0.
    scatter_term = mult("scatter") if primary == "scatter" else 0
    # v115 §3.2 (R-03): the straight members C142 retriggers.
    straight_dice = straight_members(pips, need) if straight_hit else []
    color_id = "all_red" if red_n == n else "all_blue" if red_n == 0 else None

    def color_value(cid):
        """v115 §2.1 / §2.2: a colour's hand-multiplier term at its level; 0 when NoRed / NoBlue cancels it (§7)."""
        if (cid == "all_red" and "NoRed" in fx) or (cid == "all_blue" and "NoBlue" in fx):
            return 0
        return colors_def[cid]["baseAdd100"] + colors_def[cid]["addPerLevel100"] * color_level(cid)

    spread = [i for i in range(1, n - 1) if cols[i] == "blue" and cols[i - 1] == "red" and cols[i + 1] == "red"]

    cap = inp["capacity"]
    pool = inp["pool"]
    pool_n = len(pool)
    pool_pips = [flip_pip(d["pip"], k) if flip else d["pip"] for d, k in zip(pool, kinds_pool)]
    pool_red = sum(1 for d in pool if d["color"] == "red")
    rolls_used, rolls_left = inp["rollsUsed"], inp["rollsRemaining"]
    chances = inp["submissionsRemainingBefore"]
    permanent = inp["permanentDiceCount"]
    ordinal = inp["submissionOrdinal"]
    wallet = inp["wallet"]
    previous = inp["previousPrimary"] or None
    inventory = inp["inventoryCount"]
    stage_kind = inp["stageKind"] or "normal"
    score_before, target = int(inp["stageScoreBefore"]), int(inp["stageTarget"])
    require(target > 0 and score_before >= 0, "stage target / score before")

    # Step 3 (v111 §3.2): the red group. Members are the submitted effective reds of the chosen key.
    red_key = [None] * n
    for i in range(n):
        if cols[i] != "red":
            continue
        if has("C25"):
            red_key[i] = 0
        elif has("C24") and pips[i] == par("C24")["redGroupKeyFrom"]:
            red_key[i] = par("C24")["redGroupKeyTo"]
        else:
            red_key[i] = pips[i]
    red_groups = Counter(k for k in red_key if k is not None)
    best_key = max(red_groups, key=lambda k: (red_groups[k], k)) if red_groups else None
    red_members = [i for i in range(n) if red_key[i] is not None and red_key[i] == best_key]
    red_pool = pool_red if has("C73") and red_members else 0
    # v116 7-d 红组加数: the largest 锦上添红 bonus held (one star 1, diamond 2; copies do not add up) plus the 1 of a
    # diamond 红运当头 (two diamond copies still 1), when the submitted dice have a red group.
    c146_bonus = max((P(s).get("redGroupBonus", 1) for s in sources if s["ability"] == "C146"), default=0)
    c25_bonus = max((P(s).get("redGroupBonus", 0) for s in sources if s["ability"] == "C25"), default=0)
    red_bonus = c146_bonus + c25_bonus if red_members else 0
    red_count = len(red_members) + red_pool + red_bonus
    red_table = {r["count"]: r["factor100"] for r in cfg["redRewards"]}
    red_mult = 100 if "NoRed" in fx else red_table[min(red_count, max(red_table))]

    # Seals: only the per-die contribution is zeroed. SealHighest (v112 §4.1): the largest effective pip after step 1,
    # leftmost on a tie, one die only.
    highest = max(range(n), key=lambda i: (pips[i], -i)) if "SealHighest" in fx else None
    sealed = [("SealOdd" in fx and pips[i] % 2 == 1) or ("SealHigh" in fx and pips[i] >= 4)
              or ("SealRed" in fx and cols[i] == "red") or ("SealAlternate" in fx and i % 2 == 0) or i == highest
              for i in range(n)]

    def sum_pairs(total):
        pairs = 0
        for v in counts:
            w = total - v
            if v < w:
                pairs += min(counts[v], counts.get(w, 0))
            elif v == w:
                pairs += counts[v] // 2
        return pairs

    def seven_members(total):
        """v115 §4.5 C80 (R-09): for a = 1, 2, 3, m = min(#a, #(7 - a)); the leftmost m dice of pip a and of pip 7 - a.
        v117 2.4: the sum stays 7, so a 7 or an 8 has no partner."""
        members = []
        for a in range(1, (total + 1) // 2):
            m = min(counts.get(a, 0), counts.get(total - a, 0))
            for pip in (a, total - a):
                members += [i for i in range(n) if pips[i] == pip][:m]
        return sorted(members)

    # Held cards (v111 §4.2 C47 / C151 / C152, §6 "栏位"). Every instance in the snapshot is alive.
    # v116 §2.2-d: a diamond is one card everywhere cards are counted.
    held = len(instances)
    slotless = sum(1 for c in instances if "slotless" in enchants_of(c))
    free_cultivation = any(ctl[c["definitionId"]]["isCultivation"] and "slotless" not in enchants_of(c) for c in instances)
    # DIAMOND_PARAMS C15 diamond: every blue die with a red left or right neighbour, the two ends included.
    spread_wide = [i for i in range(n) if cols[i] == "blue" and ((i > 0 and cols[i - 1] == "red") or (i + 1 < n and cols[i + 1] == "red"))]
    occupied = held - slotless - (1 if free_cultivation else 0)
    empty_slots = max(0, inp["ordinaryControllerSlots"] - occupied)
    common_n = sum(1 for c in instances if ctl[c["definitionId"]]["rarity"] == par("C152")["rarity"])
    fives = counts.get(5, 0)
    gold_dice = [i for i in range(n) if dice[i]["gold"]]
    zigzag = n >= par("C91")["minDice"] and all(pips[i] != pips[i + 1] for i in range(n - 1)) and all(
        (pips[i + 1] > pips[i]) != (pips[i + 2] > pips[i + 1]) for i in range(n - 2))
    exactly = lambda k: any(v == k for v in counts.values())  # noqa: E731  (v115 §4.1, R-07)
    # v115 §4.5 C20 and §4.6 C36 / C37 read their configured capacity condition (both false in p1.1.5).
    c20_slot = lambda: not par("C20").get("requireFullCapacity", True) or n == cap  # noqa: E731
    grow_slot = lambda cid: not par(cid).get("requireEmptySlot", True) or n < cap  # noqa: E731
    first_or_last = (par("C68").get("alsoFirstSubmission", False) and ordinal == 0) or chances == 1

    # v12 3.3-a: with an active 背水一战 source and one submission left, this submission also counts as the first of the stage
    # for the cards (开门红 C153, 骰子复制 C07). The boss halvings, C150 and C68 keep reading the real ordinal.
    also_first = has("C102") and par("C102")["alsoFirstSubmission"] and chances == 1
    first_for = lambda p: ordinal == p["submissionOrdinal"] or also_first  # noqa: E731
    # v12 3.3-b: while 红蓝相间 triggers the hand also counts as "as many red as blue", so 红蓝相当 C18 triggers.
    alternating = n >= par("C104")["minDice"] and all(cols[i] != cols[i + 1] for i in range(n - 1))
    also_even = has("C104") and par("C104")["alsoEvenColors"] and alternating

    def star_matches(s):
        star = int(s["state"].get("starPip") or 0)
        return [i for i in range(n) if pips[i] == star]

    # C138: sources are judged left to right against the frozen wallet, each hit reserves the cost.
    gold_hit, budget = set(), wallet
    for s in sources:
        if s["ability"] == "C138" and budget >= par("C138")["goldCost"]:
            gold_hit.add(s["emitter"])
            budget -= par("C138")["goldCost"]

    def hit(s):
        cid = s["ability"]
        p = P(s)
        diamond = s["star"] == 2
        if cid in ALWAYS: return True
        # DIAMOND_PARAMS C21 / C22: only the diamond scores (每颗提交骰计分 +5 / +10); a one-star copy never triggers.
        if cid in DIAMOND_ONLY_SCORING: return diamond and "perDieAdd" in p
        if cid == "C02": return red_n == 0
        # DIAMOND_PARAMS C07: the diamond needs 2 or more dice whose first two pips differ (one star: exactly 2).
        if cid == "C07":
            size_ok = n >= p["requiredDice"] if diamond else n == p["requiredDice"]
            return first_for(p) and size_ok and pips[p["sourceIndex"]] != pips[p["targetIndex"]]
        if cid in ("C08", "C48"): return n < cap
        if cid == "C10": return p["pip"] in counts
        if cid in ("C11", "C86"): return pair_kinds >= p["minPairKinds"]
        if cid == "C12": return changed_odd
        if cid == "C13": return any(v % 2 for v in pips)
        if cid == "C14": return all(v % 2 for v in pips)
        if cid == "C15": return bool(spread_wide if diamond else spread)
        if cid == "C17": return any(v in p["pips"] for v in pips)
        if cid == "C18": return red_n == n - red_n or also_even  # v12 3.3-b
        if cid == "C19": return min(pips) in (1, 2)
        if cid == "C20": return c20_slot() and pips[n - 1] == p["lastActualCapacitySlotPip"]
        if cid == "C24": return any(cols[i] == "red" and pips[i] == p["redGroupKeyFrom"] for i in range(n))
        if cid == "C25": return red_n > 0
        # DIAMOND_PARAMS C26: the diamond triggers with 1 or 2 dice (maxRequiredDice), one star with exactly 1.
        if cid == "C26": return n <= p["maxRequiredDice"] if diamond else n == p["requiredDice"]
        if cid == "C27": return pair_kinds > 0
        if cid == "C28": return pair_kinds >= p["minDistinctPairs"]
        if cid in ("C29", "C83", "C142", "C159"): return straight_hit
        if cid in ("C30", "C31"): return max_same >= p["minSamePip"]
        if cid == "C32": return len(counts) == p["distinctPips"]
        if cid == "C33": return n >= p["minDice"] and pips[0] - pips[1] >= p["firstMinusSecondAtLeast"]
        if cid in ("C34", "C35"): return any(v in p["targetPips"] for v in pips)
        if cid in ("C36", "C37"): return n >= p["minDice"] and grow_slot(cid)
        if cid == "C39": return p["effectiveColor"] in cols
        if cid == "C40": return n >= 3 and pips[1] > pips[0] and pips[2] - pips[1] == pips[1] - pips[0]
        if cid == "C43": return primary == previous  # v115 §2.4: scatter included
        if cid == "C44": return wallet > 0
        if cid in ("C66", "C67"): return any(v in p["pips"] for v in pips)
        if cid == "C68": return first_or_last
        if cid == "C102": return chances == 1
        if cid == "C69": return red_count >= p["minRedGroup"]  # v113 §6.3: the red group of 红火, pool and virtual reds included
        if cid in ("C70", "C72", "C126", "C147"): return pool_n > 0
        if cid == "C71": return p["pip"] in pool_pips
        if cid == "C73": return red_n > 0 and pool_red > 0
        if cid == "C74": return pool_n >= n
        if cid == "C75": return rolls_used == p["maxRollsUsed"]
        if cid == "C76": return rolls_used >= 2
        if cid == "C77": return rolls_left == 0
        if cid == "C80": return sum_pairs(p["pairSum"]) > 0
        if cid == "C81": return len(counts) == n
        if cid == "C82": return any(h in matched for h in p["handIds"])
        if cid in ("C84", "C85"): return exactly(p["minSamePip"])
        if cid == "C87": return max_same >= p["minSamePip"]
        if cid == "C88": return n >= p["minDice"] and len(counts) == n
        if cid == "C89": return bool(gold_dice)
        if cid == "C91": return zigzag
        if cid == "C92": return any(d["mono_color"] for d in dice)
        if cid == "C93": return any(d["mono_pip"] for d in dice)
        if cid == "C103": return permanent <= p["looseMaxOwnedPermanentDice"]
        if cid == "C104": return alternating
        if cid == "C105": return 0 < red_n < n and all(c == "red" for c in cols[:red_n])
        if cid == "C106": return n >= p["minDice"] and pips == pips[::-1]
        if cid == "C107": return any(pips[i] == pips[i - 1] + 1 for i in range(1, n))
        if cid == "C127": return n >= p["minDice"]
        if cid == "C130": return stage_kind == "boss"
        if cid == "C135": return inventory > 0
        if cid == "C137": return bool(star_matches(s))
        if cid == "C138": return s["emitter"] in gold_hit
        if cid == "C139": return wallet >= p["goldPerStep"]
        if cid == "C143": return any(v == p["requiredDice"] for v in counts.values())
        if cid == "C144": return all(v % 2 == 0 for v in pips)
        if cid == "C146": return bool(red_members)
        if cid == "C148": return rolls_left >= 1
        if cid == "C149": return n == p["requiredDice"]
        if cid == "C150": return ordinal >= 1
        if cid == "C151": return empty_slots > 0
        if cid == "C152": return common_n >= 1
        if cid == "C153": return first_for(p)  # v12 3.3-a
        if cid == "C155": return counts.get(4, 0) >= p["minFours"]
        if cid == "C156": return p["targetDivisor"] * score_before < target
        require(cid not in SCORING, f"{cid}: scoring card without a trigger rule")
        return False

    # Step 4: which sources trigger. EnchantSilence does not change this.
    triggered = [s for s in sources if s["ability"] and hit(s)]
    hits = Counter(s["ability"] for s in triggered)
    fired = {s["emitter"] for s in triggered}
    silent = "EnchantSilence" in fx
    # BaseAddHalf (v112 §4.7, v115 §4.7 / §7): every per-die add of every source, every whole-hand kind, every base entry
    # and every base enchantment is halved and floored on its own; C160's total once. Pips, retriggers and the unused-roll
    # bonus are not.
    cut = halve_add if "BaseAddHalf" in fx else (lambda a: a)

    # Step 5: per-die contribution = effective pip -> per-die adds -> C45 x3 -> C93 x3 per source -> glass x3. The p1.1.5
    # adds of C20, C24, C34, C35 are part of the die (v115 §4.7, R-08). p1.1.6 (7-d 逐骰加分): the diamond adds of
    # 增加提交 (+5), 大量提交 (+10), 不要奇数 (+20 on the dice it changed) and 灌铅 (+10 where the face that is up already
    # had weight 5 before the submission) are per-die adds too, so retriggers repeat them; 表里如一 adds
    # oppositePipMultiplier x the opposite pip (diamond 4, one star 1). Every source reads its own star's parameters.
    # v12 3.1: six cards that added to the whole hand now add to one die each (the first die, the last die, the middle one
    # floor((n - 1) / 2), the leftmost die of every distinct pip, the leftmost two of every pip held twice or more), at the
    # same step as every other per-die add: BaseAddHalf halves each die's amount on its own (3.1-b), every source adds its
    # own (3.1-c), a sealed die takes the amount with it (3.1-a).
    contributions = []
    middle = (n - 1) // 2
    nth_of_pip = [pips[:i].count(pips[i]) for i in range(n)]            # 0 = the leftmost die of its pip
    for i in range(n):
        v = pips[i]
        for s in sources:
            a = s["ability"]
            if not a:
                continue
            p = P(s)
            if a == "C10" and pips[i] == p["pip"]: v += cut(p["perDieAdd"])
            elif a == "C13" and pips[i] % 2: v += cut(p["oddPerDieAdd"])
            elif a == "C17" and pips[i] in p["pips"]: v += cut(p["perDieAdd"])
            elif a == "C20" and c20_slot() and i == n - 1 and pips[i] == p["lastActualCapacitySlotPip"]: v += cut(p["perDieAdd"])
            elif a == "C24" and cols[i] == "red" and pips[i] == p["redGroupKeyFrom"]: v += cut(p["perDieAdd"])
            elif a in ("C34", "C35") and pips[i] in p["targetPips"]: v += cut(p["perDieAdd"])
            elif a == "C39" and cols[i] == p["effectiveColor"]: v += cut(p["perDieAdd"])
            elif a == "C92" and dice[i]["mono_color"]: v += cut(p["perDieAdd"])
            elif a == "C94": v += cut(p.get("oppositePipMultiplier", 1) * dice[i]["opposite"])
            elif a == "C107" and i >= 1 and pips[i] == pips[i - 1] + 1: v += cut(p["perDieAdd"])
            elif a == "C12" and "oddPerDieAdd" in p and odd_before[i]: v += cut(p["oddPerDieAdd"])
            elif a in DIAMOND_ONLY_SCORING and "perDieAdd" in p: v += cut(p["perDieAdd"])
            elif a == "C124" and "perDieAddAtCap" in p and dice[i]["weight"] >= cfg["maxFaceWeight"]: v += cut(p["perDieAddAtCap"])
            elif a == "C108" and i == p["index"]: v += cut(pips[i] * p["baseAddPerPip"])
            elif a == "C70" and i == 0: v += cut(pool_n * p["baseAddPerPoolDie"])
            elif a == "C50" and i == n - 1: v += cut(p["baseAdd"])
            elif a == "C76" and i == middle and rolls_used >= 2: v += cut((rolls_used - 1) * p["baseAddPerExtraRoll"])
            elif a == "C06" and nth_of_pip[i] == 0: v += cut(p["baseAddPerDistinctPip"])
            elif a == "C27" and counts[pips[i]] >= p["minCountPerGroup"] and nth_of_pip[i] < p["minCountPerGroup"]:
                share = Fraction(p["baseAddPerDistinctPairedPip"], p["minCountPerGroup"])
                require(share.denominator == 1, "C27: the amount of one pip does not split evenly over its two dice (3.1)")
                v += cut(int(share))
        for s in sources:
            if s["ability"] == "C45" and s["state"].get("activeColor") == cols[i]:
                v *= P(s)["matchingDieContributionMultiplier"]
        for s in sources:
            if s["ability"] == "C93" and dice[i]["mono_pip"]:
                v *= P(s)["dieContributionMultiplier"]
        if dice[i]["glass"]:
            v *= cfg["glassContributionMultiplier"]
        contributions.append(0 if sealed[i] else v)

    # Step 6: retriggers, every source on its own (a mimic gives its own copy). A sealed die still records its count but
    # adds nothing (v115 §4.7). p1.1.5 riders: C03 the first die, C20 the last 6, C80 the 7-pairs, C92 the one-colour dice,
    # C106 the two ends, C109 the middle (two middles for an even count), C137 the star dice, C147 the first die
    # min(3, pool x 1) times; C65 3 times; C66 / C67 new pips; C68 also on the first submission. p1.1.6: every count is
    # the source's own star's parameter (B class x4; C147 min(12, 4 x pool) for a diamond).
    retriggers = [0] * n
    for s in sources:
        a = s["ability"]
        if not a:
            continue
        p = P(s)
        if a == "C03":
            retriggers[p["index"]] += p["retriggers"]
        elif a == "C20":
            if c20_slot() and pips[n - 1] == p["lastActualCapacitySlotPip"]: retriggers[n - 1] += p["retriggers"]
        elif a == "C64":
            if p["index"] < n: retriggers[p["index"]] += p["retriggers"]
        elif a == "C65":
            retriggers[n - 1] += p["retriggers"]
        elif a in ("C66", "C67"):
            for i in range(n):
                if pips[i] in p["pips"]: retriggers[i] += p["retriggers"]
        elif a == "C68":
            if first_or_last:
                for i in range(n): retriggers[i] += p["retriggers"]
        elif a == "C69":
            if red_count >= p["minRedGroup"]:
                for i in red_members: retriggers[i] += p["retriggers"]
        elif a == "C80":
            for i in seven_members(p["pairSum"]): retriggers[i] += p["retriggers"]
        elif a == "C92":
            for i in range(n):
                if dice[i]["mono_color"]: retriggers[i] += p["retriggers"]
        elif a == "C106":
            if n >= p["minDice"] and pips == pips[::-1]:
                retriggers[0] += p["retriggers"]
                retriggers[n - 1] += p["retriggers"]
        elif a == "C109":
            if n >= p["minDice"]:
                if n % 2 == 1:
                    retriggers[(n - 1) // 2] += p["retriggers"]
                else:
                    retriggers[n // 2 - 1] += p["evenRetriggers"]
                    retriggers[n // 2] += p["evenRetriggers"]
        elif a == "C137":
            for i in star_matches(s): retriggers[i] += p["retriggers"]
        elif a == "C142":
            # v12 2-a: 1 + 2 x (longest run - required length), both stars; the required length already knows 简单顺子.
            for i in straight_dice: retriggers[i] += p["retriggers"] + p["retriggersPerExtraPip"] * (run_length - need)
        # v12 3.2: six cards with a fixed retrigger (one star 1, diamond 4), only while the card itself triggers.
        elif a == "C49":
            for i in range(n):
                if pips[i] == 5: retriggers[i] += p["retriggers"]
        elif a == "C153":
            if s["emitter"] in fired: retriggers[0] += p["retriggers"]
        elif a == "C91":
            if s["emitter"] in fired:
                for i in range(n):
                    if (i == 0 or pips[i] > pips[i - 1]) and (i == n - 1 or pips[i] > pips[i + 1]): retriggers[i] += p["retriggers"]
        elif a == "C19":
            if s["emitter"] in fired:
                for i in [i for i in range(n) if pips[i] == min(pips)][:p["maxRetriggerDice"]]: retriggers[i] += p["retriggers"]
        elif a == "C105":
            if s["emitter"] in fired:
                retriggers[red_n - 1] += p["retriggers"]                # the last red die
                retriggers[red_n] += p["retriggers"]                    # the first blue die
        elif a == "C148":
            if s["emitter"] in fired: retriggers[n - 1] += p["retriggers"]
        elif a == "C143":
            for i in range(n):
                if counts[pips[i]] == p["requiredDice"]: retriggers[i] += p["retriggers"]
        elif a == "C147":
            if pool_n > 0: retriggers[0] += min(p["maxRetriggers"], pool_n * p["retriggersPerPoolDie"])
    pip_sum = sum(contributions[i] * (1 + retriggers[i]) for i in range(n))
    # v115 §5 C160: the retrigger events E = the retriggers of the submitted dice that are not sealed (C94 is not one).
    retrigger_events = sum(retriggers[i] for i in range(n) if not sealed[i])
    # C158 回旋镖 (v113 §6.1, A03, A04): n = for every submitted die that is not sealed, its retrigger count plus what the
    # effective 表里如一 sources count for it (W4-04). v116 6.1-a / 7-d: a one-star 表里如一 counts 1 per unsealed submitted
    # die, a diamond 4 (oppositePipMultiplier); the factor reads min(n, maxRepeatedScores = 20).
    mirror_weight = sum(P(s).get("oppositePipMultiplier", 1) for s in sources if s["ability"] == "C94")
    echo_count = sum(retriggers[i] + mirror_weight for i in range(n) if not sealed[i])
    echo_cap = par("C158")["maxRepeatedScores"]
    echo_counted = min(echo_count, echo_cap)

    # Step 7: base total. The whole-hand kinds are one entry each (W4-03); base entries and enchantments one each.
    # p1.1.5: C135 is a per-source base entry (BaseAddHalf per source, §7); C160 is one total over its triggering
    # sources, halved once (§5, R-04), reported as retriggerBaseAdd. p1.1.6: each triggering source adds its own star's
    # value (one star x1, diamond x4), a whole-hand kind stays one entry halved once; 养精蓄锐's diamond base add per pool die.
    def kind_sum(cid, key):
        return sum(P(s)[key] for s in triggered if s["ability"] == cid)

    # v12 3.1: C27 and C50 left the whole-hand kinds, C06, C70, C76 and C108 the base entries; see step 5.
    kinds = {"C44": wallet * kind_sum("C44", "baseAddPerFrozenGold"),
             "C48": (cap - n) * kind_sum("C48", "baseAddPerEmptySubmitSlot")}
    whole_adds = sum(cut(v) for v in kinds.values())
    base_adds = []
    for s in triggered:
        a, value = s["ability"], 0
        p = P(s)
        if a in BASE_GROWTH: value = reading(s)
        elif a == "C72": value = sum(pool_pips) * p["poolPipSumMultiplier"]
        elif a == "C80": value = sum_pairs(p["pairSum"]) * p["baseAddPerPair"]
        elif a == "C135": value = inventory * (p["baseAddPerItem"] + reading(s))
        elif a == "C126": value = pool_n * p.get("baseAddPerPoolDie", 0)
        value = cut(value)
        if value:
            base_adds.append({"emitterId": s["emitter"], "abilityId": a, "amount": str(value)})
    retrigger_base = cut(retrigger_events * kind_sum("C160", "baseAddPerRetrigger")) if hits["C160"] else 0
    # v116 §11-b: a base10 enchantment counts once for its card's source when that source triggers; silenced it is not.
    base_enchants = 0 if silent else sum(1 for s in triggered if BASE_ENCHANT_ID in s["enchants"])
    enchant_base_add = base_enchants * cut(cfg["enchantRules"]["baseAdd"])
    base_total = (pip_sum + cfg["bonusPerUnusedRoll"] * rolls_left + whole_adds
                  + sum(int(e["amount"]) for e in base_adds) + enchant_base_add + retrigger_base)


    # Step 8 (v115 §2.1): H = max(1, same-pip hand + straight + scatter + colour + the cards' hand-multiplier adds), then
    # NoRepeatHand (a primary that is not scatter and was used this stage: H = 1), then HandHalf (integer division).
    # The colour term: all red / all blue at its level; when C18 triggers (§4.3) both colours' terms, once.
    if color_id:
        color_term = color_value(color_id)
    elif hits["C18"]:
        color_term = color_value("all_red") + color_value("all_blue")
    else:
        color_term = 0
    hand_add = sum(reading(s) for s in triggered if s["ability"] in HAND_GROWTH)
    hand_before = max(100, group + straight + scatter_term + color_term + hand_add)
    hand = hand_before
    if "NoRepeatHand" in fx and primary != "scatter" and primary in inp["stageHandsUsed"]:
        hand = 100
    if "HandHalf" in fx:
        hand = halve_hand_mult(hand)

    # Step 9: the additive zone (v115 §2.1: no colour entry any more). Each submitted gold face, cards in card order,
    # multiplier enchantments.
    def additive_amount(s):
        a = s["ability"]
        p = P(s)
        if a in ADD_FIXED: return p["additiveBonus100"]
        if a in ADD_GROWTH: return reading(s)
        if a == "C148": return rolls_left * p["additivePerUnusedRoll100"] + reading(s)  # R-12; v116 2.3-f both parts x4
        if a in COND_GROWTH: return reading(s)
        if a == "C19": return p["minOneAdd100"] if min(pips) == 1 else p["minTwoAdd100"]
        if a == "C47": return held * p["additivePerController100"]
        if a == "C49": return fives * p["additivePerFive100"]
        # v12 3.3-c: every die, submitted or in the pool, temporary ones too; the permanent dice when they are more.
        if a == "C63": return max(n + pool_n, permanent) * p["additivePerPermanentDie100"]
        if a == "C137": return len(star_matches(s)) * p["additivePerMatch100"]
        if a == "C139": return (wallet // p["goldPerStep"]) * p["additivePerGoldStep100"]
        # v116 2.3-c: 昙花一现's diamond reads 4 x (start - clears x decay) through its diamond parameters.
        if a == "C141": return p["initialAdditive100"] - p["decayPerClear100"] * int(s["state"]["growth"])
        if a == "C147": return pool_n * p["additivePerPoolDie100"]
        if a == "C150": return ordinal * p["additivePerPreviousSubmit100"]
        if a == "C151": return empty_slots * p["additivePerEmptyOrdinarySlot100"]
        if a == "C152": return common_n * p["additivePerCommon100"]
        # DIAMOND_PARAMS C29: +3 when this submission has a straight (C29 triggers exactly then); one star 0.
        if a == "C29": return p.get("additiveBonus100", 0)
        # DIAMOND_PARAMS C73: +1 for every pool red it counted into the red group; one star 0.
        if a == "C73": return red_pool * p.get("additivePerPoolRed100", 0)
        return 0

    entry = lambda kind, ability, emitter, owner, die_index, value: {  # noqa: E731
        "kind": kind, "abilityId": ability, "emitterId": emitter, "stateOwnerId": owner, "dieIndex": die_index, "amount100": value}
    entries = []
    for i in gold_dice:
        entries.append(entry("gold", GOLD_ABILITY_ID, None, None, i, cfg["goldAdd100"]))
    for s in triggered:
        value = additive_amount(s)
        require(value >= 0, f"negative additive from {s['ability']}")
        if value:
            entries.append(entry("controller", s["ability"], s["emitter"], s["owner"], -1, value))
    enchant_adds = 0
    for s in triggered:
        # v116 §11-b: one mult2 entry for a triggering source whose card carries it (a mimic never copies enchantments).
        if MULT_ENCHANT_ID in s["enchants"] and not silent:
            entries.append(entry("enchantment", MULT_ENCHANT_ID, s["emitter"], s["owner"], -1, cfg["enchantRules"]["scoreAdd100"]))
            enchant_adds += 1
    additive_total = sum(e["amount100"] for e in entries)

    # Controller-side factors, left to right. MultiplierHalf (v112 §4.5) halves each factor > 1 once, powers as a whole.
    # v116 §2.5-e: 错乱乘积 draws a POSITION per real holder (randomChoices[].position; a p1.1.5 input without it carries
    # the one-star value units2, or the position as ticket); every source looks the position up in its own star's table.
    choice_of = {e["ownerInstanceId"]: e for e in inp["randomChoices"]}

    def c53_factor(s):
        e = choice_of[s["owner"]]
        position = e.get("position", e.get("ticket"))
        table = P(s)["factorUnits2"]
        if position is None:
            require(s["star"] == 1, "a diamond 错乱乘积 source needs the drawn position (RULES_DELTA v116 §2.5-e)")
            return Fraction(e["units2"], 2)
        return Fraction(table[position], 2)

    # v12 2-c / 2-d: the red-group factor of C69 and of C146 multiplies once, at the leftmost triggered source of the card.
    leftmost = {}
    for s in triggered:
        leftmost.setdefault(s["ability"], s["emitter"])

    def factor_of(s):
        a = s["ability"]
        p = P(s)
        if a == "C69":
            k = min(red_count, p["groupMultiplierCap"])
            if leftmost[a] != s["emitter"] or k < p["groupMultiplierFrom"]: return None
            return Fraction(100 + p["groupMultiplierStep100"] * (k - p["groupMultiplierFrom"] + 1), 100)   # 5 -> 2 ... 8 -> 5
        if a == "C146":
            if leftmost[a] != s["emitter"] or red_count < p["minRedGroup"]: return None
            return Fraction(p["scoreMultiplier100"], 100)
        if a in MULT_FIXED: return Fraction(p["scoreMultiplier100"], 100)
        if a in MULT_GROWTH:
            g = Fraction(growth_value(s), 100)
            # v116 §2.3-d: diamond = 1 + 1.5 x (one-star reading - 1) = (3g - 100) / 200, exact.
            if s["star"] == 2 and "growthExcessMultiplier100" in p:
                return 1 + Fraction(p["growthExcessMultiplier100"], 100) * (g - 1)
            return g
        if a == "C49": return None if fives else Fraction(p["noFiveMultiplier100"], 100)
        if a == "C53": return c53_factor(s)
        if a == "C71": return Fraction(p["stepNumerator"], p["stepDenominator"]) ** pool_pips.count(p["pip"])
        # v115 §4.2: x (step)^(pairKinds - 1), the whole power one factor.
        if a == "C86": return Fraction(p["stepNumerator"], p["stepDenominator"]) ** (pair_kinds - 1)
        if a == "C87": return Fraction(p["stepNumerator"], p["stepDenominator"]) ** (max_same - p["minSamePip"] + 1)
        if a == "C89": return Fraction(p["stepNumerator"], p["stepDenominator"]) ** len(gold_dice)
        # v115 §4.2: <= 3 permanent dice x5, <= 4 x3, <= 5 x1.5; one tier only.
        if a == "C103":
            if permanent <= p["strictMaxOwnedPermanentDice"]: return Fraction(p["strictScoreMultiplier100"], 100)
            if permanent <= p["maxOwnedPermanentDice"]: return Fraction(p["scoreMultiplier100"], 100)
            return Fraction(p["looseScoreMultiplier100"], 100)
        if a == "C155": return Fraction(p["enhancedScoreMultiplier100"] if counts.get(1, 0) >= p["minOnes"] else p["scoreMultiplier100"], 100)
        # p1.1.3 (v113 §6.1, §6.2; "125^e / 100^e、105^k / 100^k（约分）", "f / 1"): one factor per triggered source.
        if a == "C47": return Fraction(p["multiplierPerController100"], 100) ** held
        if a == "C151": return Fraction(p["multiplierPerEmptyOrdinarySlot100"], 100) ** empty_slots
        if a == "C157":
            missing = max(0, cfg["initialDiceCount"] - permanent)
            return Fraction(min(p["maxScoreMultiplier100"], p["scoreMultiplier100"] + p["perMissingDie100"] * missing), 100)
        # v116 6.1-a: echo ^ min(n, 20); no factor when n = 0 (6.1-c).
        if a == "C158": return Fraction(p["echoMultiplier100"], 100) ** min(echo_count, p["maxRepeatedScores"]) if echo_count else None
        # v115 §5 C159 (R-02): (150 + 200 x (L - Lreq)) / 100 per triggering source (diamond 175 + 300 x ...).
        if a == "C159": return Fraction(p["baseMultiplier100"] + p["perExtraPip100"] * (run_length - need), 100)
        return None


    factors = []
    x = Fraction(1)
    for s in triggered:
        f = factor_of(s)
        if f is not None:
            if "MultiplierHalf" in fx:
                f = halve_factor(f)
            factors.append({"emitterId": s["emitter"], "abilityId": s["ability"], "numerator": str(f.numerator), "denominator": str(f.denominator)})
            x *= f

    # Factors outside the cards: the item, then the boss halving. Neither is controller-side.
    global_factors = []
    if item_mult:
        global_factors.append({"emitterId": "ITEM", "abilityId": ITEM_FACTOR_ID, "numerator": str(item_mult), "denominator": "1"})
    if ("FirstHalf" in fx and ordinal == 0) or ("LaterHalf" in fx and ordinal >= 1):
        global_factors.append({"emitterId": "BOSS", "abilityId": modifier_id, "numerator": "1", "denominator": "2"})
    g = Fraction(1)
    for f in global_factors:
        g *= Fraction(int(f["numerator"]), int(f["denominator"]))
    total, exact = final_score(base_total, hand, red_mult, additive_total, x, g)

    # Step 10: the part of the after-score plan that the frozen snapshot already decides. v115 §6.2: every real card of the
    # A and C groups that is not disabled grows once when its own source triggered (C148 by r x growthEvent, the others by
    # growthEvent); a mimic's copy never grows. §6.5: then every real, enabled C161 grows growthEvent x g, g = the other
    # card instances with a positive growth in this plan (halving entries and other C161 not counted). Card order.
    # v117 3-e / 3-b: a growing trait grows like its card, before the cards; C161 does not count that growth.
    slots_plan = []
    for c in instances:
        if c["instanceId"] in disabled:
            continue
        d = c["definitionId"]
        change = lambda delta, halve=False: {  # noqa: E731
            "ownerInstanceId": c["instanceId"], "abilityId": d, "delta": delta, "reset": False, "halve": halve}
        if d == "C54" and previous:
            slots_plan.append(change(par(d)["growthEvent"]) if primary == previous else change(0, True))
        elif d == "C55" or (d == "C56" and red_n == 0):
            slots_plan.append(change(par(d)["growthEvent"]))
        elif d == "C57":
            # v12 2-e: 0.8 + 0.4 x (k - 3), k = the red group count, at most 8; no growth below 3.
            k = min(red_count, par(d)["groupMultiplierCap"])
            if red_count >= par(d)["minRedGroup"]:
                slots_plan.append(change(par(d)["growthEvent"] + par(d)["growthEventPerExtraRed"] * (k - par(d)["minRedGroup"])))
        elif d == "C161":
            slots_plan.append(c)
        elif d in PLAN_GROWTH and c["instanceId"] in fired:
            slots_plan.append(change(rolls_left * par(d)["growthEvent"] if d == "C148" else par(d)["growthEvent"]))
    others = sum(1 for e in slots_plan if "delta" in e and e["delta"] > 0 and not e["halve"])
    growth_changes = []
    if trait and trait["ability"] in GROWING_TRAITS and TRAIT_ID in fired:
        growth_changes.append({"ownerInstanceId": TRAIT_ID, "abilityId": trait["ability"], "delta": par(trait["ability"])["growthEvent"],
                               "reset": False, "halve": False})
    for e in slots_plan:
        if "delta" in e:
            growth_changes.append(e)
        elif others > 0:
            growth_changes.append({"ownerInstanceId": e["instanceId"], "abilityId": "C161", "delta": par("C161")["growthEvent"] * others,
                                   "reset": False, "halve": False})
    # v12 3.6: every real, enabled 稳稳乘数 doubles what the card right next to it (on its right) grows by in this plan. After
    # C161 is worked out (3.6-d); halving entries and the trait are not touched (3.6-a, 3.6-b).
    right_of_c46 = {b["instanceId"] for a, b in zip(instances, instances[1:]) if a["definitionId"] == "C46" and a["instanceId"] not in disabled}
    doubled = []
    for e in growth_changes:
        if e["ownerInstanceId"] in right_of_c46 and e["delta"] > 0 and not e["halve"]:
            e["delta"] *= par("C46")["rightGrowthMultiplier"]
            doubled.append(e["ownerInstanceId"])

    # Face changes read the printed faces of the frozen dice, so PipFlip never changes them (v112 §4.8). p1.1.6 (7-d 改骰面的
    # 钻石卡): targets and amounts from DIAMOND_PARAMS, timing, frozen snapshot, order and bounds as for one star.
    face_changes = []
    face_by_id = lambda d: {f["faceId"]: f for f in d["faces"]}  # noqa: E731
    # Hands in the short form have no frozen faces, and the faceId of a short die only tells its kind (v117 sample format), so
    # nothing says which physical face of a submitted die is up. v111 §6.1 "无冻结六面时跳过需要六面信息的改写" skips the rewrites
    # that need those faces, not the whole list; by v111 §1 it replaces the wider sentence of v10 §5.3. Seven of the eight cards
    # read or change faces of submitted dice. C126 changes pool dice only, and the snapshot names their face that is up (v09 §2.1).
    frozen_faces = all(d["up"] for d in dice)
    up = [d["up"] for d in dice]
    ends = [0] if n == 1 else [0, n - 1]

    def change_face(s, die_id, face_id, kind, value=0, text=""):
        face_changes.append({"sourceId": s["ability"], "emitterId": s["emitter"], "stateOwnerId": s["owner"], "dieId": die_id,
                             "faceId": face_id, "kind": kind, "amount": value, "text": text})

    for s in triggered:
        a = s["ability"]
        if a not in FACE_CARDS or not (frozen_faces or a == "C126"):
            continue
        p = P(s)
        if a == "C117":
            # diamond (allSubmittedDice): every submitted die's face that is up is gilded; one star the two ends.
            for i in (range(n) if p.get("allSubmittedDice") else ends):
                change_face(s, dice[i]["die_id"], up[i]["faceId"], "gold", 1)
        elif a == "C118":
            # diamond (allFaces): the five other faces take the colour of the face that is up; one star its opposite.
            for i in range(n):
                if p.get("allFaces"):
                    for f in sorted(dice[i]["faces"], key=lambda f: f["faceId"]):
                        if f["faceId"] != up[i]["faceId"]:
                            change_face(s, dice[i]["die_id"], f["faceId"], "color", 0, up[i]["color"])
                else:
                    change_face(s, dice[i]["die_id"], opposite_face(up[i]["faceId"]), "color", 0, up[i]["color"])
        elif a == "C119":
            # v117 2.2-d: one star still two faces of each end; the diamond every face but the one that is up (5 on a d6,
            # 7 on a d8), listed as before when its frozen pip differs (v116 G-11).
            for i in ends:
                others_ = [f for f in sorted(dice[i]["faces"], key=lambda f: f["faceId"]) if f["pip"] != up[i]["pip"]]
                for f in (others_ if s["star"] == 2 else others_[:p["facesPerDie"]]):
                    change_face(s, dice[i]["die_id"], f["faceId"], "pipSet", up[i]["pip"])
        elif a == "C122":
            for i in range(n):
                change_face(s, dice[i]["die_id"], up[i]["faceId"], "pipSet", p["pip"])
                if p.get("alsoOppositeFace"):
                    change_face(s, dice[i]["die_id"], opposite_face(up[i]["faceId"]), "pipSet", p["pip"])
        elif a == "C123":
            for i in range(n):
                targets = [up[i]] + ([face_by_id(dice[i])[opposite_face(up[i]["faceId"])]] if p.get("alsoOppositeFace") else [])
                for f in targets:
                    if f["pip"] < min(p["pips"]):
                        change_face(s, dice[i]["die_id"], f["faceId"], "pipDelta", p["lowPipDelta"])
                    elif f["pip"] > max(p["pips"]):
                        change_face(s, dice[i]["die_id"], f["faceId"], "pipDelta", p["highPipDelta"])
        elif a == "C124":
            for i in range(n):
                if p.get("weightToCap"):
                    change_face(s, dice[i]["die_id"], up[i]["faceId"], "weightSet", cfg["maxFaceWeight"])
                else:
                    change_face(s, dice[i]["die_id"], up[i]["faceId"], "weightDelta", p["delta"])
        elif a == "C126":
            # v117 2.2-a: the diamond sets the largest pip of each pool die's own kind; +2 is capped when executed.
            for d, k in zip(pool, kinds_pool):
                if p.get("pipToMax"):
                    change_face(s, d["dieId"], d["faceId"], "pipSet", max_pip(k))
                else:
                    change_face(s, d["dieId"], d["faceId"], "pipDelta", p["delta"])
        elif a == "C127":
            # The plan writes the frozen source pip held to the highest pip of the frozen target (v117 2.2-b, A15).
            src = up[p["sourceIndex"]]
            for i in (range(1, n) if p.get("allOtherDice") else [n - 1]):
                die_id, face_id = dice[i]["die_id"], up[i]["faceId"]
                change_face(s, die_id, face_id, "pipSet", min(src["pip"], max_pip(kind_of_die(dice[i]))))
                change_face(s, die_id, face_id, "color", 0, src["color"])
                change_face(s, die_id, face_id, "texture", 0, src["texture"])
                change_face(s, die_id, face_id, "gold", 1 if src["gold"] else 0)

    # v111 §12.2 cultivationSourceBindings: old permanent-rewrite order C07 -> C26 -> C36/C37 -> C15 -> C38.
    binding = lambda s: {"abilityId": s["ability"], "emitterId": s["emitter"], "stateOwnerId": s["owner"]}  # noqa: E731
    cultivation = []
    for group_ids, every in ((("C07",), False), (("C26",), False), (("C36", "C37"), True), (("C15",), False), (("C38",), False)):
        found = [s for s in triggered if s["ability"] in group_ids]
        cultivation.extend(binding(s) for s in (found if every else found[:1]))

    # C43 requests clamp on the ACTUAL level (v112 §4.3), whatever LevelsDown or ZeroLevels read for scoring. v115 §2.4: the
    # target is this primary hand, scatter included. v116: each triggering source requests its own star's levelAddPerSource.
    requested = kind_sum("C43", "levelAddPerSource")
    level_cap = cfg["debug"]["maxHandLevel"] if inp.get("debug") else cfg["maxHandLevel"]
    real = lambda d: [c["instanceId"] for c in instances if c["instanceId"] not in disabled and c["definitionId"] == d]  # noqa: E731
    grow_indices = [i for i in par("C36")["indices"] if i < n]
    # The p1.1.5 plan fields keep their meaning for one-star sources; the new fields below carry every source.
    one = [s for s in triggered if s["star"] == 1]
    one_hits = Counter(s["ability"] for s in one)
    # 7-d 不断成长与缩小射线: per submitted die the summed change of every source acting on it (one star: the first three, +-1;
    # diamond: every submitted die, +-3), applied once.
    pip_delta = [0] * n
    for s in triggered:
        if s["ability"] in ("C36", "C37"):
            p = P(s)
            for i in (range(n) if p.get("allSubmittedDice") else [k for k in p["indices"] if k < n]):
                pip_delta[i] += p["delta"]
    copy_targets, dye_targets, red_spread, blue_spread = set(), set(), set(), set()
    for s in triggered:
        a, p, diamond = s["ability"], P(s), s["star"] == 2
        if a == "C07": copy_targets |= set(range(1, n)) if diamond else {p["targetIndex"]}
        elif a == "C26": dye_targets |= set(range(n))
        elif a == "C15": red_spread |= set(spread_wide if diamond else spread)
        elif a == "C38": blue_spread |= set(range(n)) if p.get("allSubmittedDice") else {0, n - 1}
    plan = {
        "earnedGold": kind_sum("C01", "goldPerValidSubmission"),
        "goldSpent": par("C138")["goldCost"] * len(gold_hit),
        "copyFirstToSecond": hits["C07"] > 0,
        "dyeAllFacesRed": hits["C26"] > 0,
        "growthNetDelta": one_hits["C36"] * par("C36")["delta"] + one_hits["C37"] * par("C37")["delta"],
        "growthIndices": grow_indices if one_hits["C36"] + one_hits["C37"] > 0 else [],
        "redSpreadIndices": sorted(red_spread),
        "blueSpreadIndices": sorted(blue_spread),
        "cultivationSourceBindings": cultivation,
        "faceChanges": face_changes,
        "growthChanges": growth_changes,
        "upgradeHandId": primary if requested > 0 else "",
        "upgradeRequested": requested,
        "upgradeApplied": max(0, min(requested, level_cap - levels.get(primary, 0))) if requested > 0 else 0,
        "nextPreviousPrimary": primary,
        "nextColorOwnerIds": real("C45"),
        "randomFactorOwnerIds": real("C53"),
        "cannonRiskEmitterIds": [s["emitter"] for s in triggered if s["ability"] == "C42"],
        "glassRiskDieIds": [d["die_id"] for d in dice if d["glass"]],
        # v116 additions (fieldNotes): the dice 骰子复制 overwrites with the first die, the dice 红色主义 dyes, the per-die
        # pip change of 不断成长 / 缩小射线.
        "copyFirstToIndices": sorted(copy_targets),
        "dyeAllFacesRedIndices": sorted(dye_targets),
        "pipDeltaByDie": pip_delta,
    }
    expected = {
        "score": str(total),
        "scoreNumerator": str(exact.numerator),
        "scoreDenominator": str(exact.denominator),
        "baseTotal": str(base_total),
        "pipSum": str(pip_sum),
        "pipContributions": contributions,
        "pipRetriggers": retriggers,
        "retriggerEvents": retrigger_events,
        "sealedDice": sealed,
        "controllerBaseAdds": base_adds,
        "enchantBaseAdd": enchant_base_add,
        "retriggerBaseAdd": retrigger_base,
        "primaryHandId": primary,
        "chosenGroupId": chosen or "",
        "straightRunLength": run_length,
        "straightRequiredLength": need,
        "handMultAdd100": hand_add,
        "scatterMult100": scatter_term,
        "colorHandMult100": color_term,
        "handMultBeforeModifier100": hand_before,
        "totalHandMult100": hand,
        "colorId": color_id or "",
        "colorAdd100": 0,
        "redGroupKey": best_key or 0,
        "redMemberIndices": red_members,
        "redCount": red_count,
        "redPoolCount": red_pool,
        "redBonusCount": red_bonus,
        "redMult100": red_mult,
        "additiveEntries": entries,
        "additiveTotal100": additive_total,
        "enchantAdditiveCount": enchant_adds,
        "multiplierFactors": factors,
        "triggeredMultiplierIds": [f["abilityId"] for f in factors],
        "controllerMultiplierNumerator": str(x.numerator),
        "controllerMultiplierDenominator": str(x.denominator),
        "globalFactors": global_factors,
        "triggeredSourceIds": [s["emitter"] for s in triggered],
        "triggeredControllerIds": sorted({s["ability"] for s in triggered}),
        "afterScorePlan": plan,
        # v116 additions (fieldNotes): 6.1-c the repeated scores counted and the actual count; the star each source reads.
        "repeatedScores": echo_count,
        "repeatedScoresCounted": echo_counted,
        "sourceStars": [{"emitterId": s["emitter"], "abilityId": s["ability"], "star": s["star"]} for s in sources if s["ability"]],
    }
    info = {"sources": [[s["emitter"], s["ability"]] for s in sources], "triggered": [s["emitter"] for s in triggered],
            "kinds": {s["emitter"]: s["ability"] for s in sources}, "echoCount": echo_count, "straightDice": straight_dice,
            "retriggerEvents": retrigger_events, "runLength": run_length, "need": need,
            "stars": {s["emitter"]: s["star"] for s in sources}, "emptySlots": empty_slots,
            "redCount": red_count, "pips": pips, "colors": cols, "doubled": doubled, "alsoFirst": also_first, "alsoEven": also_even}
    return expected, info


# ---- the old samples (RULES_DELTA 1-b, G1-1) ------------------------------------------------------------------------

@contextmanager
def p12_scorer():
    """The after-score functions of tools/v117_golden.py call their module's scorer; give them this one while they run."""
    kept = v117.score
    v117.score = score
    try:
        yield
    finally:
        v117.score = kept


def touched_rules(cfg, inp, expected, info):
    """The clauses of sections 2 and 3 that change this submission against p1.1.7, found from the situation and not by
    comparing numbers. old_samples() requires: no clause here <=> every expected field is identical to the old one."""
    fired = {info["kinds"][e] for e in expected["triggeredSourceIds"]}
    factors = {f["abilityId"] for f in expected["multiplierFactors"]}
    grown = {g["abilityId"] for g in expected["afterScorePlan"]["growthChanges"]}
    out = set()
    if "C142" in fired and info["runLength"] > info["need"]: out.add("2-a")
    if "C69" in factors: out.add("2-b")
    if "C146" in factors: out.add("2-d")
    if "C57" in grown and info["redCount"] > card_params(cfg, "C57")["minRedGroup"]: out.add("2-e")
    out |= {f"3.1 {c}" for c in ("C108", "C70", "C50", "C76", "C06", "C27") if c in fired}
    out |= {f"3.2 {c}" for c in ("C153", "C91", "C19", "C105", "C148") if c in fired}
    if "C49" in fired and 5 in info["pips"]: out.add("3.2 C49")
    if info["alsoFirst"] and inp["submissionOrdinal"] != 0 and fired & {"C153", "C07"}: out.add("3.3-a")
    if info["alsoEven"] and "C18" in fired and len(info["pips"]) % 2 == 1: out.add("3.3-b")
    if "C63" in fired and len(inp["dice"]) + len(inp["pool"]) > inp["permanentDiceCount"]: out.add("3.3-c")
    if "C137" in fired: out.add("3.4 C137")
    if info["doubled"]: out.add("3.6")
    return sorted(out)


def differing_fields(new, old):
    return [k for k in new if canonical(new[k]) != canonical(old.get(k))] + [k for k in old if k not in new]


# The records GoldenScoresV116.json keeps next to `expected`. Both are worked out again from the stored inputs; that the way
# they are worked out here is the old one is checked with the p1.1.7 scorer, which has to give the stored records.

def r10_metric(cfg, name, card, inp, exp):
    """v116 §7-e: the figures a diamond is compared on with three one-star copies."""
    plan = exp["afterScorePlan"]
    mine = [f for f in plan["faceChanges"] if f["sourceId"] == card]
    simple = {"score": lambda: int(exp["score"]), "earnedGold": lambda: plan["earnedGold"], "copiedDice": lambda: len(plan["copyFirstToIndices"]),
              "redSpreadDice": lambda: len(plan["redSpreadIndices"]), "dyedDice": lambda: len(plan["dyeAllFacesRedIndices"]),
              "requiredLength": lambda: exp["straightRequiredLength"], "pipChange": lambda: sum(abs(v) for v in plan["pipDeltaByDie"]),
              "blueSpreadDice": lambda: len(plan["blueSpreadIndices"]), "upgradeApplied": lambda: plan["upgradeApplied"],
              "facesChanged": lambda: len({(f["dieId"], f["faceId"]) for f in mine})}
    if name in simple:
        return simple[name]()
    if name == "upFaceWeightAfter":
        total = 0
        for d in inp["dice"]:
            w = d.get("upFaceWeight", 1)
            for f in (f for f in mine if f["dieId"] == d["dieId"]):
                w = cfg["maxFaceWeight"] if f["kind"] == "weightSet" else min(cfg["maxFaceWeight"], w + f["amount"])
            total += w
        return total
    require(name == "poolPipAfter", f"r10 metric {name}")
    total = 0
    for d in inp["pool"]:
        v = d["pip"]
        for f in (f for f in mine if f["dieId"] == d["dieId"]):
            v = max_pip("d6") if f["kind"] == "pipSet" else min(max_pip("d6"), v + f["amount"])
        total += v
    return total


def r10_record(cfg, old, three, diamond):
    """`old` with its figures worked out again; three and diamond are (input, expected)."""
    rows = []
    for m in old["metrics"]:
        t, d = (r10_metric(cfg, m["metric"], old["card"], *side) for side in (three, diamond))
        up = d > t if m["better"] == "higher" else d < t
        rows.append(dict(m, three=t, diamond=d, relation="持平" if d == t else "更强" if up else "更弱"))
    holds = all(r["relation"] != "更弱" for r in rows)
    relation = "更弱" if not holds else "更强" if any(r["relation"] == "更强" for r in rows) else "持平"
    return dict(old, metrics=rows, diamondAtLeastThree=holds, relation=relation)


def four_copies(inp):
    """The debug hand of crossChecks: the diamond (the first card) replaced by four one-star copies of itself."""
    out = copy.deepcopy(inp)
    first, rest = out["controllers"][0], out["controllers"][1:]
    require(star_of(first) == 2 and inp["bindings"] is None and not inp["disabledControllerIds"] and not inp["randomChoices"], "crossChecks input")
    out["controllers"] = [dict(copy.deepcopy(first), star=1) for _ in range(4)] + rest
    for i, c in enumerate(out["controllers"]):
        c["instanceId"] = f"ctl_{i + 1:02d}"
    out["debug"] = True
    return out


def old_samples(cfg):
    """Compute every old vector again. Scoring cases with the scorer above; the pure functions with the unchanged functions of
    the two earlier references on the p1.2.0 configuration. Returns the counts, the changed samples and any breach of G1-1."""
    report = {"files": OrderedDict(), "changed": [], "breaches": [], "superseded": [], "diamondBelowThree": [], "diamondNotFour": []}
    old_cfg = v12_config.baseline()[0]  # p1.1.7: the numbers the stored records were made with
    for path, version, total in ((OLD_V116, "p1.1.6", 3175), (OLD_V117, "p1.1.7", 522)):
        content = load(path)
        require(content["configVersion"] == version and len(content["cases"]) == total, f"{path.name} header")
        row = Counter()
        scored = {c["id"]: score(c["input"], cfg) for c in content["cases"]}
        by_id = {c["id"]: c for c in content["cases"]}
        for c in content["cases"]:
            expected, info = scored[c["id"]]
            cards = sorted({x["definitionId"] for x in c["input"]["controllers"]} & set(CHANGED))
            fields, rules = differing_fields(expected, c["expected"]), touched_rules(cfg, c["input"], expected, info)
            require(bool(fields) == (canonical(expected) != canonical(c["expected"])), f"{c['id']}: field order")
            row["cases"] += 1
            row["withChangedCards" if cards else "withoutChangedCards"] += 1
            if not fields:
                row["withChangedCardsSame" if cards else "withoutChangedCardsSame"] += 1
            if bool(fields) != bool(rules) or (fields and not cards):
                report["breaches"].append(f"{path.name} {c['id']}: fields {fields}, clauses {rules}, cards {cards}")
            records = OrderedDict()
            if "handChecks" in c:
                new = copy.deepcopy(c["handChecks"])
                new["expected"] = {k: expected[k] for k in new["expected"]}
                new["afterScorePlan"] = {k: expected["afterScorePlan"][k] for k in new["afterScorePlan"]}
                records["handChecks"] = new
            if "r10" in c:
                pair = [c["r10"]["threeCaseId"], c["r10"]["diamondCaseId"]]
                stored = r10_record(cfg, c["r10"], *((by_id[i]["input"], by_id[i]["expected"]) for i in pair))
                require(canonical(stored) == canonical(c["r10"]), f"{c['id']}: the stored r10 record is not reproduced from the old values")
                records["r10"] = r10_record(cfg, c["r10"], *((by_id[i]["input"], scored[i][0]) for i in pair))
                row["r10"] += 1
                if c["r10"]["role"] == "diamond":
                    row["r10Pairs"] += 1
                    report["diamondBelowThree"] += [{"pair": c["r10"]["pair"], "threeCaseId": pair[0], "diamondCaseId": pair[1], **m}
                                                    for m in records["r10"]["metrics"] if m["relation"] == "更弱"]
            if "crossChecks" in c:
                require(set(c["crossChecks"]) == {"fourOneStarCopiesScore"}, f"{c['id']}: unknown crossChecks")
                four = four_copies(c["input"])
                require(v117.score(four, old_cfg)[0]["score"] == c["crossChecks"]["fourOneStarCopiesScore"], f"{c['id']}: the stored crossChecks are not reproduced")
                records["crossChecks"] = {"fourOneStarCopiesScore": score(four, cfg)[0]["score"]}
                row["crossChecks"] += 1
                if records["crossChecks"]["fourOneStarCopiesScore"] != expected["score"]:
                    report["diamondNotFour"].append({"id": c["id"], "card": c["input"]["controllers"][0]["definitionId"], "diamond": expected["score"],
                                                     "fourOneStarCopies": records["crossChecks"]["fourOneStarCopiesScore"]})
            moved = OrderedDict((k, v) for k, v in records.items() if canonical(v) != canonical(c[k]))
            for k in moved:
                row[f"{k}Changed"] += 1
            if fields:
                row["changed"] += 1
                row["scoreChanged"] += "score" in fields
            elif moved:
                row["onlyRecordsChanged"] += 1
                other = [i for i in (c.get("r10", {}).get("threeCaseId"), c.get("r10", {}).get("diamondCaseId")) if i and i != c["id"]]
                rules = sorted({r for i in other for r in touched_rules(cfg, by_id[i]["input"], *scored[i])}
                               | (set(touched_rules(cfg, four_copies(c["input"]), *score(four_copies(c["input"]), cfg))) if "crossChecks" in moved else set()))
                require(rules, f"{c['id']}: a record changed without a clause")
            if fields or moved:
                report["changed"].append({"source": path.name, "id": c["id"], "rules": rules, "changedCards": cards, "expectedChanged": bool(fields),
                                          "changedFields": fields, "changedRecords": list(moved), "oldScore": c["expected"]["score"],
                                          "expected": expected, **moved})
        report["files"][path.name] = dict(row)
    # The pure functions. None of them reads a changed card, except starPip (3.4 replaced v117 2.4-b).
    vectors = Counter()

    def same(kind, name, got, e):
        vectors[kind] += 1
        if canonical(got) != canonical(e["expected"]):
            report["breaches"].append(f"{kind} {name}")

    content = load(OLD_V116)
    for name, entries in content["functions"].items():
        for e in entries:
            same("v116Functions", f"{name}:{e['id']}", v117.special_die_pip_ranks(cfg, e["input"]["permanentDice"]) if name == "specialDiePipRanks"
                 else base.FUNCTIONS[name](cfg, e["input"]), e)
    for e in content["shelf"]:
        same("v116Shelf", str(e["input"]), {"offers": base.shelf(cfg, e["input"]["seed"], e["input"]["cycle"], e["input"].get("heldUniqueIds", ()))}, e)
    for e in content["unlock"]:
        same("v116Unlock", e["id"], base.run_unlock(e["input"]["state"], e["input"]["commands"]), e)
    for e in load(OLD_V117)["functions"]["probability"]:
        same("v117Probability", e["id"], v117.probability(cfg, e["input"]), e)
    with p12_scorer():
        for name, entries in load(OLD_FUNCTIONS)["functions"].items():
            for e in entries:
                if name != "starPip":
                    same("v117Functions", f"{name}:{e['id']}", v117.PURE[name](cfg, e["input"]), e)
                    continue
                # 3.4: the candidates come from the printed pips. These old inputs only name the kinds; with standard dice the
                # pips printed most often are 1-6 as soon as one d6 is held, 1-8 with d8 dice only.
                vectors["v117StarPip"] += 1
                printed = Counter(k + 1 for kind in e["input"]["heldDieKinds"] for k in range(KINDS[kind]["faceCount"]))
                candidates = sorted(p for p in printed if printed[p] == max(printed.values()))
                if len(candidates) != e["expected"]["candidates"]:
                    ticket = e["input"]["ticket"]
                    report["superseded"].append({"source": OLD_FUNCTIONS.name, "function": name, "id": e["id"], "rules": ["3.4"], "input": e["input"],
                                                 "oldExpected": e["expected"], "expected": {"candidates": len(candidates),
                                                 "starPip": candidates[ticket] if ticket < len(candidates) else None}})
    report["vectors"] = dict(vectors)
    return report


# ---- the rules contract (what this file relies on in P0Config.json) ---------------------------------------------------

# Section 4's table: slots at the start and at most, submit capacity, the shop list.
SET_TABLE = OrderedDict((
    ("std", (5, 7, 0, "")), ("red", (3, 5, 0, "C69 C57 C146 C73 C24 C105 C15")), ("elite", (2, 4, 0, "C81 C75 C08 C74")),
    ("ladder", (2, 5, 1, "C142 C159 C29 C40 C80 C88 C06")), ("pairs", (3, 5, 0, "C82 C11 C28 C143 C106")),
    ("gold", (2, 5, 0, "C117 C124 C31 C34 C127 C60 C113")), ("oct", (2, 4, 0, "C88 C06 C74 C149 C72 C126"))))
LADDER_DICE = ((1, 6), (2, 3), (2, 3), (4, 5), (4, 5))                  # 4-d: two pips, three faces each, the smaller first
LADDER_RED = (1, 4)


def ladder_dice():
    """4-d, written from the text: per die the six faces (pip, colour)."""
    return [[{"pip": pip, "color": "red" if pip in LADDER_RED else "blue"} for pip in pair for _ in range(3)] for pair in LADDER_DICE]


def check_config(cfg):
    """The parts of the configuration this reference takes for granted. Card numbers that the calibration may move are not listed:
    the scorer reads them, and the hand values of the samples notice when they move."""
    problems = []

    def want(cond, what):
        if not cond:
            problems.append(what)

    want(cfg["configVersion"] == CONFIG_VERSION, "configVersion (1-a)")
    want([dict(k) for k in cfg["dieKinds"]] == list(KINDS.values()), "dieKinds (v117 2.1)")
    want(cfg["initialSubmitCapacity"] == 5 and cfg["maxSubmitCapacity"] == 8, "submit capacity 5, at most 8 (4-b)")
    want((cfg["submissionsPerStage"], cfg["totalRollsPerHand"], cfg["maxPermanentDice"], cfg["maxTemporaryDice"], cfg["maxActiveDice"]) == (3, 3, 8, 3, 10), "budgets")
    sets = {s["id"]: s for s in cfg["startingSets"]}
    want(list(sets) == list(SET_TABLE), "the seven sets (4)")
    for set_id, (first, most, delta, focus) in SET_TABLE.items():
        s = sets.get(set_id, {})
        want((s.get("initialControllerSlots"), s.get("maxOrdinaryControllerSlots"), s.get("submitCapacityDelta")) == (first, most, delta), f"{set_id}: slots / submit capacity (4)")
        want(s.get("shopFocusIds") == focus.split(), f"{set_id}: shop list (4)")
    want([(s.get("traitControllerId") or None) for s in cfg["startingSets"]] == [None, "C25", "C103", "C83", "C86", "C89", "C81"], "traits of the sets (4-e)")
    for trait, row in SET_OF_TRAIT.items():
        want((trait or "") == sets[row[0]]["traitControllerId"] and row[1:] == SET_TABLE[row[0]][:3], f"SET_OF_TRAIT {row[0]}")
    want([[{"pip": f["pipValue"], "color": f["colorId"]} for f in d] for d in sets["ladder"]["dice"]] == ladder_dice(), "the ladder dice (4-d)")
    definitions = {c["id"]: c for c in cfg["controllers"]}
    for set_id, (_, _, _, focus) in SET_TABLE.items():
        want(all(definitions[c]["rarity"] in ("uncommon", "rare") for c in focus.split()), f"{set_id}: rarities of the shop list (5-b)")
    # 7-c: the new keys, and that the diamond repeats none of the "same, not written again" ones.
    keys = {"C142": ("retriggersPerExtraPip",), "C69": ("groupMultiplierFrom", "groupMultiplierStep100", "groupMultiplierCap"), "C146": ("minRedGroup", "scoreMultiplier100"),
            "C57": ("growthEventPerExtraRed", "groupMultiplierCap"), "C102": ("alsoFirstSubmission",), "C104": ("alsoEvenColors",), "C46": ("rightGrowthMultiplier",)}
    for card, names in keys.items():
        want(all(k in definitions[card]["parameters"] and k not in definitions[card].get("diamondParameters", {}) for k in names), f"{card}: new keys (7-c)")
    for card in ("C49", "C91", "C105", "C148", "C153", "C19"):
        want([card_params(cfg, card, s)["retriggers"] for s in STARS] == [1, 4], f"{card}: retriggers 1 / 4 (3.2-a)")
    want(card_params(cfg, "C19")["maxRetriggerDice"] == card_params(cfg, "C19", 2)["maxRetriggerDice"] == 2, "C19: at most 2 dice (3.2)")
    want({c["id"]: c["offerWeight"] for c in cfg["controllers"]} == {c["id"]: cfg["shop"]["controllerWeights"][c["rarity"]] for c in cfg["controllers"]}, "offer weights (5-c)")
    require(not problems, "P0Config.json does not match the rules text: " + "; ".join(problems))


# ---- readings ---------------------------------------------------------------------------------------------------------

# 待定: the text leaves room here. Each entry is the reading used; samples that depend on one carry its id in `readings`. An entry
# that begins with 已定 has been settled by the coordinator; it stays so that the ids in the samples keep their meaning.
OPEN_READINGS = OrderedDict((
    ("P-01", "首领取消红组倍率时（B22、B36），红色共鸣和锦上添红的卡牌倍数照乘，红火照样成长。理由：2-f 看的是红组颗数，2-g 说这两个倍数是卡牌倍率。"),
    ("P-02", "3.1 的六张卡只记在每颗骰子的 pipContributions 里，不再写 controllerBaseAdds；对穿肠和稳稳分数也不再进整手加分。"),
    ("P-03", "目标骰子被封印时，卡仍然算生效：触发名单、加成、成长照旧，只是那颗骰子不计分。再计次数照旧记在 pipRetriggers 里，不进 retriggerEvents。"),
    ("P-04", "旧的 starPip 样例只写骰子种类，没写骰面。3.4 改看骰面以后，这里按标准骰面重算；SP-03、SP-04、SP-07 的旧值作废。"),
    ("P-05", "稳稳乘数的右边是卡牌栏里的下一张卡，被禁用的卡也占位置，不跳过。成长计划里仍是一条，写翻倍后的数。钻石稳稳乘数也是 ×2。"),
    ("P-06", "小头大用的“全场最小点数”只看提交的骰子，不看留池骰，和它原来的生效条件一样。"),
    ("P-07", "对穿肠每颗的加分 = 配置里“每种 20（钻石 80）”除以 2。"),
    ("P-08", "客串明星的候选按点数从小到大排，抽到的号就是下标。规则没写次序。"),
    ("P-09", "已定：3.7-b 里“每关开始时祭坛献祭带来的成长”一行已删掉，因为 v113 6.2 起没有献祭。每关开始时没有成长，水涨船高也不涨。"),
    ("P-10", "一次升几级时，学无止境（C61）成长几份，水涨船高只算它成长一次；余勇可贾（C59）过关时剩几次提交就涨几份，也只算一次。3.7-d 按卡数，不按份数。"),
    ("P-11", "成长基金（C52）过关时涨的是卖价，不是成长，水涨船高不数它。"),
    ("P-12", "本手被缴械禁用的卡，在这一手里用道具、提交结算时都不成长，被禁用的水涨船高也不涨（1-d：真实的卡没被禁用）。过关结算前禁用名单已清空（v112），所以过关不受影响。样例用 disabledIds 写明。"),
    ("P-13", "已定：现在没有哪个首领会禁用特性，4-c 只说万一禁用时会怎样。样例两种都保留，提交栏格数相同。"),
    ("P-14", "快照的 inventoryCount 现在可以大于道具栏格数（8-b），因为包括用掉的件数。"),
    ("P-15", "扩充货架加出来的格，和刷新前的最后一格，各按 5-f 处理：加格当时是普通格，原来的偏向格不重抽。"),
))


# ---- building snapshots -----------------------------------------------------------------------------------------------

def set_config(cfg, trait_card):
    """The configuration with the submit capacity of the starting set of this trait (4-b: 5 + the set's slots, before the clamp)."""
    return dict(cfg, initialSubmitCapacity=cfg["initialSubmitCapacity"] + SET_OF_TRAIT[trait_card][3])


def snapshot(cfg, d, c="", t="", p="", cap=None, rr=0, ordinal=0, perm=None, wallet=0, wave=False, bwave=False, prev=None, lv=None, clv=None,
             rnd=(), kind=None, mod="", pick=None, used=None, inv=0, slots=None, item=0, before="0", target="300", bind=None, case_id="?"):
    """tools/v117_golden.py snapshot() with the capacity of the set (4-b)."""
    d = dice_of(d) if isinstance(d, str) else d
    pool = dice_of(p) if isinstance(p, str) else p
    controllers = cards_of(c) if isinstance(c, str) else c
    trait = trait_of(t) if isinstance(t, str) else t
    trait_card = trait["definitionId"] if trait else None
    disabled = []
    if "DisableRandomPerHand" in base.effects_of(cfg, mod) and controllers:
        disabled = base.hand_disable_candidates([{"instanceId": x["instanceId"], "alive": True} for x in controllers], [], True, pick)["handDisabledIds"]
    rolls, chances, auto_cap = stage_budgets(set_config(cfg, trait_card), controllers, bind, mod, set(disabled), set())
    if prev is None:
        prev = "" if ordinal == 0 else "scatter"
    if used is None:
        used = [] if ordinal == 0 or prev in ("", "scatter") else [prev]
    owners = [x["instanceId"] for x in controllers if x["definitionId"] == "C53" and x["instanceId"] not in disabled]
    require(len(rnd) == len(owners), f"{case_id}: one C53 position per real enabled C53")
    table53 = card_params(cfg, "C53")["factorUnits2"]
    out = []
    for i, x in enumerate(d):
        entry = {"dieId": f"D{i + 1:03d}", "faceId": x["faceId"], "pip": x["pip"], "glass": x["glass"],
                 "lifetime": LIFETIME_TEMPORARY if x["temp"] else LIFETIME_PERMANENT, "faces": [] if x["short"] else x["faces"]}
        if x["short"]:
            entry.update({"color": x["color"], "gold": x["gold"], "faceId": face_id(x["kind"], 1)})
        elif x["weight"] is not None:
            entry["upFaceWeight"] = x["weight"]
        out.append(entry)
    inp = {
        "dice": out,
        "pool": [{"dieId": f"D{len(d) + i + 1:03d}", "faceId": x["faceId"], "pip": x["pip"], "color": x["color"]} for i, x in enumerate(pool)],
        "capacity": max(auto_cap, len(d)) if cap is None else cap, "rollsRemaining": rr, "rollsUsed": rolls - rr,
        "submissionsRemainingBefore": chances - ordinal,
        "permanentDiceCount": min(len(d) + len(pool) - sum(1 for x in d if x["temp"]), cfg["maxPermanentDice"]) if perm is None else perm,
        "submissionOrdinal": ordinal, "wallet": wallet, "redWave": wave, "blueWave": bwave, "previousPrimary": prev, "controllers": controllers,
        "handLevels": [{"handId": k, "level": v} for k, v in (lv or {}).items()],
        "colorLevels": [{"handId": k, "level": v} for k, v in (clv or {}).items()],
        "randomChoices": [{"ownerInstanceId": o, "units2": table53[k], "ticket": k, "position": k} for o, k in zip(owners, rnd)],
        "stageKind": kind or ("boss" if mod else "normal"), "modifierId": mod, "disabledControllerIds": disabled, "stageHandsUsed": list(used),
        "inventoryCount": inv,
        "ordinaryControllerSlots": max(SET_OF_TRAIT[trait_card][1], min(SET_OF_TRAIT[trait_card][2], occupied_slots(cfg, controllers))) if slots is None else slots,
        "scoreItemMultiplier": item, "stageScoreBefore": before, "stageTarget": target, "bindings": bind, "debug": False, "trait": trait,
    }
    validate(cfg, case_id, inp)
    return inp


def validate(cfg, case_id, inp):
    """A legal p1.2.0 snapshot: the conditions of tools/v117_golden.py with three changes. The capacity counts the set (4-b);
    inventoryCount also counts used items (8-b, P-14); permanent dice may be absent from the hand (3.3-c)."""
    def need(cond, why):
        require(cond, f"{case_id}: illegal case: {why}")

    definitions = {c["id"]: c for c in cfg["controllers"]}
    unique, non_submit = set(cfg["shop"]["uniqueControllerIds"]), set(cfg["enchantRules"]["nonSubmitControllerIds"])
    hand_ids, color_ids = {h["id"] for h in cfg["handDefinitions"]}, {c["id"] for c in cfg["colorDefinitions"]}
    need(set(inp) == v117.INPUT_KEYS and inp["debug"] is False, "input fields")
    dice, pool, ctl = inp["dice"], inp["pool"], inp["controllers"]
    n = len(dice)
    need(1 <= n <= inp["capacity"] <= cfg["maxSubmitCapacity"], "dice count / capacity")
    need(len({d["dieId"] for d in dice + pool}) == n + len(pool), "die ids")
    for d in dice:
        kind = kind_of_die(d)
        need(1 <= d["pip"] <= max_pip(kind) and d["lifetime"] in (LIFETIME_PERMANENT, LIFETIME_TEMPORARY), "die pip / lifetime")
        need(d["lifetime"] == LIFETIME_PERMANENT or kind == "d6", "temporary dice are d6 (v117 2.5-f)")
        if d["faces"]:
            need(set(d) - {"upFaceWeight"} == {"dieId", "faceId", "pip", "glass", "lifetime", "faces"}, "die fields")
            need([f["faceId"] for f in d["faces"]] == face_ids(kind), "faces in id order")
            need(all(set(f) == {"faceId", "pip", "color", "texture", "gold"} and 1 <= f["pip"] <= max_pip(kind) and f["color"] in ("red", "blue")
                     and f["texture"] in ("none", "smooth", "rough") for f in d["faces"]), "face data")
            need(d["pip"] == next(f["pip"] for f in d["faces"] if f["faceId"] == d["faceId"]), "the pip is the one of the face that is up")
            need(1 <= d.get("upFaceWeight", 1) <= cfg["maxFaceWeight"], "upFaceWeight")
        else:
            need(set(d) == {"dieId", "faceId", "pip", "glass", "lifetime", "faces", "color", "gold"}, "shorthand die fields")
    for d in pool:
        need(set(d) == {"dieId", "faceId", "pip", "color"} and 1 <= d["pip"] <= max_pip(kind_of_die(d)), "pool die")
    any_d8 = any(kind_of_die(d) == "d8" for d in dice + pool)
    trait = inp["trait"]
    trait_card = trait["definitionId"] if trait else None
    if trait:
        need(trait_card in TRAIT_CARDS and isinstance(trait["growth"], int) and trait["growth"] >= 0, "trait")
        need(trait["growth"] % definitions[trait_card]["parameters"]["growthEvent"] == 0 if trait_card in GROWING_TRAITS else trait["growth"] == 0, "trait growth step")
        need(all(c["definitionId"] != trait_card for c in ctl), "a card with the name of the trait never appears (v117 3-d)")
    need(len(ctl) <= cfg["maxControllerInstances"] and len({c["instanceId"] for c in ctl}) == len(ctl), "controllers")
    for c in ctl:
        d, ench = c["definitionId"], enchants_of(c)
        need(d in definitions and d not in REMOVED and star_of(c) in STARS and c["instanceId"] != TRAIT_ID, f"controller {d}")
        need(len(set(ench)) == len(ench) and set(ench) <= set(base.ENCHANT_IDS) and c["enchantmentId"] == (ench[0] if ench else "none"), "enchantments")
        need(not ({"base10", "mult2"} & set(ench) and d in non_submit), "score enchant on a non-scoring card")
        need(c["growthCatchup"] == 0 or d in GROWTH, "catch-up")
        need(c["growth"] == 0 or d in GROWTH or d in NEW_GROWTH or (d == "C141" and c["growth"] < 4), "growth")
        need(c["activeColor"] in (("red", "blue") if d == "C45" else ("",)), "activeColor")
        need(c["starPip"] in (range(1, 9 if any_d8 else 7) if d == "C137" else (0,)), "starPip (8-e)")
    held = Counter(c["definitionId"] for c in ctl)
    singles = Counter(c["definitionId"] for c in ctl if star_of(c) == 1 and c["definitionId"] not in unique)
    need(all(held[d] <= 1 for d in unique) and max(singles.values(), default=0) <= 2, "copies of a card in a formal game")
    mimics = {c["instanceId"] for c in ctl if c["definitionId"] == "C41"}
    need(inp["bindings"] is None or set(inp["bindings"]) == mimics and all(b is None or b in {c["instanceId"] for c in ctl} - mimics for b in inp["bindings"].values()), "bindings")
    modifier = modifier_of(cfg, inp["modifierId"])
    fx = set(modifier["effects"]) if modifier else set()
    need(inp["stageKind"] in ("normal", "pressure", "boss") and (modifier is None or inp["stageKind"] == "boss"), "stageKind")
    disabled = inp["disabledControllerIds"]
    need(set(disabled) <= {c["instanceId"] for c in ctl}, "v117 3-f: the trait is never disabled")
    need(len(disabled) == (min(modifier["amount"], len(ctl)) if "DisableRandomPerHand" in fx else 0), "disabled cards")
    need(not (inp["redWave"] and inp["blueWave"]) and inp["scoreItemMultiplier"] in (0, 2), "items")
    need("NoItems" not in fx or not (inp["redWave"] or inp["blueWave"] or inp["scoreItemMultiplier"]), "B02 allows no items")
    need(inp["previousPrimary"] in ({""} | hand_ids | {"scatter"}) and set(inp["stageHandsUsed"]) <= hand_ids, "hands used")
    need(all(e["handId"] in hand_ids and 1 <= e["level"] <= cfg["maxHandLevel"] for e in inp["handLevels"])
         and all(e["handId"] in color_ids and 1 <= e["level"] <= cfg["maxColorLevel"] for e in inp["colorLevels"]), "levels")
    rolls, chances, capacity = stage_budgets(set_config(cfg, trait_card), ctl, inp["bindings"], inp["modifierId"], set(disabled), set())
    ordinal = inp["submissionOrdinal"]
    need(inp["capacity"] >= capacity and inp["rollsUsed"] >= 1 and inp["rollsRemaining"] >= 0 and inp["rollsUsed"] + inp["rollsRemaining"] == rolls, "budgets")
    need(inp["submissionsRemainingBefore"] >= 1 and ordinal == chances - inp["submissionsRemainingBefore"] and len(inp["stageHandsUsed"]) <= ordinal, "submissions")
    need(ordinal == 0 or inp["previousPrimary"] == "scatter" or inp["previousPrimary"] in inp["stageHandsUsed"], "previous primary")
    submitted_temporary = sum(1 for d in dice if d["lifetime"] == LIFETIME_TEMPORARY)
    most_temporary = min(cfg["maxTemporaryDice"], submitted_temporary + len(pool))
    need(submitted_temporary <= cfg["maxTemporaryDice"] and n + len(pool) <= cfg["maxActiveDice"], "dice totals")
    need(n + len(pool) - most_temporary <= inp["permanentDiceCount"] <= cfg["maxPermanentDice"], "permanent dice")
    live = [c["definitionId"] for c in ctl if c["instanceId"] not in disabled]
    need("C131" not in live or inp["stageKind"] != "boss", "C131 is gone in a boss stage")
    need(0 <= inp["inventoryCount"] and inp["wallet"] >= 0, "inventory / wallet")
    _, first_slots, most_slots, _ = SET_OF_TRAIT[trait_card]
    need(max(first_slots, occupied_slots(cfg, ctl)) <= inp["ordinaryControllerSlots"] <= most_slots, "slots")


# ---- GoldenRescoredV12.json -------------------------------------------------------------------------------------------

# New scores of changed old samples, worked out by hand from the stored inputs (docs/specs/v12/G1_NOTES.md writes the steps).
V116, V117 = OLD_V116.name, OLD_V117.name
HAND_RESCORED = OrderedDict((
    ((V116, "D009"), (406, "17+2×4+3=28；28×2.5×(1+4+0.8)")),
    ((V116, "D100"), (437, "17+2×4=25；25×2.5×7=437.5")),
    ((V116, "D158"), (647, "17+5×4=37；37×2.5×7=647.5")),
    ((V116, "D234"), (638, "14+20+24=58；58×11")),
    ((V116, "D252"), (651, "7+16+8=31；31×21")),
    ((V116, "D318"), (2247, "17+12=29；29×2.5×31=2247.5")),
    ((V116, "D350"), (434, "28×2.5×6.2")),
    ((V116, "D351"), (392, "28×2.5×5.6")),
    ((V116, "N167"), (400, "(17+3)×2.5×8")),
    ((V116, "N203"), (78, "(7+4+2)×6")),
    ((V116, "Z026"), (1680, "21×4×10×2")),
    ((V116, "V112-Y007"), (21, "6×(2.5+1)")),
    ((V116, "V112-Y008"), (21, "6×(2.5+1)")),
    ((V116, "V112-V111-Q029"), (3861, "20×13.5×11×1.3")),
    ((V116, "V112-V111-Q110"), (808, "33×3.5×7=808.5")),
    ((V116, "V112-V111-Q113"), (170, "17×2.5×4")),
    ((V116, "V112-V111-Q167"), (15, "6×2.5")),
    ((V116, "V112-V111-Q174"), (31, "9×3.5=31.5")),
    ((V116, "V112-V111-Q175"), (87, "14×2.5×2.5=87.5")),
    ((V116, "V112-V111-Q177"), (115, "33×3.5=115.5")),
    ((V116, "V112-V111-Q178"), (52, "15×3.5=52.5")),
    ((V116, "V112-V111-M-C19-hit"), (118, "19×2.5×2.5=118.75")),
    ((V116, "V112-V111-M-C49-hit"), (220, "22×2.5×4")),
    ((V116, "V112-V111-M-C49-two_hit"), (560, "32×2.5×7")),
    ((V116, "V112-V111-M-C105-hit"), (96, "16×6")),
    ((V116, "V112-V111-L09-N036"), (96, "11×3.5×2.5=96.25")),
    ((V116, "V112-V111-L10-P168"), (11411, "28×28.5×11×1.3=11411.4")),
    ((V116, "V112-V111-L10-P446"), (99335, "66×6×6×10.72×1.3×3=99335.808")),
    ((V117, "T115"), (2640, "33×4×10×2")),
    ((V117, "T117"), (3360, "28×6×20")),
    ((V117, "T119"), (5760, "36×8×20")),
    ((V117, "T121"), (43200, "5760×7.5")),
    ((V117, "R082"), (2304, "18×16×8")),
    ((V117, "R255"), (1078, "(18+0+54+2+3)=77；77×7×2")),
))

RESCORED_NOTES = OrderedDict((
    ("entries[]", "旧样例里数值变了的计分样例，一条一行。source 是来源文件，id 是那个文件里的编号。input 不重复写，去来源文件取。"),
    ("rules", "变化的原因：RULES_DELTA 的条款号。3.1、3.2 后面跟卡牌编号，因为同一条管六张卡。"),
    ("changedCards", "这条样例里有哪些改动卡。"),
    ("changedFields", "expected 里哪些字段和旧值不同。空数组表示只有附带记录变了。"),
    ("changedRecords", "附带记录里哪些变了（handChecks、r10、crossChecks）。变了的整块写在同名字段里，没变的不写。"),
    ("oldScore", "旧的 score，方便对照。"),
    ("expected", "新的整条期望值。"),
    ("handScore", "有这一项时，新分数已手算核对；steps 是算式，不足 1 的部分舍去。"),
    ("superseded[]", "函数样例里规则换掉的条目：3.4 改了客串明星的候选，旧的 starPip 三条不再适用。旧输入只有骰子种类，这里按标准骰面算候选。"),
    ("counts", "每个来源文件的条数。withoutChangedCards：不含 23 张改动卡；…Same：逐字段不变。"),
    ("diamondBelowThree / diamondNotFour", "按新规则重算 r10 成对样例和 crossChecks 后，钻石低于三张一星、或不等于四张一星的条目。空数组表示没有。"),
))


def rescored_file(cfg, report):
    """GoldenRescoredV12.json from old_samples(): only what changed, one entry per line."""
    require(not report["breaches"], "old samples: " + "; ".join(report["breaches"][:5]))
    changed = {(e["source"], e["id"]): e for e in report["changed"]}
    entries, mismatches = [], []
    for key, (value, steps) in HAND_RESCORED.items():
        if key not in changed:
            mismatches.append(f"{key}: worked out by hand as changed, but it did not change")
        elif changed[key]["expected"]["score"] != str(value):
            mismatches.append(f"{key}: hand-computed {value}, reference gives {changed[key]['expected']['score']}")
    require(not mismatches, "rescored samples: " + "; ".join(mismatches))
    for key, e in changed.items():
        out = OrderedDict((k, e[k]) for k in ("source", "id", "rules", "changedCards", "changedFields", "changedRecords", "oldScore"))
        if key in HAND_RESCORED:
            out["handScore"] = {"score": str(HAND_RESCORED[key][0]), "steps": HAND_RESCORED[key][1]}
        out["expected"] = e["expected"]
        for k in e["changedRecords"]:
            out[k] = e[k]
        entries.append(out)
    header = OrderedDict((
        ("schema", RESCORED_SCHEMA), ("configVersion", cfg["configVersion"]), ("generator", "tools/v12_golden.py"),
        ("entryCount", len(entries)), ("counts", report["files"]), ("unchangedFunctionVectors", report["vectors"]),
        ("fieldNotes", RESCORED_NOTES), ("diamondBelowThree", report["diamondBelowThree"]), ("diamondNotFour", report["diamondNotFour"]),
        ("superseded", report["superseded"])))
    return render_lines(header, "entries", entries)


def render_lines(header, name, entries):
    """A JSON object whose last field is a list with one entry per line."""
    dump = lambda v: json.dumps(v, ensure_ascii=False, separators=(",", ":"))  # noqa: E731
    head = "".join(f"  {dump(k)}: {dump(v)},\n" for k, v in header.items())
    return "{\n" + head + f"  {dump(name)}: [\n" + ",\n".join("    " + dump(e) for e in entries) + "\n  ]\n}\n"


def link_targets(card, pips, colors):
    """Sections 3.1 and 3.2: the submitted dice a triggered link card acts on (indices from the left)."""
    n, nth = len(pips), [pips[:i].count(p) for i, p in enumerate(pips)]
    if card in ("C108", "C70", "C153"): return [0]
    if card in ("C50", "C148"): return [n - 1]
    if card == "C76": return [(n - 1) // 2]
    if card == "C06": return [i for i in range(n) if nth[i] == 0]
    if card == "C27": return [i for i in range(n) if pips.count(pips[i]) >= 2 and nth[i] < 2]
    if card == "C49": return [i for i in range(n) if pips[i] == 5]
    if card == "C91": return [i for i in range(n) if (i == 0 or pips[i] > pips[i - 1]) and (i == n - 1 or pips[i] > pips[i + 1])]
    if card == "C19": return [i for i in range(n) if pips[i] == min(pips)][:2]
    return [colors.count("red") - 1, colors.count("red")]                     # C105


PER_DIE_LINKS = ("C108", "C70", "C50", "C76", "C06", "C27")
RETRIGGER_LINKS = ("C49", "C153", "C91", "C19", "C105", "C148")


def automatic_readings(cfg, inp, expected, info):
    """The open readings a scoring sample depends on, found from the situation."""
    out = set(v117.automatic_readings(inp, expected))
    fx = base.effects_of(cfg, inp["modifierId"])
    fired = {info["kinds"][e] for e in expected["triggeredSourceIds"]}
    grown = {g["ownerInstanceId"] for g in expected["afterScorePlan"]["growthChanges"]}
    if "NoRed" in fx and ({"C69", "C146"} & {f["abilityId"] for f in expected["multiplierFactors"]} or "C57" in {g["abilityId"] for g in expected["afterScorePlan"]["growthChanges"]}):
        out.add("P-01")
    if fired & set(PER_DIE_LINKS):
        out.add("P-02")
    if any(expected["sealedDice"][i] for card in fired & set(PER_DIE_LINKS + RETRIGGER_LINKS) for i in link_targets(card, info["pips"], info["colors"])):
        out.add("P-03")
    row = inp["controllers"]
    for a, b, c in zip(row, row[1:], row[2:]):
        if a["definitionId"] == "C46" and a["instanceId"] not in inp["disabledControllerIds"] and b["instanceId"] in inp["disabledControllerIds"] and c["instanceId"] in grown:
            out.add("P-05")
    if "C19" in fired and inp["pool"] and min(d["pip"] for d in inp["pool"]) < min(info["pips"]):
        out.add("P-06")
    if "C135" in fired and inp["inventoryCount"] > cfg["maxConsumableSlots"]:
        out.add("P-14")
    return sorted(out)


# ---- random snapshots -------------------------------------------------------------------------------------------------

# What usually makes each changed card trigger. The first pattern is taken more often.
LEAD_PATTERNS = {
    "C142": ("straight",), "C69": ("reds",), "C146": ("reds",), "C57": ("reds",), "C108": ("random", "same"), "C70": ("random", "same"),
    "C50": ("random", "same"), "C76": ("random", "same"), "C06": ("straight", "random"), "C27": ("pairs", "same"), "C49": ("fives",),
    "C153": ("random", "same"), "C91": ("zigzag",), "C19": ("low",), "C105": ("redblue",), "C148": ("random", "same"),
    "C102": ("random", "same"), "C104": ("alternating",), "C63": ("random", "same"), "C137": ("same", "random"), "C135": ("random",),
    "C46": ("random", "straight", "same"), "C161": ("random", "straight", "same")}
PATTERNS = ("random", "same", "straight", "reds", "pairs", "fives", "zigzag", "low", "redblue", "alternating", "palindrome")
# Cards that act on the same dice, the same groups or the same growth as the changed ones.
PARTNERS = ("C41 C07 C18 C25 C24 C73 C160 C158 C45 C93 C94 C29 C103 C65 C20 C64 C03 C106 C109 C143 C66 C67 C68 C147 C12 C151 C152 C47 C150 "
            "C84 C85 C55 C83 C08 C11 C14 C144 C28 C40 C75 C77 C81 C156 C54 C56 C59 C58").split()
GROWERS = "C84 C85 C55 C54 C56 C08 C11 C14 C144 C28 C40 C75 C77 C156 C148 C102 C153 C57 C18".split()


def wanted_dice(rng, pattern, kinds):
    """Pips and colours (None = whatever the face shows) for the submitted dice, left to right. May turn a d6 of a mixed hand
    into a d8 to show a 7 or an 8."""
    n, top = len(kinds), max(max_pip(k) for k in kinds)
    pips, colors = [1 + rng.below(top) for _ in range(n)], [None] * n
    if pattern in ("same", "reds"):
        pip = 1 + rng.below(min(top, 8))
        for i in range(n):
            if rng.percent(85 if pattern == "reds" else 60): pips[i] = pip
            if pattern == "reds" and rng.percent(90): colors[i] = "red"
    elif pattern == "straight":
        length = n - (rng.below(3) if n > 4 else 0)
        length = min(length, top)
        first = 1 + rng.below(top - length + 1)
        run = [first + i for i in range(length)] + [1 + rng.below(top) for _ in range(n - length)]
        pips = run if rng.percent(40) else rng.sample(run, n)
    elif pattern == "pairs":
        values = rng.sample(range(1, top + 1), min(top, (n + 1) // 2))
        pips = [values[(i // 2) % len(values)] for i in range(n)]
        if rng.percent(50): pips = rng.sample(pips, n)
    elif pattern == "fives":
        pips = [5 if rng.percent(55) else p for p in pips]
        pips[rng.below(n)] = 5
    elif pattern == "zigzag":
        up = rng.below(2)
        pips = [(1 + rng.below(top // 2)) if i % 2 == up else (top // 2 + 1 + rng.below(top - top // 2)) for i in range(n)]
    elif pattern == "low":
        pips = [1 + rng.below(3) if rng.percent(60) else p for p in pips]
        pips[rng.below(n)] = 1 + rng.below(2)
    elif pattern == "redblue":
        cut = 1 + rng.below(n - 1) if n > 1 else 1
        colors = ["red" if i < cut else "blue" for i in range(n)]
    elif pattern == "alternating":
        first = rng.below(2)
        colors = ["red" if i % 2 == first else "blue" for i in range(n)]
    elif pattern == "palindrome":
        for i in range(n // 2): pips[n - 1 - i] = pips[i]
    for i in range(n):
        if pips[i] > max_pip(kinds[i]): kinds[i] = "d8"
    return pips, colors


def showing(faces, up, pip, color):
    up = faces[up]
    if pip is not None: up["pip"] = pip
    if color is not None: up["color"] = color
    return up


def random_dice(rng, mode, n, pattern, short):
    """n submitted dice of the mode d6 / d8 / mixed with the wanted pips and colours."""
    kinds = [mode if mode != "mixed" else rng.pick(("d6", "d8")) for _ in range(n)]
    pips, colors = wanted_dice(rng, pattern, kinds)
    if mode == "mixed" and n > 1 and len(set(kinds)) == 1:
        other = [i for i in range(n) if kinds[0] == "d6" or pips[i] <= 6]
        if other: kinds[rng.pick(other)] = "d8" if kinds[0] == "d6" else "d6"
    out, temps = [], 0
    for kind, pip, color in zip(kinds, pips, colors):
        faces = random_faces(rng, kind)
        up = showing(faces, rng.below(len(faces)), pip, color)
        die = {"kind": kind, "faces": faces, "glass": rng.percent(8), "short": short, "temp": False,
               "weight": 1 + rng.below(5) if not short and rng.percent(20) else None}
        if kind == "d6" and temps < 3 and rng.percent(7):                     # v117 2.5-f: a temporary die is the standard d6
            die["faces"] = standard_faces("d6")
            up = die["faces"][pip - 1]
            if color in (None, up["color"]):
                die.update({"glass": False, "weight": None, "temp": True})
                temps += 1
            else:
                up["color"] = color
        die.update({"faceId": up["faceId"], "pip": up["pip"], "color": up["color"], "gold": up["gold"]})
        out.append(die)
    return out


def rich_snapshot(cfg, rng, case_id, lead="", star=1):
    """One legal p1.2.0 snapshot around the changed card `lead` ("" = none): dice that often trigger it, cards that touch the
    same dice, groups or growth, a trait, a boss modifier and the rest of the hand state."""
    definitions = {c["id"]: c for c in cfg["controllers"]}
    unique, non_submit = set(cfg["shop"]["uniqueControllerIds"]), set(cfg["enchantRules"]["nonSubmitControllerIds"])
    # Dice.
    roll = rng.below(100)
    mode = "d6" if roll < 30 else "d8" if roll < 60 else "mixed"
    n = rng.pick((1, 2, 3, 3, 4, 4, 5, 5, 5, 6, 6, 7, 7, 8, 8))
    patterns = LEAD_PATTERNS.get(lead, PATTERNS)
    pattern = patterns[0] if rng.percent(55) else rng.pick(patterns) if rng.percent(60) else rng.pick(PATTERNS)
    if pattern == "straight": n = max(n, 3 + rng.below(4))
    if pattern in ("zigzag", "alternating", "reds"): n = max(n, 3)
    held = random_dice(rng, mode, n, pattern, rng.percent(35))
    temps = sum(1 for x in held if x["temp"])
    red_n = sum(1 for x in held if x["color"] == "red")
    pool = []
    for _ in range(1 + rng.below(min(4, cfg["maxActiveDice"] - n)) if rng.percent(85 if lead == "C70" else 55) else 0):
        kind = mode if mode != "mixed" else rng.pick(("d6", "d8"))
        faces = random_faces(rng, kind)
        up = showing(faces, rng.below(len(faces)), None, "red" if pattern == "reds" and rng.percent(60) else None)
        pool.append({"faceId": up["faceId"], "pip": up["pip"], "color": up["color"]})
    any_d8 = any(x["kind"] == "d8" for x in held) or any(x["faceId"][0] == "E" for x in pool)
    least = max(0, n + len(pool) - min(cfg["maxTemporaryDice"], temps + len(pool)))
    perm = min(cfg["maxPermanentDice"], n + len(pool) - temps)
    if rng.percent(25): perm = least + rng.below(cfg["maxPermanentDice"] - least + 1)
    # Cards: the lead with what makes it interesting, then others, then the slots of the set.
    trait = None if rng.percent(35) else rng.pick(TRAIT_CARDS)
    _, first_slots, most_slots, _ = SET_OF_TRAIT[trait]
    scoring = [c["id"] for c in cfg["controllers"] if c["id"] in SCORING | set(DIAMOND_ONLY_SCORING)]
    any_star = lambda: 2 if rng.percent(30) else 1  # noqa: E731
    names = [(lead, star)] if lead else [(rng.pick(list(CHANGED)), any_star())]
    if lead:
        if lead not in unique and rng.percent(22): names.insert(rng.below(2), (lead, any_star()))
        if rng.percent(22): names.insert(rng.below(len(names)), ("C41", any_star()))
        if lead == "C46" and rng.percent(75): names.append((rng.pick(GROWERS + ["C161"]), any_star()))
        if lead == "C161": names += [(c, any_star()) for c in rng.sample(GROWERS, 1 + rng.below(3))]
        if lead == "C102" and rng.percent(60): names.insert(rng.below(len(names) + 1), (rng.pick(("C153", "C07", "C153")), any_star()))
        if lead == "C104" and rng.percent(60): names.insert(rng.below(len(names) + 1), ("C18", any_star()))
        if lead == "C146" and rng.percent(40): names.append((rng.pick(("C69", "C57", "C73")), any_star()))
        if lead == "C69" and rng.percent(40): names.append((rng.pick(("C146", "C57", "C73")), any_star()))
    for _ in range(max(0, 1 + rng.below(8) - len(names))):
        roll = rng.below(100)
        name = rng.pick(list(CHANGED)) if roll < 60 else rng.pick(PARTNERS) if roll < 85 else rng.pick(scoring)
        names.insert(rng.below(len(names) + 1), (name, any_star()))
    cards, singles, seen = [], Counter(), Counter()
    for name, s in names:
        if name == trait or name not in definitions or (name in unique and seen[name]) or (name not in unique and s == 1 and singles[name] == 2):
            continue
        seen[name] += 1
        singles[name] += s == 1
        one = card_params(cfg, name)
        enchants = [e for e in base.ENCHANT_IDS if rng.percent(8) and not (e in ("base10", "mult2") and name in non_submit)]
        growth = 0
        if name == "C141": growth = rng.below(4)
        elif name == "C57": growth = rng.below(25) * one["growthEventPerExtraRed"] * rng.below(2)
        elif name in GROWTH | NEW_GROWTH: growth = rng.below(9) * one["growthEvent"]
        shown = [x["pip"] for x in held]
        cards.append({"instanceId": "", "definitionId": name, "enchantmentId": "", "growth": growth,
                      "growthCatchup": rng.below(4) * cfg["growthCatchupPerCycle"][one["growthKind"]] if name in GROWTH else 0, "turnoverUnits2": 3,
                      "activeColor": rng.pick(("red", "blue")) if name == "C45" else "",
                      "starPip": (rng.pick(shown) if rng.percent(65) else 1 + rng.below(8 if any_d8 else 6)) if name == "C137" else 0, "star": s, "enchantmentIds": enchants})
    while occupied_slots(cfg, cards) > most_slots:
        bare = [c for c in cards if "slotless" not in c["enchantmentIds"]]
        loose = [c for c in cards if c["definitionId"] != lead]
        if rng.percent(40) or not loose:
            chosen = rng.pick(bare)
            chosen["enchantmentIds"] = ["slotless"] + chosen["enchantmentIds"]
        else:
            cards.remove(rng.pick(loose))
    for i, c in enumerate(cards):
        c["instanceId"], c["enchantmentId"] = f"ctl_{i + 1:02d}", (c["enchantmentIds"] or ["none"])[0]
    mimics = [c["instanceId"] for c in cards if c["definitionId"] == "C41"]
    bind = {m: rng.pick([c["instanceId"] for c in cards if c["instanceId"] not in mimics] + [None]) for m in mimics} if mimics and len(cards) > 1 and rng.percent(20) else None
    # The stage.
    mod = rng.pick(base.ACTIVE_MODIFIERS) if rng.percent(65) else ""
    items = mod != "B02" and rng.percent(15)
    pick = rng.below(len(cards)) if mod == "B25" and cards else None
    disabled = {cards[pick]["instanceId"]} if pick is not None else set()
    owners = sum(1 for c in cards if c["definitionId"] == "C53" and c["instanceId"] not in disabled)
    trait_state = {"definitionId": trait, "growth": rng.below(6) * card_params(cfg, trait)["growthEvent"] if trait in GROWING_TRAITS else 0} if trait else None
    rolls, chances, auto_cap = stage_budgets(set_config(cfg, trait), cards, bind, mod, disabled, set())
    ordinal = rng.below(chances)
    if lead == "C102" and rng.percent(75): ordinal = chances - 1
    if lead == "C153" and rng.percent(60): ordinal = 0
    rr = rng.below(rolls)
    if lead == "C148" and rolls > 1 and rng.percent(75): rr = 1 + rng.below(rolls - 1)
    if lead == "C76" and rolls > 1 and rng.percent(75): rr = rng.below(rolls - 1)
    hands = [h["id"] for h in cfg["handDefinitions"] if h["id"] != "scatter"]
    used = rng.sample(hands, min(ordinal, 1 + rng.below(2))) if ordinal else []
    wave = rng.below(3) if items else 0
    occupied = max(first_slots, occupied_slots(cfg, cards))
    target = 100 * (1 + rng.below(400))
    return snapshot(cfg, held, cards, trait_state, pool, cap=min(cfg["maxSubmitCapacity"], max(auto_cap, n) + (1 if rng.percent(12) else 0)), rr=rr, ordinal=ordinal,
                    perm=perm, wallet=rng.below(60), wave=wave == 1, bwave=wave == 2, prev=("scatter" if rng.percent(30) else used[-1]) if ordinal else "",
                    lv={h: 1 + rng.below(6) for h in rng.sample(hands + ["scatter"], rng.below(4))}, clv={c: 1 + rng.below(4) for c in ("all_blue", "all_red") if rng.percent(25)},
                    rnd=[rng.below(9) for _ in range(owners)], kind="boss" if mod else rng.pick(("normal", "normal", "pressure", "boss")), mod=mod, pick=pick, used=used,
                    inv=1 + rng.below(8) if lead == "C135" and rng.percent(85) else rng.below(4), slots=occupied + rng.below(most_slots - occupied + 1),
                    item=2 if items and rng.percent(50) else 0, before=str(rng.below(target)), target=str(target), bind=bind, case_id=case_id)


def lead_of(index):
    """Round robin over the 23 changed cards, one star then diamond; every tenth sample has no lead."""
    if index % 10 == 9:
        return "", 1
    k = index - index // 10
    return list(CHANGED)[k % len(CHANGED)], 1 + (k // len(CHANGED)) % 2


def seeded(seed, index):
    """Every sample has its own stream, so a file does not depend on how many processes wrote it."""
    return Rng(seed * 0x9E3779B97F4A7C15 + (index + 1) * 0xD1342543DE82EF95)


def random_case(cfg, seed, index, case_id, source):
    lead, star = lead_of(index)
    inp = rich_snapshot(cfg, seeded(seed, index), case_id, lead, star)
    expected, info = score(inp, cfg)
    case = OrderedDict((("id", case_id), ("source", source), ("rules", touched_rules(cfg, inp, expected, info)), ("tags", automatic_tags(inp)), ("handChecked", False)))
    opened = automatic_readings(cfg, inp, expected, info)
    if opened:
        case["readings"] = opened
    case.update({"input": inp, "expected": expected})
    return case


# ---- the bulk file ------------------------------------------------------------------------------------------------------

def bulk_chunk(args):
    seed, first, last = args
    cfg = load_config()
    return "".join(render_case(random_case(cfg, seed, i, f"B{i + 1:06d}", "bulk")) + ",\n" for i in range(first, last))


def render_case(c):
    """One sample on one line."""
    return json.dumps(c, ensure_ascii=False, separators=(",", ":"))


def write_bulk(path, count, seed, jobs):
    """The bulk comparison file: the format of GoldenScoresV12.json without descriptions, one sample per line."""
    cfg = load_config()
    check_config(cfg)
    require(1 <= jobs <= 4 and count >= 1, "1-4 processes")
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    header = OrderedDict((("schema", SCHEMA), ("configVersion", cfg["configVersion"]), ("generator", f"tools/v12_golden.py bulk --cases {count} --seed {seed}"),
                          ("caseCount", count), ("seed", seed), ("configSha256", hashlib.sha256(CONFIG.read_bytes()).hexdigest()), ("readings", OPEN_READINGS)))
    dump = lambda v: json.dumps(v, ensure_ascii=False, separators=(",", ":"))  # noqa: E731
    step = 250
    work = [(seed, i, min(count, i + step)) for i in range(0, count, step)]
    digest = hashlib.sha256()
    with path.open("wb") as out:
        def put(text):
            data = text.encode("utf-8")
            digest.update(data)
            out.write(data)

        put("{" + ",\n".join(f"{dump(k)}:{dump(v)}" for k, v in header.items()) + ',\n"cases":[\n')
        with multiprocessing.Pool(jobs) as workers:
            for k, text in enumerate(workers.imap(bulk_chunk, work)):
                put(text if k + 1 < len(work) else text[:-2] + "\n")
        put('],\n"functions":{},\n"shelf":[],\n"unlock":[]}\n')
    return path.stat().st_size, digest.hexdigest()


def bulk_cases(path):
    """The samples of a bulk file, one at a time (one per line), after its header."""
    with Path(path).open(encoding="utf-8") as lines:
        head = []
        for line in lines:
            if line == '"cases":[\n':
                break
            head.append(line)
        header = json.loads("".join(head).rstrip().rstrip(",") + "}")
        yield header
        for line in lines:
            if line.startswith("]"):
                return
            yield json.loads(line.rstrip().rstrip(","))


def bulk_coverage(cfg, path):
    """RULES_DELTA 10.1, counted from the stored input and expected values only. Returns (rows, problems)."""
    stream = bulk_cases(path)
    header = next(stream)
    names = {c["id"]: c["displayName"] for c in cfg["controllers"]}
    shown, fired, touched, effect_card = Counter(), Counter(), Counter(), Counter()
    red69, red146, same, mimicked, submitted, kinds, stars, extra = Counter(), Counter(), Counter(), Counter(), Counter(), Counter(), Counter(), Counter()
    total = 0
    for c in stream:
        total += 1
        inp, exp = c["input"], c["expected"]
        by_id = {x["instanceId"]: x for x in inp["controllers"]}
        live = set(exp["triggeredSourceIds"])
        held = {(x["definitionId"], star_of(x)) for x in inp["controllers"] if x["definitionId"] in CHANGED}
        for key in held: shown[key] += 1
        for key in {(by_id[i]["definitionId"], star_of(by_id[i])) for i in live if i in by_id and by_id[i]["definitionId"] in CHANGED}: fired[key] += 1
        abilities = Counter(s["abilityId"] for s in exp["sourceStars"] if s["emitterId"] in live)
        copied = {s["abilityId"] for s in exp["sourceStars"] if s["emitterId"] in by_id and by_id[s["emitterId"]]["definitionId"] == "C41"}
        for r in c["rules"]: touched[r] += 1
        if abilities["C69"]: red69[min(exp["redCount"], 9)] += 1
        if abilities["C146"]: red146[min(exp["redCount"], 9)] += 1
        for card in ("C69", "C146", "C46", "C153"):
            if abilities[card] >= 2:
                (mimicked if card in copied else same)[card] += 1
        for code in base.effects_of(cfg, inp["modifierId"]):
            for card, _ in held: effect_card[code, card] += 1
        submitted[len(inp["dice"])] += 1
        found = {kind_of_die(d) for d in inp["dice"]}
        kinds["混合" if len(found) == 2 else "只有八面骰" if "d8" in found else "只有六面骰"] += 1
        extra["含玻璃骰"] += any(d["glass"] for d in inp["dice"])
        extra["含临时骰"] += any(d["lifetime"] == LIFETIME_TEMPORARY for d in inp["dice"])
        extra["含封印的骰子"] += any(exp["sealedDice"])
        extra["有百变模仿"] += any(x["definitionId"] == "C41" for x in inp["controllers"])
        extra["有附魔"] += any(enchants_of(x) for x in inp["controllers"])
        extra["有特性"] += inp["trait"] is not None
        extra["有禁用的卡"] += bool(inp["disabledControllerIds"])
        extra["有首领减益"] += bool(inp["modifierId"])
        extra["只剩 1 次提交"] += inp["submissionsRemainingBefore"] == 1
        extra["还有剩余投掷"] += inp["rollsRemaining"] > 0
        stars[len(inp["controllers"])] += 1
    rows = []
    row = lambda item, least, got: rows.append((item, least, got))  # noqa: E731
    row("样例总数", 36000, total)
    for card in CHANGED:
        for star in STARS:
            text = f"{names[card]} {card} {'一星' if star == 1 else '钻石'}"
            row(f"{text} 出现", 200, shown[card, star])
            row(f"{text} 生效", 50, fired[card, star])
    for k in range(3, 10):
        row(f"2-b 红色共鸣生效，红组 {k if k < 9 else '9 颗以上'}{' 颗' if k < 9 else ''}", 20, red69[k])
    for k in range(2, 10):
        row(f"2-d 锦上添红生效，红组 {k if k < 9 else '9 颗以上'}{' 颗' if k < 9 else ''}", 20, red146[k])
    for card in ("C69", "C146", "C46", "C153"):
        row(f"{names[card]} 两个以上来源，同名", 20, same[card])
        row(f"{names[card]} 两个以上来源，含模仿", 20, mimicked[card])
    for code in base.SCORING_EFFECTS:
        worst = min(CHANGED, key=lambda c: effect_card[code, c])
        row(f"减益 {code} 和 23 张卡，最少的一张 {names[worst]}", 20, effect_card[code, worst])
    for k in range(1, 9):
        row(f"提交 {k} 颗", 100, submitted[k])
    for name in ("只有六面骰", "只有八面骰", "混合"):
        row(name, 1000, kinds[name])
    info = [("规则真的起作用：" + r, touched[r]) for r in sorted(touched)] + sorted(extra.items()) + [(f"卡组 {k} 张", stars[k]) for k in sorted(stars)]
    return header, rows, info


def print_bulk_coverage(cfg, path):
    header, rows, info = bulk_coverage(cfg, path)
    print(f"{path}: {header['generator']}")
    print("| 10.1 的要求 | 至少 | 实有 | 达标 |\n| --- | --- | --- | --- |")
    for item, least, got in rows:
        print(f"| {item} | {least} | {got} | {'是' if got >= least else '否'} |")
    print("\n| 另外统计（没有最低数） | 条数 |\n| --- | --- |")
    for item, got in info:
        print(f"| {item} | {got} |")
    short = [item for item, least, got in rows if got < least]
    print(f"\n{len(rows)} 行，{len(short)} 行没达标" + (": " + "、".join(short) if short else ""))
    return short


# ---- the scoring samples ------------------------------------------------------------------------------------------------

RUN5 = "1 2 3 4 5"
R4 = lambda k: " ".join(["4"] * k)  # noqa: E731  (k red fours)


def build_cases(cfg):
    """Hand-written samples T001… with hand-computed values (s = score, chk = expected fields, plan = after-score plan fields),
    then the random samples R001…. The build fails when the scorer disagrees with a hand value. Colours: 1 and 4 are red, the
    other pips blue. Without anything else a hand of different pips scores its pip sum (scatter ×1, both colours)."""
    cases, mismatches = [], []

    def add(desc, dice, cards="", rules=(), tags=(), s=None, chk=None, plan=None, open_=(), **kw):
        case_id = f"T{len(cases) + 1:03d}"
        inp = snapshot(cfg, dice, cards, case_id=case_id, **kw)
        expected, info = score(inp, cfg)
        pins = dict(chk or {}, **({"score": str(s)} if s is not None else {}))
        for key, value in pins.items():
            if expected[key] != value:
                mismatches.append(f"{case_id} {desc}: hand-computed {key}={value!r}, reference gives {expected[key]!r}")
        for key, value in (plan or {}).items():
            if expected["afterScorePlan"][key] != value:
                mismatches.append(f"{case_id} {desc}: hand-computed plan {key}={value!r}, reference gives {expected['afterScorePlan'][key]!r}")
        case = {"id": case_id, "description": desc, "source": "new", "rules": [rules] if isinstance(rules, str) else list(rules),
                "tags": ([tags] if isinstance(tags, str) else list(tags)) + automatic_tags(inp), "handChecked": bool(pins or plan)}
        if pins or plan:
            case["handChecks"] = {"expected": pins, "afterScorePlan": plan or {}}
        opened = sorted(set(open_) | set(automatic_readings(cfg, inp, expected, info)))
        if opened:
            case["readings"] = opened
        case.update({"input": inp, "expected": expected})
        cases.append(case)

    def fac(ability, num, den=1, emitter="ctl_01"):
        return {"emitterId": emitter, "abilityId": ability, "numerator": str(num), "denominator": str(den)}

    def grow(*rows):
        """(card number in the row or 0 = the trait, ability, delta) -> growthChanges."""
        return {"growthChanges": [{"ownerInstanceId": f"ctl_{k:02d}" if k else TRAIT_ID, "abilityId": a, "delta": d, "reset": False, "halve": False} for k, a, d in rows]}

    halved = lambda k, a: {"ownerInstanceId": f"ctl_{k:02d}", "abilityId": a, "delta": 0, "reset": False, "halve": True}  # noqa: E731
    F, RT, PC, ON = "multiplierFactors", "pipRetriggers", "pipContributions", "triggeredSourceIds"

    # ---- 2-a 一条龙 C142 ----
    r = "2-a"
    add("一条龙，5 连：不超出，再计 1 次：30×10×2=600", RUN5, "C142", r, "R-2:5连:一星", 600, {RT: [1] * 5, F: [fac("C142", 2)]})
    add("钻石一条龙，5 连：再计还是 1 次：30×10×2.5=750", RUN5, "C142:d", r, "R-2:5连:钻石", 750, {RT: [1] * 5, F: [fac("C142", 5, 2)]})
    add("一条龙，6 连：超出 1，再计 1+2=3 次：21×4×10×2=1680", "1 2 3 4 5 6", "C142 C21", r, "R-2:6连:一星", 1680, {RT: [3] * 6})
    add("钻石一条龙，6 连：再计 3 次：84×10×2.5=2100", "1 2 3 4 5 6", "C142:d C21", r, "R-2:6连:钻石", 2100, {RT: [3] * 6})
    add("一条龙，7 连：再计 1+2×2=5 次：28×6×10×2=3360", "1 2 3 4 5 6 E7b", "C142 C22", r, "R-2:7连", 3360, {RT: [5] * 7})
    add("一条龙，8 连：再计 7 次：36×8×10×2=5760", "1 2 3 4 5 6 E7b E8r", "C142 C21 C22", r, "R-2:8连", 5760, {RT: [7] * 8})
    add("简单顺子把要求降到 4，4 连：不超出：20×10×2=400", "1 2 3 4", "C142 C29", r, "R-2:简单顺子:一星", 400, {RT: [1] * 4, "straightRequiredLength": 4})
    add("简单顺子加 5 连：超出 1，再计 3 次：15×4×10×2=1200", RUN5, "C142 C29", r, "R-2:简单顺子:一星", 1200, {RT: [3] * 5})
    add("钻石一条龙加简单顺子，5 连：60×10×2.5=1500", RUN5, "C142:d C29", r, "R-2:简单顺子:钻石", 1500, {RT: [3] * 5})
    add("两张简单顺子把要求降到 3，5 连：超出 2，再计 5 次：15×6×10×2=1800", RUN5, "C29 C142 C29", r, "R-2:简单顺子:一星", 1800, {RT: [5] * 5, "straightRequiredLength": 3})
    add("钻石简单顺子把要求降到 2、加成 +3，3 连：再计 3 次：6×4×10×4×2=1920", "1 2 3", "C142 C29:d", r, "R-2:简单顺子:一星", 1920, {RT: [3] * 3, "straightRequiredLength": 2})
    add("钻石一条龙加钻石简单顺子，5 连：超出 3，再计 7 次：15×8×10×4×2.5=12000", RUN5, "C29:d C142:d", r, "R-2:简单顺子:钻石", 12000, {RT: [7] * 5})
    add("不在顺子里的骰子不再计：(30+7)×10×2=740", "1 2 3 4 5 E7b", "C142", r, "R-2:5连:一星", 740, {RT: [1, 1, 1, 1, 1, 0]}, cap=6)
    add("顺子里点数重复，只取最左的一颗：(18+15)×(2.5+10)×2=825", "1 2 3 3 4 5", "C142", r, "R-2:5连:一星", 825, {RT: [1, 1, 1, 0, 1, 1]}, cap=6)
    add("没有顺子：不生效：16", "1 2 3 4 6", "C142", r, "R-2:不生效", 16, {ON: [], RT: [0] * 5})
    add("百变模仿一条龙：各再计 1 次、各乘一次：15×3×10×4=1800", RUN5, "C41 C142", r, "R-2:模仿", 1800, {RT: [2] * 5, F: [fac("C142", 2), fac("C142", 2, 1, "ctl_02")]})
    add("倍数减半：×2 变 ×1.5，再计不变：30×10×1.5=450", RUN5, "C142", r, "R-2:减益", 450, {F: [fac("C142", 3, 2)]}, mod="B29")
    add("封奇：1、3、5 不计分，再计次数照记：(4+8)×10×2=240", RUN5, "C142", r, "R-2:减益", 240, {RT: [1] * 5, "retriggerEvents": 2}, mod="B13")
    add("8 连加简单顺子：要求 4，超出 4，再计 9 次：36×10×10×2=7200", "1 2 3 4 5 6 E7b E8r", "C142 C29", r, "R-2:8连", 7200, {RT: [9] * 8}, cap=8)
    add("阶梯骰组提交栏 6 格（4-b），6 连配顺水推舟：84×(10+20)×2=5040", "1 2 3 4 5 6", "C142", (r, "4-b"), "R-2:6连:一星", 5040, {RT: [3] * 6}, grow((0, "C83", 150)), t="C83")

    # ---- 2-b, 2-c, 2-g 红色共鸣 C69 ----
    r = "2-b"
    add("红色共鸣：红组只有 2 颗，不生效：10×2.5=25", "4 4 2", "C69", r, "R-3:C69:2", 25, {ON: [], F: []})
    add("红组 3 颗：各再计 2 次，没有倍数：36×6.5×2=468", R4(3), "C69", r, "R-3:C69:3", 468, {F: [], RT: [2] * 3})
    add("红组 4 颗：没有倍数：48×9.5×3=1368", R4(4), "C69", r, "R-3:C69:4", 1368, {F: []})
    add("红组 5 颗：×2：60×13.5×4.5×2=7290", R4(5), "C69", r, "R-3:C69:5", 7290, {F: [fac("C69", 2)]})
    add("红组 6 颗：×3：72×19.5×6×3=25272", R4(6), "C69", r, "R-3:C69:6", 25272, {F: [fac("C69", 3)]}, cap=6)
    add("红组 7 颗：×4：84×28.5×8×4=76608", R4(7), "C69", r, "R-3:C69:7", 76608, {F: [fac("C69", 4)]}, cap=7)
    add("红组 8 颗：×5：96×41.5×11×5=219120", R4(8), "C69", r, "R-3:C69:8", 219120, {F: [fac("C69", 5)]}, cap=8)
    add("红组 9 颗（场外红人带进 1 颗）：最多按 8 颗算，还是 ×5：219120", R4(8), "C69 C73", (r, "2-f"), "R-3:C69:9", 219120, {F: [fac("C69", 5)], "redCount": 9}, cap=8, p="4", perm=8)
    add("钻石红色共鸣，红组 3 颗：再计 8 次，没有倍数：12×9×6.5×2=1404", R4(3), "C69:d", r, "R-3:C69:钻石", 1404, {F: [], RT: [8] * 3})
    add("钻石红色共鸣，红组 5 颗：倍数和一星一样 ×2：180×13.5×4.5×2=21870", R4(5), "C69:d", r, "R-3:C69:钻石", 21870, {F: [fac("C69", 2)]})
    add("钻石红色共鸣，红组 8 颗：×5：288×41.5×11×5=657360", R4(8), "C69:d", r, "R-3:C69:钻石", 657360, {F: [fac("C69", 5)]}, cap=8)
    add("5 颗红 4 加 1 颗蓝 2：蓝的不再计：62×12×4.5×2=6696", R4(5) + " 2", "C69", r, "R-3:C69:5", 6696, {RT: [2] * 5 + [0]}, cap=6)
    add("封红：红骰不计分，倍数照乘：3×12×4.5×2=324", R4(5) + " 3", "C69", r, "R-3:C69:减益", 324, {PC: [0] * 5 + [3], F: [fac("C69", 2)]}, cap=6, mod="B17")
    r = "2-c"
    add("两张红色共鸣：再计各算各的（2+2），倍数只乘一次：100×13.5×4.5×2=12150", R4(5), "C69 C69", r, "R-3:C69:同名", 12150, {RT: [4] * 5, F: [fac("C69", 2)]})
    add("模仿在左边：倍数记在模仿上，只乘一次：12150", R4(5), "C41 C69", r, "R-3:C69:模仿", 12150, {RT: [4] * 5, F: [fac("C69", 2)]})
    add("一星和钻石各一张：再计 2+8 次，倍数一次：20×11×13.5×4.5×2=26730", R4(5), "C69 C69:d", r, "R-3:C69:同名", 26730, {RT: [10] * 5, F: [fac("C69", 2)]})
    add("缴械禁用左边那张：倍数记在剩下的那张上：7290", R4(5), "C69 C69", r, "R-3:C69:禁用", 7290, {F: [fac("C69", 2, 1, "ctl_02")], RT: [2] * 5}, mod="B25", pick=0)
    r = "2-g"
    add("倍数减半，红组 5 颗：×2 变 ×1.5：60×13.5×4.5×1.5=5467.5", R4(5), "C69", r, "R-3:C69:倍数减半", 5467, {F: [fac("C69", 3, 2)]}, mod="B29")
    add("倍数减半，红组 8 颗：×5 变 ×3：96×41.5×11×3=131472", R4(8), "C69", r, "R-3:C69:倍数减半", 131472, {F: [fac("C69", 3)]}, cap=8, mod="B29")
    add("红组倍率被取消（褪红）：全红也没有，卡牌倍数照乘：60×12×2=1440", R4(5), "C69", r, "R-3:C69:减益", 1440, {"redMult100": 100, F: [fac("C69", 2)]}, mod="B22")
    r = "2-f"
    add("红运当头并成一组：1、4、1、4、4 算 5 颗：14×3×7.5×4.5×2=2835", "1 4 1 4 4", "C25 C69", r, "R-3:C69:5", 2835, {"redCount": 5, F: [fac("C69", 2, 1, "ctl_02")]})
    add("场外红人：4 颗加留池 1 颗红骰是 5 颗：48×9.5×4.5×2=4104", R4(4), "C69 C73", r, "R-3:C69:5", 4104, {"redCount": 5, F: [fac("C69", 2)]}, p="1")
    add("钻石红运当头多算 1 颗：4+1=5 颗：10×3×5.5×4.5×2=1485", "1 4 1 4", "C25:d C69", r, "R-3:C69:5", 1485, {"redCount": 5, "redBonusCount": 1})

    # ---- 2-d 锦上添红 C146 ----
    r = "2-d"
    add("锦上添红：3 颗算 4 颗，没有倍数：12×6.5×3=234", R4(3), "C146", r, "R-3:C146:4", 234, {F: [], "redCount": 4})
    add("4 颗算 5 颗，没有倍数：16×9.5×4.5=684", R4(4), "C146", r, "R-3:C146:5", 684, {F: [], "redCount": 5})
    add("5 颗算 6 颗：×1.3：20×13.5×6×1.3=2106", R4(5), "C146", r, "R-3:C146:6", 2106, {F: [fac("C146", 13, 10)]})
    add("6 颗算 7 颗：24×19.5×8×1.3=4867.2", R4(6), "C146", r, "R-3:C146:7", 4867, {F: [fac("C146", 13, 10)]}, cap=6)
    add("7 颗算 8 颗：28×28.5×11×1.3=11411.4", R4(7), "C146", r, "R-3:C146:8", 11411, {F: [fac("C146", 13, 10)]}, cap=7)
    add("8 颗算 9 颗：红组倍率表到 8 颗为止：32×41.5×11×1.3=18990.4", R4(8), "C146", r, "R-3:C146:9", 18990, {F: [fac("C146", 13, 10)], "redCount": 9}, cap=8)
    add("钻石多算 2 颗：4 颗算 6 颗，倍数还是 ×1.3：16×9.5×6×1.3=1185.6", R4(4), "C146:d", r, "R-3:C146:钻石", 1185, {F: [fac("C146", 13, 10)], "redBonusCount": 2})
    add("钻石：3 颗算 5 颗，没有倍数：12×6.5×4.5=351", R4(3), "C146:d", r, "R-3:C146:钻石", 351, {F: []})
    add("只有 1 颗红骰：算 2 颗，没有倍数：9", "4 2 3", "C146", r, "R-3:C146:2", 9, {F: [], "redCount": 2})
    add("没有红骰：不生效：15×(5+1)=90", "5 5 5", "C146", r, "R-3:C146:不生效", 90, {ON: [], "redCount": 0})
    add("两张锦上添红：只多算 1 颗，倍数只乘一次，记在最左：2106", R4(5), "C146 C146", r, "R-3:C146:同名", 2106, {F: [fac("C146", 13, 10)], "redCount": 6})
    add("模仿锦上添红：倍数记在左边的模仿上：2106", R4(5), "C41 C146", r, "R-3:C146:模仿", 2106, {F: [fac("C146", 13, 10)]})
    add("一星在左、钻石在右：多算 2 颗，倍数记在左边的一星上：1185", R4(4), "C146 C146:d", r, "R-3:C146:同名", 1185, {F: [fac("C146", 13, 10)], "redCount": 6})
    add("缴械禁用左边那张：记在右边那张上：2106", R4(5), "C146 C146", r, "R-3:C146:禁用", 2106, {F: [fac("C146", 13, 10, "ctl_02")]}, mod="B25", pick=0)
    add("倍数减半：×1.3 变 ×1.15：20×13.5×6×1.15=1863", R4(5), "C146", (r, "2-g"), "R-3:C146:倍数减半", 1863, {F: [fac("C146", 23, 20)]}, mod="B29")
    add("红组倍率被取消：卡牌倍数照乘：20×12×1.3=312", R4(5), "C146", r, "R-3:C146:减益", 312, {F: [fac("C146", 13, 10)], "redMult100": 100}, mod="B22")
    add("红色共鸣配锦上添红：4 颗算 5 颗，共鸣 ×2：48×9.5×4.5×2=4104", R4(4), "C69 C146", (r, "2-b", "2-f"), "R-3:合用", 4104, {F: [fac("C69", 2)]})
    add("5 颗算 6 颗：共鸣 ×3、添红 ×1.3：60×13.5×6×3.9=18954", R4(5), "C69 C146", (r, "2-b", "2-f"), "R-3:合用", 18954, {F: [fac("C69", 3), fac("C146", 13, 10, "ctl_02")]})
    add("8 颗算 9 颗：共鸣还是 ×5：96×41.5×11×5×1.3=284856", R4(8), "C69 C146", (r, "2-b", "2-f"), ("R-3:合用", "R-3:C69:9"), 284856, {F: [fac("C69", 5), fac("C146", 13, 10, "ctl_02")]}, cap=8)

    # ---- 2-e 红火 C57 ----
    r = "2-e"
    add("红火：红组 2 颗，加成 +1，不成长：10×2.5×2=50", "4 4 2", "C57", r, "R-4:2", 50, plan=grow())
    add("红组 3 颗：成长 0.8：12×6.5×2×2=312", R4(3), "C57", r, "R-4:3", 312, plan=grow((1, "C57", 80)))
    add("红组 4 颗：成长 1.0：16×9.5×3×2=912", R4(4), "C57", r, "R-4:4", 912, plan=grow((1, "C57", 100)))
    add("红组 5 颗：成长 1.2：20×13.5×4.5×2=2430", R4(5), "C57", r, "R-4:5", 2430, plan=grow((1, "C57", 120)))
    add("红组 6 颗：成长 1.4：24×19.5×6×2=5616", R4(6), "C57", r, "R-4:6", 5616, plan=grow((1, "C57", 140)), cap=6)
    add("红组 7 颗：成长 1.6：28×28.5×8×2=12768", R4(7), "C57", r, "R-4:7", 12768, plan=grow((1, "C57", 160)), cap=7)
    add("红组 8 颗：成长 1.8：32×41.5×11×2=29216", R4(8), "C57", r, "R-4:8", 29216, plan=grow((1, "C57", 180)), cap=8)
    add("红组 9 颗：最多按 8 颗算，成长还是 1.8：29216×1.3=37980.8", R4(8), "C57 C146", (r, "2-f"), "R-4:9", 37980, plan=grow((1, "C57", 180)), cap=8)
    add("钻石红火，红组 5 颗：读数 ×4，成长状态同样 1.2：20×13.5×4.5×5=6075", R4(5), "C57:d", r, "R-4:钻石", 6075, plan=grow((1, "C57", 120)))
    add("钻石红火已成长 0.8：读数 (1+0.8)×4=7.2：12×6.5×2×8.2=1279.2", R4(3), "C57:d:g=80", r, "R-4:钻石", 1279, plan=grow((1, "C57", 80)))
    add("成长减半的首领：已成长 2 读成 1，加成 +2；这次照常成长 1.2：20×13.5×4.5×3=3645", R4(5), "C57:g=200", r, "R-4:减益", 3645, plan=grow((1, "C57", 120)), mod="B35")
    add("留池红骰也算：3+2=5 颗，成长 1.2：12×6.5×4.5×2=702", R4(3), "C57 C73", (r, "2-f"), "R-4:5", 702, plan=grow((1, "C57", 120)), p="4 1")
    add("模仿红火：两份加成，只有真实的那张成长：12×6.5×2×3=468", R4(3), "C41 C57", r, "R-4:模仿", 468, plan=grow((2, "C57", 80)))
    add("两张红火各自成长：468", R4(3), "C57 C57", r, "R-4:同名", 468, plan=grow((1, "C57", 80), (2, "C57", 80)))
    add("被缴械禁用：没有加成，也不成长：12×6.5×2=156", R4(3), "C57", r, "R-4:禁用", 156, plan=grow(), mod="B25", pick=0)
    add("红组倍率被取消：红组颗数还在，照样成长：12×5×2=120", R4(3), "C57", r, "R-4:减益", 120, plan=grow((1, "C57", 80)), mod="B22")

    # ---- 3.1 six cards on one die ----
    a, b, c = "3.1-a", "3.1-b", "3.1-c"
    none = {"controllerBaseAdds": []}
    add("排头兵，单颗：5+10=15：15×2=30", "5", "C108", a, "C108:单颗", 30, dict(none, **{PC: [15]}))
    add("排头兵：第一颗 5+5×2=15：15+4+2=21", "5 4 2", "C108", a, "C108:一星", 21, dict(none, **{PC: [15, 4, 2]}))
    add("钻石排头兵：5+5×8=45：51", "5 4 2", "C108:d", a, "C108:钻石", 51, {PC: [45, 4, 2]})
    add("排头兵，双数颗：15+4=19", "5 4", "C108", a, "C108:双数颗", 19)
    add("第一颗被封印（出头鸟）：连同加分一起没有：4+2=6", "6 4 2", "C108", a, "C108:封印", 6, {PC: [0, 4, 2], ON: ["ctl_01"]}, mod="B05")
    add("基础加分减半：10 变 5：10+6=16", "5 4 2", "C108", b, "C108:减半", 16, mod="B39")
    add("钻石加减半：40 变 20：25+6=31", "5 4 2", "C108:d", b, "C108:减半", 31, mod="B39")
    add("一马当先让第一颗再计 2 次，加分跟着再计：15×3+6=51", "5 4 2", "C108 C64", a, "C108:再计", 51, {RT: [2, 0, 0]})
    add("第一颗是玻璃骰：加分也 ×3：15×3+6=51", "5:glass 4 2", "C108", a, "C108:单颗翻倍", 51)
    add("第一颗六面都是 5，始终如一 ×3 带上加分：51", "5:same 4 2", "C108 C93", a, "C108:单颗翻倍", 51)
    add("两张排头兵各加各的：5+20=25：31", "5 4 2", "C108 C108", c, "C108:多来源", 31, {PC: [25, 4, 2]})
    add("模仿排头兵也各加各的：31", "5 4 2", "C41 C108", c, "C108:多来源", 31)
    add("有效点数：不要奇数把 5 算 6：6+12=18，18+4+2=24", "5 4 2", "C12 C108", a, "C108:有效点数", 24, {PC: [18, 4, 2]})
    add("有效点数：点数翻转后是 2、3、5：2+4=6，6+3+5=14", "5 4 2", "C108", a, "C108:有效点数", 14, {PC: [6, 3, 5]}, mod="B40")
    add("八面骰 8 点：8+16=24：30", "E8b 4 2", "C108", a, "C108:一星", 30)
    add("板凳深度，单颗，留池 2 颗：4+6=10：10×2.5=25", "4", "C70", a, "C70:单颗", 25, dict(none, **{PC: [10]}), p="3 3")
    add("板凳深度：10+5+2=17", "4 5 2", "C70", a, "C70:一星", 17, dict(none, **{PC: [10, 5, 2]}), p="3 3")
    add("钻石板凳深度：4+2×12=28：35", "4 5 2", "C70:d", a, "C70:钻石", 35, p="3 3")
    add("板凳深度，双数颗：10+5=15", "4 5", "C70", a, "C70:双数颗", 15, p="3 3")
    add("第一颗被封印：4+2=6", "6 4 2", "C70", a, "C70:封印", 6, {PC: [0, 4, 2]}, p="3 3", mod="B05")
    add("基础加分减半：6 变 3：7+7=14", "4 5 2", "C70", b, "C70:减半", 14, p="3 3", mod="B39")
    add("基础加分减半：3 变 1（舍去）：5+7=12", "4 5 2", "C70", b, "C70:减半", 12, p="3", mod="B39")
    add("两张板凳深度逐笔减半：1+1=2，不是 3：4+2+7=13", "4 5 2", "C70 C70", (b, c), ("C70:减半", "C70:多来源"), 13, p="3", mod="B39")
    add("首当其冲让第一颗再计 1 次，加分跟着再计：(5+6)×2+6=28", "5 4 2", "C03 C70", a, "C70:再计", 28, {RT: [1, 0, 0]}, p="3 3")
    add("第一颗是玻璃骰：10×3+7=37", "4:glass 5 2", "C70", a, "C70:单颗翻倍", 37, p="3 3")
    add("两张板凳深度：4+12+7=23", "4 5 2", "C70 C70", c, "C70:多来源", 23, p="3 3")
    add("模仿板凳深度：23", "4 5 2", "C41 C70", c, "C70:多来源", 23, p="3 3")
    add("没有留池骰：不生效：11", "4 5 2", "C70", a, "C70:不生效", 11, {ON: []})
    add("稳稳分数，单颗：最后一颗就是第一颗：14×2.5=35", "4", "C50", a, "C50:单颗", 35, dict(none, **{PC: [14]}))
    add("稳稳分数：最后一颗 2+10=12：21", "5 4 2", "C50", a, "C50:一星", 21, dict(none, **{PC: [5, 4, 12]}))
    add("钻石稳稳分数：2+40=42：51", "5 4 2", "C50:d", a, "C50:钻石", 51)
    add("稳稳分数，双数颗：5+14=19", "5 4", "C50", a, "C50:双数颗", 19)
    add("最后一颗被封印（封大）：1+2=3", "1 2 5", "C50", a, "C50:封印", 3, {PC: [1, 2, 0], ON: ["ctl_01"]}, mod="B16")
    add("最后一颗被封印（封奇）：4+2=6", "4 2 5", "C50", a, "C50:封印", 6, mod="B13")
    add("基础加分减半：10 变 5：5+4+7=16", "5 4 2", "C50", b, "C50:减半", 16, mod="B39")
    add("压轴好戏让最后一颗再计 3 次：9+12×4=57", "5 4 2", "C50 C65", a, "C50:再计", 57, {RT: [0, 0, 3]})
    add("最后一颗是玻璃骰：9+12×3=45", "5 4 2:glass", "C50", a, "C50:单颗翻倍", 45)
    add("飘忽不定蓝骰 ×3 带上加分：15+4+12×3=55", "5 4 2", "C45:blue C50", a, "C50:单颗翻倍", 55)
    add("两张稳稳分数：9+22=31", "5 4 2", "C50 C50", c, "C50:多来源", 31)
    add("模仿稳稳分数：31", "5 4 2", "C41 C50", c, "C50:多来源", 31)
    add("隔行封印：第一颗被封，一对 5 全蓝，牌型倍率 3.5 减半：15×1.75=26.25", "5 5", "C50", a, "C50:封印", 26, {PC: [0, 15]}, mod="B38")
    add("越挫越勇，单颗，掷满 3 次：4+10=14：14×2.5=35", "4", "C76", a, "C76:单颗", 35, dict(none, **{PC: [14]}))
    add("越挫越勇：正中间 4+10=14：21", "5 4 2", "C76", a, "C76:一星", 21, dict(none, **{PC: [5, 14, 2]}))
    add("双数颗 4 颗：第 ⌊3/2⌋=1 位，中间靠左：24", "5 4 2 3", "C76", a, "C76:双数颗", 24, {PC: [5, 14, 2, 3]})
    add("2 颗：第 0 位：15+4=19", "5 4", "C76", a, "C76:双数颗", 19, {PC: [15, 4]})
    add("6 颗：第 2 位：(20+10)×7=210", "1 1 3 3 6 6", "C76", a, "C76:双数颗", 210, {PC: [1, 1, 13, 3, 6, 6]}, cap=6)
    add("8 颗：第 3 位：(40+10)×(40+1)=2050", "5 5 5 5 5 5 5 5", "C76", a, "C76:双数颗", 2050, {PC: [5, 5, 5, 15, 5, 5, 5, 5]}, cap=8)
    add("掷了 2 次：+5；剩 1 次投掷 +3：11+5+3=19", "5 4 2", "C76", a, "C76:一星", 19, rr=1)
    add("只掷 1 次：不生效：11+6=17", "5 4 2", "C76", a, "C76:不生效", 17, {ON: []}, rr=2)
    add("钻石越挫越勇：4+2×20=44：51", "5 4 2", "C76:d", a, "C76:钻石", 51)
    add("正中间被封印（封大）：1+2=3", "1 5 2", "C76", a, "C76:封印", 3, {PC: [1, 0, 2]}, mod="B16")
    add("基础加分减半：10 变 5：16", "5 4 2", "C76", b, "C76:减半", 16, mod="B39")
    add("基础加分减半：5 变 2（舍去）：11+2+3=16", "5 4 2", "C76", b, "C76:减半", 16, rr=1, mod="B39")
    add("中流砥柱让正中间再计 2 次：5+14×3+2=49", "5 4 2", "C76 C109", a, "C76:再计", 49, {RT: [0, 2, 0]})
    add("正中间是玻璃骰：5+14×3+2=49", "5 4:glass 2", "C76", a, "C76:单颗翻倍", 49)
    add("两张越挫越勇：11+20=31", "5 4 2", "C76 C76", c, "C76:多来源", 31)
    add("模仿越挫越勇：31", "5 4 2", "C41 C76", c, "C76:多来源", 31)
    add("少投一次的首领：一共 2 掷，+5：16", "5 4 2", "C76", a, "C76:一星", 16, mod="B09")
    add("数字多多，单颗：4+6=10：10×2.5=25", "4", "C06", a, "C06:单颗", 25, dict(none, **{PC: [10]}))
    add("数字多多：两种点数，各自最左的一颗 +6：(11+5+10)×2.5=65", "5 5 4", "C06", a, "C06:一星", 65, dict(none, **{PC: [11, 5, 10]}))
    add("钻石数字多多：(29+5+28)×2.5=155", "5 5 4", "C06:d", a, "C06:钻石", 155)
    add("5 种点数一共 +30：50×10=500", "5 4 2 3 6", "C06", a, "C06:一星", 500)
    add("数字多多，双数颗：11+10=21", "5 4", "C06", a, "C06:双数颗", 21)
    add("封奇：5 点那颗的 +6 一起没有：10×2.5=25", "5 5 4", "C06", a, "C06:封印", 25, {PC: [0, 0, 10]}, mod="B13")
    add("基础加分减半：每颗 6 变 3：(8+5+7)×2.5=50", "5 5 4", "C06", b, "C06:减半", 50, mod="B39")
    add("小小回声再计带上加分：(8×2+2×2+10)×2.5=75", "2 2 4", "C06 C66", a, "C06:再计", 75)
    add("最左的 5 是玻璃骰：(33+5+10)×2.5=120", "5:glass 5 4", "C06", a, "C06:单颗翻倍", 120)
    add("两张数字多多：(17+5+16)×2.5=95", "5 5 4", "C06 C06", c, "C06:多来源", 95)
    add("模仿数字多多：95", "5 5 4", "C41 C06", c, "C06:多来源", 95)
    add("有效点数：不要奇数把 5 算 6，只有 3 种：(12+6+10+8)×2.5=90", "5 6 4 2", "C12 C06", a, "C06:有效点数", 90, {PC: [12, 6, 10, 8]})
    add("对穿肠：一对 5 各 +4：(9+9+4)×2.5=55", "5 5 4", "C27", a, "C27:一星", 55, dict(none, **{PC: [9, 9, 4]}))
    add("钻石对穿肠：各 +16：(21+21+4)×2.5=115", "5 5 4", "C27:d", a, "C27:钻石", 115)
    add("三颗 5：只有最左两颗加：(9+9+5+4)×5=135", "5 5 5 4", "C27", a, "C27:双数颗", 135, {PC: [9, 9, 5, 4]})
    add("两对：四颗都加：34×4=136", "5 5 2 2 4", "C27", a, "C27:一星", 136)
    add("四颗 2：还是最左两颗：(6+6+2+2+4)×8=160", "2 2 2 2 4", "C27", a, "C27:一星", 160)
    add("对穿肠，只交一对：18×(2.5+1)=63", "5 5", "C27", a, "C27:双数颗", 63)
    add("单颗：没有对子，不生效：4×2.5=10", "4", "C27", a, ("C27:单颗", "C27:不生效"), 10, {ON: []})
    add("封奇：5 点那对一起没有：(6+6+4)×4=64", "5 5 2 2 4", "C27", a, "C27:封印", 64, mod="B13")
    add("只封最左的 5（出头鸟）：另一颗照样 +4，不往后补：(9+4)×2.5=32.5", "5 5 4", "C27", a, "C27:封印", 32, {PC: [0, 9, 4]}, mod="B05")
    add("封最左的 5，还有第三颗 5：加分不会让给它：(9+5)×(5+1)=84", "5 5 5", "C27", a, "C27:封印", 84, {PC: [0, 9, 5]}, mod="B05")
    add("基础加分减半：每颗 4 变 2：18×2.5=45", "5 5 4", "C27", b, "C27:减半", 45, mod="B39")
    add("好事成双让一对各再计 2 次：(9×6+4)×2.5=145", "5 5 4", "C27 C143", a, "C27:再计", 145)
    add("一颗玻璃骰：(27+9+4)×2.5=100", "5:glass 5 4", "C27", a, "C27:单颗翻倍", 100)
    add("两张对穿肠：(13+13+4)×2.5=75", "5 5 4", "C27 C27", c, "C27:多来源", 75)
    add("模仿对穿肠：75", "5 5 4", "C41 C27", c, "C27:多来源", 75)
    add("表里如一把对面点数也算进每颗：(5+2+10)+7+7=31", "5 4 2", "C108 C94", a, "C108:单颗翻倍", 31)

    # ---- 3.2 six cards that retrigger ----
    r = "3.2-a"
    add("千年老二：两颗 5 各再计 1 次，加成 +3：(20+4)×2.5×4=240", "5 5 4", "C49", r, "C49:目标", 240, {RT: [1, 1, 0]})
    add("千年老二：一颗 5：16×2.5=40", "5 4 2", "C49", r, "C49:目标", 40, {RT: [1, 0, 0]})
    add("钻石千年老二：再计 4 次，加成 +6：31×7=217", "5 4 2", "C49:d", r, "C49:钻石", 217, {RT: [4, 0, 0]})
    add("两张千年老二各算各的：(15+6)×4=84", "5 4 2", "C49 C49", r, "C49:多来源", 84, {RT: [2, 0, 0]})
    add("没有 5：没有再计，×0.5：12×0.5=6", "6 4 2", "C49", r, "C49:不生效", 6, {RT: [0] * 3})
    add("有效点数：翻转后 2 变 5：(10+3+4)×2.5=42.5", "2 4 3", "C49", r, "C49:目标", 42, {RT: [1, 0, 0]}, mod="B40")
    add("不要奇数把 5 算 6：没有 5 了：12×0.5=6", "5 4 2", "C12 C49", r, "C49:不生效", 6, {RT: [0] * 3})
    add("封奇：5 不计分，加成照有：6×2.5=15", "5 4 2", "C49", r, "C49:封印", 15, {RT: [1, 0, 0], "retriggerEvents": 0}, mod="B13")
    add("开门红：第一次提交，第一颗再计：(10+6)×8=128，成长 0.5", "5 4 2", "C153", r, "C153:目标", 128, {RT: [1, 0, 0]}, grow((1, "C153", 50)))
    add("钻石开门红：再计 4 次，加成 +28：31×29=899", "5 4 2", "C153:d", r, "C153:钻石", 899, {RT: [4, 0, 0]}, grow((1, "C153", 50)))
    add("两张开门红：21×15=315，各成长 0.5", "5 4 2", "C153 C153", r, "C153:多来源", 315, {RT: [2, 0, 0]}, grow((1, "C153", 50), (2, "C153", 50)))
    add("模仿开门红：315，只有真实的那张成长", "5 4 2", "C41 C153", r, "C153:多来源", 315, None, grow((2, "C153", 50)))
    add("第二次提交：不生效，没有再计：11", "5 4 2", "C153", r, "C153:不生效", 11, {RT: [0] * 3, ON: []}, grow(), ordinal=1)
    add("第一颗被封印：加成照有：6×8=48", "6 4 2", "C153", r, "C153:封印", 48, {RT: [1, 0, 0]}, grow((1, "C153", 50)), mod="B05")
    add("纹理大师：5、6 比旁边高，最左最右只比一边：(10+4+12)×3.5=91", "5 4 6", "C91", r, "C91:目标", 91, {RT: [1, 0, 1]})
    add("纹理大师：中间的 6 高：(2+12+4)×3.5=63", "2 6 4", "C91", r, "C91:目标", 63, {RT: [0, 1, 0]})
    add("钻石纹理大师：再计 4 次，加成 +10：36×11=396", "2 6 4", "C91:d", r, "C91:钻石", 396, {RT: [0, 4, 0]})
    add("4 颗：4 和 6 高：(8+2+12+5)×3.5=94.5", "4 2 6 5", "C91", r, "C91:目标", 94, {RT: [1, 0, 1, 0]})
    add("八面骰的 8 点：(2+16+4)×3.5=77", "2 E8b 4", "C91", r, "C91:目标", 77)
    add("两张纹理大师：(2+18+4)×6=144", "2 6 4", "C91 C91", r, "C91:多来源", 144)
    add("一路升高，不是锯齿：不生效，最右的 6 也不再计：12", "2 4 6", "C91", r, "C91:不生效", 12, {RT: [0] * 3, ON: []})
    add("最高的 6 被封印：(2+4)×3.5=21", "2 6 4", "C91", r, "C91:封印", 21, {RT: [0, 1, 0]}, mod="B05")
    add("小头大用：最小是 1，它再计：(2+5+3)×3.5=35", "1 5 3", "C19", r, "C19:目标", 35, {RT: [1, 0, 0]})
    add("钻石小头大用：再计 4 次，加成 +10：13×11=143", "1 5 3", "C19:d", r, "C19:钻石", 143, {RT: [4, 0, 0]})
    add("三颗 1：从左数最多 2 颗：(2+2+1+5)×5×2×3.5=350", "1 1 1 5", "C19", r, "C19:最多两颗", 350, {RT: [1, 1, 0, 0]})
    add("最小是 2：加成 +1.5：(4+5+4)×2.5=32.5", "2 5 4", "C19", r, "C19:目标", 32, {RT: [1, 0, 0]})
    add("最小是 3：不生效：12", "3 5 4", "C19", r, "C19:不生效", 12, {RT: [0] * 3, ON: []})
    add("钻石，两颗 2：各再计 4 次，加成 +6：24×2.5×7=420", "2 2 4", "C19:d", r, "C19:钻石", 420, {RT: [4, 4, 0]})
    add("最小的 1 被封印：加成照有：6×3.5=21", "1 4 2", "C19", r, "C19:封印", 21, {RT: [1, 0, 0]}, mod="B13")
    add("两张小头大用：(3+8)×6=66", "1 5 3", "C19 C19", r, "C19:多来源", 66)
    add("有效点数：不要奇数后是 2、6、4，最小是 2：(4+6+4)×2.5=35", "1 5 4", "C12 C19", r, "C19:目标", 35, {RT: [1, 0, 0]})
    add("留池有 1 点：全场最小点数只看提交的骰子，还是 2：32.5", "2 5 4", "C19", r, "C19:目标", 32, {RT: [1, 0, 0]}, p="1")
    add("泾渭分明：最右的红 4、最左的蓝 5 各再计：(1+8+10+3)×6=132", "1 4 5 3", "C105", r, "C105:目标", 132, {RT: [0, 1, 1, 0]})
    add("泾渭分明，两颗：18×6=108", "4 5", "C105", r, "C105:目标", 108, {RT: [1, 1]})
    add("钻石泾渭分明：再计 4 次，加成 +20：47×21=987", "4 5 2", "C105:d", r, "C105:钻石", 987, {RT: [4, 4, 0]})
    add("蓝在左：不生效：11", "5 4 2", "C105", r, "C105:不生效", 11, {RT: [0] * 3, ON: []})
    add("交界的蓝 5 被封印：(8+2)×6=60", "4 5 2", "C105", r, "C105:封印", 60, {RT: [1, 1, 0]}, mod="B05")
    add("两张泾渭分明：27×11=297", "4 5", "C105 C105", r, "C105:多来源", 297)
    add("见好就收，剩 1 次投掷：最后一颗再计：(5+4+4+3)×2=32，成长 0.1", "5 4 2", "C148", r, "C148:目标", 32, {RT: [0, 0, 1]}, grow((1, "C148", 10)), rr=1)
    add("剩 2 次投掷：再计还是 1 次：(13+6)×3=57，成长 0.2", "5 4 2", "C148", r, "C148:目标", 57, {RT: [0, 0, 1]}, grow((1, "C148", 20)), rr=2)
    add("钻石见好就收：再计 4 次，加成 +4：(19+3)×5=110", "5 4 2", "C148:d", r, "C148:钻石", 110, {RT: [0, 0, 4]}, rr=1)
    add("投掷用完：不生效：11", "5 4 2", "C148", r, "C148:不生效", 11, {RT: [0] * 3, ON: []}, grow())
    add("最后一颗被封印：(6+3)×2=18", "4 2 5", "C148", r, "C148:封印", 18, {RT: [0, 0, 1]}, rr=1, mod="B13")
    add("两张见好就收：(5+4+6+3)×3=54", "5 4 2", "C148 C148", r, "C148:多来源", 54, rr=1)
    add("见好就收带上稳稳分数：(9+12×2+3)×2=72", "5 4 2", "C148 C50", (r, "3.1-a"), "C50:再计", 72, rr=1)
    add("新的再计也算回音壁的次数：(16+25)×2.5=102.5", "5 4 2", "C49 C160", r, "C49:目标", 102, {"retriggerEvents": 1})
    add("新的再计也算回旋镖的次数：16×2.5×1.12=44.8", "5 4 2", "C49 C158", r, "C49:目标", 44, {"repeatedScores": 1})

    # ---- 3.3-a 背水一战 C102 ----
    r = "3.3-a"
    add("最后一次提交：背水一战 +9，开门红也生效 +7、第一颗再计：16×17=272", "5 4 2", "C102 C153", r, "R-7:开门红", 272, {RT: [1, 0, 0]}, grow((1, "C102", 50), (2, "C153", 50)), ordinal=2)
    add("开门红在左边也一样：272", "5 4 2", "C153 C102", r, "R-7:开门红", 272, None, grow((1, "C153", 50), (2, "C102", 50)), ordinal=2)
    add("只有背水一战：11×10=110", "5 4 2", "C102", r, "R-7:单独", 110, None, grow((1, "C102", 50)), ordinal=2)
    add("还剩 2 次提交：两张都不生效：11", "5 4 2", "C102 C153", r, "R-7:不生效", 11, {ON: []}, grow(), ordinal=1)
    add("没有背水一战，最后一次提交：开门红不生效：11", "5 4 2", "C153", r, "R-7:不生效", 11, {ON: []}, ordinal=2)
    add("骰子复制也生效：9×10=90，第一颗复制给第二颗", "5 4", "C102 C07", r, "R-7:骰子复制", 90, {ON: ["ctl_01", "ctl_02"]}, {"copyFirstToSecond": True, "copyFirstToIndices": [1]}, ordinal=2)
    add("没有背水一战，最后一次提交：骰子复制不生效：9", "5 4", "C07", r, "R-7:骰子复制", 9, {ON: []}, {"copyFirstToSecond": False, "copyFirstToIndices": []}, ordinal=2)
    add("钻石骰子复制：第一颗复制给另外两颗：11×10=110", "5 4 2", "C102 C07:d", r, "R-7:骰子复制", 110, None, {"copyFirstToIndices": [1, 2]}, ordinal=2)
    add("首领“第一次提交减半”：不看背水一战，不减：272", "5 4 2", "C102 C153", r, "R-7:FirstHalf", 272, {"globalFactors": []}, ordinal=2, mod="B26")
    add("首领“第二次提交起减半”：照样减：272÷2=136", "5 4 2", "C102 C153", r, "R-7:LaterHalf", 136, {"globalFactors": [fac("B30", 1, 2, "BOSS")]}, ordinal=2, mod="B30")
    add("只交得了一次的关：第一次就是最后一次，只算一遍：272", "5 4 2", "C102 C153", r, "R-7:只有一次", 272, {RT: [1, 0, 0]}, grow((1, "C102", 50), (2, "C153", 50)), mod="B33")
    add("按提交次数算的卡照旧：前面交过 2 次，+6：11×16=176", "5 4 2", "C102 C150", r, "R-7:别的卡", 176, ordinal=2)
    add("谢幕照旧只算一遍：22×10=220", "5 4 2", "C102 C68", r, "R-7:别的卡", 220, {RT: [1, 1, 1]}, ordinal=2)
    add("模仿背水一战：两份 +9，开门红还是一遍：16×26=416", "5 4 2", "C41 C102 C153", r, "R-7:开门红", 416, {RT: [1, 0, 0]}, ordinal=2)
    add("钻石背水一战：+36：16×44=704", "5 4 2", "C102:d C153", r, "R-7:开门红", 704, ordinal=2)
    add("背水一战被缴械禁用：开门红不生效：11", "5 4 2", "C102 C153", r, "R-7:禁用", 11, {ON: []}, ordinal=2, mod="B25", pick=0)

    # ---- 3.3-b 红蓝相间 C104 ----
    r = "3.3-b"
    add("红蓝相间单独：10×8=80", "4 5 1", "C104", r, "R-8:单独", 80)
    add("红蓝相间生效：2 红 1 蓝也算一样多，红蓝相当生效：10×(1+1.5+1)×(1+7+5)=455", "4 5 1", "C104 C18", r, "R-8:带动", 455, {"colorHandMult100": 250}, grow((2, "C18", 50)))
    add("红蓝相当在左边也一样：455", "4 5 1", "C18 C104", r, "R-8:带动", 455, None, grow((1, "C18", 50)))
    add("没有红蓝相间：2 红 1 蓝，红蓝相当不生效：10", "4 5 1", "C18", r, "R-8:不生效", 10, {ON: []}, grow())
    add("4 颗本来就一样多：只算一遍：13×3.5×13=591.5", "4 5 1 3", "C104 C18", r, "R-8:带动", 591)
    add("没有交替：两张都不生效：10", "4 1 5", "C104 C18", r, "R-8:不生效", 10, {ON: []})
    add("只有 2 颗：红蓝相间不生效，红蓝相当按原来的判定生效：9×3.5×6=189", "4 5", "C104 C18", r, "R-8:不生效", 189, {ON: ["ctl_02"]})
    add("钻石红蓝相间：+28：10×3.5×(1+28+5)=1190", "4 5 1", "C104:d C18", r, "R-8:带动", 1190)
    add("模仿红蓝相间：两份 +7：10×3.5×(1+14+5)=700", "4 5 1", "C41 C104 C18", r, "R-8:带动", 700)
    add("红蓝相间被缴械禁用：红蓝相当不生效：10", "4 5 1", "C104 C18", r, "R-8:禁用", 10, {ON: []}, mod="B25", pick=0)

    # ---- 3.3-c 收藏家 C63 ----
    r = "3.3-c"
    add("收藏家：提交 3 颗加留池 2 颗是 5 颗：11×3.5=38.5", "5 4 2", "C63", r, "C63:全部骰子", 38, p="3 3")
    add("临时骰也算：提交 3（1 颗临时）加留池 1 是 4 颗：11×3=33", "5 4 2:temp", "C63", r, "C63:临时骰", 33, p="3")
    add("留池里的临时骰也算：10 颗在场、永久骰 7 颗，取 10：16×6=96", "1 2 3 4 6", "C63", r, "C63:临时骰", 96, p="3 3 3 3 3", perm=7)
    add("永久骰更多（有骰子不在场）：取 7：11×4.5=49.5", "5 4 2", "C63", r, "C63:永久骰", 49, perm=7)
    add("钻石收藏家：每颗 +2：11×11=121", "5 4 2", "C63:d", r, "C63:钻石", 121, p="3 3")
    add("两张收藏家各算各的：11×6=66", "5 4 2", "C63 C63", r, "C63:全部骰子", 66, p="3 3")

    # ---- 3.4 and 3.5 in the scorer ----
    add("客串明星，明星点数 5：再计 1 次、加成 +1：16×2=32", "5 4 2", "C137:s=5", "3.4-c", "C137:生效", 32, {RT: [1, 0, 0]})
    add("两颗 5：各再计，加成 +2：24×2.5×3=180", "5 5 4", "C137:s=5", "3.4-c", "C137:生效", 180)
    add("没有明星点数：不生效：11", "5 4 2", "C137:s=3", "3.4-c", "C137:不生效", 11, {ON: []})
    add("模仿客串明星：共用它的点数：(15+6)×3=63", "5 4 2", "C41 C137:s=5", "3.4-c", "C137:模仿", 63, {RT: [2, 0, 0]})
    add("两张客串明星点数不同，各看各的：(10+4+4)×3=54", "5 4 2", "C137:s=5 C137:s=2", "3.4-c", "C137:各抽各的", 54, {RT: [1, 0, 1]})
    add("钻石客串明星：再计 4 次、加成 +4：31×5=155", "5 4 2", "C137:d:s=5", "3.4-c", "C137:生效", 155)
    add("八面骰，明星点数 7：20×2=40", "E7b 4 2", "C137:s=7", "3.4-c", "C137:生效", 40)
    add("囤积居奇：持有 1 件、本关用掉 2 件，按 3 件算：11+75=86", "5 4 2", "C135", "3.5-a", "C135:生效", 86, inv=3)
    add("持有件数可以超过道具栏格数：6 件：11+150=161", "5 4 2", "C135", "3.5-a", "C135:超过格数", 161, inv=6)
    add("一件都没有：不生效：11", "5 4 2", "C135", "3.5-a", "C135:不生效", 11, {ON: []}, inv=0)
    add("基础加分减半：150 变 75：86", "5 4 2", "C135", "3.5-a", "C135:生效", 86, inv=6, mod="B39")
    add("钻石囤积居奇，2 件，已成长 5：每件 100+20：11+240=251", "5 4 2", "C135:d:g=5", "3.5-a", "C135:生效", 251, inv=2)

    # ---- 3.6 稳稳乘数 C46 ----
    a, b, c, d = "3.6-a", "3.6-b", "3.6-c", "3.6-d"
    add("稳稳乘数右边是成双成对：这次成长翻倍 0.5→1：14×5.5×3=231", "5 5 4", "C46 C84", a, "R-9:翻倍", 231, None, grow((2, "C84", 100)))
    add("成双成对在左边：不翻倍", "5 5 4", "C84 C46", a, ("R-9:左边不算", "R-9:最右没有卡"), 231, None, grow((1, "C84", 50)))
    add("最右边没有卡：没有成长：14×2.5×3=105", "5 5 4", "C46", a, "R-9:最右没有卡", 105, None, grow())
    add("相邻两张稳稳乘数：成双成对只翻倍一次：14×5.5×5=385", "5 5 4", "C46 C46 C84", b, "R-9:相邻两张", 385, None, grow((3, "C84", 100)))
    add("只翻紧挨着的那张，再右边的不翻：(14+12)×5.5×3=429", "5 5 4", "C46 C84 C55", a, "R-9:翻倍", 429, None, grow((2, "C84", 100), (3, "C55", 3)))
    add("两张稳稳乘数各翻各的：(14+12)×5.5×5=715", "5 5 4", "C46 C84 C46 C55", a, "R-9:翻倍", 715, None, grow((2, "C84", 100), (4, "C55", 6)))
    add("按基础分成长的卡：3→6：26×2.5×3=195", "5 5 4", "C46 C55", a, "R-9:翻倍", 195, None, grow((2, "C55", 6)))
    add("稳稳乘数被缴械禁用：不翻倍：14×5.5=77", "5 5 4", "C46 C84", a, "R-9:被禁用", 77, None, grow((2, "C84", 50)), mod="B25", pick=0)
    add("右边那张被禁用：它不成长，也不跳到再右边一张：26×2.5×3=195", "5 5 4", "C46 C84 C55", a, "R-9:被禁用", 195, None, grow((3, "C55", 3)), mod="B25", pick=1)
    add("减半不翻倍：上一手是两对，连庄减半", "5 5 4", "C46 C54:g=50", a, "R-9:减半不翻倍", None, None, {"growthChanges": [halved(2, "C54")]}, ordinal=1, prev="two_pair")
    add("连庄成长时翻倍：0.1→0.2", "5 5 4", "C46 C54:g=50", a, "R-9:翻倍", None, None, grow((2, "C54", 20)), ordinal=1, prev="pair")
    add("右边的卡这次没有成长：(5+5+14)×2.5×3=180", "5 5 4", "C46 C50", a, "R-9:翻倍", 180, None, grow())
    add("钻石稳稳乘数：加成 +8，翻倍还是 ×2：14×5.5×9=693", "5 5 4", "C46:d C84", a, "R-9:钻石", 693, None, grow((2, "C84", 100)))
    add("右边是钻石卡：成长状态同样翻倍，读数 ×4：14×14.5×3=609", "5 5 4", "C46 C84:d", a, "R-9:钻石", 609, None, grow((2, "C84", 100)))
    add("模仿稳稳乘数不是真实的卡：只有一份翻倍：385", "5 5 4", "C41 C46 C84", a, "R-9:模仿", 385, None, grow((3, "C84", 100)))
    add("右边是百变模仿：它不成长，再右边的不翻：14×8.5×3=357", "5 5 4", "C46 C41 C84", a, "R-9:模仿", 357, None, grow((3, "C84", 50)))
    add("本局特性的成长不翻倍：(15+12)×30×3=2430", RUN5, "C46 C55", b, "R-9:特性", 2430, None, grow((0, "C83", 150), (2, "C55", 6)), t="C83")
    add("成长减半的首领只减读数，这次成长照样翻倍：231", "5 5 4", "C46 C84", c, "R-9:翻倍", 231, None, grow((2, "C84", 100)), mod="B35")
    add("见好就收剩 2 次投掷：0.2→0.4：(5+4+4+6)×5=95", "5 4 2", "C46 C148", c, "R-9:翻倍", 95, None, grow((2, "C148", 40)), rr=2)
    add("红火：0.8→1.6：12×6.5×2×4=624", R4(3), "C46 C57", (c, "2-e"), "R-9:翻倍", 624, None, grow((2, "C57", 160)))
    add("开门红：0.5→1：16×10=160", "5 4 2", "C46 C153", c, "R-9:翻倍", 160, None, grow((2, "C153", 100)))
    add("背水一战：0.5→1：11×12=132", "5 4 2", "C46 C102", c, "R-9:翻倍", 132, None, grow((2, "C102", 100)), ordinal=2)
    add("水涨船高在稳稳乘数右边：先数 2 张卡成长 +0.5，再翻倍成 +1：26×5.5×4=572", "5 5 4", "C46 C161 C84 C55", d, "R-9:和水涨船高的先后", 572, None, grow((2, "C161", 100), (3, "C84", 50), (4, "C55", 3)))
    add("翻倍的卡在水涨船高眼里还是一张：+0.25：14×5.5×4=308", "5 5 4", "C161 C46 C84", d, "R-9:和水涨船高的先后", 308, None, grow((1, "C161", 25), (3, "C84", 100)))
    add("两张水涨船高：紧挨着的翻倍，另一张不翻：14×5.5×5=385", "5 5 4", "C46 C161 C161 C84", d, "R-9:和水涨船高的先后", 385, None, grow((2, "C161", 50), (3, "C161", 25), (4, "C84", 50)))

    # ---- 3.7-a 水涨船高 C161 at a submission ----
    r = "3.7-a"
    add("两张别的卡成长：+0.5：26×5.5×2=286", "5 5 4", "C161 C84 C55", r, "3.7-a:几张", 286, None, grow((1, "C161", 50), (2, "C84", 50), (3, "C55", 3)))
    add("钻石水涨船高：读数 ×4，成长状态一样：14×5.5×5=385", "5 5 4", "C161:d C84", r, "3.7-a:钻石", 385, None, grow((1, "C161", 25), (2, "C84", 50)))
    add("两张水涨船高：互相不算：14×5.5×3=231", "5 5 4", "C161 C161 C84", r, "3.7-a:另一张不算", 231, None, grow((1, "C161", 25), (2, "C161", 25), (3, "C84", 50)))
    add("没有别的卡成长：不涨：14×2.5×2=70", "5 5 4", "C161", r, "3.7-a:不涨", 70, None, grow())
    add("减半不算成长：不涨", "5 5 4", "C161 C54:g=50", r, "3.7-a:不涨", None, None, {"growthChanges": [halved(2, "C54")]}, ordinal=1, prev="two_pair")
    add("模仿水涨船高：两份加成，只有真实的那张成长：231", "5 5 4", "C41 C161 C84", r, "3.7-a:模仿", 231, None, grow((2, "C161", 25), (3, "C84", 50)))
    add("水涨船高被禁用：不涨：14×5.5=77", "5 5 4", "C161 C84", r, "3.7-a:禁用", 77, None, grow((2, "C84", 50)), mod="B25", pick=0)
    add("别的卡被禁用，没有成长：不涨：70", "5 5 4", "C161 C84", r, "3.7-a:禁用", 70, None, grow(), mod="B25", pick=1)
    add("本局特性的成长不算：15×30×2=900", RUN5, "C161", r, "3.7-a:特性", 900, None, grow((0, "C83", 150)), t="C83")

    # ---- 4-b the capacity inside a submission ----
    r = "4-b"
    add("阶梯骰组交 3 颗，空 3 格：有也不交 +45：11+45=56", "5 4 2", "C48", r, "4-b:计分", 56, None, None, t="C83")
    add("标准骰组交 3 颗，空 2 格：+30：41", "5 4 2", "C48", r, "4-b:计分", 41)
    add("阶梯骰组遇到窄门：6−1=5 格，空 2 格：41", "5 4 2", "C48", r, "4-b:计分", 41, t="C83", mod="B10")

    # ---- v111 §6.1: hands in the short form. C126 changes pool dice, so it does not need the faces of the submitted dice ----
    r = "v111 6.1"
    change = lambda k, card, die_id, face, kind, amount: {"sourceId": card, "emitterId": f"ctl_{k:02d}", "stateOwnerId": f"ctl_{k:02d}", "dieId": die_id, "faceId": face, "kind": kind, "amount": amount, "text": ""}  # noqa: E731
    add("简写骰，养精蓄锐：三颗留池骰朝上的面照样各 +2，上限在执行时才夹：7+2=9", "E7b:short 2r:short", "C126", r, ("简写骰:养精蓄锐", "简写骰:养精蓄锐:一星"), 9, {ON: ["ctl_01"]},
        {"faceChanges": [change(1, "C126", "D003", "F05", "pipDelta", 2), change(1, "C126", "D004", "E08", "pipDelta", 2), change(1, "C126", "D005", "F04", "pipDelta", 2)]}, p="5 E8b 4")
    add("简写骰，八张改面卡都生效：只列钻石养精蓄锐的两条，六面到 6、八面到 8：(3+3+2×10)×(2.5+1)=91", "3b:short 3b:short", "C117 C118 C119 C122 C123 C124 C126:d C127", r,
        ("简写骰:养精蓄锐", "简写骰:养精蓄锐:钻石", "简写骰:另外七张"), 91, {ON: [f"ctl_{k:02d}" for k in range(1, 9)]},
        {"faceChanges": [change(7, "C126", "D003", "F02", "pipSet", 6), change(7, "C126", "D004", "E04", "pipSet", 8)]}, p="2 E4r")
    require(not mismatches, "hand-computed values disagree with the reference:\n  " + "\n  ".join(mismatches))
    for i in range(RANDOM_CASES):
        case = random_case(cfg, RANDOM_SEED, i, f"R{i + 1:03d}", "random")
        cases.append({"id": case.pop("id"), "description": "随机样例", **case})
    return cases


# ---- the rule functions (GoldenFunctionsV12.json) ------------------------------------------------------------------------

def starting_set(cfg, set_id):
    return next(s for s in cfg["startingSets"] if s["id"] == set_id)


def submit_capacity(cfg, inp):
    """4-b, 4-c: 5 + the set + the cards + the boss, kept in 1..8, then the expanders, at most 8. traitDisabled changes nothing."""
    delta = starting_set(cfg, inp["setId"])["submitCapacityDelta"]
    with_set = dict(cfg, initialSubmitCapacity=cfg["initialSubmitCapacity"] + delta)
    out = base.hand_capacity(with_set, inp["controllers"], inp["bindings"], inp["stageDisabledIds"], inp["handDisabledIds"], inp["modifierId"], inp["expanders"], False)
    return {"setDelta": delta, "beforeItems": out["beforeItems"], "capacity": out["capacity"]}


def star_candidates(cfg, inp):
    """3.4: count the printed pips of all dice, the pips printed most often are the candidates; every real C137 draws its own."""
    printed = Counter(p for d in inp["dice"] for p in d["facePips"])
    candidates = sorted(p for p in printed if printed[p] == max(printed.values()))
    stars = OrderedDict()
    for h in inp["holders"]:
        require(0 <= h["ticket"] < len(candidates), "ticket outside the candidates")
        stars[h["instanceId"]] = candidates[h["ticket"]]
    for m in inp["mimics"]:
        stars[m["instanceId"]] = stars[m["targetId"]]
    return {"counts": [{"pip": p, "faces": printed[p]} for p in sorted(printed)], "candidates": candidates, "draws": len(inp["holders"]),
            "starPips": [{"instanceId": k, "starPip": v} for k, v in stars.items()]}


def held_items(cfg, inp):
    """3.5: what is in the bar + what left the bar this stage because it was used."""
    uses = {i["id"]: i["initialUses"] for i in cfg["consumables"]}
    bar, used_up, steps = [{"itemId": i, "usesLeft": uses[i]} for i in inp["items"]], 0, []
    require(len(bar) <= inp["slots"] <= cfg["maxConsumableSlots"], "item slots")
    for e in inp["events"]:
        if e["type"] == "gain":
            require(len(bar) < inp["slots"], "the bar is full")
            bar.append({"itemId": e["itemId"], "usesLeft": uses[e["itemId"]]})
        elif e["type"] == "use":
            bar[e["index"]]["usesLeft"] -= 1
            if bar[e["index"]]["usesLeft"] == 0:
                del bar[e["index"]]
                used_up += 1
        elif e["type"] == "sell":
            del bar[e["index"]]
        elif e["type"] == "nextStage":
            used_up = 0
        else:
            require(e["type"] == "reload", f"event {e['type']}")
        steps.append({"bar": [dict(x) for x in bar], "itemsUsedUp": used_up, "held": len(bar) + used_up})
    return {"steps": steps}


def companion_growth(cfg, inp):
    """3.7-b to 3.7-e: growth outside the submission plan, and what each real C161 gains from it. The growth of the other cards
    follows the older texts (v111 5, v113 6.2, v115 5, v116 2.6-b)."""
    prices = {c["id"]: c["buyPrice"] for c in cfg["controllers"]}
    par = lambda card: card_params(cfg, card)  # noqa: E731  (growth events are the same for a diamond)
    row, steps = [dict(c) for c in inp["controllers"]], []
    shop = {"C51": False, "C100": False}
    for e in inp["events"]:
        off, kind, grown = set(e.get("disabledIds", ())), e["type"], []

        def grow(card, delta, others=None):
            for c in row:
                if c["definitionId"] == card and c["instanceId"] not in off and delta > 0:
                    grown.append((c, delta))

        counted = True
        if kind == "stageClear":
            grow("C58", par("C58")["growthEvent"])
            grow("C59", par("C59")["growthEvent"] * e["submissionsLeft"])
            if e["recordBroken"]: grow("C125", par("C125")["growthEvent"])
            if e["stageKind"] == "boss": grow("C129", par("C129")["growthEvent"])
            if e["stageKind"] == "pressure": grow("C132", par("C132")["growthEvent"])
            if e["cardsChangedFaces"]: grow("C60", par("C60")["cardChangeEvent"])
        elif kind == "submissionSettled":
            if e["cardsChangedFaces"]: grow("C60", par("C60")["cardChangeEvent"])
            grow("C61", par("C61")["growthEvent"] * e["levelsGained"])
        elif kind == "sellCard":
            sold = next(c for c in row if c["instanceId"] == e["instanceId"])
            row.remove(sold)
            price = prices[sold["definitionId"]] * (3 if sold["star"] == 2 else 1)
            for card, delta in (("C51", par("C51")["growthEvent"]), ("C100", par("C100")["growthEvent"] * price)):
                if not shop[card] and any(c["definitionId"] == card for c in row):
                    shop[card] = True
                    grow(card, delta)
        elif kind == "newShop":
            shop = {"C51": False, "C100": False}
        elif kind == "useItem":
            grow("C134", par("C134")["growthEvent"])
            grow("C135", par("C135")["growthEvent"])
        elif kind == "faceUpgrade":
            grow("C60", par("C60")["growthEvent"])
        elif kind == "handUpgrade":
            grow("C61", par("C61")["growthEvent"] * e["levelsGained"])
        elif kind == "roll":                                                  # 3.7-c
            counted = False
            grow("C62", par("C62")["growthEvent"])
        elif kind == "buyCard":                                               # 3.7-c: the catch-up is not growth
            row.append(dict(e["card"]))
        else:
            require(kind in ("altarSacrifice", "countdown"), f"event {kind}")   # P-09; 3.7-c
        companions = [c for c in row if c["definitionId"] == "C161" and c["instanceId"] not in off]
        gain = par("C161")["growthEvent"] * len(grown) if counted else 0
        for c, delta in grown + [(c, gain) for c in companions]:
            c["growth"] += delta
        at = {c["instanceId"]: i for i, c in enumerate(row)}
        show = lambda pairs: [{"instanceId": c["instanceId"], "delta": d, "growthAfter": c["growth"]} for c, d in sorted(pairs, key=lambda x: at[x[0]["instanceId"]]) if d]  # noqa: E731
        steps.append({"grown": show(grown), "companions": show([(c, gain) for c in companions])})
    return {"steps": steps}


def focus_pool(cfg, inp):
    """Section 5: which cards one offer slot can draw, with their weights, sorted by id as the draw walks them."""
    s, unique, held = starting_set(cfg, inp["setId"]), set(cfg["shop"]["uniqueControllerIds"]), set(inp["heldIds"])
    out = set(inp["earlierIds"]) | set(inp["reservedIds"]) | {c for c in held if c in unique} | {s["traitControllerId"]} | set(cfg["removedControllerIds"])
    drawable = sorted((c for c in cfg["controllers"] if c["id"] not in out), key=lambda c: c["id"])
    rule, pool = "normal", drawable
    require(inp["place"] in ("shelf", "loot", "gift") and 0 <= inp["slotIndex"] < inp["slotCount"], "slot")
    if inp["place"] == "shelf" and not inp["fromExpansion"]:
        cheap = [c for c in drawable if c["buyPrice"] <= cfg["shop"]["firstControllerGuaranteeMaxBasePrice"]]
        listed = [c for c in drawable if c["id"] in s["shopFocusIds"] and c["rarity"] in ("uncommon", "rare")]
        if inp["slotIndex"] == 0:
            rule, pool = ("lowPrice", cheap) if cheap else (rule, pool)          # 5-g
        elif inp["afterBoss"] and inp["slotIndex"] == inp["slotCount"] - 1 and listed:
            rule, pool = "focus", listed                                         # 5-a, 5-b, 5-d
    total, picks = sum(c["offerWeight"] for c in pool), []
    for ticket in inp["tickets"]:
        require(0 <= ticket < total, "ticket outside the weights")
        left = ticket
        for c in pool:
            left -= c["offerWeight"]
            if left < 0:
                picks.append(c["id"])
                break
    return {"rule": rule, "candidates": [{"id": c["id"], "weight": c["offerWeight"]} for c in pool], "candidateCount": len(pool), "totalWeight": total, "picks": picks}


def ladder_die(cfg, inp):
    """4-d, from the text."""
    faces = ladder_dice()[inp["dieIndex"]]
    return {"kind": "d6", "faces": [dict({"faceId": f}, **x, texture="none", gold=False, weight=1) for f, x in zip(face_ids("d6"), faces)]}


PURE = OrderedDict((("submitCapacity", submit_capacity), ("starCandidates", star_candidates), ("heldItems", held_items),
                    ("companionGrowth", companion_growth), ("focusPool", focus_pool), ("ladderDice", ladder_die)))
PURE_PREFIX = {"submitCapacity": "SC", "starCandidates": "ST", "heldItems": "HI", "companionGrowth": "CG", "focusPool": "FP", "ladderDice": "LD"}
FUNCTION_NOTES = OrderedDict((
    ("通用", "每条：id、description、rules（RULES_DELTA 的条款号）、tags、handChecked（true = 期望值里有写死的手算值，已核对）、input、expected。依赖待定读法的另有 readings。"
           "卡牌写 instanceId、definitionId、star（2 = 钻石），按卡牌栏从左到右排。票是抽到的下标，从 0 起。"),
    ("submitCapacity", "4-b、4-c，这一手的提交栏格数。input：setId 骰组；controllers（alive = 还在栏里）；bindings 每张百变模仿指向哪张卡（null = 没有目标）；stageDisabledIds / handDisabledIds 本关、本手被禁用的卡；"
                       "modifierId 首领减益；traitDisabled 特性是否被禁用（不影响结果，4-c）；expanders 本手用了几个扩容符。"
                       "expected：setDelta 骰组加的格数；beforeItems 用扩容符以前的格数；capacity 最后的格数。"),
    ("starCandidates", "3.4，每关开始时抽明星点数。input：dice 所有骰子（含临时骰），facePips 是各面印着的点数；holders 真实的客串明星和各自抽到的票；mimics 百变模仿和它复制的那张。"
                       "expected：counts 每种点数有几面；candidates 候选，从小到大，票是它的下标；draws 一共抽几次，每次都是 NextIndex(候选数)；starPips 每张的明星点数。"),
    ("heldItems", "3.5，囤积居奇数的件数。input：slots 道具栏格数；items 开始时有的道具；events 依次发生的事：gain 得到 itemId，use 用一次第 index 件，sell 卖掉第 index 件，nextStage 准备下一关，reload 存档再读档。"
                  "expected.steps 每件事之后：bar 道具栏（usesLeft 剩余次数）；itemsUsedUp 本关用掉的件数（要存档的那个数）；held 持有件数（快照的 inventoryCount）。"),
    ("companionGrowth", "3.7-b 到 3.7-e，提交计划以外的成长。input：controllers（growth 是已成长的累计，单位同存档）；events 依次发生的事："
                        "stageClear 过关（stageKind normal / pressure / boss，submissionsLeft 剩余提交次数，recordBroken 本关破了单手最高分，cardsChangedFaces 过关时有卡改了永久骰的骰面）；"
                        "submissionSettled 提交结算里不在成长计划中的部分（cardsChangedFaces 同上，levelsGained 牌型提升真的升了几级）；sellCard 卖卡；newShop 进新的一家店；useItem 用一次道具；"
                        "faceUpgrade 一次骰面改造（faces 改了几面）；handUpgrade 牌型或颜色升级（levelsGained 真的升了几级）；altarSacrifice 每关开始时的祭坛；roll 掷骰；countdown 昙花一现倒数；buyCard 买进 card。"
                        "disabledIds 是那一刻被禁用的卡。expected.steps 每件事之后：grown 成长了的别的卡；companions 涨了的水涨船高；delta 这次涨多少，growthAfter 涨完的累计。没有成长的卡不列。"),
    ("focusPool", "第 5 节，一格商品的候选。input：setId 骰组；place 在哪抽（shelf 卡牌货架，loot 首领战利品，gift 赠礼）；afterBoss 是不是打完首领关的那家店；heldIds 已持有的卡；earlierIds 这排前面抽到的卡（扩充时是整排，含已卖出的）；"
                  "reservedIds 店里保留的战利品和赠礼；slotIndex 第几格（从 0 数）；slotCount 这排几格；fromExpansion 是不是扩充货架加出来的格；refreshed 是不是刷新后的新货架；tickets 要核对的票。"
                  "expected：rule 用哪种抽法（focus 只从名单抽，lowPrice 第一格低价保证，normal 普通）；candidates 候选和权重，按编号排，抽的时候按这个次序减权重；candidateCount、totalWeight；picks 每张票抽到谁。每格都只抽一次 NextIndex(totalWeight)。"),
    ("ladderDice", "4-d，阶梯骰组的骰子。input：dieIndex 第几颗（从 0 数）。expected：kind，faces 六个面。"),
))


def build_functions(cfg):
    """The six function families. `want` holds hand-computed parts of the expected value; the build fails when one differs."""
    out, mismatches = OrderedDict((name, []) for name in PURE), []

    def add(name, desc, inp, rules, tags, want, open_=()):
        entry_id = f"{PURE_PREFIX[name]}-{len(out[name]) + 1:02d}"
        expected = PURE[name](cfg, inp)
        for key, value in want.items():
            if canonical(expected[key]) != canonical(value):
                mismatches.append(f"{entry_id} {desc}: hand-computed {key}={value!r}, reference gives {expected[key]!r}")
        e = {"id": entry_id, "description": desc, "rules": [rules] if isinstance(rules, str) else list(rules), "tags": [tags] if isinstance(tags, str) else list(tags), "handChecked": bool(want)}
        if open_:
            e["readings"] = [open_] if isinstance(open_, str) else list(open_)
        out[name].append(dict(e, input=inp, expected=expected))

    def row(text):
        return [{"instanceId": f"ctl_{i + 1:02d}", "definitionId": t.split(":")[0], "star": 2 if t.endswith(":d") else 1} for i, t in enumerate(text.split())]

    # ---- submitCapacity ----
    def cap(desc, set_id, cards, before, capacity, rules, tags, mod="", expanders=0, trait_off=False, stage=(), hand=(), bind=None, delta=0, open_=()):
        controllers = [dict(c, alive=True) for c in row(cards)]
        mimics = [i for i, c in enumerate(controllers) if c["definitionId"] == "C41"]
        bindings = {controllers[i]["instanceId"]: controllers[i + 1]["instanceId"] if i + 1 < len(controllers) else None for i in mimics}
        add("submitCapacity", desc, {"setId": set_id, "controllers": controllers, "bindings": bindings, "stageDisabledIds": list(stage), "handDisabledIds": list(hand), "modifierId": mod,
                                     "traitDisabled": trait_off, "expanders": expanders}, rules, tags, {"setDelta": delta, "beforeItems": before, "capacity": capacity}, open_)

    b, c = "4-b", "4-c"
    cap("阶梯骰组：5+1=6 格", "ladder", "", 6, 6, ("4-a", b, "4-d"), "R-12:6格", delta=1)
    cap("标准骰组：5 格", "std", "", 5, 5, (b, "4-e"), "4-e:别的骰组")
    for set_id, name in (("red", "赤红"), ("elite", "精兵"), ("pairs", "成双"), ("gold", "黄金"), ("oct", "八面")):
        cap(f"{name}骰组不加格：5 格", set_id, "", 5, 5, ("4-a", b, "4-e"), "4-e:别的骰组")
    cap("加增加提交：6+1=7", "ladder", "C21", 7, 7, b, "R-12:增加提交", delta=1)
    cap("加大量提交：6+2=8", "ladder", "C22", 8, 8, b, "R-12:增加提交", delta=1)
    cap("两张都有：6+1+2=9，最多 8", "ladder", "C21 C22", 8, 8, b, "R-12:封顶8", delta=1)
    cap("钻石增加提交：6+4=10，最多 8", "ladder", "C21:d", 8, 8, b, "R-12:封顶8", delta=1)
    cap("用 1 个扩容符：6+1=7", "ladder", "", 6, 7, b, "R-12:扩容符", expanders=1, delta=1)
    cap("用 2 个扩容符：8", "ladder", "", 6, 8, b, "R-12:扩容符", expanders=2, delta=1)
    cap("用 3 个扩容符：9，最多 8", "ladder", "", 6, 8, b, ("R-12:扩容符", "R-12:封顶8"), expanders=3, delta=1)
    cap("增加提交再加扩容符：7+1=8", "ladder", "C21", 7, 8, b, "R-12:扩容符", expanders=1, delta=1)
    cap("已经 8 格，扩容符不再加", "ladder", "C22", 8, 8, b, ("R-12:扩容符", "R-12:封顶8"), expanders=1, delta=1)
    cap("首领减格（窄门）：6−1=5", "ladder", "", 5, 5, b, "R-12:首领减格", mod="B10", delta=1)
    cap("窄门配增加提交：6+1−1=6", "ladder", "C21", 6, 6, b, "R-12:首领减格", mod="B10", delta=1)
    cap("先全部加完再限制在 8：6+1+2−1=8，不是 8−1=7", "ladder", "C21 C22", 8, 8, b, ("R-12:首领减格", "R-12:封顶8"), mod="B10", delta=1)
    cap("标准骰组同样的情形：5+1+2−1=7", "std", "C21 C22", 7, 7, b, "R-12:首领减格", mod="B10")
    cap("窄门配 1 个扩容符：5+1=6", "ladder", "", 5, 6, b, ("R-12:首领减格", "R-12:扩容符"), mod="B10", expanders=1, delta=1)
    cap("简化提交：6−1=5", "ladder", "C09", 5, 5, b, "R-12:卡牌减格", delta=1)
    cap("模仿简化提交加窄门：6−1−1−1=3", "ladder", "C41 C09", 3, 3, b, "R-12:卡牌减格", mod="B10", delta=1)
    cap("模仿增加提交：6+1+1=8", "ladder", "C41 C21", 8, 8, b, "R-12:增加提交", delta=1)
    cap("最右边的百变模仿没有目标：6", "ladder", "C41", 6, 6, b, "R-12:6格", delta=1)
    cap("特性被禁用，格数还在：6", "ladder", "", 6, 6, c, "R-12:特性被禁用", trait_off=True, delta=1, open_="P-13")
    cap("特性被禁用，配增加提交：7", "ladder", "C21", 7, 7, c, "R-12:特性被禁用", trait_off=True, delta=1, open_="P-13")
    cap("特性被禁用，配窄门：5", "ladder", "", 5, 5, c, "R-12:特性被禁用", mod="B10", trait_off=True, delta=1, open_="P-13")
    cap("缴械抽中增加提交，骰组的 1 格还在：6", "ladder", "C21", 6, 6, (b, c), "R-12:卡被禁用", mod="B25", hand=("ctl_01",), delta=1)
    cap("本关禁用大量提交，增加提交还在：7", "ladder", "C22 C21", 7, 7, b, "R-12:卡被禁用", stage=("ctl_01",), delta=1)

    # ---- starCandidates ----
    def star(desc, dice, holders, want, rules, tags, mimics=(), open_=()):
        entries = [{"dieId": f"D{i + 1:03d}", "lifetime": LIFETIME_TEMPORARY if d.startswith("t") else LIFETIME_PERMANENT, "facePips": [int(p) for p in d.lstrip("t")]} for i, d in enumerate(dice.split())]
        add("starCandidates", desc, {"dice": entries, "holders": [{"instanceId": i, "ticket": t} for i, t in holders], "mimics": [{"instanceId": i, "targetId": t} for i, t in mimics]},
            rules, tags, dict(want, draws=len(holders)), open_)

    pips = lambda *pairs: [{"instanceId": i, "starPip": p} for i, p in pairs]  # noqa: E731
    six, eight, ladder = "123456", "12345678", "111666 222333 222333 444555 444555"
    tie = "P-08"
    star("5 颗标准六面骰：六种点数一样多，都是候选", " ".join([six] * 5), [("ctl_01", 0)], {"candidates": [1, 2, 3, 4, 5, 6], "starPips": pips(("ctl_01", 1))}, ("3.4-a", "3.4-b"), "3.4:并列", open_=tie)
    star("同上，抽到最后一个", " ".join([six] * 5), [("ctl_01", 5)], {"candidates": [1, 2, 3, 4, 5, 6], "starPips": pips(("ctl_01", 6))}, ("3.4-a", "3.4-b"), "3.4:并列", open_=tie)
    star("阶梯骰组：2、3、4、5 各 6 面，1 和 6 各 3 面", ladder, [("ctl_01", 1)], {"counts": [{"pip": p, "faces": n} for p, n in ((1, 3), (2, 6), (3, 6), (4, 6), (5, 6), (6, 3))], "candidates": [2, 3, 4, 5],
         "starPips": pips(("ctl_01", 3))}, "3.4-a", ("3.4:并列", "3.4:阶梯"), open_=tie)
    star("只有八面骰：1 到 8 都是候选", " ".join([eight] * 3), [("ctl_01", 7)], {"candidates": list(range(1, 9)), "starPips": pips(("ctl_01", 8))}, "3.4-a", ("3.4:并列", "3.4:八面"), open_=tie)
    star("混有六面骰：1 到 6 各 2 面，7、8 各 1 面，7、8 不是候选", f"{eight} {six}", [("ctl_01", 5)], {"candidates": [1, 2, 3, 4, 5, 6], "starPips": pips(("ctl_01", 6))}, "3.4-a", ("3.4:并列", "3.4:八面"), open_=tie)
    star("有一种点数最多：只有它是候选，照样抽一次", "123455 123456", [("ctl_01", 0)], {"candidates": [5], "starPips": pips(("ctl_01", 5))}, "3.4-b", "3.4:唯一候选")
    star("两颗八面骰，7 点最多（3 面）；加 2 颗临时骰，1、2、4、5、6 都变成 4 面，7 点不再是候选", "12345678 12456778 t123456 t123456", [("ctl_01", 2)], {"counts": [{"pip": p, "faces": n} for p, n in
         ((1, 4), (2, 4), (3, 3), (4, 4), (5, 4), (6, 4), (7, 3), (8, 2))], "candidates": [1, 2, 4, 5, 6], "starPips": pips(("ctl_01", 4))}, "3.4-a", "3.4:临时骰", open_=tie)
    star("没有临时骰是 1 到 8 并列，加 1 颗临时骰只剩 1 到 6", f"{eight} t{six}", [("ctl_01", 2)], {"candidates": [1, 2, 3, 4, 5, 6], "starPips": pips(("ctl_01", 3))}, "3.4-a", "3.4:临时骰", open_=tie)
    star("两张各抽各的：点数可以不同", " ".join([six] * 2), [("ctl_01", 2), ("ctl_02", 4)], {"starPips": pips(("ctl_01", 3), ("ctl_02", 5))}, "3.4-c", "3.4:各抽各的", open_=tie)
    star("两张都只有一个候选：各抽一次，一共 2 次", "555555 123456", [("ctl_01", 0), ("ctl_02", 0)], {"candidates": [5], "starPips": pips(("ctl_01", 5), ("ctl_02", 5))}, ("3.4-b", "3.4-c"), ("3.4:各抽各的", "3.4:唯一候选"))
    star("百变模仿不抽，共用它复制的那张", " ".join([six] * 2), [("ctl_02", 3), ("ctl_03", 0)], {"starPips": pips(("ctl_02", 4), ("ctl_03", 1), ("ctl_01", 4))}, "3.4-c", "3.4:模仿", mimics=[("ctl_01", "ctl_02")], open_=tie)
    star("骰面改过以后按印着的点数数：6 点 5 面", "666456 126456", [("ctl_01", 0)], {"counts": [{"pip": p, "faces": n} for p, n in ((1, 1), (2, 1), (4, 2), (5, 2), (6, 6))], "candidates": [6], "starPips": pips(("ctl_01", 6))}, "3.4-a", "3.4:唯一候选")

    # ---- heldItems ----
    def items(desc, slots, start, events, held, used, rules, tags):
        parsed = []
        for e in events.split():
            head, _, arg = e.partition(":")
            parsed.append({"gain": {"type": "gain", "itemId": arg}, "use": {"type": "use", "index": int(arg or 0) if head == "use" else 0},
                           "sell": {"type": "sell", "index": int(arg or 0) if head == "sell" else 0}, "next": {"type": "nextStage"}, "reload": {"type": "reload"}}[head])
        inp = {"slots": slots, "items": start.split(), "events": parsed}
        steps = held_items(cfg, inp)["steps"]
        got = ([s["held"] for s in steps], [s["itemsUsedUp"] for s in steps])
        if got != (held, used):
            mismatches.append(f"heldItems {desc}: hand-computed {(held, used)}, reference gives {got}")
        add("heldItems", desc, inp, rules, tags, {})
        out["heldItems"][-1]["handChecked"] = True

    items("用掉 1 件：道具栏 1 件加用掉 1 件，还是 2", 2, "I01 I07", "use:0", [2], [1], "3.5-a", "R-11:用掉")
    items("两件都用掉：0+2", 2, "I01 I07", "use:0 use:0", [2, 2], [1, 2], "3.5-a", "R-11:用掉")
    items("用掉、补上、再用掉：件数可以超过格数", 2, "I01 I07", "use:0 gain:I04 use:1 gain:I05 use:0", [2, 3, 3, 4, 4], [1, 1, 2, 2, 3], "3.5-a", "R-11:超过格数")
    items("钥匙串剩 2 次、1 次时都算 1 件，用完转成用掉的 1 件", 2, "I13", "use:0 use:0 use:0", [1, 1, 1], [0, 0, 1], "3.5-b", "R-11:钥匙串")
    items("钥匙串和别的道具一起", 3, "I13 I02", "use:0 use:1 use:0 use:0", [2, 2, 2, 2], [0, 1, 1, 2], ("3.5-a", "3.5-b"), "R-11:钥匙串")
    items("卖掉不算用掉", 2, "I01 I07", "sell:0 use:0", [1, 1], [0, 1], "3.5-c", "R-11:卖掉")
    items("用过 1 次的钥匙串卖掉：0 件", 2, "I13", "use:0 sell:0", [1, 0], [0, 0], ("3.5-b", "3.5-c"), ("R-11:卖掉", "R-11:钥匙串"))
    items("下一关清零：只剩道具栏里的", 3, "I01 I07 I02", "use:0 use:0 next use:0 next", [3, 3, 1, 1, 0], [1, 2, 0, 1, 0], "3.5-d", "R-11:下一关清零")
    items("钥匙串跨关：剩余次数留着，用掉的件数清零", 2, "I13 I01", "use:0 use:1 next use:0 use:0", [2, 2, 1, 1, 1], [0, 1, 0, 0, 1], ("3.5-b", "3.5-d"), ("R-11:下一关清零", "R-11:钥匙串"))
    items("存读档后不变", 2, "I01 I07", "use:0 reload use:0 reload", [2, 2, 2, 2], [1, 1, 2, 2], "3.5-d", "R-11:存读档")

    # ---- companionGrowth ----
    def comp(desc, cards, events, want, rules, tags, open_=(), growth=None):
        """want: per event "2+15 1+25" = card 2 grows 15, card 1 grows 25 (which side it belongs to follows from the card)."""
        controllers = [dict(x, growth=(growth or {}).get(i + 1, 0)) for i, x in enumerate(row(cards))]
        inp = {"controllers": controllers, "events": events}
        steps = companion_growth(cfg, inp)["steps"]
        got = [" ".join(sorted(f"{int(x['instanceId'][-2:])}+{x['delta']}" for x in s["grown"] + s["companions"])) for s in steps]
        if got != [" ".join(sorted(w.split())) for w in want]:
            mismatches.append(f"companionGrowth {desc}: hand-computed {want}, reference gives {got}")
        add("companionGrowth", desc, inp, rules, tags, {}, open_)
        out["companionGrowth"][-1]["handChecked"] = True

    def clear(kind="normal", left=0, record=False, faces=False):
        return {"type": "stageClear", "stageKind": kind, "submissionsLeft": left, "recordBroken": record, "cardsChangedFaces": faces}

    def settled(faces=False, levels=0, off=()):
        return dict({"type": "submissionSettled", "cardsChangedFaces": faces, "levelsGained": levels}, **({"disabledIds": list(off)} if off else {}))

    sell = lambda k: {"type": "sellCard", "instanceId": f"ctl_{k:02d}"}  # noqa: E731
    use = lambda *off: dict({"type": "useItem"}, **({"disabledIds": [f"ctl_{k:02d}" for k in off]} if off else {}))  # noqa: E731
    shop, face, two_faces = {"type": "newShop"}, {"type": "faceUpgrade", "faces": 1}, {"type": "faceUpgrade", "faces": 2}
    level = lambda n: {"type": "handUpgrade", "levelsGained": n}  # noqa: E731
    r = "3.7-b"
    comp("过关：老当益壮涨 0.15，水涨船高涨 0.25", "C161 C58", [clear()], ["2+15 1+25"], r, "R-10:过关")
    comp("过关：余勇可贾剩 2 次提交涨 6，只算成长一次", "C161 C59", [clear(left=2)], ["2+6 1+25"], r, "R-10:过关", open_="P-10")
    comp("过关：余勇可贾剩 0 次提交，没有成长", "C161 C59", [clear()], [""], r, "R-10:没有成长")
    comp("首领结算：屠龙者涨 2.5", "C161 C129", [clear("boss"), clear()], ["2+250 1+25", ""], r, "R-10:首领结算")
    comp("高压挑战过关：高压锅涨 2.5", "C161 C132", [clear("pressure"), clear("boss")], ["2+250 1+25", ""], r, "R-10:过关")
    comp("本关破纪录，过关时抛光匠涨 0.2", "C161 C125", [clear(record=True), clear()], ["2+20 1+25", ""], r, "R-10:过关")
    comp("过关时卡牌改了骰面：千锤百炼涨 0.3", "C161 C60", [clear(faces=True), clear()], ["2+30 1+25", ""], r, "R-10:过关时改骰面")
    comp("卖卡：人员流动每家店第一次涨 0.8；换一家店再涨", "C161 C51 C46 C50 C84", [sell(3), sell(4), shop, sell(5)], ["2+80 1+25", "", "", "2+80 1+25"], r, "R-10:人员流动")
    comp("卖卡：祭坛按原价 5×0.04 涨 0.2", "C161 C100 C46 C50", [sell(3), sell(4)], ["2+20 1+25", ""], r, "R-10:祭坛")
    comp("卖钻石卡：祭坛按 3×5×0.04 涨 0.6，水涨船高还是 0.25", "C161 C100 C46:d", [sell(3)], ["2+60 1+25"], r, "R-10:祭坛")
    comp("卖祭坛自己：没有成长", "C161 C100 C46", [sell(2), sell(3)], ["", ""], r, "R-10:没有成长")
    comp("卖掉唯一的人员流动没有成长，也不用掉这家店的一次", "C161 C51 C51 C46", [sell(3), sell(2), sell(4)], ["2+80 1+25", "", ""], r, "R-10:人员流动")
    comp("每关开始的祭坛：v113 起不再献祭，没有成长", "C100 C46 C161", [{"type": "altarSacrifice"}], [""], r, "R-10:祭坛献祭", open_="P-09")
    comp("用道具：物尽其用涨 0.4", "C161 C134", [use()], ["2+40 1+25"], r, "R-10:用道具")
    comp("用道具：囤积居奇涨 5", "C161 C135", [use()], ["2+5 1+25"], (r, "3.5-d"), "R-10:用道具")
    comp("钥匙串用 3 次，每次都算", "C161 C134", [use(), use(), use()], ["2+40 1+25"] * 3, r, "R-10:用道具")
    comp("骰面改造：千锤百炼涨 0.5；一次改两面也只算一次", "C161 C60", [face, two_faces], ["2+50 1+25"] * 2, r, "R-10:骰面改造")
    comp("牌型升级：学无止境涨 0.5", "C161 C61", [level(1)], ["2+50 1+25"], r, "R-10:牌型升级")
    comp("一次升 2 级：学无止境涨 1，水涨船高算一次", "C161 C61", [level(2)], ["2+100 1+25"], r, "R-10:牌型升级", open_="P-10")
    comp("已经满级，没有升上去：没有成长", "C161 C61", [level(0)], [""], r, "R-10:没有成长")
    comp("提交结算：卡牌改了骰面，千锤百炼涨 0.3", "C161 C60", [settled(faces=True), settled()], ["2+30 1+25", ""], r, "R-10:提交结算改骰面")
    comp("提交结算：牌型提升升了 1 级，学无止境涨 0.5", "C161 C61 C43", [settled(levels=1)], ["2+50 1+25"], r, "R-10:提交结算升级")
    r = "3.7-c"
    comp("掷骰：熟能生巧涨，水涨船高不涨", "C161 C62", [{"type": "roll"}] * 2, ["2+1"] * 2, r, "R-10:不算:掷骰")
    comp("昙花一现倒数：不算", "C161 C141", [{"type": "countdown"}, clear()], ["", ""], r, "R-10:不算:倒数")
    comp("买卡时的起步补偿不算；买来以后照常成长", "C161", [{"type": "buyCard", "card": {"instanceId": "ctl_02", "definitionId": "C134", "star": 1, "growth": 0, "growthCatchup": 80}}, use()], ["", "2+40 1+25"], r, "R-10:不算:起步补偿")
    comp("另一张水涨船高不算：两张各涨 0.25", "C161 C58 C161", [clear()], ["2+15 1+25 3+25"], r, "R-10:不算:另一张水涨船高")
    comp("成长基金涨的是卖价：不算", "C161 C52", [clear()], [""], r, "R-10:不算:卖价", open_="P-11")
    r = "3.7-d"
    comp("一次过关三张卡成长：0.75", "C58 C161 C59 C129", [clear("boss", left=1)], ["1+15 3+3 4+250 2+75"], r, "3.7-d:几张")
    comp("一次卖卡，人员流动和祭坛都涨：0.5", "C51 C161 C100 C50", [sell(4)], ["1+80 3+16 2+50"], r, "3.7-d:几张")
    comp("两张人员流动都涨：0.5", "C51 C51 C161 C50", [sell(4)], ["1+80 2+80 3+50"], r, "3.7-d:几张")
    comp("用道具，物尽其用和囤积居奇都涨：0.5", "C134 C135 C161", [use()], ["1+40 2+5 3+50"], r, "3.7-d:几张")
    comp("提交结算，改骰面又升级：0.5", "C60 C61 C161 C43", [settled(True, 1)], ["1+30 2+50 3+50"], r, "3.7-d:几张")
    comp("钻石卡的成长状态和一星相同；钻石水涨船高也涨 0.25", "C161:d C58:d", [clear()], ["2+15 1+25"], (r, "3.7-e"), "3.7-d:钻石", growth={1: 50, 2: 30})
    r = "3.7-e"
    comp("卖掉的就是水涨船高：人员流动涨，另一张水涨船高涨，卖掉的不在了", "C161 C51 C161", [sell(1)], ["2+80 3+25"], r, "3.7-e:已卖掉")
    comp("百变模仿复制水涨船高：模仿不涨", "C41 C161 C58", [clear()], ["3+15 2+25"], r, "3.7-e:模仿")
    comp("提交结算时水涨船高被缴械：不涨", "C161 C60", [settled(True, off=("ctl_01",)), settled(True)], ["2+30", "2+30 1+25"], r, "3.7-e:被禁用", open_="P-12")
    comp("提交结算时千锤百炼被缴械：谁都不涨", "C161 C60", [settled(True, off=("ctl_02",))], [""], r, "3.7-e:被禁用", open_="P-12")
    comp("这一手水涨船高被缴械时用道具：物尽其用涨，它不涨", "C161 C134", [use(1), use()], ["2+40", "2+40 1+25"], r, "3.7-e:被禁用", open_="P-12")
    comp("买来以后才开始算", "C58", [clear(), {"type": "buyCard", "card": {"instanceId": "ctl_02", "definitionId": "C161", "star": 1, "growth": 0, "growthCatchup": 0}}, clear()], ["1+15", "", "1+15 2+25"], r, "3.7-e:后来买的")

    # ---- focusPool ----
    def focus(desc, set_id, want, rules, tags, held="", earlier="C50 C46", reserved="", index=None, count=3, boss=True, expansion=False, refreshed=False, place="shelf", tickets=(), open_=()):
        inp = {"setId": set_id, "place": place, "afterBoss": boss, "heldIds": held.split(), "earlierIds": earlier.split(), "reservedIds": reserved.split(), "slotIndex": count - 1 if index is None else index,
               "slotCount": count, "fromExpansion": expansion, "refreshed": refreshed, "tickets": list(tickets)}
        pinned = dict(want)
        if "ids" in pinned:                                                      # "C06:4 C29:4" -> candidates, count and total
            pairs = [x.split(":") for x in pinned.pop("ids").split()]
            pinned.update({"candidates": [{"id": i, "weight": int(w)} for i, w in pairs], "candidateCount": len(pairs), "totalWeight": sum(int(w) for _, w in pairs)})
        without = pinned.pop("without", "").split()
        add("focusPool", desc, inp, rules, tags, pinned, open_)
        got = {x["id"] for x in out["focusPool"][-1]["expected"]["candidates"]}
        if set(without) & got:
            mismatches.append(f"focusPool {desc}: {sorted(set(without) & got)} must not be a candidate")

    f = lambda ids, **kw: dict({"rule": "focus", "ids": ids}, **kw)  # noqa: E731
    red_all, elite_all = "C105:4 C146:4 C15:4 C24:4 C57:4 C69:2 C73:4", "C08:4 C74:4 C75:4 C81:4"
    ladder_all = "C06:4 C142:2 C159:2 C29:4 C40:4 C80:4 C88:4"
    a, b, c, d = "5-a", "5-b", "5-c", "5-d"
    focus("赤红骰组，首领关后的最后一格：七张都能抽，只有红色共鸣是稀有", "red", f(red_all), (a, b, c), "R-13:在名单里")
    focus("精兵骰组", "elite", f(elite_all), (a, b, c), "R-13:在名单里")
    focus("阶梯骰组：总权重 24，票 0 是数字多多，4、5 是一条龙，6 是步步高升，23 是杂牌军", "ladder", f(ladder_all, picks=["C06", "C06", "C142", "C142", "C159", "C88"]), (a, b, c), ("R-13:在名单里", "5-c:票"), tickets=(0, 3, 4, 5, 6, 23))
    focus("成双骰组", "pairs", f("C106:4 C11:4 C143:4 C28:4 C82:4"), (a, b, c), "R-13:在名单里")
    focus("黄金骰组：三张稀有权重 2", "gold", f("C113:4 C117:2 C124:2 C127:4 C31:2 C34:4 C60:4"), (a, b, c), "R-13:在名单里")
    focus("八面骰组", "oct", f("C06:4 C126:4 C149:4 C72:4 C74:4 C88:4"), (a, b, c), "R-13:在名单里")
    focus("已持有的唯一卡抽不到：满堂彩", "pairs", f("C106:4 C11:4 C143:4 C28:4"), b, "5-b:唯一卡", held="C82")
    focus("已持有的普通重复卡照样能抽", "red", f(red_all), b, "5-b:可重复的卡", held="C69 C57")
    focus("这排前面抽到的卡不能再抽", "red", f("C105:4 C146:4 C15:4 C24:4 C73:4"), b, "5-b:前面几格", earlier="C57 C69")
    focus("保留的战利品和赠礼里的同名卡不能抽", "red", f("C105:4 C15:4 C24:4 C57:4 C69:2"), b, "5-b:战利品和赠礼", reserved="C146 C73")
    focus("只剩一张候选", "pairs", f("C143:4", picks=["C143", "C143"]), (b, c), "5-b:只剩一张", held="C82", earlier="C11 C28", reserved="C106", tickets=(0, 3))
    focus("候选为空：按普通格抽", "pairs", {"rule": "normal", "without": "C82 C11 C28 C143 C106 C86"}, d, "R-13:候选为空", held="C82", earlier="C11 C28 C143", reserved="C106", count=4)
    focus("普通店的最后一格不偏向", "red", {"rule": "normal", "without": "C25"}, a, "R-13:普通店", boss=False)
    focus("首领关后，不是最后一格：普通格", "red", {"rule": "normal", "without": "C25 C50"}, a, "R-13:不是最后一格", earlier="C50", index=1)
    focus("刷新后的新货架，最后一格同样偏向", "ladder", f(ladder_all), "5-e", "R-13:刷新", refreshed=True)
    focus("刷新后，保留的战利品照样排除", "ladder", f("C06:4 C159:2 C29:4 C40:4 C80:4 C88:4"), "5-e", "R-13:刷新", refreshed=True, reserved="C142")
    focus("扩充货架加出来的一格：普通格，整排都排除", "red", {"rule": "normal", "without": "C50 C46 C69 C25"}, "5-f", "R-13:扩充", earlier="C50 C46 C69", count=4, expansion=True, open_="P-15")
    focus("扩充之后再刷新：偏向的是新货架的最后一格", "red", f(red_all), "5-f", ("R-13:扩充", "R-13:刷新"), earlier="C50 C46 C84", count=4, refreshed=True)
    focus("扩充之后再刷新：原来最后一格的位置是普通格", "red", {"rule": "normal", "without": "C50 C46"}, "5-f", ("R-13:扩充", "R-13:不是最后一格"), index=2, count=4, refreshed=True)
    focus("第一格：原价 4 金以下的卡，保证照旧", "red", {"rule": "lowPrice", "without": "C25 C69 C57 C73"}, "5-g", "5-g:第一格", earlier="", index=0)
    focus("货架只有 1 格：保证优先，没有偏向", "red", {"rule": "lowPrice", "without": "C69 C57 C73"}, "5-g", "5-g:只有一格", earlier="", index=0, count=1)
    focus("货架 2 格：第二格偏向", "red", f(red_all), ("5-a", "5-g"), "R-13:在名单里", earlier="C50", count=2)
    focus("首领战利品不偏向", "red", {"rule": "normal", "without": "C25"}, "5-h", "5-h:战利品", earlier="C50 C46", place="loot")
    focus("赠礼不偏向", "ladder", {"rule": "normal", "without": "C83"}, "5-h", "5-h:赠礼", earlier="", place="gift", count=1)
    focus("标准骰组：首领关后的最后一格也是普通格，没有特性卡要排除", "std", {"rule": "normal", "candidateCount": 151, "totalWeight": 596}, "5-i", "R-13:标准骰组")

    # ---- ladderDice ----
    for i, (low, high, colors) in enumerate(((1, 6, "red blue"), (2, 3, "blue blue"), (2, 3, "blue blue"), (4, 5, "red blue"), (4, 5, "red blue"))):
        one, other = colors.split()
        faces = [{"faceId": f"F{k + 1:02d}", "pip": low if k < 3 else high, "color": one if k < 3 else other, "texture": "none", "gold": False, "weight": 1} for k in range(6)]
        add("ladderDice", f"第 {i + 1} 颗：{low} 点三面，{high} 点三面", {"dieIndex": i}, "4-d", "R-12:骰面", {"kind": "d6", "faces": faces})
    require(not mismatches, "hand-computed function values disagree with the reference:\n  " + "\n  ".join(mismatches))
    return out


# ---- coverage (G1-2) -----------------------------------------------------------------------------------------------------

def coverage(built):
    """Rows (clause, item, minimum, sample ids) for every clause of sections 2 to 5 and every situation of R-2 to R-13 that a pure
    reference can show. Only hand-written samples count. Every row must reach its minimum."""
    hand, functions = [c for c in built["cases"] if c["source"] == "new"], built["functions"]
    everything = hand + [e for entries in functions.values() for e in entries]
    tagged = lambda *tags: [e["id"] for e in everything if all(t in e["tags"] for t in tags)]  # noqa: E731
    ruled = lambda rule: [e["id"] for e in everything if rule in e["rules"]]  # noqa: E731
    rows = []

    def row(clause, item, least, found):
        rows.append((clause, item, least, found))

    for rule, text in (("2-a", "一条龙的再计次数"), ("2-b", "红色共鸣的倍数"), ("2-c", "红色共鸣多个来源只乘一次"), ("2-d", "锦上添红的倍数"), ("2-e", "红火的成长"), ("2-f", "红组颗数怎么数"), ("2-g", "受倍数减半影响"),
                       ("3.1-a", "加在一颗骰子上"), ("3.1-b", "基础加分逐笔减半"), ("3.1-c", "多个来源各加各的"), ("3.2-a", "多一个再计"), ("3.3-a", "背水一战"), ("3.3-b", "红蓝相间"), ("3.3-c", "收藏家"),
                       ("3.4-a", "候选点数"), ("3.4-b", "只有一个候选也抽"), ("3.4-c", "各抽各的，模仿共用"), ("3.5-a", "持有件数"), ("3.5-b", "钥匙串"), ("3.5-c", "卖掉不算"), ("3.5-d", "下一关清零，要存档"),
                       ("3.6-a", "右边那张翻倍"), ("3.6-b", "最多翻一次，特性不翻"), ("3.6-c", "只看提交时的成长计划"), ("3.6-d", "和水涨船高的先后"), ("3.7-a", "提交时的水涨船高"), ("3.7-b", "提交以外的成长"), ("3.7-c", "不算的成长"),
                       ("3.7-d", "几张卡算几张"), ("3.7-e", "必须是真实的卡"), ("4-a", "骰组加的格数和名单"), ("4-b", "提交栏怎么算"), ("4-c", "特性被禁用时还在"), ("4-d", "阶梯的骰子"), ("4-e", "别的骰组不变"),
                       ("5-a", "首领关后的最后一格"), ("5-b", "候选怎么取"), ("5-c", "权重和抽法"), ("5-d", "候选为空"), ("5-e", "刷新"), ("5-f", "扩充"), ("5-g", "第一格低价保证"), ("5-h", "战利品和赠礼不偏向"), ("5-i", "标准骰组")):
        row(rule, text, 1, ruled(rule))
    for tag, text in (("5连:一星", "5 连，一星"), ("5连:钻石", "5 连，钻石"), ("6连:一星", "6 连，一星"), ("6连:钻石", "6 连，钻石"), ("7连", "7 连"), ("8连", "8 连"), ("简单顺子:一星", "有简单顺子，一星"),
                      ("简单顺子:钻石", "有简单顺子，钻石"), ("模仿", "被模仿"), ("不生效", "没有顺子"), ("减益", "首领减益")):
        row("R-2", f"一条龙：{text}", 1, tagged(f"R-2:{tag}"))
    for k in range(2, 10):
        row("R-3", f"红色共鸣：红组 {k} 颗", 1, tagged(f"R-3:C69:{k}"))
    for k in (2, 4, 5, 6, 7, 8, 9):
        row("R-3", f"锦上添红：红组 {k} 颗（已含多算的）", 1, tagged(f"R-3:C146:{k}"))
    for card, name in (("C69", "红色共鸣"), ("C146", "锦上添红")):
        for tag in ("钻石", "同名", "模仿", "禁用", "倍数减半", "减益"):
            row("R-3", f"{name}：{tag}", 1, tagged(f"R-3:{card}:{tag}"))
    row("R-3", "锦上添红：没有红骰不生效", 1, tagged("R-3:C146:不生效"))
    row("R-3", "两张卡合用", 1, tagged("R-3:合用"))
    for tag, text in [(str(k), f"红组 {k} 颗") for k in range(2, 10)] + [(t, t) for t in ("钻石", "模仿", "同名", "禁用", "减益")]:
        row("R-4", f"红火：{text}", 1, tagged(f"R-4:{tag}"))
    for card, name in (("C108", "排头兵"), ("C70", "板凳深度"), ("C50", "稳稳分数"), ("C76", "越挫越勇"), ("C06", "数字多多"), ("C27", "对穿肠")):
        for tag in ("一星", "钻石", "单颗", "双数颗", "封印", "减半", "再计", "单颗翻倍", "多来源"):
            row("R-5", f"{name}：{tag}", 1, tagged(f"{card}:{tag}"))
    for card, name in (("C49", "千年老二"), ("C153", "开门红"), ("C91", "纹理大师"), ("C19", "小头大用"), ("C105", "泾渭分明"), ("C148", "见好就收")):
        for tag in ("目标", "钻石", "不生效", "封印", "多来源"):
            row("R-6", f"{name}：{tag}", 1, tagged(f"{card}:{tag}"))
    row("R-6", "小头大用：最多两颗", 1, tagged("C19:最多两颗"))
    for tag, text in (("开门红", "带动开门红"), ("骰子复制", "带动骰子复制"), ("单独", "单独生效"), ("不生效", "还有两次提交，或没有背水一战"), ("FirstHalf", "首领“第一次提交减半”不受影响"), ("LaterHalf", "首领“第二次提交起减半”不受影响"),
                      ("只有一次", "只交得了一次的关"), ("别的卡", "别的按次数算的卡不受影响"), ("禁用", "被禁用")):
        row("R-7", f"背水一战：{text}", 1, tagged(f"R-7:{tag}"))
    for tag in ("单独", "带动", "不生效", "禁用"):
        row("R-8", f"红蓝相间：{tag}", 1, tagged(f"R-8:{tag}"))
    for tag in ("翻倍", "左边不算", "相邻两张", "最右没有卡", "被禁用", "减半不翻倍", "和水涨船高的先后", "模仿", "特性", "钻石"):
        row("R-9", f"稳稳乘数：{tag}", 1, tagged(f"R-9:{tag}"))
    for tag in ("几张", "钻石", "另一张不算", "不涨", "模仿", "禁用", "特性"):
        row("3.7-a", f"水涨船高提交时：{tag}", 1, tagged(f"3.7-a:{tag}"))
    for tag in ("过关", "首领结算", "过关时改骰面", "人员流动", "祭坛", "祭坛献祭", "用道具", "骰面改造", "牌型升级", "提交结算改骰面", "提交结算升级", "没有成长", "不算:掷骰", "不算:倒数", "不算:起步补偿", "不算:另一张水涨船高", "不算:卖价"):
        row("R-10", f"水涨船高：{tag}", 1, tagged(f"R-10:{tag}"))
    row("R-10", "水涨船高：减半不算（提交时）", 1, [i for i in tagged("3.7-a:不涨") if any(c["id"] == i and any(g["halve"] for g in c["expected"]["afterScorePlan"]["growthChanges"]) for c in hand)])
    row("R-10", "水涨船高：本局特性不算（提交时）", 1, tagged("3.7-a:特性"))
    for tag in ("用掉", "超过格数", "钥匙串", "卖掉", "下一关清零", "存读档"):
        row("R-11", f"囤积居奇：{tag}", 1, tagged(f"R-11:{tag}"))
    for tag in ("骰面", "6格", "增加提交", "扩容符", "封顶8", "首领减格", "卡牌减格", "特性被禁用", "卡被禁用"):
        row("R-12", f"阶梯：{tag}", 1, tagged(f"R-12:{tag}"))
    for tag in ("在名单里", "普通店", "不是最后一格", "刷新", "扩充", "候选为空", "标准骰组"):
        row("R-13", f"商店偏向：{tag}", 1, tagged(f"R-13:{tag}"))
    for tag, text in (("养精蓄锐:一星", "养精蓄锐一星照样改留池骰"), ("养精蓄锐:钻石", "养精蓄锐钻石照样改留池骰"), ("另外七张", "另外七张改面卡不列改动")):
        row("v111 6.1", f"简写骰：{text}", 1, tagged(f"简写骰:{tag}"))
    row("交接包", "手写的计分样例", 200, [c["id"] for c in hand])
    row("交接包", "随机的计分样例", RANDOM_CASES, [c["id"] for c in built["cases"] if c["source"] == "random"])
    short = [f"{clause} {item}: {len(found)} < {least}" for clause, item, least, found in rows if len(found) < least]
    require(not short, "coverage gaps:\n  " + "\n  ".join(short))
    return rows


def coverage_table(built):
    lines = ["| 出处 | 内容 | 条数 | 样例 |", "| --- | --- | --- | --- |"]
    return "\n".join(lines + [f"| {clause} | {item} | {len(found)} | {compress(found)} |" for clause, item, _, found in coverage(built)])


def readings_table(built):
    """The open readings with the samples that depend on each (docs/specs/v12/G1_NOTES.md)."""
    using = {k: [] for k in OPEN_READINGS}
    for e in built["cases"] + [e for entries in built["functions"].values() for e in entries]:
        for k in e.get("readings", ()):
            using[k].append(e["id"])
    lines = ["| 编号 | 采用的读法 | 影响的样例 |", "| --- | --- | --- |"]
    return "\n".join(lines + [f"| {k} | {text} | {compress(using[k]) or '新样例里没有'} |" for k, text in OPEN_READINGS.items()])


# ---- files ----------------------------------------------------------------------------------------------------------------

def field_notes():
    """The notes of the previous file plus what p1.2.0 changed in the meaning of a field."""
    notes = OrderedDict(v117.FIELD_NOTES)
    notes["p1.2.0 变化"] = ("input 的字段和 GoldenScoresV117.json 相同。inventoryCount 改为持有件数，含本关用掉的道具（3.5-a）；capacity 已含骰组加的格数（4-b）。"
                          "expected 的字段也相同：排头兵、板凳深度、稳稳分数、越挫越勇、数字多多、对穿肠的加分进 pipContributions，不再写 controllerBaseAdds（3.1）；"
                          "红色共鸣、锦上添红的倍数是 multiplierFactors 里的一条，emitterId 是最左边的来源（2-c、2-d）；稳稳乘数翻倍以后的成长还是 growthChanges 里的一条，delta 是翻倍后的数（3.6）。")
    notes["cases[] 的说明字段"] = "rules 是 RULES_DELTA 的条款号；随机样例的 rules 是真的起了作用的改动，可以为空。tags 是情形，handChecks 是写死的手算值，readings 是依赖的待定读法。"
    return notes


def build(cfg):
    return {"cases": build_cases(cfg), "functions": build_functions(cfg)}


def artifacts(cfg, built, old):
    """The three committed files as text: scores, functions, rescored old samples."""
    cases, functions = built["cases"], built["functions"]
    require(len({c["id"] for c in cases}) == len(cases), "duplicate case ids")
    common = {"generator": "tools/v12_golden.py"}
    header = {"schema": SCHEMA, "configVersion": cfg["configVersion"], **common, "caseCount": len(cases), "casesBySource": dict(Counter(c["source"] for c in cases)),
              "functionCounts": {}, "shelfCount": 0, "unlockCount": 0, "randomSeed": RANDOM_SEED,
              "oldSamples": {"note": "旧样例不收在本文件里。用本参考全部重算，变了的在 GoldenRescoredV12.json，没列出的都逐字段相同。", "files": old["files"]},
              "fieldNotes": field_notes(), "openReadings": OPEN_READINGS, "readingsDoc": "docs/specs/v12/G1_NOTES.md"}
    head = {"schema": FUNCTIONS_SCHEMA, "configVersion": cfg["configVersion"], **common, "counts": {k: len(v) for k, v in functions.items()},
            "notes": FUNCTION_NOTES, "openReadings": OPEN_READINGS, "readingsDoc": "docs/specs/v12/G1_NOTES.md"}
    dump = lambda o: json.dumps(o, ensure_ascii=False, separators=(",", ":"))  # noqa: E731
    lines = ["{" + ",\n".join(f"{dump(k)}:{dump(v)}" for k, v in head.items()) + ',\n"functions":{']
    for j, (name, entries) in enumerate(functions.items()):
        lines.append(f"{dump(name)}:[")
        lines.extend(dump(e) + ("," if i + 1 < len(entries) else "") for i, e in enumerate(entries))
        lines.append("]" + ("," if j + 1 < len(functions) else ""))
    lines.append("}}")
    return base.render(header, cases, {}, [], []), "\n".join(lines) + "\n", rescored_file(cfg, old)


def print_old(report):
    for name, row in report["files"].items():
        print(f"{name}: " + ", ".join(f"{k} {v}" for k, v in row.items()))
    print("unchanged vectors: " + ", ".join(f"{k} {v}" for k, v in report["vectors"].items()))
    print(f"changed entries {len(report['changed'])}, superseded function samples {len(report['superseded'])}, breaches {len(report['breaches'])}")
    print("clauses: " + ", ".join(f"{k} {v}" for k, v in sorted(Counter(r for e in report["changed"] for r in e["rules"]).items())))
    print(f"diamond below three one-star copies: {report['diamondBelowThree'] or 'none'}; diamond not equal to four one-star copies: {report['diamondNotFour'] or 'none'}")


def verify():
    cfg = load_config()
    check_config(cfg)
    old = old_samples(cfg)
    require(not old["breaches"], "old samples (G1-1): " + "; ".join(old["breaches"][:10]))
    print_old(old)
    built = build(cfg)
    rows = coverage(built)
    cases, functions = built["cases"], built["functions"]
    print(f"cases {len(cases)} {dict(Counter(c['source'] for c in cases))}; hand-checked {sum(c['handChecked'] for c in cases)}, "
          f"with a hand-computed score {sum('score' in c.get('handChecks', {'expected': ()})['expected'] for c in cases)}")
    print("functions " + ", ".join(f"{k} {len(v)}" for k, v in functions.items()) + f" = {sum(len(v) for v in functions.values())}; hand-checked {sum(e['handChecked'] for v in functions.values() for e in v)}")
    print(f"coverage: {len(rows)} rows, all reached")
    return cfg, built, old


def option(args, name, default=None):
    if name in args:
        return args[args.index(name) + 1]
    require(default is not None, f"{name} is missing")
    return default


def main():
    args = sys.argv[1:]
    mode = args[0] if args else "verify"
    require(mode in ("verify", "write", "check", "coverage", "readings", "old", "bulk", "bulk-coverage"), "usage: v12_golden.py verify|write|check|coverage|readings|old|bulk|bulk-coverage")
    if mode == "bulk":
        size, sha = write_bulk(option(args, "--out"), int(option(args, "--cases", "36000")), int(option(args, "--seed")), int(option(args, "--jobs", "4")))
        print(f"wrote {option(args, '--out')} ({size} bytes, sha256 {sha})")
        return
    cfg = load_config()
    if mode == "bulk-coverage":
        require(len(args) == 2, "usage: v12_golden.py bulk-coverage FILE")
        sys.exit(1 if print_bulk_coverage(cfg, args[1]) else 0)
    if mode in ("coverage", "readings"):
        print((coverage_table if mode == "coverage" else readings_table)(build(cfg)))
        return
    if mode == "old":
        print_old(old_samples(cfg))
        return
    cfg, built, old = verify()
    if mode == "verify":
        return
    for path, text in zip((SCORES, FUNCTIONS_FILE, RESCORED), artifacts(cfg, built, old)):
        data = text.encode("utf-8")
        if mode == "write":
            path.write_bytes(data)
            print(f"wrote {path.name} ({len(data)} bytes, sha256 {hashlib.sha256(data).hexdigest()})")
        else:
            require(path.exists() and path.read_bytes() == data, f"{path.name} differs from the generator")
            print(f"{path.name} matches the generator exactly")


if __name__ == "__main__":
    main()
