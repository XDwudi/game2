using System;
using System.Collections.Generic;
using System.Linq;

// v1.1.6 (RULES_DELTA 13.1 A30): the E07 replay test builds a session on the control configuration.
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("DiceCraft.EditMode")]

namespace DiceCraft.Core
{
    /// <summary>Single writer for accepted gameplay state. Presentation never owns dice, money or RNG.</summary>
    public sealed partial class GameSession
    {
        private readonly GameConfig cfg;
        private readonly ISaveStore store;
        private readonly object gate = new object();
        private RunState state, pendingSaveState;
        private CommandReceipt pendingReceipt;
        private readonly List<string> pending = new List<string>();
        private bool busy;
        public event Action<CommandReceipt> Committed;
        public string LastPresentationError { get; private set; }
        public RunState State { get { lock (gate) return state == null ? null : state.Clone(); } }
        /// <summary>V1.1.9: the committed state for reading. Detached like <see cref="State"/>, but its receipts are the session's
        /// own and must not be changed: copying the history of a long endless run took longer than the rest of a command.</summary>
        public RunState StateView { get { lock (gate) return state == null ? null : state.CloneSharingHistory(); } }
        public long ActionSequence { get { lock (gate) return state == null ? 0 : state.actionSequence; } }
        public string[] PendingIds { get { lock (gate) return pending.ToArray(); } }
        private const string NoRunYet = "请先新建挑战。", LockPendingFirst = "先锁定选中的骰子，或取消选择。", WrongPhase = "当前阶段不能执行此操作。";
        public bool HasPendingSave { get { lock (gate) return pendingSaveState != null; } }
        public bool Busy { get { lock (gate) return busy; } set { lock (gate) busy = value; } }

        public GameSession(GameConfig config, ISaveStore saveStore, RunState restored = null) : this(config, saveStore, restored, false) { }
        /// <summary>v1.1.6 (RULES_DELTA 13.1 A30): a session on the control configuration of acceptance E07, for the replay
        /// test only (the EditMode test assembly sees it). The game never builds one.</summary>
        internal static GameSession ForE07Control(GameConfig control, ISaveStore saveStore) => new GameSession(control, saveStore, null, true);
        private GameSession(GameConfig config, ISaveStore saveStore, RunState restored, bool e07Control)
        {
            cfg = config ?? throw new ArgumentNullException(nameof(config));
            store = saveStore ?? throw new ArgumentNullException(nameof(saveStore));
            if (e07Control) cfg.ValidateE07Control(); else cfg.Validate();
            if (restored != null) { ValidateState(restored); state = restored.Clone(); var history = new CheckedHistory(cfg, state); foreach (var receipt in state.processedReceipts) receipt.checkedIn = history; }
        }

        public bool TogglePending(string dieId)
        {
            lock (gate)
            {
                if (busy || pendingSaveState != null || state == null || state.phase != "Selecting") return false;
                var result = state.hand.currentResults.FirstOrDefault(x => x.dieId == dieId);
                if (result == null || !result.hasRolled || result.isLocked) return false;
                if (pending.Contains(dieId)) pending.Remove(dieId); else pending.Add(dieId);
                return true;
            }
        }

        public void ClearPending() { lock (gate) { if (!busy && pendingSaveState == null) pending.Clear(); } }

        public CommandResult Execute(SessionCommand command)
        {
            lock (gate)
            {
                if (command == null || string.IsNullOrWhiteSpace(command.commandId)) return Reject("缺少命令 ID。");
                var original = state == null ? null : state.processedReceipts.FirstOrDefault(x => x.commandId == command.commandId);
                if (original != null) return new CommandResult { accepted = true, duplicate = true, receipt = original.Clone() };
                if (pendingSaveState != null) return new CommandResult { pendingSave = true, error = "存档失败待重试；所有规则操作已暂停。", receipt = pendingReceipt.Clone() };
                if (busy) return Reject("动画播放中，请稍等或点击跳过。");
                long sequence = state == null ? 0 : state.actionSequence;
                if (command.expectedActionSequence != sequence) return Reject("操作序号已过期，请刷新后再试。");
                try
                {
                    Check(command.kind == CommandKind.NewRun || state != null, NoRunYet);
                    Check(command.kind == CommandKind.ConfirmLocks || command.kind == CommandKind.ApplyDebugScene || pending.Count == 0, LockPendingFirst);
                    var candidate = command.kind == CommandKind.NewRun ? CreateRun(command) : state.CloneSharingHistory();
                    if (command.kind == CommandKind.NewRun && state != null && state.debugWorkspace)
                    { candidate.debugWorkspace = true; candidate.isDebug = true; candidate.sourceRunId = state.sourceRunId; DropTrait(candidate); } // v1.1.7 (3-g)
                    long goldBefore = state == null || command.kind == CommandKind.NewRun ? candidate.gold : state.gold;
                    candidate.lastEffects.Clear(); candidate.lastRandomResults.Clear();
                    string scored = "0";
                    switch (command.kind)
                    {
                        case CommandKind.NewRun: Check(state == null || state.phase == "RunWon" || state.phase == "RunFailed" || state.phase == EndlessEndedPhase, "进行中的挑战不能直接覆盖。"); break;
                        case CommandKind.ChooseChallenge: ChooseChallenge(candidate, command.risk); break;
                        case CommandKind.StartStage: StartStage(candidate); break;
                        case CommandKind.Roll: Roll(candidate, null, null); break;
                        case CommandKind.ConfirmLocks: ConfirmLocks(candidate); break;
                        case CommandKind.Reorder: Reorder(candidate, command.dieIds); break;
                        case CommandKind.UseItem: UseItem(candidate, command); break;
                        case CommandKind.Submit: scored = Submit(candidate); break;
                        case CommandKind.EndStage: EndStage(candidate); break;
                        case CommandKind.Continue: Continue(candidate); break;
                        case CommandKind.Buy: Buy(candidate, command); break;
                        case CommandKind.Sell: Sell(candidate, command.itemInstanceId); break;
                        case CommandKind.Study: Study(candidate, command.handId); break;
                        case CommandKind.LeaveShop: LeaveShop(candidate); break;
                        case CommandKind.ReorderControllers:
                            if (!ReorderControllers(candidate, command.controllerIds)) return new CommandResult { accepted = true, noChange = true };
                            break;
                        case CommandKind.RefreshControllers: RefreshControllers(candidate); break;
                        case CommandKind.ApplyDebugScene: ApplyDebugScene(candidate, command.debugScene); break;
                        case CommandKind.UnlockDie: UnlockDie(candidate, command.targetDieId); break;
                        case CommandKind.CustomDieUpgrade: CustomDieUpgrade(candidate, command); break;
                        case CommandKind.EnterEndless: EnterEndless(candidate); break;
                        case CommandKind.DebugEndlessStage: DebugEndlessStage(candidate, command.endlessStage); break;
                        default: throw new RuleViolation("未知命令。");
                    }
                    if (candidate.debugWorkspace) candidate.isDebug = true;
                    candidate.actionSequence = checked(sequence + 1);
                    var recordedCommand = command.Clone();
                    if (command.kind == CommandKind.ConfirmLocks) recordedCommand.dieIds = pending.ToArray();
                    var receipt = new CommandReceipt {
                        commandId = command.commandId, actionSequence = candidate.actionSequence, command = recordedCommand,
                        phase = candidate.phase, message = command.kind.ToString(), score = scored,
                        goldBefore = goldBefore, goldAfter = candidate.gold, beforeSequence = sequence,
                        randomResults = candidate.lastRandomResults.Select(x => x.Clone()).ToList(), stateHash = StateHash(candidate),
                        submission = command.kind == CommandKind.Submit ? candidate.lastSubmission.Clone() : null,
                        settlement = candidate.stage.settled && (state == null || !state.stage.settled) ? candidate.lastStageSettlement.Clone() : null,
                        effects = candidate.lastEffects.Select(x => x.Clone()).ToList()
                    };
                    candidate.processedReceipts.Add(receipt);
                    ValidateState(candidate);
                    receipt.checkedIn = new CheckedHistory(cfg, candidate);
                    pendingSaveState = candidate;
                    pendingReceipt = receipt;
                    return SavePending();
                }
                catch (RuleViolation e) { return Reject(e.Message); }
                catch (OverflowException) { return Reject("数值超过可保存范围，操作已取消。"); }
                catch (ArgumentException e) { return Reject("输入不合法：" + e.Message); }
                catch (FormatException e) { return Reject("数据格式无效：" + e.Message); }
                catch (InvalidOperationException e) { return Reject("数据校验失败：" + e.Message); }
            }
        }

