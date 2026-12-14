# V1.1.6 W5B 说明：模拟器支持起始骰组（`--start-set`）

任务书：[briefs/W5B_SIM_SETS.md](briefs/W5B_SIM_SETS.md)。规则依据：[RULES_DELTA.md](RULES_DELTA.md) §9、[M2_NOTES.md](M2_NOTES.md)（§7 是写给本包的清单）与会话代码
（`Core/Session/GameSession.cs` 的 `CreateRun`、`SetRollsDelta`、`InitialRollBudget`，`GameSession.Shop.cs` 的 O08 可买条件，`GameSession.Submission.cs` 解除减益时的投掷差）。
工具说明在 `tools/balance_sim/README.md` 的“p1.1.6 起始骰组（W5B）”一节。

状态：W5B-1 至 W5B-4 都已实跑并通过（§5）。没有做的东西列在 §7。协调者 2026-12-14 复跑后验收（§8）。

## 1 输入版本

- 分支 `codex/v1.1.6`，开工时 HEAD `913e6e73f`（任务书 `419566c34` 之后一个只改 STATE 的提交）。本包期间 `DicePrototype/**`、配置、规格都没有变动。
- 配置 `DicePrototype/Assets/Game/Data/P0Config.json`（p1.1.6）。.NET SDK 10.0.403。构建与原始输出在 `artifacts/cache/v116/w5b/`（不入库）。

## 2 提交

| 提交 | 内容 |
| --- | --- |
| `8cd7118fc` | 只让模拟器重新通过编译：M2 在 `ConfigValidation.cs` 加了五个骰组读取函数，会话调用它们，而模拟器编译的是替身 `ConfigValidationRelaxed.cs`，开工时的模拟器在 M2 的 Core 上编译不过（8 处 CS1061）。照抄这五个成员。**这个提交就是 W5B-2 的“改动前的模拟器”**（与 W5A 的做法相同） |
| `96c48f8f5` | `--start-set`；模拟器自己算的预算读本局骰组；每手自检；输出；`verify` 覆盖六个骰组；`calibrate.py` 显示骰组；`tests/test_v116_balance_sim.py` 的新测试 |
| `a4f136b5e` | 替身里骰组的结构校验（§3.5）；README 的 W5B 一节；本文第一稿。§5 里本包模拟器的全部运行用的是这个提交的构建（`bin`；对照用的另外三个构建见 §5），之后只改文档 |
| `d7b46ff95`、`5dfe9796f` 与之后的提交 | 本文与 README 的测量结果（只有文档） |

## 3 做法

### 3.1 参数

`run`、`trace` 接受 `--start-set <id>`。不写时 NewRun 不带骰组（会话开标准骰组，与 M2 之前的命令一样）；写了就带这个编号。编号必须是配置 `startingSets` 里的一个，否则打印认识的编号、退出码 2；
其他模式（`verify`、`cards`、`scen`、`stack`、`combos`、`probe`、`diamond`）给了它也退出码 2：它们不经 NewRun 开局（`cards`、`scen`、`stack`、`combos`、`probe` 从手搭的标准状态出发，`diamond` 读的状态文件自带骰组，`verify` 自己抽骰组）。
开局后核对会话开出的骰组与要求的一致。`--grant` 照常可以与它同时用（送卡加在骰组开局之后，会话按骰组的栏位校验状态）。

### 3.2 模拟器自己算的预算

模拟器不实现规则，只在三处自己调规则核心的预算函数、读配置的基础值；这三处都改成读本局骰组（`Build.SetRollsDelta(cfg, state)` = `cfg.StartingSet(state.startingSetId).rollsPerHandDelta`，
与 `GameSession.SetRollsDelta` 相同，没有骰组的状态算标准骰组）：

- `Fast.cs` `Build.From`：没有给定投掷次数时（商店估值、关前估值、`DisableRandomPerHand` 的平均、`diamond` 命令）`ControllerRules.RollBudget(..., setRollsDelta)`。
- `Runner.cs` `CheckQuotes`：关前预告的对照也传骰组的投掷（会话的 `InitialRolls` 传了；不传的话精兵骰组的每个首领关都会记一次预告不一致）。
- `Runner.cs` 过路费首领的金币预留：`过路费 × (基础投掷 − 1) × 提交次数`，基础投掷 = 3 + 骰组的投掷。

