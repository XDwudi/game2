# V1.1.6 W7a 说明：无尽模式的界面

任务书：[briefs/W7A_ENDLESS_UI.md](briefs/W7A_ENDLESS_UI.md)。依据：[M3_NOTES.md](M3_NOTES.md) §2、§5，[RULES_DELTA.md](RULES_DELTA.md) §10 与 13.1 的 A25、A31，[DEV_PLAN.md](DEV_PLAN.md) §9.4。没有改规则核心、会话、配置与生成器。改动的既有测试代码只有表现宿主的工程文件（[TEST_CHANGES.md](TEST_CHANGES.md) §4 的 W7a 一节）；没有改任何既有断言。界面文字都是暂定稿，CP1 由用户定。

## 1 提交

| 提交 | 内容 |
| --- | --- |
| `e1d73b498` | 显示入口 `EndlessView116`、界面的全部改动（§3）、通关画面的无尽一块、止步画面、调试工作区的跳关；EditMode 6 项、PlayMode 4 项（PlayMode 未运行）；本文与 TEST_CHANGES §4 |
| 之后的提交 | PlayMode 用例在开始关卡后等首领入场演出结束（还没跑过）；本节 |

## 2 做法

- **一个只做显示的入口** `Runtime/Presentation/EndlessView116.cs`（纯逻辑，Unity 与表现宿主都编译）：关卡名（“第 n 关” / “无尽第 N 关”）、周期名（“第 n 章” / “无尽第 c 组”）、类型名、过关金币、商店通向的下一关、顶栏的点、选关页章节条的组窗口、通关画面“进入无尽”一块的三种状态、止步画面的标题 / 位置 / 记录行。全部经 `StageTable.At` 按关卡位置读，不读 `Config.stages[下标]`，不用 `stageIndex / 3` 找计划；可否进入只问 `GameSession.EnterEndlessError()`；记录来自 `FormalRecordStore`。
- **界面里的辅助**（`UI/GameApp.Endless116.cs`）：`Slot116`、`StageLabel116`、`CycleLabel116`、`StageReward116`、`PlanOf116`（从被画的状态里取这一关所在周期或无尽组的计划，与会话的 `PlanOf` 同一读法；演出期间画的是演出前的状态，所以不改问 `CycleView()`，否则最后一手的演出里首领关的奖励行会读到下一周期）。
- **通关画面**：结果纸下方加一块“无尽模式”（标题、三行说明、主按钮“进入无尽”），设计坐标 (64, 932, 1824, 136)，不压结果纸与骰子栏。`EnterEndlessError()` 为空：按钮可用；是“练习不能进入无尽。”：整块不画；其他原因：按钮不可用，下面写出会话给的原因。第二行不写倍数。点按钮前先记下这个骰组、这个难度当时的无尽记录（只在内存里，按对局编号），再发 `EnterEndless`。其余按钮不变。
- **止步画面**（`EndlessEnded`）：标题“通关 · 无尽止步第 N 关”；原因标签与原因照主线失败的写法；位置行“无尽第 N 关 · 第 c 组 · 类型”（N = `endlessStoppedAt`，组与类型按第 N 关的位置读）；右侧记录行“无尽最远（骰组 · 难度）：打过 X 关”，本局刷新了记录时后面加“新纪录”标签；统计格多一格“打过的无尽关数”（`EndlessStagesCleared()`）；沿用通关画面的印章与揭示演出，印章写“无尽止步”；按钮是再开一局、查看构筑、返回主菜单。
- **无尽里的关卡**：顶栏关卡号“无尽第 N 关”（标签加宽、长号缩字）、下面的点是本组三关、说明行“无尽第 c 组 · 类型”；选关页的开始按钮、三张关卡卡的标题、章节条（无尽里是当前组前后共 8 组，每格是无尽关号）；关卡卡与周期面板的数据照旧来自 `CycleView()`；关卡情报弹窗标题“关卡情报 · 无尽第 c 组”；对局里首领卡的奖励行、过关金币；结算“无尽第 N 关完成”与类型标签；商店顶栏“商店 · 无尽第 N 关前”“下一关：无尽第 N 关 · 类型 · 目标”、下一关的首领徽记、“查看本组”；贿赂首领的回执“无尽第 c 组的减益改为 …”；手册的“本组首领”；主菜单与新局面板里存档的关卡号；结算后没有永久骰而止步（T-03）时结算页显示“查看结果”。
- **阶段判断**：认 `RunWon`、`RunFailed` 的地方都认 `EndlessEnded`：结束画面的分派（`Runtime/GameApp.cs`）、导航、计时、合格印章层、结束音效（止步用通关的音效）、回执适配（`run_result` 事件，演出文字是止步标题）、难度解锁提示。
- **调试工作区**：资源页加“跳到无尽第 N 关 · 1–3000”与按钮（发 `DebugEndlessStage`，立即生效，保留卡牌与骰子；一手之中按钮不可用并写“一手之中不能跳关”）。场景的关卡栏仍是主线 1–24（会话只收主线场景，M3 T-08）；工作区在无尽关卡时这一栏写明“现在是无尽第 N 关”且留空，填主线关号才会改；只读状态写“无尽第 N 关 · 阶段”。

