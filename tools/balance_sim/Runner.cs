// Full-run bot. Drives the real GameSession with legal commands only; it sees what a player sees
// (current faces, shop offers, prices, the cycle panel) and never reads RNG state. Planning uses its own random stream.
// p1.1.0: each same-name card is an independent instance; boss loot is decided before other shop actions.
// p1.1.1: growth without a cap (start + catch-up + grown part), unique multiplier cards, the free cultivation slot,
// two-face and self-selected die upgrades, glass that breaks after a submission, UnlockDie (C154 / key ring), and the
// per-stage fields the target calibration reads (StageLog, CardSnap, ShelfSnap, UpgradeLog).
// Three-stage cycles, gift groups and heuristics are documented in README.md.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DiceCraft.Core;

/// <summary>p1.1.1: one card of the build as a stage is entered (or as the run ends). value = what a growth card is
/// worth now (start + catch-up + grown part: hundredths, or points for base growth; 0 for other cards), growthKind =
/// additive / base / multiplier / "" ; star = C137's pip (0 before the stage draws it); cultivated = permanent faces
/// a cultivation card has rewritten (0-24); slotFree = it takes no ordinary slot (slotless, or the free cultivation card).
/// p1.1.5: growthKind also handAdd / conditionalAdditive / perItemBase (RULES_DELTA 6.1).</summary>
public sealed class CardSnap
{
    public string instanceId, id, enchant, growthKind = "";
    public int position, star, cultivated; public long growth, catchup, value; public bool slotFree;
    /// <summary>p1.1.6: 1 = a diamond card (star level 2; `star` above stays C137's pip); every enchantment of the card in
    /// order (`enchant` stays the first one); `value` stays the one-star growth value (a diamond reads four times it, a
    /// diamond growth multiplier 1 + 1.5 x its excess over 1).</summary>
    public int diamond; public List<string> enchants = new List<string>();
}
/// <summary>p1.1.6: one automatic merge (the stage the shop followed, the card, the instance kept, by = "shelf" or "loot").</summary>
public sealed class MergeLog { public int stage; public string id, instanceId, by; }
/// <summary>p1.1.6: one decision on the loot "diamond upgrade" (L7): the cycle and stage of the boss, the card made a
/// diamond or "GOLD", whether that card is on the unique list, how many cards were on offer, and their ids.</summary>
public sealed class DiamondLootLog { public int cycle, stage, options; public string pick, instanceId; public bool unique; public List<string> offered = new List<string>(); }
/// <summary>p1.1.6: a diamond card held at the end of the run and how it became one ("merge" or "upgrade").</summary>
public sealed class DiamondCardLog { public string id, instanceId, origin; }
/// <summary>p1.1.6 run --dump-states: one won run as it entered the last stage (the session's full RunState, without its
/// command receipts and last effects). W5B: startSet = the run's starting set (the state carries it too).</summary>
public sealed class StateDump { public uint seed; public string difficulty, startSet, configVersion, configSha256; public RunState state; }

/// <summary>p1.1.6 W5C (docs/specs/v116/RULES_DELTA.md 10, 11-d): what a won run did in endless mode (run --endless, or the
/// `endless` command from a saved won state). entered = EnterEndless was accepted (refusal = GameSession.EnterEndlessError()
/// when it was not); endlessStagesCleared = RunState.EndlessStagesCleared() at the end, endlessGroupsCleared = whole groups of
/// three among them; endlessStoppedAt = N of "endless stopped at stage N" (RunState.endlessStoppedAt; 0 when capped),
/// stopReason = the session's failureReason, or "capped" when the run reached the group cap (--endless-max-groups) and was
/// stopped there (endlessCapped) - an error, never a silent truncation (DEV_PLAN 14). error = an exception of the endless part
/// (the main line stands as it was at RunWon). entryLoot / groupPlan = the loot kind drawn on entering and every endless
/// group's plan as "modifier:loot". powerOverTarget = per endless stage entered, the bot's estimate as it entered the stage
/// over the target played (StageLog.power / target). goldAtStop and enchantsAtStop (enchantments per live card) describe the
/// terminal state; enchantsAtWin the won state. diamondPicks / mergedCards = the diamond upgrades ("GOLD" for the cash-out)
/// and the merges of the endless part. entryShop = the shop that comes with entering (it follows stage 24); run = the endless
/// part as a RunLog: its stages (stage = place + 1, so endless stage 1 is 25), merges, diamond-upgrade decisions, self-checks
/// and terminal build. targetChecks / targetMismatch: every endless stage preview compares the session's targets with
/// StageTable.EndlessTargets and with the simulator's own reading of RULES_DELTA 10.2 (expected 0 mismatches). badNumbers: a
/// negative gold or score, a target or estimate that is not a finite positive number (expected 0). b11 = DEV_PLAN 10 B11.</summary>
public sealed class EndlessLog
{
    public bool entered, endlessCapped; public string refusal, error, stopReason, entryLoot; public int maxGroups, endlessStagesCleared, endlessGroupsCleared, endlessStoppedAt;
    public List<string> groupPlan = new List<string>(); public List<double> powerOverTarget = new List<double>(); public long goldAtStop;
    public List<int> enchantsAtStop = new List<int>(), enchantsAtWin = new List<int>(); public List<string> diamondPicks = new List<string>(), mergedCards = new List<string>();
    public StageLog entryShop; public RunLog run;
    public int targetChecks, targetMismatch, badNumbers; public string firstTargetMismatch, firstBadNumber;
    public B11Log b11; public double seconds;
}
/// <summary>p1.1.6 W5C (DEV_PLAN 10 B11): the bot's power (Runner.MeasurePower: mean hand x submissions, `hands` simulated hands,
/// no boss modifier, no growth projection, one seed per run) of a state as it stands and with every enchantment of every card
/// removed (all cards kept, also when the slotless ones would no longer fit; the roll and submission budgets and the empty slots
/// are what the rules core computes for the bare cards). won = the won state (RunWon, before EnterEndless), valued for endless
/// stage 1; stop = the state as the stage the run stopped at was entered (its preview; with the cap, the first stage past it),
/// valued for that stage. ratio = bare / full; the enchantments' share of the power is 1 - ratio.</summary>
public sealed class B11Log
{
    public int hands, wonStage, stopStage, wonEnchants, stopEnchants;
    public double wonPower, wonPowerBare, wonRatio, stopPower, stopPowerBare, stopRatio;
}
/// <summary>p1.1.6 W5C `run --dump-won`: one won run at RunWon, before EnterEndless, with everything the bot needs to play its
/// endless part exactly as `run --endless` does (the `endless` command): the state (command receipts, last effects and last
/// random results left out - no rule reads them; seq keeps the command ids going), the bot's memory, and the main-line record
/// (its stages feed the habits the shop estimates read). configSha256 = the bytes of the configuration; configShaWithoutEndless
/// = the configuration without its `endless` block (Program.ConfigHashWithoutEndless): the `endless` command refuses a
/// configuration whose second hash differs.</summary>
public sealed class WonState
{
    public int format = 1; public uint seed; public string difficulty, startSet, configVersion, configSha256, configShaWithoutEndless;
    public BotMemory bot; public RunLog main; public RunState state;
}
/// <summary>p1.1.6 W5C: the bot's state outside the RunState that its later decisions depend on (see Runner.Memory).</summary>
public sealed class BotMemory
{
    public int seq; public ulong strongRng, strongRoll, cheapRng, cheapRoll; public string dealtHand;
    public Dictionary<string, string> diamondOrigin = new Dictionary<string, string>();
    public bool weak, prepared, lab, noDiamondPick, personaActive; public string persona; public string[] grant = Array.Empty<string>();
}
/// <summary>p1.1.6 W5B: the start of one hand as the session dealt it. rolls = the hand's rolls before its first roll;
/// enchants = roll enchantments the session counted for it (rollBonusSourceIds); bonus = the stage's item rolls (I07);
/// mod = the boss modifier in force ("" for none or lifted) and its fixedRolls / rollsDelta (0 when it has none);
/// mine = the bot's own budget for that hand (Build.rollsPerHand), which must equal rolls.</summary>
public sealed class HandRollLog { public int rolls, enchants, bonus, fixedRolls, rollsDelta, mine; public string mod; }
/// <summary>p1.1.1 BX-10: one controller of the first shelf of a shop, as the bot found it.</summary>
public sealed class ShelfSnap { public string id, enchant; public long price; public bool affordable, unique; }
/// <summary>p1.1.1 BX-14: one die upgrade transaction. via = shelf / self (self-selected) / free (gift or loot).</summary>
public sealed class UpgradeLog { public string id, via; public int faces; public long price; }

public sealed class StageLog
{
    // ---- p1.1.1 calibration fields ----
    /// <summary>The bot's estimate when the stage was entered, per hand: mean and 25th-percentile hand, and the
    /// submissions it counted on. handMeanOverTarget / handP25OverTarget divide by the target actually played
    /// (power / target = handMeanOverTarget x subsBudget).</summary>
    public double handMean, handP25, handMeanOverTarget, handP25OverTarget; public int subsBudget;
    /// <summary>Highest single submission of the stage (real session score).</summary>
    public double bestHand;
    /// <summary>The build as the stage was entered: cards in order, hand and colour levels above 0, dice count is `dice`, gold is `goldStart`.</summary>
    public List<CardSnap> build = new List<CardSnap>();
    public Dictionary<string, int> handLevels = new Dictionary<string, int>(), colorLevels = new Dictionary<string, int>();
    /// <summary>Gold faces and glass dice among the permanent dice as the stage was entered.</summary>
    public int goldFaces, glassDice, permanentDice;
    /// <summary>BX-17, boss stages only: for every growth card, power of the build without it / power with it (no
    /// modifier, mean stage total). Key = instanceId + ":" + definition.</summary>
    public Dictionary<string, double> growthShare;
    /// <summary>BX-10: the first shelf of the shop after this stage (before any refresh), and the gold the bot had then.</summary>
    public List<ShelfSnap> shelf = new List<ShelfSnap>(); public long shelfGold; public int shopCycle;
    /// <summary>BX-14: die upgrade transactions in the shop after this stage.</summary>
    public List<UpgradeLog> upgrades = new List<UpgradeLog>();
    /// <summary>Dice unlocked during the stage with the free unlock of C154 / with a key ring use (I13).</summary>
    public int unlocksFree, unlocksKey;
    /// <summary>Submitted glass dice that broke during the stage.</summary>
    public int glassBroken;
    public int stage, subsUsed, unusedSubs, dice, ctrl, slots, itemsUsed;
    /// <summary>normal / pressure / boss.</summary>
    public string kind;
    public bool risk, riskOffered, cleared;
    /// <summary>p1.1.1: a submission of this stage beat the run's highest single hand (what C125 grows on).</summary>
    public bool recordBroken;
    /// <summary>target = the target actually played (pressure x1.5, TargetPercent, after a lifted modifier);
    /// targetBase = the stage's normal target. power / safe = the bot's estimate for the stage as it was entered
    /// (modifier in force unless lifted); powerRaw / safeRaw = the same build without any modifier;
    /// powerMod / safeMod / targetMod = with the boss modifier in force (boss stages only, also when it was lifted).</summary>
    public double target, targetBase, score, power, safe, powerRaw, safeRaw, powerMod, safeMod, targetMod;
    /// <summary>Boss modifier of the stage; nullifiedBy = "C131" or "I08" when it was lifted.</summary>
    public string modifier, nullifiedBy;
    /// <summary>Loot kind offered in the shop after this (boss) stage, its offers, and what the bot took ("GOLD" = the gold option).</summary>
    public string lootKind;
    public string lootDecision;
    public int lootPicks, lootPicksAvailable;
    public long goldStart, reward, unused, interest, pig, ctlIncome, goldAfterSettle, spent, goldAfterShop;
    public List<string> bought = new List<string>(), gifts = new List<string>(), lootOffered = new List<string>(), lootTaken = new List<string>();
    /// <summary>offered = controllers seen on the shelf of the shop after this stage; granted = controllers received at
    /// stage end (C112); items = items used during the stage.</summary>
    public List<string> offered = new List<string>(), granted = new List<string>(), items = new List<string>();
    /// <summary>Accepted acquisitions with another copy held immediately before the purchase (after any sale).</summary>
    public List<string> duplicateBought = new List<string>(), duplicateLoot = new List<string>();
    /// <summary>p1.1.6: cards merged into a diamond in the shop after this stage.</summary>
    public List<string> merged = new List<string>();
    /// <summary>p1.1.6 W5B: every hand of the stage as it was dealt (see HandRollLog).</summary>
    public List<HandRollLog> handRolls = new List<HandRollLog>();
    /// <summary>p1.1.6 W5C: the endless stage number and its group (StageTable.At; both 0 on the main line).</summary>
    public int endlessStage, endlessGroup;
    /// <summary>p1.1.7 (docs/specs/v117/RULES_DELTA.md 8-c): what the trait of the run had grown to as the stage was entered (0
    /// for a trait that does not grow, and without one); the eight-sided dice among the permanent dice then.</summary>
    public long traitGrowth; public int eightSidedDice;
    /// <summary>p1.1.7 (8-b): the submissions of the stage; the ones the red group took part in (see RedHand); the sum of their
    /// scores and of the part of it that the red-group factor made: score x (1 - 1 / factor).</summary>
    public int hands, redHands; public double handScore, redScore;
    public string[] controllers = Array.Empty<string>();
    /// <summary>--lab, boss stages only: for every modifier that could have been drawn for this cycle, the share of this
    /// build's power it takes away (0..1) with the controllers as they stand, and - for the modifiers that disable the
    /// leftmost controllers - the same after the best reordering the bot can find.</summary>
    public Dictionary<string, double> lab, labOrdered;
}
public sealed class RunLog
{
    public uint seed; public bool won; public int reached; public string fail; public double seconds, secShop, secPreview, secHands, secPower; public int powerCalls;
    /// <summary>Diagnostics: seconds and calls of power estimates by what they were for.</summary>
    public Dictionary<string, double> powerSecondsBy = new Dictionary<string, double>(); public Dictionary<string, int> powerCallsBy = new Dictionary<string, int>();
    /// <summary>Submissions whose score the planner predicted before submitting (builds without the random C53),
    /// and how many of those the real session scored differently.</summary>
    public int predicted, mispredicted; public string firstMisprediction;
    /// <summary>Optional commands (items, gifts) the session refused; the bot carries on. Expected to stay 0.</summary>
    public int rejected; public string firstRejection;
    /// <summary>Every rejected command issued in Shop, including mandatory commands. Expected 0.</summary>
    public int shopRejected; public string firstShopRejection;
    public List<string> shopRejections = new List<string>();
    /// <summary>Actual surviving copies at the terminal state, rather than the entering-stage snapshot.</summary>
    public Dictionary<string, int> finalCopies = new Dictionary<string, int>();
    /// <summary>Stage previews where the session's quoted budgets differ from the rules the bot plans with. Expected 0.</summary>
    public int quoteMismatch; public string firstQuoteMismatch;
    public List<StageLog> stages = new List<StageLog>();
    // ---- p1.1.1 ----
    /// <summary>Stage the run died in (0 = won) and its kind; the build at the terminal state (cultivation counts after the last stage).</summary>
    public int failStage; public string failKind;
    public List<CardSnap> finalBuild = new List<CardSnap>();
    public int unlocksFree, unlocksKey; public double highestHand;
    // ---- p1.1.2 W5b ----
    /// <summary>--persona: the archetype played (null = the general bot), whether it formed (two core cards held by
    /// stage 10), the stage it formed in (0 = never) and the core cards held at the end.</summary>
    public string persona; public bool formed; public int formedStage, coreAtEnd;
    // ---- p1.1.5 ----
    /// <summary>The difficulty the run was started with (D1..D5), and the hand and colour levels above 0 at the end.</summary>
    public string difficulty; public Dictionary<string, int> finalLevels = new Dictionary<string, int>();
    // ---- p1.1.6 (docs/specs/v116/RULES_DELTA.md 3, 4) ----
    /// <summary>Automatic merges and diamond-upgrade decisions in order; the diamond cards held at the end with their origin;
    /// the loot kinds of the run's eight cycles as planned at its start ("-" for the last cycle).</summary>
    public List<MergeLog> merges = new List<MergeLog>(); public List<DiamondLootLog> diamondLoot = new List<DiamondLootLog>();
    public List<DiamondCardLog> diamondsFinal = new List<DiamondCardLog>(); public List<string> lootPlan = new List<string>();
    // ---- p1.1.6 W5B (docs/specs/v116/RULES_DELTA.md 9) ----
    /// <summary>The run's starting set (the session's RunState.startingSetId); the run as NewRun left it: every die's faces
    /// in id order as pip + colour letter ("1r2b3b4r5b6b"; p1.1.7: + "g" for a gold face, eight faces for a d8), the cards held, the colour levels above 0, the card slots; at the
    /// end, the card slots and how many were bought (O08).</summary>
    public string startSet; public List<string> startDice = new List<string>(), startCards = new List<string>();
    public Dictionary<string, int> startColorLevels = new Dictionary<string, int>(); public int startSlots, finalSlots, slotPurchases;
    /// <summary>Hands whose rolls as dealt differ from the bot's own budget (Build.rollsPerHand). Expected 0.</summary>
    public int rollMismatch; public string firstRollMismatch;
    // ---- p1.1.6 W5C (docs/specs/v116/RULES_DELTA.md 10) ----
    /// <summary>run --endless / the `endless` command: the endless part of a won run (null otherwise). Everything above
    /// describes the main line as it stood at RunWon (the terminal build, levels and copies included).</summary>
    public EndlessLog endless;
    // ---- p1.1.7 (docs/specs/v117/RULES_DELTA.md 8-b, 8-c) ----
    /// <summary>The trait of the run ("" = none) and, at the end of the main line, what it had grown to, the gold faces on
    /// permanent dice, the permanent dice and the eight-sided ones among them.</summary>
    public string trait = ""; public long finalTraitGrowth; public int finalGoldFaces, finalPermanentDice, finalEightSidedDice;
    /// <summary>Submissions of the main line and the ones the red group took part in; the share of the points scored that the
    /// red-group factor made. redLed = more than half of the submissions had the red group in them.</summary>
    public int Hands => stages.Sum(s => s.hands); public int RedHands => stages.Sum(s => s.redHands);
    public double RedScoreShare { get { double all = stages.Sum(s => s.handScore); return all <= 0 ? 0 : stages.Sum(s => s.redScore) / all; } }
    public bool RedLed => 2 * RedHands > Hands;
}

