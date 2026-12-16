# V1.1.6 W5C 说明：模拟器支持无尽模式（`--endless`）、通关状态复用、B10 与 B11 的量

任务书：[briefs/W5C_SIM_ENDLESS.md](briefs/W5C_SIM_ENDLESS.md)。规则依据：[RULES_DELTA.md](RULES_DELTA.md) §10、§11（尤其 11-d）、12-c、12-f，13.1 的 A11–A14、A20、A24、A25、A31；
[M3_NOTES.md](M3_NOTES.md)（§2 做法、§3 读法、**§6 是写给本包的清单**）；[DEV_PLAN.md](DEV_PLAN.md) §6、§10 的 B10、B11、§14。
工具说明在 `tools/balance_sim/README.md` 的“p1.1.6 无尽模式（W5C）”一节。

状态：见 §7 的验收表。

## 1 输入版本

- 分支 `codex/v1.1.6`，开工时 HEAD `adf0cdeef`（任务书提交）。本包期间 `DicePrototype/**`、配置、生成器、规格都没有变动；模拟器编译的 Core 与配置就是 `adf0cdeef` 的内容。
- 配置 `DicePrototype/Assets/Game/Data/P0Config.json`（p1.1.6），SHA-256 `955ca77b73500a54122f4b2db676b79090080f57a44e9428adfec58a8bb7377f`。.NET SDK 10。
- 构建与原始输出在 `artifacts/cache/v116/w5c/`（不入库）：`binBefore` 是 `adf0cdeef` 经 `git archive` 导出到 `src_before/` 后构建的改动前模拟器。

## 2 提交

（见 §7 之后补全）

## 3 做法

### 3.1 参数与流程

- `run --endless`：对局到 `RunWon` 时，主线记录就此定下（终局的卡、等级、钻石、栏位都取 `RunWon` 时的，与不带 `--endless` 时相同）；先问 `GameSession.EnterEndlessError()`，可以进入就发 `EnterEndless`，之后照常打，到 `EndlessEnded` 结束。
  从进入起，`Runner` 的 `log` 指向无尽部分的记录（`EndlessLog.run`），主线记录不再被写；进入时那家店（第 24 关之后）记在 `EndlessLog.entryShop`。
- `--endless-max-groups <n>`（缺省 30，1–999）：第 n + 1 组第 1 关的关卡预览处停下，`endlessCapped = true`、`stopReason = "capped"`，计入顶层 `errors`（另有 `mainLineErrors`、`endlessErrors`），退出码 1。不是悄悄截断（方案 §14）。
- 不能进入（`EnterEndlessError()` 不为空，例如 T-02 没有永久骰）：记 `refusal`，不算错误，汇总单列。
- 无尽部分抛出的异常记在 `EndlessLog.error`（主线照旧算这一局），计入错误。

### 3.2 关卡读取

`Runner.cs`、`Fast.cs` 不再按下标读 `cfg.stages`、不再自己算 `stageIndex / 3`，全部改走 `StageTable`。逐处清单见 §4。

无尽没有“最后一关”。机器人的估值里有一组量是“从下一关算起还剩几关、几家店、几个首领”（经济卡的收入年限、成长预估的视野、玻璃骰的存活、O05 / O08 / O10 的门槛）。
主线上它们以第 24 关为终点；无尽里改为以“下一关之后第 6 关”为终点（`Runner.HorizonEnd`、`StagesLeft`、`EndlessStagesAhead = 6`），其余算法不变：例如首领数 = 终点之前、本身之后有商店的首领关数，
与主线不数第 24 关的做法一致。6 关 = 两组，等于主线成长预估的视野（`GrowthHorizon = 6`）。主线上这些量与改动前逐一相同（W5C-2 逐局核对）。

### 3.3 机器人的无尽打法（§5 详述）

### 3.4 快速计分