## 3 位置清单（M3_NOTES §5 与另外查到的）

M3_NOTES 的行号是 M3 时的；下表的“处理”栏写现在的做法。

| 位置 | 问题 | 处理 |
| --- | --- | --- |
| `GameApp.Art07Results.cs` 结束画面的位置行（原 91–92） | `Config.stages[index].chapter` | 改：`StageLabel116 · CycleLabel116 · 类型`；止步画面另画（见 §2） |
| `GameApp.Art07Results.cs` 计时（原 27）、结束画面分支（原 61） | 只认 `RunWon` / `RunFailed` | 改：`EndlessView116.IsRunOver`；止步画面单独一支 |
| `GameApp.Art07Settlement.cs` 70 | `Config.stages[...].stageKind` | 改：`Slot116(...).IsBoss` |
| `GameApp.Art07Settlement.cs` 71–72 | 没有永久骰只认 `RunFailed` | 改：也认 `EndlessEnded` 后继（T-03）；“查看整局结果”仍只在主线最后一关 |
| `GameApp.Art07Settlement.cs` 81、84 | “第 n 关完成”、类型标签夹到 0–23 | 改：“无尽第 N 关完成”（长号缩字）；类型走 `StageKindLabel10`（已改） |
| `GameApp.ChapterTables18.cs` 51 | `Config.stages[...].chapter` | 改：按位置读配置行的章（无尽读第 22–24 关的行，即第 8 章的桌色，与 10.2-f 一致） |
| `GameApp.Play11.cs` 48 | 夹到 0–23 读类型 | 改：`Slot116(...).stageKind` |
| `GameApp.Play11.cs` 132、141–142 | 章节点按 `stages.Length / 3`、“第 n 章” | 改：`EndlessView116.ProgressPoints`；无尽里三点为本组三关、说明“无尽第 c 组 · 类型”，标签加宽 |
| `GameApp.Play11.cs` 323 | 类型标签 | 走 `StageKindLabel10`（已改），本处不用改 |
| `GameApp.Play11.cs` 336 | `s.cycles[stageIndex / 3]` | 改：`PlanOf116`（主线读周期计划、无尽读组计划） |
| `GameApp.Play11.cs` 391、829 | `Config.stages[...]` 的过关金币 | 改：`StageReward116`（`StageTable.At`）；平时 `s.stage.reward` 已有值，这是后备 |
| `GameApp.Shop14.cs` 161–185 | 下一关越过表当作“最后一关”、`s.cycles[next / 3]` | 改：`EndlessView116.NextStage`（未进无尽时第 24 关之后没有下一关；进入无尽后总有）；徽记读 `PlanOf116` |
| `GameApp.Shop14.cs` 220 | “查看本章”的三个点 `stage / 3 * 3` | 查过不用改：按位置数，主线与无尽同一算法（无尽第 c 组占位置 24 + 3(c − 1) 起）；按钮文字在无尽里改为“查看本组”（宽度按文字算） |
| `GameApp.Text11.cs` 125–126 | 后备 `Config.StageNormalTarget(…, next)` | 改：`StageTable.NormalTarget` |
| `GameApp.V10.cs` 34–36 | `StageKindLabel10` 夹到 0–23 | 改：`EndlessView116.KindLabel` |
| `GameApp.V10.cs` 93–94 | 章节条按 `stages.Length / 3` | 改：主线 8 章不变；无尽 8 组的窗口（当前组前 3 组起，不越过第 1000 组），格子写无尽关号，四位数缩字 |
| `GameApp.V10.cs` 145、173、347 | “开始第 n 关”“第 n 关”“第 n 章” | 改：`StageLabel116` / `CycleLabel116`；弹窗提示在无尽里说“上一组首领关结算时确定本组首领减益” |
| `GameApp.V10.cs` 444–448 | 手册“本章首领”读 `ViewState.cycles` | 改：无尽里读 `CycleView()` 的首领，写“本组首领”；主线不变 |
| `GameApp.Art07NewRun.cs` 105、107 | “共 24 关”、存档关卡号 | 105 改用 `StageTable.MainStageCount` / `MainCycleCount`（文字不变，主线说明）；107 改 `StageLabel116` |
| `GameApp.Art071Screens.cs` 102 | 存档的“第 n 关” | 改：`StageLabel116` |
| `GameApp.Debug.cs` 158、370 | 调试面板的关卡号与 1–24 | 158 改 `StageLabel116`；370 见 §2 与 §4 的 U-01 |
| `GameApp.Art07.cs` 36 | 导航只认两个结束阶段 | 改：`IsRunOver` |
| `GameApp.Art07PostEffects.cs` 201 | 合格印章层 | 改：`IsRunOver` |
| `GameApp.Art07Presentation.cs` 71、280 | 结束音效、`run_result` 文字 | 改：也认 `EndlessEnded`；文字为止步标题 |
| `GameApp.Difficulty115.cs` 109 | 解锁提示只在 `RunWon` | 改：止步画面也显示（这一局通关时解锁的） |
| `Runtime/GameApp.cs` 98 | 结束画面分派 | 改：`EndlessEnded` 也进结束画面 |
| `Runtime/Presentation/AudioCueMap.cs` 49 | 结束音效的变体 | 改：`EndlessEnded` 用通关的音效 |
| `Runtime/Presentation/PresentationReceiptAdapter.cs` 87 | `run_result` 事件 | 改：也认 `EndlessEnded` |
| **另外查到**：`GameApp.V10.cs` `EffectText10` 的 `BossRerolled` | “第 newValue 章”，无尽里 newValue 是 8 + c | 改：`EndlessView116.RunCycleLabel`（主线文字不变） |
| 另外查到：`GameApp.Shop14.cs` 顶栏右侧的“查看本章”宽度 | 文字写死 | 改：按“查看本章 / 查看本组”算宽 |
| 查过不用改：`GameApp.V10.cs` 435 手册“每章三关”里的高压奖励 | 读 `Config.stages.First(riskEnabled)`，不按下标 | 主线说明，无尽沿用同样的过关金币 |
| 查过不用改：`GameApp.Art071Enchants.cs` 75、`GameApp.Art07Effects.cs` 743 | 比较前后 `stageIndex` 是否相同 | 不读表 |
| 查过不用改：`GameApp.V10.cs` 的关卡卡（`NormalStage16` 等）、`BossStage16` | 数据来自 `CycleView()` | 无尽里会话已给出组的三关；首领关总有奖励，不会出现“终局首领” |
| 查过不用改：`SettlementReceipt15.cs` 的“终局首领 · 通关即胜利” | 只在后继是 `RunWon` 时 | 无尽里不会出现 |
| 查过不用改：`FormalRecordStore.NoteRun` | M3 已认无尽 | — |
| 不在本包：`Runtime/Verification/` 按 `stageIndex + 1` 记关卡号 | 无尽里会记成 25 起 | W9 的回放路线（M3_NOTES §5 最后一条） |

