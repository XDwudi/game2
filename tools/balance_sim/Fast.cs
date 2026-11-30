// Fast planning model. Build.Score() mirrors Core/Rules/ScoreCalculator.Evaluate with doubles instead of BigInteger so
// a hand policy can evaluate millions of submissions. `verify` mode checks it against the real calculator.
// p0.9.0: all 100 controllers, pool dice, rolls used, submissions left, permanent dice count, die facts
// (face texture, mono-colour, mono-pip, opposite pip), retriggers, hand multiplier adds, growth and the C73 red merge.
// p1.0.0: all 150 controllers, the scoring effects of boss modifiers (ModFx), controllers disabled for the stage,
// blue wave, the item multiplier, stage kind, inventory size, empty ordinary slots, hands already used in the stage.
// p1.1.0: independent same-name instances, source-identity trigger coverage, and independent C53 owner draws
// with correlated mimics (both frozen outcomes and their planning expectation).
// p1.1.1 (docs/specs/v111/RULES_DELTA.md section 2): score = B x H x R x (1 + A) x M x G. Colours, gold faces, the
// additive cards, the additive growth cards and the score enchantment add to A (hundredths); the multiplier cards,
// the multiplier growth cards and C49 without a 5 multiply M. A growth card is worth start + catch-up + grown part,
// the grown part at half (rounded down) under GrowthHalf. C137 reads the star pip of each source, C156 the frozen
// stage score and target. C90 / C128 / C145 are gone, C154 never scores, C155 / C156 are new. Glass breaks after a
// submission (15% per submitted glass die), never on a roll.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using DiceCraft.Core;

public struct Rng
{
    public ulong s;
    public Rng(ulong seed) { s = (seed + 1) * 0x9E3779B97F4A7C15UL; if (s == 0) s = 0x1234567UL; Next(); Next(); }
    public ulong Next() { s ^= s >> 12; s ^= s << 25; s ^= s >> 27; return s * 0x2545F4914F6CDD1DUL; }
    public double NextDouble() => (Next() >> 11) * (1.0 / 9007199254740992.0);
    public int NextInt(int n) => (int)(NextDouble() * n);
}

/// <summary>Set of abilities with at least one triggered source (C01..C156). This is a coverage summary,
/// never a source count: same-name copies and mimics are counted separately by Build.</summary>
public struct HitSet
{
    ulong a, b, c;
    public void Set(int i) { if (i < 64) a |= 1UL << i; else if (i < 128) b |= 1UL << (i - 64); else c |= 1UL << (i - 128); }
    public bool Has(int i) => i < 64 ? (a >> i & 1UL) != 0 : i < 128 ? (b >> (i - 64) & 1UL) != 0 : (c >> (i - 128) & 1UL) != 0;
}

public sealed class FDie
{
    public string id;
    public int[] pip = new int[6], opp = new int[6]; public bool[] red = new bool[6], gold = new bool[6], tex = new bool[6];
    public double[] cdf = new double[6];
    public bool glass, temp, monoColor, monoPip; public int six;
}

/// <summary>One frozen submission in the fast model's terms: the ordered submitted dice plus the hand context.</summary>
public sealed class Sub
{
    public int n;
    public readonly int[] pip = new int[12], six = new int[12], opp = new int[12];
    public readonly bool[] red = new bool[12], gold = new bool[12], glass = new bool[12], tex = new bool[12], monoC = new bool[12], monoP = new bool[12], temp = new bool[12];
    /// <summary>Rolls left / rolls thrown this hand.</summary>
    public int rolls, rollsUsed = 1;
    /// <summary>Pool dice (rolled, alive, not submitted): count, pip sum, how many show C71's pip, how many show a red face.</summary>
    public int poolN, poolSum, poolHot, poolRed;
    public void Put(int k, FDie d, int f)
    {
        pip[k] = d.pip[f]; red[k] = d.red[f]; gold[k] = d.gold[f]; glass[k] = d.glass; six[k] = d.six; opp[k] = d.opp[f]; tex[k] = d.tex[f]; monoC[k] = d.monoColor; monoP[k] = d.monoPip; temp[k] = d.temp;
    }
    public void SetPool(FDie[] dice, int[] face, int mask, int hotPip)
    {
        poolN = poolSum = poolHot = poolRed = 0;
        for (int i = 0; mask != 0; i++, mask >>= 1)
        {
            if ((mask & 1) == 0) continue;
            var d = dice[i]; int f = face[i], v = d.pip[f];
            poolN++; poolSum += v; if (v == hotPip) poolHot++; if (d.red[f]) poolRed++;
        }
    }
}

/// <summary>p1.0.0: the effects of one boss modifier as flags. Scoring effects are applied by Build.Score; the
/// session effects are only read by the bot (NoItems, the toll, ...). None = no modifier in force.
/// p1.1.2 (docs/specs/v112/RULES_DELTA.md 3-4): SealHighest, LevelsDown, MultiplierHalf, BaseAddHalf and PipFlip score;
/// TollPerRoll, DisableRandomPerHand and BestHandOnly are session effects. The 14 retired codes are gone.</summary>
public sealed class ModFx
{
    public static readonly ModFx None = new ModFx();
    public string id;
    public bool sealOdd, sealHigh, sealRed, sealHighest, sealAlt, smallHands, noRepeat, handHalf, zeroLevels, noRed, noBlue, firstHalf, laterHalf, growthHalf, silence;
    /// <summary>p1.1.2 scoring effects: levels read this many lower; card factors above 1 halved; base adds halved; pips flipped.</summary>
    public int levelsDown; public bool multHalf, baseHalf, pipFlip;
    /// <summary>valueSeal: a seal that depends on the die (pip or colour); posSeal: a seal that depends on the slot.</summary>
    public bool valueSeal, posSeal;
    /// <summary>p1.1.2 BestHandOnly (RULES_DELTA 4.6): the stage score is the best single hand of the stage, not the sum.</summary>
    public bool noItems, bestHandOnly;
    /// <summary>p1.1.2 session effects: gold per roll after the first of a hand; cards disabled at random per hand.</summary>
    public int toll, randomDisable;
    public int targetPercent = 100;
    public static readonly string[] ScoringEffects = { "SealOdd", "SealHigh", "SealRed", "SealHighest", "SealAlternate", "SmallHandsOnly", "NoRepeatHand", "HandHalf", "ZeroLevels", "LevelsDown", "NoRed", "NoBlue", "FirstHalf", "LaterHalf", "GrowthHalf", "EnchantSilence", "MultiplierHalf", "BaseAddHalf", "PipFlip" };
    public static ModFx Of(BossModifierDefinition m)
    {
        var f = new ModFx { id = m.id };
        foreach (string e in m.effects)
            switch (e)
            {
                case "SealOdd": f.sealOdd = true; break; case "SealHigh": f.sealHigh = true; break; case "SealRed": f.sealRed = true; break;
                case "SealHighest": f.sealHighest = true; break; case "SealAlternate": f.sealAlt = true; break;
                case "SmallHandsOnly": f.smallHands = true; break; case "NoRepeatHand": f.noRepeat = true; break; case "HandHalf": f.handHalf = true; break;
                case "ZeroLevels": f.zeroLevels = true; break; case "LevelsDown": f.levelsDown = m.amount; break; case "NoRed": f.noRed = true; break; case "NoBlue": f.noBlue = true; break;
                case "FirstHalf": f.firstHalf = true; break; case "LaterHalf": f.laterHalf = true; break;
                case "GrowthHalf": f.growthHalf = true; break; case "EnchantSilence": f.silence = true; break;
                case "MultiplierHalf": f.multHalf = true; break; case "BaseAddHalf": f.baseHalf = true; break; case "PipFlip": f.pipFlip = true; break;
                case "NoItems": f.noItems = true; break; case "TollPerRoll": f.toll = m.amount; break; case "DisableRandomPerHand": f.randomDisable = m.amount; break;
                case "BestHandOnly": f.bestHandOnly = true; break;
                case "TargetPercent": f.targetPercent = m.amount; break;
                case "RollsDelta": case "RollsFixed": case "SubmissionsDelta": case "CapacityDelta": break;   // budgets: read through StageRules
                default: throw new NotSupportedException("Unknown boss modifier effect: " + e);
            }
        f.valueSeal = f.sealOdd || f.sealHigh || f.sealRed; f.posSeal = f.sealAlt;
        return f;
    }
    /// <summary>MultiplierHalf (RULES_DELTA 4.5): a factor above 1 is read as 1 + (f - 1) / 2.</summary>
    public static double Half(double f) => f > 1 ? (f + 1) / 2 : f;
}

/// <summary>A stage the build is valued for without being inside it (stage select, shop): the boss modifier, the
/// controllers it disables, whether it is a boss stage, and optionally the budgets the session quotes.</summary>
public sealed class StageCtx
{
    public string modifierId; public string[] disabled = Array.Empty<string>(); public bool boss;
    public int capacity = -1, rolls = -1, submissions = -1;
    /// <summary>p1.1.1: the effective target of that stage (C156 compares the stage score with it); -1 = its normal target.</summary>
    public double target = -1;
    public string Key => (modifierId ?? "-") + (boss ? "B" : "n") + (disabled == null ? "?" : string.Join(",", disabled)) + "/" + capacity + "/" + rolls + "/" + submissions + "/" + target.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
}