`Fast.cs` 本来就按附魔列表读：每个来源的 `AbilitySource.HasEnchantment`（列表）决定基础分附魔与加成附魔各计一次；投掷、提交、不占栏位由 `ControllerRules.RollBudget / SubmissionBudget / OrdinaryUsed` 按卡计（每张卡每种一次）。
所以一张卡 2–5 个附魔时与规则核心一致，不需要改；`verify` 的新覆盖（§3.5）证实了这一点。唯一改的是 `Build.From` 读“这一关是不是首领关、目标多少”：主线上仍停在第 24 关，无尽里读无尽关本身（`Build.StageIndexAhead`）。
改之前它把无尽关夹到第 24 关（首领），会让无尽普通关的计划按首领关算 C130，与会话不一致。

### 3.5 `verify`

三分之一的样例是“无尽样例”：每张卡一半的概率换成 2 到它允许的全部种类（`ControllerRules.AllowedEnchantments`：计分卡 5 种，25 张不计分的卡 3 种）、次序随机。这部分抽取用单独的随机流（种子 9117），其余抽取一个不少、次序不变。
新增 15 条 `v116 endless enchantments:` 覆盖条目，任何一条为 0 即失败（README 有清单）。

### 3.6 状态复用

见 §6。

### 3.7 输出

见 README。“实力”沿用现有口径：机器人进关时的估计 `StageLog.power`（每手均分 × 提交次数，带本关减益，不预支成长），“实力 ÷ 目标”= `power / target`（`target` 是实际打的目标）。

### 3.8 B11

见 README 与 `B11Log`。去掉附魔时：全部卡都留着（原来不占栏位的卡也留着，即使放不下）；投掷、提交次数、容量由规则核心按去掉附魔后的卡重算；空栏位按 `max(0, 栏位 − 占用)`，所以留白、C48 读到的空栏位可能变成 0。
这样量到的是“附魔带来的计分（基础分、加成）+ 次数（投掷、提交）+ 空栏位读数”的贡献，不含“不占栏位让构筑多带一张卡”的价值（那张卡仍然在）。

## 4 查过的读取点

按任务书查了 `Runner.cs`、`Fast.cs`、`Program.cs`、`Combos.cs`、`Diamond.cs`（以及 `ConfigValidationRelaxed.cs`）里所有读 `cfg.stages`、`stages.Length`、`StageNormalTarget` / `StageRiskTarget`、`stageIndex / 3`、
“第 24 关 / 最后一关 / 还剩几关”的地方，以及读阶段 `RunWon` / `RunFailed` 的地方。M3_NOTES §5 列的是界面的同类位置，查法相同（按下标读关卡表、按 `stages.Length / 3` 数周期、把下一关越过 24 当成没有下一关）。
行号是改动前（`adf0cdeef`）的。

### 4.1 改了的