所以“精兵 +1、首领的固定投掷次数压过它、破咒符 / 替罪羊解除后还回来”与会话由同一个函数决定：`RollBudget` 遇到 `RollsFixed` 直接返回固定值；
减益解除后模拟器的 `StageCtx` 不再带减益，预算又是 3 + 附魔 + 骰组。关前带减益的预告（`session.InitialRolls`）本来就来自会话。

### 3.3 每手自检与输出

- 会话每发一手（`HandReady`，还没掷，还没用道具），机器人用 `Build.From(state, inStage)` 算自己的预算，与会话给的 `hand.rollsRemaining` 比；不同记入 `rollMismatch`（退出码 1）。
  这一手同时记进 `StageLog.handRolls`（会话给的次数、会话计入的投掷附魔数、本关道具加的次数、在场的减益与它的固定次数 / 增减、机器人的预算）。
- `run` 的输出见 README。W5B-3 的逐项核对（精兵每手、人海栏位、深蓝等级、阶梯开局卡、骰面）就读这些字段：`logs[].startDice / startCards / startColorLevels / startSlots / finalSlots / slotPurchases`、`stages[].handRolls`、`stages[].slots`。

### 3.4 `verify`

快速计分本身不认识骰组（规则核心的计分也不认识）：骰组只改变计分的输入。所以 `verify` 的做法是让随机状态里出现骰组会带来的输入，由原有的逐例对拍判定：

- 每例先用单独的随机流（种子 9116）抽一个骰组，`RunState.startingSetId` 设成它（`Build.From` 因此按它算投掷）。原有的抽取一个不少、顺序不变，只有三处的范围按骰组：
  颜色等级从骰组的起始等级抽到 12（深蓝的全蓝 2–12，其余 0–12 与原来相同）；栏位从骰组的起点抽到上限（人海 5–6，其余 5–7 与原来相同；原有的“六分之一为 0”保留）；
  剩余投掷 0 到 3 + 骰组的投掷（精兵 0–4，其余 0–3 与原来相同）。
- 一半的样例把前 min(骰子数, 骰组颗数) 颗骰子换成骰组印好的骰子（`DiceFactory.CreateFromSet`：骰组的点数与颜色、权重 1、无纹理、非黄金、非玻璃、永久）；其余骰子仍是原来的随机骰子（代表之后得到或改过的骰子）。
  这些样例里再各有一半：永久骰数取骰组的颗数（精兵 4、人海 6；宁缺毋滥、精兵简政读它）；骰组的开局卡按骰组给的样子插进卡列任意位置（阶梯的 C83：一星、无附魔、成长 0），并让朝上面的引导照“持有 C83”处理。
- 覆盖表新增 `v116 set ` 开头的条目（六个骰组每例都登记，所以没抽到的骰组也会显示为 0；任何一条为 0 即判失败）。条目是按配置推出来的，不写死骰组编号：
  印好的骰子被提交、全部印好的骰子都在（六个骰组）；提交了与标准骰同一面不同的面（赤红、深蓝、阶梯）；对面点数之和不是 7（阶梯）；起始颜色等级上计分、高于起始等级计分、只用骰组骰子凑成的颜色（深蓝）；
  开局卡与骰组骰子一起触发（阶梯）；剩余投掷等于骰组的预算（精兵 4）；宁缺毋滥与精兵简政读骰组的永久骰数（精兵、人海；人海 6 颗时精兵简政不给倍率，条目是“持有”）；在栏位上限、留白在栏位上限（人海 6）。

### 3.5 替身校验

`ConfigValidationRelaxed.cs` 照抄了五个骰组读取函数，`Validate()` 加了骰组的结构校验（照真实 `ValidateStartingSets`：六个编号按顺序、骰面合法、开局卡存在且不重复、颜色等级与栏位在一局的范围内、
标准骰组等于 `diceDefinition` × `initialDiceCount`；不查显示文字的长度）。候选配置改的只是目标，不受影响。

## 4 查过的读取点

按任务书的范围查了 `tools/balance_sim/*.cs` 里所有读 `initialDiceCount`、`totalRollsPerHand`、`initialControllerSlots`、`maxOrdinaryControllerSlots`、颜色等级、`diceDefinition`、
自己生成骰子（`DiceFactory.CreateStandard`）、调 `RollBudget` / `Capacity` / `SubmissionBudget` 的地方，以及新局命令。