public sealed class Params
{
    public const int N = 159; // p1.1.3: C157 and C158
    public readonly GameConfig cfg;
    public readonly int[] hBase = new int[13], hInc = new int[13], hPri = new int[13];
    public readonly string[] hId = new string[13];
    public readonly Dictionary<string, int> hIndex = new Dictionary<string, int>();
    public readonly int PAIR, TWO_PAIR, TRIPS, FULL, THREE_PAIR, QUADS, TWO_TRIPS, FIVE, FOUR_PAIR, SIX, SEVEN, EIGHT, STRAIGHT;
    public readonly int blueBase, blueInc, redBase, redInc;
    public readonly int[] redTable = new int[9];
    /// <summary>mult[a]: the fixed factor of a multiplier card (scoreMultiplier100 / 100), 0 for every other card.
    /// add100[a]: the fixed additive bonus of an additive card in hundredths, 0 for every other card.</summary>
    public readonly double[] mult = new double[N]; public readonly int[] add100 = new int[N];
    /// <summary>Abilities with a fixed factor / a fixed bonus (C103, C155 and the per-count cards are handled apart).</summary>
    public readonly int[] FixedMul, FixedAdd;
    /// <summary>Growth cards by kind (section 5): multiplier (x value / 100), additive (+ value / 100), base (+ value points).</summary>
    public static readonly int[] GrowthMul = { 54, 58, 100, 125 }, GrowthAddi = { 51, 56, 57, 60, 61, 129, 132, 134 }, GrowthBase = { 55, 59, 62 };
    /// <summary>Per ability: 0 = no growth, 1 = additive, 2 = base, 3 = multiplier; the configured start and event.</summary>
    public readonly int[] gKind = new int[N], gStart = new int[N], gEvent = new int[N];
    public readonly int catchAdd, catchBase, catchMul;
    public readonly bool[] unique = new bool[N], cultivation = new bool[N];
    public readonly double c53mean; public readonly int[] c53units;
    public readonly int p3idx, p6min, p10pip, p10add, p11c2, p11c3, p12add, p13add, p17add, p19one, p19two, p20pip, p20add, p24from, p24to, p27add, p28min, p29len, p30min, p31min, p32d, p33min, p33diff, p39add, p44add, p45mult, p47add, p48add, p49add, p50add, enchBase, enchAdd, unusedRoll, glassMult, goldAdd, minStraight;
    public readonly double p49half;
    public readonly bool[] p17 = new bool[9], p66 = new bool[9], p67 = new bool[9];
    public readonly double glassBreak;
    // p0.9.0
    public readonly int p63add, p64idx, p64r, p65r, p66r, p67r, p68r, p69r, p70add, p71pip, p72mul, p75max, p76add, p80sum, p80add, p82mask, p86mask, p84add, p84min, p85add, p85min, p87min, p88min, p91min, p92add, p93mult, p103max, p103strictMax;
    public readonly double p71step, p87step, p89step, p103strict, p103loose;
    // p1.0.0
    public readonly int p104min, p106min, p107add, p108idx, p108add, p109r, p109min, p127min, p135add, p137add, p138cost, p139gold, p139add, p141init, p141decay, p143r, p143req, p147add, p148add, p149req, p150add, p151add, p152add, p153ord, redCap;
    // p1.1.1
    public readonly int p155fours, p155ones, p156div;
    public readonly double p155mult, p155strong;
    // p1.1.3 (docs/specs/v113/RULES_DELTA.md 6): C142's straight retriggers, C69's red-group gate, C65 without a full bar,
    // the multiplying halves of C47 and C151, C157 and C158.
    public readonly int p142r, p69min, p157base, p157per, p157max, initialDice;
    public readonly bool p65full;
    public readonly double p47mult, p151mult, p158echo;
    /// <summary>isCommon[a]: controller Ca has the rarity that C152 counts.</summary>
    public readonly bool[] isCommon = new bool[N];
    readonly Dictionary<string, ModFx> fx = new Dictionary<string, ModFx>(StringComparer.Ordinal);
    public ModFx Fx(string modifierId) => string.IsNullOrEmpty(modifierId) ? ModFx.None : fx[modifierId];
    public static string Cid(int a) => "C" + a.ToString("D2");
    public Params(GameConfig c)
    {
        cfg = c;
        for (int i = 0; i < 13; i++) { var h = c.handDefinitions[i]; hId[i] = h.id; hIndex[h.id] = i; hBase[i] = h.baseMult100; hInc[i] = h.incrementPerLevel100; hPri[i] = h.structuralPriority; }
        PAIR = hIndex["pair"]; TWO_PAIR = hIndex["two_pair"]; TRIPS = hIndex["trips"]; FULL = hIndex["full_house"]; THREE_PAIR = hIndex["three_pair"]; QUADS = hIndex["quads"]; TWO_TRIPS = hIndex["two_trips"];
        FIVE = hIndex["five_kind"]; FOUR_PAIR = hIndex["four_pair"]; SIX = hIndex["six_kind"]; SEVEN = hIndex["seven_kind"]; EIGHT = hIndex["eight_kind"]; STRAIGHT = hIndex["straight"];
        var b = c.Color("all_blue"); var r = c.Color("all_red"); blueBase = b.baseAdd100; blueInc = b.addPerLevel100; redBase = r.baseAdd100; redInc = r.addPerLevel100;
        foreach (var rr in c.redRewards) redTable[rr.count] = rr.factor100;
        redCap = c.debug.redGroupCapForExperiments; if (redCap > 8) throw new NotSupportedException("Fast scorer assumes a red reward table of at most 8.");
        Func<int, ControllerParameters> p = id => c.Controller(Cid(id)).parameters;
        // Fixed factors and fixed bonuses straight from the configuration, exactly as ScoreCalculator's default
        // branches read them. The cards with their own formula are listed here and handled one by one in Score.
        var ownFactor = new HashSet<int> { 47, 49, 53, 71, 87, 89, 103, 151, 155, 157, 158 }; var ownBonus = new HashSet<int> { 19, 47, 49, 63, 137, 139, 141, 147, 148, 150, 151, 152 };
        var fm = new List<int>(); var fa = new List<int>();
        foreach (var d in c.controllers)
        {
            int a = int.Parse(d.id.Substring(1)); var q = d.parameters;
            gKind[a] = ControllerRules.IsGrowthAdditive(d.id) ? 1 : ControllerRules.IsGrowthBase(d.id) ? 2 : ControllerRules.IsGrowthMultiplier(d.id) ? 3 : 0;
            if (gKind[a] != 0) { gStart[a] = q.growthStart; gEvent[a] = q.growthEvent; }
            unique[a] = ControllerRules.IsUniqueController(d.id, c); cultivation[a] = d.isCultivation;
            if (gKind[a] == 0 && !ownFactor.Contains(a) && q.scoreMultiplier100 > 0) { mult[a] = q.scoreMultiplier100 / 100.0; fm.Add(a); }
            if (gKind[a] != 1 && !ownBonus.Contains(a) && q.additiveBonus100 != 0) { add100[a] = q.additiveBonus100; fa.Add(a); }
        }
        FixedMul = fm.ToArray(); FixedAdd = fa.ToArray();
        if (!GrowthMul.All(a => gKind[a] == 3) || !GrowthAddi.All(a => gKind[a] == 1) || !GrowthBase.All(a => gKind[a] == 2) || gKind.Count(k => k != 0) != GrowthMul.Length + GrowthAddi.Length + GrowthBase.Length)
            throw new NotSupportedException("Fast scorer's growth card lists differ from ControllerRules.");
        catchAdd = c.growthCatchupPerCycle.additive; catchBase = c.growthCatchupPerCycle.@base; catchMul = c.growthCatchupPerCycle.multiplier;
        c53units = p(53).factorUnits2; c53mean = c53units.Average() / 2.0;
        p3idx = p(3).index; p6min = p(6).minDistinct; p10pip = p(10).pip; p10add = p(10).perDieAdd; p11c2 = p(11).requiredCounts.pip2; p11c3 = p(11).requiredCounts.pip3; p12add = p(12).oddToEvenAdd; p13add = p(13).oddPerDieAdd;
        p17add = p(17).perDieAdd; foreach (int v in p(17).pips) p17[v] = true; p19one = p(19).minOneAdd100; p19two = p(19).minTwoAdd100; p20pip = p(20).lastActualCapacitySlotPip; p20add = p(20).perDieAdd;
        p24from = p(24).redGroupKeyFrom; p24to = p(24).redGroupKeyTo; p27add = p(27).baseAddPerDistinctPairedPip; p28min = p(28).minDistinctPairs; p29len = p(29).minimumStraightLength; p30min = p(30).minSamePip; p31min = p(31).minSamePip;
        p32d = p(32).distinctPips; p33min = p(33).minDice; p33diff = p(33).firstMinusSecondAtLeast; p39add = p(39).perDieAdd; p44add = p(44).baseAddPerFrozenGold; p47add = p(47).additivePerController100; p45mult = p(45).matchingDieContributionMultiplier;
        p48add = p(48).baseAddPerEmptySubmitSlot; p49add = p(49).additivePerFive100; p49half = p(49).noFiveMultiplier100 / 100.0; p50add = p(50).baseAdd; enchBase = c.enchantRules.baseAdd; enchAdd = c.enchantRules.scoreAdd100; unusedRoll = c.bonusPerUnusedRoll;
        glassMult = c.glassContributionMultiplier; goldAdd = c.goldAdd100; minStraight = c.minStraightLength; glassBreak = c.glassBreakPercent / 100.0;
        if (p(39).effectiveColor != "blue") throw new NotSupportedException("Fast scorer assumes C39 counts blue dice.");
        if (p3idx != 0 || p(64).index != 0 || p(108).index != 0 || p(127).sourceIndex != 0) throw new NotSupportedException("Fast scorer assumes the first-die cards read index 0.");
        if (p(7).submissionOrdinal != 0 || p(7).requiredDice != 2 || p(7).sourceIndex != 0 || p(7).targetIndex != 1 || p(36).minDice != 2 || p(37).minDice != 2 || p(26).requiredDice != 1) throw new NotSupportedException("Fast scorer assumes the C07 / C26 / C36 / C37 trigger shapes.");
        p63add = p(63).additivePerPermanentDie100; p64idx = p(64).index; p64r = p(64).retriggers; p65r = p(65).retriggers; p66r = p(66).retriggers; p67r = p(67).retriggers; p68r = p(68).retriggers; p69r = p(69).retriggers;
        foreach (int v in p(66).pips) p66[v] = true; foreach (int v in p(67).pips) p67[v] = true;
        p70add = p(70).baseAddPerPoolDie; p71pip = p(71).pip; p71step = p(71).stepNumerator / (double)p(71).stepDenominator; p72mul = p(72).poolPipSumMultiplier;
        p75max = p(75).maxRollsUsed; p76add = p(76).baseAddPerExtraRoll; p80sum = p(80).pairSum; p80add = p(80).baseAddPerPair;
        foreach (string id in p(82).handIds) p82mask |= 1 << hIndex[id]; foreach (string id in p(86).handIds) p86mask |= 1 << hIndex[id];
        p84add = p(84).handMultAdd100; p84min = p(84).minSamePip; p85add = p(85).handMultAdd100; p85min = p(85).minSamePip;
        p87min = p(87).minSamePip; p87step = p(87).stepNumerator / (double)p(87).stepDenominator; p88min = p(88).minDice; p89step = p(89).stepNumerator / (double)p(89).stepDenominator;
        p91min = p(91).minDice; p92add = p(92).perDieAdd; p93mult = p(93).dieContributionMultiplier;
        p103loose = p(103).scoreMultiplier100 / 100.0; p103strict = p(103).strictScoreMultiplier100 / 100.0; p103max = p(103).maxOwnedPermanentDice; p103strictMax = p(103).strictMaxOwnedPermanentDice;
        // p1.0.0
        p104min = p(104).minDice; p106min = p(106).minDice; p107add = p(107).perDieAdd; p108idx = p(108).index; p108add = p(108).baseAddPerPip; p109r = p(109).retriggers; p109min = p(109).minDice;
        p127min = p(127).minDice; p135add = p(135).baseAddPerItem; p137add = p(137).additivePerMatch100; p138cost = p(138).goldCost;
        p139gold = p(139).goldPerStep; p139add = p(139).additivePerGoldStep100; p141init = p(141).initialAdditive100; p141decay = p(141).decayPerClear100;
        p143r = p(143).retriggers; p143req = p(143).requiredDice; p147add = p(147).additivePerPoolDie100; p148add = p(148).additivePerUnusedRoll100; p149req = p(149).requiredDice;
        p150add = p(150).additivePerPreviousSubmit100; p151add = p(151).additivePerEmptyOrdinarySlot100; p152add = p(152).additivePerCommon100; p153ord = p(153).submissionOrdinal;
        // p1.1.1
        p155fours = p(155).minFours; p155ones = p(155).minOnes; p155mult = p(155).scoreMultiplier100 / 100.0; p155strong = p(155).enhancedScoreMultiplier100 / 100.0; p156div = p(156).targetDivisor;
        // p1.1.3
        p142r = p(142).retriggers; p69min = p(69).minRedGroup; p65full = p(65).requireFullCapacity;
        p47mult = p(47).multiplierPerController100 / 100.0; p151mult = p(151).multiplierPerEmptyOrdinarySlot100 / 100.0;
        p157base = p(157).scoreMultiplier100; p157per = p(157).perMissingDie100; p157max = p(157).maxScoreMultiplier100; initialDice = c.initialDiceCount;
        p158echo = p(158).echoMultiplier100 / 100.0;
        foreach (var d in c.controllers) isCommon[int.Parse(d.id.Substring(1))] = d.rarity == p(152).rarity;
        foreach (var m in c.bossModifiers) fx[m.id] = ModFx.Of(m);
    }
}

