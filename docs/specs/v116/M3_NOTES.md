# V1.1.6 M3 说明：无尽模式与多附魔（规则核心、会话、正式记录）

任务书：[briefs/M3_ENDLESS.md](briefs/M3_ENDLESS.md)。规则依据：[RULES_DELTA.md](RULES_DELTA.md) §10、§11、12-c、12-f、13.1 的 A11–A14、A20、A24、A25；[开发方案](DEV_PLAN.md) §6、§10 的 E01–E09。改动过的既有测试代码列在 [TEST_CHANGES.md](TEST_CHANGES.md) §4 的 M3 一节。界面没有改动。

## 1 提交

| 提交 | 内容 |
| --- | --- |
| `ad40667fc` | 先于任何规则改动：三局脚本对局（种子 41 一档、43 五档打通第 24 关停在通关状态，41 那局开局持有 C112、C114、C116；种子 42 三档 11 关，含高压挑战与首领奖励）的全部回执、每条命令后的完整状态、周期面板、关卡预览、商店周期与报价，在 `4f23fdb5a`（W6 配置）的规则代码上录得三份摘要并钉住。会话宿主的可选第二参数（只跑名字含它的用例） |
| `2770326f4` | 关卡读取入口 `Core/Rules/StageTable.cs`；会话、校验、调试、`WindowCandidates` 改走它；主线逐字节不变（三份摘要不变） |
| `2304dd80c` | 无尽目标公式（规则核心）；`endlessTargets` 移出留给后续工作包的名单，100 条样例对拍；`Rules/V116EndlessRulesTests` |
| `8e8fe8daf` | 无尽流程：进入、组计划、贿赂首领、无尽结束、正式记录、存档校验、调试接口；会话测试 13 项、表现测试 3 项 |
| `5d671ca96` | 多附魔（11-d）：按模式的附魔上限、附魔台与点化在无尽里的对象与抽法；会话测试 5 项 |
| 之后的提交 | 本文与 TEST_CHANGES §4（只有文档） |

## 2 做法