## 4 我取的读法（请协调者裁定）

| 编号 | 问题 | 采用的读法 | 影响 |
| --- | --- | --- | --- |
| U-01 | 任务书“调试面板的关卡选择在无尽里不再限 1–24”与 M3 T-08“调试场景只摆主线关卡、从无尽关卡导出的场景不能再应用” | 场景的关卡栏仍是 1–24（会话只收主线）；新的“跳到无尽第 N 关”栏收 1–3000，即无尽里的关卡选择；工作区在无尽关卡时场景栏写明当前无尽关号并留空 | 要在无尽关卡上改卡牌或骰子：先在主线关卡应用场景，再跳关（M3 的设计）。若要“场景直接摆无尽关卡”，需要会话接口 |
| U-02 | 无尽记录怎么写 | “无尽最远（骰组 · 难度）：打过 X 关”（X 是记录存的打过关数）。A25 写“界面显示‘止步第 N 关’”，我理解为结束画面的标题；记录行若写“止步第 X + 1 关”，中途放弃（T-04 也会升记录）与没有记录时都不准 | 文字 CP1 定 |
| U-03 | “进入无尽”一块放在哪 | 结果纸下方的独立一块（纸和骰子栏的位置、大小都不变，既有的结束画面断言不用改） | CP1 看效果 |
| U-04 | 止步画面的演出与音效（任务书：沿用主线结束的） | 用通关的印章与揭示演出（印章写“无尽止步”）和通关音效：止步算通关 | — |
| U-05 | 过关后没有永久骰而止步（T-03） | 原因标签与第一句照主线（“已过关，永久骰用完了”），第二句写“无尽第 N − 1 关已通过，没有永久骰开始下一关。”（不写“还差 0 分”）；位置行是第 N 关 | — |
| U-06 | 止步画面右侧的骰子栏 | 照主线失败：最后一手的提交骰 | — |
| U-07 | 无尽里的章节点与章节条 | 顶栏：本组三关；选关页：当前组前后共 8 组 | CP1 看效果 |
| U-08 | 调试对局的记录行 | 照样写这个骰组、难度的正式记录，后面加“组合试验不计记录”，从不标“新纪录”（术语检查不许玩家文字里出现“调试对局”，所以用工作区的按钮名“组合试验”） | — |
| U-09 | 止步画面位置行的组写法 | 照任务书写“第 c 组”（别处写“无尽第 c 组”） | — |
| U-10 | 难度解锁提示 | 止步画面也显示（这一局通关时解锁的） | — |