/// <summary>p1.1.2 W5b (UPDATE_PROPOSAL D6, v1.1.1 BALANCE_PLAN 8.2 method two): a strategy script for the bot. Core
/// cards are valued up, support cards a little, conflicting cards down; hand and colour levels of the line and the
/// matching die upgrades get a small bonus; a shelf without a core card is refreshed (at most twice a shop). Without two
/// core cards by stage 10 the bot falls back to the general play and the run counts as not formed.</summary>
public sealed class Persona
{
    public string id, name; public HashSet<string> core, aux, conflict, hands, upgrades;
    static HashSet<string> S(string ids) => new HashSet<string>(ids.Split(' ', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
    public static readonly Persona[] All =
    {
        new Persona { id = "same", name = "同点", core = S("C31 C87 C85 C84 C30"), aux = S("C27 C28 C82 C86 C143 C43 C54"), conflict = S("C83 C142 C88 C81 C29"),
            hands = S("pair two_pair trips full_house three_pair quads two_trips five_kind four_pair six_kind seven_kind eight_kind"), upgrades = S("U08") },
        new Persona { id = "red", name = "红组", core = S("C25 C69 C73 C146 C57"), aux = S("C24 C26 C15"), conflict = S("C02 C56 C39 C18 C104"),
            hands = S("all_red"), upgrades = S("U03") },
        new Persona { id = "gold", name = "镀金", core = S("C89 C117"), aux = S("C115 C60"), conflict = S(""), hands = S(""), upgrades = S("U06") },
        new Persona { id = "fives", name = "全5/全6", core = S("C122 C49 C67 C71"), aux = S("C126 C34"), conflict = S("C66 C10 C17 C123 C35"),
            hands = S("five_kind six_kind quads"), upgrades = S("U08") },
        new Persona { id = "growth", name = "成长", core = S("C55 C62 C56 C57 C54 C58 C125 C129"), aux = S("C59 C60 C61 C132 C134 C51"), conflict = S(""), hands = S(""), upgrades = S("") },
        new Persona { id = "economy", name = "经济", core = S("C01 C44 C139 C138 C95 C96"), aux = S("C97 C133 C99 C140 C52"), conflict = S(""), hands = S(""), upgrades = S("") },
    };
    public static Persona Of(string id) => All.FirstOrDefault(p => p.id == id) ?? throw new ArgumentException("Unknown persona " + id + "; known: " + string.Join(", ", All.Select(p => p.id)));
    /// <summary>The bonus added to a candidate's gain (a log power ratio), by what it is.</summary>
    public double Adjust(string label, double gain)
    {
        string id = label.Split('(')[0].Split(':')[0];
        if (label.StartsWith("C", StringComparison.Ordinal))
        {
            if (core.Contains(id)) return gain + 0.08 + Math.Max(0, gain) * 0.5;
            if (aux.Contains(id)) return gain + 0.04 + Math.Max(0, gain) * 0.25;
            if (conflict.Contains(id)) return gain - 0.05;
            return gain;
        }
        if (label.StartsWith("up:", StringComparison.Ordinal) || label.StartsWith("study:", StringComparison.Ordinal))
            return hands.Contains(label.Substring(label.IndexOf(':') + 1)) ? gain + 0.03 : gain;
        return upgrades.Contains(id.Split('@')[0]) ? gain + 0.03 : gain;
    }
}

public sealed class BotOptions
{
    public bool weak;            // one-step look-ahead only, no interest reserve
    public int powerHands = 32;
    public double minGain = 0.06;   // below this a measured gain is indistinguishable from sampling noise
    public double riskFactor = 1.3; // pressure challenge: safe power must be at least this many times the x1.5 target
}

/// <summary>What the bot saw in its simulated hands with the current build; feeds the growth and economy estimates.</summary>
public sealed class HandStats
{
    public int hands, noRed, red3, half, dice, redDice, pool; public double rolls;
    /// <summary>p1.1.1: sum of the additive totals (hundredths) of the simulated hands.</summary>
    public double additive;
    public double MeanAdditive => hands == 0 ? 100 : additive / hands;
    public int[] prim = new int[14];   // 13 = scatter
    /// <summary>p1.1.5: simulated hands that met the trigger condition of each new growth card (Build.GrowthFlag), held or
    /// not; the rolls left when submitting, summed (C148 grows by them).</summary>
    public int[] flags = new int[(int)Build.GrowthFlag.Count]; public double rollsLeft;
    /// <summary>p1.2.0: the red group beyond C57's threshold (up to its cap), summed over the simulated hands.</summary>
    public double extraRed;
    public double Share(Build.GrowthFlag f) => hands == 0 ? 0 : flags[(int)f] / (double)hands;
    public void CopyFrom(HandStats from)
    {
        hands = from.hands; noRed = from.noRed; red3 = from.red3; half = from.half; dice = from.dice; redDice = from.redDice; pool = from.pool; rolls = from.rolls; additive = from.additive; rollsLeft = from.rollsLeft; extraRed = from.extraRed;
        Array.Copy(from.prim, prim, from.prim.Length); Array.Copy(from.flags, flags, from.flags.Length);
    }
    public double ShareNoRed => hands == 0 ? 0 : noRed / (double)hands;
    public double ShareRed3 => hands == 0 ? 0 : red3 / (double)hands;
    public double ShareHalf => hands == 0 ? 0 : half / (double)hands;
    public double RollsPerHand => hands == 0 ? 3 : rolls / hands;
    public double DicePerHand => hands == 0 ? 4 : dice / (double)hands;
    public double PoolPerHand => hands == 0 ? 1 : pool / (double)hands;
    public double RedShare => dice == 0 ? 0.5 : redDice / (double)dice;
    /// <summary>Chance that two consecutive hands share a primary hand (scatter counts).</summary>
    public double ShareSame => hands == 0 ? 0 : prim.Sum(x => (double)x * x) / ((double)hands * hands);
}

public sealed class Runner
{
    readonly GameConfig cfg; readonly Params P; readonly BotOptions opt;
    GameSession session; int seq; RunLog log; StageLog cur;
    readonly Planner strong = new Planner(), cheap = new Planner { depthMax = 1, s0 = 6, fullEnum = 0 };
    readonly Dictionary<string, long> paidThisShop = new Dictionary<string, long>();
    HashSet<string> enteringControllerIds = new HashSet<string>();
    ulong powerSeed; string powerTag = "preview";
    /// <summary>When set, every accepted command is recorded in the format the in-game capture tour replays.</summary>
    public List<Dictionary<string, object>> recorded;
    public bool recordReleaseHashes, stopAtFourthPreview;

    /// <summary>--prepared: before a boss whose modifier disables the leftmost controllers, move the controllers the build
    /// misses least to the left (a player who reads the stage intel). --lab: record the controlled modifier comparison.</summary>
    public static bool Prepared, Lab;
    /// <summary>p1.1.2 W5b --persona: the archetype script; null = the general bot. `persona` is the one in force for the
    /// current run (it falls back to null when the line has not formed by stage 10).</summary>
    public static Persona PersonaScript; Persona persona;
    int CoreHeld(RunState s) => persona == null ? 0 : s.controllers.Count(c => c.alive && persona.core.Contains(c.definitionId));
    static int PersonaCore(RunState s) => PersonaScript == null ? 0 : s.controllers.Count(c => c.alive && PersonaScript.core.Contains(c.definitionId));
    /// <summary>--grant I13,C154: content every run starts with (a test switch for mechanisms the bot rarely reaches;
    /// p1.1.5: also W6's granted-start tests, e.g. --grant C159,C29).</summary>
    public static string[] Grant = Array.Empty<string>();
    /// <summary>p1.1.5 --difficulty D1..D5: the difficulty every run is started with (NewRun's difficultyId).</summary>
    public static string Difficulty = GameConfig.DefaultDifficultyId;
    /// <summary>p1.1.6 W5B --start-set (RULES_DELTA 9.1-a): the starting set NewRun names; null = the command names none, and
    /// the session starts the standard set (as NewRun did before starting sets).</summary>
    public static string StartSet;
    /// <summary>p1.1.6 control switch (run --no-diamond-pick): the bot never takes a card of the diamond upgrade (it cashes the
    /// loot out, as the simulator did before it knew the kind). With a configuration that never merges this gives runs
    /// without any diamond (the one-star regression of W5A).</summary>
    public static bool NoDiamondPick;
    /// <summary>p1.1.6 run --dump-states: folder for the state of every won run as it entered the last stage (state_&lt;seed&gt;.json).</summary>
    public static string DumpDir, DumpConfigSha;
    RunState lastStageState;
    /// <summary>p1.1.6 W5C run --endless: a won run enters endless mode (EnterEndless) and plays on until it stops
    /// (EndlessEnded); at most EndlessMaxGroups groups (--endless-max-groups, default 30) - a run that clears them all is stopped
    /// at the next stage and reported as an error (EndlessLog.endlessCapped), never truncated silently (DEV_PLAN 14).</summary>
    public static bool Endless; public static int EndlessMaxGroups = 30;
    /// <summary>p1.1.6 W5C run --dump-won: folder for every won run at RunWon, before EnterEndless (won_&lt;seed&gt;.json, WonState);
    /// ConfigShaWithoutEndless is written into it (Program.ConfigHashWithoutEndless).</summary>
    public static string WonDir, ConfigShaWithoutEndless;
    /// <summary>p1.1.6 W5C: endless mode has no last stage. Where the bot's valuations count the stages, shops and bosses still
    /// to come (economy cards, growth horizon, glass, O05 / O08 / O10), a run in endless mode treats the stage
    /// EndlessStagesAhead places after the next one as if it were the last (no shop after it), exactly as the main line treats
    /// stage 24. 6 = two groups, the growth horizon of the main line (GrowthHorizon).</summary>
    public const int EndlessStagesAhead = 6;
    /// <summary>p1.1.6 W5C (B11): simulated hands per power measure of EndlessLog.b11.</summary>
    public static int B11Hands = 256;
    /// <summary>p1.1.6 W5C: a small batch (32 runs or fewer) prints a line as each endless group begins (a long endless run can
    /// be told apart from one that does not end).</summary>
    public static bool EndlessProgress;
    /// <summary>p1.1.6 W5C: once the run has entered endless mode, mainLog is the main-line record (frozen at RunWon) and `log`
    /// the endless part (EndlessLog.run); endlessPreview = the state as the latest endless stage was entered.</summary>
    RunLog mainLog; EndlessLog endlessLog; RunState endlessPreview; System.Diagnostics.Stopwatch clock; double mainSeconds;
    /// <summary>How each diamond of this run came to be, by instance id.</summary>
    readonly Dictionary<string, string> diamondOrigin = new Dictionary<string, string>(StringComparer.Ordinal);
    public static readonly System.Text.Json.JsonSerializerOptions DumpJson = new System.Text.Json.JsonSerializerOptions { IncludeFields = true, WriteIndented = false, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public Runner(GameConfig cfg, Params P, BotOptions opt) { this.cfg = cfg; this.P = P; this.opt = opt; if (opt.weak) { strong.depthMax = 1; strong.s0 = 8; } }

    CommandResult Send(CommandKind kind, Action<SessionCommand> configure)
    {
        var command = new SessionCommand { kind = kind, commandId = "b" + (++seq), expectedActionSequence = session.ActionSequence };
        configure?.Invoke(command);
        if (kind == CommandKind.ConfirmLocks) foreach (string id in command.dieIds) if (!session.TogglePending(id)) throw new Exception("Illegal pending " + id);
        var before = session.State;
        var offer = kind == CommandKind.Buy ? before.shop?.offers.FirstOrDefault(o => o.offerId == command.offerId) : null;
        long paid = offer == null ? 0 : session.GetOfferPrice(offer);
        bool duplicate = offer?.category == "controller" && before.controllers.Any(c => c.alive && c.definitionId == offer.contentId);
        var result = session.Execute(command);
        if (!result.accepted && before?.phase == "Shop")
        {
            string rejection = $"stage {before.stage.stageIndex + 1} {kind} {command.offerId ?? command.itemInstanceId ?? command.handId}: {result.error}";
            if (log.shopRejected++ == 0) log.firstShopRejection = rejection;
            log.shopRejections.Add(rejection);
        }
        if (result.accepted && duplicate) (offer.groupId == "LOOT" ? cur.duplicateLoot : cur.duplicateBought).Add(offer.contentId);
        if (result.accepted && offer?.category == "controller" && string.IsNullOrEmpty(offer.groupId)) paidThisShop[offer.controller.instanceId] = paid;
        if (result.accepted && result.receipt?.effects != null && before?.stage != null && offer != null)
        {
            // p1.1.6 (RULES_DELTA 3, 4): merges and diamond-upgrade decisions as the receipt states them (stage = the stage
            // the shop follows). A merged card keeps the instance id of the leftmost copy.
            int stageNo = before.stage.stageIndex + 1;
            foreach (var e in result.receipt.effects.Where(e => e.kind == "ControllersMerged"))
            {
                string kept = (e.detail ?? "").Split(':')[0];
                log.merges.Add(new MergeLog { stage = stageNo, id = e.sourceId, instanceId = kept, by = offer.groupId == "LOOT" ? "loot" : "shelf" }); diamondOrigin[kept] = "merge"; cur.merged.Add(e.sourceId);
            }
            var lootGroup = offer.groupId == "LOOT" ? before.shop.groups.FirstOrDefault(g => g.groupId == "LOOT") : null;
            if (lootGroup != null && lootGroup.kind == GameConfig.DiamondLootKindId)
            {
                var offered = before.shop.offers.Where(o => o.groupId == "LOOT" && o.category == GameSession.DiamondUpgradeCategory).ToList();
                bool gold = offer.category == "gold";
                // p1.1.6 W5C: the cycle through StageTable (endless group c is cycle 8 + c; the shop that comes with entering follows stage 24, cycle 8).
                log.diamondLoot.Add(new DiamondLootLog { cycle = StageTable.CycleOf(before.stage.stageIndex), stage = stageNo, pick = gold ? "GOLD" : offer.contentId, instanceId = gold ? null : offer.targetInstanceId,
                    unique = !gold && ControllerRules.IsUniqueController(offer.contentId, cfg), options = offered.Count, offered = offered.Select(o => o.contentId).ToList() });
                if (!gold) diamondOrigin[offer.targetInstanceId] = "upgrade";
            }
        }
        if (result.accepted && offer?.groupId == "LOOT")
        {
            if (cur.lootDecision == null) cur.lootDecision = offer.category == "gold" ? "cash-out" : "pick";
            if (offer.category != "gold") cur.lootPicks++;
        }
        if (result.accepted)
        {
            recorded?.Add(new Dictionary<string, object> {
                ["kind"] = kind.ToString(), ["seed"] = command.seed, ["risk"] = command.risk, ["offerId"] = command.offerId, ["itemInstanceId"] = command.itemInstanceId,
                ["targetDieId"] = command.targetDieId, ["targetFaceId"] = command.targetFaceId, ["handId"] = command.handId,
                ["dieIds"] = command.dieIds ?? Array.Empty<string>(), ["targetPips"] = command.targetPips ?? Array.Empty<int>(),
                // p1.1.1: the faces of a die upgrade and the upgrade of a self-selected one (UnlockDie only needs targetDieId).
                ["upgradeId"] = command.upgradeId, ["targetFaceIds"] = command.targetFaceIds ?? Array.Empty<string>() });
            if (recorded != null && command.kind == CommandKind.ReorderControllers)
                recorded[recorded.Count - 1]["controllerIds"] = command.controllerIds;
            // p1.1.5 (RULES_DELTA 8.3): NewRun carries the run's difficulty (a replay without it starts D1).
            if (recorded != null && command.kind == CommandKind.NewRun)
                recorded[recorded.Count - 1]["difficultyId"] = command.difficultyId;
            // p1.1.6 W5B (RULES_DELTA 9.1-a): and its starting set (null when it names none: the session starts std).
            if (recorded != null && command.kind == CommandKind.NewRun)
                recorded[recorded.Count - 1]["startingSetId"] = command.startingSetId;
            if (recordReleaseHashes)
                recorded[recorded.Count - 1]["stateHash"] = DiceCraft.Verification.ReplayState116.Hash(session);
        }
        return result;
    }
    /// <summary>A command the run cannot continue without.</summary>
    CommandResult Act(CommandKind kind, Action<SessionCommand> configure = null)
    {
        var result = Send(kind, configure);
        if (!result.accepted) throw new Exception("Rejected " + kind + ": " + result.error);
        return result;
    }
    /// <summary>An optional command (item, gift). A refusal is counted and reported, and the run goes on.</summary>
    bool Try(CommandKind kind, Action<SessionCommand> configure, string what)
    {
        var result = Send(kind, configure);
        if (result.accepted) return true;
        if (log.rejected++ == 0) log.firstRejection = $"stage {session.State.stage.stageIndex + 1} {kind} {what}: {result.error}";
        return false;
    }
    bool TryUse(OwnedItem item)
    {
        if (!Try(CommandKind.UseItem, c => c.itemInstanceId = item.instanceId, item.contentId)) return false;
        cur.itemsUsed++; cur.items.Add(item.contentId); return true;
    }

    public RunLog Play(uint seed) => Guarded(seed, () => PlayRun(seed));
    /// <summary>p1.2.0: where a run is that has taken this many seconds, else null. Read from another thread, so only a hint.</summary>
    public string Slow(double seconds)
    {
        var t = clock?.Elapsed.TotalSeconds ?? 0; if (t < seconds) return null; var s = session?.State;
        return t.ToString("F0", CultureInfo.InvariantCulture) + "s" + (s?.stage == null ? "" : " stage " + (s.stage.stageIndex + 1) + " " + s.phase + " action " + session.ActionSequence + " dice " + s.dice.Count + " capacity " + s.stage.capacity + " cards " + string.Join(",", s.controllers.Select(c => c.definitionId))) + " power " + powerTag + " calls " + log?.powerCalls + " gold " + s?.gold;
    }
    /// <summary>The body of a run with the bookkeeping every run gets: an exception ends the run as "ERROR ..." (p1.1.6 W5C: an
    /// exception in the endless part is the endless part's error, the main line stands as it was at RunWon), and the terminal
    /// state is described in the current record.</summary>
    RunLog Guarded(uint seed, Func<RunLog> body)
    {
        clock = System.Diagnostics.Stopwatch.StartNew();
        try { return body(); }
        catch (Exception e)
        {
            if (mainLog != null) { endlessLog.error = "ERROR " + e; return mainLog; }
            log ??= new RunLog { seed = seed };
            log.fail = "ERROR " + e;
            log.reached = session?.State?.stage == null ? 0 : session.State.stage.stageIndex + 1;
            return log;
        }
        finally
        {
            if (log != null) { log.seconds = clock.Elapsed.TotalSeconds; NoteTerminal(log, session?.State); }
            if (mainLog != null)
            {
                endlessLog.seconds = clock.Elapsed.TotalSeconds - mainSeconds; if (endlessLog.run != null) endlessLog.run.seconds = endlessLog.seconds;
                mainLog.seconds = mainSeconds;
            }
        }
    }
    /// <summary>The terminal state of a record: copies, build, levels, diamonds and slots (p1.1.6 W5C: also taken at RunWon for
    /// the main line when the run goes on into endless mode; these are the same values the run would end with without it).</summary>
    void NoteTerminal(RunLog target, RunState terminal)
    {
        if (terminal == null) return;
        target.finalCopies = terminal.controllers.Where(c => c.alive).GroupBy(c => c.definitionId).ToDictionary(g => g.Key, g => g.Count());
        try { target.finalBuild = Snap(terminal); } catch { }
        foreach (var lv in terminal.handLevels.Concat(terminal.colorLevels)) if (lv.level > 0) target.finalLevels[lv.handId] = lv.level;
        // p1.1.6: the diamonds held at the end and where each came from (a --grant or a debug edit would be "other").
        target.diamondsFinal = terminal.controllers.Where(c => c.alive && c.star == 2).Select(c => new DiamondCardLog { id = c.definitionId, instanceId = c.instanceId, origin = diamondOrigin.TryGetValue(c.instanceId, out string how) ? how : "other" }).ToList();
        // p1.1.6 W5B: the card slots at the end and the slots bought (O08), against the set's cap (RULES_DELTA 9.1-g).
        target.finalSlots = terminal.controllerSlots; target.slotPurchases = terminal.controllerSlotPurchases;
        // p1.1.7 (8-b): the trait's growth, gold faces and permanent dice at the end.
        var permanent = terminal.dice.Where(d => d.lifetime == "permanent").ToArray();
        target.finalPermanentDice = permanent.Length; target.finalGoldFaces = permanent.Sum(d => d.faces.Count(f => f.isGold)); target.finalEightSidedDice = permanent.Count(EightSided);
        target.finalTraitGrowth = TraitGrowth(terminal);
    }
    static long TraitGrowth(RunState s) => ControllerRules.HasTrait(s.trait) ? s.trait.state.growth : 0;
    bool EightSided(DieInstance d) => cfg.KindOf(d.faces).id == GameConfig.EightSidedKindId;
    /// <summary>p1.1.7 (RULES_DELTA 8-b): did the red group take part in this submission? The rule names its base score and its
    /// factor. The factor took part when it is above x1. The core has no base score of the red group by that name, so this
    /// reads the two cards that score for the dice of the red group alone: C24 (a base add per die) and C69 (retriggers).</summary>
    static bool RedHand(ScoreBreakdown b) => b.redMult100 > 100 || b.triggeredControllerIds.Contains("C24") || b.triggeredControllerIds.Contains("C69");
    RunLog PlayRun(uint seed)
    {
        session = new GameSession(cfg, new MemorySaveStore()); seq = 0; log = new RunLog { seed = seed, persona = PersonaScript?.id, difficulty = Difficulty }; persona = PersonaScript;
        strong.rng = new Rng(seed * 31UL + 7); cheap.rng = new Rng(seed * 17UL + 3); powerSeed = seed * 1000003UL;
        diamondOrigin.Clear(); lastStageState = null; dealtHand = null;
        Act(CommandKind.NewRun, c => { c.seed = seed; c.difficultyId = Difficulty; c.startingSetId = StartSet; });
        log.lootPlan = session.State.cycles.Select(c => string.IsNullOrEmpty(c.lootKind) ? "-" : c.lootKind).ToList();   // p1.1.6: where the diamond upgrades (L7) stand
        if (session.State.difficultyId != Difficulty) throw new InvalidOperationException("The session started difficulty " + session.State.difficultyId + ", not " + Difficulty);
        // p1.1.6 W5B: the set the session started, and the run as NewRun left it (before any --grant).
        {
            var st0 = session.State; string want = StartSet ?? GameConfig.StandardSetId;
            if (st0.startingSetId != want) throw new InvalidOperationException("The session started starting set " + st0.startingSetId + ", not " + want);
            log.startSet = st0.startingSetId; log.startSlots = st0.controllerSlots; log.trait = ControllerRules.HasTrait(st0.trait) ? st0.trait.definitionId : "";
            // p1.1.7 (RULES_DELTA 4): the session gives exactly the trait the set names.
            if (log.trait != (cfg.startingSets.First(x => x.id == want).traitControllerId ?? "")) throw new InvalidOperationException("The session started trait '" + log.trait + "' with the set " + want);
            log.startDice = st0.dice.OrderBy(d => d.createdSerial).Select(d => string.Concat(d.faces.OrderBy(f => f.faceId, StringComparer.Ordinal).Select(f => f.permanentPip + f.baseColor.Substring(0, 1) + (f.isGold ? "g" : "")))).ToList();
            log.startCards = st0.controllers.Where(c => c.alive).Select(c => c.definitionId + (c.star == 2 ? "*" : "") + (c.Enchantments().Length > 0 ? ":" + string.Join("+", c.Enchantments()) : "")).ToList();
            foreach (var h in st0.colorLevels) if (h.level > 0) log.startColorLevels[h.handId] = h.level;
        }
        if (Grant.Length > 0)
        {
            // Test switch (--grant): the run starts holding these items / cards, put into the freshly created state
            // the way the session itself creates them. Never used for a balance measurement.
            var st = session.State;
            foreach (string id in Grant)
            {
                int serial = st.nextItemSerial++; string instanceId = "ITEM_" + serial.ToString("D5");
                if (id.StartsWith("I", StringComparison.Ordinal)) st.inventory.Add(new OwnedItem { instanceId = instanceId, contentId = id, usesRemaining = Math.Max(1, cfg.Consumable(id).initialUses) });
                else
                {
                    // p1.1.6 (W6): "C95*" grants the card as a diamond (star 2); without "*" it is a one-star card.
                    bool diamond = id.EndsWith("*", StringComparison.Ordinal); string cid = diamond ? id.Substring(0, id.Length - 1) : id;
                    st.controllers.Add(new ControllerInstance { instanceId = instanceId, acquiredSerial = serial, definitionId = cid, enchantmentId = "none", star = diamond ? 2 : 1, state = new ControllerDynamicState { activeColor = cid == "C45" ? "blue" : null } });
                }
            }
            session = new GameSession(cfg, new MemorySaveStore(), st);
        }
        return PlayLoop(seed);
    }
    RunLog PlayLoop(uint seed)
    {
        // p1.1.6 W5C: an endless run plays up to EndlessMaxGroups more groups (about 100 loop steps a stage; the main line needs
        // a few hundred in all), so the guard grows with the cap.
        int guardMax = 8000 + (Endless ? EndlessMaxGroups * 3 * 400 : 0);
        for (int guard = 0; guard < guardMax; guard++)
        {
            var s = session.State;
            switch (s.phase)
            {
                case "StagePreview":
                    {
                        if (stopAtFourthPreview && s.stage.stageIndex == 3) return log;
                        // p1.1.6 W5C: past the group cap the run stops here (an error, EndlessLog.endlessCapped).
                        if (mainLog != null && EndlessPreview(s)) return mainLog;
                        if (DumpDir != null && s.stage.stageIndex == StageTable.FinalMainIndex(cfg) && lastStageState == null) lastStageState = s.Clone();
                        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); Preview(s); log.secPreview += System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalSeconds;
                        if (mainLog != null) CheckEndlessNumbers(session.State, "preview");
                        break;
                    }
                case "HandReady":
                    if (!s.hand.hasRolled && dealtHand != s.hand.handId) { dealtHand = s.hand.handId; NoteDealtHand(s); }
                    if (s.stage.qualified) Act(CommandKind.EndStage);
                    else { UseStageItems(s); Act(CommandKind.Roll); }
                    break;
                case "Selecting": { long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); Select(s); log.secHands += System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalSeconds; break; }
                case "StageSettlement": Settle(s); Act(CommandKind.Continue); break;
                case "Shop": { long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); Shop(); log.secShop += System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalSeconds; Act(CommandKind.LeaveShop); break; }
                case "RunWon":
                    if (mainLog != null) throw new Exception("RunWon after entering endless mode");
                    log.won = true; log.reached = StageTable.MainStageCount(cfg); log.coreAtEnd = PersonaCore(s); WriteDump(seed);
                    if (!Endless && WonDir == null) return log;
                    // p1.1.6 W5C: the main line ends here; its terminal fields are the ones the run would end with without --endless.
                    NoteTerminal(log, s);
                    if (WonDir != null) WriteWon(seed, s);
                    if (!Endless) return log;
                    BeginEndless(s);
                    if (!endlessLog.entered) return mainLog;
                    break;
                case GameSession.EndlessEndedPhase:
                    if (mainLog == null) throw new Exception("Unexpected phase " + s.phase);
                    EndEndlessRun(s); return mainLog;
                case "RunFailed":
                    log.coreAtEnd = PersonaCore(s);
                    cur.cleared = false; cur.score = D(s.stage.score); cur.subsUsed = s.stage.submissionOrdinal;
                    log.reached = s.stage.stageIndex + 1; log.fail = s.failureReason; log.failStage = log.reached; log.failKind = StageTable.At(cfg, s.stage.stageIndex).stageKind; return log;
                default: throw new Exception("Unexpected phase " + s.phase);
            }
        }
        throw new Exception("Action loop");
    }