### 4.1 改了的

| 位置 | 原来 | 现在 |
| --- | --- | --- |
| `Runner.cs` `PlayRun` 的 NewRun（任务书所说第 357 行） | 不带骰组 | 带 `--start-set`（不写时不带），开局后核对 |
| `Fast.cs` `Build.From` 的 `RollBudget`（任务书所说第 497 行） | 不传 `setRollsDelta` | 传本局骰组的投掷 |
| `Runner.cs` `CheckQuotes` 的 `RollBudget`（任务书所说第 711 行） | 同上 | 同上 |
| `Runner.cs` 过路费预留（任务书所说第 1521 行） | `cfg.totalRollsPerHand - 1` | 加骰组的投掷 |
| `Program.cs` `Verify` 的随机状态（任务书所说第 296 行一带） | 标准骰组的栏位范围、颜色等级 0–12、剩余投掷 0–3、只有随机骰子 | 见 §3.4 |
| `Runner.cs` 实力缓存的键 | 不含骰组 | 含骰组编号（一局只有一个骰组，只是保险） |
| `Program.cs` `Trace` | 文件头与 NewRun 一步只有难度 | 加 `startingSetId`，重放核对 |
| `ConfigValidationRelaxed.cs` | 没有骰组函数与校验 | §3.5 |

### 4.2 查过、不用改的

| 位置 | 读的东西 | 为什么不改 |
| --- | --- | --- |
| `Fast.cs` `Params`：`initialDice = c.initialDiceCount`（宁缺毋滥 C157 的快速计分） | 配置的 5 颗 | 规则细则 9.1-f：宁缺毋滥仍与配置的 5 颗比较（精兵开局读少 1 颗，×3；人海开局 6 颗不缺，只有底倍率 ×2）。规则核心 `ScoreCalculator` 也读 `cfg.initialDiceCount`；`verify` 的“宁缺毋滥读骰组的永久骰数”条目对拍了这一点 |
| `Program.cs` `Fresh()`（任务书所说第 90 行） | NewRun 不带骰组 | 只给分析模式（`cards`、`scen`、`stack`、`combos`、`probe`、`verify` 的基底）造起点状态；这些模式不接受 `--start-set`。`verify` 在它之上每例设骰组 |
| `Runner.cs` `AtStageStart`：雇佣兵 C136 的临时骰 `DiceFactory.CreateStandard` | 标准骰 | 9.1-d：对局中新得到的骰子照现行规则生成，与骰组无关（会话也用 `CreateStandard`） |
| `Program.cs` `Verify` 里骰组骰子之外的随机骰子、`scen` / `cards` / `stack` 的 `AddDice` 与 C136 场景、`Combos.cs` 的 `CreateStandard` 与 `ColorOfPip`（读 `diceDefinition`） | 标准骰 | 前者代表之后得到或改过的骰子（9.1-d）；后几处是手搭的标准场景，不开局 |
| `ConfigValidationRelaxed.cs` `ValidateFaces(DiceFactory.CreateStandard(...))` | 标准骰 | 只校验 `diceDefinition` 的面 |
| `Runner.cs` 商店里 O08（扩充栏位）的候选 | `s.controllerSlots`（状态）、`session.PurchaseError` | 不读配置的上限；会话按骰组上限决定上不上架、能不能买（9.1-g）。人海到 6 个栏位后货架上没有 O08 |
| `Runner.cs` C112 的空栏位、`fits`（买卡后是否放得下）、`Fast.cs` 的空栏位（C151、C48）、`Program.cs` 场景的 `controllerSlots = 7` | 状态里的栏位数 | 读的是本局实际的栏位；场景是手搭的 |
| 颜色等级（`Fast.cs` 的 `blueLv / redLv`、`Runner.cs` 的缓存键与 `Snap`、研习与升级的估值） | 状态里的等级；升级的上限 `cfg.maxColorLevel` | 没有任何地方假设起始等级；上限各骰组相同 |
| `Runner.cs` 局中决策（`Select`、`Decide`、过路费的可负担次数） | `hand.rollsRemaining`（会话） | 会话给的就是骰组的预算 |
| `Runner.cs` `Preview` 的首领预告上下文 | `session.InitialRolls`、`EffectiveCapacity`、`InitialSubmissions` | 会话的数，已含骰组 |
| `Runner.cs` `HandStats.RollsPerHand` 的 3、`DicePerHand` 的 4 | 没有模拟手牌时的先验 | 商店统计总是先模拟 32 手（`hands > 0`），先验用不到 |
| `Runner.cs` 道具与附魔的固定估值（I07“每手多 1 次”2.5、O11 的附魔期望） | 常数 | 不读基础投掷；实测的部分（带投掷附魔的卡的实力）经 `Build.From`，已含骰组 |
| `Combos.cs` `r.rolls = b.rollsPerHand` | `Build.From` | 搭配试算从 `Fresh()` 的标准状态与规格出发，不开局 |
| `Diamond.cs` | `Runner.MeasurePower` → `Build.From` | 读状态文件里的骰组（`run --dump-states` 写出的 `RunState` 带 `startingSetId`），不用改 |
| `cfg.submissionsPerStage`、`cfg.initialSubmitCapacity`、`maxSubmitCapacity`、`maxPermanentDice` | — | 9.1-b：各骰组相同 |

