# V1.1.6 W5C 说明：模拟器支持无尽模式（`--endless`）、通关状态复用、B10 与 B11 的量

任务书：[briefs/W5C_SIM_ENDLESS.md](briefs/W5C_SIM_ENDLESS.md)。规则依据：[RULES_DELTA.md](RULES_DELTA.md) §10、§11（尤其 11-d）、12-c、12-f，13.1 的 A11–A14、A20、A24、A25、A31；
[M3_NOTES.md](M3_NOTES.md)（§2 做法、§3 读法、**§6 是写给本包的清单**）；[DEV_PLAN.md](DEV_PLAN.md) §6、§10 的 B10、B11、§14。
工具说明在 `tools/balance_sim/README.md` 的“p1.1.6 无尽模式（W5C）”一节。

状态：W5C-1 至 W5C-6 都已实跑并通过（§7）。没有做的与已知局限在 §9。

## 1 输入版本

- 分支 `codex/v1.1.6`，开工时 HEAD `adf0cdeef`（任务书提交）。本包期间 `DicePrototype/**`、配置、生成器、规格都没有变动；模拟器编译的 Core 与配置就是 `adf0cdeef` 的内容。
- 配置 `DicePrototype/Assets/Game/Data/P0Config.json`（p1.1.6），SHA-256 `955ca77b73500a54122f4b2db676b79090080f57a44e9428adfec58a8bb7377f`。.NET SDK 10。
- 构建与原始输出在 `artifacts/cache/v116/w5c/`（不入库）：`binBefore` 是 `adf0cdeef` 经 `git archive` 导出到 `src_before/` 后构建的改动前模拟器。

## 2 提交

| 提交 | 内容 |
| --- | --- |
| `17c66b941` | `run --endless`、`--endless-max-groups`、`--dump-won`、`endless` 命令；`Runner.cs` / `Fast.cs` 的关卡读取改走 `StageTable`，无尽里的“还剩几关”；每关的目标与数值自检；B11；`verify` 的多附魔样例与 15 条覆盖；README；`tests/test_v116_balance_sim.py` 的无尽检查 |
| `a74e116fc` | 无尽记录的字段改用任务书的名字（`endlessGroupsCleared` 等）并加 `powerOverTarget`、`diamondPicks`、`mergedCards`；替身照抄真实的 `ValidateEndless`；`b11check`；本文第一稿。**§7 的全部运行用这个提交的构建** |
| `d63e17be1` | 32 局以内每组开始时打印一行进度、`endless` 命令输出顶层的 `errors`（只是输出）；README 与本文的测量结果 |
| 之后一个提交 | 本文 §7 补完（W5C-4 的一档对照、主线不同的配置被拒、不设上限的 growth100 = 150 一次）（只有文档） |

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

### 3.3 机器人

沿用主线的打法；贿赂、附魔台与点化的对象、钻石升级的排期都由会话决定；附魔台与点化的估值沿用现有启发式。详见 §5。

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
  - `configSha256`（配置文件字节的 SHA-256）与 `configShaWithoutEndless`（`Program.ConfigHashWithoutEndless`：把配置 JSON 解析后删掉顶层 `endless`，各对象的成员按序号排序、去掉空白、数字照原文写，再取 SHA-256）。
- **接着打**：`endless --states <目录>` 对每个文件重建会话（`new GameSession(cfg, …, state)`，经会话校验）、恢复机器人的内存，再走与 `run --endless` 完全相同的 `BeginEndless` 与对局循环。
  同一配置下逐局与 `run --endless` 相同（W5C-4，结果见 §7）。
- **配置检查**：去掉 `endless` 后的散列与文件里的不同就整批拒绝（退出码 2）；相同而字节不同（只改了 `endless`）就接受并在屏幕上写明。一个目录只能是一个难度、一个骰组、一组开关；这些都从文件里取，命令行给了就拒绝。
- **限制**：
  - 散列是按配置的 JSON 文本算的（数字照原文）：同一个数换一种写法（`1.5` 写成 `1.50`）也算“别处不同”而被拒绝。只会多拒绝，不会漏放。
  - 存的是当时这一版模拟器的机器人内存；模拟器的机器人代码改了（估值、规划器）之后，旧文件接着打出来的结果与重新整局跑的不同。`WonState.format = 1`，以后改格式要加版本。
  - 主线的整局记录随文件存下，`endless` 命令的输出里 `logs[]` 的主线部分是存时的样子（`seconds` 为 0）。
  - 只存通关局：没通关的局不进无尽，不需要。

