# W0 trial (V1.1.6): builds the parameter overlay a 2-star (diamond) card reads instead of its 1-star parameters.
# Output: diamond_overlay_k<K>.json  {cardId: {"cls": "A|B|U|X", "set": {field: value}, "code": [notes for effects that need code]}}
# Source of the 1-star numbers: the repo config (p1.1.5). Rules: docs/specs/v116/DEV_PLAN.md section 4.2 + DIAMOND_TABLE.md.
# Usage: python diamond_overlay.py [K=4] [KR=K]   (K scales values, KR scales retrigger counts)
import json, sys, io, os, hashlib
from fractions import Fraction
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, '..', '..', '..', '..'))
raw = open(os.path.join(REPO, 'DicePrototype', 'Assets', 'Game', 'Data', 'P0Config.json'), 'rb').read()
cfg = json.loads(raw.decode('utf-8'))
K = Fraction(sys.argv[1]) if len(sys.argv) > 1 else Fraction(4)
KR = Fraction(sys.argv[2]) if len(sys.argv) > 2 else K

UNIQUE = set(cfg['shop']['uniqueControllerIds']) | {'C74', 'C82', 'C86', 'C149'}
# value fields that scale by K on ordinary (non-unique) cards
VALUE = {'goldPerValidSubmission', 'baseAddPerDistinctPip', 'perDieAdd', 'oddPerDieAdd', 'minOneAdd100', 'minTwoAdd100',
         'baseAddPerDistinctPairedPip', 'additiveBonus100', 'probabilityPointsPerSource', 'baseAddPerFrozenGold',
         'baseAddPerEmptySubmitSlot', 'additivePerFive100', 'baseAdd', 'sellPriceAddPerSuccessfulStageFinalize',
         'cardChangeEvent', 'additivePerPermanentDie100', 'baseAddPerPoolDie', 'poolPipSumMultiplier', 'baseAddPerExtraRoll',
         'baseAddPerPair', 'goldPerStage', 'interestPrincipalAdd', 'goldPerTrigger', 'saleBonusPerStage', 'baseAddPerPip',
         'goldPerBoss', 'goldPerPressure', 'baseAddPerItem', 'additivePerMatch100', 'additivePerGoldStep100',
         'initialAdditive100', 'decayPerClear100', 'additivePerPoolDie100', 'additivePerUnusedRoll100',
         'additivePerPreviousSubmit100', 'additivePerCommon100', 'baseAddPerRetrigger', 'growthStart', 'growthEvent'}
RETRIG = {'retriggers', 'evenRetriggers', 'retriggersPerPoolDie', 'maxRetriggers'}
# X cards whose diamond is a pure parameter change (DIAMOND_TABLE.md); everything else in X needs code (see CODE)
X_SET = {
 'C05': {'rollGrant': 12}, 'C21': {'capacityDelta': 3}, 'C22': {'capacityDelta': 3}, 'C29': {'lengthReductionPerSource': 3},
 'C43': {'levelAddPerSource': 4}, 'C98': {'priceDelta': -4}, 'C110': {'itemsPerStage': 4},
 'C111': {'giftChoices': 4, 'giftPicks': 4}, 'C113': {'giftChoices': 4, 'giftPicks': 4}, 'C114': {'enchantsPerBoss': 4},
 'C115': {'facesPerStage': 12}, 'C116': {'dicePerBoss': 4}, 'C136': {'dicePerStage': 4}, 'C154': {'freeUnlocksPerHand': 4},
 'C36': {'delta': 3}, 'C37': {'delta': -3}, 'C119': {'facesPerDie': 5},
}
CODE = {
 'C07': 'first submit of the stage with >=2 dice and first two pips different: every other submitted die becomes a copy of die 0',
 'C12': 'odd pips +1 as today, and each such die gets perDieAdd 20',
 'C15': 'a blue die next to a red die on either side (not both) is dyed red',
 'C21': 'also: every submitted die perDieAdd 5', 'C22': 'also: every submitted die perDieAdd 10',
 'C25': 'also: red group size counts as +1', 'C26': 'requiredDice 1 or 2',
 'C29': 'also: additive +3.00 when a straight scores',
 'C36': 'all submitted dice instead of the first three', 'C37': 'all submitted dice instead of the first three',
 'C38': 'all submitted dice instead of first and last', 'C73': 'also: additive +1.00 per pool red die',
 'C112': '4 random common cards per stage (still never a card already held, still needs empty slots)',
 'C117': 'all submitted dice instead of first and last', 'C118': 'all six faces instead of the opposite face',
 'C119': 'first and last die: all other faces become the up pip',
 'C120': 'do the round 4 times', 'C121': 'do the round 4 times', 'C122': 'up face and its opposite face become 5',
 'C123': 'rewrite the up face and its opposite face', 'C124': 'up face weight straight to the cap 5; a weight-5 face scored up gives that die +10',
 'C126': 'pool dice up face becomes 6; base +10 per pool die', 'C127': 'copy die 0 up face to every other submitted die',
 'C131': 'removes the boss modifier 4 times before destroying itself', 'C136': 'temporary dice cap counts as 4 while held',
 'C140': 'each sale +3 gold on top of full price', 'C146': 'red group size counts as +4 instead of +1',
 'C45': 'UNDECIDED (plan N1): candidates x9 / x27 / x30 per matching die, or unique with x4',
 'C93': 'UNDECIDED (plan N1): candidates x9 / x27 / x30 per matching die, or unique with x4',
 'C94': 'adds 4 x the opposite face pip instead of 1 x (no parameter exists today)',
 'C41': 'a 1-star mimic copies the 1-star ability of its target; a diamond mimic copies the target at its real star',
 'C53': 'factor table without the x0.5 entry',
 'C54': 'reading = 1 + 1.5 x (1-star reading - 1); growth rules unchanged', 'C58': 'same as C54', 'C100': 'same as C54', 'C125': 'same as C54',
}