- **关卡读取入口**（`StageTable`）：`At(cfg, index)` 给出 `StageSlot`（编号、类型、过关金币、高压挑战、所属周期、按周期取值时读的周期、是否主线最后一关、读的配置行、无尽序号与组号）；`NormalTarget`、`RiskTarget` 给目标；`MainStageCount`、`MainCycleCount`、`FinalMainIndex`、`IsMain`、`CycleOf`、`ConfigCycle` 代替各处的 `cfg.stages[...]`、`stages.Length / 3`。会话里读关卡的地方（`StageKind`、`StageTarget` 改为按位置、周期计划、`CycleView`、`EntryView`、`PrepareStagePreview`、`ChooseChallenge`、替罪羊的目标、结算的“最后一关”与奖励种类、`NullifyModifier`、商店周期、商店的奖励种类 `ShopLootKind`、O09 的可买与周期、存档校验的关卡身份 / 目标 / 类型 / 减益与计划 / 通关与商店阶段 / 周期数 / 起步补偿上限、调试场景）都改走它；周期计划经 `PlanOf(s, index)`。`ConfigValidation` 里对配置表本身的循环没有改（它校验的是表）。
- **无尽关卡**：第 24 关之后位置 24 + n − 1 是无尽第 n 关，编号 `ENDLESS_001` 起；每 3 关一组，类型、过关金币、高压挑战读主线第 22–24 关的配置行；第 c 组是对局的第 8 + c 周期，按周期取值的配置读第 8 周期（10.2-f，`ConfigCycle`）。
- **目标公式**（`StageTable.EndlessTargets`）：B(0) 是该难度第 24 关的目标；B(c) = B(0) × growth100^c × growthStep100^(c(c−1)/2) / 100^(c + c(c−1)/2)，用 BigInteger 保留精确分数；首领关取 B(c)，普通关、高压关取 B(c) × 比例 / 100，各自从精确值经 `RoundTwoSignificant` 取两位有效数字（第三位起决定，恰好一半进位，不小于 100）；高压挑战是取整后的高压目标 × 1.5。另有一个直接给 B(0) 的重载（10.2-e 的算例用）。
- **状态**（`RunState`，存档结构仍是 12）：`endless`（接受过“进入无尽”）、`endlessStage`（当前关的无尽序号，主线上 0）、`endlessGroups`（已抽的每组计划：减益、首领关后的奖励种类）、`endlessEntryLoot`（进入时抽的第 24 关奖励种类）、`endlessStoppedAt`（“止步第 N 关”的 N，结束前 0）；方法 `EndlessStagesCleared()`。“本轮占用情况”不另存，由各组计划推出。命令 `EnterEndless`、`DebugEndlessStage`（`SessionCommand.endlessStage`）追加在枚举末尾。
- **进入无尽**（`GameSession.Endless.cs`）：只在通关状态、非练习时接受（`EnterEndlessError()` 给界面问原因），依次：标记；关卡随机流抽第 24 关的奖励种类（候选是全部种类去掉第 7 周期的，按编号排序、按权重）；抽第 1 组的计划；生成第 24 关之后的商店并带上这份奖励。不进入的对局不多抽任何随机数。
- **组计划**（10.3）：减益池是配置的全部减益去掉 `endless.excludedModifierIds`（B31），按编号排序，30 个；第 c 组所在的一轮是第 30k+1 至 30k+30 组；先抽减益（关卡随机流一张票，候选是池里本轮各组计划没有占用的），再抽首领关后的奖励种类（候选是全部种类去掉上一份的，按权重；一段 3 个首领的第 3 个、前两个都不是 L7 时直接定为 L7，不抽）。下一组的计划在本组首领关结算时抽（结算末尾，继续进商店时）。
- **贿赂首领**：下一关在无尽里时，O09 在下一关所在组的本轮未占用减益里重抽（关卡随机流一张票），换下的回到未占用；没有可换的时候既不上架也不能买。价格规则不变。
- **结束**：无尽里没过的那一关使对局进入新阶段 `EndlessEnded`，`endlessStoppedAt` = N，`failureReason` 照旧写原因；不算失败，之后只接受新局。过了关却没有永久骰时止步在下一关（N + 1）。效果记录 `EndlessEntered`、`EndlessGroupPlanned`、`EndlessEnded`、`DebugEndlessStage` 供界面用。
- **正式记录**（`FormalRecordStore.NoteRun`，界面不用改）：处在无尽中或无尽已结束的正式对局也算通过了这一档；`EndlessStagesCleared()` 大于已有记录时写入这个骰组、这个难度的无尽记录（只升不降）；练习、调试对局照旧什么都不写。
- **多附魔**（11-d）：`ControllerRules.AllowedEnchantments`（配置抽取顺序里对这张卡有权重的种类：计分卡 5 种，25 张不计分卡 3 种）、`MissingEnchantments`、`MaxEnchantments`（主线：一星 1、钻石 3；无尽：允许的全部）、`EnchantWeight`。进入无尽后附魔台与点化的对象是还缺被允许种类的卡，先等概率抽卡（效果随机流），再按附魔台的权重在它缺的种类里抽一种，新种类接在列表末尾；没有附魔的卡与主线抽法完全相同。O11 的可买条件随之改变。存档校验的附魔数量上限按模式。货架与奖励的新卡仍至多 1 个附魔（原有校验不变）。
- **调试接口**：`DebugEndlessStage`（只在调试工作区、不在一手之中）：没进无尽时先照 `EnterEndless` 进入（同样的抽取，不开店）；补抽到目标组为止的各组计划（与正常游玩同样的次序），往回跳时丢掉后面的计划；去掉临时骰与明星点数，进入无尽第 N 关的预览。调试场景仍只摆主线关卡，应用场景会离开无尽。

## 3 我取的读法（请协调者裁定）

