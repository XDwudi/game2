# W4b 交接包：C# 计分与 p1.1.2 独立样例对拍

你是 W4b 的实施者，协调者是主会话里的 Claude。请完整读完本文件再动手。

## 背景

- 规则规格：`docs/specs/v112/RULES_DELTA.md`。规则层与会话层已按它改完（`Core/`），会话宿主 618/618；规则宿主 4002 条里 106 条失败，全部是仍按 p1.1.1 样例文件 `GoldenScoresV111.json` 对拍的黄金测试（`V09GoldenTests`、`V10GoldenTests`、`V11GoldenTests`、`V111GoldenTests` 与 `ScoreExplanationTests.Trace_EveryOtherP111GoldenInputAlsoRebuildsStepByStep`）。
- 独立方已交付 p1.1.2 样例：`DicePrototype/Assets/Game/Data/GoldenScoresV112.json`（生成器 `tools/v112_golden.py`，读法 `docs/specs/v112/W4_OPEN_READINGS.md`，来源 `evidence/v112/rules/golden-provenance.json`）。三部分：`cases`（计分 2,215 条：旧输入 2,125 条原样按新规则重算、剔除 32 条退役减益、新增 90 条）、`functions`（`windowCandidates`、`handDisableCandidates`、`submissionDiceLimit`、`rollToll`，共 53 条；2026-11-29 起第三类为 `stageScoreAfter`，共 62 条）、`unlock`（钥匙串 13 条，遗留 L6）。字段说明在文件头 `fieldNotes`。
- V1.1.1 做过同样的事（`docs/specs/v111/W4B_NOTES.md`、`docs/specs/v111/briefs/W4B_GOLDEN_GLUE.md`），可以照它的做法。

## 要做的事

1. **旧样例移出游戏数据目录**（照 V1.1.1 的做法）：`DicePrototype/Assets/Game/Data/GoldenScoresV111.json` 移到 `tools/balance_sim/baseline/GoldenScoresV111.p1.1.1.json`，删掉它的 `.meta`。把 `tools/v112_golden.py` 里 `SOURCE_VECTORS` 一处路径改到新位置（**只改这一处常量**，不碰计分逻辑），然后 `python tools/v112_golden.py write`，确认 `GoldenScoresV112.json` 里只有记录输入路径的字段变了、所有期望值逐条不变（写一个比较脚本证明），`python tools/v112_golden.py check` 与 `python -m unittest tests.test_v112_golden -v` 通过。
2. **计分对拍**：把上面列出的黄金测试改为读 `GoldenScoresV112.json` 的 `cases`，逐字段比较（照现有 V111 测试比较的字段，含 0、空数组、来源 ID 与顺序）。按旧来源分组的测试（V09/V10/V11 的覆盖断言）改为读新文件里对应来源的样例；断言里写死的样例数改为新文件的实际数并写明来源。`V111GoldenTests.cs` 可以改名为 `V112GoldenTests.cs`（类名随之），或保留文件名只改内容——选一个并说明。
3. **纯规则函数对拍**：新增测试，把 `functions` 的每条样例喂给 `ControllerRules.WindowCandidates(cfg, cycle, excluded)`、`ControllerRules.HandDisableCandidates(instances, stageDisabledIds)`、`ControllerRules.SubmissionDiceLimit(capacity, last, shrinking)`、`ControllerRules.RollToll(rollsUsed, active, amount)`，逐条比较；`rollToll` 的“钱包 w 时是否被拒绝”按 `w < 费用` 判断。（2026-11-29 独木桥第二版后 `SubmissionDiceLimit` 已删除，第三类改为 `stageScoreAfter` ↔ `ControllerRules.StageScoreAfter(before, hand, bestHandOnly)`，见 `docs/specs/v112/TEST_CHANGES.md` 的 2026-11-29 一节。）
4. **钥匙串对拍（L6）**：新增测试，把 `unlock` 的每条样例在会话里重放（参考 `Tests/EditMode/Session/V111ShopTests.cs` 里钥匙串测试的搭法：调试工作区、`AddItem`、`UnlockDie` 命令、`UnlockQuote`），比较接受或拒绝、来源、撤回后的锁定顺序、每把钥匙串剩余次数、是否离开库存。拒绝原因的类别（`not_rolled`、`not_locked`、`no_items`、`no_source`）对应会话的 `UnlockNeedsResults`、`UnlockTargetInvalid`、`ItemsForbidden`、`UnlockNoSource` 四条文字。
5. **不一致的处理**：C# 与样例不一致时，**不改样例期望值，也先不改 `Core/`**。逐条找出原因，判断哪一方符合 RULES_DELTA 的正文，写进 `docs/specs/v112/W4B_NOTES.md`，在报告里置顶交给协调者裁定。只有测试搭建本身的错误（读错字段、夹具写错）可以直接修。
6. 测试改动登记在 `docs/specs/v112/TEST_CHANGES.md` 新开的“W4b”一节（格式照 W3 一节）。

## 不在范围内

- 不改 `Core/**`（见第 5 条）、`UI/**`（另一个实施者在改界面与 PlayMode 测试）、模拟器 `tools/balance_sim/*.cs`、配置与生成器、规格正文。
- 不启动 Unity（协调者在跑 CPU 很重的模拟；Unity 由协调者在 W9 跑）。

## 验证

- 设 `$env:DOTNET_CLI_HOME="E:\agent_workspace\gpt\game2\artifacts\cache\dotnet-home"`。
- 规则宿主：`dotnet build "DicePrototype/Assets/Game/Core/Rules/Validation~/RulesNUnitValidation.csproj" -c Release`，再 `dotnet run --project "DicePrototype/Assets/Game/Core/Rules/Validation~/RulesNUnitValidation.csproj" -c Release --no-build`；目标：零失败（若有第 5 条的不一致，只剩那几条）。宿主只打印 `FAIL` 行和最后的 `TOTAL`。
- 会话宿主：同法运行 `DicePrototype/Assets/Game/Core/Session/Validation~/SessionValidation.csproj`，保持全部通过。
- 宿主会改写被跟踪的 `evidence/v05/rules/nunit-managed-report.json`，提交前 `git checkout --` 它。

## 环境与提交

- Windows PowerShell 5.1（没有 `&&`、`||`），不要在命令前加 `cd`。git：`C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd\git.exe`（不在 PATH 上）。Python：`E:\anaconda3\python.exe`；JSON 用 `utf-8-sig` 读。
- 每完成一个能编译、能通过的小块就提交，只 `git add` 你自己改的文件。提交信息写到临时文件（无 BOM）用 `git commit -F`，最后一行 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`。不推送、不切分支。另一个实施者同时在改 `UI/**` 与 `Tests/PlayMode/**`，提交前 `git status`，不要带进别人的文件。

## 最后的报告（中文）

1. 提交清单。
2. 对拍结果：计分、纯函数、钥匙串各多少条，一致多少；不一致的逐条列出（置顶）。
3. 规则宿主与会话宿主的实际结果（总数、通过、失败）。
4. 测试改动摘要（改指、新增、退役各多少）。
5. 移动旧样例后 `write` / `check` 的结果，以及期望值逐条不变的证明方式。