    // ---------- p1.1.6 W5C: endless mode (docs/specs/v116/RULES_DELTA.md 10, 11-d) ----------
    /// <summary>At RunWon: the main line is frozen (mainLog) and, when the session accepts it (EnterEndlessError() is null),
    /// the run enters endless mode; from here `log` is the endless part (EndlessLog.run) and `cur` the shop that comes with
    /// entering (EndlessLog.entryShop). The B11 measure of the won state is taken first, by a separate Runner, so nothing of
    /// this bot (its planners, caches, seeds) moves.</summary>
    void BeginEndless(RunState won)
    {
        mainLog = log; mainSeconds = clock.Elapsed.TotalSeconds;
        endlessLog = mainLog.endless = new EndlessLog { maxGroups = EndlessMaxGroups, enchantsAtWin = EnchantCounts(won) };
        var (full, bare) = MeasureBare(won, StageTable.IndexOfEndlessStage(cfg, 1));
        endlessLog.b11 = new B11Log { hands = B11Hands, wonStage = StageTable.IndexOfEndlessStage(cfg, 1) + 1, wonEnchants = endlessLog.enchantsAtWin.Sum(), wonPower = full, wonPowerBare = bare, wonRatio = full > 0 ? bare / full : double.NaN };
        string refusal = session.EnterEndlessError();
        if (refusal != null) { endlessLog.refusal = refusal; return; }
        log = endlessLog.run = new RunLog { seed = mainLog.seed, won = true, difficulty = mainLog.difficulty, persona = mainLog.persona, startSet = mainLog.startSet, trait = mainLog.trait, formed = mainLog.formed, formedStage = mainLog.formedStage };
        cur = endlessLog.entryShop = new StageLog { stage = won.stage.stageIndex + 1, kind = "endless-entry" };
        Act(CommandKind.EnterEndless);
        endlessLog.entered = true; endlessLog.entryLoot = session.State.endlessEntryLoot;
    }
    /// <summary>Every endless stage preview: the state is kept for B11; past the group cap the run stops (true); the targets are
    /// checked (CheckEndlessTargets).</summary>
    bool EndlessPreview(RunState s)
    {
        var slot = StageTable.At(cfg, s.stage.stageIndex);
        if (!slot.IsEndless) throw new InvalidOperationException("A main-line stage preview after entering endless mode: " + s.stage.stageId);
        endlessPreview = s;
        if (slot.endlessGroup > EndlessMaxGroups)
        {
            endlessLog.endlessCapped = true; endlessLog.stopReason = "capped";
            log.reached = s.stage.stageIndex + 1; log.fail = "capped";
            FinishEndless(s); return true;
        }
        CheckEndlessTargets(s, slot);
        CheckEndlessNumbers(s, "entering");
        if (EndlessProgress && slot.endlessStage % 3 == 1) Console.WriteLine($"  seed {mainLog.seed}: endless group {slot.endlessGroup} (endless stage {slot.endlessStage}), {clock.Elapsed.TotalSeconds - mainSeconds:F0}s into endless mode");
        return false;
    }
    /// <summary>EndlessEnded: the stage stopped at (or, when a cleared stage left no permanent die, the one after it, which is
    /// never previewed: RULES_DELTA M3 reading T-03).</summary>
    void EndEndlessRun(RunState s)
    {
        if (!s.stage.settled) { cur.cleared = false; cur.score = D(s.stage.score); cur.subsUsed = s.stage.submissionOrdinal; }
        endlessLog.endlessStoppedAt = s.endlessStoppedAt; endlessLog.stopReason = s.failureReason;
        log.reached = s.stage.stageIndex + 1; log.fail = s.failureReason; log.failStage = s.endlessStoppedAt; log.failKind = cur.kind;
        FinishEndless(s);
    }
    void FinishEndless(RunState s)
    {
        endlessLog.endlessStagesCleared = s.EndlessStagesCleared(); endlessLog.endlessGroupsCleared = endlessLog.endlessStagesCleared / 3;
        endlessLog.groupPlan = s.endlessGroups.Select(p => p.modifierId + ":" + p.lootKind).ToList();
        endlessLog.goldAtStop = s.gold; endlessLog.enchantsAtStop = EnchantCounts(s);
        endlessLog.powerOverTarget = log.stages.Select(st => st.power / st.target).ToList();
        endlessLog.diamondPicks = log.diamondLoot.Select(d => d.pick).ToList(); endlessLog.mergedCards = log.merges.Select(m => m.id).ToList();
        if (s.gold < 0) NoteBadNumber("gold " + s.gold + " at the stop");
        var at = endlessPreview ?? s; var (full, bare) = MeasureBare(at, at.stage.stageIndex);
        var b = endlessLog.b11; b.stopStage = at.stage.stageIndex + 1; b.stopEnchants = EnchantCounts(at).Sum(); b.stopPower = full; b.stopPowerBare = bare; b.stopRatio = full > 0 ? bare / full : double.NaN;
    }
    static List<int> EnchantCounts(RunState s) => s.controllers.Where(c => c.alive).Select(c => c.Enchantments().Length).ToList();
    /// <summary>B11: the stage a measure is for (no boss modifier, its normal target), the seed of a run's measures, and a copy of
    /// a state with every card's enchantments removed (all cards kept).</summary>
    public static StageCtx B11Ctx(GameConfig cfg, RunState st, int stageIndex)
        => new StageCtx { boss = StageTable.At(cfg, stageIndex).IsBoss, disabled = Array.Empty<string>(), target = D(StageTable.NormalTarget(cfg, st.difficultyId, stageIndex)) };
    public static ulong B11Seed(uint runSeed) => 0xB1100000UL + runSeed;
    public static RunState Bare(RunState st) { var bare = st.Clone(); foreach (var c in bare.controllers) c.SetEnchantments(); return bare; }
    /// <summary>B11: the power of a state as it stands and with every card's enchantments removed (see B11Log), for the stage
    /// at `stageIndex` without a boss modifier. A separate Runner measures, with its own seed per run.</summary>
    (double full, double bare) MeasureBare(RunState st, int stageIndex)
    {
        var meter = new Runner(cfg, P, new BotOptions { weak = opt.weak });
        var ctx = B11Ctx(cfg, st, stageIndex); ulong seed = B11Seed(mainLog?.seed ?? log.seed);
        double full = meter.MeasurePower(st.Clone(), B11Hands, seed, ctx).mean;
        double bare = meter.MeasurePower(Bare(st), B11Hands, seed, ctx).mean;
        if (!double.IsFinite(full) || full < 0 || !double.IsFinite(bare) || bare < 0) NoteBadNumber($"B11 power {full}/{bare} at stage {stageIndex + 1}");
        return (full, bare);
    }
    /// <summary>The targets of an endless stage as the session quotes them at its preview, against StageTable.EndlessTargets and
    /// against the simulator's own reading of RULES_DELTA 10.2-b..d (IndependentEndlessTargets): the stage's target (a boss's
    /// TargetPercent modifier applied), and the normal, pressure and pressure-challenge targets of all three stages of its group
    /// in the cycle panel. Every difference is counted (EndlessLog.targetMismatch) and makes the invocation exit 1.</summary>
    void CheckEndlessTargets(RunState s, StageSlot slot)
    {
        var table = StageTable.EndlessTargets(cfg, s.difficultyId, slot.endlessGroup);
        var own = IndependentEndlessTargets(cfg, ExactScoreMath.Parse(cfg.StageNormalTarget(s.difficultyId, StageTable.FinalMainIndex(cfg))), slot.endlessGroup);
        var problems = new List<string>();
        if (table.normalTarget != own[0] || table.pressureTarget != own[1] || table.bossTarget != own[2] || table.pressureChallengeTarget != own[3])
            problems.Add($"StageTable {table.normalTarget}/{table.pressureTarget}/{table.bossTarget}/{table.pressureChallengeTarget}, own reading {string.Join("/", own)}");
        string Of(StageSlot x) => x.IsBoss ? table.bossTarget : x.stageKind == "pressure" ? table.pressureTarget : table.normalTarget;
        string expected = Of(slot), mod = s.stage.modifierId;
        if (!string.IsNullOrEmpty(mod) && !s.stage.modifierNullified && ControllerRules.ModifierHas(cfg, mod, "TargetPercent")) expected = ExactScoreMath.SaveDecimal(ExactScoreMath.Parse(expected) * cfg.Modifier(mod).amount / 100);
        if (s.stage.target != expected) problems.Add($"stage target {s.stage.target}, expected {expected} (modifier {mod})");
        var view = session.CycleView();
        if (view.Length != 3) problems.Add("cycle panel with " + view.Length + " stages");
        foreach (var v in view)
        {
            var at = StageTable.At(cfg, v.stageIndex);
            if (at.endlessGroup != slot.endlessGroup || v.normalTarget != Of(at) || v.riskTarget != (at.riskEnabled ? table.pressureChallengeTarget : null))
                problems.Add($"panel stage {v.stageIndex + 1}: {v.normalTarget}/{v.riskTarget}, expected {Of(at)}/{(at.riskEnabled ? table.pressureChallengeTarget : "-")}");
        }
        endlessLog.targetChecks++;
        if (problems.Count > 0 && endlessLog.targetMismatch++ == 0) endlessLog.firstTargetMismatch = $"endless stage {slot.endlessStage} (group {slot.endlessGroup}, {slot.stageKind}): " + string.Join("; ", problems);
    }
    /// <summary>The simulator's own reading of RULES_DELTA 10.2-b to 10.2-d, written without StageTable: B(c) = B(0) x g^c x
    /// q^(c(c-1)/2) as an exact fraction (g = growth100 / 100, q = growthStep100 / 100); normal = B(c) x normalRatio100 / 100,
    /// pressure = B(c) x pressureRatio100 / 100, boss = B(c), each to two significant digits with the third digit and the rest
    /// rounding half up, never below 100; the pressure challenge = the rounded pressure target x 3 / 2.
    /// Returns normal, pressure, boss, pressure challenge as decimal strings.</summary>
    public static string[] IndependentEndlessTargets(GameConfig cfg, System.Numerics.BigInteger b0, int group)
    {
        var e = cfg.endless; var num = b0; var den = System.Numerics.BigInteger.One;
        for (int k = 1; k <= group; k++)
        {
            // group k multiplies by g x q^(k - 1)
            num *= e.growth100; den *= 100;
            for (int j = 1; j < k; j++) { num *= e.growthStep100; den *= 100; }
        }
        System.Numerics.BigInteger Round(System.Numerics.BigInteger n, System.Numerics.BigInteger d)
        {
            var whole = System.Numerics.BigInteger.Divide(n, d); if (whole < 100) return 100;
            var unit = System.Numerics.BigInteger.Pow(10, whole.ToString(CultureInfo.InvariantCulture).Length - 2);
            var kept = System.Numerics.BigInteger.Divide(2 * n + d * unit, 2 * d * unit);   // half up
            var r = kept * unit; return r < 100 ? 100 : r;
        }
        var normal = Round(num * e.normalRatio100, den * 100); var pressure = Round(num * e.pressureRatio100, den * 100); var boss = Round(num, den);
        return new[] { normal.ToString(CultureInfo.InvariantCulture), pressure.ToString(CultureInfo.InvariantCulture), boss.ToString(CultureInfo.InvariantCulture), (pressure * 3 / 2).ToString(CultureInfo.InvariantCulture) };
    }
    /// <summary>No negative gold or score, no target or estimate that is not a finite positive number (B10 "没有溢出或负数").</summary>
    void CheckEndlessNumbers(RunState s, string when)
    {
        if (s.gold < 0) NoteBadNumber($"{when} {s.stage.stageId}: gold {s.gold}");
        double target = D(s.stage.target), score = D(s.stage.score);
        if (!double.IsFinite(target) || target <= 0) NoteBadNumber($"{when} {s.stage.stageId}: target {s.stage.target}");
        if (!double.IsFinite(score) || score < 0) NoteBadNumber($"{when} {s.stage.stageId}: score {s.stage.score}");
        if (when == "preview" && cur != null && (!double.IsFinite(cur.power) || cur.power < 0 || !double.IsFinite(cur.safe) || cur.safe < 0)) NoteBadNumber($"{when} {s.stage.stageId}: estimate {cur.power}/{cur.safe}");
        if (s.controllers.Any(c => c.state.growth < 0 || c.state.growthCatchup < 0)) NoteBadNumber($"{when} {s.stage.stageId}: a negative growth");
    }
    void NoteBadNumber(string what) { if (endlessLog.badNumbers++ == 0) endlessLog.firstBadNumber = what; }

    /// <summary>p1.1.6 W5C: the bot's state outside the RunState that its later decisions depend on: the command counter (the
    /// ids of its commands), its two planners' random streams (the hand decisions; the power estimates reseed theirs every call),
    /// the diamond origins (output), the last hand noted, the switches of this invocation and whether the persona script is still
    /// in force. The shop estimates also read the habits of the run so far: those come from the main-line record (WonState.main).
    /// The power cache, the hand statistics cache and the shop bookkeeping are cleared at the start of every shop (the first
    /// thing after EnterEndless), so they are not kept.</summary>
    BotMemory Memory() => new BotMemory
    {
        seq = seq, strongRng = strong.rng.s, strongRoll = strong.rollRng.s, cheapRng = cheap.rng.s, cheapRoll = cheap.rollRng.s, dealtHand = dealtHand,
        diamondOrigin = new Dictionary<string, string>(diamondOrigin), weak = opt.weak, prepared = Prepared, lab = Lab, noDiamondPick = NoDiamondPick,
        persona = PersonaScript?.id, personaActive = persona != null, grant = Grant
    };
    /// <summary>p1.1.6 W5C run --dump-won: the won state (receipts, last effects and last random results left out: no rule reads
    /// them and the command ids go on from seq), the bot's memory and the main-line record.</summary>
    void WriteWon(uint seed, RunState won)
    {
        var st = won.Clone(); st.processedReceipts.Clear(); st.lastEffects.Clear(); st.lastRandomResults.Clear();
        var file = new WonState { seed = seed, difficulty = Difficulty, startSet = st.startingSetId, configVersion = cfg.configVersion, configSha256 = DumpConfigSha, configShaWithoutEndless = ConfigShaWithoutEndless,
            bot = Memory(), main = log, state = st };
        System.IO.File.WriteAllText(System.IO.Path.Combine(WonDir, "won_" + seed + ".json"), System.Text.Json.JsonSerializer.Serialize(file, Program.WonStateJson));
    }
    /// <summary>p1.1.6 W5C: the state the run stopped at (the preview of the stage it stopped at; null before the end).</summary>
    public RunState EndlessStopState => endlessLog != null && (endlessLog.endlessStoppedAt > 0 || endlessLog.endlessCapped) ? endlessPreview : null;

    /// <summary>p1.1.6 W5C (acceptance W5C-5): the power measure of MeasureBare done a second time with the rules core. The same
    /// simulated hands as Power() (the same planner, seeds and stage bookkeeping) are played, and every submission is scored
    /// again by ScoreCalculator.Evaluate on a SubmissionSnapshot built from the hand; the budgets are asked of ControllerRules.
    /// Returns the fast estimate and the rules core's (mean hand x submissions) side by side. Builds with C53 or C137 (whose
    /// planning value is an expectation or a draw the snapshot would have to freeze) and with a C45 without a colour are refused.</summary>
    public (double fast, double core, int hands, int differ, double maxRel, int subs, int coreSubs, int rolls, int coreRolls, int cap, int coreCap) CoreCheck(RunState st, int hands, ulong seed, StageCtx ctx)
    {
        log ??= new RunLog(); opt.powerHands = Math.Min(hands, handBuf.Length); powerSeed = seed; evalCtx = ctx;
        if (st.controllers.Any(c => c.alive && (c.definitionId == "C53" || c.definitionId == "C137" || (c.definitionId == "C45" && string.IsNullOrEmpty(c.state.activeColor)))))
            throw new InvalidOperationException("CoreCheck: the build holds C53, C137 or an uncoloured C45; pick another state");
        var fastPw = PowerOfStateUncached(st.Clone(), ctx, null, 0);
        var ectx = Effective(st, ctx); var at = AtStageStart(st, ectx);
        var b = Build.From(at, P, false, ctx: ectx);
        var rules = StageRules.For(cfg, null, Array.Empty<string>()); var row = at.controllers.ToArray();
        int coreSubs = ControllerRules.SubmissionBudget(row, cfg, null, rules, at.trait), coreRolls = ControllerRules.RollBudget(row, cfg, 0, null, rules, Build.SetRollsDelta(cfg, at), at.trait), coreCap = ControllerRules.Capacity(row, cfg, false, null, rules, at.trait, Build.SetCapacityDelta(cfg, at));
        var dice = at.dice.OrderBy(d => d.createdSerial).ToArray();
        cheap.Set(b); cheap.needed = double.PositiveInfinity; cheap.rollRng = new Rng(seed); cheap.rng = new Rng(seed ^ 0xABCDEFUL);
        int allDice = (1 << b.dice.Length) - 1, n = opt.powerHands, differ = 0; double coreSum = 0, maxRel = 0;
        for (int h = 0; h < n; h++)
        {
            int position = h % b.submissions;
            b.subsLeft = b.submissions - position; b.ordinal = position;
            if (position == 0) { b.usedHands = 0; b.stageScore = 0; cheap.startAlive = allDice; }
            int usedBefore = b.usedHands; double scoreBefore = b.stageScore;
            double v = cheap.PlayHand(out int prim, out int nSub);
            double core = 0;
            if (nSub > 0)
            {
                var faces = cheap.LastFaces; var order = cheap.bestOrd.Take(cheap.bestN).ToArray(); int submitted = 0; foreach (int i in order) submitted |= 1 << i;
                var sub = order.Select(i => { var d = dice[i]; var f = FDie.FaceAt(d, faces[i]);
                    return new SubmissionDie { dieId = d.dieId, faceId = f.faceId, currentPip = f.permanentPip, currentColor = f.baseColor, permanentSixFaceSum = d.faces.Sum(x => x.permanentPip), isGlass = d.isGlass, isGold = f.isGold, lifetime = d.lifetime, permanentFacesCopy = d.faces.Select(x => x.Clone()).ToArray() }; }).ToArray();
                var pool = Enumerable.Range(0, dice.Length).Where(i => (cheap.lastAlive >> i & 1) != 0 && (submitted >> i & 1) == 0).Select(i => { var d = dice[i]; var f = FDie.FaceAt(d, faces[i]);
                    return new PoolDie { dieId = d.dieId, faceId = f.faceId, currentPip = f.permanentPip, currentColor = f.baseColor }; }).ToArray();
                var snap = new SubmissionSnapshot
                {
                    runId = "b11", stageId = "B11", handId = "H" + h, configVersion = cfg.configVersion, capacity = coreCap, rollsRemaining = cheap.lastRollsLeft, submissionOrdinalBefore = position,
                    redWave = false, wallet = at.gold, previousPrimaryHandId = b.prev == -2 ? null : b.prev == -1 ? "scatter" : P.hId[b.prev], equippedControllers = at.controllers.Select(c => c.Clone()).ToArray(),
                    handLevels = at.handLevels.Select(x => x.Clone()).ToArray(), colorLevels = at.colorLevels.Select(x => x.Clone()).ToArray(), mimicBindings = null, dice = sub,
                    resolvedRandomChoices = Array.Empty<RandomMultiplierChoice>(), rollsUsed = cheap.lastRollsUsed, submissionsRemainingBefore = b.submissions - position, permanentDiceCount = b.permDice, poolDice = pool,
                    stageKind = ectx.boss ? "boss" : "normal", modifierId = "", disabledControllerIds = Array.Empty<string>(),
                    stageHandsUsed = Enumerable.Range(0, Params.Hands).Where(i => (usedBefore >> i & 1) != 0).Select(i => P.hId[i]).ToArray(),
                    inventoryCount = at.inventory.Count, ordinaryControllerSlots = at.controllerSlots, blueWave = false, scoreItemMultiplier = 0,
                    stageScoreBefore = ((long)scoreBefore).ToString(CultureInfo.InvariantCulture), stageTarget = ((long)b.stageTarget).ToString(CultureInfo.InvariantCulture),
                    trait = at.trait?.Clone()   // p1.1.7
                };
                var real = ScoreCalculator.Evaluate(snap, cfg);
                core = (double)System.Numerics.BigInteger.Parse(real.scoreNumerator) / (double)System.Numerics.BigInteger.Parse(real.scoreDenominator);
                double rel = Math.Abs(v - core) / Math.Max(1.0, core); if (rel > maxRel) maxRel = rel; if (rel > 1e-9) differ++;
            }
            coreSum += core;
            b.stageScore = b.stageScore + Math.Floor(v + 1e-6);
            cheap.startAlive &= ~cheap.lastBroken;
            if (prim >= 0) b.usedHands |= 1 << prim;
        }
        return (fastPw.mean, coreSum / n * coreSubs, n, differ, maxRel, b.submissions, coreSubs, b.rollsPerHand, coreRolls, b.capacity, coreCap);
    }

    /// <summary>p1.1.6 W5C `endless` command: the endless part of a saved won run, played exactly as run --endless plays it after
    /// RunWon (the caller has checked the configuration and set the invocation's switches from the file).</summary>
    public RunLog PlayEndlessFrom(WonState won) => Guarded(won.seed, () =>
    {
        session = new GameSession(cfg, new MemorySaveStore(), won.state);
        log = won.main; log.endless = null; persona = won.bot.personaActive ? PersonaScript : null;
        seq = won.bot.seq; strong.rng.s = won.bot.strongRng; strong.rollRng.s = won.bot.strongRoll; cheap.rng.s = won.bot.cheapRng; cheap.rollRng.s = won.bot.cheapRoll;
        powerSeed = won.seed * 1000003UL; dealtHand = won.bot.dealtHand; lastStageState = null;
        diamondOrigin.Clear(); foreach (var kv in won.bot.diamondOrigin ?? new Dictionary<string, string>()) diamondOrigin[kv.Key] = kv.Value;
        var s = session.State; if (s.phase != "RunWon" || s.endless) throw new InvalidOperationException("Not a won state: " + s.phase);
        BeginEndless(s);
        return endlessLog.entered ? PlayLoop(won.seed) : mainLog;
    });

    /// <summary>p1.1.6 run --dump-states: the state of a won run as it entered the last stage. The command receipts and the
    /// last effects are left out (size); the state stays valid without them (the `diamond` command loads every dump
    /// through the session's own validation).</summary>
    void WriteDump(uint seed)
    {
        if (DumpDir == null || lastStageState == null) return;
        lastStageState.processedReceipts.Clear(); lastStageState.lastEffects.Clear(); lastStageState.lastRandomResults.Clear();
        System.IO.File.WriteAllText(System.IO.Path.Combine(DumpDir, "state_" + seed + ".json"),
            System.Text.Json.JsonSerializer.Serialize(new StateDump { seed = seed, difficulty = Difficulty, startSet = lastStageState.startingSetId, configVersion = cfg.configVersion, configSha256 = DumpConfigSha, state = lastStageState }, DumpJson));
    }
    /// <summary>p1.1.6 `diamond` command: the bot's power estimate of a state (the machinery of PowerOfState without the
    /// cache and without mimic reordering) with `hands` simulated hands from `seed`, for the stage described by ctx.
    /// The sorted single hands of the call are copied to `handsOut` when given.</summary>
    public Pw MeasurePower(RunState st, int hands, ulong seed, StageCtx ctx, List<double> handsOut = null)
    {
        log ??= new RunLog(); opt.powerHands = Math.Min(hands, handBuf.Length); powerSeed = seed; evalCtx = ctx; powerTag = "diamond";
        var pw = PowerOfStateUncached(st, ctx, null, 0);
        if (handsOut != null) { handsOut.Clear(); for (int i = 0; i < opt.powerHands; i++) handsOut.Add(handBuf[i]); }
        return pw;
    }

    static double D(string v) => double.Parse(v, CultureInfo.InvariantCulture);