public sealed class Build
{
    public Params P;
    public int[] cnt = new int[Params.N], eb = new int[Params.N], em = new int[Params.N];
    /// <summary>Growth cards, per ability over its sources (a mimic reads its target's value): the sum of the values
    /// for additive (hundredths) and base (points) cards, the product of value / 100 for multiplier cards.
    /// gHalf is the same with the grown part halved and rounded down per source (boss effect GrowthHalf).</summary>
    public double[] gFull = new double[Params.N], gHalf = new double[Params.N];
    /// <summary>C156: the stage score before this submission and the effective stage target.</summary>
    public double stageScore, stageTarget = 1;
    /// <summary>C137 sources in controller order: the star pip of the state owner (0 = none drawn) and the scoring
    /// enchant of the emitter (0 none, 1 base10, 2 mult2). Each source triggers on its own star pip.</summary>
    public byte[] star137 = Array.Empty<byte>(), e137 = Array.Empty<byte>();
    /// <summary>C137 sources whose star pip is not drawn yet because the build is valued outside its stage: the
    /// power estimate draws one per simulated stage (Runner.Power); Score itself reads star137 as it stands.</summary>
    public bool[] starOpen = Array.Empty<bool>();
    public int[] present = Array.Empty<int>();
    public int alive, capacity, ordinal, rollsPerHand, submissions, prev = -1;
    /// <summary>p1.1.2: the most rolls this hand can afford under TollPerRoll (int.MaxValue = no limit). The scorer does
    /// not read it.</summary>
    public int rollCap = int.MaxValue;
    /// <summary>p1.1.2 BaseAddHalf: per growth base card, the sum over its sources of floor(value / 2) (full / grown half).</summary>
    public double[] gBaseHalfFull = new double[Params.N], gBaseHalfHalf = new double[Params.N];
    /// <summary>p1.1.2 MultiplierHalf: per growth multiplier card, the product over its sources of the halved factor.</summary>
    public double[] gMulHalfFull = new double[Params.N], gMulHalfHalf = new double[Params.N];
    /// <summary>Owned permanent dice, and submissions left in the stage before the one being scored (1 = last chance).</summary>
    public int permDice, subsLeft = 99;
    public long wallet; public bool redWave, pos;
    public int[] handLv = new int[13]; public int blueLv, redLv;
    public FDie[] dice = Array.Empty<FDie>();
    public int c45Red, c45Blue;
    /// <summary>C53 product: expectation when planning, or exact product after SetRandomChoices.
    /// Independent real cards draw separately; mimics share their state owner's draw.</summary>
    public double c53Factor = 1;
    string[] c53Owners = Array.Empty<string>(); int[] c53OwnerCopies = Array.Empty<int>();
    string[] sourceIds = Array.Empty<string>(); int[] sourceAbilities = Array.Empty<int>();
    /// <summary>Triggered source positions, preserving distinct instance IDs even for the same ability.</summary>
    public ulong lastSourceHits;
    public HitSet lastHits; public int lastRedN, lastRedCount;
    /// <summary>Per-die value of the last Score call, in submission order. contrib = contribution before retriggers
    /// and before the positional seals (SealFirst / SealAlternate); full = contrib x (1 + retriggers that follow the
    /// die, not the slot). The order search places dice on slots with these.</summary>
    public readonly double[] contrib = new double[12], full = new double[12];
    /// <summary>True when submission order matters only through slot effects: retriggers of the first / last / middle
    /// die (C64, C65, C109) and the positional seals. Then dice are simply assigned to slots by value.</summary>
    public bool posSimple;
    // ---- p1.0.0 context ----
    /// <summary>The boss modifier in force (never null).</summary>
    public ModFx fx = ModFx.None;
    /// <summary>Stage kind is boss (C130); items held (C135); empty ordinary slots (C151); alive controllers of
    /// common rarity, disabled ones included (C152); primary hands already scored this stage as a bit mask (NoRepeatHand).</summary>
    public bool boss, blueWave; public int inventory, emptySlots, commons, usedHands, itemMult = 1;
    /// <summary>C141: sum over its sources of the bonus left, initial - stages survived x decay, in hundredths (never below 0).</summary>
    public double c141;
    /// <summary>C138 sources in controller order: 0 = no scoring enchant, 1 = base10, 2 = mult2. Only the first
    /// wallet / cost sources trigger, so their enchants cannot be pooled in eb / em.</summary>
    public byte[] e138 = Array.Empty<byte>();
    /// <summary>Chance that a submitted glass die breaks after the submission (section 7.3). Never on a roll.</summary>
    public double glassBreak;
    /// <summary>Face-growth cards are held, so equal-scoring submission orders are not equally good (see Planner.FinalEval).</summary>
    public bool growOrder, lowBuild;

    public static Build From(RunState s, Params P, bool inStage, bool large = false, bool small = false, StageCtx ctx = null)
    {
        var cfg = P.cfg; var b = new Build { P = P };
        bool started = inStage && s.stage != null && s.stage.started && !s.stage.settled;
        var bindings = started ? s.stage.mimicBindings : null;
        var all = s.controllers.ToArray();
        // The modifier and the controllers it disables: the running stage, or the stage described by ctx.
        string modifierId = ctx != null ? ctx.modifierId : started && !s.stage.modifierNullified ? s.stage.modifierId : null;
        // p1.1.2 (RULES_DELTA 4.4): inside a stage the cards of the stage list and of the current hand are disabled. The
        // stage budgets (capacity, submissions) were fixed on entry and only see the stage list; the hand's rolls see both.
        string[] stageDisabled = ctx != null ? ctx.disabled ?? Array.Empty<string>() : started ? s.stage.disabledControllerIds : Array.Empty<string>();
        string[] disabled = ctx == null && started && s.hand != null && s.hand.disabledControllerIds != null && s.hand.disabledControllerIds.Length > 0
            ? stageDisabled.Concat(s.hand.disabledControllerIds.Where(id => !stageDisabled.Contains(id))).ToArray() : stageDisabled;
        var rules = StageRules.For(cfg, modifierId, disabled); var budgetRules = StageRules.For(cfg, modifierId, stageDisabled);
        b.fx = P.Fx(modifierId);
        var sources = ControllerRules.ResolveSources(all, bindings, disabled);
        var activeSources = sources.Where(s => s.abilityId != null).ToArray();
        if (activeSources.Length > 64) throw new NotSupportedException("Fast scorer supports at most 64 active controller sources.");
        b.sourceIds = activeSources.Select(s => s.emitterId).ToArray();
        b.sourceAbilities = activeSources.Select(s => int.Parse(s.abilityId.Substring(1))).ToArray();
        var randomOwners = activeSources.Where(s => s.abilityId == "C53").GroupBy(s => s.stateOwnerId, StringComparer.Ordinal).ToArray();
        b.c53Owners = randomOwners.Select(g => g.Key).ToArray(); b.c53OwnerCopies = randomOwners.Select(g => g.Count()).ToArray();
        // E[X^k] for one owner copied k times; multiply across independent owners. Under MultiplierHalf every source's
        // factor is halved on its own (RULES_DELTA 4.5).
        foreach (int copies in b.c53OwnerCopies) b.c53Factor *= P.c53units.Average(u => PowI(b.fx.multHalf ? ModFx.Half(u / 2.0) : u / 2.0, copies));
        foreach (int a in Params.GrowthMul) { b.gFull[a] = 1; b.gHalf[a] = 1; b.gMulHalfFull[a] = 1; b.gMulHalfHalf[a] = 1; }
        var gold138 = new List<byte>(); var star = new List<byte>(); var ench137 = new List<byte>();
        foreach (var src in sources)
        {
            if (src.abilityId == null) continue;
            int a = int.Parse(src.abilityId.Substring(1)); b.cnt[a]++;
            byte enchant = (byte)(src.enchantmentId == "base10" ? 1 : src.enchantmentId == "mult2" ? 2 : 0);
            if (a == 138) gold138.Add(enchant);
            else if (a == 137) { star.Add((byte)src.state.starPip); ench137.Add(enchant); }
            else if (enchant == 1) b.eb[a]++; else if (enchant == 2) b.em[a]++;
            if (a == 45) { if (src.state.activeColor == "red") b.c45Red++; else b.c45Blue++; }
            if (a == 141) b.c141 += Math.Max(0, P.p141init - src.state.growth * P.p141decay);
            if (P.gKind[a] != 0)
            {
                long full = P.gStart[a] + src.state.growthCatchup + src.state.growth, half = P.gStart[a] + src.state.growthCatchup + src.state.growth / 2;
                if (P.gKind[a] == 3) { b.gFull[a] *= full / 100.0; b.gHalf[a] *= half / 100.0; b.gMulHalfFull[a] *= ModFx.Half(full / 100.0); b.gMulHalfHalf[a] *= ModFx.Half(half / 100.0); }
                else { b.gFull[a] += full; b.gHalf[a] += half; if (P.gKind[a] == 2) { b.gBaseHalfFull[a] += full / 2; b.gBaseHalfHalf[a] += half / 2; } }
            }
        }
        b.e138 = gold138.ToArray(); b.star137 = star.ToArray(); b.e137 = ench137.ToArray(); b.glassBreak = P.glassBreak;
        b.starOpen = b.star137.Select(pip => !started && pip == 0).ToArray();
        b.present = Enumerable.Range(1, Params.N - 1).Where(i => b.cnt[i] > 0).ToArray();
        b.alive = all.Count(c => c.alive);
        foreach (var c in all) if (c.alive && P.isCommon[int.Parse(c.definitionId.Substring(1))]) b.commons++;
        b.emptySlots = Math.Max(0, s.controllerSlots - ControllerRules.OrdinaryUsed(all, cfg));
        if (started) { b.stageScore = double.Parse(s.stage.score); b.stageTarget = double.Parse(s.stage.target); }
        b.inventory = s.inventory.Count;
        b.capacity = ctx != null && ctx.capacity > 0 ? ctx.capacity : started ? s.stage.capacity : ControllerRules.Capacity(all, cfg, false, bindings, budgetRules);
        b.rollsPerHand = ctx != null && ctx.rolls > 0 ? ctx.rolls : ControllerRules.RollBudget(all, cfg, started ? s.stage.stageRollBonus : 0, bindings, rules);
        b.submissions = ctx != null && ctx.submissions > 0 ? ctx.submissions : ControllerRules.SubmissionBudget(all, cfg, bindings, budgetRules);
        b.wallet = s.gold; b.ordinal = started ? s.stage.submissionOrdinal : 0;
        // Stage kind: the running stage, the stage being previewed, or (after settlement) the next one.
        int stageIndex = s.stage == null ? 0 : Math.Min(cfg.stages.Length - 1, s.stage.stageIndex + (s.stage.settled ? 1 : 0));
        b.boss = ctx != null ? ctx.boss : cfg.stages[stageIndex].stageKind == "boss";
        if (!started) { b.stageScore = 0; b.stageTarget = ctx != null && ctx.target > 0 ? ctx.target : double.Parse(cfg.stages[stageIndex].normalTarget, System.Globalization.CultureInfo.InvariantCulture); }
        if (started)
        {
            foreach (string id in s.stage.primaryHandsUsed) b.usedHands |= 1 << P.hIndex[id];
            if (s.hand != null) { b.redWave = s.hand.redWave; b.blueWave = s.hand.blueWave; b.itemMult = s.hand.doubleScore ? 2 : 1; }
        }
        b.prev = string.IsNullOrEmpty(s.previousPrimaryHandId) || s.previousPrimaryHandId == "scatter" ? -1 : P.hIndex[s.previousPrimaryHandId];
        foreach (var h in s.handLevels) b.handLv[P.hIndex[h.handId]] = h.level;
        foreach (var h in s.colorLevels) { if (h.handId == "all_blue") b.blueLv = h.level; else b.redLv = h.level; }
        b.SetOrderFlags();
        b.permDice = s.dice.Count(d => d.lifetime == "permanent");
        b.dice = s.dice.OrderBy(d => d.createdSerial).Select(d => MakeDie(d, cfg, large, small, b.cnt[34], b.cnt[35])).ToArray();
        // p1.1.2 PipFlip (RULES_DELTA 4.8): every face reads 7 - its pip, for the submission and the pool alike. The
        // printed facts (opposite pip, six-face sum, mono-pip, the probability units) stay as printed.
        if (b.fx.pipFlip) foreach (var d in b.dice) for (int k = 0; k < 6; k++) d.pip[k] = cfg.minPipValue + cfg.maxPipValue - d.pip[k];
        return b;
    }

    /// <summary>Which kinds of submission order effects this build has (call again after changing cnt or fx by hand).</summary>
    public void SetOrderFlags()
    {
        // Pattern cards: first-die colour, last slot, first-minus-second, rising run, alternating colours, reds first,
        // palindrome, +1 neighbours, first pip. Slot cards: retrigger the first / last / middle die, positional seals.
        int pattern = cnt[3] + cnt[20] + cnt[33] + cnt[40] + cnt[91] + cnt[104] + cnt[105] + cnt[106] + cnt[107] + cnt[108];
        bool slots = cnt[64] + cnt[65] + cnt[109] > 0 || fx.posSeal;
        pos = pattern > 0 || slots; posSimple = pos && pattern == 0;
        growOrder = cnt[117] + cnt[119] + cnt[127] > 0; lowBuild = cnt[10] + cnt[17] + cnt[66] > 0;
    }

    public static FDie MakeDie(DieInstance d, GameConfig cfg, bool large, bool small, int high, int low)
    {
        var faces = d.faces.OrderBy(f => f.faceId, StringComparer.Ordinal).ToArray();
        // Real probability units: face weights (p1.0.0, up to 5), textures, item buffs and the C34 / C35 shift.
        var units = ProbabilityCalculator.BuildUnits(faces, large, small, cfg, high, low);
        var f = new FDie { id = d.dieId, glass = d.isGlass, temp = d.lifetime != "permanent", six = faces.Sum(x => x.permanentPip) };
        f.monoColor = faces.All(x => x.baseColor == faces[0].baseColor); f.monoPip = faces.All(x => x.permanentPip == faces[0].permanentPip);
        double acc = 0;
        for (int i = 0; i < 6; i++)
        {
            f.pip[i] = faces[i].permanentPip; f.red[i] = faces[i].baseColor == "red"; f.gold[i] = faces[i].isGold; acc += units[i] / (double)cfg.probabilityUnits; f.cdf[i] = acc;
            f.tex[i] = !string.IsNullOrEmpty(faces[i].texture) && faces[i].texture != "none"; string oppId = cfg.Opposite(faces[i].faceId); f.opp[i] = faces.First(x => x.faceId == oppId).permanentPip;
        }
        f.cdf[5] = 1.0000001;
        return f;
    }