| 编号 | 问题 | 采用的读法 | 影响 |
| --- | --- | --- | --- |
| T-01 | 会话怎么认出练习 | 练习是 `GameApp.BeginTutorial` 把一局正常新局改成的调试工作区，没有来源对局；真正的调试工作区由 `CreateDebugWorkspace` 建立，来源总是 `blank` 或被复制的对局。所以“调试工作区且 `sourceRunId` 为空”即练习：`EnterEndless`、`DebugEndlessStage` 都拒绝（`EndlessNotInPractice`、`DebugWorkspaceOnly`） | 不改界面就能区分；若以后界面换了开练习的方式，这一判断要跟着改 |
| T-02 | 通关时一颗永久骰都没有（玻璃骰全碎）还能不能进入无尽 | 拒绝（`EndlessNeedsDice`），对局停在通关状态 | 规格没写；进入后的商店与第 1 关都没有骰子可用，主线对此的处理是结束对局 |
| T-03 | 无尽里过了关但没有永久骰了 | 对局在下一关止步：`endlessStoppedAt` = N + 1，记 N 关；结算后继为 `EndlessEnded`，不再抽下一组的计划 | 10.4-a 写的是“没过的那一关”；下一关无法开始，按“没过”算 |
| T-04 | 无尽记录什么时候写 | 每条被接受的命令后 `NoteRun` 都按当时已打过的关数写（只升不降），不只在结束时写；结束时就是 N − 1 | 中途放弃的对局也留下已打过的关数；最终值与 10.4-b 相同 |
| T-05 | 无尽关卡在存档里怎么表示 | `stageIndex` 接着主线往后数（24 + n − 1），关卡编号 `ENDLESS_nnn`；`endlessStage` 另存并校验与位置一致；本轮占用不另存 | 界面按下标读 `cfg.stages` 的地方在无尽里会越界（§5） |
| T-06 | 下一组计划在首领关结算的什么时候抽 | 结算的最后（卡牌的效果随机流抽取之后），只在对局继续进商店时抽 | 只影响回执里随机记录的先后；用的是关卡随机流，与效果随机流互不影响 |
| T-07 | 无尽里贿赂首领的对象、回执与价格 | 对象是下一关所在的组（与主线“下一关所在周期”相同）；回执 `BossRerolled` 的 `newValue` 是对局的周期号 8 + c；价格照旧按本局贿赂次数（主线与无尽合计）上涨 | — |
| T-08 | 调试接口 | 新命令 `DebugEndlessStage`，见 §2；调试场景只摆主线关卡，在无尽中应用场景会离开无尽；从无尽关卡导出的场景不能再应用（关卡位置超出主线）；调试工作区的计划校验放宽（可放任意已知减益），与主线周期计划的做法相同 | 界面不做（任务书） |
| T-09 | “从进入无尽起”包括哪些 | 包括 `EnterEndless` 开出的第 24 关之后那家店（附魔台、货架的第 8 周期值）与之后的一切 | — |
| T-10 | 无尽止步时的原因 | `failureReason` 照旧写 `SubmissionsExhausted`、`NoDice` 或 `NoPermanentDice`，阶段是 `EndlessEnded`（不是 `RunFailed`） | 界面可以写“止步第 N 关”并给原因 |
| T-11 | 周期面板 `CycleView` 在无尽里 | 显示下一关所在的组（越过第 24 关）；没进无尽的通关状态仍显示主线最后一个周期（与改动前相同） | — |
| T-12 | 公式与调试跳关的上限 | 第 1000 组（无尽第 3000 关）为技术上限，超过时拒绝；正常对局不可能到达（目标远超可得分） | — |

## 4 验收结果（本机，2026-12-14）

基线（`2f9152a07`，开工前）：规则宿主 5,350、会话宿主 745、表现宿主 2,968，全过。