    // ---------- power estimate ----------
    /// <summary>mean = expected stage total; safe = stage total if every hand were a 25th-percentile hand.
    /// V blends both so that swingy cards are not valued at their lucky average.</summary>
    public struct Pw
    {
        public double mean, safe;
        /// <summary>p1.1.1 output: the mean and the 25th-percentile hand behind mean / safe, and the submissions counted.</summary>
        public double hand, handSafe; public int subs;
        public double V => Math.Sqrt(Math.Max(1e-9, mean) * Math.Max(safe, mean * 0.02));
    }
    readonly double[] handBuf = new double[4096];   // p1.1.6: 256 -> 4096 so the diamond command can use --hands 300 and more
    /// <summary>Simulated hands cycle through the stage's submission positions: the ordinal (C150, C153, C07, C127,
    /// FirstHalf / LaterHalf), the submissions left (C68, C102 pay on the last one) and the primary hands already
    /// used in the stage (NoRepeatHand).</summary>
    public Pw Power(Build b, int hands, ulong seed, HandStats stats = null, double halfScore = 0)
    {
        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        cheap.Set(b); cheap.memoOneBuild = true; cheap.needed = double.PositiveInfinity; cheap.rollRng = new Rng(seed); cheap.rng = new Rng(seed ^ 0xABCDEFUL);
        double sum = 0; var starRng = new Rng(seed ^ 0x51A7UL); int allDice = (1 << b.dice.Length) - 1;
        // p1.1.2: under TollPerRoll every roll after the first of a hand is paid from the wallet the stage starts with.
        int toll = b.fx.toll; long walletLeft = b.wallet; int keepCap = b.rollCap; bool best = b.fx.bestHandOnly;
        for (int h = 0; h < hands; h++)
        {
            int position = h % b.submissions;
            b.subsLeft = b.submissions - position; b.ordinal = position;
            if (position == 0)
            {
                // A new simulated stage: no hand used yet, nothing scored (C156), every die back (glass), and a fresh
                // star pip for every C137 whose pip is not known yet (a card valued outside its stage).
                b.usedHands = 0; b.stageScore = 0; cheap.startAlive = allDice; walletLeft = b.wallet;
                for (int k = 0; k < b.star137.Length; k++) if (b.starOpen[k]) b.star137[k] = b.starPips[starRng.NextInt(b.starPips.Length)];
            }
            if (toll > 0) b.rollCap = 1 + (int)Math.Min(64, walletLeft / toll);
            double v = handBuf[h] = cheap.PlayHand(out int prim, out int nSub); sum += v;
            if (toll > 0) walletLeft = Math.Max(0, walletLeft - (long)toll * Math.Max(0, cheap.lastRollsUsed - 1));
            // p1.1.2 BestHandOnly: the stage score (read by C156) is the best hand so far.
            b.stageScore = best ? Math.Max(b.stageScore, Math.Floor(v + 1e-6)) : b.stageScore + Math.Floor(v + 1e-6);
            // p1.1.1: a submitted glass die that breaks is gone for the rest of the stage (and, in a real run, for good).
            // With no die left the remaining hands of this simulated stage score nothing.
            cheap.startAlive &= ~cheap.lastBroken;
            if (prim >= 0) b.usedHands |= 1 << prim;
            if (stats != null && nSub > 0)
            {
                stats.hands++; stats.prim[prim < 0 ? 13 : prim]++; stats.rolls += cheap.lastRollsUsed; stats.dice += nSub; stats.redDice += cheap.lastRedN; stats.pool += cheap.lastPoolN; stats.additive += b.lastAdditive;
                if (cheap.lastRedN == 0) stats.noRed++; if (cheap.lastRedCount >= 3) stats.red3++; stats.extraRed += Math.Max(0, Math.Min(cheap.lastRedCount, P.p57cap) - P.p57min); if (halfScore > 0 && v >= halfScore) stats.half++;
                // p1.1.5: what the new growth cards grow on (b.last* describe the submission PlayHand just made).
                for (int q = 0; q < stats.flags.Length; q++) if ((b.lastFlags >> q & 1) != 0) stats.flags[q]++;
                stats.rollsLeft += cheap.lastRollsLeft;
            }
        }
        b.rollCap = keepCap;
        Array.Sort(handBuf, 0, hands);
        double took = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds;
        log.powerCalls++; log.secPower += took; log.powerSecondsBy[powerTag] = log.powerSecondsBy.GetValueOrDefault(powerTag) + took; log.powerCallsBy[powerTag] = log.powerCallsBy.GetValueOrDefault(powerTag) + 1;
        if (best) return BestHandPower(hands, b.submissions);
        return new Pw { mean = sum / hands * b.submissions, safe = handBuf[hands / 4] * b.submissions, hand = sum / hands, handSafe = handBuf[hands / 4], subs = b.submissions };
    }
    /// <summary>p1.1.2 BestHandOnly (RULES_DELTA 4.6): the stage total is the best of the stage's n hands. With the
    /// sorted sample of hands as the hand distribution, mean = E[max of n hands] (order statistics of the empirical
    /// distribution) and safe = the hand at quantile 0.25^(1/n), the 25th percentile of the best of n hands - the
    /// counterparts of mean hand x n and 25th-percentile hand x n of the sum rule.</summary>
    Pw BestHandPower(int hands, int n)
    {
        double sum = 0, mean = 0, previous = 0;
        for (int i = 0; i < hands; i++)
        {
            double cdf = Math.Pow((i + 1) / (double)hands, n);
            mean += handBuf[i] * (cdf - previous); previous = cdf; sum += handBuf[i];
        }
        int q = Math.Min(hands - 1, (int)Math.Floor(hands * Math.Pow(0.25, 1.0 / n)));
        return new Pw { mean = mean, safe = handBuf[q], hand = sum / hands, handSafe = handBuf[hands / 4], subs = n };
    }
    /// <summary>Power() is deterministic for a given build (the hand seed is fixed per run), so results are reused
    /// within one shop visit and the following stage preview.</summary>
    readonly Dictionary<string, Pw> powerCache = new Dictionary<string, Pw>();
    readonly System.Text.StringBuilder keyBuf = new System.Text.StringBuilder();
    /// <summary>The stage that shop and preview estimates are made for when no context is passed explicitly.</summary>
    StageCtx evalCtx;
    string Key(RunState st, StageCtx ctx)
    {
        var k = keyBuf; k.Clear();
        foreach (var c in st.controllers) k.Append(c.instanceId).Append('=').Append(c.definitionId).Append(':').Append(c.enchantmentId).Append(c.alive ? '+' : '-').Append(c.state.growth).Append(',').Append(c.state.growthCatchup).Append(',').Append(c.state.starPip).Append(c.state.activeColor).Append(c.star == 2 ? "*2" : "").Append(c.extraEnchantmentIds != null && c.extraEnchantmentIds.Length > 0 ? "+" + string.Join("+", c.extraEnchantmentIds) : "").Append(';');   // p1.1.6: star, further enchantments
        k.Append('|');
        foreach (var d in st.dice.OrderBy(d => d.createdSerial))
        {
            k.Append(d.isGlass ? 'G' : 'g').Append(d.lifetime == "permanent" ? 'P' : 'T');
            foreach (var f in d.faces.OrderBy(f => f.faceId, StringComparer.Ordinal)) k.Append(f.permanentPip).Append(f.baseColor[0]).Append(f.isGold ? '*' : '.').Append(f.texture[0]).Append(f.baseWeight);
            k.Append(';');
        }
        k.Append('|'); foreach (var h in st.handLevels) k.Append(h.level).Append(','); foreach (var h in st.colorLevels) k.Append(h.level).Append(',');
        k.Append('|').Append(st.gold).Append('|').Append(st.previousPrimaryHandId).Append('|').Append(st.controllerSlots).Append('|').Append(st.inventory.Count).Append('|').Append(ctx == null ? "" : ctx.Key);
        if (ControllerRules.HasTrait(st.trait)) k.Append('|').Append(st.trait.definitionId).Append(st.trait.state.growth);   // p1.1.7: its growth is projected too
        k.Append('|').Append(st.startingSetId);   // p1.1.6 W5B: the set's rolls enter the budget (one set per run, so only a safeguard)
        return k.ToString();
    }
    /// <summary>Resolves a context for one particular build: a scapegoat (C131) lifts the modifier, and the modifier
    /// disables controllers by position or rarity, so the list depends on the build being valued.</summary>
    StageCtx Effective(RunState st, StageCtx ctx)
    {
        if (ctx == null || ctx.disabled != null) return ctx;
        string mod = ctx.modifierId;
        if (mod != null && st.controllers.Any(c => c.definitionId == "C131")) mod = null;
        return new StageCtx { modifierId = mod, boss = ctx.boss, disabled = ControllerRules.DisabledBy(st.controllers, cfg, mod), capacity = ctx.capacity, rolls = ctx.rolls, submissions = ctx.submissions, target = ctx.target };
    }
    /// <summary>The build as it will stand once the stage has started: every C136 source adds a temporary die, and a
    /// real C137 without a star pip (shop, preview) is given pip 0 here; see StarPips for how it is valued.</summary>
    RunState AtStageStart(RunState st, StageCtx ctx)
    {
        if (!st.controllers.Any(c => c.definitionId == "C136")) return st;
        var sources = Build.Sources(st, ctx == null ? null : ctx.disabled);
        // p1.1.6 (DIAMOND_PARAMS C136): each source brings the dice of its star; a live diamond C136 raises the temporary cap.
        int temps = (int)ControllerRules.SessionSum(cfg, sources, "C136"), tempCap = ControllerRules.TemporaryDiceCap(cfg, st.controllers);
        if (temps == 0) return st;
        var copy = st.Clone();
        for (int i = 0; i < temps; i++)
        {
            if (copy.dice.Count >= cfg.maxActiveDice || copy.dice.Count(d => d.lifetime == "stage_temporary") >= tempCap) break;
            copy.dice.Add(DiceFactory.CreateStandard(cfg, copy.nextDieSerial++, "stage_temporary", ""));
        }
        return copy;
    }
    Pw PowerOfState(RunState st, StageCtx ctx = null, HandStats stats = null, double halfScore = 0)
    {
        ctx = ctx ?? evalCtx;
        string key = Key(st, ctx);
        if (stats == null) { if (powerCache.TryGetValue(key, out var hit)) return hit; }
        else if (statsCache.TryGetValue(key, out var seen) && seen.halfScore == halfScore && powerCache.TryGetValue(key, out var same))
        {
            // The same build was already played with statistics in this shop: hand the recorded statistics back.
            stats.CopyFrom(seen.stats); return same;
        }
        var pw = PowerOfStateUncached(st, ctx, stats, halfScore); powerCache[key] = pw;
        if (stats != null) statsCache[key] = (stats, halfScore);
        return pw;
    }
    readonly Dictionary<string, (HandStats stats, double halfScore)> statsCache = new Dictionary<string, (HandStats, double)>();
    Pw PowerOfStateUncached(RunState st, StageCtx ctx, HandStats stats, double halfScore)
    {
        ctx = Effective(st, ctx); st = AtStageStart(st, ctx);
        // p1.1.2 DisableRandomPerHand (RULES_DELTA 4.4): every hand loses `amount` live cards at random. The estimate is
        // the average over the sets of that many cards (every set while there are at most 60, otherwise 60 spread evenly
        // over the ordered list of sets), each valued as if disabled in every hand; the capacity and the submissions are
        // the stage's (fixed on entry, ruling A03), the rolls are the hand's (a disabled roll card gives none). With
        // amount 1 the sets are the single cards in row order, as before.
        var fxm = ctx == null ? ModFx.None : P.Fx(ctx.modifierId);
        if (fxm.randomDisable > 0)
        {
            var off = ctx.disabled ?? Array.Empty<string>();
            var live = st.controllers.Where(c => c.alive && !off.Contains(c.instanceId)).Select(c => c.instanceId).ToArray();
            if (live.Length > 0)
            {
                var b0 = Build.From(st, P, false, ctx: ctx); var avg = new Pw();
                var sets = CardSets(live, Math.Min(fxm.randomDisable, live.Length), 60);
                foreach (var set in sets)
                {
                    var one = new StageCtx { modifierId = ctx.modifierId, boss = ctx.boss, disabled = off.Concat(set).ToArray(), capacity = b0.capacity, rolls = -1, submissions = b0.submissions, target = ctx.target };
                    var p = PowerOfColours(st, one, stats, halfScore);
                    avg.mean += p.mean / sets.Count; avg.safe += p.safe / sets.Count; avg.hand += p.hand / sets.Count; avg.handSafe += p.handSafe / sets.Count; avg.subs = p.subs;
                }
                return avg;
            }
        }
        return PowerOfColours(st, ctx, stats, halfScore);
    }
    /// <summary>The k-card sets of `ids` in lexicographic order; more than `cap` of them are thinned to `cap` sets taken
    /// at an even stride (deterministic).</summary>
    static List<string[]> CardSets(string[] ids, int k, int cap)
    {
        var all = new List<string[]>(); var pick = new int[k];
        void Walk(int start, int depth)
        {
            if (depth == k) { all.Add(pick.Select(i => ids[i]).ToArray()); return; }
            for (int i = start; i <= ids.Length - (k - depth); i++) { pick[depth] = i; Walk(i + 1, depth + 1); }
        }
        Walk(0, 0);
        if (all.Count <= cap) return all;
        var thin = new List<string[]>(cap);
        for (int j = 0; j < cap; j++) thin.Add(all[(int)((long)j * all.Count / cap)]);
        return thin;
    }
    Pw PowerOfColours(RunState st, StageCtx ctx, HandStats stats, double halfScore)
    {
        // A C45 that is not owned yet has no colour; value it as the average of both.
        var open = st.controllers.Where(c => c.definitionId == "C45" && string.IsNullOrEmpty(c.state.activeColor)).ToArray();
        if (open.Length == 0) return Power(Build.From(st, P, false, ctx: ctx), opt.powerHands, powerSeed, stats, halfScore);
        var total = new Pw();
        foreach (string col in new[] { "red", "blue" })
        {
            foreach (var c in open) c.state.activeColor = col;
            var p = Power(Build.From(st, P, false, ctx: ctx), opt.powerHands, powerSeed, stats, halfScore); total.mean += p.mean / 2; total.safe += p.safe / 2;
            total.hand += p.hand / 2; total.handSafe += p.handSafe / 2; total.subs = p.subs;
        }
        foreach (var c in open) c.state.activeColor = null;
        return total;
    }

    // ---------- stage ----------
    void Preview(RunState s)
    {
        KeepAltarRight(); KeepDoublerLeft(); if (Prepared) PrepareForBoss();
        s = session.State;
        // p1.1.6 W5C: the stage through StageTable (an endless stage reads the main line's last cycle and its group's targets).
        int index = s.stage.stageIndex; var def = StageTable.At(cfg, index); bool boss = def.IsBoss;
        // p1.1.2 W5b: a line is formed with two core cards; without them by stage 10 the bot plays the general way.
        if (persona != null)
        {
            if (!log.formed && CoreHeld(s) >= 2) { log.formed = true; log.formedStage = index + 1; }
            if (!log.formed && index + 1 >= 10) persona = null;
        }
        cur = new StageLog { stage = index + 1, kind = def.stageKind, goldStart = s.gold, dice = s.dice.Count, ctrl = s.controllers.Count, slots = s.controllerSlots, targetBase = D(StageTable.NormalTarget(cfg, s.difficultyId, index)),
            controllers = s.controllers.Select(c => c.definitionId + (c.enchantmentId == "none" ? "" : ":" + c.enchantmentId)).ToArray(), endlessStage = def.endlessStage, endlessGroup = def.endlessGroup };
        enteringControllerIds = s.controllers.Select(c => c.instanceId).ToHashSet();
        cur.build = Snap(s);
        foreach (var h in s.handLevels) if (h.level > 0) cur.handLevels[h.handId] = h.level;
        foreach (var h in s.colorLevels) if (h.level > 0) cur.colorLevels[h.handId] = h.level;
        var permanent = s.dice.Where(d => d.lifetime == "permanent").ToArray();
        cur.permanentDice = permanent.Length; cur.glassDice = permanent.Count(d => d.isGlass); cur.goldFaces = permanent.Sum(d => d.faces.Count(f => f.isGold));
        cur.eightSidedDice = permanent.Count(EightSided); cur.traitGrowth = TraitGrowth(s);   // p1.1.7
        log.stages.Add(cur);
        evalCtx = new StageCtx { boss = boss, disabled = Array.Empty<string>(), target = cur.targetBase };
        var raw = PowerOfState(s); cur.powerRaw = raw.mean; cur.safeRaw = raw.safe; var pw = raw;
        if (boss && !string.IsNullOrEmpty(s.stage.modifierId))
        {
            // The boss modifier as the cycle panel shows it, and the stage as the session quotes it (budgets, target,
            // disabled controllers; with a scapegoat the modifier is quoted as already lifted).
            string mod = s.stage.modifierId; var fx = P.Fx(mod); var entry = session.EntryView();
            cur.modifier = mod; cur.targetMod = cur.targetBase * fx.targetPercent / 100.0;
            var withMod = PowerOfState(s, new StageCtx { modifierId = mod, boss = true, disabled = ControllerRules.DisabledBy(s.controllers, cfg, mod), target = cur.targetMod });
            cur.powerMod = withMod.mean; cur.safeMod = withMod.safe;
            var quoted = new StageCtx { modifierId = string.IsNullOrEmpty(entry.modifierId) ? null : entry.modifierId, disabled = entry.disabledControllerIds, boss = true,
                capacity = session.EffectiveCapacity, rolls = session.InitialRolls, submissions = session.InitialSubmissions, target = D(entry.target) };
            CheckQuotes(s, entry, quoted);
            if (Lab) RecordLab(s, index);
            var st = s;
            // p1.1.6 (DIAMOND_PARAMS C131): a diamond scapegoat stays in the row until its last use.
            if (entry.scapegoat) { cur.nullifiedBy = "C131"; if (entry.scapegoatUsesLeft == 0) { st = s.Clone(); st.controllers.Remove(st.controllers.First(c => c.definitionId == "C131")); } }
            pw = PowerOfState(st, quoted);
        }
        cur.power = pw.mean; cur.safe = pw.safe; cur.handMean = pw.hand; cur.handP25 = pw.handSafe; cur.subsBudget = pw.subs;
        if (boss) cur.growthShare = GrowthShares(s, raw);
        // Pressure challenge: accept only with a margin over the x1.5 target.
        if (def.riskEnabled)
        {
            cur.riskOffered = true;
            if (!opt.weak && pw.safe >= opt.riskFactor * D(StageTable.RiskTarget(cfg, s.difficultyId, index))) { Act(CommandKind.ChooseChallenge, c => c.risk = true); cur.risk = true; }
        }
        Act(CommandKind.StartStage);
        cur.target = D(session.State.stage.target);
        cur.handMeanOverTarget = cur.handMean / cur.target; cur.handP25OverTarget = cur.handP25 / cur.target;
    }

    /// <summary>p1.1.1 output: the cards of a state in their order (see CardSnap).</summary>
    List<CardSnap> Snap(RunState s)
    {
        string free = ControllerRules.FreeCultivationInstanceId(s.controllers, cfg); var list = new List<CardSnap>(); int position = 0;
        foreach (var c in s.controllers.Where(c => c.alive))
        {
            string id = c.definitionId; bool grows = ControllerRules.HasGrowth(id);
            list.Add(new CardSnap
            {
                instanceId = c.instanceId, id = id, enchant = string.IsNullOrEmpty(c.enchantmentId) ? "none" : c.enchantmentId, position = position++,
                growth = c.state.growth, catchup = c.state.growthCatchup, value = grows ? ControllerRules.GrowthValue(cfg, id, c.state) : 0,
                growthKind = ControllerRules.IsGrowthAdditive(id) ? "additive" : ControllerRules.IsGrowthBase(id) ? "base" : ControllerRules.IsGrowthMultiplier(id) ? "multiplier"
                    : ControllerRules.IsGrowthHandAdd(id) ? "handAdd" : ControllerRules.IsGrowthConditionalAdditive(id) ? "conditionalAdditive" : ControllerRules.IsGrowthPerItemBase(id) ? "perItemBase" : "",
                star = c.state.starPip, cultivated = c.state.cultivationFacesChanged, slotFree = c.HasEnchantment(ControllerRules.SlotlessEnchantmentId) || c.instanceId == free,
                diamond = c.star == 2 ? 1 : 0, enchants = c.Enchantments().ToList()
            });
        }
        return list;
    }
    /// <summary>BX-17: for every growth card held, power without it / power with it (mean stage total, no modifier).
    /// One more power estimate per growth card, so it is only taken before boss stages.</summary>
    Dictionary<string, double> GrowthShares(RunState s, Pw with)
    {
        var shares = new Dictionary<string, double>(); string tag = powerTag; powerTag = "growth-share";
        foreach (var c in s.controllers.Where(c => c.alive && ControllerRules.HasGrowth(c.definitionId)))
        {
            var without = s.Clone(); without.controllers.RemoveAll(x => x.instanceId == c.instanceId);
            shares[c.instanceId + ":" + c.definitionId] = PowerOfState(without).mean / Math.Max(1e-9, with.mean);
        }
        powerTag = tag; return shares;
    }

    /// <summary>The bot plans with ControllerRules + StageRules; the stage-select screen shows the session's own
    /// numbers. They must agree; a difference is recorded and reported, never hidden.</summary>
    void CheckQuotes(RunState s, StageEntryView entry, StageCtx quoted)
    {
        var entering = s.controllers.ToList(); string mod = quoted.modifierId;
        if (entry.scapegoat && entry.scapegoatUsesLeft == 0) entering.Remove(entering.First(c => c.definitionId == "C131"));
        var rules = StageRules.For(cfg, mod, ControllerRules.DisabledBy(entering, cfg, mod));
        // p1.1.6 W5B (RULES_DELTA 9.2): the rolls with the run's starting set, as GameSession.InitialRolls quotes them.
        int cap = ControllerRules.Capacity(entering, cfg, false, null, rules, s.trait, Build.SetCapacityDelta(cfg, s)), rolls = ControllerRules.RollBudget(entering, cfg, 0, null, rules, Build.SetRollsDelta(cfg, s), s.trait), subs = ControllerRules.SubmissionBudget(entering, cfg, null, rules, s.trait);
        bool sameDisabled = new HashSet<string>(rules.disabledIds).SetEquals(quoted.disabled);
        // p1.1.3: altars no longer change the entering set, so every row is checked.
        if ((cap != quoted.capacity || rolls != quoted.rolls || subs != quoted.submissions || !sameDisabled) && log.quoteMismatch++ == 0)
            log.firstQuoteMismatch = $"stage {s.stage.stageIndex + 1} modifier {s.stage.modifierId}: session quotes capacity/rolls/submissions {quoted.capacity}/{quoted.rolls}/{quoted.submissions} disabled [{string.Join(",", quoted.disabled)}], rules give {cap}/{rolls}/{subs} [{string.Join(",", rules.disabledIds)}]";
    }

    /// <summary>p1.1.6 W5B: the hand the session just dealt (HandReady, nothing rolled, nothing used yet). Its rolls must be
    /// the budget the bot plans with (Build.From reads the run's starting set, RULES_DELTA 9.2); a difference is counted and
    /// reported like a quote mismatch. The hand is also logged (StageLog.handRolls).</summary>
    void NoteDealtHand(RunState s)
    {
        string mod = session.CurrentModifierId; var rules = StageRules.For(cfg, string.IsNullOrEmpty(mod) ? null : mod, Array.Empty<string>());
        int mine = Build.From(s, P, true).rollsPerHand;
        cur?.handRolls.Add(new HandRollLog { rolls = s.hand.rollsRemaining, enchants = s.hand.rollBonusSourceIds?.Length ?? 0, bonus = s.stage.stageRollBonus,
            mod = mod ?? "", fixedRolls = rules.rollsFixed, rollsDelta = rules.rollsDelta, mine = mine });
        if (mine != s.hand.rollsRemaining && log.rollMismatch++ == 0)
            log.firstRollMismatch = $"stage {s.stage.stageIndex + 1} hand {s.hand.handId} set {s.startingSetId} modifier {mod}: the session dealt {s.hand.rollsRemaining} rolls, the bot plans with {mine}";
    }
    string dealtHand;

    /// <summary>Items used before the first roll of a stage.
    ///   I08  when the boss modifier costs at least a quarter of the build's power and the stage is not already safe
    ///        (safe power below 2x target), or when it would downgrade hands the build has levelled (HandDowngrade);
    ///   I07, I02  unless the stage is safe (safe power at least 2x target); I06 only when the stage looks out of
    ///        reach (safe power below target), otherwise it waits for the last submission (SubmissionItems). With a
    ///        full bag and C110 / C111 feeding it, one of them is used anyway to make room;
    ///   I12  when more dice are alive than the bar holds, one more slot adds at least 10% and the stage is not safe.
    /// Under NoItems only I08 is allowed.</summary>
    void UseStageItems(RunState s)
    {
        if (s.stage.submissionOrdinal != 0 || s.hand.hasRolled || s.inventory.Count == 0) return;
        var fx = P.Fx(session.CurrentModifierId);
        var charm = s.inventory.FirstOrDefault(x => x.contentId == "I08");
        if (charm != null && fx != ModFx.None && cur.nullifiedBy == null)
        {
            double with = Math.Sqrt(Math.Max(1e-9, cur.powerMod) * Math.Max(cur.safeMod, cur.powerMod * 0.02)) / Math.Max(1, cur.targetMod);
            double without = Math.Sqrt(Math.Max(1e-9, cur.powerRaw) * Math.Max(cur.safeRaw, cur.powerRaw * 0.02)) / cur.targetBase;
            bool hurts = 1 - with / Math.Max(1e-9, without) >= 0.25 && cur.safe < 2.0 * cur.target;
            if (hurts && TryUse(charm))
            {
                cur.nullifiedBy = "I08"; s = session.State; cur.target = D(s.stage.target); cur.power = cur.powerRaw; cur.safe = cur.safeRaw; fx = ModFx.None;
            }
        }
        if (fx.noItems) return;
        // p0.9.0 used these as soon as it had them (it only bought them when a stage looked out of reach). With free
        // items arriving from C110 / C111 / loot that would waste them on safe stages, so:
        bool safeStage = cur.safe >= 2.0 * cur.target, shortStage = cur.safe < 1.0 * cur.target;
        bool fed = s.controllers.Any(c => c.definitionId == "C110" || c.definitionId == "C111");
        foreach (string id in new[] { "I07", "I02", "I06" })
            foreach (var item in session.State.inventory.Where(x => x.contentId == id).ToArray())
            {
                var now = session.State; bool bagFull = fed && now.inventory.Count >= now.consumableSlots;
                if (id == "I02" && (now.dice.Count >= cfg.maxActiveDice || now.dice.Count(d => d.lifetime == "stage_temporary") >= ControllerRules.TemporaryDiceCap(cfg, now.controllers))) continue;
                // I06 waits for the last submission of a stage that is still short (SubmissionItems) unless the stage looks out of reach.
                if (id == "I06" ? !(shortStage || bagFull) : safeStage && !bagFull) continue;
                TryUse(item);
            }
        foreach (var item in session.State.inventory.Where(x => x.contentId == "I12").ToArray())
        {
            var now = session.State;
            if (now.stage.capacity >= cfg.maxSubmitCapacity || now.dice.Count <= now.stage.capacity || cur.safe >= 2.0 * cur.target) break;
            var b0 = Build.From(now, P, true); var p0 = Power(b0, opt.powerHands, powerSeed);
            var b1 = Build.From(now, P, true); b1.capacity++; var p1 = Power(b1, opt.powerHands, powerSeed);
            if (p1.V < 1.10 * p0.V || !TryUse(item)) break;
        }
    }