## 5 验收（本机，2026-12-17）

模拟队列 V、W 在跑（`artifacts/cache/v116/w6/qV.status.txt`、`qW.status.txt` 最后一行是 10:35 的 START，两个 `BalanceSim.dll` 进程），按任务书**没有跑 PlayMode**。日志在 `artifacts/cache/v116/w7a/`（不入库）。

| 编号 | 命令或用例 | 结果 |
| --- | --- | --- |
| W7A-1 | PlayMode `PLAY_W7A_1_AFormalRunEntersEndlessClearsSevenStagesAndStopsAtTheEighth` | **未运行**（模拟队列在跑）；已在 Unity 里编译并被发现 |
| W7A-2 | EditMode `V116EndlessViewTests.W7A_TheWonPageAsksOnlyTheSessionWhetherToOfferEndlessMode`；PlayMode `PLAY_W7A_2_…` 与 `PLAY_W7A_1_…` 的通关画面部分 | EditMode 通过（Unity 与表现宿主）；PlayMode **未运行** |
| W7A-3 | EditMode `…W7A_TheStoppedPageNamesWhereTheRunStoppedAndWhetherItRaisedTheRecord`；PlayMode `PLAY_W7A_1_…`（有新纪录）、`PLAY_W7A_3_…`（没有、应用重启后不标） | EditMode 通过；PlayMode **未运行** |
| W7A-4 | §3 的清单；EditMode `…W7A_StagesAndCyclesAreNamedByTheirPlace…`、`…TheShopLeadsToTheNextStage…`、`…TheProgressPointsAndTheGroupStrip…`（每类：关卡名、周期名、类型、商店下一关、章节点、结束阶段） | 清单完成；用例通过 |
| W7A-5 | EditMode `…W7A_DebugJumpsToEndlessStagesNameWhatTheSessionHolds`（第 1、6、92 关，一手之中被拒）；PlayMode `PLAY_W7A_5_…`（经调试面板） | EditMode 通过；PlayMode **未运行** |
| W7A-6 | 表现宿主 `dotnet run --project DicePrototype/Assets/Game/Runtime/Presentation/Validation~/PresentationValidation.csproj -c Release -- artifacts/cache/v116/w7a/presentation-host-2.json` | 2,977 / 2,977（2,971 + 本包 6） |
| W7A-6 | 规则宿主 `…/Core/Rules/Validation~/RulesNUnitValidation.csproj` → `rules-host.json` | 5,454 / 5,454 |
| W7A-6 | 会话宿主 `…/Core/Session/Validation~/SessionValidation.csproj` → `session-host.json` | 770 / 770 |
| W7A-6 | 无头编译与发现 `Unity.exe -batchmode -projectPath DicePrototype -executeMethod DiceCraft.Editor.V072BatchTests.Discover`（`unity-discover-1.log`） | 编译通过，`V072_DISCOVERY_WRITTEN`；四个 PlayMode 新用例与六个 EditMode 新用例在发现清单里 |
| W7A-6 | EditMode 全量 `-executeMethod DiceCraft.Editor.V072BatchTests.RunEditMode`（`unity-editmode-1.log`，报告 `evidence/v115/unity/nunit-20261217-165211.xml`，未入库） | 9,333 项：9,331 通过，2 失败，都是已知的 `PlayerVerificationBindingTests.VERIFY_RecoveryRoleReportBindsActualConfigWithoutReplayInitialization`；本包 6 项通过。运行前后都 `git checkout --` 了 `Fonts/DiceChineseFallback.asset` |
| W7A-6 | PlayMode：本包新用例与受影响的既有用例（1080p、720p） | **未运行**（模拟队列在跑）。要跑的筛选见 §7 |
| W7A-7 | 截图（由 `PLAY_W7A_1_…` 写到 `evidence/v116/ui/w7a/`） | **未生成**（同上） |

