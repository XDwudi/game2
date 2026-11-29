# W7 交接包：p1.1.2 界面与文字

你是 W7 的实施者。协调者是主会话里的 Claude，负责规则、会话层与模拟器；你只做界面。请完整读完本文件再动手。

## 背景与输入

- 规则规格：`docs/specs/v112/RULES_DELTA.md`（重点 §3 减益清单、§4 新效果、§7.3 快照与回执、§8 玩家界面）。
- 配置：`DicePrototype/Assets/Game/Data/P0Config.json`（p1.1.2）。每个减益新增 `hint`（应对文字）、`maxCycle`；`tier` 只是显示档位。
- 会话层已经提供（只读，**不要改** `Core/`）：
  - ~~`GameSession.MaxDiceThisSubmission`、`SubmissionDiceLimitIn(RunState)`~~：独木桥第一版的报价，2026-11-29 随第一版删除（见 U6）。
  - `GameSession.NextRollToll`、`RollTollIn(RunState)`：下一次投掷的过路费（0 或 2）。
  - `GameSession.TollRefused`：过路费的拒绝文字（`string.Format(…, n)`）。（`ShrinkingRefused` 随独木桥第一版于 2026-11-29 删除。）
  - `RunState.hand.disabledControllerIds`：本手失效的卡（缴械；万籁俱寂第二版起不再每手失效，2026-11-29）。本关失效名单 `stage.disabledControllerIds` 在正式局里恒为空。
  - 新效果记录：`RollTolled`（`oldValue`/`newValue` 为扣款前后金币）、`ControllerDisabledForHand`（`detail` 为卡牌实例）。`GoldTaxed`、`GoldLost`、`HandDowngraded`、本关级 `ControllerDisabled` 正式局不再产生。
  - `ScoreBreakdown.effectivePips` 是乾坤颠倒换算后的点数；`sealedDice` 含出头鸟；`ScoreExplanation` 里被凡人或釜底抽薪减半的步骤 `note` 等于当前减益编号（如 `B29`、`B39`）。
- 已删除的减益：B01、B03、B04、B07、B08、B14、B15、B18、B23（配置里没有了，`Config.Modifier("B01")` 会抛异常）。

## 要做的事（文字照抄，标点用全角）

| 编号 | 位置 | 要求 |
| --- | --- | --- |
| U1 | 首领信息（关卡情报、周期面板的首领详情、首领图鉴、选关预告，凡是显示减益 `description`/`shortText`/`details` 的地方） | 在说明下面加一行“应对：”+ `hint`。档位文字 `一档/二档/三档/终局` 改为 `开胃/考验/难关/终局`（`GameApp.Play11.cs` 约 316 行等处） |
| U2 | 卡列上的失效标记（`GameApp.Art07.cs` 的 `DisabledNow10`、`GameApp.Card11.cs` 的徽标、`GameApp.Controllers.cs` 的悬停） | 本手失效的卡显示徽标 `本手失效`（沿用现在“本关失效”的警示样式）；悬停说明“本手被首领减益封住，没有任何效果；下一手重新抽。”。`DisabledNow10` 读“本关 ∪ 本手”的名单 |
| U3 | 按位置失效的预告与调序提示 | 不再有按位置失效的减益：`DisabledNext10`（“首领关将失效”）恒为假并删去相关文字；删去 `GameApp.V10.cs` 约 127 行与 340 行“调整顺序也许能避开”“拖动调整顺序”一类的失效提示，以及 `GameApp.Controllers.cs` 里“首领关开始后将失效（可拖动调序……）”。祭坛的提示不动 |
| U4 | 效果提示（`GameApp.V10.cs` 约 386 行的效果文字） | `ControllerDisabledForHand` →“首领减益：”+卡名+“ 本手失效”；`RollTolled` →“过路费：−2 金币”（金额用 `oldValue − newValue`）。帮助条目“失效的卡牌”（约 426 行）改成“首领减益可以让一张卡牌本手失效：没有技能、附魔不触发，也不能被百变模仿复制；仍然占栏位，仍然计入控制欲和草根逆袭的张数。下一手重新抽。” |
| U5 | 投掷按钮 | `NextRollToll > 0` 时按钮上加副标“−2 金”（金额读报价）；钱包少于报价时按钮不可用，悬停或点击给出 `GameSession.TollRefused` 的文字 |
| U6 | 顶栏得分框、关卡面板、公式行 | **2026-11-29 改（独木桥第二版 `BestHandOnly`，用户决定“重新设计”）**：原“本次最多 n 颗”提交栏标签删除。现按 RULES_DELTA §8：得分框在目标后写“本关只算最高一手”（放不下依次缩短，悬停给短句）；关卡面板“一手要打到”加目标；公式行空着时“本关最高一手 x”；失败页与绝地反击状态行同步改字。主实现者直接改（不是 W7 代理），测试 `PLAY_V112_U6_TheBestHandRuleIsNamedWhereTheStageScoreShows` |
| U7 | 牌型表与得分明细 | 削级（`LevelsDown`）、返璞归真生效时，牌型表里实际等级与计分等级不同的行旁边注明“本关按 x 级计算”（x = max(0, 等级 − amount)）；打回原形（`ZeroLevels`）同理写“本关按 0 级计算”。得分明细的牌型步骤也注明一次 |
| U8 | 得分明细 | `note` 等于当前减益编号的步骤，在数值后加“（减半）” |
| U9 | 骰子 | 乾坤颠倒生效时，骰盘、提交栏里的每颗已掷骰子显示一个小角标“按 x 计”（x = 7 − 朝上点数）；提交预览的点数用 `effectivePips` |
| U10 | 出头鸟 | 提交预览里将被封印的那颗骰子（预览得分的 `sealedDice`）显示封印标记（如果现在的封印标记已经按 `sealedDice` 画，只需确认） |
| U11 | 商店“升级与服务”的全蓝 / 全红行（遗留 L1） | 现状：默认、唐三彩两套 1080p 100% 下“全蓝”整段不显示，另四套把“加成”断成两行；150% 字号下“全红”也不显示（`GameApp.Card11.cs` 约 472–476 行：商品行最多两行，排不下就隐藏）。改为短句“x 级 · 加成 +y”或允许第三行，并把“加成”加进换行保护词。六套主题 1920×1080 100% 与 1280×720 150% 都要完整可见 |
| U12 | 遗留 L11（能修则修） | 150% 字号下玻璃碎后“加成”筹码只显示数值；带附魔的紧凑卡状态很长时角标可能压住图标右侧。修不了就在报告里说明 |

