# V1.1.6 diamond (two-star) card parameters: the single authoring source for docs/specs/v116/RULES_DELTA.md section 7.
#
#   python tools/v116_diamond.py            writes docs/specs/v116/diamond_params.json and docs/specs/v116/DIAMOND_PARAMS.md
#   python tools/v116_diamond.py --check    exits 1 when the two files on disk differ from what this script generates
#
# Input: the p1.1.5 one-star parameters as tools/v115_config.py reproduces them (so the result does not move when the active
# game configuration becomes p1.1.6). Decisions: DEV_PLAN.md 2.5 (CP0, 2026-12-12). tools/v116_config.py puts the result into
# the p1.1.6 configuration.
# The numbers of the two one-star rule changes of this version (C158 cap, C151 values) are written here as well, because the
# diamond values are derived from them.
#
# Classes: A = values x4, B = retrigger counts x4 (and the values on the same card), U = unique card (boss upgrade only),
# X = designed card by card. "set" = diamond value of a parameter that exists on the one-star card; "new" = a parameter that
# only the diamond reads; "growth" = factor applied to the one-star growth reading; "rule" = what code must do beyond reading
# the parameters; "three" = what three one-star copies do under p1.1.5 (non-unique cards; checked against the code,
# artifacts/cache/v116/w1/STACKING_AUDIT.md), "compare" = the quantity acceptance R10 compares when the card does not score.
import hashlib, io, json, os, sys
from fractions import Fraction

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
OUT_JSON = os.path.join(REPO, 'docs', 'specs', 'v116', 'diamond_params.json')
OUT_MD = os.path.join(REPO, 'docs', 'specs', 'v116', 'DIAMOND_PARAMS.md')

K = 4                                   # P1: ordinary diamonds read 4x the one-star values and retrigger counts
UNIQUE_ADDED = ['C74', 'C82', 'C86', 'C149']          # P7
C158_MAX_REPEATS = 20                   # P5 (one-star and diamond)
BLANK = {'additivePerEmptyOrdinarySlot100': 150, 'multiplierPerEmptyOrdinarySlot100': 150}   # P13, see RULES_DELTA 6.2
PER_DIE_EXCEPTION = 9                   # P6: C45 / C93 diamond per-die factor

# parameters that scale by K on a non-unique card
VALUE = {'goldPerValidSubmission', 'baseAddPerDistinctPip', 'perDieAdd', 'oddPerDieAdd', 'minOneAdd100', 'minTwoAdd100',
         'baseAddPerDistinctPairedPip', 'additiveBonus100', 'probabilityPointsPerSource', 'baseAddPerFrozenGold',
         'baseAddPerEmptySubmitSlot', 'additivePerFive100', 'baseAdd', 'sellPriceAddPerSuccessfulStageFinalize',
         'additivePerPermanentDie100', 'baseAddPerPoolDie', 'poolPipSumMultiplier', 'baseAddPerExtraRoll', 'baseAddPerPair',
         'goldPerStage', 'interestPrincipalAdd', 'goldPerTrigger', 'saleBonusPerStage', 'baseAddPerPip', 'goldPerBoss',
         'goldPerPressure', 'baseAddPerItem', 'additivePerMatch100', 'additivePerGoldStep100', 'initialAdditive100',
         'decayPerClear100', 'additivePerPoolDie100', 'additivePerUnusedRoll100', 'additivePerPreviousSubmit100',
         'additivePerCommon100', 'baseAddPerRetrigger'}
RETRIG = {'retriggers', 'evenRetriggers', 'retriggersPerPoolDie', 'maxRetriggers'}
GROWTH_FIELDS = {'growthStart', 'growthEvent', 'cardChangeEvent'}
# non-unique growth cards (ControllerRules growth sets + C135): the diamond reads K x the one-star reading
GROWTH = set('C51 C56 C57 C60 C61 C129 C132 C134 C55 C59 C62 C11 C81 C83 C84 C85 C08 C14 C18 C28 C40 C75 C77 C102 C144 C148 '
             'C153 C156 C161 C135'.split())
UNIQUE_GROWTH = ['C54', 'C58', 'C100', 'C125']