        public CommandResult RetrySave()
        {
            lock (gate) return pendingSaveState == null ? Reject("没有待重试的存档。") : SavePending();
        }

        private CommandResult SavePending()
        {
            try { store.Save(store is IHistorySaveStore ? pendingSaveState.CloneSharingHistory() : pendingSaveState.Clone()); }
            catch (Exception e) { return new CommandResult { pendingSave = true, error = "存档写入失败：" + e.Message, receipt = pendingReceipt.Clone() }; }
            state = pendingSaveState;
            var receipt = pendingReceipt.Clone();
            pendingSaveState = null; pendingReceipt = null;
            if (receipt.command.kind == CommandKind.ConfirmLocks || receipt.command.kind == CommandKind.NewRun || receipt.command.kind == CommandKind.Submit || receipt.command.kind == CommandKind.ApplyDebugScene) pending.Clear();
            if (Committed != null)
                foreach (Action<CommandReceipt> observer in Committed.GetInvocationList())
                    try { observer(receipt.Clone()); } catch (Exception e) { LastPresentationError = e.Message; }
            return new CommandResult { accepted = true, receipt = receipt };
        }

        public SubmissionSnapshot PreviewSnapshot()
        {
            lock (gate) return state == null || state.hand == null || state.phase != "Selecting" || state.hand.orderedLockedIds.Count == 0 ? null : FreezeSubmission(state);
        }

        public ScoreBreakdown PreviewScore()
        {
            var preview = PreviewScoreRange();
            return preview == null ? null : preview.minimum;
        }

        public ScorePreview PreviewScoreRange()
        {
            var snapshot = PreviewSnapshot();
            if (snapshot == null) return null;
            lock (gate) ApplyPreviewOverrides(snapshot, state);
            return ScoreCalculator.Preview(snapshot, cfg);
        }

        public EffectRecord[] PreviewSubmissionEffects()
        {
            lock (gate)
            {
                var snapshot = PreviewSnapshot();
                if (snapshot == null) return Array.Empty<EffectRecord>();
                var candidate = state.CloneSharingHistory(); candidate.lastEffects.Clear();
                var score = ScoreCalculator.Preview(snapshot, cfg).minimum;
                ApplyPermanentEffects(candidate, snapshot, score.afterScorePlan);
                return candidate.lastEffects.Select(e => e.Clone()).ToArray();
            }
        }

        public int[] ProbabilityUnits(string dieId)
        {
            lock (gate)
            {
                Check(state != null, "没有活动挑战。");
                var die = FindDie(state, dieId);
                return ProbabilityCalculator.BuildUnitsForBias(die.faces, state.hand != null && state.hand.largeBuff, state.hand != null && state.hand.smallBuff, cfg, ProbabilityCalculator.NetBiasPoints(cfg, Sources(state))); // v1.1.6: points per source star
            }
        }

                // Between stages the next stage's numbers are quoted for the controllers that will survive the altars (C100).
        private static bool BeforeStage(RunState s) => s.phase == "StagePreview";
        public int EffectiveCapacity { get { lock (gate) return state == null ? cfg.initialSubmitCapacity : BeforeStage(state) ? PreviewCapacity(state) : InStage(state) ? state.stage.capacity : ShopCapacity(state); } }
        public int InitialRolls { get { lock (gate) { if (state == null) return cfg.totalRollsPerHand; if (!BeforeStage(state)) return InitialRollBudget(state); var entering = Entering(state, out var rules); return ControllerRules.RollBudget(entering, cfg, 0, null, rules, SetRollsDelta(state), state.trait); } } }
        public int InitialSubmissions { get { lock (gate) { if (state == null) return cfg.submissionsPerStage; if (!BeforeStage(state)) return ControllerRules.SubmissionBudget(state.controllers.ToArray(), cfg, ActiveBindings(state), StageBudgetRules(state), state.trait); var entering = Entering(state, out var rules); return ControllerRules.SubmissionBudget(entering, cfg, null, rules, state.trait); } } }
        private int PreviewCapacity(RunState s) { if (s.isDebug && s.debugCapacityOverride > 0) return s.debugCapacityOverride; var entering = Entering(s, out var rules); return ControllerRules.Capacity(entering, cfg, false, null, rules, s.trait, SetCapacityDelta(s)); }

        // ---- v1.0 stage context ----
        private static bool InStage(RunState s) => s.stage != null && s.stage.started && !s.stage.settled;
        /// <summary>The kind of the current stage, always read from the configuration (debug scenes may jump stages).</summary>
        private string StageKind(RunState s) => Slot(s).stageKind;
        /// <summary>v1.1.6 (M3): the current stage as the rules read it; every read of the stage table goes through <see cref="StageTable"/>.</summary>
        private StageSlot Slot(RunState s) => StageTable.At(cfg, s.stage.stageIndex);
        /// <summary>v1.1.6 (M3): the boss modifier and loot plan of the cycle that holds the stage at this place: a main-line
        /// cycle's plan, or an endless group's (10.3-c); null when it is not planned.</summary>
        private CyclePlan PlanOf(RunState s, int index)
        {
            int cycle = StageTable.CycleOf(index) - 1, main = StageTable.MainCycleCount(cfg);
            if (cycle < main) return s.cycles != null && cycle < s.cycles.Count ? s.cycles[cycle] : null;
            int group = cycle - main; return s.endlessGroups != null && group < s.endlessGroups.Count ? s.endlessGroups[group] : null;
        }
        /// <summary>The stage carries a boss modifier that has not been nullified (whether or not the stage has started).</summary>
        private static bool ModifierPending(RunState s) => s.stage != null && !string.IsNullOrEmpty(s.stage.modifierId) && !s.stage.modifierNullified;
        /// <summary>The boss modifier in force right now: only between StartStage and the end of settlement.</summary>
        private static string ActiveModifierId(RunState s) => InStage(s) && ModifierPending(s) ? s.stage.modifierId : null;
        private bool Fx(RunState s, string effect) => ControllerRules.ModifierHas(cfg, ActiveModifierId(s), effect);
        /// <summary>v1.1.2 (RULES_DELTA 4.4): the stage list, then the cards disabled for the current hand only.</summary>
        private static string[] ActiveDisabled(RunState s)
        {
            if (!InStage(s)) return Array.Empty<string>();
            var hand = s.hand?.disabledControllerIds ?? Array.Empty<string>();
            return hand.Length == 0 ? s.stage.disabledControllerIds : s.stage.disabledControllerIds.Concat(hand.Where(id => !s.stage.disabledControllerIds.Contains(id))).ToArray();
        }
        private StageRules ActiveRules(RunState s) => StageRules.For(cfg, ActiveModifierId(s), ActiveDisabled(s));
        /// <summary>v1.1.2 (RULES_DELTA 4.4, ruling A03): the stage submissions were fixed on entry and see only the stage
        /// list; a card disabled for the current hand never changes them. Rolls use ActiveRules. v1.1.3 (RULES_DELTA 2):
        /// the submission bar is recomputed per hand with ActiveRules (<see cref="HandCapacity"/>).</summary>
        private StageRules StageBudgetRules(RunState s) => StageRules.For(cfg, ActiveModifierId(s), InStage(s) ? s.stage.disabledControllerIds : Array.Empty<string>());
        /// <summary>
        /// The controllers that will enter the stage being previewed and the rules it will run under: after the altars
        /// (C100) and after a scapegoat (C131) has removed itself and the modifier.
        /// </summary>
        private ControllerInstance[] Entering(RunState s, out StageRules rules)
        {
            var after = ControllerRules.AfterAltars(s.controllers).ToList(); string modifier = ModifierPending(s) ? s.stage.modifierId : null;
            // v1.1.6 (DIAMOND_PARAMS C131): a scapegoat with uses left after this stage stays in the row.
            if (modifier != null) { var goat = after.FirstOrDefault(c => c.definitionId == "C131"); if (goat != null) { if (ScapegoatUsesLeftAfter(goat) == 0) after.Remove(goat); modifier = null; } }
            rules = StageRules.For(cfg, modifier, ControllerRules.DisabledBy(after, cfg, modifier));
            return after.ToArray();
        }
        /// <summary>v1.1.6 (DIAMOND_PARAMS C131): the uses a scapegoat keeps once it has lifted one more boss modifier
        /// (one star: 0, it destroys itself; diamond: `uses` in all, counted on the card).</summary>
        private int ScapegoatUsesLeftAfter(ControllerInstance goat) => Math.Max(0, ControllerRules.ScapegoatUses(cfg, goat.star) - goat.state.scapegoatUses - 1);
        /// <summary>The one place a boss modifier scales a target (TargetPercent); any other modifier leaves it as it is.</summary>
        private string ScaledTarget(string target, string modifierId)
            => ControllerRules.ModifierHas(cfg, modifierId, "TargetPercent") ? ExactScoreMath.SaveDecimal(ExactScoreMath.Parse(target) * cfg.Modifier(modifierId).amount / 100) : target;
        /// <summary>v1.1.5 (RULES_DELTA 8): the stage's target at the run's difficulty (risk = normal x 1.5), boss-scaled.
        /// v1.1.6 (M3): read through <see cref="StageTable"/> by the stage's place.</summary>
        private string StageTarget(RunState s, int index, bool risk)
        {
            return ScaledTarget(risk ? StageTable.RiskTarget(cfg, s.difficultyId, index) : StageTable.NormalTarget(cfg, s.difficultyId, index), ModifierPending(s) ? s.stage.modifierId : null);
        }
        public string CurrentModifierId { get { lock (gate) return state == null ? null : ActiveModifierId(state); } }