另：`tools/v11_glossary_check.py --report-only` 本包没有新增条目（见 §6）。

## 6 没做的与风险

- 新文字里的字不全在标题与粗体字表里（`tests/test_v21_title_chars.py` 本来就因 V1.1.6 新字失败 5 项，CP1 定名后 W8 重生成字表与图集）；运行时这些字由动态的 `DiceChineseFallback` 补上。
- 断行词表没有补“无尽”等新词（W8）。
- 术语检查（`tools/v11_glossary_check.py --report-only`）：本包没有新增条目；报告里剩下的 `GameApp.V05.cs` 一条是 HEAD 上就有的（豁免表的行号过期，不在本包可写范围）。
- 卡面、商店、战利品、新局面板、大数写法等属于 W7b–W7d。
- PlayMode 没有跑：新画面的“看得见”（不被遮住、字在框里）目前只有代码与 EditMode 层面的保证；四个新 PlayMode 用例里的定位与等待是照既有用例写的，第一次运行可能还要修测试本身（不改断言的期望）。

## 7 队列结束后要跑的 PlayMode（每个都跑 1920x1080 与 1280x720）

```text
powershell -File tools/unity_windowed_tests.ps1 -GameView 1920x1080 -Filter "<下面的片段>" -Log artifacts/cache/v116/w7a/playmode-1080-<n>.log
```

- 本包：`PLAY_W7A_`（四个；`PLAY_W7A_1_…` 同时写出 W7A-7 的截图）。
- 受影响的既有用例（结束画面、结算、商店、预览、顶栏、调试面板、主菜单）：`PLAY_V15_SE,PLAY_ART07_Result,PLAY_ART07_RESULTROWS,PLAY_V115_D06,PLAY_V115_F18,PLAY_W20X_02,PLAY_V10_,PLAY_V16_Stage,PLAY_V21_FW18,PLAY_V18_,PLAY_V14_SH,PLAY_ART073_Shop,PLAY_V11_TEXT_,PLAY_ART07_SETTLE,PLAY_V09_SettlementLists,PLAY_V112_U1,PLAY_V112_U4,PLAY_V11_W11,PLAY_V11_AX,PLAY_ART071_MenuTable,PLAY_ART07_DebugPassword,PLAY_ART07_TX_`。

## 8 协调者复核（2026-12-17，提交 `ac8cd91c0`）

结论：**代码复核通过，PlayMode 未运行，本包停在 VERIFYING**。W7A-1、W7A-2 与 W7A-3 的 PlayMode 部分、W7A-5 的调试面板部分、W7A-6 的 PlayMode、W7A-7 的截图，等模拟队列 V、W 结束后再跑；跑完之前不算完成。

- **范围**：28 个文件，都在任务书的可写路径里（`UI/**`、`Runtime/**` 不含 `Verification`、两个测试目录、本文、TEST_CHANGES §4）。没有动 `Core/**`、配置、生成器与规格文档。
- **读过的改动**：`EndlessView116.cs`、`GameApp.Endless116.cs`，以及结束画面、结算、顶栏、选关页、商店、手册、调试面板、主菜单、新局面板、音效、回执适配的每一处差异。关卡名、类型、过关金币、下一关、首领计划都经 `StageTable` 按位置读；能否进入只问 `EnterEndlessError()`；“新纪录”只在记得进入时的记录且现在更高时才标；止步画面的位置行按 `endlessStoppedAt` 读组与类型。没有发现与任务书或会话接口不符的地方。
- **用例**：EditMode 6 项的断言是实的（与会话状态、`CycleView()`、组计划逐项比，含第 31 组和表外一格）；PlayMode 4 项逐画面断言文字与“看得见”（在框里、在窗口里、不与结果纸和骰子栏重叠），没有空断言或跳过。
- **我重跑的**（同一提交）：规则宿主 5,454 / 5,454，会话宿主 770 / 770，表现宿主 2,977 / 2,977；`tools/v116_golden.py check`、`tools/v116_config.py --check` 一致；术语检查只有 HEAD 上就有的 `GameApp.V05.cs` 一条（这个文件与豁免表本包都没动）。Unity EditMode 用的是子代理的运行（9,333 项，只有已知的 2 项失败），我没有重跑。
- **§4 的读法全部采纳**：U-01（场景仍只摆主线，另设跳关栏，与 M3 T-08 一致；任务书“不再限 1–24”由跳关栏满足）、U-02、U-03、U-04、U-05、U-06、U-07、U-08、U-09、U-10。文字与“进入无尽”一块的位置、止步画面的写法在 CP1 由用户定。