    void Select(RunState s)
    {
        var b = Build.From(s, P, true, s.hand.largeBuff, s.hand.smallBuff);
        b.subsLeft = s.stage.remainingSubmissions;   // C68 / C102 pay only on the stage's last submission
        // p1.1.2 BestHandOnly: a hand only counts on its own, so it must reach the whole target.
        strong.Set(b); strong.needed = Math.Max(1, D(s.stage.target) - (b.fx.bestHandOnly ? 0 : D(s.stage.score)));
        var all = s.dice.OrderBy(d => d.createdSerial).ToArray();
        int[] face = new int[12]; int locked = 0, alive = (1 << all.Length) - 1;
        for (int i = 0; i < all.Length; i++)
        {
            var r = s.hand.currentResults.First(x => x.dieId == all[i].dieId);
            face[i] = r.hasRolled ? int.Parse(r.currentFaceId.Substring(1)) - 1 : 0;
            if (s.hand.orderedLockedIds.Contains(all[i].dieId)) locked |= 1 << i;
        }
        int rolled = alive & ~locked;
        var rngBefore = strong.rng;
        // p1.1.2 TollPerRoll: the planner only counts the rolls the wallet can pay for (the session refuses the rest).
        int toll = session.NextRollToll, affordable = toll > 0 ? (int)Math.Min(s.hand.rollsRemaining, s.gold / toll) : s.hand.rollsRemaining;
        int add = strong.Decide(locked, alive, rolled, affordable, s.hand.rollsUsed, face, s.hand.c05Used, out bool submit);
        if (locked != 0 && TryUnlock(s, all, locked, alive, face, strong.lastDecideValue, rngBefore)) return;   // the state changed: decide again
        if (add != 0) Act(CommandKind.ConfirmLocks, c => c.dieIds = Enumerable.Range(0, all.Length).Where(i => (add >> i & 1) != 0).Select(i => all[i].dieId).ToArray());
        if (!submit) { Act(CommandKind.Roll); return; }
        // The unlocked dice stay in the pool of this submission.
        int mask = locked | add, pool = alive & ~mask, rollsLeft = s.hand.rollsRemaining, used = s.hand.rollsUsed;
        double expected = strong.FinalEval(mask, pool, rollsLeft, used, face, true);
        Func<Build> rebuild = () =>
        {
            var now = session.State; var nb = Build.From(now, P, true, now.hand.largeBuff, now.hand.smallBuff); nb.subsLeft = now.stage.remainingSubmissions;
            strong.Set(nb); expected = strong.FinalEval(mask, pool, rollsLeft, used, face, true); return nb;
        };
        if (s.inventory.Count > 0 && !b.fx.noItems) b = SubmissionItems(s, b, mask, pool, rollsLeft, used, face, all, ref expected, rebuild);
        SetOrder(all);
        var receipt = Act(CommandKind.Submit).receipt; double real = D(receipt.score);
        if (real > cur.bestHand) cur.bestHand = real; if (real > log.highestHand) log.highestHand = real;
        cur.glassBroken += receipt.effects.Count(e => e.kind == "DieBroken");
        {
            // p1.1.7 (8-b): the red group's part in the hand, from the real breakdown.
            var parts = session.State.lastSubmission.breakdown; cur.hands++; cur.handScore += real;
            if (RedHand(parts)) cur.redHands++;
            if (parts.redMult100 > 100) cur.redScore += real * (1 - 100.0 / parts.redMult100);
        }
        // Self-check: the planner's value for the submission it chose must be the score the real session awards.
        if (b.cnt[53] == 0)
        {
            log.predicted++;
            if (Math.Abs(Math.Floor(expected + 1e-6) - real) > 1e-9 * real + 0.5 && log.mispredicted++ == 0)
                log.firstMisprediction = $"stage {s.stage.stageIndex + 1} modifier={session.State.stage.modifierId} planner={expected:R} session={real:R} trait={log.trait} controllers=[{string.Join(",", s.controllers.Select(c => c.definitionId))}]";
        }
    }
    /// <summary>p1.1.1 section 8: take one locked die back (UnlockDie) when that is clearly worth more than going on
    /// with the locks as they are. The session picks the source: the free unlock of C154 first, then a key ring use.
    /// Each locked die is valued by the same decision the planner makes for the hand (its utility: the score, capped
    /// at what the stage still needs), with that die back among the unlocked ones: with rolls left it may be thrown
    /// again, without rolls it may simply be left out of the submission. The free unlock is taken for a gain of 8%,
    /// a key ring use (one third of a 3-gold item) for 20%; never when the hand already clears the stage.
    /// The planner's look-ahead itself does not know that locks can be undone.</summary>
    bool TryUnlock(RunState s, DieInstance[] all, int locked, int alive, int[] face, double current, Rng rngBefore)
    {
        var quote = session.UnlockQuote(); if (!quote.available) return false;
        if (current >= strong.needed) return false;
        double margin = quote.sourceId == "C154" ? 1.08 : 1.20, best = current * margin + 1e-9; int pick = -1;
        var keep = strong.rng;
        for (int i = 0; i < all.Length; i++)
        {
            if ((locked >> i & 1) == 0) continue;
            int locked2 = locked & ~(1 << i);
            // The same planning random numbers as the decision it is compared with.
            strong.rng = rngBefore; strong.Decide(locked2, alive, alive & ~locked2, s.hand.rollsRemaining, s.hand.rollsUsed, face, s.hand.c05Used, out _);
            if (strong.lastDecideValue > best) { best = strong.lastDecideValue; pick = i; }
        }
        strong.rng = keep;
        if (pick < 0) return false;
        string dieId = all[pick].dieId, source = session.UnlockQuote(dieId).sourceId;
        if (!Try(CommandKind.UnlockDie, c => c.targetDieId = dieId, "unlock " + dieId)) return false;
        if (source == "C154") { cur.unlocksFree++; log.unlocksFree++; } else { cur.unlocksKey++; log.unlocksKey++; cur.itemsUsed++; cur.items.Add("I13"); }
        return true;
    }
    void SetOrder(DieInstance[] all)
    {
        var order = strong.bestOrd.Take(strong.bestN).Select(i => all[i].dieId).ToArray();
        if (!session.State.hand.orderedLockedIds.SequenceEqual(order)) Act(CommandKind.Reorder, c => c.dieIds = order);
    }

    /// <summary>Items used on the submission that is about to be made (all dice are locked, the order is planned).
    ///   I10 / I01  when the wave raises this submission by at least 25% and the submission alone does not clear the stage;
    ///   I11  on the first die of the order when its face is not gold yet (if order does not matter, the highest
    ///        non-gold pip is moved to the front first);
    ///   I06  when this is the stage's last submission and it does not clear the stage;
    ///   I09  when the submission does not clear the stage on its own and either doubling it does, or it is the last
    ///        submission, or the stage looked risky (safe power below 1.3x target) and the hand is at least 70% of a typical one.</summary>
    Build SubmissionItems(RunState s, Build b, int mask, int pool, int rollsLeft, int used, int[] face, DieInstance[] all, ref double expected, Func<Build> rebuild)
    {
        double needed = strong.needed;
        if (expected < needed && !b.redWave && !b.blueWave)
        {
            var blue = s.inventory.FirstOrDefault(x => x.contentId == "I10"); var redItem = s.inventory.FirstOrDefault(x => x.contentId == "I01");
            double vb = -1, vr = -1;
            if (blue != null) { b.blueWave = true; vb = strong.FinalEval(mask, pool, rollsLeft, used, face, false); b.blueWave = false; }
            if (redItem != null) { b.redWave = true; vr = strong.FinalEval(mask, pool, rollsLeft, used, face, false); b.redWave = false; }
            var wave = vb >= 1.25 * expected && vb >= vr ? blue : vr >= 1.25 * expected ? redItem : null;
            if (wave != null && TryUse(wave)) b = rebuild(); else if (blue != null || redItem != null) strong.FinalEval(mask, pool, rollsLeft, used, face, true);
        }
        var pen = session.State.inventory.FirstOrDefault(x => x.contentId == "I11");
        if (pen != null)
        {
            int n = strong.bestN, pick = -1;
            if (!b.pos)
            {
                for (int k = 0; k < n; k++) { int die = strong.bestOrd[k]; if (!b.dice[die].temp && !b.dice[die].gold[face[die]] && (pick < 0 || b.dice[die].pip[face[die]] > b.dice[strong.bestOrd[pick]].pip[face[strong.bestOrd[pick]]])) pick = k; }
                if (pick > 0) { (strong.bestOrd[0], strong.bestOrd[pick]) = (strong.bestOrd[pick], strong.bestOrd[0]); pick = 0; }
            }
            else if (!b.dice[strong.bestOrd[0]].temp && !b.dice[strong.bestOrd[0]].gold[face[strong.bestOrd[0]]]) pick = 0;
            if (pick == 0) { SetOrder(all); if (TryUse(pen)) b = rebuild(); }
        }
        // I06: one more submission, taken only when this is the last one and it does not clear the stage.
        var extra = session.State.inventory.FirstOrDefault(x => x.contentId == "I06");
        if (extra != null && expected < needed && session.State.stage.remainingSubmissions == 1 && TryUse(extra)) b = rebuild();
        var spark = session.State.inventory.FirstOrDefault(x => x.contentId == "I09");
        if (spark != null && !session.State.hand.doubleScore && expected < needed)
        {
            double typical = cur.power / Math.Max(1, b.submissions);
            bool clinch = 2 * expected >= needed, last = session.State.stage.remainingSubmissions == 1, risky = cur.safe < 1.3 * cur.target && expected >= 0.7 * typical;
            if ((clinch || last || risky) && TryUse(spark)) b = rebuild();
        }
        return b;
    }

    void Settle(RunState s)
    {
        var r = s.lastStageSettlement;
        cur.cleared = true; cur.score = D(r.score); cur.subsUsed = s.stage.submissionOrdinal; cur.unusedSubs = r.remainingSubmissions; cur.recordBroken = s.stage.handRecordBroken;
        cur.reward = r.baseReward; cur.unused = r.unusedSubmissionReward; cur.interest = r.interest; cur.ctlIncome = r.controllerIncome; cur.pig = r.goldBefore - cur.goldStart; cur.goldAfterSettle = r.goldAfter;
        cur.goldAfterShop = r.goldAfter;
        // Controllers that appeared during the stage can only come from C112.
        foreach (var c in s.controllers) if (!enteringControllerIds.Contains(c.instanceId)) cur.granted.Add(c.definitionId);
    }

    // ---------- shop ----------
    /// <summary>exact: the gain was computed, not measured from sampled hands, so the noise floor (minGain) does not apply.</summary>
    sealed class Cand { public string key, label; public double gain; public long price; public Action buy; public bool stale, reevaluate, exact; }
    /// <summary>A gain below this is not worth a command even when it is exact.</summary>
    const double ExactFloor = 0.01;
    double Floor(Cand c) => c.exact ? ExactFloor : opt.minGain;

    RunState WithController(RunState s, ControllerInstance offer, string removeInstanceId)
    {
        var st = s.Clone(); if (removeInstanceId != null) st.controllers.RemoveAll(c => c.instanceId == removeInstanceId);
        // p1.1.1: a growth card on offer carries its catch-up, which the acquired card keeps; everything else starts fresh.
        var c2 = offer.Clone(); c2.state = new ControllerDynamicState { growthCatchup = offer.state?.growthCatchup ?? 0 }; c2.alive = true; st.controllers.Add(c2);
        // p1.1.6 (RULES_DELTA 3): the hypothetical acquisition merges exactly as the session would, so a third copy is
        // valued as the diamond it becomes (two cards fewer, the merged state and enchantments, the gold of repeats).
        MergeIn(cfg, st, c2.definitionId);
        return st;
    }
    /// <summary>p1.1.6 (RULES_DELTA 3-a to 3-e): what GameSession.MergeCopies does to the card row and the wallet, with the
    /// same pure rules (ControllerRules.MergeCopies / Merge / ApplyMerge): three live one-star copies of a card that is not
    /// unique become one diamond at the leftmost copy's place. No effect records, no shop bookkeeping. False = no merge.</summary>
    public static bool MergeIn(GameConfig cfg, RunState st, string definitionId)
    {
        if (st.isDebug) return false;
        var copies = ControllerRules.MergeCopies(st.controllers, definitionId, cfg).Take(cfg.diamondRules.mergeCopies).ToArray();
        if (copies.Length < cfg.diamondRules.mergeCopies) return false;
        var merge = ControllerRules.Merge(copies, cfg); ControllerRules.ApplyMerge(copies[0], merge);
        foreach (var gone in copies.Skip(1)) st.controllers.Remove(gone);
        st.gold = checked(st.gold + merge.cashOutGold);
        return true;
    }
    /// <summary>Use the session quote, capped by what this bot actually paid in the open shop. The cap also keeps
    /// estimates conservative before the separately implemented C98 resale rule is integrated.
    /// p1.1.6: the session quote already is the diamond price (3 x base + every enchantment, RULES_DELTA 2.6-a) and the
    /// cap of a diamond merged in this shop (2.6-d); the gold a diamond C140 pays on top of a sale (2.6-e) is added.</summary>
    long SaleEstimate(string instanceId)
    {
        long quoted = session.GetControllerSalePrice(instanceId);
        return (paidThisShop.TryGetValue(instanceId, out long paid) ? Math.Min(quoted, paid) : quoted) + session.GetControllerSaleBonus(instanceId);
    }
    GameSession AfterSale(RunState s, string instanceId)
    {
        var quote = new GameSession(cfg, new MemorySaveStore(), s);
        var result = quote.Execute(new SessionCommand { kind = CommandKind.Sell, itemInstanceId = instanceId,
            commandId = "sim-sale-" + instanceId, expectedActionSequence = quote.ActionSequence });
        if (!result.accepted) throw new InvalidOperationException("Sale estimate rejected: " + result.error);
        var after = quote.State; after.gold = s.gold + SaleEstimate(instanceId);
        return new GameSession(cfg, new MemorySaveStore(), after);
    }

    // ---------- habits: simple observable quantities the growth and economy estimates are built from ----------
    /// <summary>Per-stage rates. From the run so far (blended with a prior worth three stages) and from the hands
    /// simulated with the current build.</summary>
    sealed class Habits
    {
        public double subs = 2.2, unusedSubs = 0.8, upgrades = 0.3, levels = 0.8, sells = 0.3, buys = 1.0, items = 0.3, risk = 0.5, record = 0.7;   // per stage
        public double rolls = 3, noRed = 0.1, red3 = 0.1, same = 0.3, half = 0.3, dice = 4, pool = 1, redShare = 0.5;                  // per simulated hand
        public int glass; public long gold; public bool danger, comfy;
        /// <summary>p1.1.5, per simulated hand of a build: the share that meets each new growth card's condition
        /// (Build.GrowthFlag) and the mean rolls left when submitting (C148).</summary>
        public double[] cond = new double[(int)Build.GrowthFlag.Count]; public double rollsLeft;
        /// <summary>p1.2.0: mean red group beyond C57's threshold per simulated hand (its growth event rises with it).</summary>
        public double extraRed;
        /// <summary>p1.1.5, per stage of the run: the share of cleared stages that used their last submission (C102 pays
        /// on it; the bot stops as soon as a stage is cleared).</summary>
        public double lastSub = 0.3;
        public void Rates(HandStats stats)
        {
            for (int q = 0; q < cond.Length; q++) cond[q] = stats.Share((Build.GrowthFlag)q);
            rollsLeft = stats.hands == 0 ? 0 : stats.rollsLeft / stats.hands; extraRed = stats.hands == 0 ? 0 : stats.extraRed / stats.hands;
        }
    }
    Habits hab = new Habits();
    /// <summary>The half-score line of the current shop's statistics (C97), reused by Project's candidate-rate estimate.</summary>
    double shopHalfScore;
    static double Blend(double sum, int n, double prior) => (sum + prior * 3) / (n + 3);
    void Observe(RunState s, HandStats stats, bool danger, bool comfy)
    {
        // p1.1.6 W5C: in endless mode the run so far is the main line (mainLog) and the endless stages (log).
        var cleared = (mainLog == null ? log.stages : mainLog.stages.Concat(log.stages)).Where(x => x.cleared).ToArray(); int n = cleared.Length;
        var pressure = cleared.Where(x => x.riskOffered).ToArray();
        hab = new Habits
        {
            subs = Blend(cleared.Sum(x => (double)x.subsUsed), n, 2.2), unusedSubs = Blend(cleared.Sum(x => (double)x.unusedSubs), n, 0.8),
            upgrades = Blend(cleared.Sum(x => (double)x.bought.Concat(x.gifts).Concat(x.lootTaken).Count(l => l.StartsWith("U"))), n, 0.3),
            levels = Blend(cleared.Sum(x => (double)x.bought.Count(l => l.StartsWith("up:") || l.StartsWith("study:"))), n, 0.8),
            sells = Blend(cleared.Sum(x => (double)x.bought.Concat(x.lootTaken).Count(l => l.Contains("(replaces"))), n, 0.3),
            buys = Blend(cleared.Sum(x => (double)x.bought.Count(l => l.StartsWith("C") || l.StartsWith("U"))), n, 1.0),
            items = Blend(cleared.Sum(x => (double)x.itemsUsed), n, 0.3),
            risk = Blend(pressure.Sum(x => x.risk ? 1.0 : 0.0), pressure.Length, 0.5),
            record = Blend(cleared.Sum(x => x.recordBroken ? 1.0 : 0.0), n, 0.7),
            rolls = stats.RollsPerHand, noRed = stats.ShareNoRed, red3 = stats.ShareRed3, same = stats.ShareSame, half = stats.ShareHalf,
            dice = stats.DicePerHand, pool = stats.PoolPerHand, redShare = stats.RedShare,
            glass = s.dice.Count(d => d.isGlass), gold = s.gold, danger = danger, comfy = comfy,
            lastSub = Blend(cleared.Sum(x => x.subsBudget > 0 && x.subsUsed >= x.subsBudget ? 1.0 : 0.0), n, 0.3)
        };
        hab.Rates(stats);
    }
    /// <summary>p1.1.6 W5C: one past the stage the valuations treat as the run's last, seen from the next stage: the end of the
    /// main line (24 stages) there; in endless mode EndlessStagesAhead stages on (endless mode has no last stage).</summary>
    int HorizonEnd(int nextIndex) => nextIndex > StageTable.FinalMainIndex(cfg) ? nextIndex + EndlessStagesAhead : StageTable.MainStageCount(cfg);
    /// <summary>Stages still to play from the next one (p1.1.6 W5C: up to the horizon end in endless mode).</summary>
    int StagesLeft(int nextIndex) => HorizonEnd(nextIndex) - nextIndex;
    int StagesOfKind(string kind, int from, int toExclusive) { int n = 0, end = Math.Min(HorizonEnd(Math.Max(0, from)), toExclusive); for (int i = Math.Max(0, from); i < end; i++) if (StageTable.At(cfg, i).stageKind == kind) n++; return n; }
    /// <summary>Boss stages still to clear that are followed by a shop (the final boss pays nothing afterwards; p1.1.6 W5C: in
    /// endless mode the stage at the horizon end counts as that final stage).</summary>
    int BossesAhead(int nextIndex) => StagesOfKind("boss", nextIndex, HorizonEnd(nextIndex) - 1);

    /// <summary>Growth cards start small, so the shop values every build at its projected state (p1.1.1: no cap):
    ///   grown' = grown + events per stage x event size x horizon,   horizon = min(stages still to play, 6; 2 if the next stage looks dangerous)
    /// The events per stage of each card are listed at ProjectedGrowth. C141 decays instead (see below). Applied to
    /// owned and candidate cards alike, so an owned growth card is not sold for a card that is only stronger today.
    /// Face-growth cards: see ProjectFaces.</summary>
    void Project(RunState st, int nextIndex)
    {
        double horizon = Math.Min(StagesLeft(nextIndex), hab.danger ? 2 : GrowthHorizon);
        projecting = st;
        // p1.1.5 (RULES_DELTA 6.1): the hand-add and conditional-additive growth cards grow on what the build plays (pair
        // kinds, straights, all different pips, rolls left ...). For a card the run already holds, the habits of the current
        // build say how often that happens. A card that is only a candidate changes what is played, so its rates are measured
        // on the candidate build itself (one more power estimate, with every card at its value of today, before anything is
        // projected): the card at its start value, which understates the pull of a grown card.
        Habits own = null; HashSet<string> held = null;
        if (st.controllers.Any(c => IsPlayGrowth(c.definitionId)))
        {
            held = session.State.controllers.Select(x => x.instanceId).ToHashSet();
            if (st.controllers.Any(c => IsPlayGrowth(c.definitionId) && !held.Contains(c.instanceId)))
            {
                var ownStats = new HandStats(); string tag = powerTag; powerTag = "growth-rate";
                PowerOfState(st, null, ownStats, shopHalfScore); powerTag = tag;
                own = new Habits(); own.Rates(ownStats);
            }
        }
        var gains = new List<(ControllerInstance card, double gain)>();   // p1.2.0: what the submissions add to each card
        foreach (var c in st.controllers.ToArray())
        {
            string id = c.definitionId; long today = c.state.growth;
            if (own != null && IsPlayGrowth(id) && !held.Contains(c.instanceId))
            {
                c.state.growth = (long)Math.Round(Math.Max(c.state.growth, PlayGrowth(id, c.state.growth, horizon, own)));
                gains.Add((c, c.state.growth - today));
                continue;
            }
            if (id == "C141")
            {
                var fade = cfg.Controller("C141").ParametersFor(c.star);   // p1.1.6: a diamond starts at four times the bonus and fades four times as fast
                // p1.1.1: +4 falling by 1 per cleared stage. Valued at its mean bonus over the horizon (0 once it is
                // gone); dropped from the projection when that mean is below +1.
                int steps = Math.Max(1, (int)Math.Round(horizon)); double sum = 0;
                for (int k = 0; k < steps; k++) sum += Math.Max(0, fade.initialAdditive100 - (c.state.growth + k) * fade.decayPerClear100);
                double mean = sum / steps;
                if (mean < 100) { st.controllers.Remove(c); continue; }
                c.state.growth = Math.Max(c.state.growth, Math.Min(fade.expireGrowth - 1, (long)Math.Round((fade.initialAdditive100 - mean) / fade.decayPerClear100)));
                continue;
            }
            if (!ControllerRules.HasGrowth(id)) continue;
            c.state.growth = (long)Math.Round(Math.Max(c.state.growth, ProjectedGrowth(id, c.state.growth, nextIndex, horizon)));
            if (GrowsBySubmission(id)) gains.Add((c, c.state.growth - today));
        }
        // p1.2.0 (RULES_DELTA 3.6): a real C46 doubles that growth for the card on its right; the bot puts the card that gains
        // most there before every stage (KeepDoublerLeft), so the projection counts it for that card.
        int doublers = st.controllers.Count(c => c.alive && c.definitionId == "C46");
        if (doublers > 0) foreach (var g in gains.Where(g => g.gain > 0).OrderByDescending(g => GrowthWorth(g.card.definitionId, g.gain)).Take(doublers)) g.card.state.growth += (long)Math.Round(g.gain * (cfg.Controller("C46").parameters.rightGrowthMultiplier - 1));
        // p1.1.7 (RULES_DELTA 3-d): a trait that grows (C81, C83) grows like the same card held, at the rate of the current build.
        if (TraitGrows(st)) { var g = st.trait.state; g.growth = (long)Math.Round(Math.Max(g.growth, ProjectedGrowth(st.trait.definitionId, g.growth, nextIndex, horizon))); }
        ProjectFaces(st, horizon);
    }
    /// <summary>p1.2.0: the cards that grow in the submission's own growth plan (what C46 doubles).</summary>
    static bool GrowsBySubmission(string id) => id == "C54" || id == "C55" || id == "C56" || id == "C57" || IsPlayGrowth(id);
    /// <summary>p1.2.0, a stated estimate used only to rank growth cards of different units against each other: 20 base points
    /// count like +1 of the additive zone, +1 of a growing factor like +8.</summary>
    static double GrowthWorth(string id, double gain) => ControllerRules.IsGrowthHandAdd(id) || ControllerRules.IsGrowthBase(id) ? gain / 20 : ControllerRules.IsGrowthMultiplier(id) ? gain / 12.5 : gain / 100;
    static bool TraitGrows(RunState st) => ControllerRules.HasTrait(st.trait) && ControllerRules.HasGrowth(st.trait.definitionId);
    /// <summary>Stages a growth card is projected over when the next stage does not look dangerous (p1.1.1: no cap on
    /// the value itself, so the horizon is the only brake).</summary>
    public const double GrowthHorizon = 6;
    /// <summary>p1.1.1 section 5: the grown part (in the unit of the card: hundredths, or points for base cards) a
    /// growth card is expected to hold after `horizon` more stages. No cap. Events per stage come from the habits:
    ///   C55 S                      C56 S x share(no red)            C57 S x share(red group >= 3), plus growthEventPerExtraRed
    ///                                                                  x S x mean red group beyond 3 (p1.2.0)
    ///   C58 1                      C59 unused submissions           C60 die upgrade transactions per shop
    ///   C61 levels gained per shop C62 rolls per hand x S           C51 share of shops with a sale (at most 1)
    ///   C125 share of cleared stages that beat the run's highest hand
    ///   C129 boss stages in the horizon / horizon                   C132 pressure stages x acceptance / horizon
    ///   C134 item uses per stage (a key ring use counts)            C100 4.5 gold x share of shops with a sale (p1.1.3)
    ///   C54: N = horizon x S submissions of g := p (g + event) + (1 - p) g / 2, p = share of hands repeating the
    ///        previous primary hand (a different hand halves the grown part instead of clearing it).</summary>
    double ProjectedGrowth(string id, double g, int nextIndex, double horizon)
    {
        if (IsPlayGrowth(id)) return PlayGrowth(id, g, horizon, hab);
        double step = cfg.Controller(id).parameters.growthEvent, rate;
        switch (id)
        {
            case "C54":
                {
                    double p = Math.Min(0.95, hab.same); int n = (int)Math.Round(horizon * hab.subs);
                    for (int k = 0; k < n; k++) g = p * (g + step) + (1 - p) * Math.Floor(g / 2);
                    return g;
                }
            case "C51": rate = step * Math.Min(1, hab.sells); break;
            // p1.1.3 (RULES_DELTA 6.2): the altar grows by the sold card's base price x step on the first sale of a shop;
            // a shop follows roughly every stage, and the bot's sales are mostly 4-5 gold cards.
            case "C100": rate = step * 4.5 * Math.Min(1, hab.sells); break;
            case "C55": rate = step * hab.subs; break;
            case "C56": rate = step * hab.subs * hab.noRed; break;
            case "C57": rate = hab.subs * (step * hab.red3 + cfg.Controller("C57").parameters.growthEventPerExtraRed * hab.extraRed); break;   // p1.2.0 (2-e)
            case "C58": rate = step; break;
            case "C59": rate = step * hab.unusedSubs; break;
            // p1.1.5 (RULES_DELTA 6.3): plus cardChangeEvent on every occasion a held card rewrites a face (an estimate).
            case "C60": rate = step * hab.upgrades + cfg.Controller("C60").parameters.cardChangeEvent * FaceChangeOccasionsPerStage(projecting); break;
            case "C61": rate = step * hab.levels; break;
            case "C62": rate = step * hab.rolls * hab.subs; break;
            // p1.1.5 (RULES_DELTA 6.4): every item use, like C134 (a key ring use counts).
            case "C135": rate = step * hab.items; break;
            case "C125": rate = step * hab.record; break;
            case "C129": rate = step * StagesOfKind("boss", nextIndex, Math.Min(HorizonEnd(nextIndex) - 1, nextIndex + (int)horizon)) / Math.Max(1, horizon); break;
            case "C132": rate = step * hab.risk * StagesOfKind("pressure", nextIndex, nextIndex + (int)horizon) / Math.Max(1, horizon); break;
            case "C134": rate = step * hab.items; break;
            default: rate = 0; break;
        }
        return g + rate * horizon;
    }
    /// <summary>p1.1.5: the hand-add and conditional-additive growth cards (RULES_DELTA 6.1, 6.2): they grow when their own
    /// source triggers, so their rate comes from the hands a build plays.</summary>
    static bool IsPlayGrowth(string id) => ControllerRules.IsGrowthHandAdd(id) || ControllerRules.IsGrowthConditionalAdditive(id);
    /// <summary>The build Project is working on (read by the C60 and C161 estimates).</summary>
    RunState projecting;
    /// <summary>p1.1.5 (RULES_DELTA 6.2, 6.5): grown part after `horizon` more stages, rates per stage (S = submissions per
    /// stage of the run, share = share of the simulated hands of `from` that meet the card's condition, Build.GrowthFlag):
    ///   C11 C81 C83 C84 C85 C08 C14 C144 C40 C28 C156 C75 C77 C18   event x S x share
    ///   C153  event x 1 (the stage's first submission always happens), p1.2.0: + the share of last submissions with C102
    ///   C102  event x share of cleared stages that used their last submission (the bot stops once a stage is cleared)
    ///   C148  event x S x mean rolls left per hand (it grows by rolls left x event; a hand with none adds 0)
    ///   C161  event x (S x the other real cards of the build that grow in one submission (GrowersPerSubmission)
    ///         + p1.2.0: their growth at other moments (GrowersOutside))
    /// No cap, like the other growth cards; the horizon is the only brake.</summary>
    double PlayGrowth(string id, double g, double horizon, Habits from)
    {
        double step = cfg.Controller(id).parameters.growthEvent, rate;
        switch (id)
        {
            case "C153": rate = step * (1 + (projecting != null && projecting.controllers.Any(c => c.alive && c.definitionId == "C102") ? hab.lastSub : 0)); break;
            case "C102": rate = step * hab.lastSub; break;
            case "C148": rate = step * hab.subs * from.rollsLeft; break;
            case "C161": rate = step * (hab.subs * GrowersPerSubmission(projecting, from) + GrowersOutside(projecting)); break;
            default: rate = step * hab.subs * Share(id, from); break;
        }
        return g + rate * horizon;
    }
    static readonly Dictionary<string, Build.GrowthFlag> FlagOf = Enum.GetValues(typeof(Build.GrowthFlag)).Cast<Build.GrowthFlag>().Where(f => f != Build.GrowthFlag.Count).ToDictionary(f => f.ToString(), f => f);
    /// <summary>The share of the simulated hands of `from` that meet the trigger condition of a play-growth card.</summary>
    static double Share(string id, Habits from) => FlagOf.TryGetValue(id, out var f) ? from.cond[(int)f] : 0;
    /// <summary>p1.1.5 C161 (RULES_DELTA 6.5), an estimate: the other real cards of `st` that grow in one submission = the sum
    /// of their chances per submission: C55 1, C56 the share of hands without a red die, C57 with a red group of 3 or more,
    /// C54 repeating the primary hand, every play-growth card the share of hands that meet its condition (C148: rolls left).
    /// Mimics never grow; the cards that grow at other moments are in GrowersOutside, C62 (rolls) counts nowhere.</summary>
    double GrowersPerSubmission(RunState st, Habits from)
    {
        if (st == null) return 0; double sum = 0;
        foreach (var c in st.controllers.Where(c => c.alive && c.definitionId != "C161"))
        {
            string id = c.definitionId;
            sum += id == "C55" ? 1 : id == "C56" ? hab.noRed : id == "C57" ? hab.red3 : id == "C54" ? Math.Min(0.95, hab.same)
                : id == "C153" ? 1 / Math.Max(1, hab.subs) : id == "C102" ? hab.lastSub / Math.Max(1, hab.subs) : IsPlayGrowth(id) ? Share(id, from) : 0;
        }
        return sum;
    }
    /// <summary>p1.2.0 C161 (RULES_DELTA 3.7), an estimate per stage: how often the other real cards of `st` grow outside a
    /// submission: C58 once, C51 / C100 the shops with a sale, C59 a stage with a submission left, C60 upgrades and rewritten
    /// faces, C61 levels gained, C125 records, C129 bosses, C132 accepted pressure, C134 / C135 items used.</summary>
    double GrowersOutside(RunState st)
    {
        if (st == null) return 0; double sum = 0;
        foreach (var c in st.controllers.Where(c => c.alive))
            switch (c.definitionId)
            {
                case "C58": sum += 1; break;
                case "C51": case "C100": sum += Math.Min(1, hab.sells); break;
                case "C59": sum += Math.Min(1, hab.unusedSubs); break;
                case "C60": sum += hab.upgrades + FaceChangeOccasionsPerStage(st); break;
                case "C61": sum += hab.levels; break;
                case "C125": sum += hab.record; break;
                case "C129": sum += 1 / 3.0; break;
                case "C132": sum += hab.risk / 3.0; break;
                case "C134": case "C135": sum += hab.items; break;
            }
        return sum;
    }
    /// <summary>p1.1.5 C60.cardChangeEvent (RULES_DELTA 6.3), a stated estimate: occasions per stage on which a card held in
    /// `st` rewrites a permanent face = submissions per stage x the chance that at least one held submission-time card does
    /// (independent chances from the table; C07 acts on the stage's first submission only), plus 1 when a settlement card
    /// (C115, C120, C121) is held. It ignores that faces run out (a die that is all blue is not dyed again), so it overstates
    /// late growth.</summary>
    static readonly Dictionary<string, double> SubmissionFaceChangers = new Dictionary<string, double> { { "C38", 0.9 }, { "C117", 0.9 }, { "C118", 0.9 }, { "C119", 0.9 }, { "C122", 0.9 }, { "C124", 0.9 }, { "C123", 0.8 }, { "C127", 0.8 }, { "C36", 0.8 }, { "C37", 0.8 }, { "C126", 0.7 }, { "C07", 0.5 }, { "C15", 0.3 }, { "C26", 0.2 } };
    double FaceChangeOccasionsPerStage(RunState st)
    {
        if (st == null) return 0;
        var held = new HashSet<string>(Build.Sources(st).Where(x => x.abilityId != null).Select(x => x.abilityId), StringComparer.Ordinal);
        double miss = 1;
        foreach (string id in held) if (SubmissionFaceChangers.TryGetValue(id, out double p)) miss *= 1 - (id == "C07" ? p / Math.Max(1, hab.subs) : p);
        return hab.subs * (1 - miss) + (held.Contains("C115") || held.Contains("C120") || held.Contains("C121") ? 1 : 0);
    }
    static bool Projectable(string id) => ControllerRules.HasGrowthCounter(id) || FaceGrowers.Contains(id);
    static readonly HashSet<string> FaceGrowers = new HashSet<string> { "C115", "C117", "C118", "C119", "C120", "C121", "C122", "C123", "C124", "C126", "C127" };