        // ---- v1.0 quotes for the interface: it asks for these numbers instead of re-deriving a rule ----
        /// <summary>The interest principal cap: base + C96 sources + the O10 purchases of this run.</summary>
        /// v1.1.6 (RULES_DELTA 2.2-a): each C96 source adds the principal of the star it reads.
        private long InterestPrincipalCap(RunState s) => checked(cfg.maxInterestPrincipal + ControllerRules.SessionSum(cfg, Sources(s), "C96") + (long)cfg.interestPrincipalStep * s.interestCapPurchases);
        /// <summary>v1.1.1 section 7.3: the chance that a glass die breaks after a valid submission it was part of. Rolling
        /// and staying in the pool never break it. No card changes the chance any more (C145 was removed).</summary>
        private int GlassBreakPercent(RunState s) => cfg.glassBreakPercent;
        private long InterestOnPrincipal(long principal, int pigSources) =>
            checked(principal / cfg.interestDivisor * (1L + (long)pigSources * cfg.Controller("C01").parameters.extraInterestPerTen));

        public long InterestPrincipalCapIn(RunState view) { lock (gate) return InterestPrincipalCap(view); }
        public int GlassBreakPercentIn(RunState view) { lock (gate) return GlassBreakPercent(view); }
        /// <summary>What an owned controller would sell for in the given state (C140, shop-acquired rule, funds and bonuses included).</summary>
        public long ControllerSalePriceIn(RunState view, ControllerInstance c) { lock (gate) return SalePrice(view, c); }
        /// <summary>The capacity <see cref="EffectiveCapacity"/> would report if the controllers stood in this order (drag preview).</summary>
        public int CapacityForOrder(IList<string> orderedInstanceIds)
        {
            lock (gate)
            {
                if (state == null) return cfg.initialSubmitCapacity;
                var copy = state.CloneSharingHistory(); Check(orderedInstanceIds != null && orderedInstanceIds.Count == copy.controllers.Count && orderedInstanceIds.All(id => copy.controllers.Any(c => c.instanceId == id)), "卡牌顺序无效。");
                copy.controllers = orderedInstanceIds.Select(id => copy.controllers.First(c => c.instanceId == id)).ToList();
                return BeforeStage(copy) ? PreviewCapacity(copy) : InStage(copy) ? copy.stage.capacity : ShopCapacity(copy);
            }
        }