时间线（看数据时用）：`RunWon` → 量 B11 的“通关状态” → `EnterEndless` → 进入时那家店（`entryShop`）→ 无尽第 1 关的预览（目标自检、记“实力 ÷ 目标”）→ ……→ 止步那一关的预览（B11 的“止步状态”）→ `EndlessEnded`（记止步时的卡与金币）。

## 7 验收（本机，2026-12-16；原始输出与核对脚本在 `artifacts/cache/v116/w5c/`，都没有入库）

构建（都在 `artifacts/cache/v116/w5c/`，配置 SHA-256 `955ca77b…8bb7377f`）：

| 构建 | 来源 | `BalanceSim.dll` SHA-256 |
| --- | --- | --- |
| `binBefore` | `adf0cdeef`（开工时，改动前的模拟器），`git archive` 到 `src_before/` 构建 | `62FD3131…80749311` |
| `bin` | `a74e116fc`（本包第 2 个提交）。下表的全部运行都用它，经 `runq.ps1` 依次跑（每次 4 线程） | `45D1D9A0…C65F4975` |

`a74e116fc` 之后的代码提交只加了两样输出：32 局以内每组开始时打印一行进度、`endless` 命令输出顶层的 `errors`（§2）；对局、计分、估值、状态文件都没有变。

核对脚本（本包写的，不读模拟器的汇总，只读每局记录）：`compare_runs.py`（逐局比较两份输出，去掉耗时；`--drop-new` 再去掉本包新加的字段，`--main-only` 只比主线，`--endless-only` 只比无尽部分）、
`check_endless.py`（逐局核对无尽记录：字段齐全、数之间互相一致、自检为 0、没有负数或非有限数；每个无尽关的普通目标与实际打的目标用 Python 按 10.2 精确分数重算；组计划按 10.3 核对）、`make_cfgs.py`（W5C-4 的两份配置）。