| 编号 | 命令或用例 | 结果 |
| --- | --- | --- |
| M3-1 | 三个宿主（提交 `5d671ca96`；表现宿主编译 `FormalRecordStore` 与 M3 的记录测试） | 规则 5,454 / 5,454，会话 764 / 764，表现 2,971 / 2,971 |
| M3-1 | `python tools/v116_config.py --check` | 一致 |
| M3-1 | `python -m unittest tests.test_v116_golden tests.test_v116_config tests.test_v116_balance_sim` | 28 项全过（本包没有改 Python 文件） |
| M3-1 | `endlessTargets` ET-01 至 ET-100（W6 曲线重算后的样例，五档 × 第 1–20 组） | 移出 `DeferredFunctionKinds`（现在为空），0 处不一致，第一次运行即如此；10.2-e 的算例在 B(0) = 1.16 亿上由 `V116_Endless_TheWorkedExampleOf10_2e` 核对 |
| M3-2 | `V116EndlessMainLineTests.V116_TheMainLinePlaysAsBeforeEndlessModeUpToTheWonState` | 摘要在 `4f23fdb5a` 的规则代码上录得（W6 配置提交之后，协调者通知之后），之后每个提交都相同；两局停在通关状态并断言其余命令都被拒、第 24 关结算里 C112、C114、C116 都没有动作（之前的结算里有）。另有 `V116_E01_…`：通关后不进入时状态散列不变、四个随机流不动 |
| M3-3 | `V116_E01_…`、`V116_E02_…`（两项） | 通过 |
| M3-4 | `V116_E03_EveryTierOpensTheEndlessStagesAtTheFormulasTargets`（五档 × 无尽第 1–63 关，经调试接口；首领关带 B11 时 × 1.6）；`V116_E02_…` 与 `V116_E04_TheNextGroup…` 走正常游玩打开的第 1、2 组 | 通过；目标是十进制字符串，全程 BigInteger |
| M3-5 | `V116_E04_E09_AHundredGroups…`（种子 1–5 各 100 组，逐组核对减益池、一轮不重复、每张票的范围与取值、奖励、保底不抽票、先减益后奖励）；`V116_E04_TheNextGroupIsPlanned…`；`V116_E04_ABribe…`；`V116_E09_…` | 通过；保底与随机抽到的 L7 都出现过 |
| M3-6 | `V116_E05_…`（五项） | 通过 |
| M3-7 | `V116_E06_…`（两项）；表现宿主 `V116EndlessRecordTests`（三项） | 通过 |
| M3-8 | `V116_E02_…`（第 8 周期的起步补偿）、`V116_E04_TheNextGroup…`（C129、C132 继续成长）、`V116_E08_…`（三项：存读、非法状态与上限、调试接口） | 通过 |
| M3-9 | 见 §8 | **未完成：照条文做不到，已停下**；诊断与建议在 §8 |
| M3-10 | `dotnet build tools/balance_sim/BalanceSim.csproj -c Release -o artifacts/cache/v116/m3/bin` | 成功 |
| M3-10 | `verify --n 20000 --threads 4` | 不一致 0，最大相对误差 5.89e-15；但覆盖检查报一个缺口“v115 MultiplierHalf with C159”，退出码 1。M3 之前的模拟器（`4f23fdb5a` 导出、同样构建）跑同一命令得到逐行相同的日志（只有命令行参数那一行不同），所以缺口是两万手样本量下的固定结果，不来自本包。`verify --n 100000 --threads 4`：不一致 0，覆盖无缺口，通过 |
| M3-10 | Unity EditMode：`Unity.exe -batchmode -projectPath DicePrototype -executeMethod DiceCraft.Editor.V072BatchTests.RunEditMode`（提交 `5d671ca96` 的代码，先确认没有编辑器开着；日志 `artifacts/cache/v116/m3/unity-editmode.log`） | 报告 `evidence/v115/unity/nunit-20261215-014754.xml`（未入库）：9,321 项，9,319 通过，2 失败，都是已知的 `PlayerVerificationBindingTests.VERIFY_RecoveryRoleReportBindsActualConfigWithoutReplayInitialization`（比对未入库的 p1.1.5 构建身份文件，M1A_NOTES §5）；没有新增失败。M2 的 9,194 加本包 127 项（规则 104、会话 20、表现 3）全部通过；录制用例在 Unity 里得到同样的三份摘要（约 61 秒）。运行后照惯例 `git checkout --` 了 `Fonts/DiceChineseFallback.asset`。PlayMode 没有跑（任务书要求） |

变异检查（在 `artifacts/cache/v116/m3/snap` 的副本里改代码、跑会话宿主的无尽用例，工作区没有改动）：同时去掉无尽奖励的保底、一轮之内不重复的排除、第 24 关奖励对第 7 周期的排除、无尽里的多附魔、无尽里没过关的止步，19 项里 10 项失败（E02 两项、E04 贿赂与百组、E05 三项、E06 止步、非法状态、E09）。

## 5 界面里按下标读关卡、W7 要改的地方（本包没有改界面）

在无尽里这些地方会读错或越界（`stageIndex` ≥ 24 时 `Config.stages[...]` 越界）；改法是读会话的 `CycleView()`、`EntryView()`、`State.stage`（`stageKind`、`reward`、`target`）或 `StageTable.At`：