    static double PowI(double x, int e) { double r = 1; for (int k = 0; k < e; k++) r *= x; return r; }

    /// <summary>Freeze independently drawn C53 outcomes by state owner, matching ScoreCalculator.Evaluate.</summary>
    public void SetRandomChoices(IEnumerable<RandomMultiplierChoice> choices)
    {
        var byOwner = choices.ToDictionary(c => c.ownerInstanceId, c => c.units2, StringComparer.Ordinal);
        double product = 1;
        for (int i = 0; i < c53Owners.Length; i++)
        {
            if (!byOwner.TryGetValue(c53Owners[i], out int units)) throw new ArgumentException("Missing C53 outcome for " + c53Owners[i]);
            product *= PowI(fx.multHalf ? ModFx.Half(units / 2.0) : units / 2.0, c53OwnerCopies[i]);
        }
        c53Factor = product;
    }

    public IEnumerable<string> TriggeredSourceIds()
    {
        for (int i = 0; i < sourceIds.Length; i++) if ((lastSourceHits & (1UL << i)) != 0) yield return sourceIds[i];
    }

    /// <summary>Unfloored score of one submission; equals ScoreCalculator.Evaluate's scoreNumerator / scoreDenominator.</summary>
    public double Score(Sub h, out int primary)
    {
        var P = this.P; var cnt = this.cnt; var fx = this.fx; int n = h.n;
        // 1. Effective pips and colours: C12, C03, then the waves (they override C03; never both).
        Span<int> pip = stackalloc int[n]; Span<bool> red = stackalloc bool[n]; Span<int> c = stackalloc int[9]; c.Clear();
        bool has12 = cnt[12] > 0, changedOdd = false;
        for (int i = 0; i < n; i++) { int v = h.pip[i]; if (has12 && (v & 1) == 1) { v += P.p12add; changedOdd = true; } pip[i] = v; red[i] = h.red[i]; }
        if (cnt[3] > 0) red[P.p3idx] = true;
        if (redWave) red.Fill(true); else if (blueWave) red.Fill(false);
        int redN = 0, goldN = 0, minPip = 99; bool anyOdd = false, allOdd = true, anyLow = false, redOne = false, any66 = false, any67 = false, anyMonoC = false, anyMonoP = false;
        for (int i = 0; i < n; i++)
        {
            int v = pip[i]; c[v]++; if (v < minPip) minPip = v;
            if (red[i]) { redN++; if (v == P.p24from) redOne = true; }
            if ((v & 1) == 1) anyOdd = true; else allOdd = false;
            if (P.p17[v]) anyLow = true;
            if (P.p66[v]) any66 = true; if (P.p67[v]) any67 = true;
            if (h.gold[i]) goldN++; if (h.monoC[i]) anyMonoC = true; if (h.monoP[i]) anyMonoP = true;
        }
        // 2. Hands. SmallHandsOnly keeps pair / two pair / trips; NoStraight removes the straight; ZeroLevels zeroes levels.
        int distinct = 0, maxSame = 0, pairKinds = 0, trips = 0, run = 0, maxRun = 0; bool exactGroup = false;
        for (int v = 1; v <= 8; v++)
        {
            int k = c[v];
            if (k == 0) { run = 0; continue; }
            run++; if (run > maxRun) maxRun = run;
            distinct++; if (k > maxSame) maxSame = k; if (k >= 2) pairKinds++; if (k >= 3) trips++; if (k == P.p143req) exactGroup = true;
        }
        Span<int> mh = stackalloc int[13]; int nm = 0;
        if (maxSame >= 2) mh[nm++] = P.PAIR; if (pairKinds >= 2) mh[nm++] = P.TWO_PAIR; if (maxSame >= 3) mh[nm++] = P.TRIPS;
        if (!fx.smallHands)
        {
            if (trips >= 1 && pairKinds >= 2) mh[nm++] = P.FULL;
            if (pairKinds >= 3) mh[nm++] = P.THREE_PAIR; if (maxSame >= 4) mh[nm++] = P.QUADS; if (trips >= 2) mh[nm++] = P.TWO_TRIPS; if (maxSame >= 5) mh[nm++] = P.FIVE; if (pairKinds >= 4) mh[nm++] = P.FOUR_PAIR;
            if (maxSame >= 6) mh[nm++] = P.SIX; if (maxSame >= 7) mh[nm++] = P.SEVEN; if (maxSame >= 8) mh[nm++] = P.EIGHT;
        }
        // ZeroLevels reads every level as 0; p1.1.2 LevelsDown reads it `levelsDown` lower, never below 0.
        bool zero = fx.zeroLevels; int down = fx.levelsDown;
        int group = 0, bestPri = 0, matched = 0; primary = -1;
        for (int k = 0; k < nm; k++) { int hd = mh[k]; matched |= 1 << hd; int m = P.hBase[hd] + (zero ? 0 : P.hInc[hd] * Math.Max(0, handLv[hd] - down)); if (m > group) group = m; if (P.hPri[hd] > bestPri) { bestPri = P.hPri[hd]; primary = hd; } }
        int reqLen = cnt[29] > 0 ? P.p29len : P.minStraight;
        bool hasStraight = maxRun >= reqLen; int straight = 0;
        if (hasStraight) { int S = P.STRAIGHT; straight = P.hBase[S] + (zero ? 0 : P.hInc[S] * Math.Max(0, handLv[S] - down)); if (P.hPri[S] > bestPri) primary = S; }
        // Colour is an additive bonus (hundredths); NoRed / NoBlue clear only the matching bonus.
        int color = 0;
        if (redN == n) { if (!fx.noRed) color = P.redBase + (zero ? 0 : P.redInc * Math.Max(0, redLv - down)); }
        else if (redN == 0) { if (!fx.noBlue) color = P.blueBase + (zero ? 0 : P.blueInc * Math.Max(0, blueLv - down)); }

        // Pairs of dice whose pips add up to pairSum (each die used once).
        int sumPairs = 0;
        for (int a = 1; a * 2 <= P.p80sum && a <= 8; a++) { int o = P.p80sum - a; sumPairs += a == o ? c[a] / 2 : o <= 8 ? Math.Min(c[a], c[o]) : 0; }
        // 3. Largest red group among the submitted dice (more dice first, then the higher key); C25 merges all red dice.
        // C73 adds the red pool dice, C146 one more (once, however many sources).
        bool merge = cnt[25] > 0, map = cnt[24] > 0; int subRed = 0, redKey = 0;
        if (redN > 0)
        {
            if (merge) subRed = redN;
            else
            {
                Span<int> rc = stackalloc int[9]; rc.Clear();
                for (int i = 0; i < n; i++) if (red[i]) rc[map && pip[i] == P.p24from ? P.p24to : pip[i]]++;
                for (int key = 1; key <= 8; key++) if (rc[key] > 0 && rc[key] >= subRed) { subRed = rc[key]; redKey = key; }
            }
        }
        int redPool = cnt[73] > 0 && subRed > 0 ? h.poolRed : 0, redCount = subRed + redPool + (cnt[146] > 0 && subRed > 0 ? 1 : 0);
        lastRedN = redN; lastRedCount = redCount;

        // 4. Which sources trigger. Disabled controllers are not sources at all (Build.From left them out of cnt).
        var hits = new HitSet(); Span<bool> on = stackalloc bool[Params.N]; on.Clear(); int hits138 = 0, hits137 = 0, star137Add = 0;
        foreach (int a in present)
        {
            bool hit;
            switch (a)
            {
                case 1: case 3: case 9: case 38: case 42: case 45: case 46: case 47: case 49: case 50: case 51: case 53: hit = true; break;
                case 2: hit = redN == 0; break;
                case 6: hit = distinct >= P.p6min; break;
                case 7: hit = ordinal == 0 && n == 2 && pip[0] != pip[1]; break;
                case 8: case 48: hit = n < capacity; break;
                case 10: hit = c[P.p10pip] > 0; break;
                case 11: hit = c[2] >= P.p11c2 && c[3] >= P.p11c3; break;
                case 12: hit = changedOdd; break;
                case 13: hit = anyOdd; break;
                case 14: hit = allOdd; break;
                case 15: { hit = false; for (int i = 1; i < n - 1; i++) if (!red[i] && red[i - 1] && red[i + 1]) { hit = true; break; } break; }
                case 17: hit = anyLow; break;
                case 18: hit = redN == n - redN; break;
                case 19: hit = minPip == 1 || minPip == 2; break;
                case 20: hit = n == capacity && pip[n - 1] == P.p20pip; break;
                case 24: hit = redOne; break;
                case 25: hit = redN > 0; break;
                case 26: hit = n == 1; break;
                case 27: hit = pairKinds > 0; break;
                case 28: hit = pairKinds >= P.p28min; break;
                case 29: hit = hasStraight; break;
                case 30: hit = maxSame >= P.p30min; break;
                case 31: hit = maxSame >= P.p31min; break;
                case 32: hit = distinct == P.p32d; break;
                case 33: hit = n >= P.p33min && pip[0] - pip[1] >= P.p33diff; break;
                case 36: case 37: hit = n >= 2 && n < capacity; break;
                case 39: hit = redN < n; break;
                case 40: hit = n >= 3 && pip[1] > pip[0] && pip[2] - pip[1] == pip[1] - pip[0]; break;
                case 43: hit = primary >= 0 && primary == prev; break;
                case 44: hit = wallet > 0; break;
                // p0.9.0
                case 54: case 55: case 56: case 57: case 58: case 59: case 60: case 61: case 62: case 63: case 64: case 94: case 100: case 101: hit = true; break;
                case 65: hit = !P.p65full || n == capacity; break; // p1.1.3: no full bar needed
                case 66: hit = any66; break;
                case 67: hit = any67; break;
                case 68: case 102: hit = subsLeft == 1; break;
                case 69: hit = subRed > 0 && redCount >= P.p69min; break; // p1.1.3: red group of minRedGroup or more
                case 70: case 72: hit = h.poolN > 0; break;
                case 71: hit = h.poolHot > 0; break;
                case 73: hit = subRed > 0 && h.poolRed > 0; break;
                case 74: hit = h.poolN >= n; break;
                case 75: hit = h.rollsUsed == P.p75max; break;
                case 76: hit = h.rollsUsed >= 2; break;
                case 77: hit = h.rolls == 0; break;
                case 80: hit = sumPairs > 0; break;
                case 81: hit = primary < 0; break;
                case 82: hit = (matched & P.p82mask) != 0; break;
                case 86: hit = (matched & P.p86mask) != 0; break;
                case 83: hit = hasStraight; break;
                case 84: hit = maxSame >= P.p84min; break;
                case 85: hit = maxSame >= P.p85min; break;
                case 87: hit = maxSame >= P.p87min; break;
                case 88: hit = n >= P.p88min && distinct == n; break;
                case 89: hit = goldN > 0; break;
                // Zigzag: at least minDice dice, every neighbour differs and the direction flips at every step.
                case 91: { hit = n >= P.p91min; for (int i = 1; hit && i < n; i++) if (pip[i] == pip[i - 1] || (i >= 2 && (pip[i] > pip[i - 1]) == (pip[i - 1] > pip[i - 2]))) hit = false; break; }
                case 92: hit = anyMonoC; break;
                case 93: hit = anyMonoP; break;
                case 103: hit = permDice <= P.p103max; break;
                // p1.0.0
                case 108: case 117: case 118: case 119: case 122: case 123: case 124: case 125: case 129: case 132: case 134: case 141: hit = true; break;
                case 104: { hit = n >= P.p104min; for (int i = 1; hit && i < n; i++) if (red[i] == red[i - 1]) hit = false; break; }
                case 105: { hit = redN > 0 && redN < n; for (int i = 0; hit && i < redN; i++) if (!red[i]) hit = false; break; }
                case 106: { hit = n >= P.p106min; for (int i = 0; hit && i < n / 2; i++) if (pip[i] != pip[n - 1 - i]) hit = false; break; }
                case 107: { hit = false; for (int i = 1; i < n; i++) if (pip[i] == pip[i - 1] + 1) { hit = true; break; } break; }
                case 109: hit = (n & 1) == 1 && n >= P.p109min; break;
                case 126: case 147: hit = h.poolN > 0; break;
                case 127: hit = n >= P.p127min; break;
                case 130: hit = boss; break;
                case 135: hit = inventory > 0; break;
                // Each source reads the star pip of its state owner; the bonus is per matching die, per source.
                case 137: { for (int k = 0; k < star137.Length; k++) { int sp = star137[k]; if (sp >= 1 && c[sp] > 0) { hits137 |= 1 << k; star137Add += c[sp]; } } hit = hits137 != 0; break; }
                // Sources are served left to right from the frozen wallet; each one that triggers reserves the cost.
                case 138: hits138 = (int)Math.Min(cnt[138], wallet / P.p138cost); hit = hits138 > 0; break;
                case 139: hit = wallet >= P.p139gold; break;
                case 142: hit = hasStraight; break;
                case 143: hit = exactGroup; break;
                case 144: hit = !anyOdd; break;
                case 146: hit = subRed > 0; break;
                case 148: hit = h.rolls > 0; break;
                case 149: hit = n == P.p149req; break;
                case 150: hit = ordinal >= 1; break;
                case 151: hit = emptySlots > 0; break;
                case 152: hit = commons > 0; break;
                case 153: hit = ordinal == P.p153ord; break;
                // p1.1.1
                case 155: hit = c[4] >= P.p155fours; break;
                case 156: hit = stageScore * P.p156div < stageTarget; break;
                // p1.1.3
                case 157: case 158: hit = true; break;
                default: hit = false; break;
            }
            if (hit) { hits.Set(a); on[a] = true; }
        }
        lastHits = hits;
        lastSourceHits = 0; int served138 = 0, served137 = 0;
        for (int i = 0; i < sourceAbilities.Length; i++)
        {
            int a = sourceAbilities[i];
            bool hit = a == 138 ? served138++ < hits138 : a == 137 ? (hits137 >> served137++ & 1) != 0 : on[a];
            if (hit) lastSourceHits |= 1UL << i;
        }
        // 8. Hand multiplier: adds, floor of x1, then NoRepeatHand and HandHalf.
        int handAdd = (on[84] ? cnt[84] * P.p84add : 0) + (on[85] ? cnt[85] * P.p85add : 0); // p1.1.3: C142 multiplies instead
        int hand = Math.Max(100, group + straight + handAdd);
        if (fx.noRepeat && primary >= 0 && (usedHands >> primary & 1) != 0) hand = 100;
        if (fx.handHalf) hand = Math.Max(100, hand / 2);

        // 5-6. Per-die contributions and retriggers. A sealed die contributes nothing. p1.1.2 BaseAddHalf halves each
        // per-die add of each source on its own, rounded down (RULES_DELTA 4.7); SealHighest seals the leftmost highest pip.
        int hd2 = fx.baseHalf ? 2 : 1;
        int a10 = cnt[10] * (P.p10add / hd2), a13 = cnt[13] * (P.p13add / hd2), a17 = cnt[17] * (P.p17add / hd2), a20 = cnt[20] * (P.p20add / hd2), a39 = cnt[39] * (P.p39add / hd2);
        int a92 = cnt[92] * (P.p92add / hd2), k93 = cnt[93], k94 = cnt[94], a107 = cnt[107] * (P.p107add / hd2);
        int r64 = cnt[64] * P.p64r, r65 = on[65] ? cnt[65] * P.p65r : 0, r66 = cnt[66] * P.p66r, r67 = cnt[67] * P.p67r, r68 = on[68] ? cnt[68] * P.p68r : 0, r69 = on[69] ? cnt[69] * P.p69r : 0;
        int r109 = on[109] ? cnt[109] * P.p109r : 0, r143 = cnt[143] * P.p143r, mid = (n - 1) / 2;
        // p1.1.3 (RULES_DELTA 6.2): C142 retriggers the leftmost die of each pip of the straight's run (the longest run of
        // at least reqLen distinct pips, the higher one on a tie).
        int r142 = on[142] ? cnt[142] * P.p142r : 0, runLo = 0, runHi = -1;
        if (r142 != 0)
        {
            int bestLen = 0, len = 0;
            for (int v = 1; v <= 8; v++) { len = c[v] > 0 ? len + 1 : 0; if (len >= reqLen && len >= bestLen) { bestLen = len; runHi = v; runLo = v - len + 1; } }
        }
        int seen142 = 0;
        // p1.1.3 (RULES_DELTA 6.1): C158 counts every retrigger of an unsealed die and each C94 source per unsealed die.
        int repeated = 0, per94 = on[94] ? cnt[94] : 0;
        bool valueSeal = fx.valueSeal; int highest = -1;
        if (fx.sealHighest) { highest = 0; for (int i = 1; i < n; i++) if (pip[i] > pip[highest]) highest = i; }
        double sum = 0;
        for (int i = 0; i < n; i++)
        {
            int v = pip[i]; double x;
            bool sealedDie = (valueSeal && ((fx.sealOdd && (v & 1) == 1) || (fx.sealHigh && v >= 4) || (fx.sealRed && red[i]))) || i == highest || (fx.posSeal && fx.sealAlt && (i & 1) == 0);
            if ((valueSeal && ((fx.sealOdd && (v & 1) == 1) || (fx.sealHigh && v >= 4) || (fx.sealRed && red[i]))) || i == highest) x = 0;
            else
            {
                x = v;
                if (v == P.p10pip) x += a10; if ((v & 1) == 1) x += a13; if (P.p17[v]) x += a17;
                if (a20 != 0 && n == capacity && i == capacity - 1 && v == P.p20pip) x += a20;
                if (!red[i]) x += a39;
                if (h.monoC[i]) x += a92; x += k94 * (h.opp[i] / hd2);
                if (a107 != 0 && i > 0 && v == pip[i - 1] + 1) x += a107;
                int k45 = red[i] ? c45Red : c45Blue; for (int k = 0; k < k45; k++) x *= P.p45mult;
                if (h.monoP[i]) for (int k = 0; k < k93; k++) x *= P.p93mult;
                if (h.glass[i]) x *= P.glassMult;   // a gold face no longer doubles the die: it adds to the additive zone
            }
            int rt = r68;
            if (P.p66[v]) rt += r66; if (P.p67[v]) rt += r67;
            if (r69 != 0 && red[i] && (merge || (map && v == P.p24from ? P.p24to : v) == redKey)) rt += r69;
            if (r143 != 0 && c[v] == P.p143req) rt += r143;
            if (r142 != 0 && v >= runLo && v <= runHi && (seen142 >> v & 1) == 0) { seen142 |= 1 << v; rt += r142; }
            contrib[i] = x; full[i] = x * (1 + rt);
            if (fx.posSeal && fx.sealAlt && (i & 1) == 0) continue;
            if (i == P.p64idx) rt += r64; if (i == n - 1) rt += r65; if (i == mid) rt += r109;
            if (!sealedDie) repeated += rt + per94;
            sum += x * (1 + rt);
        }
        // 7. Base: pips, unused rolls, whole-hand adds and base enchants (none of the adds under PipsOnly).
        int bc = 0, mc = 0;
        if (!fx.silence)
        {
            foreach (int a in present) if (on[a]) { bc += eb[a]; mc += em[a]; }
            for (int k = 0; k < hits138; k++) { if (e138[k] == 1) bc++; else if (e138[k] == 2) mc++; }
            for (int k = 0; k < e137.Length; k++) if ((hits137 >> k & 1) != 0) { if (e137[k] == 1) bc++; else if (e137[k] == 2) mc++; }
        }
        var growth = fx.growthHalf ? gHalf : gFull;
        double baseTotal = sum + P.unusedRoll * h.rolls;
        if (!fx.baseHalf)
        {
            baseTotal += bc * P.enchBase;
            if (on[27]) baseTotal += cnt[27] * pairKinds * P.p27add;
            if (on[44]) baseTotal += (double)wallet * cnt[44] * P.p44add;
            if (on[48]) baseTotal += cnt[48] * (capacity - n) * P.p48add;
            if (on[50]) baseTotal += cnt[50] * P.p50add;
            foreach (int a in Params.GrowthBase) if (cnt[a] > 0) baseTotal += growth[a];
            if (on[70]) baseTotal += cnt[70] * h.poolN * P.p70add;
            if (on[72]) baseTotal += cnt[72] * h.poolSum * P.p72mul;
            if (on[76]) baseTotal += cnt[76] * (h.rollsUsed - 1) * P.p76add;
            if (on[80]) baseTotal += cnt[80] * sumPairs * P.p80add;
            if (on[108]) baseTotal += cnt[108] * pip[P.p108idx] * P.p108add;
            if (on[135]) baseTotal += cnt[135] * inventory * P.p135add;
        }
        else
        {
            // p1.1.2 BaseAddHalf (RULES_DELTA 4.7): the four counted adds are one line each, halved once; a whole-hand
            // base add is halved per source; every base enchantment gives floor(15 / 2). All rounded down.
            baseTotal += bc * (P.enchBase / 2);
            if (on[27]) baseTotal += cnt[27] * pairKinds * P.p27add / 2;
            if (on[44]) baseTotal += Math.Floor((double)wallet * cnt[44] * P.p44add / 2);
            if (on[48]) baseTotal += cnt[48] * (capacity - n) * P.p48add / 2;
            if (on[50]) baseTotal += cnt[50] * P.p50add / 2;
            var halfBase = fx.growthHalf ? gBaseHalfHalf : gBaseHalfFull;
            foreach (int a in Params.GrowthBase) if (cnt[a] > 0) baseTotal += halfBase[a];
            if (on[70]) baseTotal += cnt[70] * (h.poolN * P.p70add / 2);
            if (on[72]) baseTotal += cnt[72] * (h.poolSum * P.p72mul / 2);
            if (on[76]) baseTotal += cnt[76] * ((h.rollsUsed - 1) * P.p76add / 2);
            if (on[80]) baseTotal += cnt[80] * (sumPairs * P.p80add / 2);
            if (on[108]) baseTotal += cnt[108] * (pip[P.p108idx] * P.p108add / 2);
            if (on[135]) baseTotal += cnt[135] * (inventory * P.p135add / 2);
        }
        int redMult = fx.noRed ? 100 : P.redTable[Math.Min(redCount, P.redCap)];
        // 9a. Additive zone A in hundredths: colour, every submitted gold face (also sealed or under PipsOnly), the
        // additive abilities of the triggered sources, then the score enchantment of each triggered source.
        double A = color + (double)goldN * P.goldAdd + (double)mc * P.enchAdd;
        foreach (int a in P.FixedAdd) if (on[a]) A += cnt[a] * P.add100[a];
        foreach (int a in Params.GrowthAddi) if (cnt[a] > 0) A += growth[a];
        if (on[19]) A += cnt[19] * (minPip == 1 ? P.p19one : P.p19two);
        if (on[47]) A += (double)cnt[47] * alive * P.p47add;
        if (on[49]) A += (double)cnt[49] * c[5] * P.p49add;
        if (on[63]) A += (double)cnt[63] * permDice * P.p63add;
        if (hits137 != 0) A += (double)star137Add * P.p137add;
        if (on[139]) A += (double)cnt[139] * (wallet / P.p139gold) * P.p139add;
        if (cnt[141] > 0) A += c141;
        if (on[147]) A += (double)cnt[147] * h.poolN * P.p147add;
        if (on[148]) A += (double)cnt[148] * h.rolls * P.p148add;
        if (on[150]) A += (double)cnt[150] * ordinal * P.p150add;
        if (on[151]) A += (double)cnt[151] * emptySlots * P.p151add;
        if (on[152]) A += (double)cnt[152] * commons * P.p152add;
        lastAdditive = A;
        // 9b. Controller-side product M, then the item multiplier and the boss half-score (G).
        // p1.1.2 MultiplierHalf (RULES_DELTA 4.5): every source's factor above 1 is read as 1 + (f - 1) / 2; a factor
        // that is a power (C71, C87, C89) is halved as a whole. Factors of 1 or less and the item factor stay.
        double X = 1; bool mh2 = fx.multHalf;
        Func<double, double> hf = f => mh2 ? ModFx.Half(f) : f;
        foreach (int a in P.FixedMul) if (on[a]) { int times = a == 138 ? hits138 : cnt[a]; double f = hf(P.mult[a]); for (int k = 0; k < times; k++) X *= f; }
        if (on[49] && c[5] == 0) X *= PowI(P.p49half, cnt[49]);
        if (on[53]) X *= c53Factor;
        var growthMul = mh2 ? (fx.growthHalf ? gMulHalfHalf : gMulHalfFull) : growth;
        foreach (int a in Params.GrowthMul) if (cnt[a] > 0) X *= growthMul[a];
        if (on[71]) X *= PowI(hf(PowI(P.p71step, h.poolHot)), cnt[71]);
        if (on[87]) X *= PowI(hf(PowI(P.p87step, maxSame - P.p87min + 1)), cnt[87]);
        if (on[89]) X *= PowI(hf(PowI(P.p89step, goldN)), cnt[89]);
        if (on[103]) X *= PowI(hf(permDice <= P.p103strictMax ? P.p103strict : P.p103loose), cnt[103]);
        if (on[155]) X *= PowI(hf(c[1] >= P.p155ones ? P.p155strong : P.p155mult), cnt[155]);
        // p1.1.3 (RULES_DELTA 6.1, 6.2): each power is one factor, halved once under MultiplierHalf.
        if (on[47]) X *= PowI(hf(PowI(P.p47mult, alive)), cnt[47]);
        if (on[151]) X *= PowI(hf(PowI(P.p151mult, emptySlots)), cnt[151]);
        if (on[157]) X *= PowI(hf(Math.Min(P.p157max, P.p157base + P.p157per * Math.Max(0, P.initialDice - permDice)) / 100.0), cnt[157]);
        if (on[158] && repeated > 0) X *= PowI(hf(PowI(P.p158echo, repeated)), cnt[158]);
        X *= itemMult;
        if ((fx.firstHalf && ordinal == 0) || (fx.laterHalf && ordinal >= 1)) X *= 0.5;
        return baseTotal * hand * redMult * (100 + A) * X / 1e6;
    }
    /// <summary>Additive total A (hundredths) of the last Score call.</summary>
    public double lastAdditive;
}