        /// <summary>v1.0: draws the whole cycle plan (boss modifier and loot kind per cycle) from the stage stream.</summary>
        private void BuildCyclePlan(RunState s)
        {
            var rng = new GameRng(s.stageRngState); int cycles = StageTable.MainCycleCount(cfg); string previousLoot = null;
            // v1.1.6 (RULES_DELTA 4-b): the diamond upgrade is not drawn before its first cycle nor once the plan holds its
            // maximum; a kind that cannot come is left out of the candidates together with the previous cycle's kind.
            var diamond = cfg.diamondLoot; int diamonds = 0;
            for (int cycle = 1; cycle <= cycles; cycle++)
            {
                bool final = cycle == cycles; string modifier = DrawModifier(s, rng, cycle, s.cycles.Select(c => c.modifierId)); string loot = "";
                if (!final)
                {
                    bool diamondAllowed = cycle >= diamond.firstCycle && diamonds < diamond.maxPerMainRun;
                    var kinds = cfg.lootKinds.Where(k => k.id != previousLoot && (diamondAllowed || k.id != diamond.kindId)).OrderBy(k => k.id, StringComparer.Ordinal).ToArray();
                    var trace = DrawRaw(s, rng, "stage", "LootKind", "CYCLE_" + cycle, kinds.Sum(k => k.weight)); int draw = trace.rawTicket;
                    foreach (var kind in kinds) { draw -= kind.weight; if (draw < 0) { loot = kind.id; break; } }
                    trace.rawValue = trace.appliedValue = loot; previousLoot = loot;
                    if (loot == diamond.kindId) diamonds++;
                }
                s.cycles.Add(new CyclePlan { modifierId = modifier, lootKind = loot });
            }
            // v1.1.6 (RULES_DELTA 4-c): the guarantee, after every cycle is planned (the final modifier included). Without a
            // diamond upgrade in the guarantee window, one more ticket of the stage stream picks one of the window's cycles
            // whose previous cycle is not a diamond upgrade (ascending) and that cycle becomes one. A window written 0-0 is no
            // guarantee and draws nothing (only the control configuration of acceptance E07, RULES_DELTA 13.1 A30).
            Func<int, string> lootOf = cycle => s.cycles[cycle - 1].lootKind;
            var window = diamond.guaranteeFirstCycle == 0 ? new int[0] : Enumerable.Range(diamond.guaranteeFirstCycle, diamond.guaranteeLastCycle - diamond.guaranteeFirstCycle + 1).ToArray();
            if (window.Length > 0 && !window.Any(c => lootOf(c) == diamond.kindId))
            {
                var open = window.Where(c => c == 1 || lootOf(c - 1) != diamond.kindId).ToArray(); Check(open.Length > 0, "钻石升级的保底没有可用的周期。");
                var trace = DrawRaw(s, rng, "stage", "DiamondLootGuarantee", "CYCLE_" + window[0] + "_" + window[window.Length - 1], open.Length); int picked = open[trace.rawTicket];
                trace.rawValue = trace.appliedValue = "CYCLE_" + picked; s.cycles[picked - 1].lootKind = diamond.kindId;
            }
            s.stageRngState = rng.State;
        }
        /// <summary>
        /// v1.1.2 (RULES_DELTA 2): the candidates of a cycle. The final cycle takes the unused final modifiers. A regular
        /// cycle takes the unused regular modifiers whose window contains it; with fewer than 3 the window test widens to
        /// [c - d, c + d] for the smallest d that gives 3, and to every unused regular modifier if none does. Ordinal order.
        /// </summary>
        private BossModifierDefinition[] ModifierPool(int cycle, IEnumerable<string> excluded) => ControllerRules.WindowCandidates(cfg, cycle, excluded);
        private string DrawModifier(RunState s, GameRng rng, int cycle, IEnumerable<string> excluded)
        {
            // v1.1.2: every candidate has the same weight; one ticket picks its index.
            var pool = ModifierPool(cycle, excluded); Check(pool.Length > 0, "没有可用的首领减益。");
            var trace = DrawRaw(s, rng, "stage", "BossModifier", "CYCLE_" + cycle, pool.Length); string picked = pool[trace.rawTicket].id;
            trace.rawValue = trace.appliedValue = picked; return picked;
        }
        /// <summary>v1.0 read-only view of the three stages of the cycle that contains the next stage to play.</summary>
        public CycleStageView[] CycleView()
        {
            lock (gate)
            {
                if (state == null || state.stage == null) return Array.Empty<CycleStageView>();
                // T-03, T-06: only a continuing endless settlement plans the next group after a boss.
                // A terminal settlement stays on the cleared stage, just as it will after Continue.
                bool ahead = state.phase == "Shop" || state.phase == "RunWon"
                    || (state.phase == "StageSettlement" && (!state.endless || state.stage.settlementContinuation == "Shop"));
                int next = state.stage.stageIndex + (ahead && state.stage.settled ? 1 : 0);
                int focus = state.endless ? next : Math.Min(StageTable.FinalMainIndex(cfg), next), first = focus / 3 * 3; var plan = PlanOf(state, focus);
                return Enumerable.Range(first, 3).Select(i =>
                {
                    var slot = StageTable.At(cfg, i); bool boss = slot.IsBoss, own = i == state.stage.stageIndex;
                    string normal = StageTable.NormalTarget(cfg, state.difficultyId, i);
                    return new CycleStageView
                    {
                        stageIndex = i, stageKind = slot.stageKind, normalTarget = normal, riskTarget = StageTable.RiskTarget(cfg, state.difficultyId, i), normalReward = slot.normalReward, riskReward = slot.riskReward,
                        cleared = i < state.stage.stageIndex || (own && state.stage.settled), current = i == focus, risk = own && state.stage.risk,
                        modifierId = boss ? plan.modifierId : "", lootKind = boss ? plan.lootKind : "", modifierNullified = own && state.stage.modifierNullified,
                        bossTarget = ScaledTarget(normal, boss ? plan.modifierId : null)
                    };
                }).ToArray();
            }
        }
        /// <summary>v1.0: what entering the previewed stage will do, for the stage-select screen.</summary>
        public StageEntryView EntryView()
        {
            lock (gate)
            {
                if (state == null || !BeforeStage(state)) return null;
                var entering = Entering(state, out var rules); var acting = ModifierPending(state) ? ControllerRules.AfterAltars(state.controllers).FirstOrDefault(c => c.definitionId == "C131") : null; bool goat = acting != null;
                return new StageEntryView { scapegoat = goat, scapegoatUsesLeft = goat ? ScapegoatUsesLeftAfter(acting) : 0, modifierId = goat || !ModifierPending(state) ? "" : state.stage.modifierId, disabledControllerIds = rules.disabledIds,
                    target = goat ? StageTable.NormalTarget(cfg, state.difficultyId, state.stage.stageIndex) : state.stage.target };
            }
        }
        /// <summary>The price of an offer: its quote now, or, once bought, what was paid (v1.1.5, independent review F08).</summary>
        public int GetOfferPrice(ShopOffer offer) { lock (gate) { Check(state != null, "没有活动挑战。"); return QuotedOrPaid(offer); } }
        /// <summary>v1.1: buying never trades an owned card in, so this is always 0. Kept for the interface.</summary>
        public long GetOfferTradeIn(ShopOffer offer) { lock (gate) { Check(state != null, "没有活动挑战。"); return 0; } }
        /// <summary>v1.1: equal to <see cref="GetOfferPrice"/> (no trade-in).</summary>
        public long GetOfferNetPrice(ShopOffer offer) { lock (gate) { Check(state != null, "没有活动挑战。"); return QuotedOrPaid(offer); } }
        private int QuotedOrPaid(ShopOffer offer) { Check(offer != null, "商品不存在。"); return offer.sold ? offer.paidPrice : OfferPrice(state, offer); }
        public int OrdinaryControllerSlotsUsed { get { lock (gate) return state == null ? 0 : state.controllers.Count(x => !x.HasEnchantment("slotless")); } }
        public bool CanEndStage { get { lock (gate) return state != null && state.stage.qualified && !state.stage.settled && (state.phase == "HandReady" || state.phase == "Selecting") && !busy && pendingSaveState == null && pending.Count == 0; } }
        public string[] LegalStudyHands() { lock (gate) return state == null ? Array.Empty<string>() : StudyIds(state).ToArray(); }
        public int GetStudyPrice(string handId) { lock (gate) { Check(state != null, "没有活动挑战。"); return HandPrice(state, handId, true); } }

        /// <summary>v1.1.6 (RULES_DELTA 9.1-a): a starting set NewRun does not know.</summary>
        public const string UnknownStartingSet = "骰组无效。";
        /// <summary>v1.1.6 (RULES_DELTA 9): the starting set of a run (the standard set for a state without one).</summary>
        private StartingSetDefinition RunSet(RunState s) => cfg.StartingSet(s == null ? null : s.startingSetId);
        /// <summary>v1.1.6 (RULES_DELTA 9.2, elite): the rolls per hand the run's starting set adds to the budget.</summary>
        private int SetRollsDelta(RunState s) => RunSet(s).rollsPerHandDelta;
        /// <summary>v1.2 (RULES_DELTA 4-b, 4-c): the submit cells the run's starting set adds. They are the set's, not its
        /// trait's, so a boss that disables the trait leaves them; the save keeps the base capacity of 5 (8-d).</summary>
        private int SetCapacityDelta(RunState s) => RunSet(s).submitCapacityDelta;
        /// <summary>v1.1.6 (RULES_DELTA 9.2, 9.1-g): the card slots the run starts with and can buy up to.</summary>
        private int SetInitialSlots(RunState s) => RunSet(s).initialControllerSlots;
        private int SetMaxSlots(RunState s) => RunSet(s).maxOrdinaryControllerSlots;