| 编号 | 结果 |
| --- | --- |
| W5C-1 | **通过。** `verify --n 400000`（`bin`，约 3 分钟）：不一致 0，最大相对误差 9.40e-15；C53 期望 7 个构筑、1,071 个冻结结果 0 不一致；“coverage: OK”，缺口 0，退出码 0。`v116` 条目 192 条（W5B 的 177 条加本包 15 条），全部大于 0；本包的 15 条最少的是“沉默下带四五个”3,128、“不占栏位在第 3–5 位时留白或 C48 触发”8,113、“被禁用的卡带四五个”6,448，其余都在 10,000 以上（计分卡 4 个、5 个且触发各约 49,000）。全表最少的仍是 W5A 的“钻石状元插金花的加强档”17 |
| W5C-2 | **通过。** 三档、种子 5000–5015、4 线程。`binBefore` 不带参数（`before_D3`）、`bin` 不带参数（`after_D3`）、`bin` 带 `--endless --dump-won`（`endless_D3`）三份：改动前 对 改动后（`--drop-new`）16 局 0 局不同；改动后不带 对 带 `--endless` 的主线部分（`--main-only`，含本包新字段）16 局 0 局不同；改动前 对 带 `--endless`（`--drop-new`）16 局 0 局不同。通关 4 / 4 / 4，规划自检 498 次预测 0 误判，被拒命令、预告不一致、每手投掷不一致都是 0 |
| W5C-3 | **通过。** `run --endless --dump-won`，一档、三档各 16 局（种子 5000–5015，4 线程；一档 1,725 秒、三档 2,577 秒）：通关 9 / 4，**全部进入无尽并打到止步**（没有拒绝进入，没有打满上限），顶层 `errors` 0，退出码 0。无尽部分：被拒命令（可选与商店）0、预告不一致 0、每手投掷不一致 0（765 手）、计划自检 453 次预测 0 误判、目标自检 292 关 0 不一致（每关对照会话、`StageTable.EndlessTargets` 与模拟器自己的算法）、负数或非有限数 0。`check_endless.py`：两份都“OK”：字段齐全（任务书列的每一项），`endlessStoppedAt = endlessStagesCleared + 1`、`endlessGroupsCleared = endlessStagesCleared ÷ 3`、每个无尽关一条“实力 ÷ 目标”与一次目标自检、止步时的附魔数与终局构筑一致；**292 个无尽关的普通目标与实际打的目标全部等于 Python 按 10.2 精确分数重算的值**（任务书要的是前 3 组：三档 36 关、一档 81 关；其余各组也核了）；组计划合 10.3（池、一轮不重复、奖励不连续同种、每 3 组有钻石升级、首领关遇到的就是计划的减益） |
| W5C-4 | **通过。** 同一配置：`endless --states won_D3` / `won_D1`（W5C-3 存下的 4 + 9 个状态）与 W5C-3 的 `run --endless` 逐局比较无尽部分（`--endless-only`，去掉耗时）：三档 4 局 0 局不同、一档 9 局 0 局不同（止步组数、关数、原因、每关记录、B11、自检逐项相同）；`check_endless.py` 两份都“OK”。另外：不带 `--endless`、只带 `--dump-won` 存下的一档种子 5000–5003 的状态，与带 `--endless` 时存下的逐个相同（去掉耗时），从其中两个（5000、5001）接着打的无尽部分也与 W5C-3 相同。**主线不同的配置被拒绝**：`cfg/main_changed.json`（只把 `initialGold` 加 1，`endless` 不动）→ “refused … differs outside its `endless` block”，退出码 2，什么都没跑（`runq.ps1` 的 `reuse_D3_mainchanged` 一步：对 `won_D3` 的 4 个状态整批拒绝，屏幕写出两个散列——存时 `348b7d55…`、给的 `42c88a02…`——没有写输出文件；冒烟时在 `out/try_won` 上同样被拒）。**只改 `endless` 的配置被接受**：`cfg/endless_g150.json`（只把 `growth100` 从 200 改成 150，由 Python 重新写出，字节与原文件不同）→ “differs only in `endless`”，去掉 `endless` 后的散列与原配置相同（`348b7d55…`）。三档 4 局（为省时间加了 `--endless-max-groups 3`，3 局打满上限、按错误报告、退出码 1，这是有意设的）：目标随之改变，第 1 组 2.1 亿 / 3.9 亿 / 5.2 亿 → 1.6 亿 / 2.9 亿 / 3.9 亿，第 2 组 4.6 亿 / 8.6 亿 / 11 亿 → 2.6 亿 / 4.8 亿 / 6.4 亿；32 个无尽关的目标全部等于 Python 按 growth100 = 150 重算的值。队列里另有一次不设上限的同一配置（`reuse_D3_g150`，缺省 30 组，约 32 分钟）：4 局都打到止步，没有打满上限、0 错误、退出码 0，打完的组数 1、8、9、11（同一批状态在 growth100 = 200 下是 3、4、7、8），98 个无尽关的目标全部等于 Python 按 growth100 = 150 重算的值，自检全 0 |
| W5C-5 | **通过。** 两处的附魔贡献在 W5C-3 的输出里（每局 `endless.b11`，汇总 `endless.b11`）：去掉全部附魔后的实力 ÷ 原实力，一档 9 局通关时中位 0.69（最低 0.35、最高 0.93）、止步时 0.45（0.28–0.71）；三档 4 局通关时 0.52（0.15–0.58）、止步时 0.41（0.33–0.47）。附魔贡献（1 − 比值）从通关到止步的增量中位一档 +0.10、三档 +0.17（个别局为负：通关时附魔已很重要、无尽里又加了别的来源）。**手算核对**（`b11check --states won_D3 --seed 5000`，构筑里没有 C53、C137）：同一批 256 手模拟手，每一手按手牌造 `SubmissionSnapshot` 交给规则核心 `ScoreCalculator.Evaluate` 重新计分，提交次数、投掷次数、容量问 `ControllerRules`：四个实力（通关 / 止步 × 原样 / 去掉附魔）与快速估计及记录里的数全部相同（每手最大相对差 2.9e-16，0 手不同），次数与容量全部相同（通关：提交 5 → 3、投掷 4 → 3；止步：提交 5 → 2、投掷 6 → 3）；比值 0.5249 与 0.3311 两边一致。冒烟时另在 5015 上用开发构建跑过一次，同样全部一致 |
| W5C-6 | **通过。** `python -m unittest tests.test_v116_balance_sim tests.test_opening_dp tests.test_v116_config tests.test_v116_golden`：48 项全过（W5B 的 42 项加本包 6 项：`Runner.cs` / `Fast.cs` 不按下标读关卡表、`Program.cs` / `Combos.cs` 只在列明的地方读、无尽有会报错的组数上限、`endless` 命令按去掉 `endless` 的散列拒绝、替身的 `ValidateEndless` 与真实文件相同、`verify` 覆盖 2–5 个附魔）；`tools/balance_sim/test_v11_report_tables.py`：4 项全过。Python 全套没有跑（本包只改了 `tests/test_v116_balance_sim.py`）。README 的“p1.1.6 无尽模式（W5C）”一节与本文已写完 |