/// <summary>Hand policy: after every roll choose which dice to lock and whether to submit, by sampled look-ahead.
/// Every evaluation scores the real submission context: the dice that would stay in the pool, the rolls thrown so
/// far, the rolls left, the stage's remaining submissions (Build.subsLeft) and the boss modifier (Build.fx).</summary>
public sealed class Planner
{
    public Build b; Params P;
    public Rng rng = new Rng(1), rollRng = new Rng(2);
    public double needed = double.PositiveInfinity;
    public int depthMax = 2, s0 = 12, s1 = 5, sQuick = 6, keepTop = 6, fullEnum = 5;
    int m, K; FDie[] dice; bool burn;
    readonly int[][] faceBuf = Enumerable.Range(0, 6).Select(_ => new int[12]).ToArray();
    readonly int[][] candBuf = Enumerable.Range(0, 6).Select(_ => new int[1100]).ToArray();
    readonly int[] idx = new int[12], ord = new int[12], ord2 = new int[12], slotOf = new int[12], dieOf = new int[12], listA = new int[12], listB = new int[12];
    readonly double[] baseC = new double[12], baseF = new double[12], slotW = new double[12];
    readonly Sub h = new Sub();
    public readonly int[] bestOrd = new int[12]; public int bestN, lastPrimary, lastRedN, lastRedCount, lastRollsUsed, lastPoolN; public HitSet lastHits;
    /// <summary>After PlayHand: the dice still alive (bit mask) and the rolls left when the hand was submitted.</summary>
    public int lastAlive, lastRollsLeft;
    /// <summary>After PlayHand: the submitted glass dice that broke after this submission (bit mask).</summary>
    public int lastBroken;
    /// <summary>Dice PlayHand starts with (bit mask; Set puts every die back). A caller that simulates a whole stage
    /// clears the glass dice that broke in the earlier hands.</summary>
    public int startAlive;
    /// <summary>After Decide: the utility of the decision it returned (capped at `needed`, see U).</summary>
    public double lastDecideValue;
    /// <summary>PlayHand also applies the order tie-break for face-growth cards (the real bot always does).</summary>
    public bool steer;
    /// <summary>Faces of the hand PlayHand just finished (index = die), for callers that replay the submission.</summary>
    public int[] LastFaces => faceBuf[0];
    readonly int[] grp = new int[9];
    static readonly int[][][] Perms = BuildPerms();
    public long evals;