    /// <summary>Face-growth cards change dice slowly, so a build that holds one is valued with the dice it is expected
    /// to have after `horizon` stages. Stage-end cards follow their exact rule; after-score cards are approximated
    /// from the bot's habits (N = horizon x submissions per stage, D = dice per submission):
    /// p1.1.1 values:
    ///   C120 / C121  exact: every stage each permanent die's three lowest faces +1 / three highest faces -1
    ///   C115  one gold face and one +1 pip a stage (the rule: three random faces out of gold / red / blue / +1)
    ///   C117  1.2 N faces turn gold (and gain weight), highest pips first, dice in turn
    ///   C118  when at least 60% of the submitted dice share a colour: mixed opposite pairs take that colour, 0.5 N D pairs at most
    ///   C119  2 N faces take the die's highest pip (lowest for small-pip builds), one die after another
    ///   C122  0.6 N D faces become 5 outright, the face farthest from 5 first, dice in turn
    ///   C123  0.6 N D faces: a 1 gains 1, a 4-8 loses 2 but not below 3
    ///   C124  0.8 N D steps of +2 weight on each die's most valuable face, up to the weight cap
    ///   C126  0.8 N x pool dice per submission steps of +2 on the lowest faces
    ///   C127  0.5 N copies of the best face onto the worst face of another die (a new gold face gains weight)
    /// Duplicates and mimics add sources; idempotent changes are applied only once per event. C122 / C123 use
    /// a frozen face for each event, so two or more sources can overshoot their target.</summary>
    void ProjectFaces(RunState st, double horizon)
    {
        if (!st.controllers.Any(c => FaceGrowers.Contains(c.definitionId))) return;
        var sources = Build.Sources(st);
        Func<string, int> count = id => sources.Count(x => x.abilityId == id);
        var dice = st.dice.Where(d => d.lifetime == "permanent").OrderBy(d => d.createdSerial).ToList(); if (dice.Count == 0) return;
        Func<DieInstance, FaceState[]> ordered = d => d.faces.OrderBy(f => f.faceId, StringComparer.Ordinal).ToArray();
        Func<FaceState, int> top = f => cfg.MaxPipOfFace(f.faceId);   // p1.1.7 (RULES_DELTA 2.2-a): 6 or 8, by the die
        int stages = Math.Max(0, (int)Math.Round(horizon)); double subs = horizon * hab.subs;
        bool low = st.controllers.Any(c => c.definitionId == "C10" || c.definitionId == "C17" || c.definitionId == "C66");
        int k120 = count("C120"), k121 = count("C121"), per120 = cfg.Controller("C120").parameters.facesPerDie, per121 = cfg.Controller("C121").parameters.facesPerDie;
        Action<FaceState> gild = f => { if (!f.isGold) { f.isGold = true; f.baseWeight = Math.Min(cfg.maxFaceWeight, f.baseWeight + cfg.gildedFaceWeightDelta); } };
        for (int t = 0; t < stages && k120 + k121 > 0; t++)
        {
            // Exact: every stage each source raises the three lowest faces that can still rise (lowers the three highest).
            for (int k = 0; k < k120; k++) foreach (var d in dice) foreach (var f in ordered(d).Where(x => x.permanentPip < top(x)).OrderBy(x => x.permanentPip).Take(per120).ToArray()) f.permanentPip++;
            for (int k = 0; k < k121; k++) foreach (var d in dice) foreach (var f in ordered(d).Where(x => x.permanentPip > cfg.minPipValue).OrderByDescending(x => x.permanentPip).Take(per121).ToArray()) f.permanentPip--;
        }
        Func<double, int> steps = x => (int)Math.Round(Math.Max(0, x));
        // C115: three random faces a stage out of gold / red / blue / +1; projected as one gold face and one +1 a stage.
        for (int t = 0, n = stages * count("C115"); t < n; t++)
        {
            var g = ordered(dice[t % dice.Count]).Where(x => !x.isGold).OrderByDescending(x => x.permanentPip).FirstOrDefault(); if (g != null) gild(g);
            var up = ordered(dice[t % dice.Count]).Where(x => x.permanentPip < top(x)).OrderBy(x => x.permanentPip).FirstOrDefault(); if (up != null && !low) up.permanentPip++;
        }
        // C117 gilds the up faces of the first and the last submitted die (two faces a submission, fewer once many are gold).
        for (int t = 0, n = steps(subs * 1.2) * Math.Min(1, count("C117")); t < n; t++)
        { var f = ordered(dice[t % dice.Count]).Where(x => !x.isGold).OrderByDescending(x => x.permanentPip).FirstOrDefault(); if (f != null) gild(f); }
        if (count("C118") > 0 && (hab.redShare >= 0.6 || hab.redShare <= 0.4))
        {
            string colour = hab.redShare >= 0.6 ? "red" : "blue"; int left = steps(subs * hab.dice * 0.5);
            foreach (var d in dice)
                foreach (var f in ordered(d))
                {
                    var o = d.faces.First(x => x.faceId == cfg.Opposite(f.faceId));
                    if (left > 0 && f.baseColor != o.baseColor) { f.baseColor = colour; o.baseColor = colour; left--; }
                }
        }
        // C119: two faces of the first and of the last die a submission (up to four), projected as two a submission.
        for (int left = steps(subs * 2.0) * Math.Min(1, count("C119")), di = 0; left > 0 && di < dice.Count; di++)
        {
            var faces = ordered(dice[di]); int want = low ? faces.Min(x => x.permanentPip) : faces.Max(x => x.permanentPip);
            foreach (var f in faces) if (left > 0 && f.permanentPip != want) { f.permanentPip = want; left--; }
        }
        int target = cfg.Controller("C122").parameters.pip;
        int k122 = count("C122"), k123 = count("C123");
        // C122 (p1.1.1): the up face of every submitted die becomes 5 outright; 0.6 N D faces, dice in turn.
        for (int t = 0, n = k122 == 0 ? 0 : steps(subs * hab.dice * 0.6); t < n; t++)
        { var f = ordered(dice[t % dice.Count]).Where(x => x.permanentPip != target).OrderByDescending(x => Math.Abs(x.permanentPip - target)).FirstOrDefault(); if (f != null) f.permanentPip = target; }
        // C123 (p1.1.1): an up face showing 1 gains lowPipDelta, one showing 4 or more loses 2 but not below highPipFloor.
        var q123 = cfg.Controller("C123").parameters; int[] band = q123.pips;
        for (int t = 0, n = k123 == 0 ? 0 : steps(subs * hab.dice * 0.6); t < n; t++)
        {
            var f = ordered(dice[t % dice.Count]).Where(x => x.permanentPip < band[0] || x.permanentPip > band[1]).OrderByDescending(x => x.permanentPip < band[0] ? band[0] - x.permanentPip : x.permanentPip - band[1]).FirstOrDefault(); if (f == null) continue;
            f.permanentPip = f.permanentPip < band[0] ? Math.Min(top(f), f.permanentPip + q123.lowPipDelta * k123) : Math.Max(q123.highPipFloor, f.permanentPip + q123.highPipDelta * k123);
        }
        int d124 = cfg.Controller("C124").parameters.delta, d126 = cfg.Controller("C126").parameters.delta;
        for (int t = 0, n = steps(subs * hab.dice * 0.8) * count("C124"); t < n; t++)
        { var f = ordered(dice[t % dice.Count]).Where(x => x.baseWeight < cfg.maxFaceWeight).OrderByDescending(x => (low ? 7 - x.permanentPip : x.permanentPip) + (x.isGold ? 3 : 0)).FirstOrDefault(); if (f != null) f.baseWeight = Math.Min(cfg.maxFaceWeight, f.baseWeight + d124); }
        for (int t = 0, n = steps(subs * hab.pool * 0.8) * count("C126"); t < n; t++)
        { var f = ordered(dice[t % dice.Count]).Where(x => x.permanentPip < top(x)).OrderBy(x => x.permanentPip).FirstOrDefault(); if (f != null) f.permanentPip = Math.Min(top(f), f.permanentPip + d126); }
        // C127 (p1.1.1): every hand of at least two dice copies the first die's up face onto the last die's; 0.5 N copies.
        for (int t = 0, n = steps(subs * 0.5) * Math.Min(1, count("C127")); t < n && dice.Count > 1; t++)
        {
            var all = dice.SelectMany(d => d.faces.Select(f => (d, f))).ToArray();
            var best = all.OrderByDescending(x => (low ? 7 - x.f.permanentPip : x.f.permanentPip) + (x.f.isGold ? 3 : 0)).First();
            var worst = all.Where(x => x.d != best.d).OrderBy(x => (low ? 7 - x.f.permanentPip : x.f.permanentPip) + (x.f.isGold ? 3 : 0)).First();
            worst.f.permanentPip = Math.Min(top(worst.f), best.f.permanentPip); worst.f.baseColor = best.f.baseColor; worst.f.texture = best.f.texture; if (best.f.isGold) gild(worst.f); else worst.f.isGold = false;
        }
    }

    /// <summary>What an item is worth to this bot, in gold. Items it never uses are worth nothing to it.</summary>
    double ItemValue(string id, RunState s)
    {
        switch (id)
        {
            case "I06": return 3;                                            // one more submission
            case "I09": return 3;                                            // one submission doubled
            case "I07": return 2.5;                                          // one more roll per hand for a stage
            case "I11": return 2.5;                                          // a permanent gold face
            case "I02": return s.dice.Count < cfg.maxActiveDice ? 2 : 0;    // a temporary die
            case "I12": return s.dice.Count(d => d.lifetime == "permanent") > ControllerRules.Capacity(s.controllers, cfg, trait: s.trait, setCapacityDelta: Build.SetCapacityDelta(cfg, s)) ? 2 : 0.5;
            case "I08": return bossLoss >= 0.25 ? 4 : 1;                    // lifts the coming boss modifier
            case "I10": case "I01": return 1;                               // waves: used only when they add 25%
            case "I13": return s.inventory.Any(x => x.contentId == "I13") ? 0.5 : 2;   // key ring: three unlocks (see Select)
            default: return 0;                                               // I03, I04, I05: never used by the bot
        }
    }

    /// <summary>Gold-equivalent value of cards that earn or save money instead of scoring, in log-power units:
    /// one gold is worth G = 0.04 (the bot's normal buy threshold per gold), times the stages it will still pay for
    /// (capped), times a discount for money that arrives late.
    ///   C01 1 gold per submission        C52 +3 resale per stage            C43 hand levels (flat)
    ///   C95 goldPerStage per stage       C96 extra interest: (wallet above 25) / 5, at most 5; 2.5 if the bot is comfortable enough to save
    ///   C97 3 gold x min(2, S x share of hands scoring at least half the next target)
    ///   C98 1 gold x controllers and die upgrades bought per stage
    ///   C99 1 gold per stage held on every controller it later sells: sells per stage x stages left x min(stages left, 6) / 2
    /// p1.0.0 (B = boss stages still followed by a shop, R = stages left):
    ///   C110 1.4 gold per stage (mean ItemValue of a random item)      C111 2.5 gold per shop (best of three items)
    ///   C112 2 gold per empty ordinary slot it can still fill          C113 1.5 gold per shop (a free die upgrade)
    ///   C114 0.15 per boss (the value given to one random enchant)      C115 0.004 per stage left (a random gold face now and then)
    ///   C116 4 gold per boss while there is room for another die        C133 5 gold per boss + 3 per pressure stage x acceptance rate
    ///   C140 2 gold per controller sold                                 C145 0.10 per glass die (+2 dice if C128 is held), at most 0.6
    ///   C131 half of ln(power without / with the coming boss modifier)  C130 half of ln 3 unless the estimate is already for a boss stage
    ///   C138 minus 3 gold per submission it will charge for</summary>
    double Bonus(string id, int nextIndex, RunState s)
    {
        int remaining = StagesLeft(nextIndex), shops = Math.Max(0, remaining - 1), bosses = BossesAhead(nextIndex); const double G = 0.04;
        switch (id)
        {
            case "C01": return G * Math.Min(12, remaining) * 2.2 * 0.6;   // p0.8.0: income per submission only
            case "C52": return G * Math.Min(8, remaining) * 3 * 0.5;
            case "C43": return remaining >= 6 ? 0.45 : 0;
            case "C95": return G * Math.Min(12, remaining) * cfg.Controller("C95").parameters.goldPerStage * 0.6;
            case "C96":
                {
                    double top = cfg.Controller("C96").parameters.interestPrincipalAdd / (double)cfg.interestDivisor;
                    double extra = Math.Max(0, Math.Min(top, (hab.gold - InterestCap(s)) / (double)cfg.interestDivisor));
                    if (hab.comfy) extra = Math.Max(extra, top / 2);
                    return G * Math.Min(10, remaining) * extra * 0.6;
                }
            case "C97": { var p = cfg.Controller("C97").parameters; return G * Math.Min(10, remaining) * p.goldPerTrigger * Math.Min(p.maxTriggersPerStage, hab.subs * hab.half) * 0.5; }
            case "C98": return G * Math.Min(12, remaining) * -cfg.Controller("C98").parameters.priceDelta * hab.buys * 0.6;
            case "C99": return G * hab.sells * remaining * Math.Min(remaining, 6) / 2.0 * cfg.Controller("C99").parameters.saleBonusPerStage * 0.5;
            // p1.0.0
            case "C110": return G * Math.Min(12, remaining) * 1.4 * 0.6;
            case "C111": return G * Math.Min(12, shops) * 2.5 * 0.6;
            case "C112": { int free = Math.Max(0, s.controllerSlots - s.controllers.Count(c => !c.HasEnchantment("slotless") && c.definitionId != "C112") - 1); return G * 2.0 * Math.Min(free, shops); }
            case "C113": return G * Math.Min(12, shops) * 1.5 * 0.6;
            case "C114": return 0.15 * bosses * 0.6;
            case "C115": return 0;   // p1.1.1: valued through ProjectFaces (one gold face and one +1 a stage)
            case "C116": return G * 4 * Math.Min(bosses, Math.Max(0, cfg.maxPermanentDice - s.dice.Count(d => d.lifetime == "permanent"))) * 0.6;
            case "C133": { var p = cfg.Controller("C133").parameters; return G * (p.goldPerBoss * bosses + p.goldPerPressure * hab.risk * StagesOfKind("pressure", nextIndex, HorizonEnd(nextIndex))) * 0.6; }
            case "C140": return G * hab.sells * 2 * Math.Min(10, remaining) * 0.6;
            // p1.1.1 C154: one free unlock a hand; valued like one key ring use a stage (a third of a 3-gold item).
            case "C154": return G * Math.Min(12, remaining) * 1.0 * 0.6;
            case "C131": return 0.5 * -Math.Log(Math.Max(0.05, 1 - bossLoss));
            case "C130": return evalCtx != null && evalCtx.boss ? 0 : 0.5 * Math.Log(P.mult[130]);
            case "C138": return -G * Math.Min(8, remaining) * P.p138cost * Math.Max(1, hab.subs * 0.7) * 0.6;
            default: return 0;
        }
    }
    /// <summary>Economy heuristics for the whole build. Marginal values subtract this total before and after a
    /// change, so extra copies, mimics, capped rewards and while-held switches use the same path as first copies.</summary>
    double EconomyValue(RunState s, int nextIndex)
    {
        double total = 0; int remaining = StagesLeft(nextIndex), shops = Math.Max(0, remaining - 1), bosses = BossesAhead(nextIndex);
        foreach (var group in Build.Sources(s).Where(x => x.abilityId != null).GroupBy(x => x.abilityId))
        {
            // p1.1.6: `count` is in one-star units. A diamond source of a card whose amount the session reads by star
            // counts as its amount over the one-star amount (EconomyUnits: four for the A-class economy cards), so a
            // diamond economy card is worth four one-star copies here, in one slot. The caps below are the session's.
            string id = group.Key; double count = group.Sum(EconomyUnits);
            switch (id)
            {
                // C140 is a switch; a diamond pays goldPerSale on top of every sale of a card not bought in the open shop.
                case "C140": count = 1; total += 0.04 * hab.sells * group.Sum(x => ControllerRules.Parameters(cfg, x).goldPerSale) * Math.Min(10, remaining) * 0.6; break;
                case "C154": count = ControllerRules.FreeUnlocksPerHand(cfg, group); break;   // the largest allowance, never the sum
                case "C111": case "C113": { ControllerRules.GiftOffer(cfg, group, id, out _, out int picks); count = picks; break; }
                case "C110": count = Math.Min(s.consumableSlots, count); break;
                case "C131": count = Math.Min(bosses, s.controllers.Where(c => c.alive && c.definitionId == "C131").Sum(c => ControllerRules.ScapegoatUses(cfg, c.star) - c.state.scapegoatUses)); break;
                // C130's factor differs by star; half of ln(factor) per source unless the estimate is already for a boss stage.
                case "C130": { int one130 = group.Count(x => x.star != 2), two130 = group.Count() - one130; total += one130 * Bonus(id, nextIndex, s); if (two130 > 0 && (evalCtx == null || !evalCtx.boss)) total += two130 * 0.5 * Math.Log(P.D.mult[130]); continue; }
                case "C96":
                    double top = count * cfg.Controller(id).parameters.interestPrincipalAdd / (double)cfg.interestDivisor;
                    long baseCap = cfg.maxInterestPrincipal + (long)cfg.interestPrincipalStep * s.interestCapPurchases;
                    double extra = Math.Max(0, Math.Min(top, (hab.gold - baseCap) / (double)cfg.interestDivisor));
                    if (hab.comfy) extra = Math.Max(extra, top / 2);
                    total += 0.04 * Math.Min(10, remaining) * extra * 0.6; continue;
                case "C112":
                    int free = Math.Max(0, s.controllerSlots - ControllerRules.OrdinaryUsed(s.controllers, cfg));
                    total += 0.04 * 2 * Math.Min(free, count * shops); continue;
                case "C116":
                    total += 0.04 * 4 * Math.Min(count * bosses, Math.Max(0, cfg.maxPermanentDice - s.dice.Count(d => d.lifetime == "permanent"))) * 0.6; continue;
            }
            total += count * Bonus(id, nextIndex, s);
        }
        return total;
    }
    /// <summary>Principal that still earns interest: base cap, +25 per C96 source, +10 per O10 bought.</summary>
    long InterestCap(RunState s) => cfg.maxInterestPrincipal + ControllerRules.SessionSum(cfg, Build.Sources(s), "C96") + (long)cfg.interestPrincipalStep * s.interestCapPurchases;
    /// <summary>p1.1.6: what one source of an economy card counts for in EconomyValue, in one-star copies: 1 for a one-star
    /// source; for a diamond source the amount the session reads at star 2 over the one-star amount (C01 gold per
    /// submission, C43 levels, and the cards of ControllerRules.SessionAmount: C05, C52, C95, C96, C97, C98, C99, C110,
    /// C112, C114, C116, C133, C136). Every other card counts 1 (its diamond differs in ways the heuristic does not see).</summary>
    double EconomyUnits(AbilitySource x)
    {
        if (x.star != 2) return 1;
        var one = cfg.Controller(x.abilityId).parameters; var two = cfg.Controller(x.abilityId).ParametersFor(2);
        switch (x.abilityId)
        {
            case "C01": return one.goldPerValidSubmission > 0 ? two.goldPerValidSubmission / (double)one.goldPerValidSubmission : 1;
            case "C43": return one.levelAddPerSource > 0 ? two.levelAddPerSource / (double)one.levelAddPerSource : 1;
            case "C05": case "C52": case "C95": case "C96": case "C97": case "C98": case "C99": case "C110": case "C112": case "C114": case "C116": case "C133": case "C136":
                {
                    double a1 = ControllerRules.SessionAmount(cfg, new AbilitySource { abilityId = x.abilityId, star = 1 }), a2 = ControllerRules.SessionAmount(cfg, x);
                    return a1 != 0 ? a2 / a1 : 1;
                }
            default: return 1;
        }
    }