        /// <summary>
        /// v1.1.6 (RULES_DELTA 9.1, 9.2): a new run starts from its starting set (the standard set when the command names
        /// none): the set's dice numbered D001 onwards in the set's order, the colour levels it raises, its card slots, and
        /// the cards it gives, each through <see cref="GrantController"/> as one-star cards without enchantment, growth or
        /// catch-up; a card whose state is drawn when it is gained (C45's colour) draws it from the effect stream as a shelf
        /// purchase does. Then the cycle plan and the first stage, as before.
        /// v1.1.7 (docs/specs/v117/RULES_DELTA.md 3, 4): the set may also bring a trait, which draws nothing.
        /// </summary>
        private RunState CreateRun(SessionCommand command)
        {
            Check(cfg.IsStartingSet(command.startingSetId), UnknownStartingSet);
            var set = cfg.StartingSet(command.startingSetId);
            var s = new RunState {
                runId = "RUN_" + command.commandId, configVersion = cfg.configVersion, saveSchemaVersion = cfg.saveSchemaVersion,
                phase = "StagePreview", gold = cfg.initialGold, seed = command.seed, baseSubmitCapacity = cfg.initialSubmitCapacity,
                difficultyId = cfg.Difficulty(command.difficultyId).id, startingSetId = set.id, trait = NewTrait(set),
                controllerSlots = set.initialControllerSlots, consumableSlots = cfg.initialConsumableSlots,
                nextDieSerial = set.dice.Length + 1, nextItemSerial = 1, nextOfferSerial = 1, nextHandSerial = 1,
                diceRngState = new GameRng(command.seed ^ cfg.rng.diceSeedXor).State,
                stageRngState = new GameRng(command.seed ^ cfg.rng.stageSeedXor).State,
                shopRngState = new GameRng(command.seed ^ cfg.rng.shopSeedXor).State,
                effectRngState = new GameRng(command.seed ^ cfg.rng.effectSeedXor).State
            };
            for (int i = 1; i <= set.dice.Length; i++) s.dice.Add(DiceFactory.CreateFromSet(cfg, i, set.dice[i - 1]));
            foreach (var h in cfg.handDefinitions) s.handLevels.Add(new HandLevel { handId = h.id, level = 0 });
            foreach (var c in cfg.colorDefinitions) s.colorLevels.Add(new HandLevel { handId = c.id, level = cfg.StartingColorLevel(set, c.id) });
            foreach (string id in set.startControllerIds ?? Array.Empty<string>())
            {
                int serial = s.nextItemSerial++;
                var card = new ControllerInstance { instanceId = "ITEM_" + serial.ToString("D5"), acquiredSerial = serial, definitionId = id, enchantmentId = "none" };
                if (card.definitionId == "C45")
                {
                    var effect = new GameRng(s.effectRngState); var trace = DrawRaw(s, effect, "effect", "C45Acquire", card.instanceId, 2);
                    card.state.activeColor = trace.rawValue = trace.appliedValue = trace.rawTicket == 0 ? "red" : "blue";
                    s.effectRngState = effect.State;
                }
                GrantController(s, card);
            }
            BuildCyclePlan(s);
            PrepareStagePreview(s, 0);
            return s;
        }

        private void PrepareStagePreview(RunState s, int index)
        {
            // v1.1.6 (RULES_DELTA 10.2-a): past stage 24 only once the run has entered endless mode.
            Check(StageTable.IsMain(cfg, index) || (s.endless && index > StageTable.FinalMainIndex(cfg) && index <= StageTable.MaxEndlessIndex(cfg)), "没有下一关。");
            var slot = StageTable.At(cfg, index);
            s.stage = new StageState { stageIndex = index, stageId = slot.stageId, reward = slot.normalReward, stageKind = slot.stageKind,
                modifierId = slot.IsBoss ? PlanOf(s, index).modifierId : "" };
            if (s.endless) s.endlessStage = slot.endlessStage;
            s.stage.target = StageTarget(s, index, false); RefreshPreviewBudgets(s);
            s.hand = null; s.shop = null; s.phase = "StagePreview";
        }

        private void RefreshPreviewBudgets(RunState s)
        {
            var entering = Entering(s, out var rules);
            s.stage.capacity = PreviewCapacity(s); s.stage.remainingSubmissions = ControllerRules.SubmissionBudget(entering, cfg, null, rules, s.trait);
        }

        private void ChooseChallenge(RunState s, bool risk)
        {
            RequirePhase(s, "StagePreview");
            var slot = Slot(s);
            Check(!risk || slot.riskEnabled, "本关没有高压挑战。");
            s.stage.risk = risk; s.stage.target = StageTarget(s, slot.index, risk); s.stage.reward = risk ? slot.riskReward : slot.normalReward;
        }

        private void StartStage(RunState s)
        {
            RequirePhase(s, "StagePreview");
            Check(s.dice.Count > 0, "骰组耗尽。");
            // v0.9 C100: each real altar, left to right, destroys its right neighbour before order and bindings freeze.
            foreach (var pair in ControllerRules.AltarPlan(s.controllers))
            {
                var altar = s.controllers.First(c => c.instanceId == pair.Key); var victim = s.controllers.First(c => c.instanceId == pair.Value);
                s.controllers.Remove(victim); s.randomOverrides.RemoveAll(o => o.sourceId == victim.instanceId); long before = altar.state.growth;
                // v1.1.1 section 5: growthEvent hundredths per gold of the victim's configured base price (an enchantment
                // premium does not count). The altars act before the disabled list is frozen, so a boss modifier that
                // will disable or freeze the altar does not stop this growth (section 5.1).
                altar.state.growth = checked(before + (long)cfg.Controller(victim.definitionId).buyPrice * cfg.Controller("C100").parameters.growthEvent);
                s.lastEffects.Add(new EffectRecord { kind = "ControllerSacrificed", sourceId = "C100", detail = altar.instanceId + ":" + victim.instanceId + ":" + victim.definitionId, oldValue = before, newValue = altar.state.growth });
            }
            // v1.0 C131: the leftmost scapegoat destroys itself and lifts the boss modifier before anything else of it applies.
            // v1.1.6 (DIAMOND_PARAMS C131, A10): a diamond lifts `uses` modifiers; the count is kept on the card and the
            // last use destroys it. Still only the leftmost scapegoat acts, whatever its star. A scapegoat that stays
            // leaves a "ScapegoatKept" effect after the usual one (oldValue = uses so far, newValue = uses left).
            if (ModifierPending(s))
            {
                var goat = s.controllers.FirstOrDefault(c => c.definitionId == "C131");
                if (goat != null)
                {
                    int left = ScapegoatUsesLeftAfter(goat);
                    if (left == 0) { s.controllers.Remove(goat); s.randomOverrides.RemoveAll(o => o.sourceId == goat.instanceId); }
                    else goat.state.scapegoatUses++;
                    s.stage.modifierNullified = true;
                    s.stage.target = StageTarget(s, s.stage.stageIndex, s.stage.risk);
                    s.lastEffects.Add(new EffectRecord { kind = "ModifierNullified", sourceId = "C131", detail = goat.instanceId + ":" + s.stage.modifierId });
                    if (left > 0) s.lastEffects.Add(new EffectRecord { kind = ScapegoatKeptEffect, sourceId = "C131", detail = goat.instanceId, oldValue = goat.state.scapegoatUses, newValue = left });
                }
            }
            s.stage.controllerOrderSnapshot = s.controllers.Select(c => c.instanceId).ToArray();
            s.stage.mimicBindings = ControllerRules.FreezeBindings(s.controllers.ToArray());
            s.stage.started = true;
            // v1.1.1 section 10: the stage disabled list is frozen here from the actual card row, after the altars and
            // the scapegoat and before any other stage-start ability. The rules layer is its only author. v1.1.2: no
            // modifier fills it any more (RULES_DELTA 3.5); DisableRandomPerHand draws per hand in StartHand.
            s.stage.disabledControllerIds = ControllerRules.DisabledBy(s.controllers, cfg, ActiveModifierId(s));
            foreach (string id in s.stage.disabledControllerIds) s.lastEffects.Add(new EffectRecord { kind = "ControllerDisabled", sourceId = s.stage.modifierId, detail = id });
            ApplyStageStartControllers(s);
            var rules = ActiveRules(s);
            s.stage.submissionBonusSourceIds = rules.silence ? Array.Empty<string>() : s.controllers.Where(c => c.HasEnchantment("submit1") && !rules.disabledIds.Contains(c.instanceId)).Select(c => c.instanceId).ToArray();
            s.stage.capacity = ShopCapacity(s);
            s.stage.remainingSubmissions = ControllerRules.SubmissionBudget(s.controllers, cfg, s.stage.mimicBindings, rules, s.trait);
            StartHand(s);
        }

        /// <summary>v1.1.6 (DIAMOND_PARAMS C131): the effect of a diamond scapegoat that lifted a boss modifier and stays
        /// (detail = the card, oldValue = its uses so far, newValue = the uses it has left).</summary>
        public const string ScapegoatKeptEffect = "ScapegoatKept";