    static int[][][] BuildPerms()
    {
        var all = new int[5][][];
        for (int n = 0; n <= 4; n++) { var list = new List<int[]>(); Permute(Enumerable.Range(0, n).ToArray(), 0, list); all[n] = list.ToArray(); }
        return all;
    }
    static void Permute(int[] a, int k, List<int[]> outp)
    {
        if (k >= a.Length) { outp.Add((int[])a.Clone()); return; }
        for (int i = k; i < a.Length; i++) { (a[k], a[i]) = (a[i], a[k]); Permute(a, k + 1, outp); (a[k], a[i]) = (a[i], a[k]); }
    }

    public void Set(Build build)
    {
        b = build; P = build.P; dice = build.dice; m = dice.Length; K = build.capacity; startAlive = (1 << m) - 1;
        // C76 pays per extra roll and C77 only with no rolls left, so leftover rolls are worth burning on the pool dice.
        burn = b.cnt[76] + b.cnt[77] > 0;
    }
    double U(double x) => x <= needed ? x : needed + 0.02 * (x - needed);
    static int Pop(int x) => BitOperations.PopCount((uint)x);

    void Fill(int[] order, int n, int[] face) { h.n = n; for (int k = 0; k < n; k++) h.Put(k, dice[order[k]], face[order[k]]); }
    int Eff(int die, int[] face) { int v = dice[die].pip[face[die]]; return b.cnt[12] > 0 && (v & 1) == 1 ? v + P.p12add : v; }
    /// <summary>Rough size of a die's contribution, used only to pick the die that C65 should retrigger.</summary>
    int Weight(int die, int[] face) { var d = dice[die]; return Eff(die, face) * (d.glass ? P.glassMult : 1); }
    void Keep(double v, int prim, int n, int[] order, ref double best)
    {
        if (v <= best) return;
        best = v; lastPrimary = prim; lastHits = b.lastHits; lastRedN = b.lastRedN; lastRedCount = b.lastRedCount; lastPoolN = h.poolN; Array.Copy(order, bestOrd, n);
    }
    void Try(int n, int[] face, ref double best) { Fill(ord, n, face); Keep(b.Score(h, out int prim), prim, n, ord, ref best); }

    /// <summary>Best achievable score for submitting the dice in `mask` while the dice in `pool` stay unsubmitted
    /// (searching submission order only when order matters). `rolls` = rolls left, `used` = rolls thrown this hand.
    /// Order search: every permutation up to four dice; above that structured candidates (dice assigned to slots by
    /// value for retriggers and positional seals, every die tried first, and one constructed order per pattern card:
    /// rising triple C40, alternating colours C104, reds first C105, palindrome C106, +1 chains C107).
    /// While sampled futures are valued (`light`) only the structured candidates are used, with a few first dice.</summary>
    public double EvalMask(int mask, int pool, int rolls, int used, int[] face)
    {
        int n = 0; for (int i = 0; i < m; i++) if ((mask >> i & 1) != 0) idx[n++] = i;
        bestN = n; evals++;
        h.SetPool(dice, face, pool, P.p71pip); h.rolls = rolls; h.rollsUsed = used;
        double best = -1;
        Fill(idx, n, face); Keep(b.Score(h, out int prim0), prim0, n, idx, ref best);
        if (!b.pos || n == 1) return best;
        if (!b.posSimple && n <= 4 && !light)
        {
            var perms = Perms[n];
            for (int q = 1; q < perms.Length; q++) { var perm = perms[q]; for (int k = 0; k < n; k++) ord[k] = idx[perm[k]]; Try(n, face, ref best); }
            return best;
        }
        // Values of the dice in index order; the constructed orders below are built from them.
        for (int k = 0; k < n; k++) { baseC[k] = b.contrib[k]; baseF[k] = b.full[k]; }
        if (SlotOrder(n)) Try(n, face, ref best);
        if (b.posSimple) return best;
        var cnt = b.cnt;
        if (cnt[3] + cnt[20] + cnt[33] + cnt[40] + cnt[64] + cnt[108] > 0)
        {
            // The first die matters for C03 (colour), C64 (retrigger), C108 (its pip), C33 (it wants the lowest remaining die second).
            if (!light)
                for (int a = 0; a < n; a++) TryFirst(n, a, face, ref best);
            else
            {
                // Look-ahead: only the likely first dice - the highest pip, the largest contribution, and for C03
                // the highest blue and the highest red die.
                int hi = 0, top = 0, blue = -1, redDie = -1;
                for (int k = 0; k < n; k++)
                {
                    int e = Eff(idx[k], face);
                    if (e > Eff(idx[hi], face) || (e == Eff(idx[hi], face) && baseC[k] > baseC[hi])) hi = k;
                    if (baseC[k] > baseC[top]) top = k;
                    if (cnt[3] > 0) { if (dice[idx[k]].red[face[idx[k]]]) { if (redDie < 0 || e > Eff(idx[redDie], face)) redDie = k; } else if (blue < 0 || e > Eff(idx[blue], face)) blue = k; }
                }
                TryFirst(n, hi, face, ref best);
                if (top != hi) TryFirst(n, top, face, ref best);
                if (blue >= 0 && blue != hi && blue != top) TryFirst(n, blue, face, ref best);
                if (redDie >= 0 && redDie != hi && redDie != top) TryFirst(n, redDie, face, ref best);
            }
        }
        // C40 wants the first three dice in a rising arithmetic run; there are only six such value triples.
        if (cnt[40] > 0)
            for (int v1 = 1; v1 <= 4; v1++)
                for (int d = 1; v1 + 2 * d <= 6; d++)
                {
                    int r1 = -1, b1 = -1, c2 = -1, c3 = -1;
                    for (int k = 0; k < n; k++)
                    {
                        int e = Eff(idx[k], face);
                        if (e == v1) { if (dice[idx[k]].red[face[idx[k]]]) { if (r1 < 0) r1 = k; } else if (b1 < 0) b1 = k; }
                        else if (e == v1 + d) { if (c2 < 0) c2 = k; }
                        else if (e == v1 + 2 * d) { if (c3 < 0) c3 = k; }
                    }
                    if (c2 < 0 || c3 < 0) continue;
                    if (r1 >= 0) TryOrder(n, r1, c2, c3, face, ref best);
                    if (b1 >= 0) TryOrder(n, b1, c2, c3, face, ref best);
                }
        if (cnt[104] + cnt[105] > 0 && !b.redWave && !b.blueWave) ColourOrders(n, face, ref best);
        if (cnt[106] > 0 && n >= P.p106min && Palindrome(n, face)) Try(n, face, ref best);
        if (cnt[107] > 0) { Chains(n, face); Try(n, face, ref best); }
        if (cnt[91] > 0 && n >= P.p91min) { Zigzag(n, face, true); Try(n, face, ref best); Zigzag(n, face, false); Try(n, face, ref best); }
        return best;
    }

    /// <summary>C91: an order whose pips go up and down alternately. The dice sorted by pip are cut into a low and a
    /// high half which are interleaved so that equal pips end up as far apart as possible (it is a zigzag whenever
    /// one exists for this start direction; Score decides).</summary>
    void Zigzag(int n, int[] face, bool highFirst)
    {
        for (int k = 0; k < n; k++) listA[k] = k;
        for (int i = 1; i < n; i++) { int t = listA[i], e = Eff(idx[t], face), j = i - 1; while (j >= 0 && Eff(idx[listA[j]], face) > e) { listA[j + 1] = listA[j]; j--; } listA[j + 1] = t; }
        int even = (n + 1) / 2, odd = n / 2;
        if (highFirst) { for (int k = 0; k < even; k++) ord[2 * k] = idx[listA[odd + k]]; for (int k = 0; k < odd; k++) ord[2 * k + 1] = idx[listA[k]]; }
        else { for (int k = 0; k < even; k++) ord[2 * k] = idx[listA[even - 1 - k]]; for (int k = 0; k < odd; k++) ord[2 * k + 1] = idx[listA[n - 1 - k]]; }
    }