`tests/test_v116_balance_sim.py` 把这一节的结论钉成静态检查：模拟器里每一处 `RollBudget` 都传骰组的投掷；读 `totalRollsPerHand` 的行都加骰组的投掷；
不读配置的 `initialControllerSlots` / `maxOrdinaryControllerSlots`（`verify` 拿骰组与配置比较的那一行除外）；`initialDiceCount` 只在宁缺毋滥与 `verify` 的覆盖条目里读。

## 5 验收（本机，2026-12-14；原始输出在 `artifacts/cache/v116/w5b/out/`，比较与核对脚本在 `artifacts/cache/v116/w5b/`，都没有入库）

构建（都在 `artifacts/cache/v116/w5b/`，配置 SHA-256 `d1fd4fc5…4459377`，与 W5A 相同）：

| 构建 | 来源 | `BalanceSim.dll` SHA-256 |
| --- | --- | --- |
| `binBefore` | 提交 `8cd7118fc`（改动前的模拟器，只补了编译） | `1BF40121…8F26D06A` |
| `bin` | 提交 `a4f136b5e`（本包的最终代码；之后只改文档） | `49DFF325…9498B9` |
| `binPreM2` | `a2f8b1ef6`（M2 之前）的模拟器与 Core，`git archive` 到 `src_prem2/` 构建，对照用 | `677197CA…8B01E35` |
| `binMut` | 最终代码把 `Build.SetRollsDelta` 临时改成恒为 0（构建后 `git checkout --` 还原，没有提交），变异检查用 | `7A33EC26…49DB4FD1` |

| 编号 | 结果 |
| --- | --- |
| W5B-1 | **通过。** `verify --n 400000`（`bin`，177 秒）：不一致 0，最大相对误差 9.40e-15；C53 期望 7 个构筑、1,071 个冻结结果 0 不一致；“coverage: OK”，缺口 0，退出码 0。`v116` 条目 177 条（W5A 的 150 条加本包 27 条 `v116 set`），全部大于 0。本包的 27 条最少的是：人海“留白在栏位上限 6”468、人海“宁缺毋滥读 6 颗”611、精兵“宁缺毋滥读 4 颗”697、阶梯“开局卡 C83 与骰组骰子一起触发”708、精兵“精兵简政读 4 颗”882、人海“精兵简政读 6 颗”957；其余都在 2,600 以上（深蓝“全蓝在起始等级 2 计分”2,602，精兵“剩 4 次投掷”13,270）。全表最少的仍是 W5A 的条目（钻石状元插金花的加强档 17） |
| W5B-2 | **通过。** 三档、种子 5000–5015、4 线程。`binBefore` 不带参数、`bin` 不带参数、`bin` 带 `--start-set std` 三份逐局比较（脚本 `compare_runs.py`：每局记录的全部字段逐项比，只去掉耗时；与 `binBefore` 比时再去掉本包新加的字段）：不带参数 对 `std` 0 局不同（含新字段），改动前 对 不带参数 0 局不同，改动前 对 `std` 0 局不同；16 局、339 关，通关 10 / 10 / 10，规划自检 544 次预测 0 误判，被拒命令、预告不一致 0。新模拟器两份的每手自检：887 手 0 处不一致 |
| W5B-3 | **通过。** 六个骰组各三档 8 局（种子 5000–5007，`bin`，4 线程，每组 329–717 秒）：合计 48 局，0 个错误；规划自检 1,471 次预测 0 处误判；可选命令与商店命令被拒 0 条；关卡预告不一致 0 处；每手自检 2,444 手 0 处不一致。逐项核对用 `check_sets.py`（骰面按规则细则 9.2 的表另行写在脚本里，不读配置），六组全部“OK”，明细见下表 |
| W5B-4 | **通过。** `python -m unittest tests.test_v116_balance_sim tests.test_opening_dp tests.test_v116_config tests.test_v116_golden`：42 项全过（W5A 的 36 项加本包 6 项）；`tools/balance_sim/test_v11_report_tables.py`：4 项全过。`calibrate.py summary`（普通与 `--md`）在本包的标准、精兵、阶梯输出与改动前的输出上跑过，骰组显示正确（改动前的显示 `-`，Markdown 表里写成 `D3 elite`、`D3 ladder`）；`predict` 混用精兵与标准两份拟合时列出两者的骰组（只说明能跑）。Python 全套没有跑：本包只改了 `calibrate.py` 的显示与 `tests/test_v116_balance_sim.py`。README 与本文已写完 |