        /// <summary>v1.2 (RULES_DELTA 3.4-a): the pips printed on the most faces of all dice held now, ascending.</summary>
        private static int[] MostPrintedPips(RunState s)
        {
            var printed = s.dice.SelectMany(d => d.faces).GroupBy(f => f.permanentPip).ToArray(); int most = printed.Max(g => g.Count());
            return printed.Where(g => g.Count() == most).Select(g => g.Key).OrderBy(v => v).ToArray();
        }

        /// <summary>
        /// Stage-start abilities, left to right: C137 star pip, C136 temporary die, C110 random item.
        /// v1.1.1 section 5.3: every real C137 still in the row draws its own star pip for this stage from the effect
        /// stream. A C137 disabled for the stage draws and stores it too, so lifting the modifier
        /// needs no draw; a mimic never draws and reads the value of the card it copies. Loading, quotes, the interface
        /// and previews never draw. C128 was removed in p1.1.1.
        /// v1.2 (RULES_DELTA 3.4): the star is one of the pips printed most often on the faces of the dice held at that moment
        /// (temporary dice included), each with the same chance; one ticket is drawn even when only one pip qualifies.
        /// </summary>
        private void ApplyStageStartControllers(RunState s)
        {
            var rng = new GameRng(s.effectRngState);
            foreach (var source in Sources(s))
            {
                if (source.emitterDefinitionId == "C137")
                {
                    var card = s.controllers.First(c => c.instanceId == source.emitterId);
                    int[] stars = MostPrintedPips(s); var trace = DrawRaw(s, rng, "effect", "C137Star", card.instanceId, stars.Length);
                    card.state.starPip = stars[trace.rawTicket]; trace.rawValue = trace.appliedValue = card.state.starPip.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    s.lastEffects.Add(new EffectRecord { kind = "StarPipDrawn", sourceId = "C137", detail = card.instanceId, newValue = card.state.starPip });
                }
                else if (source.abilityId == "C136")
                {
                    // v1.1.6 (DIAMOND_PARAMS C136): the dice of the star the source reads (1, diamond 4), one by one while
                    // there is room: at most 10 dice in all and, in a normal run, the temporary cap (3, or 4 while a
                    // diamond C136 is held). A debug workspace keeps its own limit of all dice only.
                    int asked = ControllerRules.SessionAmount(cfg, source);
                    int room = s.isDebug ? Math.Max(0, cfg.debug.maxDice - s.dice.Count) : ControllerRules.MercenaryRoom(cfg, s.dice.Count(x => x.lifetime == "stage_temporary"), s.dice.Count, TemporaryDiceCap(s));
                    for (int i = 0; i < ControllerRules.GrantedWithin(asked, room); i++)
                    {
                        var die = DiceFactory.CreateStandard(cfg, s.nextDieSerial++, "stage_temporary", s.stage.stageId); s.dice.Add(die);
                        s.lastEffects.Add(new EffectRecord { kind = "DieAdded", sourceId = "C136", dieId = die.dieId, detail = source.emitterId });
                    }
                }
                else if (source.abilityId == "C110")
                {
                    // v1.1.6 (DIAMOND_PARAMS C110): the items of the star the source reads (1, diamond 4), each with its own
                    // ticket, while the inventory has room.
                    for (int i = 0; i < ControllerRules.SessionAmount(cfg, source); i++)
                    {
                        if (s.inventory.Count >= s.consumableSlots) break;
                        var ids = cfg.consumables.Select(c => c.id).OrderBy(x => x, StringComparer.Ordinal).ToArray();
                        var trace = DrawRaw(s, rng, "effect", "C110Item", source.emitterId, ids.Length); string id = ids[trace.rawTicket]; trace.rawValue = trace.appliedValue = id;
                        var item = NewOwnedItem(s, id); s.inventory.Add(item);
                        s.lastEffects.Add(new EffectRecord { kind = "ItemGranted", sourceId = "C110", detail = item.instanceId + ":" + id });
                    }
                }
            }
            s.effectRngState = rng.State;
        }

        /// <summary>
        /// v1.1.3 (RULES_DELTA 2): the submission bar of the hand that starts now: the cards that act in it (the stage
        /// list and the hand's DisableRandomPerHand draw left out), the modifier, plus the I12 uses of this stage, at
        /// most the maximum. A debug scene with a fixed capacity keeps it.
        /// </summary>
        /// <summary>v1.1.6 (DIAMOND_PARAMS C136): the temporary dice a normal run may hold now (3, or 4 while a diamond C136 is held).</summary>
        private int TemporaryDiceCap(RunState s) => ControllerRules.TemporaryDiceCap(cfg, s.controllers);

        private int HandCapacity(RunState s)
        {
            if (s.isDebug && s.debugCapacityOverride > 0) return s.stage.capacity;
            return ControllerRules.HandCapacity(s.controllers, cfg, s.stage.mimicBindings, ActiveModifierId(s), ActiveDisabled(s), s.stage.itemCapacityBonus, s.isDebug, out _, s.trait, SetCapacityDelta(s));
        }

        private int InitialRollBudget(RunState s)
        {
            return ControllerRules.RollBudget(s.controllers, cfg, s.stage == null ? 0 : s.stage.stageRollBonus, ActiveBindings(s), ActiveRules(s), SetRollsDelta(s), s.trait); // v1.1.6 (RULES_DELTA 9.2)
        }

        /// <param name="presetHandDisabled">A debug scene gives the per-hand list itself; applying a scene never draws.</param>
        private void StartHand(RunState s, string[] presetHandDisabled = null)
        {
            s.hand = new HandState { handId = "H" + (s.nextHandSerial++).ToString("D4") };
            // v1.1.2 (RULES_DELTA 4.4): DisableRandomPerHand draws before the roll budget of the hand is computed. One
            // effect-stream ticket per card drawn; no candidate, no ticket.
            // RULES_DELTA 7.3: the hand list is kept in row order (review W3 L1), whatever the draw or the scene gave.
            Func<IEnumerable<string>, string[]> rowOrder = ids => { var set = new HashSet<string>(ids, StringComparer.Ordinal); return s.controllers.Where(c => set.Contains(c.instanceId)).Select(c => c.instanceId).ToArray(); };
            if (presetHandDisabled != null) s.hand.disabledControllerIds = rowOrder(presetHandDisabled);
            else if (Fx(s, "DisableRandomPerHand"))
            {
                var candidates = ControllerRules.HandDisableCandidates(s.controllers, s.stage.disabledControllerIds).ToList(); var drawn = new List<string>();
                var rng = new GameRng(s.effectRngState);
                for (int i = 0; i < cfg.Modifier(s.stage.modifierId).amount && candidates.Count > 0; i++)
                {
                    var trace = DrawRaw(s, rng, "effect", "DisableRandom", s.hand.handId, candidates.Count); string id = candidates[trace.rawTicket];
                    trace.rawValue = trace.appliedValue = id; candidates.RemoveAt(trace.rawTicket); drawn.Add(id);
                    s.lastEffects.Add(new EffectRecord { kind = "ControllerDisabledForHand", sourceId = s.stage.modifierId, detail = id });
                }
                s.effectRngState = rng.State; s.hand.disabledControllerIds = rowOrder(drawn);
            }
            // v1.1.3 (RULES_DELTA 2): the submission bar follows the cards that act this hand.
            s.stage.capacity = HandCapacity(s);
            s.hand.rollsRemaining = InitialRollBudget(s);
            s.hand.rollBonusSourceIds = ActiveRules(s).silence ? Array.Empty<string>() : s.controllers.Where(c => c.HasEnchantment("roll1") && !ActiveDisabled(s).Contains(c.instanceId)).Select(c => c.instanceId).ToArray();
            foreach (var die in s.dice.OrderBy(x => x.createdSerial)) s.hand.currentResults.Add(new DieHandState { dieId = die.dieId });
            s.phase = "HandReady";
        }