- `UI/GameApp.Art07Results.cs` 第 91–92 行（`Config.stages[index].chapter`）；
- `UI/GameApp.Art07Settlement.cs` 第 70 行（`Config.stages[...].stageKind`）、第 81、84 行（“第 n 关完成”与类型标签）；
- `UI/GameApp.ChapterTables18.cs` 第 51 行（`Config.stages[...].chapter`）；
- `UI/GameApp.Play11.cs` 第 48 行（夹到 0–23 再读类型，无尽里会显示第 24 关的类型）、第 132、141–142 行（章节点数按 `stages.Length / 3`）、第 323、336 行（`s.cycles[stageIndex / 3]`，无尽里越界）、第 391、829 行（`Config.stages[...]` 的过关金币）；
- `UI/GameApp.Shop14.cs` 第 161–185 行（下一关 `next >= Config.stages.Length` 当作最后一关、`s.cycles[next / 3]`，无尽商店里会越界或不显示下一关）、第 220 行；
- `UI/GameApp.Text11.cs` 第 125–126 行（`CycleView` 找不到时退回 `Config.StageNormalTarget(…, next)`，无尽里越界）；
- `UI/GameApp.V10.cs` 第 34–36 行（`StageKindLabel10` 夹到 0–23）、第 93–94 行（章节循环）、第 145、173、347 行（“第 n 关”“第 n 章”的文字）、第 444–448 行（`ViewState.cycles` 的本章首领，无尽里应读 `endlessGroups`）；
- `UI/GameApp.Art07NewRun.cs` 第 105、107 行（“共 24 关”的说明与存档的关卡号）；`UI/GameApp.Art071Screens.cs` 第 102 行（存档的“第 n 关”）；`UI/GameApp.Debug.cs` 第 158、370 行（调试面板的关卡 1–24）；
- 阶段判断：界面认 `RunWon`、`RunFailed` 的地方没有认新阶段 `EndlessEnded`：`UI/GameApp.Art07.cs` 第 36 行、`GameApp.Art07PostEffects.cs` 第 201 行、`GameApp.Art07Presentation.cs` 第 71、280 行、`GameApp.Art07Results.cs` 第 27、61 行、`GameApp.Art07Settlement.cs` 第 71–72 行、`GameApp.Difficulty115.cs` 第 109 行、`Runtime/GameApp.cs` 第 98 行、`Runtime/Presentation/AudioCueMap.cs` 第 49 行、`PresentationReceiptAdapter.cs` 第 87 行；通关画面要加“进入无尽”（`EnterEndless`，可否进入问 `EnterEndlessError()`）。
- 验证工具（`Runtime/Verification/`）里按 `stageIndex + 1` 记关卡号的地方在无尽里会记成 25 起，属于 W9 的回放路线。

## 6 留给模拟器（W5C）的事

- `--endless`：通关后发 `EnterEndless`，之后照常打；组数上限（方案 §14：超限按错误报告）；止步关数与 `EndlessStagesCleared()`；无尽目标可直接用 `StageTable.EndlessTargets` 算曲线（B10 的校准量 g、q、组内比例在配置 `endless` 里）。
- 机器人的无尽打法：贿赂首领在一轮最后一组不可买；附魔台在无尽里对已有附魔的卡也可用；奖励里 L7 的权重与保底。
- 快速计分器要能处理一张卡 4–5 个附魔（规则核心的 `HasEnchantment` 已经按列表算；`Fast.cs` 是否按列表读需要 W5C 核对）。
- 本包没有改 `tools/balance_sim` 的任何文件（`ConfigValidationRelaxed.cs` 不需要新成员：新增的读取都在新文件 `StageTable.cs` 与 `ControllerRules` 里）。

## 7 风险

- 界面在无尽里会越界（§5），W7 接上之前不能把“进入无尽”放给玩家。
- M3-9（E07）照条文做不到，见 §8；协调者需要另定对照的做法。
- 一局无尽的回执与状态会越来越大（每条命令都克隆并校验全部回执，回执列表随对局增长），打到很远时命令会变慢、存档变大；这是现有设计，无尽只是让对局更长。没有量过。
- 练习的认定靠“调试工作区没有来源对局”（T-01）。
- 正式记录在无尽进行中就会升（T-04）。
- PlayMode 没有跑（任务书要求）。

## 8 M3-9（E07 的会话一侧）：照条文做不到，已停下