## 7.1 给无尽校准（W6 的无尽部分）的命令

```powershell
# 1. 构建（自己的输出目录）
dotnet build tools/balance_sim/BalanceSim.csproj -c Release -o artifacts/cache/v116/w6/binF
$sim = "artifacts/cache/v116/w6/binF/BalanceSim.dll"
# 2. 每档存一次通关局（主线与不带 --dump-won 时逐局相同；一档约 50%、三档约 30% 通关，要 >= 300 个通关局：一档约 600 个种子、三档约 1,000 个）
dotnet $sim run --dump-won artifacts/cache/v116/w6/won_D1 --first 5000 --seeds 600 --threads 10 --difficulty D1 --out artifacts/cache/v116/w6/out/won_D1.json --log artifacts/cache/v116/w6/out/won_D1.log
dotnet $sim run --dump-won artifacts/cache/v116/w6/won_D3 --first 5000 --seeds 1000 --threads 10 --difficulty D3 --out artifacts/cache/v116/w6/out/won_D3.json --log artifacts/cache/v116/w6/out/won_D3.log
# 3. 每个无尽候选：只改 endless 一节的配置副本（其余不同会被整批拒绝），从存下的通关局接着打
dotnet $sim endless --states artifacts/cache/v116/w6/won_D1 --config <候选>.json --threads 10 --out artifacts/cache/v116/w6/out/endless_<候选>_D1.json --log artifacts/cache/v116/w6/out/endless_<候选>_D1.log
dotnet $sim endless --states artifacts/cache/v116/w6/won_D3 --config <候选>.json --threads 10 --out artifacts/cache/v116/w6/out/endless_<候选>_D3.json --log artifacts/cache/v116/w6/out/endless_<候选>_D3.log
```

- 读输出的 `endless`：B10 = `groupsCleared.median / p90 / max`、`group1PassPct`（还有 `byGroup`、`histogram`）；B11 = `b11.bareOverFullAtWin / AtStop`、`enchantShareGain`，`enchantmentsPerCardAtStop`；`capped` 与 `errors` 应为 0。
- 改 `endless` 的副本可以照 `artifacts/cache/v116/w5c/make_cfgs.py` 的写法（`json.load` 后只改 `endless`，再 `json.dump`）。替身会按真实的 `ValidateEndless` 查结构（g > 1、q ≥ 1、0 < 普通比例 < 高压比例 < 1）。
- 时间：按冒烟，每个通关局的无尽部分 2–30 分钟（打得越远越慢，§9），300 个通关局在 10 线程下约 1–2 小时一档一个候选。打满上限（缺省 30 组）的局按错误报告，若候选曲线太松会出现，可以用 `--endless-max-groups` 改上限（仍按错误报告）。
- 也可以直接 `run --endless`（主线与无尽一起跑），结果与先存再接着打的相同（W5C-4），只是每个候选都要重跑主线。

## 8 规则核心、会话与规格的对照

模拟器编译的就是会话，所以这里核对的是“会话打出来的无尽与规则细则 §10、§11 一致”，用三条彼此独立的路径：