        // ---- v1.1.2 quotes (RULES_DELTA 4.2, 7.3) ----
        /// <summary>The gold the next roll of this hand costs under TollPerRoll: 0 for the first roll of a hand.</summary>
        private int RollToll(RunState s) => s.hand == null || !Fx(s, "TollPerRoll") ? 0 : ControllerRules.RollToll(s.hand.rollsUsed, true, cfg.Modifier(s.stage.modifierId).amount);
        public int NextRollToll { get { lock (gate) return state == null || !InStage(state) ? 0 : RollToll(state); } }
        public int RollTollIn(RunState view) { lock (gate) return view == null || !InStage(view) ? 0 : RollToll(view); }
        public const string TollRefused = "首领减益“过路费”：金币不足 {0}，不能再投。";

        private void ConfirmLocks(RunState s)
        {
            RequirePhase(s, "Selecting");
            Check(pending.Count > 0, "先点选要锁定的骰子。");
            Check(s.hand.orderedLockedIds.Count + pending.Count <= s.stage.capacity, "提交栏放不下这么多，请少选几颗。");
            foreach (string id in pending)
            {
                var r = s.hand.currentResults.FirstOrDefault(x => x.dieId == id);
                Check(r != null && r.hasRolled && !r.isLocked, "待锁目标已经失效。");
            }
            foreach (string id in pending) { s.hand.currentResults.First(x => x.dieId == id).isLocked = true; s.hand.orderedLockedIds.Add(id); }
        }

        // ---- v1.1.1 section 8: the shared unlock of C154 and I13 ----
        public const string UnlockNeedsResults = "掷骰后才能撤回已锁定的骰子。";
        public const string UnlockTargetInvalid = "请选一颗已锁定的骰子。";
        public const string UnlockNoSource = "没有可用的撤回次数（回心转意本手已用，且没有钥匙串）。";
        public const string KeyRingUsesUnlock = "钥匙串通过撤回已锁定的骰子来使用。";
        public const string ItemsForbidden = "首领减益“徒手”：本关不能使用道具。";

        /// <summary>
        /// What UnlockDie would do for this die (null = for any locked die). Source order: the free unlock of the hand
        /// while any effective C154 source exists and it is unused (copies and mimics share the one allowance; the
        /// leftmost source is the one named), otherwise the earliest key ring of the inventory that has a use left.
        /// The boss modifier that forbids items blocks the key ring only.
        /// </summary>
        private UnlockView QuoteUnlock(RunState s, string targetDieId)
        {
            var view = new UnlockView();
            if (s == null || s.hand == null || !InStage(s) || (s.phase != "HandReady" && s.phase != "Selecting")) { view.error = WrongPhase; return view; }
            var keys = s.inventory.Where(i => i.contentId == "I13" && i.usesRemaining > 0).ToArray();
            // v1.1.6 (RULES_DELTA 7-d): the hand has the largest allowance among the effective C154 sources (one star 1,
            // diamond 2; never added up). The source named is the leftmost one whose own allowance is not used up yet.
            var sources = Sources(s); int used = FreeUnlocksUsed(s.hand);
            view.freeUnlocksPerHand = ControllerRules.FreeUnlocksPerHand(cfg, sources); view.freeUnlocksLeft = Math.Max(0, view.freeUnlocksPerHand - used);
            var card = sources.FirstOrDefault(x => x.abilityId == "C154" && ControllerRules.Parameters(cfg, x).freeUnlocksPerHand > used);
            view.keyRingUses = keys.Length == 0 ? 0 : keys[0].usesRemaining; view.keyRingUsesTotal = keys.Sum(k => k.usesRemaining);
            view.freeAvailable = card != null; view.keyRingBlocked = keys.Length > 0 && Fx(s, "NoItems");
            if (view.freeAvailable) { view.sourceId = "C154"; view.sourceInstanceId = card.emitterId; }
            else if (keys.Length > 0 && !view.keyRingBlocked) { view.sourceId = "I13"; view.sourceInstanceId = keys[0].instanceId; }
            if (s.phase != "Selecting" || !s.hand.hasRolled) { view.error = UnlockNeedsResults; return view; }
            bool target = targetDieId == null ? s.hand.orderedLockedIds.Count > 0
                : s.dice.Any(d => d.dieId == targetDieId) && s.hand.orderedLockedIds.Contains(targetDieId) && s.hand.currentResults.Any(r => r.dieId == targetDieId && r.hasRolled && r.isLocked);
            if (!target) { view.error = UnlockTargetInvalid; return view; }
            if (view.sourceId.Length == 0) { view.error = view.keyRingBlocked ? ItemsForbidden : UnlockNoSource; return view; }
            view.available = true; return view;
        }
        /// <summary>v1.1.6 (RULES_DELTA 7-d): the free unlocks used in this hand: the first one and the ones after it.</summary>
        private static int FreeUnlocksUsed(HandState hand) => (hand.unlockCardUsed ? 1 : 0) + hand.unlockCardExtraUses;
        /// <summary>
        /// v1.1.1 section 8 for the interface: whether the die (or, with null, any locked die) can be unlocked now, by
        /// which source, and the uses left on the key rings. Nothing is changed and nothing is drawn. Like the command,
        /// it is refused while dice are selected but not yet locked.
        /// </summary>
        public UnlockView UnlockQuote(string targetDieId = null)
        {
            lock (gate)
            {
                var view = QuoteUnlock(state, targetDieId);
                if (view.available && pending.Count > 0) { view.available = false; view.error = LockPendingFirst; }
                return view;
            }
        }
        public UnlockView UnlockQuoteIn(RunState view, string targetDieId = null) { lock (gate) return QuoteUnlock(view, targetDieId); }

        /// <summary>
        /// v1.1.1 section 8: takes one locked die back into the pool. It leaves the locked list (the others keep their
        /// order) and loses its locked flag; its physical face, pip, colour and remote flag stay, so it may be rolled
        /// again, left in the pool or locked again. No roll is spent, nothing is drawn, C05 grants nothing here and no
        /// glass is judged; unlocking the last locked die is allowed and works with no roll left. First the
        /// "DieUnlocked" effect (die, source C154 or I13, source instance); a key ring then loses one use, leaves the
        /// inventory at 0, and records one "ItemUsed" (uses before and after) that every effective real C134 grows on.
        /// The free unlock records the unlock only.
        /// </summary>
        private void UnlockDie(RunState s, string targetDieId)
        {
            RequirePhase(s, "Selecting"); Check(!string.IsNullOrEmpty(targetDieId), UnlockTargetInvalid);
            var plan = QuoteUnlock(s, targetDieId); Check(plan.available, plan.error);
            s.hand.orderedLockedIds.Remove(targetDieId); s.hand.currentResults.First(r => r.dieId == targetDieId).isLocked = false;
            s.lastEffects.Add(new EffectRecord { kind = "DieUnlocked", sourceId = plan.sourceId, dieId = targetDieId, detail = plan.sourceInstanceId });
            if (plan.sourceId == "C154") { if (s.hand.unlockCardUsed) s.hand.unlockCardExtraUses++; else s.hand.unlockCardUsed = true; } // v1.1.6: a second free unlock of a diamond
            else SpendItemUse(s, s.inventory.First(i => i.instanceId == plan.sourceInstanceId));
        }

        /// <summary>
        /// v1.1.1 section 8: one successful use of an item. It loses one use; at 0 it leaves the inventory and its id
        /// is remembered as consumed. Exactly one "ItemUsed" effect per use (uses before and after), then every real,
        /// effective C134 grows once on it.
        /// </summary>
        private void SpendItemUse(RunState s, OwnedItem item)
        {
            int before = item.usesRemaining; item.usesRemaining = before - 1;
            if (item.usesRemaining <= 0) { s.inventory.Remove(item); s.consumedItemIds.Add(item.instanceId); if (InStage(s)) s.stage.itemsUsedUp = checked(s.stage.itemsUsedUp + 1); } // v1.2 (3.5): C135 still counts it
            s.lastEffects.Add(new EffectRecord { kind = "ItemUsed", sourceId = item.contentId, detail = item.instanceId, oldValue = before, newValue = item.usesRemaining });
            Grow(s, "C134", cfg.Controller("C134").parameters.growthEvent);
            // v1.1.5 (RULES_DELTA 6.4): the same item-use event grows every real, effective C135.
            Grow(s, "C135", cfg.Controller("C135").parameters.growthEvent);
        }