    /// <summary>Writes into `ord` the order that puts the most valuable dice on the most retriggered slots and the
    /// least valuable ones on the sealed slots (B05 first slot, B38 slots 1/3/5/7). False when no slot differs.</summary>
    bool SlotOrder(int n)
    {
        var fx = b.fx; int r64 = b.cnt[64] * P.p64r, r65 = !P.p65full || n == K ? b.cnt[65] * P.p65r : 0, r109 = b.cnt[109] > 0 && (n & 1) == 1 && n >= P.p109min ? b.cnt[109] * P.p109r : 0;
        if (r64 == 0 && r65 == 0 && r109 == 0 && !fx.posSeal) return false;
        bool seals = fx.posSeal;
        for (int i = 0; i < n; i++)
        {
            bool closed = fx.sealAlt && (i & 1) == 0;
            slotW[i] = closed ? -1 : (i == P.p64idx ? r64 : 0) + (i == n - 1 ? r65 : 0) + (i == (n - 1) / 2 ? r109 : 0);
            slotOf[i] = i; dieOf[i] = i;
        }
        // Slots by weight, dice by value, both descending (stable insertion sorts; n <= 8).
        var val = seals ? baseF : baseC;
        for (int i = 1; i < n; i++) { int t = slotOf[i], j = i - 1; while (j >= 0 && slotW[slotOf[j]] < slotW[t]) { slotOf[j + 1] = slotOf[j]; j--; } slotOf[j + 1] = t; }
        for (int i = 1; i < n; i++) { int t = dieOf[i], j = i - 1; while (j >= 0 && val[dieOf[j]] < val[t]) { dieOf[j + 1] = dieOf[j]; j--; } dieOf[j + 1] = t; }
        bool same = true;
        for (int i = 0; i < n; i++) { ord[slotOf[i]] = idx[dieOf[i]]; }
        for (int i = 0; i < n; i++) if (ord[i] != idx[i]) { same = false; break; }
        return !same;
    }

    void SortByValueDesc(int[] list, int len) { for (int i = 1; i < len; i++) { int t = list[i], j = i - 1; while (j >= 0 && baseC[list[j]] < baseC[t]) { list[j + 1] = list[j]; j--; } list[j + 1] = t; } }

    /// <summary>C104: red and blue alternate (needs counts within one of each other). C105: every red left of every blue.</summary>
    void ColourOrders(int n, int[] face, ref double best)
    {
        int nr = 0, nb = 0;
        for (int k = 0; k < n; k++) { if (dice[idx[k]].red[face[idx[k]]]) listA[nr++] = k; else listB[nb++] = k; }
        if (nr == 0 || nb == 0) return;
        SortByValueDesc(listA, nr); SortByValueDesc(listB, nb);
        if (b.cnt[104] > 0 && n >= P.p104min && Math.Abs(nr - nb) <= 1)
        {
            bool redFirst = nr >= nb; int ir = 0, ib = 0;
            for (int i = 0; i < n; i++) ord[i] = idx[((i & 1) == 0) == redFirst ? listA[ir++] : listB[ib++]];
            Try(n, face, ref best);
        }
        if (b.cnt[105] > 0)
        {
            // Largest red first (C64), largest blue last (C65).
            int w = 0; for (int i = 0; i < nr; i++) ord[w++] = idx[listA[i]]; for (int i = nb - 1; i >= 0; i--) ord[w++] = idx[listB[i]];
            Try(n, face, ref best);
        }
    }

    /// <summary>C106: mirror pairs of equal pips around the centre, the most valuable pair outermost. False when the pips cannot form a palindrome.</summary>
    bool Palindrome(int n, int[] face)
    {
        for (int v = 0; v < 9; v++) grp[v] = 0;
        for (int k = 0; k < n; k++) grp[Eff(idx[k], face)] |= 1 << k;
        int oddOnes = 0; for (int v = 1; v <= 8; v++) if ((Pop(grp[v]) & 1) == 1) oddOnes++;
        if (oddOnes > 1) return false;
        int nl = 0, middle = -1;
        for (int v = 8; v >= 1; v--)
        {
            int g = grp[v];
            while (Pop(g) >= 2) { int k1 = BitOperations.TrailingZeroCount(g); g &= g - 1; int k2 = BitOperations.TrailingZeroCount(g); g &= g - 1; listA[nl] = k1; listB[nl] = k2; nl++; }
            if (g != 0) middle = BitOperations.TrailingZeroCount(g);
        }
        // Pairs by the value of their left die, descending.
        for (int i = 1; i < nl; i++) { int t = listA[i], u = listB[i], j = i - 1; while (j >= 0 && baseC[listA[j]] < baseC[t]) { listA[j + 1] = listA[j]; listB[j + 1] = listB[j]; j--; } listA[j + 1] = t; listB[j + 1] = u; }
        for (int i = 0; i < nl; i++) { ord[i] = idx[listA[i]]; ord[n - 1 - i] = idx[listB[i]]; }
        if (middle >= 0) ord[nl] = idx[middle];
        return true;
    }

    /// <summary>C107: cut the dice into rising +1 chains (smallest unused pip first, extend while pip+1 is available).</summary>
    void Chains(int n, int[] face)
    {
        int left = (1 << n) - 1, w = 0;
        while (left != 0)
        {
            int start = -1; for (int k = 0; k < n; k++) if ((left >> k & 1) != 0 && (start < 0 || Eff(idx[k], face) < Eff(idx[start], face))) start = k;
            int cur = Eff(idx[start], face); ord[w++] = idx[start]; left &= ~(1 << start);
            while (true)
            {
                int next = -1; for (int k = 0; k < n; k++) if ((left >> k & 1) != 0 && Eff(idx[k], face) == cur + 1) { next = k; break; }
                if (next < 0) break;
                ord[w++] = idx[next]; left &= ~(1 << next); cur++;
            }
        }
    }

    /// <summary>Die `a` (position in idx) first, the lowest remaining pip second, the rest ascending.</summary>
    void TryFirst(int n, int a, int[] face, ref double best)
    {
        int lo = -1; for (int k = 0; k < n; k++) if (k != a && (lo < 0 || Eff(idx[k], face) < Eff(idx[lo], face))) lo = k;
        TryOrder(n, a, lo, -1, face, ref best);
    }

    void TryOrder(int n, int a, int c, int third, int[] face, ref double best)
    {
        ord[0] = idx[a]; ord[1] = idx[c]; int w = 2;
        if (third >= 0) ord[w++] = idx[third];
        int head = w;
        for (int k = 0; k < n; k++) if (k != a && k != c && k != third) ord[w++] = idx[k];
        for (int i = head + 1; i < n; i++) { int t = ord[i], e = Eff(t, face), j = i - 1; while (j >= head && Eff(ord[j], face) > e) { ord[j + 1] = ord[j]; j--; } ord[j + 1] = t; }
        if (n == K)
        {
            // Last slot: C20 wants its pip there; C65 retriggers it, so it wants the largest contribution there.
            if (b.cnt[20] > 0) for (int t = n - 1; t >= head; t--) if (Eff(ord[t], face) == P.p20pip) { (ord[n - 1], ord[t]) = (ord[t], ord[n - 1]); break; }
            if (b.cnt[65] > 0)
            {
                int top = n - 1; for (int t = head; t < n - 1; t++) if (Weight(ord[t], face) > Weight(ord[top], face)) top = t;
                if (top != n - 1 && !(b.cnt[20] > 0 && Eff(ord[n - 1], face) == P.p20pip && Eff(ord[top], face) != P.p20pip)) (ord[n - 1], ord[top]) = (ord[top], ord[n - 1]);
            }
        }
        Try(n, face, ref best);
    }

    /// <summary>EvalMask plus a final polish of the order, used for the submission that is really made (and for the
    /// last evaluation of a simulated hand): pairwise swaps while the score rises, then - with `tieBreak` - swaps
    /// that keep the score but suit the face-growth cards better (C119 first die, C117 last die, C127 first to last).
    /// The returned value is always the score of bestOrd, so the planner self-check stays exact.</summary>
    public double FinalEval(int mask, int pool, int rolls, int used, int[] face, bool tieBreak)
    {
        double best = EvalMask(mask, pool, rolls, used, face); int n = bestN;
        if (n < 2 || (!b.pos && !(tieBreak && b.growOrder))) return best;
        Array.Copy(bestOrd, ord2, n);
        // Up to four dice every order was already tried; retrigger-only slot effects are assigned exactly. What is
        // left to polish: pattern cards with five or more dice, and positional seals.
        if (b.pos && (b.posSimple ? b.fx.posSeal : n > 4))
            for (int pass = 0; pass < 6; pass++)
            {
                bool improved = false;
                for (int i = 0; i < n - 1; i++)
                    for (int j = i + 1; j < n; j++)
                    {
                        (ord2[i], ord2[j]) = (ord2[j], ord2[i]);
                        Fill(ord2, n, face); double v = b.Score(h, out int prim);
                        if (v > best * (1 + 1e-12)) { Keep(v, prim, n, ord2, ref best); improved = true; }
                        else (ord2[i], ord2[j]) = (ord2[j], ord2[i]);
                    }
                if (!improved) break;
            }
        if (tieBreak && b.growOrder)
        {
            double pref = Preference(ord2, n, face);
            for (int pass = 0; pass < 4; pass++)
            {
                bool improved = false;
                for (int i = 0; i < n - 1; i++)
                    for (int j = i + 1; j < n; j++)
                    {
                        (ord2[i], ord2[j]) = (ord2[j], ord2[i]);
                        Fill(ord2, n, face); double v = b.Score(h, out _); double p2 = Preference(ord2, n, face);
                        if (Math.Abs(v - best) <= 1e-12 * Math.Max(1, best) && p2 > pref + 1e-9) { pref = p2; improved = true; }
                        else (ord2[i], ord2[j]) = (ord2[j], ord2[i]);
                    }
                if (!improved) break;
            }
            Array.Copy(ord2, bestOrd, n);
        }
        // Leave the planner's "last" fields describing bestOrd.
        Fill(bestOrd, n, face); double fin = b.Score(h, out int p3);
        lastPrimary = p3; lastHits = b.lastHits; lastRedN = b.lastRedN; lastRedCount = b.lastRedCount; lastPoolN = h.poolN;
        return fin;
    }

    /// <summary>How well an order feeds the face-growth cards (only compared between orders of equal score).</summary>
    double Preference(int[] order, int n, int[] face)
    {
        int f = order[0], l = order[n - 1]; var df = dice[f]; var dl = dice[l]; int pf = df.pip[face[f]], pl = dl.pip[face[l]]; double dir = b.lowBuild ? -1 : 1, s = 0;
        if (b.cnt[119] > 0 && !df.temp) { int same = 0; for (int k = 0; k < 6; k++) if (df.pip[k] == pf) same++; if (same < 6) s += 100 * (dir * pf + 3 * same); }
        if (b.cnt[117] > 0 && !dl.temp && !dl.gold[face[l]]) s += 10 * (6 + pl);
        if (b.cnt[127] > 0 && n >= P.p127min && !dl.temp) s += 20 * dir * (pf + (df.gold[face[f]] ? 3 : 0) - pl - (dl.gold[face[l]] ? 3 : 0));
        return s;
    }

    readonly int[] hcBuf = new int[64];
    public int exactLimit = 6;

    /// <summary>A submission that must hold an exact number of dice; -1 = no such rule. p1.1.2 retired MustFill (B01),
    /// so no modifier asks for one any more; the hook stays for the search code below.</summary>
    int Need(int locked, int rolled) => -1;
    /// <summary>Grows or trims `add` to exactly `count` of the rolled dice (highest pips are added, lowest index removed).</summary>
    int Fit(int add, int rolled, int count, int[] face)
    {
        while (Pop(add) > count) add &= add - 1;
        while (Pop(add) < count)
        {
            int pick = -1; for (int i = 0; i < m; i++) if ((rolled >> i & 1) != 0 && (add >> i & 1) == 0 && (pick < 0 || Eff(i, face) > Eff(pick, face))) pick = i;
            if (pick < 0) break; add |= 1 << pick;
        }
        return add;
    }