# ---- X class: card by card (set / new / rule / three / compare) -------------------------------------------------------
X = {
 'C05': dict(set={'rollGrant': 12}, rule='每手仍只触发 1 次。', three='每手 +9 次（三张在同一次投掷上各触发一次）'),
 'C07': dict(rule='本关首次提交、提交 2 颗以上且前两颗点数不同时：第 2 颗起的每颗提交骰都变成第 1 颗的复制品（一星只在恰好提交 2 颗时生效，只改第 2 颗）。',
             three='与一张相同', compare='被改写的骰子数'),
 'C12': dict(new={'oddPerDieAdd': 20}, rule='奇数点按 +1 计算不变；被这张卡改过点数的提交骰每颗计分 +20。', three='与一张相同'),
 'C15': dict(rule='左邻或右邻是红骰的蓝骰，提交后朝上的面永久染红；第一颗与最后一颗也算（它们只有一个邻居）。一星要求左右两边都是红骰，所以只看中间的骰子。颜色与一星用同一份冻结的计分颜色（首当其冲与染色道具之后），全部目标一次定下。',
             three='与一张相同', compare='被染红的骰面数'),
 'C21': dict(set={'capacityDelta': 4}, new={'perDieAdd': 5}, rule='提交栏上限 8 格不变（先求和再封顶，与一星相同）；每颗提交骰计分 +5。',
             three='+3 格'),
 'C22': dict(set={'capacityDelta': 8}, new={'perDieAdd': 10}, rule='提交栏上限 8 格不变（先求和再封顶）；每颗提交骰计分 +10。',
             three='+6 格（封顶之前的和，能抵掉简化提交与窄门的 −1）'),
 'C25': dict(new={'redGroupBonus': 1}, rule='红骰不论点数合成一组不变；提交骰里有红骰时，红组数量另按多 1 颗计算（与锦上添红的加数相加；持有两张钻石红运当头仍只多 1 颗）。', three='与一张相同'),
 'C26': dict(new={'maxRequiredDice': 2}, rule='只提交 1 颗或 2 颗时，提交后这些骰子的六个面永久染红。', three='与一张相同', compare='被染红的骰子数'),
 'C29': dict(set={'lengthReductionPerSource': 3}, new={'additiveBonus100': 300}, rule='顺子所需长度最少仍是 2；本次提交有顺子时加成 +3（“有顺子”与顺水推舟用同一个判断）。',
             three='所需长度 −3（最少 2）'),
 'C36': dict(set={'delta': 3}, new={'allSubmittedDice': True}, rule='提交至少 2 颗时，所有提交骰朝上的面永久 +3 点（一星只改前三颗，各 +1）。与缩小射线同时持有时逐颗求净值；点数上限 6。',
             three='前三颗各 +3 点'),
 'C37': dict(set={'delta': -3}, new={'allSubmittedDice': True}, rule='提交至少 2 颗时，所有提交骰朝上的面永久 −3 点（一星只改前三颗，各 −1）。与不断成长同时持有时逐颗求净值；点数下限 1。',
             three='前三颗各 −3 点'),
 'C38': dict(new={'allSubmittedDice': True}, rule='每次提交后，所有提交骰朝上的面永久染蓝（一星只染首尾两颗）。', three='与一张相同', compare='被染蓝的骰面数'),
 'C43': dict(set={'levelAddPerSource': 4}, rule='牌型等级上限 12 不变。', three='升 3 级'),
 'C45': dict(set={'matchingDieContributionMultiplier': PER_DIE_EXCEPTION}, rule='一个来源、一个当前颜色。卡面数字低于三张同时命中的 ×27，是 D12 在卡面数字上的例外（P6）。',
             three='每张各有自己的当前颜色，命中的各 ×3 相乘；三张同色时每颗 ×27'),
 'C73': dict(new={'additivePerPoolRed100': 100}, rule='留池红骰算进最大红组不变；每颗被它算进红组的留池红骰加成 +1（条件、颜色的读法与算进红组的那一步相同）。', three='与一张相同'),
 'C93': dict(set={'dieContributionMultiplier': PER_DIE_EXCEPTION}, rule='卡面数字低于三张的 ×27，是 D12 在卡面数字上的例外（P6）。', three='每颗 ×27'),
 'C94': dict(new={'oppositePipMultiplier': 4}, rule='每颗提交骰计分加上对面点数的 4 倍；给回旋镖计数时，每颗未封印的提交骰算 4 次重复计分（一星算 1 次）。不算再计，回音壁不读它。',
             three='每颗加对面点数的 3 倍；回旋镖每颗计 3 次'),
 'C98': dict(set={'priceDelta': -4}, rule='最低价 1 不变。', three='−3'),
 'C110': dict(set={'itemsPerStage': 4}, rule='受道具栏空位限制。', three='3 个（受空位限制）'),
 'C111': dict(set={'giftChoices': 4, 'giftPicks': 4}, rule='每家商店附赠 4 个不同的道具，可以全部领取（受道具栏空位限制）。同时持有一星杂货郎时：候选数取各张里最大的，可领数 = 各张可领数之和，不超过候选数。', three='三选三'),
 'C112': dict(new={'cardsPerStage': 4}, rule='每关结算时至多获得 4 张随机常见卡，逐张发放：每张都要有空栏位、不超过卡牌总数、不是已持有的卡；最后一关不触发。',
              three='3 张（同样逐张受限）'),
 'C113': dict(set={'giftChoices': 4, 'giftPicks': 4}, rule='每家商店附赠 4 项骰面改造，可以全部领取。同时持有一星铁匠铺时同杂货郎。', three='三选三'),
 'C114': dict(set={'enchantsPerBoss': 4}, rule='每通过一个首领关，连做 4 次“随机 1 张可以附魔的其他卡获得 1 个附魔”，每次按当时的对象重新抽（主线的对象是没有附魔的卡，所以是 4 张不同的卡；无尽的对象是附魔未满的卡，同一张卡可以被抽到多次）；不给自己。',
              three='3 张'),
 'C115': dict(new={'passes': 4}, rule='每关结算时连做 4 遍；每一遍随机 3 个互不相同的骰面各得一项随机改造，各遍之间可以选到同一个面。', three='连做 3 遍'),
 'C116': dict(set={'dicePerBoss': 4}, rule='受永久骰上限 8 颗限制。', three='3 颗（受上限限制）'),
 'C117': dict(new={'allSubmittedDice': True}, rule='每次提交后，所有提交骰朝上的面永久镀金（一星只镀首尾两颗）。', three='与一张相同', compare='被镀金的骰面数'),
 'C118': dict(new={'allFaces': True}, rule='每次提交后，提交骰子的六个面都染成与朝上面同色（一星只染对面）。', three='与一张相同', compare='被染色的骰面数'),
 'C119': dict(set={'facesPerDie': 5}, rule='每次提交后，首尾两颗的其余五个面都变成朝上的点数（一星两面）。', three='与一张相同', compare='被改写的骰面数'),
 'C120': dict(new={'passes': 4}, rule='每关结算时连做 4 遍；每一遍都按当时的骰面重新挑最小的三个面。', three='连做 3 遍'),
 'C121': dict(new={'passes': 4}, rule='每关结算时连做 4 遍；每一遍都按当时的骰面重新挑最大的三个面。拔苗助长的各遍先于大事化小的各遍（与一星相同）。', three='连做 3 遍'),
 'C122': dict(new={'alsoOppositeFace': True}, rule='每次提交后，提交骰子朝上的面和它的对面都永久变成 5 点。', three='与一张相同', compare='被改写的骰面数'),
 'C123': dict(new={'alsoOppositeFace': True}, rule='每次提交后，朝上的面和它的对面各按“1→2，4、5→3，6→4”改写一次（各按自己冻结时的点数）。',
              three='同一个面连改三次：1→4，6→3，4、5→3', compare='被改写的骰面数（三张把 1 推到 4、把 6 推到 3，越过了这张卡要的 2、3 点，不算更强）'),
 'C124': dict(new={'weightToCap': True, 'perDieAddAtCap': 10}, rule='每次提交后，提交骰子朝上的面权重直接升到上限 5；计分时朝上那一面的权重（提交前的值）已是 5 的提交骰，每颗计分 +10。',
              three='+6，受上限 5 限制'),
 'C126': dict(new={'pipToMax': True, 'baseAddPerPoolDie': 10}, rule='每次提交后，每颗留池骰朝上的面永久变成 6 点；计分时每颗留池骰基础分 +10。', three='+6 点，受上限 6 限制'),
 'C127': dict(new={'allOtherDice': True}, rule='每次提交 2 颗以上时，第一颗朝上的面复制给其余每一颗提交骰（一星只给最后一颗）。', three='与一张相同', compare='被改写的骰面数'),
 'C131': dict(new={'uses': 4}, rule='首领关开始时解除本关的首领减益，可以用 4 次，第 4 次用完后自毁；已用次数记在这张卡上。持有多张替罪羊时仍只有最左边的一张出手。',
              three='3 次（每个首领关用掉最左边的一张）'),
 'C136': dict(set={'dicePerStage': 4}, new={'temporaryDiceCap': 4}, rule='持有钻石雇佣兵时临时骰上限按 4 颗算（原为 3）；骰子总数上限 10 不变。', three='3 颗（临时骰上限 3、总数上限 10）'),
 'C140': dict(new={'goldPerSale': 3}, rule='卖出卡牌时按全价回收（含附魔加价）；卖出不是在当前这家店里取得的卡时，每张再 +3 金币。卖出回收大王自己、卖出本店取得的卡都没有这 3 金币，所以买进再卖出仍然不赚。', three='与一张相同'),
 'C146': dict(new={'redGroupBonus': 2}, rule='提交骰里有红组时，红组数量按多 2 颗计算。多张锦上添红不叠加，取最大的一个加数。', three='与一张相同（多 1 颗）'),
 'C154': dict(set={'freeUnlocksPerHand': 2}, rule='多张回心转意不叠加，取最大的一个次数。', three='与一张相同（每手 1 次）'),
}
# ---- A / B class: notes where "three copies" is not simply 3x, or where code must know something ----------------------
NOTE = {
 'C03': dict(rule='“按红色计算”是开关，不随星级变。', three='再计 3 次；按红色计算与一张相同'),
 'C18': dict(rule='“算全红和全蓝”是开关，不随星级变。'),
 'C24': dict(rule='红色 1 点当红色 4 点是开关，不随星级变。'),
 'C34': dict(rule='概率点数按来源净值相加（大数致胜减小数出奇），封顶于非目标面的总概率；钻石算 100 点。', three='概率 +75 点（标准骰两张已到 100%）；每颗 +15'),
 'C35': dict(rule='同大数致胜。', three='概率 +75 点（标准骰两张已到 100%）；每颗 +15'),
 'C49': dict(rule='没有 5 点时得分 ×0.5，只乘一次（不随星级变）。', three='每颗 5 点加成 +4.5；没有 5 点时三张各乘一次，×0.125'),
 'C51': dict(rule='每家店只成长一次（与一星相同）。'),
 'C52': dict(rule='每通过一关，这张卡自己的基金 +12（一星 +3）；基金仍须是 3 的倍数。合成时三张的基金相加。'),
 'C97': dict(rule='每关最多 2 次不变。', three='每次 +9 金币，三张共用每关 2 次'),
 'C99': dict(rule='每关结算时持有的每张卡卖价 +4；钻石卡算 1 张。'),
 'C137': dict(rule='钻石只有一个明星点数（每关开始时抽一次）。验收比较时三张一星取与钻石相同的明星点数。', three='三张各抽各的明星点数；三张同点时 +6、再计 3 次'),
 'C141': dict(rule='倒计时仍是 4 关；读数 = 4 ×（一星读数）。'),
 'C147': dict(rule='第一颗提交骰的再计次数 = min(12, 4 × 留池骰数)。', three='每颗留池骰 +3.6；再计最多 9 次'),
 'C148': dict(rule='每剩 1 次投掷的加成 ×4；成长读数 ×4。'),
 'C135': dict(rule='每个道具的基础分 ×4；成长读数 ×4。'),
 'C160': dict(rule='仍是整手一笔基础分，基础分减半时只折一次。'),
 'C161': dict(rule='读数 ×4；数“别的卡成长”时钻石卡算 1 张。'),
 'C20': dict(rule='逐骰加分是骰子计分的一部分，会被再计重复。'),
 'C92': dict(rule='逐骰加分是骰子计分的一部分，会被再计重复。'),
}
# ---- U class ---------------------------------------------------------------------------------------------------------
def excess(m100, f):
    r = 100 + (Fraction(m100) - 100) * f
    assert r.denominator == 1, (m100, f)
    return int(r)