- **目标（10.2）**：每个无尽关的预览处，会话给的本关目标、周期面板上本组三关的普通 / 高压 / 高压挑战目标，与 `StageTable.EndlessTargets` 以及模拟器自己按 10.2-b–d 写的算法（`Runner.IndependentEndlessTargets`，不经 `StageTable`）对照，
  首领的目标百分比减益另乘。W5C-3 之后又用 Python（`artifacts/cache/v116/w5c/check_endless.py`，精确分数）把每关记录下来的普通目标与实际打的目标（带减益、带高压挑战）再算一遍。三处全部一致（§7）。
- **组计划（10.3）**：同一脚本核对每局的 `groupPlan`：减益都在去掉 B31 的池里、一轮之内不重复、奖励不与上一份同种（第 1 组对进入时那份）、每 3 组一段里都有钻石升级、每个无尽首领关实际遇到的减益就是计划里的。全部成立（§7）。
- **多附魔（11-b、11-d）**：`verify` 的新条目（§3.5）逐例对拍 0 差异；无尽对局里止步时有带 2–3 个附魔的卡（§7），每手的计划自检（真实得分与机器人预测）0 处误判。

**没有发现会话与规格不一致的地方。** 几处顺带确认的事：

- 所有通关局 `EnterEndlessError()` 都为空（没有一局通关时没有永久骰）。
- 无尽里的止步原因都是 `SubmissionsExhausted`；`NoDice`、`NoPermanentDice`（T-03）在冒烟里没有出现，所以止步在“过了关却没有永久骰”的下一关这条路径没有实测（会话测试覆盖了它）。
- 无尽里机器人估的“实力 ÷ 目标”中位数很高（D3 的 77 个无尽关里多在 5–40），止步时却只有 1.2–7：实力是“每手均分 × 提交次数”，无尽的构筑得分分布很偏（倍率连乘），均值远高于常见的一手。
  这是现有口径的性质，不是错误；B10 的校准看的是通过率，不是这个比值。

## 9 已知局限与留给后面的事

**机器人**

- “还剩几关”在无尽里固定为 6（§3.2）。它影响经济卡、成长卡、O08 / O10 的估值；换成 3 或 9 会怎样没有量过。真人玩家在无尽里大概更看重眼前（目标逐组翻倍），这个假设可能让机器人在无尽里多买了一点经济卡。
- 附魔台与点化沿用固定启发式（§5），多附魔的价值只在附魔落下之后才被看见。机器人不会为了凑满附魔去刷附魔台。
- 机器人不知道“本轮还剩哪些减益”，贿赂的判断与主线相同。

**量的口径**

- B11 的“去掉附魔”保留了全部卡（§3.8），所以不占栏位的“多带一张卡”的价值不在附魔贡献里。
- 汇总的中位数沿用模拟器其余汇总的取法（排序后第 ⌊n/2⌋ 个，偶数个时是较大的那个），九成位取最近秩。几百局时两种中位数的差可以忽略，小样本（如冒烟的 4 局）会偏高。
- 实力 ÷ 目标见 §8 的最后一条。

**速度**

- 无尽的关比主线慢得多：构筑到顶（8 颗骰、10 张卡）后每次实力估计约 0.1–0.26 秒，主线约 0.05 秒；冒烟里每个无尽关（含之前那家店）12–71 秒（4 线程、旁边两条队列各 10 线程时）。
  一个打完 8 组的通关局无尽部分约 30 分钟。B10 要的“一档、三档各 ≥ 300 个通关局”按冒烟的速度估：每档每个候选曲线约 300 × 300–600 秒 ÷ 线程数。所以先用 `run --dump-won` 存一次通关局，之后每个候选只跑 `endless`。
- 无尽对局越长，`RunState` 的命令回执越多（M3 §7 提过），`session.State` 每次克隆都更慢；`endless` 命令从去掉回执的状态出发，冒烟里同一局比 `run --endless` 快 7%。

**没有做的**

- `trace` 不支持 `--endless`（给了就报错退出）。方案 §9.6 的解压回放新路线“一局通关后进无尽打到失败”需要 `trace` 录 `EnterEndless`、重放器认 `EndlessEnded`，也需要界面能进入无尽（W7），留给 W9。
- 分析命令（`cards`、`scen`、`stack`、`combos`、`diamond`）没有按无尽扩展：它们从手搭的主线状态或第 24 关的状态出发。
- `calibrate.py` 不读无尽：无尽的量直接读输出 JSON 的 `endless` 汇总。
- 无尽校准本身（不在本包）。