def scale_int(v, k):
    r = Fraction(v) * k
    return int(r) if r.denominator == 1 else float(r)

def excess(m100, f):          # 100-based multiplier: keep x1, scale the part above it
    r = 100 + (Fraction(m100) - 100) * f
    return int(r) if r.denominator == 1 else float(r)

out = {}
for c in cfg['controllers']:
    cid, p = c['id'], c['parameters'] if isinstance(c['parameters'], dict) else {}
    s = {}
    if cid in UNIQUE:
        cls = 'U'
        for f in ('scoreMultiplier100', 'strictScoreMultiplier100', 'looseScoreMultiplier100', 'enhancedScoreMultiplier100', 'baseMultiplier100'):
            if f in p: s[f] = excess(p[f], Fraction(3, 2))
        if 'stepNumerator' in p:                      # per-step multiplier: excess x1.3
            step = Fraction(p['stepNumerator'], p['stepDenominator'])
            n = 1 + (step - 1) * Fraction(13, 10)
            s['stepNumerator'], s['stepDenominator'] = n.numerator, n.denominator
        if cid == 'C158': s['echoMultiplier100'] = 115                        # 1.12 -> 1.156, written as 1.15
        if cid == 'C159': s['perExtraPip100'] = 300
        if cid == 'C157': s['perMissingDie100'] = 150; s['maxScoreMultiplier100'] = 700
        if cid == 'C47': s['additivePerController100'] = 90; s['multiplierPerController100'] = 106.5
        if cid == 'C151': s['additivePerEmptyOrdinarySlot100'] = 187.5; s['multiplierPerEmptyOrdinarySlot100'] = 132.5
        if cid == 'C74': s['additiveBonus100'] = 600
        if cid == 'C53': s['factorUnits2'] = [2, 2, 2, 3, 4, 4, 6, 6, 8]
    else:
        has_retrig = any(f in p for f in RETRIG)
        for f, v in p.items():
            if isinstance(v, bool) or not isinstance(v, (int, float)): continue
            if f in VALUE and not (f in ('growthStart', 'growthEvent') and p.get('growthKind') == 'multiplier'):
                s[f] = scale_int(v, K)
            elif f in RETRIG:
                s[f] = scale_int(v, KR)
        cls = 'B' if has_retrig else 'A'
        if cid in X_SET or (cid in CODE and not s):
            cls = 'X'
        if cid in X_SET: s.update(X_SET[cid])
        if cid in ('C36', 'C37', 'C12', 'C24'):       # these keep their own tables
            pass
    out[cid] = {'cls': cls, 'name': c['displayName'], 'set': s}
    if cid in CODE: out[cid]['code'] = CODE[cid]
# sanity: every non-unique card must change something
empty = [k for k, v in out.items() if not v['set'] and 'code' not in v]
assert not empty, empty
name = 'diamond_overlay_k%s%s.json' % (str(K).replace('/', '_'), '' if KR == K else '_kr' + str(KR).replace('/', '_'))
doc = {'config': cfg['configVersion'] if 'configVersion' in cfg else None, 'configSha256': hashlib.sha256(raw).hexdigest(),
       'K': float(K), 'KR': float(KR), 'cards': out}
io.open(os.path.join(HERE, name), 'w', encoding='utf-8', newline='\n').write(json.dumps(doc, ensure_ascii=False, indent=1))
from collections import Counter
sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
print(name, dict(Counter(v['cls'] for v in out.values())), 'needs code:', len([1 for v in out.values() if 'code' in v]))
for k in ('C46', 'C08', 'C20', 'C64', 'C147', 'C87', 'C103', 'C141', 'C96', 'C24', 'C34', 'C01'):
    print(k, out[k]['name'], out[k]['set'])