| 位置（改动前行号） | 原来 | 现在 | 无尽里原来会怎样 |
| --- | --- | --- | --- |
| `Runner.cs` `PlayRun` 的 `RunWon`（424） | 返回，`reached = cfg.stages.Length` | `reached = StageTable.MainStageCount`；带 `--endless` 时主线记录就此定下，问 `EnterEndlessError()`、发 `EnterEndless`，接着打 | 不进入无尽 |
| `Runner.cs` `PlayRun` 的阶段分派（429） | 不认识 `EndlessEnded` | 认：记止步并结束 | 抛“Unexpected phase” |
| `Runner.cs` `RunFailed`（428） | `cfg.stages[s.stage.stageIndex].stageKind` | `StageTable.At(...)` | 无尽不会到 `RunFailed`（会话在无尽里止步为 `EndlessEnded`），只是统一入口 |
| `Runner.cs` `--dump-states` 的“进入最后一关”（415） | `cfg.stages.Length - 1` | `StageTable.FinalMainIndex(cfg)` | 同值，只是统一入口 |
| `Runner.cs` `Send` 的钻石升级记录（298） | `cycle = stageIndex / 3 + 1` | `StageTable.CycleOf` | 同值（无尽第 c 组是第 8 + c 周期，进入时那家店是第 8 周期），统一入口 |
| `Runner.cs` `Preview`（658、665、699） | `cfg.stages[index]`、`cfg.StageNormalTarget`、`cfg.StageRiskTarget` | `StageTable.At`、`NormalTarget`、`RiskTarget`；每关记录多 `endlessStage`、`endlessGroup` | 越界 |
| `Runner.cs` `Shop`（1533–1534） | `cfg.stages[nextIndex]`、`cfg.StageNormalTarget(…, nextIndex)` | `StageTable.At`、`NormalTarget` | 进入时那家店（下一关是第 25 关）越界 |
| `Runner.cs` `StagesOfKind` / `BossesAhead`（1039、1041） | 数 `cfg.stages[i]` 到第 24 关 | 数 `StageTable.At(i)` 到 `HorizonEnd`（主线第 24 关；无尽下一关之后第 6 关） | 无尽里 0 个首领、0 个高压关 |
| `Runner.cs` `Project`（1050）、`PlanUpgrade` 玻璃骰（1772） | 视野 `min(cfg.stages.Length - nextIndex, …)` | `min(StagesLeft(nextIndex), …)` | 视野为负，成长与骰面不预估，玻璃骰的存活算错 |
| `Runner.cs` `ProjectedGrowth` C129（1134） | 首领数数到 `cfg.stages.Length - 1` | 到 `HorizonEnd - 1` | 0 |
| `Runner.cs` `Bonus`（1324、1349）、`EconomyValue`（1363） | `remaining = cfg.stages.Length - nextIndex`，C133 的高压关数到第 24 关 | `StagesLeft`、`HorizonEnd` | `remaining` 为负：经济卡全部估成负值 |
| `Runner.cs` `Evaluate` O05（1965） | `nextIndex < 14` | `StagesLeft(nextIndex) > 10`（主线上等价） | 同样不买（无尽视野 6 关） |
| `Runner.cs` `Evaluate` O08、O10（1969、1978） | `cfg.stages.Length - nextIndex` | `StagesLeft(nextIndex)` | O08 永远不买；O10 的估值为负 |
| `Runner.cs` `PrepareForBoss`（`--prepared`，1492） | `index >= cfg.stages.Length` 就返回，`cfg.stages[index]` | 无尽里看 `StageTable.At` | 无尽的首领不调序 |
| `Runner.cs` `RecordLab`（`--lab`，1502–1504） | `stageIndex / 3 + 1`、`cycle == cfg.stages.Length / 3`、按周期窗口取减益 | `StageTable.At` 的周期与 `mainFinal`；无尽首领取 `StageTable.EndlessModifierPool` | 无尽首领的对照池为空 |
| `Runner.cs` `Observe`（1020） | 本局的“习惯”只看 `log.stages` | 无尽里是主线各关 + 无尽各关 | 无尽里只剩先验 |
| `Fast.cs` `Build.From`（506–509） | `min(cfg.stages.Length - 1, …)` 后读 `cfg.stages[…]` 与 `cfg.StageNormalTarget` | `Build.StageIndexAhead`（主线停在第 24 关，无尽读无尽关）+ `StageTable.At` / `NormalTarget` | 无尽的普通关、高压关被当成首领关（C130 计划算错），目标读成第 24 关的 |
| `Program.cs` `Runs` | 错误数 = 主线出错的局；退出码不看无尽 | 加无尽汇总；`errors` 含无尽的错误与打满上限；无尽的自检进退出码 | — |
| `ConfigValidationRelaxed.cs` | 不查 `endless` 一节 | 照抄真实的 `ValidateEndless`（只查结构：g > 1、q ≥ 1、0 < 普通比例 < 高压比例 < 1、保底段长 ≥ 1、排除名单合法） | 候选配置写坏了也照跑 |

### 4.2 查过、不用改的