W5B-3 的逐项核对：

| 骰组 | 通关 / 到达关 | 核对 |
| --- | --- | --- |
| 标准 | 4 / 8（9、16、20、20、24×4） | 开局 5 颗 `1r2b3b4r5b6b`、无开局卡、颜色等级全 0、栏位 5；每手（无投掷类减益、无道具加次数）：投掷附魔 0 / 1 / 2 / 3 张时 3 / 4 / 5 / 6 次（308 / 80 / 20 / 4 手） |
| 赤红 | 5 / 8 | 开局 5 颗 `1r2r3b4r5b6b`（1、2、4 点红），与 9.2 一致；其余同标准 |
| 深蓝 | 5 / 8 | 开局 5 颗六面全蓝，8 局开局颜色等级都是全蓝 2 级（其余 0），之后每关进关时全蓝都不低于 2 |
| 阶梯 | 2 / 8（3、7、11、16、20、22、24×2） | 开局 5 颗依次 `1r1r2b2b3b3b`、`2b2b3b3b4r4r`、`3b3b4r4r5b5b`、`4r4r5b5b6b6b`、`1r2b3b4r5b6b`，与 9.2 一致；8 局开局都持有 C83（一星、无附魔） |
| 精兵 | 6 / 8 | 开局 4 颗标准骰；每手（无投掷类减益、无道具加次数）：投掷附魔 0 / 1 / 2 / 3 张时 **4 / 5 / 6 / 7** 次（293 / 82 / 45 / 4 手），全部比标准多 1；孤掷 B32（固定 2 次）下 2 次（4 手，骰组的 +1 被压过）；急行军 B09（−1）下 3 次（6 手）；道具加 1 次时 5、7 次 |
| 人海 | 2 / 8 | 开局 6 颗标准骰、栏位 5；8 局的栏位最多 6，扩充栏位每局买了 0、0、1、1、1、1、1、1 次（O08 合计 6 次，没有一局超过 1 次），终局栏位都等于 5 + 购买次数 |

每局记录里的骰组编号、开局骰子与卡、栏位都与命令一致（`check_sets.py` 逐局核对）。破咒符或替罪羊解除投掷类减益的情形在这 48 局里没有出现（解除的都是别的减益：例如精兵 5007 第 15 关 I08 解除 B29 前后都是 5 次），见下面的补充检查。

补充检查（任务书没有要求）：

- **与 M2 之前的模拟器相同**：`binPreM2`（`a2f8b1ef6` 的模拟器与 Core，即 W6 校准队列所用的那一版代码；不是 `binD` 本身）跑同一批 16 局，与本包 `--start-set std` 的 16 局逐局比较：0 局不同（去掉本包新加的字段），与 `binBefore` 也 0 局不同。
  所以在这批种子上，M2 的会话与本包的模拟器都没有改变标准骰组的对局，W6 用 M2 之前的模拟器校出来的主线曲线对标准骰组仍然适用（只是这 16 局的证据，不是 1,500 局）。