def round_half_up(x):
    x = Fraction(x); n = x.numerator // x.denominator
    return n + 1 if (x - n) * 2 >= 1 else n

U_RULE = {
 'C41': '一星的百变模仿只复制目标的一星技能（目标是钻石也读一星参数）；钻石模仿按目标的实际星级复制。模仿链上只要有一张一星模仿，这条链读一星参数。其余与一星相同（不复制附魔、共用目标的动态状态）。',
 'C53': '每次提交抽一个表里的位置（每个真实持有者一次，模仿共用同一个位置），各来源按自己读的星级查表：一星表 ×0.5、1、1、1.5、2、2、3、3、4，钻石表把第一格换成 ×1。',
 'C54': '钻石读数 = 1 + 1.5 ×（一星读数 − 1），即倍率 (3g − 100) / 200，g 为一星读数的百分数；成长规则不变。',
 'C58': '同连庄。', 'C100': '同连庄；卖出钻石卡时“被卖卡基础价”按 3 倍算。', 'C125': '同连庄。',
 'C142': '顺子里的骰子各再计 1 次不变。',
 'C158': '计入的重复计分次数最多 %d 次（一星与钻石相同）。' % C158_MAX_REPEATS,
 'C47': '×1.065 取整到配置精度为 ×1.07。钻石卡在“每持有 1 张卡”里算 1 张。',
 'C151': '加成部分 ×1.5，倍率超出 ×1 的部分 ×1.3。',
 'C09': '提交栏 −1 格不变。', 'C42': '每次提交后 15% 概率碎掉不变。', 'C101': '每关提交次数 −1 不变。', 'C138': '扣 2 金币不变。',
 'C157': '每少 1 颗的加数与上限同步放大；仍与配置的开局 5 颗比较。',
 'C86': '每多一种成对的点数再乘一次 ×2.3（一星 ×2）。',
}