    /// <summary>Power with each mimic (C41) placed by coordinate search. mode 0 = every position (the owned build,
    /// a mimic on offer); mode 1 = current order; mode 2 = current order or left of the newest card. Every mimic
    /// is identified by instance ID, including adjacent chains and copies of the same target definition.</summary>
    Pw BestMimicPower(RunState st, int mode = 0)
    {
        BestMimicBuild(st, mode, out var best); return best;
    }
    RunState BestMimicBuild(RunState st, int mode, out Pw best)
    {
        best = PowerOfState(st);
        var ids = st.controllers.Where(c => c.definitionId == "C41").Select(c => c.instanceId).ToArray();
        if (mode == 1 || ids.Length == 0 || st.controllers.Count < 2) return st;
        var current = st; string newest = st.controllers.Last().instanceId;
        for (int pass = 0; pass < (ids.Length > 1 ? 2 : 1); pass++)
        {
            bool changed = false;
            foreach (string id in ids)
            {
                var others = current.controllers.Where(c => c.instanceId != id).Select(c => c.instanceId).ToList();
                var positions = mode == 2 ? new[] { others.IndexOf(newest) } : Enumerable.Range(0, others.Count + 1);
                RunState better = current;
                foreach (int at in positions)
                {
                    if (at < 0) continue;
                    var order = others.ToList(); order.Insert(at, id);
                    if (order.SequenceEqual(current.controllers.Select(c => c.instanceId))) continue;
                    var copy = current.Clone(); copy.controllers = order.Select(cid => copy.controllers.First(c => c.instanceId == cid)).ToList();
                    var p = PowerOfState(copy);
                    if (p.V > best.V * (1 + 1e-12)) { best = p; better = copy; }
                }
                if (better != current) { current = better; changed = true; }
            }
            if (!changed) break;
        }
        return current;
    }
    void OptimizeMimic()
    {
        var s = session.State;
        if (!s.controllers.Any(c => c.definitionId == "C41") || s.controllers.Count < 2) return;
        var best = BestMimicBuild(s, 0, out _); var order = best.controllers.Select(c => c.instanceId).ToArray();
        if (!order.SequenceEqual(s.controllers.Select(c => c.instanceId))) Act(CommandKind.ReorderControllers, c => c.controllerIds = order);
    }
    /// <summary>p1.0-p1.1.2: C100 destroyed its right neighbour at stage start, so the bot kept it rightmost. p1.1.3
    /// (RULES_DELTA 6.2): the altar destroys nothing; the order no longer matters and this does nothing.</summary>
    void KeepAltarRight()
    {
        if (ControllerRules.AltarPlan(session.State.controllers).Length == 0) return;
        var s = session.State; if (s.phase != "Shop" && s.phase != "StagePreview") return;
        if (!s.controllers.Any(c => c.definitionId == "C100")) return;
        var order = s.controllers.Where(c => c.definitionId != "C100").Concat(s.controllers.Where(c => c.definitionId == "C100")).Select(c => c.instanceId).ToArray();
        if (!order.SequenceEqual(s.controllers.Select(c => c.instanceId))) Act(CommandKind.ReorderControllers, c => c.controllerIds = order);
    }

    /// <summary>p1.2.0 (RULES_DELTA 3.6): puts each real C46 directly left of the card that gains most by submissions
    /// (GrowthWorth of the projected gain). With a C41 in the row the new order must not cost the build more than 2%.</summary>
    void KeepDoublerLeft()
    {
        var s = session.State; if (s.phase != "Shop" && s.phase != "StagePreview") return;
        var doublers = s.controllers.Where(c => c.definitionId == "C46").ToArray(); if (doublers.Length == 0) return;
        int next = s.phase == "Shop" ? s.stage.stageIndex + 1 : s.stage.stageIndex; double horizon = Math.Min(StagesLeft(next), GrowthHorizon); projecting = s;
        var targets = s.controllers.Where(c => c.alive && GrowsBySubmission(c.definitionId))
            .Select(c => new { c, worth = GrowthWorth(c.definitionId, ProjectedGrowth(c.definitionId, c.state.growth, next, horizon) - c.state.growth) }).Where(x => x.worth > 0).OrderByDescending(x => x.worth).Take(doublers.Length).ToArray();
        if (targets.Length == 0) return;
        var row = s.controllers.Where(c => c.definitionId != "C46").ToList();
        for (int i = 0; i < doublers.Length; i++) row.Insert(i < targets.Length ? row.IndexOf(targets[i].c) : 0, doublers[i]);
        var order = row.Select(c => c.instanceId).ToArray(); if (order.SequenceEqual(s.controllers.Select(c => c.instanceId))) return;
        if (s.controllers.Any(c => c.definitionId == "C41"))
        {
            var copy = s.Clone(); copy.controllers = order.Select(id => copy.controllers.First(c => c.instanceId == id)).ToList();
            if (PowerOfState(copy).V < PowerOfState(s).V * 0.98) return;
        }
        Act(CommandKind.ReorderControllers, c => c.controllerIds = order);
    }

    /// <summary>The order that loses least to a DisableLeftmost modifier: the controllers whose single loss costs least go
    /// left (their relative order kept), accepted only if the estimate under the modifier really improves. Null = keep.</summary>
    string[] BestOrderAgainst(RunState s, string modifierId)
    {
        var def = cfg.bossModifiers.FirstOrDefault(m => m.id == modifierId);
        if (def == null || !def.effects.Contains("DisableLeftmost") || s.controllers.Count <= def.amount || s.controllers.Any(c => c.definitionId == "C131" || c.definitionId == "C100")) return null;
        var ctx = new StageCtx { modifierId = modifierId, boss = true, disabled = null };   // null: resolved per build by Effective
        double current = PowerOfState(s, ctx).V;
        var left = s.controllers.Select(c => new { c.instanceId, v = PowerOfState(s, new StageCtx { modifierId = modifierId, boss = true, disabled = new[] { c.instanceId } }).V })
            .OrderByDescending(x => x.v).Take(def.amount).Select(x => x.instanceId).ToList();
        var order = s.controllers.Where(c => left.Contains(c.instanceId)).Concat(s.controllers.Where(c => !left.Contains(c.instanceId))).Select(c => c.instanceId).ToArray();
        if (order.SequenceEqual(s.controllers.Select(c => c.instanceId))) return null;
        var copy = s.Clone(); copy.controllers = order.Select(id => copy.controllers.First(c => c.instanceId == id)).ToList();
        return PowerOfState(copy, ctx).V > current * 1.001 ? order : null;
    }
    void PrepareForBoss()
    {
        var s = session.State; if (s.phase != "Shop" && s.phase != "StagePreview") return;
        int index = s.phase == "Shop" ? s.stage.stageIndex + 1 : s.stage.stageIndex;
        // p1.1.6 W5C: past stage 24 only in endless mode (its bosses are prepared for as well).
        if ((s.endless ? index > StageTable.MaxEndlessIndex(cfg) : !StageTable.IsMain(cfg, index)) || !StageTable.At(cfg, index).IsBoss) return;
        string mod = session.CycleView().Where(v => v.stageKind == "boss").Select(v => v.modifierId).FirstOrDefault(); if (string.IsNullOrEmpty(mod)) return;
        string tag = powerTag; powerTag = "boss-order"; var order = BestOrderAgainst(s, mod); powerTag = tag;
        if (order != null) Act(CommandKind.ReorderControllers, c => c.controllerIds = order);
    }
    /// <summary>--lab: the same build under every modifier this cycle could have drawn.</summary>
    void RecordLab(RunState s, int stageIndex)
    {
        // p1.1.2 (RULES_DELTA 2): every modifier whose window contains this cycle (the final pool in the last cycle).
        // No modifier disables by position any more, so there is no reordered variant (labOrdered stays empty).
        // p1.1.6 W5C: through StageTable; an endless boss could draw any modifier of the endless pool (RULES_DELTA 10.3-a).
        var slot = StageTable.At(cfg, stageIndex); int cycle = slot.cycle; bool final = slot.mainFinal; string tag = powerTag; powerTag = "lab";
        cur.lab = new Dictionary<string, double>(); cur.labOrdered = new Dictionary<string, double>();
        var pool = slot.IsEndless ? StageTable.EndlessModifierPool(cfg) : cfg.bossModifiers.Where(m => final ? m.IsFinal : !m.IsFinal && m.minCycle <= cycle && cycle <= m.maxCycle);
        foreach (var m in pool) cur.lab[m.id] = BossLoss(s, m.id, true);
        powerTag = tag;
    }

    /// <summary>Share of the build's power that the boss modifier of the coming boss stage takes away (0..1), from
    /// two estimates of the same build with the same simulated dice: 1 - V(with) / V(without), a TargetPercent
    /// modifier counted as power divided by the same factor. Purely economic modifiers come out as 0.</summary>
    /// <para><paramref name="exact"/> also takes away the controllers the modifier disables (by position or rarity).
    /// The published bot (p1.0.0 evidence) valued the modifier without them: a StageCtx starts with an empty disabled
    /// list, so <see cref="Effective"/> never resolved it. That stays as it was so the published runs reproduce;
    /// the modifier lab always measures exactly and the prepared bot (--prepared) decides on the exact figure.</para>
    double BossLoss(RunState s, string modifierId, bool exact = false)
    {
        if (string.IsNullOrEmpty(modifierId)) return 0;
        double without = PowerOfState(s, new StageCtx { boss = true, disabled = Array.Empty<string>() }).V;
        double with = PowerOfState(s, new StageCtx { modifierId = modifierId, boss = true, disabled = exact ? ControllerRules.DisabledBy(s.controllers, cfg, modifierId) : Array.Empty<string>() }).V * 100.0 / P.Fx(modifierId).targetPercent;
        return Math.Max(0, 1 - with / Math.Max(1e-9, without));
    }
    /// <summary>BossLoss for the build and boss of the current shop iteration, computed only when something asks for it
    /// (a scapegoat, a charm or a bribe on offer).</summary>
    RunState lossState; string lossModifier; double? lossValue;
    double bossLoss { get { if (lossValue == null) { string tag = powerTag; powerTag = "boss-loss"; lossValue = BossLoss(lossState, lossModifier, Prepared); powerTag = tag; } return lossValue.Value; } }

    void Shop()
    {
        powerCache.Clear(); statsCache.Clear(); paidThisShop.Clear();
        long goldIn = session.State.gold; int refreshes = 0; bool evaluated = false, countered = false; var cands = new List<Cand>();
        double basePow = 0, ratio = 0, theta = 0; long reserve = 0; bool danger = false; int nextIndex = session.State.stage.stageIndex + 1;
        // p1.1.6 W5C: the next stage through StageTable (the shop that comes with entering endless mode is followed by endless stage 1).
        var nextDef = StageTable.At(cfg, nextIndex); bool nextBoss = nextDef.IsBoss;
        double target = D(StageTable.NormalTarget(cfg, session.State.difficultyId, nextIndex)), halfScore = target / Math.Max(1, cfg.Controller("C97").parameters.targetDivisor);
        shopHalfScore = halfScore;
        var seenOffers = new HashSet<string>(); var doneGroups = new HashSet<string>();
        {
            var s0 = session.State; var loot = s0.shop.groups.FirstOrDefault(g => g.groupId == "LOOT");
            if (loot != null) { cur.lootKind = loot.kind; cur.lootPicksAvailable = loot.picks; cur.lootOffered.AddRange(s0.shop.offers.Where(o => o.groupId == "LOOT").Select(OfferLabel)); }
            // BX-10: the first shelf as the bot found it (before loot, purchases or a refresh).
            cur.shelfGold = s0.gold; cur.shopCycle = session.ShopCycleIn(s0);
            foreach (var o in s0.shop.offers.Where(o => o.category == "controller" && string.IsNullOrEmpty(o.groupId) && !o.sold))
            {
                long price = session.GetOfferPrice(o);
                cur.shelf.Add(new ShelfSnap { id = o.contentId, enchant = string.IsNullOrEmpty(o.controller?.enchantmentId) ? "none" : o.controller.enchantmentId, price = price, affordable = s0.gold >= price, unique = ControllerRules.IsUniqueController(o.contentId, cfg) });
            }
        }
        for (int iter = 0; iter < 60; iter++)
        {
            var s = session.State; powerTag = "shop-base";
            foreach (var o in s.shop.offers.Where(o => o.category == "controller" && string.IsNullOrEmpty(o.groupId))) if (seenOffers.Add(o.offerId)) cur.offered.Add(o.contentId);
            // The stage the purchases are for. The cycle panel shows the boss of the cycle that contains the next stage.
            string bossMod = session.CycleView().Where(v => v.stageKind == "boss").Select(v => v.modifierId).FirstOrDefault();
            var normalCtx = new StageCtx { boss = nextBoss, disabled = Array.Empty<string>() }; var bossCtx = new StageCtx { modifierId = bossMod, boss = true, disabled = Prepared ? null : Array.Empty<string>() };
            evalCtx = normalCtx;
            var stats = new HandStats();
            PowerOfState(s, null, stats, halfScore); var bp = BestMimicPower(s);
            ratio = bp.safe / target;
            lossState = s; lossModifier = bossMod; lossValue = null;
            if (nextBoss) ratio = PowerOfState(s, bossCtx).safe / (target * P.Fx(bossMod).targetPercent / 100.0);
            danger = ratio < 1.1; bool comfy = ratio > 2.5;
            theta = danger ? 0.012 : comfy ? 0.09 : 0.04;
            // When the boss is next and the build looks too weak for it, purchases are valued under its modifier.
            if (nextBoss && danger && !string.IsNullOrEmpty(bossMod)) { evalCtx = bossCtx; bp = BestMimicPower(s); }
            // C96 and O10 raise the interest principal cap, so gold is worth keeping up to the higher cap.
            long cap = InterestCap(s);
            reserve = opt.weak || danger ? 0 : comfy ? cap : (long)(cap * (ratio - 1.1) / 1.4);
            // p1.1.2 B12 (its counter hint: keep gold for the boss): before a toll boss keep enough for every extra roll
            // of the stage at the base budgets. p1.1.6 W5B: the base rolls are the starting set's (elite 4, RULES_DELTA 9.2).
            if (nextBoss && !opt.weak && P.Fx(bossMod).toll > 0) reserve = Math.Max(reserve, (long)P.Fx(bossMod).toll * (cfg.totalRollsPerHand + Build.SetRollsDelta(cfg, s) - 1) * cfg.submissionsPerStage);
            Observe(s, stats, danger, comfy);
            // Gains compare builds at their projected growth; the danger test above uses the build as it is today.
            basePow = bp.V;
            if (TraitGrows(s) || s.controllers.Any(c => Projectable(c.definitionId))) { var proj = s.Clone(); Project(proj, nextIndex); basePow = BestMimicPower(proj).V; }
            // Free things first: boss loot and controller gifts change what is worth buying.
            powerTag = "gifts";
            if (TakeGift(s, basePow, stats, nextIndex, danger, doneGroups)) { evaluated = false; continue; }
            if (session.IsLootPending) throw new InvalidOperationException("Boss loot remains unresolved after the loot decision.");
            powerTag = "offers";
            // Boss countermeasures, once per shop: I08 when the boss is next, otherwise a bribe (O09).
            if (!countered && CounterBoss(s, nextBoss, ratio)) { countered = true; evaluated = false; continue; }
            long spendable = s.gold - reserve;
            if (!evaluated) { cands = Evaluate(s, basePow, stats, nextIndex, null, null, spendable); evaluated = true; }
            Cand pick = null;
            foreach (var c in cands.Where(c => !c.stale && c.gain >= Floor(c)).OrderByDescending(c => c.gain / Math.Max(1, c.price)))
            {
                if (s.gold < c.price) continue;
                // Gold above the interest cap earns nothing, so any real improvement is worth buying with it.
                bool surplus = !opt.weak && s.gold - c.price >= cap;
                if (!surplus && (c.gain / Math.Max(1, c.price) < theta || s.gold - c.price < reserve)) continue;
                pick = c; break;
            }
            if (pick == null)
            {
                // Refresh when desperate, or when sitting on gold that no longer earns interest.
                bool rich = !opt.weak && s.gold - session.GetRefreshPrice() >= cap + 5;
                // p1.1.2 W5b: an archetype still short of core cards looks for one when the shelf has none.
                bool hunting = persona != null && CoreHeld(s) < 4 && s.gold >= session.GetRefreshPrice() + 3
                    && !s.shop.offers.Any(o => o.category == "controller" && !o.sold && string.IsNullOrEmpty(o.groupId) && persona.core.Contains(o.contentId));
                if (refreshes < 2 && ((danger && s.gold >= session.GetRefreshPrice() + 4) || rich || hunting))
                {
                    Act(CommandKind.RefreshControllers); refreshes++; cur.bought.Add("refresh"); evaluated = false; continue;
                }
                break;
            }
            // Re-check the pick against the current state: earlier purchases may have changed its value or its slot.
            var fresh = Evaluate(s, basePow, stats, nextIndex, pick.key, null, spendable).FirstOrDefault();
            pick.stale = true;
            if (fresh == null || fresh.gain < Floor(fresh) || s.gold < fresh.price) continue;
            if (!(!opt.weak && s.gold - fresh.price >= cap) && (fresh.gain / Math.Max(1, fresh.price) < theta || s.gold - fresh.price < reserve)) continue;
            fresh.buy(); cur.bought.Add(fresh.label);
            if (fresh.reevaluate) evaluated = false;   // a new slot changes what every controller offer costs
            if (fresh.label.StartsWith("C")) OptimizeMimic();
        }
        // Emergency consumables when the next target still looks out of reach (not when the next boss forbids items).
        {
            var s = session.State; string bossMod = session.CycleView().Where(v => v.stageKind == "boss").Select(v => v.modifierId).FirstOrDefault();
            evalCtx = new StageCtx { boss = nextBoss, disabled = Array.Empty<string>() };
            ratio = nextBoss ? PowerOfState(s, new StageCtx { modifierId = bossMod, boss = true }).safe / (target * P.Fx(bossMod).targetPercent / 100.0) : BestMimicPower(s).safe / target;
            bool barred = nextBoss && P.Fx(bossMod).noItems && !s.controllers.Any(c => c.definitionId == "C131");
            if (ratio < 1.0 && !barred)
                foreach (string id in new[] { "I06", "I09", "I07", "I02", "I12", "I13" })
                {
                    var now = session.State; var offer = now.shop.offers.FirstOrDefault(o => o.category == "consumable" && !o.sold && string.IsNullOrEmpty(o.groupId) && o.contentId == id);
                    if (offer == null || now.gold < session.GetOfferPrice(offer) || session.PurchaseError(offer.offerId) != null) continue;
                    if (id == "I12" && ItemValue("I12", now) < 2) continue;
                    if (id == "I13" && now.inventory.Any(x => x.contentId == "I13")) continue;   // p1.1.1: one key ring is enough
                    Act(CommandKind.Buy, c => c.offerId = offer.offerId); cur.bought.Add(id);
                }
        }
        // p1.1.1 key ring (I13): bought with gold that earns no interest any more, one at a time, never against a NoItems boss.
        {
            var now = session.State; string bossMod = session.CycleView().Where(v => v.stageKind == "boss").Select(v => v.modifierId).FirstOrDefault();
            var ring = now.shop.offers.FirstOrDefault(o => o.category == "consumable" && !o.sold && string.IsNullOrEmpty(o.groupId) && o.contentId == "I13");
            bool barred = nextBoss && !string.IsNullOrEmpty(bossMod) && P.Fx(bossMod).noItems;
            if (ring != null && !barred && !opt.weak && !now.inventory.Any(x => x.contentId == "I13") && now.inventory.Count < now.consumableSlots
                && now.gold - session.GetOfferPrice(ring) >= InterestCap(now) && session.PurchaseError(ring.offerId) == null)
            { Act(CommandKind.Buy, c => c.offerId = ring.offerId); cur.bought.Add("I13"); }
        }
        powerTag = "mimic"; OptimizeMimic(); KeepAltarRight(); KeepDoublerLeft(); if (Prepared) PrepareForBoss(); powerTag = "preview";
        var end = session.State; cur.goldAfterShop = end.gold; cur.spent = goldIn - end.gold;
    }

    static string OfferLabel(ShopOffer o)
    {
        switch (o.category)
        {
            case "controller": return o.contentId + (o.controller == null || o.controller.enchantmentId == "none" ? "" : ":" + o.controller.enchantmentId);
            case "hand_upgrade": return "up:" + o.contentId;
            case "new_die": return "die";
            case "gold": return "GOLD";
            default: return o.contentId;
        }
    }

    /// <summary>Takes one free offer, if any is worth taking; returns true when the state changed.
    /// Every offer of a gift group is valued exactly like a shop offer (power gain at projected growth, plus the
    /// economy bonus); items by ItemValue x 0.04. Boss loot: the picks with the highest gains are compared with the
    /// gold option, worth lootGoldValue x 0.04 (x 0.012 when the next stage looks dangerous, where gold matters less
    /// than power); the gold is taken when it is worth more than everything else together, or when nothing helps.
    /// Controller gifts (C111 / C113) have no gold option: the best offer with a positive value is taken.</summary>
    bool TakeGift(RunState s, double basePow, HandStats stats, int nextIndex, bool danger, HashSet<string> done)
    {
        // Only LOOT is legal until its first pick or cash-out. Afterwards its remaining picks are still offered.
        foreach (var group in s.shop.groups.OrderBy(g => g.groupId == "LOOT" ? 0 : 1))
        {
            if (group.closed || group.picked >= group.picks || done.Contains(group.groupId)) continue;
            bool isLoot = group.groupId == "LOOT";
            if (session.IsLootPending && !isLoot) continue;
            var options = Evaluate(s, basePow, stats, nextIndex, null, group.groupId).Where(c => c.gain > 0.005).OrderByDescending(c => c.gain).ToList();
            var gold = s.shop.offers.FirstOrDefault(o => o.groupId == group.groupId && o.category == "gold" && !o.sold);
            double goldGain = gold != null && group.picked == 0 ? gold.basePrice * (danger ? 0.012 : 0.04) : -1;
            double best = options.Take(group.picks - group.picked).Sum(c => c.gain);
            if (goldGain >= 0 && (options.Count == 0 || best < goldGain))
            {
                if (Try(CommandKind.Buy, c => c.offerId = gold.offerId, "loot gold")) { cur.lootTaken.Add("GOLD"); return true; }
                done.Add(group.groupId); continue;
            }
            if (options.Count == 0) { done.Add(group.groupId); continue; }
            var take = options[0];
            try { take.buy(); }
            catch (Exception e) { if (log.rejected++ == 0) log.firstRejection = $"stage {s.stage.stageIndex + 1} gift {take.label}: {e.Message}"; done.Add(group.groupId); continue; }
            (isLoot ? cur.lootTaken : cur.gifts).Add(take.label);
            if (take.label.StartsWith("C") || take.label.StartsWith("D:")) OptimizeMimic();
            return true;
        }
        return false;
    }