- **每手自检确实会报错**：`binMut`（`Build.SetRollsDelta` 恒为 0，即模拟器自己的预算不读骰组，相当于改动前）跑精兵 2 局（种子 5000–5001）：每手自检 88 手全部不一致（会话发 4 次、机器人按 3 次），关前预告不一致 12 处（“会话报 4 次、规则给 3 次”），退出码 1。
- **`trace --start-set ladder --seed 5000 --full`**：46 步全部被重放接受，重放开在阶梯骰组，每手自检 0 不一致（这一局死在第 3 关）。
- **解除减益之后**：为了让破咒符出现，精兵另跑 2 局并开局送两张破咒符（`--grant I08,I08`，种子 5002–5003，它们在冒烟里第 24 关是孤掷 B32；`--grant` 是测试开关，这两局不是测量）：0 错误、80 次预测 0 误判、每手自检 125 手 0 不一致。
  5002 第 21 关用破咒符解除了沉默 B06：解除前那一手 4 次（附魔被沉默，3 + 骰组 1），之后三手都是 5 次（3 + 附魔 1 + 骰组 1），机器人的预算每手都相同。
  孤掷 B32（固定次数）被解除的情形**仍然没有出现**（5003 第 24 关的孤掷没有用破咒符，两手都是 2 次）。它与沉默走同一条路径（解除后 `StageCtx` 与会话都不再带减益、`RollBudget` 重新加上骰组），但没有实测证据。

## 6 规则核心、会话与规格的对照

模拟器编译的是会话本身，所以这里核对的是“会话开出来的局与规则细则 9.2 的表一致”，由 W5B-3 的逐项核对完成（骰面按 9.2 另写，不读配置）：
六组的开局骰子、阶梯的开局卡、深蓝的颜色等级、精兵的每手投掷（含固定次数与 −1 的首领）、人海的栏位与 O08 次数都与规格一致。**没有发现会话与规格不一致的地方。**

几处顺带确认的事：

- 宁缺毋滥（9.1-f）：规则核心与快速计分都读配置的 5 颗，`verify` 里精兵 4 颗、人海 6 颗的样例与真实计分逐例一致。
- 精兵的 +1 与投掷附魔同样计（`RollBudget` 里与附魔相加），沉默只去掉附魔、不去掉骰组的（M2 的 R-14）：精兵冒烟里沉默首领（B06、B37）下的 13 手都是 4 次，其中 3 局（5001、5005、5007）进关时持有带投掷附魔的卡（C149；C100 与 C31；C111），会话计入的附魔为 0，机器人的预算也是 4。
- 任务书把 `red` 写作“赤焰”；规则细则与配置的 `displayName` 都是“赤红骰组”（暂名，CP1 定名）。本文与输出用编号 `red`。

## 7 已知局限与留给后面的事

- 无尽（`--endless`）不在本包（M3）。
- **机器人不会按骰组改变打法**：它照现有估值对待骰组给的骰子与开局卡。阶梯骰组 8 局里有 5 局在第 4–6 关之后的商店里就把开局的顺水推舟 C83 卖掉了（留到终局的 3 局里一局死在第 3 关），也不会刻意凑顺子；深蓝不会刻意留蓝。骰组校准（W6 第 3 步）的通关率受这一点影响，看结果时要考虑。
- W5B-3 的通关数每组只有 8 局，不是校准数据，不能拿来比较骰组强弱。
- 每手记录（`stages[].handRolls`）让 `run` 的 JSON 变大：每局约 55 手，每手 7 个字段；300 局约多 1.5 MB（估计，没有实测 300 局）。
- `verify` 里骰组的骰子是开局的样子（权重 1、无纹理、非黄金）；被改过的骰面由原有的随机骰子覆盖。
- 精兵骰组遇到孤掷 B32 时被破咒符或替罪羊解除、之后投掷回到 4 次，在整局里没有实测到（§5 补充检查）；会话一侧 M2 的会话测试覆盖了它（`V116StartingSetSessionTests` 里精兵在最终首领 B32 下 2 次、用破咒符后还回来的一例）。骰组校准的大样本里出现时，每手自检会核对。
- 构建与原始输出、`compare_runs.py`、`check_sets.py`、`runq.ps1` 都在 `artifacts/cache/v116/w5b/`，没有入库；`src_prem2/` 是 `a2f8b1ef6` 的源码拷贝，只为构建对照，可以删。
- `trace --start-set` 写出的非标准骰组记录，发行包的回放器（`PlayerVerification` 经界面点“新局”）现在开不出来：界面还没有骰组选择（W7）。`tools/replay_v115.py` 读 NewRun 时也不看骰组。标准骰组的记录不受影响（NewRun 一步多了 `"startingSetId": null`，回放器忽略不认识的字段）。
- 分析模式（`cards`、`scen`、`stack`、`combos`）没有按骰组扩展，只在标准状态上量。
- 每手自检与 `startingSet` 汇总是本包新加的，W6 正在跑的队列（`binD`）没有它们；`calibrate.py` 读旧输出时骰组显示 `-`。