条文：对照配置（L7 权重 0、唯一名单 25 张、回旋镖无上限、留白旧值）下，现有 24 关回放（`evidence/v115/balance/trace_p115_D1_5000.json`、`trace_p115_D3_5000.json`，p1.1.5 发行时解压包回放用的两条）的状态散列与 p1.1.5 相同。

诊断（不入库，在 `artifacts/cache/v116/m3/e07/`）：把两条记录逐条命令重放，每条命令后把完整状态写成文本（去掉 p1.1.6 新加的字段与版本头 `configVersion`、`saveSchemaVersion`），在 p1.1.5 的发行代码（`ad76e25c7`）与它的配置上、在当前代码（M3 之后）与几种配置上各跑一遍逐行比对。`make_control.py` 生成对照配置并列出 p1.1.5 与当前发布配置的全部差异（17 项，去掉文字与钻石参数）：版本与存档号、C151 两个参数、C158 的上限、`diamondLoot` 等新块、`lootKinds` 多了 L7、唯一名单、以及五档的 `normalTargets`。

| 重放 | 结果 |
| --- | --- |
| 当前代码 + 条文的对照配置 | 第 1 条命令（新局）之后就不同：主线周期计划的保底（规则细则 4-c）在第 4–7 周期没有 L7 时再抽一张关卡随机流的票，把其中一个周期换成 L7。L7 权重为 0 时这个保底每局必然触发，所以条文的对照配置下周期计划与随机流状态都与 p1.1.5 不同；之后货架不同，D1 那条在第 12 关、D3 那条在第 18 关遇到不存在的商品被拒 |
| 同上，再把保底在 L7 权重为 0 时跳过（只在诊断副本里打的补丁） | 两条都在第 8 关的关卡预览处第一次不同：目标不同（一档 22,000 对 23,000，三档 24,000 对 25,000）。W6 的曲线（`4f23fdb5a`）在 A20 写定之后改了第 8 关起的目标，它不在条文的四项里 |
| 同上，再把五档目标换回 p1.1.5 的 | **两条记录逐条命令完全相同**：一档 361 条、三档 307 条，都到第 24 关通关 |
| 当前代码 + 发布配置 | 第 1 条命令之后就不同（L7 进入奖励表，第 3 周期起奖励种类与 p1.1.5 不同，保底也可能多抽一次）；两条都在第 10 关被拒 |

另外，条文的对照配置连载入都需要绕过校验：正式的 `ConfigValidation` 钉着 29 张唯一卡与 L7 的权重，模拟器用的替身也要求每种奖励的权重大于 0。诊断里用的是替身的副本，把权重条件放宽为不小于 0。

结论与建议（由协调者定，本包没有改条件）：

1. 条文做不到的原因有两条：4-c 的保底使“L7 权重 0”不等于“没有 L7”；W6 曲线改了目标。另需绕过配置校验才能载入对照配置。
2. 建议的替代做法：对照配置定义为“去掉 L7（权重 0 且保底不触发）、唯一名单 25 张、回旋镖无上限、留白旧值、五档目标用 p1.1.5 的”，在这样的配置下两条 24 关记录与 p1.1.5 逐条命令的完整状态相同——上表第三行已经在诊断副本里做到。要在正式代码里做到，需要一个让保底不触发的配置写法（例如 `diamondLoot` 的保底窗口为空时不保底）和一个只给测试用的校验入口；这两样都超出本包范围，没有做。
3. 主线“不因无尽而变”本身另有证明：M3-2 的三份摘要在改动前录得、每个提交之后都不变；M2 与 M1B-2 录下的摘要也不变。
4. “发布配置下重录回放”：旧记录在发布配置下第 10 关就走不下去（货架与奖励都变了），只能用模拟器重新出记录，属于 W9 的解压包回放；差异无法“逐项”对应到四处，因为第 3 周期起的计划一变，之后的每一步都跟着变。

结果（协调者补记，2026-12-15）：用户批准了按第 2 条改写的条文（规则细则 13.1 的 A30）。协调者把它做成正式测试：保底周期 0–0 表示不保底（4-c），对照配置经只给测试用的 `ValidateE07Control` 载入，参考数据由 `tools/v116_e07_reference.py` 在 p1.1.5 发行代码上算出，与本节诊断的 p1.1.5 输出逐条相同（测试改动表“E07 的对照回放”）。