def build(cfg):
    cards = {c['id']: c for c in cfg['controllers']}
    unique = list(cfg['shop']['uniqueControllerIds']) + [u for u in UNIQUE_ADDED if u not in cfg['shop']['uniqueControllerIds']]
    assert len(unique) == 29 and len(cards) == 153, (len(unique), len(cards))
    one_star_changes = {
        'C158': {'maxRepeatedScores': C158_MAX_REPEATS},
        'C151': dict(BLANK),
    }
    out = {}
    for cid, c in cards.items():
        p = dict(c['parameters']) if isinstance(c['parameters'], dict) else {}
        p.update(one_star_changes.get(cid, {}))
        rec = {'name': c['displayName'], 'rarity': c['rarity'], 'unique': cid in unique}
        s, new = {}, {}
        if cid in unique:
            rec['cls'] = 'U'
            for f in ('scoreMultiplier100', 'strictScoreMultiplier100', 'looseScoreMultiplier100', 'enhancedScoreMultiplier100', 'baseMultiplier100'):
                if f in p: s[f] = excess(p[f], Fraction(3, 2))
            if 'stepNumerator' in p:
                step = Fraction(p['stepNumerator'], p['stepDenominator']); n = 1 + (step - 1) * Fraction(13, 10)
                s['stepNumerator'], s['stepDenominator'] = n.numerator, n.denominator
            if cid == 'C158': s['echoMultiplier100'] = 115
            if cid == 'C159': s['perExtraPip100'] = 300
            if cid == 'C157': s['perMissingDie100'] = 150; s['maxScoreMultiplier100'] = 700
            if cid == 'C47': s['additivePerController100'] = 90; s['multiplierPerController100'] = round_half_up(Fraction(1065, 10))
            if cid == 'C151':
                s['additivePerEmptyOrdinarySlot100'] = round_half_up(Fraction(p['additivePerEmptyOrdinarySlot100']) * Fraction(3, 2))
                s['multiplierPerEmptyOrdinarySlot100'] = round_half_up(100 + (Fraction(p['multiplierPerEmptyOrdinarySlot100']) - 100) * Fraction(13, 10))
            if cid == 'C74': s['additiveBonus100'] = 600
            if cid == 'C53': s['factorUnits2'] = [2, 2, 2, 3, 4, 4, 6, 6, 8]
            if cid in UNIQUE_GROWTH: rec['growth'] = 'unique'
            if cid in U_RULE: rec['rule'] = U_RULE[cid]
        else:
            has_retrig = any(f in p for f in RETRIG)
            for f, v in p.items():
                if isinstance(v, bool) or not isinstance(v, int): continue
                if f in GROWTH_FIELDS: continue
                if f in VALUE: s[f] = v * K
                elif f in RETRIG: s[f] = v * K
            rec['cls'] = 'X' if cid in X else ('B' if has_retrig else 'A')
            if cid in GROWTH: rec['growth'] = K
            extra = X.get(cid) or NOTE.get(cid) or {}
            if cid in X:
                assert cid not in NOTE, cid
                s.update(extra.get('set', {})); new.update(extra.get('new', {}))
            if 'rule' in extra: rec['rule'] = extra['rule']
            rec['three'] = extra.get('three') or ('各项数值与成长读数为 3 倍' if cid in GROWTH else '各项数值为 3 倍' if not has_retrig else '再计次数与数值为 3 倍')
            if 'compare' in extra: rec['compare'] = extra['compare']
            assert s or new or 'growth' in rec or 'rule' in rec, cid
        if cid in one_star_changes: rec['oneStarChange'] = one_star_changes[cid]
        rec['oneStar'] = {f: p[f] for f in list(s.keys()) if f in p}
        rec['set'] = s
        if new: rec['new'] = new
        out[cid] = rec
    counts = {}
    for r in out.values(): counts[r['cls']] = counts.get(r['cls'], 0) + 1
    assert counts == {'A': 69, 'B': 15, 'U': 29, 'X': 40}, counts
    return {'source': 'tools/v116_diamond.py', 'baseConfigVersion': cfg['configVersion'], 'k': K, 'uniqueControllerIds': unique,
            'c158MaxRepeatedScores': C158_MAX_REPEATS, 'counts': counts, 'cards': out}