    /// <summary>With many free dice the exact subset search is too slow; use structured candidates plus hill climbing.</summary>
    double BestCompleteHeur(int locked, int rolled, int rolls, int used, int[] face, out int add)
    {
        int nc = Hold(locked, rolled, face, hcBuf, 0); double best = -1; add = 0; int nl = Pop(locked), room = K - nl, need = Need(locked, rolled);
        int top = 0;
        for (int t = 0; t < room; t++)
        {
            int pick = -1; for (int i = 0; i < m; i++) if ((rolled >> i & 1) != 0 && (top >> i & 1) == 0 && (pick < 0 || Eff(i, face) > Eff(pick, face))) pick = i;
            if (pick < 0) break; top |= 1 << pick;
        }
        hcBuf[nc++] = top;
        if (b.cnt[149] + b.cnt[26] > 0 && nl == 0)
        {
            // Single-die cards: the one die with the largest rough contribution.
            int one = -1; for (int i = 0; i < m; i++) if ((rolled >> i & 1) != 0 && (one < 0 || Weight(i, face) > Weight(one, face))) one = i;
            if (one >= 0) hcBuf[nc++] = 1 << one;
        }
        for (int k = 0; k < nc; k++)
        {
            int a = need < 0 ? hcBuf[k] : Fit(hcBuf[k], rolled, need - nl, face);
            int tot = locked | a; if (tot == 0) continue;
            double v = EvalMask(tot, rolled & ~a, rolls, used, face); if (v > best) { best = v; add = a; }
        }
        for (int pass = 0; pass < 6; pass++)
        {
            bool improved = false;
            if (need < 0)
                for (int i = 0; i < m; i++)
                {
                    if ((rolled >> i & 1) == 0) continue;
                    int a2 = add ^ (1 << i); if (nl + Pop(a2) > K || (locked | a2) == 0) continue;
                    double v = EvalMask(locked | a2, rolled & ~a2, rolls, used, face); if (v > best) { best = v; add = a2; improved = true; }
                }
            else
                // The count is fixed, so climb by exchanging one chosen die for one left out.
                for (int i = 0; i < m; i++)
                {
                    if ((add >> i & 1) == 0) continue;
                    for (int j = 0; j < m; j++)
                    {
                        if ((rolled >> j & 1) == 0 || (add >> j & 1) != 0) continue;
                        int a2 = add & ~(1 << i) | 1 << j;
                        double v = EvalMask(locked | a2, rolled & ~a2, rolls, used, face); if (v > best) { best = v; add = a2; improved = true; break; }
                    }
                }
            if (!improved) break;
        }
        return best < 0 ? 0 : best;
    }

    /// <summary>Best submission available right now: the locked dice plus any subset `add` of the freshly rolled ones;
    /// the rolled dice that are not added are the pool dice of that submission.</summary>
    double BestComplete(int locked, int rolled, int rolls, int used, int[] face, out int add)
    {
        if (Pop(rolled) > exactLimit) return BestCompleteHeur(locked, rolled, rolls, used, face, out add);
        double best = -1; add = 0; int nl = Pop(locked), need = Need(locked, rolled);
        for (int a = rolled; ; a = (a - 1) & rolled)
        {
            int tot = locked | a, k = nl + Pop(a);
            if (tot != 0 && k <= K && (need < 0 || k == need)) { double v = EvalMask(tot, rolled & ~a, rolls, used, face); if (v > best) { best = v; add = a; } }
            if (a == 0) break;
        }
        return best < 0 ? 0 : best;
    }

    int Trim(int mask, int room) { while (Pop(mask) > room) mask &= mask - 1; return mask; }

    int Hold(int locked, int rolled, int[] face, int[] buf, int addS)
    {
        int n = 0, room = K - Pop(locked);
        buf[n++] = 0; if (addS > 0) buf[n++] = addS;
        if (room <= 0) return n;
        for (int v = 0; v < 9; v++) grp[v] = 0;
        int blue = 0, redm = 0, odd = 0, distinct = 0;
        for (int i = 0; i < m; i++)
        {
            if ((rolled >> i & 1) == 0) continue;
            int v = Eff(i, face); if (grp[v] == 0) distinct |= 1 << i; grp[v] |= 1 << i;
            if (dice[i].red[face[i]]) redm |= 1 << i; else blue |= 1 << i;
            if ((v & 1) == 1) odd |= 1 << i;
        }
        int g1 = 0, g2 = 0, g3 = 0;
        for (int v = 6; v >= 1; v--)
        {
            int g = grp[v]; if (g == 0) continue;
            buf[n++] = Trim(g, room); if ((g & blue) != 0 && (g & redm) != 0) { buf[n++] = Trim(g & blue, room); buf[n++] = Trim(g & redm, room); }
            if (Pop(g) > Pop(g1)) { g3 = g2; g2 = g1; g1 = g; } else if (Pop(g) > Pop(g2)) { g3 = g2; g2 = g; } else if (Pop(g) > Pop(g3)) g3 = g;
        }
        buf[n++] = Trim(g1 | g2, room); buf[n++] = Trim(g1 | g2 | g3, room);
        buf[n++] = Trim(blue, room); buf[n++] = Trim(redm, room); buf[n++] = Trim(distinct, room);
        if (b.cnt[13] + b.cnt[14] > 0) buf[n++] = Trim(odd, room);
        if (b.cnt[144] > 0) buf[n++] = Trim(rolled & ~odd, room);
        if (b.cnt[104] + b.cnt[18] > 0) { int half = Math.Min(Pop(redm), Pop(blue)); if (half > 0) buf[n++] = Trim(Trim(redm, Math.Min(half + 1, (room + 1) / 2)) | Trim(blue, Math.Min(half + 1, (room + 1) / 2)), room); }
        if (b.cnt[11] > 0) buf[n++] = Trim(Trim(grp[2], 2) | Trim(grp[3], 2), room);
        if (b.cnt[66] > 0) { int lowm = 0; for (int v = 1; v <= 8; v++) if (P.p66[v]) lowm |= grp[v]; buf[n++] = Trim(lowm, room); }
        if (b.cnt[80] > 0)
        {
            int pairs = 0;
            for (int a = 1; a * 2 < P.p80sum && a <= 8; a++) { int o = P.p80sum - a; if (o > 8) continue; int k = Math.Min(Pop(grp[a]), Pop(grp[o])); pairs |= Trim(grp[a], k) | Trim(grp[o], k); }
            buf[n++] = Trim(pairs, room);
        }
        int u = 0;
        for (int i = 0; i < n; i++) { bool dup = false; for (int j = 0; j < u; j++) if (buf[j] == buf[i]) { dup = true; break; } if (!dup) buf[u++] = buf[i]; }
        return u;
    }

    int SampleFace(FDie d) { double x = rng.NextDouble(); int f = 0; while (x >= d.cdf[f]) f++; return f; }

    /// <summary>True while sampled futures are being valued: the order search then uses only constructed candidates
    /// (no permutations, a few first dice). The hand that is really on the table is always searched in full.</summary>
    bool light;

    double EVRoll(int locked, int alive, int r, int used, int[] faceIn, int depth, bool c05used, int limit, int samples)
    {
        bool outer = light; light = true;
        double value = EVRollCore(locked, alive, r, used, faceIn, depth, c05used, limit, samples);
        light = outer; return value;
    }

    double EVRollCore(int locked, int alive, int r, int used, int[] faceIn, int depth, bool c05used, int limit, int samples)
    {
        int[] f = faceBuf[depth]; double sum = 0;
        for (int s = 0; s < samples; s++)
        {
            Array.Copy(faceIn, f, m);
            int aliveNow = alive, rolled = 0;
            for (int i = 0; i < m; i++)
            {
                int bit = 1 << i; if ((alive & bit) == 0 || (locked & bit) != 0) continue;
                var d = dice[i];
                f[i] = SampleFace(d); rolled |= bit;   // p1.1.1: glass never breaks on a roll
            }
            int r2 = r - 1, used2 = used + 1; bool c05 = c05used;
            if (r2 == 0 && !c05 && b.cnt[5] > 0) { int un = Pop(aliveNow) - Pop(locked); if (un >= 1 && un <= 2) { r2 += 3 * b.cnt[5]; c05 = true; } }
            double best = 0; int addS = 0;
            if ((locked | rolled) != 0) best = U(BestComplete(locked, rolled, r2, used2, f, out addS));
            if (r2 > 0 && depth < limit)
            {
                int[] cand = candBuf[depth]; int nc = Hold(locked, rolled, f, cand, addS);
                for (int k = 0; k < nc; k++)
                {
                    int L2 = locked | cand[k]; if ((aliveNow & ~L2) == 0) continue;
                    double v = EVRoll(L2, aliveNow, r2, used2, f, depth + 1, c05, limit, s1); if (v > best) best = v;
                }
            }
            else if (r2 > 0 && burn && (locked | addS) != 0 && (rolled & ~addS) != 0)
            {
                // Look-ahead horizon reached with rolls left: estimate "lock this hand and throw the leftover rolls at
                // the pool dice" by scoring the same submission with every remaining roll used.
                double v = U(EvalMask(locked | addS, rolled & ~addS, 0, used2 + r2, f)); if (v > best) best = v;
            }
            sum += best;
        }
        return sum / samples;
    }

    /// <summary>Returns the dice to lock now; submit=true means lock them and submit. `r` = rolls left, `used` = rolls thrown.</summary>
    public int Decide(int locked, int alive, int rolled, int r, int used, int[] face, bool c05used, out bool submit)
    {
        int addS = 0; double raw = (locked | rolled) == 0 ? 0 : BestComplete(locked, rolled, r, used, face, out addS);
        submit = true; lastDecideValue = U(raw);
        if (r <= 0 || raw >= needed) return addS;
        int[] cand = candBuf[0]; int nc;
        if (Pop(rolled) <= fullEnum) { nc = 0; for (int a = rolled; ; a = (a - 1) & rolled) { cand[nc++] = a; if (a == 0) break; } }
        else nc = Hold(locked, rolled, face, cand, addS);
        ulong seed = rng.Next();
        Span<double> val = stackalloc double[nc];
        for (int k = 0; k < nc; k++)
        {
            int L2 = locked | cand[k];
            if (Pop(L2) > K || (alive & ~L2) == 0) { val[k] = -1; continue; }
            rng.s = seed; val[k] = EVRoll(L2, alive, r, used, face, 1, c05used, 1, depthMax >= 2 && r >= 2 ? sQuick : s0);
        }
        double bestV = U(raw); int bestH = -1;
        if (depthMax >= 2 && r >= 2)
        {
            for (int t = 0; t < keepTop; t++)
            {
                int top = -1; for (int k = 0; k < nc; k++) if (val[k] >= 0 && (top < 0 || val[k] > val[top])) top = k;
                if (top < 0) break;
                rng.s = seed ^ 0x5bd1e995UL; double v = EVRoll(locked | cand[top], alive, r, used, face, 1, c05used, 2, s0);
                val[top] = -1;
                if (v > bestV * 1.01) { bestV = v; bestH = cand[top]; }
            }
        }
        else
        {
            for (int k = 0; k < nc; k++) if (val[k] > bestV * 1.01) { bestV = val[k]; bestH = cand[k]; }
        }
        rng.s = seed * 0x2545F4914F6CDD1DUL + 99; lastDecideValue = bestV;
        if (bestH < 0) return addS;
        submit = false; return bestH;
    }

    /// <summary>Plays one simulated hand with this build. The physical outcome of die i on roll k comes from rollRng
    /// in a fixed layout so that two builds compared with the same seed see the same dice.</summary>
    public double PlayHand(out int primary, out int nSub)
    {
        // p1.1.2: K follows the build's capacity, and the rolls never exceed what the hand can pay under TollPerRoll (rollCap).
        K = b.capacity;
        int[] face = faceBuf[0]; int locked = 0, alive = startAlive, r = Math.Min(b.rollsPerHand, b.rollCap), used = 0; bool c05 = false;
        ulong rollSeed = rollRng.Next(); int rollNo = 0; lastBroken = 0;
        while (true)
        {
            int rolled = 0;
            for (int i = 0; i < m; i++)
            {
                int bit = 1 << i; if ((alive & bit) == 0 || (locked & bit) != 0) continue;
                var one = new Rng(rollSeed + (ulong)(rollNo * 64 + i) * 7919UL);
                var d = dice[i];
                double x = one.NextDouble(); int f = 0; while (x >= d.cdf[f]) f++;
                face[i] = f; rolled |= bit;
            }
            r--; rollNo++; used++; lastRollsUsed = used;
            if (r == 0 && !c05 && b.cnt[5] > 0) { int un = Pop(alive) - Pop(locked); if (un >= 1 && un <= 2) { r += 3 * b.cnt[5]; c05 = true; } }
            if (b.rollCap != int.MaxValue && r > b.rollCap - used) r = Math.Max(0, b.rollCap - used);
            if ((locked | rolled) == 0) { primary = -1; nSub = 0; lastHits = default; lastRedN = 0; lastRedCount = 0; lastPoolN = 0; bestN = 0; return 0; }
            int add = Decide(locked, alive, rolled, r, used, face, c05, out bool submit);
            locked |= add;
            if (submit)
            {
                double v = FinalEval(locked, alive & ~locked, r, used, face, steer); primary = lastPrimary; nSub = Pop(locked); lastAlive = alive; lastRollsLeft = r;
                // p1.1.1 section 7.3: every submitted glass die breaks with glassBreak after the submission.
                lastBroken = 0;
                for (int i = 0; i < m; i++) if ((locked >> i & 1) != 0 && dice[i].glass && new Rng(rollSeed + (ulong)(8192 + i) * 104729UL).NextDouble() < b.glassBreak) lastBroken |= 1 << i;
                return v;
            }
        }
    }
}