    /// <summary>Against a boss modifier that hurts this build.
    ///   I08 (shelf): bought when the boss is the next stage, the modifier costs at least 25% and safe power under it is below 1.5x target.
    ///   O09 (bribe): bought when the modifier costs at least 30% and the boss is next and below 1.5x target, or when it costs at least 50%.
    /// Both need the gold; neither respects the interest reserve.</summary>
    bool CounterBoss(RunState s, bool nextBoss, double ratio)
    {
        if (s.controllers.Any(c => c.definitionId == "C131") || s.inventory.Any(x => x.contentId == "I08")) return false;
        var charm = !nextBoss || ratio >= 1.5 ? null : s.shop.offers.FirstOrDefault(o => o.category == "consumable" && !o.sold && string.IsNullOrEmpty(o.groupId) && o.contentId == "I08");
        if (charm != null && (s.gold < session.GetOfferPrice(charm) || session.PurchaseError(charm.offerId) != null)) charm = null;
        var bribe = s.shop.offers.FirstOrDefault(o => o.category == "service" && !o.sold && o.contentId == "O09");
        if (bribe != null && (s.gold < session.GetOfferPrice(bribe) || session.PurchaseError(bribe.offerId) != null)) bribe = null;
        if (charm == null && bribe == null) return false;
        double loss = bossLoss;
        if (charm != null && loss >= 0.25) { Act(CommandKind.Buy, c => c.offerId = charm.offerId); cur.bought.Add("I08"); return true; }
        if (bribe != null && ((loss >= 0.30 && nextBoss && ratio < 1.5) || loss >= 0.50)) { Act(CommandKind.Buy, c => c.offerId = bribe.offerId); cur.bought.Add("O09"); return true; }
        return false;
    }

    /// <summary>Faces a die upgrade is tried on. Trying every face of every die costs too many estimates, so each
    /// upgrade has a short list (the measured power gain then picks among them):
    ///   U03 / U04 / U06  every legal face of the oldest die that has one (as before)
    ///   U08 +1 pip       on the oldest die with a legal face: its lowest face and its highest face below its kind's cap (6 or 8)
    ///   U09 -1 pip       on the oldest die with a legal face: its highest face and its lowest face above 1
    ///   U10 weight +1    on the oldest die with a legal face: its most valuable face (pip x gold) and a face of its most common pip
    ///   U11 mirror       on the oldest die with a legal face: the highest and the lowest face whose opposite differs</summary>
    IEnumerable<(DieInstance die, FaceState face)> UpgradeTargets(RunState s, string u)
    {
        var dice = s.dice.Where(d => d.lifetime == "permanent").OrderBy(d => d.createdSerial).ToArray();
        Func<DieInstance, FaceState[]> legal = d => d.faces.OrderBy(f => f.faceId, StringComparer.Ordinal).Where(f => session.IsUpgradeTargetLegal(u, d.dieId, f.faceId)).ToArray();
        if (u == "U03" || u == "U04" || u == "U06")
        {
            var die = dice.FirstOrDefault(d => legal(d).Length > 0); if (die == null) yield break;
            foreach (var f in legal(die)) yield return (die, f);
            yield break;
        }
        foreach (var die in dice.Where(d => legal(d).Length > 0).Take(1))
        {
            var faces = legal(die); FaceState a, b;
            switch (u)
            {
                case "U08": a = faces.OrderBy(f => f.permanentPip).First(); b = faces.OrderByDescending(f => f.permanentPip).First(); break;
                case "U09": a = faces.OrderByDescending(f => f.permanentPip).First(); b = faces.OrderBy(f => f.permanentPip).First(); break;
                case "U10": { int common = die.faces.GroupBy(f => f.permanentPip).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).First().Key; a = faces.OrderByDescending(f => f.permanentPip * (f.isGold ? 2 : 1)).First(); b = faces.FirstOrDefault(f => f.permanentPip == common) ?? a; break; }
                case "U11": a = faces.OrderByDescending(f => f.permanentPip).First(); b = faces.OrderBy(f => f.permanentPip).First(); break;
                default: yield break;
            }
            yield return (die, a); if (b != a) yield return (die, b);
        }
    }
    void ApplyUpgrade(RunState st, string u, string dieId, string faceId)
    {
        var die = st.dice.First(d => d.dieId == dieId); var f = die.faces.First(x => x.faceId == faceId);
        switch (u)
        {
            case "U03": f.baseColor = "red"; break; case "U04": f.baseColor = "blue"; break;
            // p1.1.1 section 7.2: a face that turns gold gains weight (up to the cap).
            case "U06": if (!f.isGold) { f.isGold = true; f.baseWeight = Math.Min(cfg.maxFaceWeight, f.baseWeight + cfg.gildedFaceWeightDelta); } break;
            case "U08": f.permanentPip = Math.Min(cfg.MaxPip(die), f.permanentPip + 1); break; case "U09": f.permanentPip = Math.Max(cfg.minPipValue, f.permanentPip - 1); break;
            case "U10": f.baseWeight = Math.Min(cfg.maxFaceWeight, f.baseWeight + 1); break;
            case "U11": { var o = die.faces.First(x => x.faceId == cfg.Opposite(faceId)); o.permanentPip = f.permanentPip; o.baseColor = f.baseColor; break; }
        }
    }

    /// <summary>p1.1.1: where a die upgrade goes and what it is worth (shelf offers, gifts and the self-selected ones
    /// share this). dieId = null: no use for it. A per-face upgrade takes one or two faces of one die (section 7.1).
    ///   U06 gold   computed, not sampled: the die whose chance of showing a gold face rises most (its two highest
    ///              non-gold faces; lowest for small-pip builds), gain = ln(1 + q x dP x goldAdd / (100 + A)) plus
    ///              q x dP x ln(step) per C89 source, with q = share of the dice that are submitted, dP = the rise of
    ///              that chance including the +1 weight of a gilded face, A = the mean additive total of the bot's hands.
    ///   U05 glass  the oldest plain permanent die; the measured gain while it lives and the measured loss once it has
    ///              broken are weighted by the share of the horizon it survives (15% per submission).
    ///   others     each face of the short list (UpgradeTargets) alone, then the best two together; measured.
    ///   U01 / U02 / U07 are never used.</summary>
    (string dieId, string[] faces, double gain, bool exact) PlanUpgrade(RunState s, string u, HandStats stats, Func<RunState, double> gain, int nextIndex)
    {
        if (u == "U01" || u == "U02" || u == "U07") return (null, null, 0, false);
        var permanent = s.dice.Where(d => d.lifetime == "permanent").OrderBy(d => d.createdSerial).ToArray();
        if (u == "U05")
        {
            var die = permanent.FirstOrDefault(d => !d.isGlass && session.IsUpgradeTargetLegal(u, d.dieId, null)); if (die == null || permanent.Length < 2) return (null, null, 0, false);
            var glass = s.Clone(); glass.dice.First(d => d.dieId == die.dieId).isGlass = true;
            var gone = s.Clone(); gone.dice.RemoveAll(d => d.dieId == die.dieId);
            double horizon = Math.Min(StagesLeft(nextIndex), hab.danger ? 2 : GrowthHorizon), n = Math.Max(1, horizon * hab.subs * Math.Min(1, hab.dice / Math.Max(1, s.dice.Count)));
            double keep = 1 - P.glassBreak, alive = (1 - Math.Pow(keep, n)) / (P.glassBreak * n);
            return (die.dieId, Array.Empty<string>(), alive * gain(glass) + (1 - alive) * gain(gone), false);
        }
        int maxFaces = Math.Max(1, session.MaxSelectableFaces(u));
        if (u == "U06")
        {
            bool low = s.controllers.Any(c => c.definitionId == "C10" || c.definitionId == "C17" || c.definitionId == "C66");
            double bestRise = 0; string bd = null; string[] bf = null;
            foreach (var die in permanent)
            {
                var legal = session.LegalUpgradeFaces(u, die.dieId); if (legal.Length == 0) continue;
                var pick = die.faces.Where(f => legal.Contains(f.faceId)).OrderByDescending(f => low ? -f.permanentPip : f.permanentPip).Take(maxFaces).ToArray();
                double total = die.faces.Sum(f => (double)f.baseWeight), golden = die.faces.Where(f => f.isGold).Sum(f => (double)f.baseWeight), before = golden / total;
                foreach (var f in pick) { int w = Math.Min(cfg.maxFaceWeight, f.baseWeight + cfg.gildedFaceWeightDelta); total += w - f.baseWeight; golden += w; }
                double rise = golden / total - before;
                if (rise > bestRise) { bestRise = rise; bd = die.dieId; bf = pick.Select(f => f.faceId).OrderBy(x => x, StringComparer.Ordinal).ToArray(); }
            }
            if (bd == null) return (null, null, 0, false);
            double q = Math.Min(1, hab.dice / Math.Max(1, s.dice.Count)), k89 = Build.Sources(s).Count(x => x.abilityId == "C89");
            double g = Math.Log(1 + q * bestRise * P.goldAdd / (100 + stats.MeanAdditive)) + k89 * q * bestRise * Math.Log(P.p89step);
            return (bd, bf, g, true);
        }
        double bestG = double.NegativeInfinity; string dieId = null; var singles = new List<(string face, double g)>();
        foreach (var (die, f) in UpgradeTargets(s, u))
        {
            var st = s.Clone(); ApplyUpgrade(st, u, die.dieId, f.faceId);
            double g = gain(st); singles.Add((f.faceId, g)); dieId = die.dieId; if (g > bestG) bestG = g;
        }
        if (dieId == null) return (null, null, 0, false);
        var ranked = singles.OrderByDescending(x => x.g).ToArray(); string[] faces = { ranked[0].face };
        if (maxFaces >= 2 && ranked.Length >= 2)
        {
            var both = new[] { ranked[0].face, ranked[1].face }.OrderBy(x => x, StringComparer.Ordinal).ToArray();
            var st = s.Clone(); foreach (string f in both) ApplyUpgrade(st, u, dieId, f);
            double g = gain(st); if (g > bestG) { bestG = g; faces = both; }
        }
        return (dieId, faces, bestG, false);
    }
    /// <summary>BX-14: die upgrade transactions of the shop after the current stage, by how they were paid for.</summary>
    void NoteUpgrade(string u, int faces, long price, string via)
    {
        cur.upgrades.Add(new UpgradeLog { id = u, via = via, faces = faces, price = price });
    }

    /// <summary>Values the offers of the shelf (group == null) or of one gift group. Gift offers cost nothing; a
    /// controller gift that needs a slot is valued with the same sell-then-buy logic as a purchase.</summary>
    /// <summary>p1.1.3 (RULES_DELTA 4): the permanent die whose removal costs the build least, for buying a new die by
    /// replacement when the permanent dice are full. Cached per state of the dice (one evaluation per die).</summary>
    string WeakestDie(RunState s, Func<RunState, double> gain)
    {
        string key = s.actionSequence + "/" + string.Join(",", s.dice.Select(d => d.dieId + ":" + d.dataRevision));
        if (weakestDieKey == key) return weakestDie;
        string best = null; double bestGain = double.NegativeInfinity;
        foreach (var die in s.dice.Where(d => d.lifetime == "permanent"))
        {
            var st = s.Clone(); st.dice.RemoveAll(x => x.dieId == die.dieId); double g = gain(st);
            if (g > bestGain) { bestGain = g; best = die.dieId; }
        }
        weakestDieKey = key; weakestDie = best; return best;
    }
    string weakestDieKey, weakestDie;

    List<Cand> Evaluate(RunState s, double basePow, HandStats stats, int nextIndex, string onlyKey = null, string group = null, long spendable = long.MaxValue)
    {
        var list = new List<Cand>();
        // Offers the purchase rule could not accept whatever they turn out to be worth (they would leave less gold
        // than the reserve) are not valued at all. A real sale may finance a purchase when a slot must be freed;
        // buying a same-name copy itself never replaces a card or grants a trade-in credit.
        long maxSale = s.controllers.Count == 0 ? 0 : s.controllers.Max(c => SaleEstimate(c.instanceId));
        double baseEconomy = EconomyValue(s, nextIndex);
        Func<RunState, double> economyGain = st => EconomyValue(st, nextIndex) - baseEconomy;
        Func<RunState, int, double> gainOf = (st, mode) => { Project(st, nextIndex); return Math.Log(Math.Max(1e-9, BestMimicPower(st, mode).V) / Math.Max(1e-9, basePow)); };
        Func<RunState, double> gain = st => gainOf(st, 1);
        // p1.1.1 section 6: the leftmost cultivation card without a slotless enchant takes no ordinary slot, so whether
        // a card fits is asked of the build as it would stand (a new card goes to the right end).
        int ordinary = ControllerRules.OrdinaryUsed(s.controllers, cfg);
        Func<RunState, bool> fits = st => st.controllers.Count <= cfg.maxControllerInstances && ControllerRules.OrdinaryUsed(st.controllers, cfg) <= s.controllerSlots;
        // With every slot used a new controller needs one to be sold. Trying every owned card for every offer is too slow
        // with 5-7 slots, so only the two cards the build misses least (power without the card, plus its gold value)
        // are tried as the one to sell.
        // p1.0.0: with the total at the instance cap (slotless cards from O11 / C114 / loot make that common) any
        // card may be the one sold, slotless ones included; otherwise only cards that occupy an ordinary slot.
        bool capped = s.controllers.Count >= cfg.maxControllerInstances;
        ControllerInstance[] weakest = null;
        Func<ControllerInstance[]> victims = () =>
        {
            if (weakest != null) return weakest;
            string before = powerTag; powerTag = "victims";
            weakest = s.controllers.Where(c => capped || !c.HasEnchantment("slotless"))
                .Select(w => { var st = s.Clone(); st.controllers.RemoveAll(c => c.instanceId == w.instanceId); double bonus = economyGain(st); return (w, loss: -gain(st) - bonus); })
                .OrderBy(x => x.loss).Take(2).Select(x => x.w).ToArray();
            powerTag = before; return weakest;
        };
        var saleQuotes = new Dictionary<string, GameSession>();
        foreach (var offer in s.shop.offers.Where(o => !o.sold && (o.groupId ?? "") == (group ?? "")))
        {
            string key = offer.offerId; if (onlyKey != null && key != onlyKey) continue;
            long price = session.GetOfferPrice(offer);
            if (price - (offer.category == "controller" ? maxSale : 0) > spendable) continue;
            Action plainBuy = () => Act(CommandKind.Buy, c => c.offerId = offer.offerId);
            switch (offer.category)
            {
                case "controller":
                    {
                        string id = offer.contentId;
                        // p1.1.3: the altar no longer destroys a card, so the bot may buy it like any growth card.
                        // p1.1.1 section 9.3: a unique multiplier card that is already held cannot be bought or claimed again.
                        if (ControllerRules.OwnsUniqueController(s.controllers, id, cfg)) break;
                        string label = OfferLabel(offer);
                        // p1.1.6 (RULES_DELTA 3-f): a card that completes a merge can be taken whatever the slots and the card
                        // total (the session skips both checks); WithController values it as the merged diamond.
                        bool merges = !s.isDebug && ControllerRules.WouldMerge(s.controllers, id, cfg);
                        var direct = capped && !merges ? null : WithController(s, offer.controller, null);
                        if (direct != null && (merges || fits(direct)))
                        {
                            if (price > spendable) break;
                            var candidate = direct; double bonus = economyGain(candidate);
                            double g = gainOf(candidate, id == "C41" ? 0 : 2) + bonus;
                            list.Add(new Cand { key = key, label = label, gain = g, price = price, buy = plainBuy });
                        }
                        else
                        {
                            double bestG = double.NegativeInfinity; ControllerInstance victim = null; long net = 0;
                            foreach (var w in victims())
                            {
                                if (!saleQuotes.TryGetValue(w.instanceId, out var quote)) saleQuotes[w.instanceId] = quote = AfterSale(s, w.instanceId);
                                long cost = quote.GetOfferPrice(offer) - SaleEstimate(w.instanceId);
                                if (cost > spendable || cost > s.gold) continue;
                                var candidate = WithController(quote.State, offer.controller, null);
                                // Selling a card that took no ordinary slot (slotless, or the free cultivation card) may not make room.
                                if (!fits(candidate)) continue;
                                double bonus = economyGain(candidate);
                                double g = gainOf(candidate, id == "C41" ? 0 : 2) + bonus;
                                if (g > bestG) { bestG = g; victim = w; net = cost; }
                            }
                            if (victim == null) break;
                            string vid = victim.instanceId, vdef = victim.definitionId;
                            list.Add(new Cand { key = key, label = label + "(replaces " + vdef + ")", gain = bestG, price = net,
                                buy = () => { Act(CommandKind.Sell, c => c.itemInstanceId = vid); Act(CommandKind.Buy, c => c.offerId = offer.offerId); } });
                        }
                        break;
                    }
                // p1.1.6 (RULES_DELTA 4-d): an option of the diamond upgrade is valued like any other free offer: the power
                // of the build with that card as a diamond (at projected growth) plus the economy heuristic of the change.
                case GameSession.DiamondUpgradeCategory:
                    {
                        if (NoDiamondPick) break;
                        var st = s.Clone(); var card = st.controllers.FirstOrDefault(c => c.alive && c.instanceId == offer.targetInstanceId); if (card == null || card.star != 1) break;
                        card.star = 2; double bonus = economyGain(st); double g = gain(st) + bonus;
                        list.Add(new Cand { key = key, label = "D:" + card.definitionId, gain = g, price = price, buy = plainBuy });
                        break;
                    }
                case "hand_upgrade":
                    {
                        if (session.PurchaseError(offer.offerId) != null && s.gold >= price) break;
                        var st = s.Clone(); var entry = st.handLevels.Concat(st.colorLevels).First(x => x.handId == offer.contentId);
                        entry.level = Math.Min(entry.level + Math.Max(1, offer.levels), cfg.colorDefinitions.Any(c => c.id == offer.contentId) ? cfg.maxColorLevel : cfg.maxHandLevel);
                        list.Add(new Cand { key = key, label = "up:" + offer.contentId, gain = gain(st), price = price, buy = plainBuy });
                        break;
                    }
                case "new_die":
                    {
                        var st = s.Clone(); var d = offer.die.Clone(); d.createdSerial = st.nextDieSerial; d.dieId = "DNEW"; d.lifetime = "permanent";
                        if (s.dice.Count(x => x.lifetime == "permanent") < cfg.maxPermanentDice && s.dice.Count < cfg.maxActiveDice)
                        {
                            st.dice.Add(d);
                            list.Add(new Cand { key = key, label = "die", gain = gain(st), price = price, buy = plainBuy });
                            break;
                        }
                        // p1.1.3 (RULES_DELTA 4): full, so the new die replaces the permanent die the build misses least.
                        string old = WeakestDie(s, gain); if (old == null) break;
                        st.dice.RemoveAll(x => x.dieId == old); st.dice.Add(d);
                        list.Add(new Cand { key = key, label = "die(replaces)", gain = gain(st), price = price,
                            buy = () => Act(CommandKind.Buy, c => { c.offerId = offer.offerId; c.targetDieId = old; }) });
                        break;
                    }
                case "die_upgrade":
                    {
                        string u = offer.contentId;
                        var plan = PlanUpgrade(s, u, stats, gain, nextIndex); if (plan.dieId == null) break;
                        string via = group == null ? "shelf" : "free";
                        list.Add(new Cand { key = key, label = u, gain = plan.gain, price = price, exact = plan.exact,
                            buy = () => { Act(CommandKind.Buy, c => { c.offerId = offer.offerId; c.targetDieId = plan.dieId; c.targetFaceIds = plan.faces; }); NoteUpgrade(u, plan.faces.Length, price, via); } });
                        break;
                    }
                case "consumable":
                    // Only gift items are valued here; shelf items are bought by the emergency rule in Shop().
                    if (group == null || session.PurchaseError(offer.offerId) != null) break;
                    list.Add(new Cand { key = key, label = offer.contentId, gain = 0.04 * ItemValue(offer.contentId, s), price = price, buy = plainBuy });
                    break;
                case "service":
                    if (session.PurchaseError(offer.offerId) != null && s.gold >= price) break;
                    // O05 only while more than 10 stages remain (before stage 15 of the main line; p1.1.6 W5C: never in endless
                    // mode, whose horizon is EndlessStagesAhead).
                    if (offer.contentId == "O05" && StagesLeft(nextIndex) > 10) list.Add(new Cand { key = key, label = "O05", gain = 0.06 * price, price = price, buy = plainBuy });
                    // p0.9.0: one more ordinary slot once every slot is used and at least three stages remain. Valued like
                    // O05 at a fixed gain per gold (0.10, just above the "comfortable" threshold), so it is bought with
                    // gold the bot does not need for its interest reserve.
                    if (offer.contentId == "O08" && ordinary >= s.controllerSlots && StagesLeft(nextIndex) >= 3 && s.controllers.Count < cfg.maxControllerInstances)
                        list.Add(new Cand { key = key, label = "O08", gain = 0.10 * price, price = price, reevaluate = true, buy = plainBuy });
                    // p1.0.0 O10: +10 interest principal = up to +2 gold per stage, valued like C96 (0.04 per gold, 60%).
                    // It only pays when the bot holds that much gold: counted in full when it is comfortable, otherwise
                    // by how far the wallet is already above the present cap.
                    if (offer.contentId == "O10")
                    {
                        double top = cfg.interestPrincipalStep / (double)cfg.interestDivisor, extra = Math.Max(0, Math.Min(top, (s.gold - price - InterestCap(s)) / (double)cfg.interestDivisor));
                        if (hab.comfy) extra = top;
                        list.Add(new Cand { key = key, label = "O10", gain = 0.04 * Math.Min(10, StagesLeft(nextIndex) - 1) * extra * 0.6, price = price, reevaluate = true, buy = plainBuy });
                    }
                    // p1.0.0 O11: a random enchant on a random plain controller. Expected value from the enchant weights
                    // (mult2 8%, submit1 18%, roll1 18%, base10 20%, slotless 36%): 0.14, plus 0.11 for the freed slot
                    // when every slot is used. Needs at least three controllers so the enchant lands on something useful.
                    if (offer.contentId == "O11" && s.controllers.Count >= 3)
                        list.Add(new Cand { key = key, label = "O11", gain = 0.14 + (ordinary >= s.controllerSlots ? 0.11 : 0), price = price, reevaluate = true, buy = plainBuy });
                    break;
            }
        }
        // p1.1.1 section 9.2: up to selfDieUpgradeLimit self-selected die upgrades a shop, one more gold than the shelf
        // price, two faces at a time. Tried: gold (valued analytically), +1 pip and the two dyes (measured).
        if (group == null && session.CustomDieUpgradesRemaining > 0 && !session.IsLootPending)
            foreach (var option in session.CustomDieUpgradeOptions())
            {
                string u = option.upgradeId; if (u != "U06" && u != "U08" && u != "U03" && u != "U04") continue;
                string key = "self:" + u; if (onlyKey != null && key != onlyKey) continue;
                if (option.error != null || !option.hasTarget || option.price > spendable) continue;
                var plan = PlanUpgrade(s, u, stats, gain, nextIndex); if (plan.dieId == null) continue;
                long price = option.price;
                list.Add(new Cand { key = key, label = u + "@self", gain = plan.gain, price = price, exact = plan.exact, reevaluate = true,
                    buy = () => { Act(CommandKind.CustomDieUpgrade, c => { c.upgradeId = u; c.targetDieId = plan.dieId; c.targetFaceIds = plan.faces; }); NoteUpgrade(u, plan.faces.Length, price, "self"); } });
            }
        if (group == null && s.shop.selfStudyUsed < cfg.shop.selfStudyLimit)
        {
            // p1.1.5 (RULES_DELTA 2.3): scatter (index 13) is levelled like any hand, so it counts and can be studied.
            var legal = session.LegalStudyHands(); int total = Math.Max(1, stats.prim.Sum());
            var want = Enumerable.Range(0, Params.Hands).Where(i => stats.prim[i] * 8 >= total).Select(i => P.hId[i]).Concat(new[] { "all_blue", "all_red" }).Where(legal.Contains).ToArray();
            foreach (string id in want)
            {
                string key = "study:" + id; if (onlyKey != null && key != onlyKey) continue;
                if (session.GetStudyPrice(id) > spendable) continue;
                var st = s.Clone(); st.handLevels.Concat(st.colorLevels).First(x => x.handId == id).level++;
                list.Add(new Cand { key = key, label = key, gain = gain(st), price = session.GetStudyPrice(id), buy = () => Act(CommandKind.Study, c => c.handId = id) });
            }
        }
        // p1.1.2 W5b: the archetype script reweights what the build is steering towards.
        if (persona != null) foreach (var c in list) c.gain = persona.Adjust(c.label, c.gain);
        return list;
    }
}