def fmt(v):
    return json.dumps(v, ensure_ascii=False, separators=(',', ':'))


def markdown(doc):
    L = ['# V1.1.6 钻石卡参数表（生成文件）', '',
         '由 `tools/v116_diamond.py` 生成，不要手改；机器可读的同一份数据在 [diamond_params.json](diamond_params.json)。本表是 [规则细则](RULES_DELTA.md) §7 的一部分，读法见那里。',
         '', '- “钻石参数”只列与一星不同的配置参数，写法是 `参数名: 一星值 → 钻石值`；“新参数”是只有钻石才读的参数。',
         '- “成长 ×4”：成长状态照一星的数累计，钻石读数 = 4 × 一星读数（规则细则 §2.3）。“成长（唯一）”：读数 = 1 + 1.5 ×（一星读数 − 1）。',
         '- “三张一星（现行）”是 p1.1.5 代码里三张同名一星卡同时持有的效果，逐张对代码核对过。', '']
    title = {'A': 'A 数值 ×4（%d 张）', 'B': 'B 再计 ×4（%d 张）', 'U': 'U 唯一卡（%d 张）', 'X': 'X 逐张设计（%d 张）'}
    for cls in 'UABX':
        ids = [k for k, v in doc['cards'].items() if v['cls'] == cls]
        L += ['## ' + title[cls] % len(ids), '']
        if cls == 'U':
            L += ['| 卡 | 钻石参数 | 规则补充 |', '| --- | --- | --- |']
        else:
            L += ['| 卡 | 钻石参数 | 规则补充 | 三张一星（现行） |', '| --- | --- | --- | --- |']
        for cid in ids:
            r = doc['cards'][cid]; parts = []
            if 'oneStarChange' in r: parts.append('本版一星改动 `' + fmt(r['oneStarChange']) + '`')
            for f, v in r['set'].items(): parts.append('`%s: %s → %s`' % (f, fmt(r['oneStar'].get(f, '无')), fmt(v)))
            for f, v in r.get('new', {}).items(): parts.append('新参数 `%s: %s`' % (f, fmt(v)))
            if r.get('growth') == 'unique': parts.append('成长（唯一）')
            elif 'growth' in r: parts.append('成长 ×%d' % r['growth'])
            rule = r.get('rule', '') + (' 比较口径：' + r['compare'] + '。' if 'compare' in r else '')
            row = '| %s %s | %s | %s |' % (cid, r['name'], '；'.join(parts) or '—', rule or '—')
            if cls != 'U': row += ' %s |' % r['three']
            L.append(row)
        L.append('')
    return '\n'.join(L)


def main():
    import v113_config, v115_config          # the p1.1.5 configuration as its generator reproduces it (not the active game file)
    cfg, _ = v115_config.build(); raw = v113_config.render(cfg).encode('utf-8')
    doc = build(cfg); doc['baseConfigSha256'] = hashlib.sha256(raw).hexdigest()
    js = json.dumps(doc, ensure_ascii=False, indent=1) + '\n'; md = markdown(doc)
    if '--check' in sys.argv:
        ok = all(os.path.exists(p) and io.open(p, encoding='utf-8', newline='').read() == t for p, t in ((OUT_JSON, js), (OUT_MD, md)))
        print('diamond params: ' + ('up to date' if ok else 'OUT OF DATE')); sys.exit(0 if ok else 1)
    for p, t in ((OUT_JSON, js), (OUT_MD, md)): io.open(p, 'w', encoding='utf-8', newline='\n').write(t)
    print('wrote', os.path.relpath(OUT_JSON, REPO), os.path.relpath(OUT_MD, REPO), doc['counts'])


if __name__ == '__main__':
    main()