## 测试

- 已有 EditMode / PlayMode 测试里引用了已删除减益或旧机制的（例如 `Tests/PlayMode/V10PlayModeTests.cs`、`W25BossEmblemPlayModeTests.cs`、`V15ResultsAndEntryPlayModeTests.cs`、`Tests/EditMode/Presentation/V111DisplayTests.cs`、`W17SettlementMaskImportTests.cs` 等，用 `grep` 找 `"B01"`…`"B39"`、`tier`），按新规则改写或退役，逐条登记在 `docs/specs/v112/TEST_CHANGES.md` 新开的“W7”一节（格式照该文件 W3 一节）。不删除仍有意义的测试。
- 为 U1、U2、U5、U6、U7、U8、U9、U11 新增 PlayMode 测试（新文件 `Tests/PlayMode/V112BossPlayModeTests.cs`）。断言**看得见**（文字确实画在框内、没有被遮挡、没有截断），不只断言文字内容——过去两次界面缺陷都是“文字对但没画出来”。U11 在六套主题、两档窗口与 150% 字号下检查。
- **不要启动 Unity。** 协调者同时在跑 CPU 很重的模拟，Unity PlayMode 会因帧时间失败；Unity 全量由协调者在 W9 串行跑。你能做的验证：
  - 编译检查：`dotnet build "DicePrototype/Assets/Game/Core/Rules/Validation~/UnityTestsCompilation.csproj" -c Release`。现在有 5 个**原有**错误（`Art07ResourceDiagnosticPlayModeTests.cs` 里的 `BeginForTests` 等，只在 Unity 编辑器里定义），除此之外必须零错误。
  - 表演宿主：`dotnet run --project "DicePrototype/Assets/Game/Runtime/Presentation/Validation~/PresentationValidation.csproj" -c Release`（先看该目录的 README 确认参数）。
  - 会话宿主仍须 618/618：`dotnet run --project "DicePrototype/Assets/Game/Core/Session/Validation~/SessionValidation.csproj" -c Release`。
  - 运行 .NET 宿主前设 `$env:DOTNET_CLI_HOME="E:\agent_workspace\gpt\game2\artifacts\cache\dotnet-home"`。宿主会改写被跟踪的 `evidence/v05/rules/nunit-managed-report.json`，提交前 `git checkout --` 它。
- 新增或改动的界面文字可能有字体图集里没有的字（例如“乾”“坤”“颠”“薪”）。在报告里列出全部新出现的字符（相对改动前的全部界面文字与配置文字），协调者在 W9 重烘图集。

## 不在范围内

- 不改 `Core/**`、`Data/**`、`tools/**`、模拟器、配置生成器、规格文件（TEST_CHANGES 的 W7 一节除外）。
- 不改美术资源、不加新美术（新减益 B40 用现有的 `seal` 徽记族，已在 `BossEmblemFamily15` 里按编号映射——请把 B40 加进 `seal`，删去已删除编号的映射）。
- 不启动 Unity，不跑模拟器。

## 环境与提交

- Windows PowerShell 5.1（没有 `&&`、`||`），不要在命令前加 `cd`；git：`C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd\git.exe`（不在 PATH 上）。
- 每完成一个能编译的小块就提交，只 `git add` 你改的 `UI/**`、`Tests/**` 与 `docs/specs/v112/TEST_CHANGES.md`。提交信息写到临时文件（无 BOM）用 `git commit -F`，最后一行 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`。不推送、不切分支。同一检出里另有独立方在写 `tools/v112_golden.py` 与黄金样例、协调者在跑模拟器，提交前先 `git status`，不要带进别人的文件。
- 新建的 `.cs` 文件不需要手写 `.meta`，Unity 会在 W9 生成。

## 最后的报告（中文）

1. 提交清单；U1–U12 每项做了什么、改了哪些文件；没做的说明原因。
2. 测试改动摘要（退役、改写、新增各多少条），新 PlayMode 测试覆盖了哪些项。
3. 编译检查、表演宿主、会话宿主的实际结果。
4. 新出现的字符清单。
5. 你认为协调者在 Unity 里实看时最该注意的三处。