| 位置 | 读的东西 | 为什么不改 |
| --- | --- | --- |
| `Runner.cs` `CheckQuotes`、`NoteDealtHand`、`UseStageItems`、`Select`、`SubmissionItems`、`Settle`、`TryUnlock` | 会话的当前关、当前一手、`EntryView()`、`InitialRolls` 等 | 读的是会话给的数，无尽里同样对 |
| `Runner.cs` `Shop` 里的本关首领 | `session.CycleView()` 的首领减益 | M3 的 T-11：无尽里周期面板显示下一关所在的组 |
| `Runner.cs` `CounterBoss`（贿赂 O09、破咒符 I08） | `session.PurchaseError(offer)`、货架上有没有 | 会话决定无尽里能不能上架、能不能买（10.3-c、A24：一轮最后一组没有可换的减益时既不上架也不能买）；机器人照常判断“减益伤多少” |
| `Runner.cs` `Evaluate` 的服务（O11 附魔台） | `session.PurchaseError` | 会话决定 O11 在无尽里对“还缺被允许种类的卡”可用（11-d）；估值见 §5 |
| `Runner.cs` `Evaluate` 的钻石升级（L7） | 会话给出的选项（一星卡） | 无尽里的权重与每 3 个首领的保底在会话的组计划里（10.3-d、10.3-e）；机器人照常估每个选项 |
| `Runner.cs` `log.lootPlan` | `state.cycles`（8 个主线周期） | 主线的计划；无尽各组的计划另记在 `EndlessLog.groupPlan` |
| `Runner.cs` `Snap`、`GrowthShares`、`BossLoss`、`BestOrderAgainst`、`OptimizeMimic`、`KeepAltarRight`、`ItemValue`、`--grant` | 不读关卡表 | — |
| `Fast.cs` 计分（`Score`）、`Params` | 卡的参数；附魔按列表读 | §3.4 |
| `Program.cs` `Target(stageIndex)`、`Probe`（第 1–4 关）、`scen` 的 `stageReached`、`cards` | 主线 24 关的目标 | 分析命令，从手搭的状态出发，不开局、不进无尽 |
| `Program.cs` `Runs` 的逐关表、死亡分布、四关一段、最后一关、`summary.targets` | `cfg.stages`（24 关） | 汇总的是主线：`logs[].stages` 只有主线各关（无尽各关在 `logs[].endless.run.stages`），`reached` 是主线的关；与改动前相同 |
| `Program.cs` `Trace` | 终局阶段 `RunWon` / `RunFailed` | `--endless` 只给 `run`（`trace` 给了就报错退出），所以 `trace` 不会进无尽；见 §9 |
| `Program.cs` `verify` 的关卡类型 | 随机抽的 `stageKind` | 不读关卡表 |
| `Combos.cs` 第 340、602 行 | 按编号找主线关、按主线目标数“能打到第几关” | `combos` 分析命令，只看主线 |
| `Diamond.cs` | `run --dump-states` 的状态（第 24 关预览），`ctx` 给定首领关 | 状态在主线上；`Build.From` 的改动只在无尽里不同 |
| `ConfigValidationRelaxed.cs` 对关卡表本身的循环 | `stages.Length`、`stages[i]` | 校验的是表（24 行），与 M3 对真实校验的处理相同 |

`tests/test_v116_balance_sim.py` 把这一节钉成静态检查：`Runner.cs`、`Fast.cs` 里没有 `cfg.stages`、没有 `stageIndex / 3`，`cfg.StageNormalTarget` / `StageRiskTarget` 只在 B(0) 那一行；
`Program.cs`、`Combos.cs` 里读 `cfg.stages` 的行只是上表列的那几处；替身的 `ValidateEndless` 与真实文件逐字相同。

## 5 机器人的无尽打法

- **整体**：沿用主线的打法与全部启发式，没有为无尽另写策略。进关、高压挑战（安全实力 ≥ 1.3 × 加码目标才接）、首领前用破咒符或贿赂、商店估值、钻石升级、出售、调序都与主线同一套代码。
- **还剩几关**：§3.2。经济卡（存钱罐、铁饭碗、以战养战……）在进入时那家店里重新变得有价值（主线最后几家店里它们接近 0），之后每家店都按“还有 6 关”估。
- **贿赂首领（O09）**：会话决定。无尽里 O09 只在下一关所在组的本轮还有未占用的减益时上架、可买（一轮 30 组的最后一组没有可换的就不上架）；机器人只在货架上有、会话不拒绝时考虑，判断照旧（减益夺走 ≥ 30% 实力且首领是下一关、安全实力不到 1.5 倍目标，或夺走 ≥ 50%）。
- **附魔台（O11）与点化（C114）**：会话决定对象与抽法（11-d：无尽里还缺被允许种类的卡也是对象，先等概率抽卡，再按附魔台权重在缺的种类里抽）。机器人的估值**沿用现有启发式**：O11 固定 0.14（加上栏位满时 0.11），至少 3 张卡才考虑；
  点化每个首领 0.15。没有改成按实力估值，理由：附魔的种类与落在哪张卡都是随机的，按实力估要对每张候选卡 × 每种缺的附魔各估一次（最多 50 次实力估计）再按权重平均，而主线上 O11 与点化本来就用这个启发式，无尽里同一服务手感一致更重要；
  多附魔对计分的效果由快速计分器如实计入（§3.4），所以附魔一旦落下，之后的每个决定都看得见它。偏差方向：带满附魔的卡越多，O11 的真实期望越低（只能落在还缺附魔的卡上），机器人会略高估它。