        private void Reorder(RunState s, string[] order)
        {
            RequirePhase(s, "Selecting");
            Check(order != null && order.Length > 0 && order.Length == s.hand.orderedLockedIds.Count && order.Distinct().Count() == order.Length
                && order.All(s.hand.orderedLockedIds.Contains), "调序必须保留全部已锁骰子，不能添加、移除或留空。");
            s.hand.orderedLockedIds = order.ToList();
        }

        /// <summary>Why the next roll of this hand is refused, or null. Read by Roll and, before it is used, by I03.</summary>
        private string RollRefusal(RunState s)
        {
            if (s.hand.rollsRemaining <= 0) return "本手不能再掷了。";
            if (s.dice.All(x => s.hand.orderedLockedIds.Contains(x.dieId))) return "骰子都锁定了，没有可掷的骰子。";
            int toll = RollToll(s); return s.gold >= toll ? null : string.Format(TollRefused, toll);
        }
        private void Roll(RunState s, string[] remoteIds, int[] remotePips)
        {
            RequirePhase(s, "HandReady", "Selecting");
            string refused = RollRefusal(s); Check(refused == null, refused);
            var unlocked = s.dice.Where(x => !s.hand.orderedLockedIds.Contains(x.dieId)).OrderBy(x => x.createdSerial).ToArray();
            // v1.1.2 (RULES_DELTA 4.2): every roll after the first of a hand costs the toll first; without it, nothing happens.
            int toll = RollToll(s);
            if (toll > 0)
            {
                long before = s.gold; s.gold = checked(before - toll);
                s.lastEffects.Add(new EffectRecord { kind = "RollTolled", sourceId = s.stage.modifierId, oldValue = before, newValue = s.gold });
            }
            var diceRng = new GameRng(s.diceRngState);
            s.hand.rollsRemaining--; s.hand.rollsUsed++; s.hand.hasRolled = true;
            // v1.1.1 section 5: C62 grows right after every successful roll (remote and extra rolls included), so the
            // submission of this hand already reads it.
            Grow(s, "C62", cfg.Controller("C62").parameters.growthEvent);
            // v1.1.1 section 7.3: a roll never breaks glass; the dice of a valid submission are judged after it.
            foreach (var die in unlocked)
            {
                var faces = die.faces.OrderBy(x => x.faceId, StringComparer.Ordinal).ToArray();
                var units = ProbabilityCalculator.BuildUnitsForBias(faces, s.hand.largeBuff, s.hand.smallBuff, cfg, ProbabilityCalculator.NetBiasPoints(cfg, Sources(s))); // v1.1.6: points per source star
                int sample = DrawRaw(s, diceRng, "dice", "DieFace", die.dieId, cfg.probabilityUnits).rawTicket, faceIndex = 0, ceiling = units[0];
                while (sample >= ceiling) ceiling += units[++faceIndex];
                var face = faces[faceIndex]; var r = s.hand.currentResults.First(x => x.dieId == die.dieId);
                r.currentFaceId = face.faceId; r.currentPip = face.permanentPip; r.currentColor = face.baseColor; r.hasRolled = true; r.remoteOverride = false;
                int remoteIndex = remoteIds == null ? -1 : Array.IndexOf(remoteIds, die.dieId);
                if (remoteIndex >= 0) { r.currentPip = remotePips[remoteIndex]; r.remoteOverride = true; }
            }
            s.diceRngState = diceRng.State;
            int remainingUnlocked = s.dice.Count - s.hand.orderedLockedIds.Count;
            if (s.hand.rollsRemaining == 0)
            {
                var p = cfg.Controller("C05").parameters;
                var eligible = Sources(s).Where(x => x.abilityId == "C05" && !s.hand.c05UsedEmitterIds.Contains(x.emitterId)).ToArray();
                if (remainingUnlocked >= p.minUnlocked && remainingUnlocked <= p.maxUnlocked)
                    foreach (var source in eligible)
                    {
                        // v1.1.6 (DIAMOND_PARAMS C05, RULES_DELTA 2.2-c): the rolls of the star the source reads (3, diamond
                        // 12); every source still acts once per hand.
                        int grant = ControllerRules.SessionAmount(cfg, source);
                        s.hand.rollsRemaining = checked(s.hand.rollsRemaining + grant);
                        s.hand.c05UsedEmitterIds.Add(source.emitterId);
                        s.lastEffects.Add(new EffectRecord { kind = "ExtraRolls", sourceId = "C05", detail = source.emitterId, newValue = grant });
                    }
            }
            s.phase = "Selecting";
        }

        /// <summary>
        /// v0.9: adds growth to every real instance of one controller. Mimics share the owner's value and never grow.
        /// v1.0: a controller disabled for the stage has no ability, so its growth value does not move either — this
        /// includes the countdown of C141 (spec 2.3 step 3). (GrowthFreeze, which froze every growth value, was retired in p1.1.2.)
        /// </summary>
        private void Grow(RunState s, string definitionId, long delta)
        {
            if (delta == 0) return;
            var disabled = ActiveDisabled(s); int grown = 0;
            foreach (var c in s.controllers.Where(x => x.definitionId == definitionId && !disabled.Contains(x.instanceId)))
            {
                grown++;
                long before = c.state.growth; c.state.growth = checked(before + delta);
                s.lastEffects.Add(new EffectRecord { kind = "ControllerGrown", sourceId = definitionId, detail = c.instanceId, oldValue = before, newValue = c.state.growth });
            }
            // v1.2 (RULES_DELTA 3.7-c): growth from a roll and the countdown of C141 lift no C161.
            if (delta > 0 && definitionId != "C62" && definitionId != "C141") RiseWithOthers(s, grown);
        }
        /// <summary>v1.2 (RULES_DELTA 3.7-b, 3.7-d): `grown` other cards have just grown outside a submission's own growth plan, so
        /// every real, effective C161 grows by its event once for each. Its own growth lifts no other C161.</summary>
        private void RiseWithOthers(RunState s, int grown)
        {
            if (grown <= 0) return;
            long delta = checked((long)cfg.Controller("C161").parameters.growthEvent * grown); var disabled = ActiveDisabled(s);
            foreach (var c in s.controllers.Where(x => x.definitionId == "C161" && !disabled.Contains(x.instanceId)))
            {
                long before = c.state.growth; c.state.growth = checked(before + delta);
                s.lastEffects.Add(new EffectRecord { kind = "ControllerGrown", sourceId = "C161", detail = c.instanceId, oldValue = before, newValue = c.state.growth });
            }
        }
        private static MimicBinding[] ActiveBindings(RunState s) { return s.stage != null && s.stage.started && !s.stage.settled ? s.stage.mimicBindings : null; }
        private static AbilitySource[] Sources(RunState s) { return ControllerRules.ResolveSources(s.controllers.ToArray(), ActiveBindings(s), ActiveDisabled(s), s.trait); }
        /// <summary>A card of this definition is held (the trait is not a card: <see cref="IsTrait"/>).</summary>
        private static bool Has(RunState s, string id) { return s.controllers.Any(x => x.contentId == id); }
        private static DieInstance FindDie(RunState s, string id) { var d = s.dice.FirstOrDefault(x => x.dieId == id); Check(d != null, "目标骰子不存在。"); return d; }
        private static void RequirePhase(RunState s, params string[] phases) { Check(phases.Contains(s.phase), WrongPhase); }
        private static void Check(bool condition, string message) { if (!condition) throw new RuleViolation(message); }
        private static CommandResult Reject(string error) { return new CommandResult { error = error }; }
        private sealed class RuleViolation : Exception { public RuleViolation(string message) : base(message) { } }
    }
}