## 8 协调者验收（2026-12-14）

审读了 `913e6e73f..bdf46f646` 的全部代码改动（`Fast.cs`、`Runner.cs`、`Program.cs`、替身、`calibrate.py`、测试），没有发现问题。`a4f136b5e` 之后只改了文档，核对过。

自己从 HEAD 重新构建（`dotnet build -c Release`，输出放在会话临时目录，不在 `w5b/` 与 `w6/`），4 线程复跑。核对脚本也是自己写的，没有用本包的 `compare_runs.py`、`check_sets.py`：

| 检查 | 结果 |
| --- | --- |
| `verify --n 400000` | 不一致 0，最大相对误差 9.40e-15；C53 期望 7 个构筑、1,071 个结果 0 不一致；“coverage: OK”。27 条 `v116 set` 条目全部大于 0 |
| 标准骰组 = W6 队列的实际输出 | 用 W6 的候选配置 `v116_r2.json`、三档、种子 5000–5007 跑 `--start-set std`。与 W6 队列用 `binD`（M2 之前的代码）实际跑出的 `r2_D3.json` 同种子 8 局逐局比较：去掉耗时与本包新字段后 0 局不同（140 关）。与不写参数的 8 局比较，含新字段也 0 局不同。所以 1,500 局确认虽然用的是旧构建，它校出的曲线对现在的代码一样适用（这 8 局的证据，加上本包 16 局与 M2 之前的模拟器的比较） |
| 五个骰组按规格逐项核对 | 赤红、深蓝、阶梯、精兵、人海各 4 局（二档、种子 6000–6003，与本包的种子不重叠），共 1,223 手。期望值按规则细则 9.2 写在脚本里，不读配置。逐项核对了开局骰面、开局卡（只有阶梯是 `C83`）、颜色等级（只有深蓝是全蓝 2，之后每关不低于 2）和开局栏位 5。栏位上限：人海 6，其余 7。人海扩充栏位每局最多 1 次，终局栏位 = 5 + 购买次数。每手投掷次数：没有减益和道具时是 3 + 附魔数 + 骰组（精兵 +1）；固定次数的首领下等于固定值。机器人自己的预算每手都与会话相同。六组全部通过；错误、被拒命令、预告不一致、误判都是 0 |
| Python | `tests.test_v116_balance_sim`、`test_opening_dp`、`test_v116_config`、`test_v116_golden` 共 42 项，`test_v11_report_tables` 4 项，全过 |

没有复跑变异检查（§5 的 `binMut`）。

对 §7 各条的处理：

- `8cd7118fc`（替身补五个骰组函数才能编译）：采纳。`test_every_member_of_the_real_file_that_compiled_code_uses_is_in_the_stand_in` 以后会提前报出同类问题。
- **机器人不按骰组改打法**：照现状校准。骰组校准（W6 第 3 步）先在定稿曲线上量六个骰组。如果阶梯的结果明显受“早早卖掉 C83”影响，再加一组不卖开局卡的对照，两组一起用来定补偿。不为此先改机器人。
- 非标准骰组的 trace 不能在发行包里回放：W7 做新局面板的骰组选择，W9 让 `replay_v115.py` 的后继脚本读 NewRun 的 `startingSetId`。
- 精兵遇孤掷被解除的情形没有实测：接受。会话测试覆盖了它；骰组校准的大样本里出现时，每手自检会核对。
- 分析模式不按骰组扩展：接受，校准用不到。
- 任务书把赤红写成“赤焰”：是任务书的笔误，已改正。
- `artifacts/cache/v116/w5b/src_prem2/` 留着，不影响任何东西（没有入库）。
