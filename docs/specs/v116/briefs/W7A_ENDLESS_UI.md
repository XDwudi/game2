# W7a 交接包：无尽模式的界面

你是实施者。协调者是主会话里的 Claude。请完整读完本文件再动手；事实以仓库文件为准，发现矛盾先停下列出。

## W7 怎么分

方案 §9.4 的界面工作分四包，依次做（一次只有一个包在用 Unity 工程）：

| 包 | 内容 |
| --- | --- |
| **W7a（本包）** | 无尽：通关画面的“进入无尽”、无尽关卡的标签与预览、结算、止步画面；界面里按下标读关卡、只认 `RunWon` / `RunFailed` 的地方全部改对；调试工作区“跳到无尽第 N 关” |
| W7b | 商店与战利品：界面不自己数栏位、重复卡两档提醒、“购买即合成”预览、钻石升级选卡、合成演出、一星写死的显示 |
| W7c | 卡面与说明：钻石卡框与星标、唯一标签、多附魔徽记、悬停与详情、手册页 |
| W7d | 新局面板（骰组、难度阶梯、记录）、大数写法（Q12）、调试工作区的星级与骰组 |

全部做完是 CP1（用户看默认风格）。本包的文字是暂定稿，CP1 由用户定。

## 目标

M3 已经让会话能进入无尽、打到止步（`EndlessEnded`），但界面还在按主线 24 关读关卡：进入无尽后会越界或显示错。M3_NOTES §7 写明“W7 接上之前不能把‘进入无尽’给玩家”。本包做完后，玩家能在通关画面选择进入无尽，一路打到止步，每个画面的关卡号、目标、类型、本组首领、结束原因都对，在 1920×1080 与 1280×720 都看得见。

## 先读

1. `AGENTS.md`、`docs/STATE.md` 最上面的 V1.1.6 一节。
2. `docs/specs/v116/RULES_DELTA.md` §10（无尽）与 13.1 的 A25、A31。
3. `docs/specs/v116/M3_NOTES.md` 全文。**§5 是写给本包的清单**（界面里按下标读关卡、只认旧阶段的位置，行号是 M3 时的）；§2 说会话给界面的接口（`StageTable`、`CycleView()`、`EntryView()`、`EnterEndlessError()`、`EndlessStagesCleared()`、效果记录 `EndlessEntered` / `EndlessGroupPlanned` / `EndlessEnded`、命令 `EnterEndless` / `DebugEndlessStage`）。
4. `docs/specs/v116/DEV_PLAN.md` §9.4（界面要点、“界面不自己算规则”“测试要断言看得见”）、§10 的 E 类验收条件。
5. 现有界面的写法：`UI/GameApp.Art07Results.cs`（结束画面）、`UI/GameApp.Art07Settlement.cs`、`UI/GameApp.Play11.cs`、`UI/GameApp.V10.cs`、`UI/GameApp.Shop14.cs`；PlayMode 的可见性测试写法参考 `Tests/PlayMode/` 里 V115 的用例与 `V115ReviewCapturePlayModeTests`。

## 界面规格（协调者定，文字暂定）

**通关画面**（`RunWon`，正式对局）

- 在现有内容之外加一块“无尽模式”：一个主按钮“进入无尽”，三行说明：
  1. 每 3 关一组：普通关、高压关、首领关；首领的减益一轮之内不重复。
  2. 目标逐组上涨，打不过就止步，记下打到第几关；这一局已经算通关。
  3. 无尽里一张卡可以带多个不同的附魔。
- 第 2 行不要写死倍数（W6 还在校准 g、q）。如果要写数，从配置 `endless` 读。
- 按钮发 `EnterEndless`。可否进入只问 `EnterEndlessError()`：
  - 练习对局不显示这一块；
  - 其他拒绝原因（例如没有永久骰）显示按钮为不可用，并写出原因。
- 其余按钮（再开一局、查看构筑、返回主菜单）保留，不进入无尽就是“结束挑战”。不自动进入，不弹确认框。
- 从主菜单“继续”回到一局停在通关状态的对局，仍能进入无尽。

**无尽里的关卡**

- 所有写关卡号的地方写“无尽第 N 关”（N 是 `State.endlessStage`）。主线写“第 n 章”的地方写“无尽第 c 组”。
- 类型、目标、高压挑战、过关金币、本组首领与减益都向会话要（`State.stage`、`CycleView()`、`EntryView()`、`StageTable.At`），不读 `Config.stages[stageIndex]`，不用 `stageIndex / 3`。
- 周期面板与章节点：显示下一关所在的组（T-11）。
- 进入时那家店（第 24 关之后）照常显示，下一关是无尽第 1 关。
- 结算写“无尽第 N 关完成”。商店里的“下一关”信息在无尽里正确，不当作“最后一关”。

**止步画面**（`EndlessEnded`）

- 标题“通关 · 无尽止步第 N 关”（N = `endlessStoppedAt`）。
- 原因照主线失败的写法（提交用完差多少分、没有骰子、没有永久骰），关卡写“无尽第 N 关 · 第 c 组 · 类型”。
- 统计格沿用结束画面：总得分、本局最高单手等，加“打过的无尽关数”。
- 记录一行：这个骰组、这个难度的无尽最远（`FormalRecordStore`），本局刷新了记录时标“新纪录”。
  - “刷新”的判断：进入无尽时界面记下当时的记录，与止步时比。
  - 会话每条命令后都会升记录（T-04），所以不能只看止步时的值。
  - 应用重启后丢了进入时的值，就不标，不要猜。
