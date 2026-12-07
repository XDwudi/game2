# W9C 任务书：PlayMode 全量诊断里的失败逐项处理

协调者：Claude。分支 `codex/v1.1.5`（不要切换、不要推送）。可以提交，只提交你改的路径；提交说明 UTF-8 无 BOM，结尾 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`，用 `git -c maintenance.auto=false -c gc.auto=0 commit -F <说明文件> -- <路径>`。git 在 `C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd\git.exe`。

## 1 背景

2026-12-07 在 1920×1080 跑了一次 PlayMode 全量诊断（未冻结）：458 通过、104 失败。日志在 `artifacts/cache/v115/play_full_1080_diag.log`（每个失败一行 `V072_CASE Failed…`，下一行是消息）。协调者已修好两处真缺陷（`2c269f5d`：练习模式的配置副本过不了曲线检查、锁定难度卡文字对比度），对应的失败不用再看：`PLAY_IndependentTutorial…`、`PLAY_ShopPurchaseFooter…`、`PLAY_V05_Qualified…`、`PLAY_V11_TEXT_Practice…`（四个“Difficulty step: D1 stage 2”）与 `PLAY_V24_SC16_SE04_*`（五个对比度）——但要在你的复跑里确认它们通过。

先读：`AGENTS.md`；`docs/specs/v115/RULES_DELTA.md`（p1.1.5 改了什么：颜色进牌型倍率、散点、50 张卡、3 张新卡、难度、目标只在 `difficulties` 里）；`docs/specs/v115/TEST_CHANGES.md`（改测试的规矩与已有登记 T-001…T-025）；`docs/specs/v115/CARD_TEXT.md`（新文字）；`docs/specs/v115/W6_CALIBRATION.md` 的定稿曲线。

## 2 要处理的

**A 演示场景的“权威例子”**（约 50 个失败都因为它）：`Runtime/Verification/Art07Fixtures.cs` 在构造与提交后核对固定分数。p1.1.5 下的值（协调者已手算，依据见 `Tests/EditMode/Presentation/PresentationTests.cs` 的 FX06）：
- G147：36 × 五条 4 级 28 再加全蓝 4 级 +5 = ×33 × 加成 6.5（C30 +2.5、C32 +3）× 卡牌 9（C02 ×3、C31 ×3）= **69498**，总倍率 **3861/2**，连锁 4，倍率档 4。
- Burst08 / Burst09：p1.1.4 的“五条 42 级”换算后只有 389,610，Burst09 达不到它 5 万目标的 10 倍（最高庆祝档）。把这两个场景的五条等级从 42 改为 **56**：五条 12 + 56 × 4 = 236，加全蓝 5 = ×241；36 × 241 × 6.5 × 9 = **507546**，总倍率 **28197/2**（倍率档 5，≥ 8192）；Burst09 仍是 5 万目标的 10 倍以上。调试局最高等级 100，可行。
- ZeroMultiplier（“减半手”）：按 p1.1.5 规则自己手算新值（场景见 `Create`），写进注释；与实际不符时先查实现。
- 同步改所有读这些数的测试（`Art07FixturePlayModeTests`、`Art07FinalResultPlayModeTests`、`Art073PlayModeTests` 等，包括显示文字“510,300”→“507,546”）。

**B 其余失败**，逐个读测试、判断是“钉住了 p1.1.4 的值、文字或数量”还是“真缺陷”：
- 钉值：按 p1.1.5 改期望，期望值从规则或配置推出（手算或读配置），不抄运行输出；例如 `PLAY_V10_ShopButtonAndStageSelect…` 里的目标 320 / 480 是 p1.1.4 的，现在应读 `cfg.StageNormalTarget("D1", i)`；`PLAY_V112_U11_ColourRowsOfTheShopAreWhole` 期望“加成 +2”，p1.1.5 有意改成“牌型倍率 +2”；`PLAY_V114_FOURTEEN_…` 的 C36 首句按 `CARD_TEXT.md` 现行文字；暂停菜单多了一行“难度 X”可能影响 `PLAY_V16_Pause…`。
- 真缺陷：改代码（`Game/UI/**`、`Game/Runtime/**`），保持行为与 p1.1.5 规格一致，在说明里写清楚；拿不准是不是缺陷的，停下来写进说明交协调者，不要改断言凑通过。
- 涉及货架、战利品具体内容的（`PICK_BackgroundShelfWords…`、`V15_SE01_SE07…`、`V114_CARD05…`、`RES01…`、`V15_SE14/SE15`、`V24_TX06`、`ResultReload…`、`ScoreStructureChosenItem…`、`V10_BossStage…`、`CT01_CT02`、`W20X_00`）：卡池加了 3 张、商店抽法照旧，固定种子的货架会变；先确认原因，再改成按新内容读出期望（或改用不依赖具体货架的写法），并在登记里写明原断言与新断言。

**C 不处理（等 CP1 后美术推广）**：缺 C159–C161 的插画、图标或内容数仍是 184 的美术类用例——`PLAY_ART071_FullArt…`（两个）、`PLAY_Bootstrap_RealReferences71Icons…`、`PLAY_V13_CompactIcons…`、`PLAY_W22I_01/04/05`。确认失败原因确实只是缺这三张卡的美术后，列进说明，不改。

## 3 规矩

- 不删测试、不降阈值、不缩范围；断言数量不减少。每处改动登记在 `docs/specs/v115/TEST_CHANGES.md`（接着 T-025 往下编号：原断言、新断言、依据）。
- Unity：同一时间只有你在用这个工程（协调者此期间不开 Unity）。PlayMode 只能窗口运行：`powershell -File tools/unity_windowed_tests.ps1 -GameView 1920x1080 -Filter "<名字片段,逗号分隔>" -Log <日志>`；每次运行前后 `git checkout -- DicePrototype/Assets/Game/Fonts/DiceChineseFallback.asset`。不要跑全量（协调者最后自己跑 1080p 与 720p 全量）。改了布局相关的，再用 `-GameView 1280x720` 跑一遍。编译检查可用无头：`E:\unity\6000.6.7f1\Editor\Unity.exe -batchmode -projectPath DicePrototype -executeMethod DiceCraft.Editor.V072BatchTests.Discover -logFile <日志>`。
- 机器上没有别的重负载；不要启动模拟器。
- 不改 `Core/Rules/**`、`Core/Session/**`、配置与黄金文件；真需要动规则层时停下来交协调者。不改 `tools/**`。
- 一块一块提交（能编译、改过的用例过滤运行通过），别留大段未提交改动。

## 4 交付

`docs/specs/v115/W9C_NOTES.md`：每个失败的原因（钉值 / 真缺陷 / 美术待办）、怎么改的、对应登记号、过滤运行的命令与结果（通过数）；没处理或拿不准的单独列出。最终回报给提交号与这些结论。