- **钻石升级（L7）**：会话按无尽规则排（权重 15、不与上一份同种、每 3 个首领一段的保底），机器人照常对每个一星选项估“升成钻石后的构筑”，与折现比较。
- **合成**：与主线相同（会话做，机器人估“合成后的构筑”）。

## 6 状态复用的做法与限制

- **存**：`run --dump-won <目录>`（带不带 `--endless` 都可以）在 `RunWon`、发 `EnterEndless` 之前写 `won_<种子>.json`（`WonState`，每个约 0.1 MB）：
  - `state`：完整 `RunState`，去掉命令回执、上一条命令的效果与随机记录（与 `--dump-states` 相同的去法；没有规则读它们，会话校验照样通过；回执是“同一命令编号不重复执行”用的，命令编号由下一条接着数，不会撞上）；
  - `bot`（`BotMemory`）：机器人在 `RunState` 之外、会影响以后决定的内存，逐项查过 `Runner` 的每个字段：命令计数 `seq`（命令编号）、`strong` 与 `cheap` 两个规划器的随机流（`strong.rng` 决定每手怎么锁骰，跨关累积；`cheap` 每次实力估计都重设种子，存它只是保险）、
    钻石卡的来历（只影响输出）、最后记下的一手、本次的开关（`--weak`、`--prepared`、`--lab`、`--no-diamond-pick`、`--persona`、`--grant`）与人格脚本是否仍生效。`powerSeed` 由种子算出。
    其余字段不用存：实力缓存与统计缓存在每家店开头清空（进入无尽后的第一件事就是开店），本店已付价格、贿赂估计、`hab` 等在每家店里重算；
  - `main`：主线的整局记录。商店估值读的“习惯”（每关提交次数、剩余提交、买卖与道具次数、高压接受率、破纪录率……）来自本局已打各关的记录，无尽里接着用，所以必须一起存；
  - `configSha256`（配置文件字节）与 `configShaWithoutEndless`（§README：删掉顶层 `endless`、成员按序号排序、去空白后的 SHA-256）。
- **接着打**：`endless --states <目录>` 对每个文件重建会话（`new GameSession(cfg, …, state)`，经会话校验）、恢复机器人的内存，再走与 `run --endless` 完全相同的 `BeginEndless` 与对局循环。
  同一配置下逐局与 `run --endless` 相同（W5C-4，结果见 §7）。
- **配置检查**：去掉 `endless` 后的散列与文件里的不同就整批拒绝（退出码 2）；相同而字节不同（只改了 `endless`）就接受并在屏幕上写明。一个目录只能是一个难度、一个骰组、一组开关；这些都从文件里取，命令行给了就拒绝。
- **限制**：
  - 散列是按配置的 JSON 文本算的（数字照原文）：同一个数换一种写法（`1.5` 写成 `1.50`）也算“别处不同”而被拒绝。只会多拒绝，不会漏放。
  - 存的是当时这一版模拟器的机器人内存；模拟器的机器人代码改了（估值、规划器）之后，旧文件接着打出来的结果与重新整局跑的不同。`WonState.format = 1`，以后改格式要加版本。
  - 主线的整局记录随文件存下，`endless` 命令的输出里 `logs[]` 的主线部分是存时的样子（`seconds` 为 0）。
  - 只存通关局：没通关的局不进无尽，不需要。

## 6.1 主线 → 无尽的估值时间线（给校准看数据用）

进入时那家店之前测 B11 的“通关状态”；每个无尽关的“实力 ÷ 目标”是进关时（买完东西之后）的估计；“止步状态”是止步那一关进关时的状态。

## 7 验收

## 8 规则核心、会话与规格的对照

## 9 已知局限与留给后面的事