- 按钮：再开一局、查看构筑、返回主菜单。音效与结束画面的演出沿用主线结束的。练习对局到不了这里。

**调试工作区**：加“跳到无尽第 N 关”（发 `DebugEndlessStage`，只在调试工作区、不在一手之中）。调试面板的关卡选择在无尽里不再限 1–24。

**阶段判断**：M3_NOTES §5 列的认 `RunWon`、`RunFailed` 的地方都要认 `EndlessEnded`（结束类画面、音效、回执适配、难度记录）。

## 范围（可写路径）

- `DicePrototype/Assets/Game/UI/**`、`DicePrototype/Assets/Game/Runtime/**`（不含 `Runtime/Verification/**`，那是 W9 的回放路线）。
- `DicePrototype/Assets/Game/Tests/PlayMode/**`、`DicePrototype/Assets/Game/Tests/EditMode/Presentation/**`。
- `docs/specs/v116/W7A_NOTES.md`；`docs/specs/v116/TEST_CHANGES.md` §4 新增 W7a 一节（只写你改的既有断言）。

## 不在范围内

- 规则核心与会话（`Core/**`）、配置与生成器、规格文档。界面缺接口时报告协调者，不要在界面里自己算。
- W7b–W7d 的内容、美术（W8）、`Runtime/Verification/**`。
- 不改无尽参数，不跑模拟器。

## 验收

| 编号 | 条件 | 方法 |
| --- | --- | --- |
| W7A-1 | 一局从通关进入无尽，打过无尽第 1–7 关（三组的首领与中间的商店都经过），每个画面不抛异常、不越界；关卡号、组号、类型、目标、本组首领与会话一致 | PlayMode：用调试接口或脚本化命令推进，逐画面断言 |
| W7A-2 | 通关画面的无尽一块：1080p 与 720p 都看得见（没被遮住、字在框里）；点“进入无尽”后会话进入无尽；练习对局不显示；`EnterEndlessError()` 不为空时按钮不可用并写出原因 | PlayMode、EditMode |
| W7A-3 | 止步画面：标题的 N、原因、关卡、统计、记录行（含“新纪录”的有与无两种）；两种分辨率都看得见 | PlayMode |
| W7A-4 | M3_NOTES §5 的每一处与你另外查到的同类位置都改对；W7A_NOTES 列出每一处（改了的、查过不用改的及原因） | 审查 + 至少一条用例覆盖每类问题 |
| W7A-5 | 调试工作区跳到无尽第 N 关（含第 1 关、某组首领、第 31 组以后）显示正确 | PlayMode 或 EditMode |
| W7A-6 | 回归：三个验证宿主全过；Unity EditMode 全量除已知的 2 项（`PlayerVerificationBindingTests`）外全过；PlayMode：本包新用例与受影响的既有用例（结束画面、结算、商店、预览、调试面板相关的）在 1080p 与 720p 都过 | 运行记录 |
| W7A-7 | 给 CP1 的截图：通关画面（无尽一块）、无尽关卡预览、无尽商店、无尽结算、止步画面，1080p 与 720p 各一张，放 `evidence/v116/ui/w7a/` | 截图文件 |

## 环境与限制

- 同 `docs/specs/v116/briefs/M1A_RULES_CORE.md` 的“环境”一节。另外：
  - PlayMode 只能窗口运行：`powershell -File tools/unity_windowed_tests.ps1 -GameView 1920x1080 -Filter "<名字片段,逗号分隔>" -Log <日志>`，720p 用 `-GameView 1280x720`。
  - 无头编译检查：`E:\unity\6000.6.7f1\Editor\Unity.exe -batchmode -projectPath DicePrototype -executeMethod DiceCraft.Editor.V072BatchTests.Discover -logFile <日志>`。
  - EditMode 全量：`-executeMethod DiceCraft.Editor.V072BatchTests.RunEditMode`。
  - 每次 Unity 运行前后 `git checkout -- DicePrototype/Assets/Game/Fonts/DiceChineseFallback.asset`。
  - 不跑 PlayMode 全量（协调者最后自己跑）。
- 验证宿主：`DicePrototype/Assets/Game/Core/Rules/Validation~/RulesNUnitValidation.csproj`、`Core/Session/Validation~/SessionValidation.csproj`、`Runtime/Presentation/Validation~/PresentationValidation.csproj`，用 `dotnet run --project <csproj> -c Release -- <输出.json>`。
- **模拟队列**：协调者的无尽校准队列可能在跑（`artifacts/cache/v116/w6/qV.status.txt`、`qW.status.txt`，每条 12 线程）。
  - 跑 PlayMode 之前确认两个文件最后一行都是 `QUEUE DONE`，并且没有 `BalanceSim.dll` 的 dotnet 进程。否则只做代码、编译、EditMode 与宿主，PlayMode 等队列结束。
  - 不要停它们，不要动 `artifacts/cache/v116/w6/` 下的任何东西。
  - 如果写完代码时队列还没结束，停在干净的提交上，在报告里写明 PlayMode 没跑；协调者会在队列结束后让你继续。
- 同一时间只有你在用这个 Unity 工程（协调者此期间不开 Unity）。
- 做完一块就提交（只加自己的路径），不推送、不切分支。估计用量不够时停在干净的提交上，把做完的与没做的写进 W7A_NOTES。

## 最后的报告（中文）

- 提交清单。
- 验收表逐条的实际结果（命令、通过数、日志路径；没跑的写“未运行”及原因）。
- 改了的位置清单与查过不用改的位置。
- 界面缺会话接口的地方（如果有）。
- 截图清单。
- 你认为 W7b–W7d 要注意的事。
