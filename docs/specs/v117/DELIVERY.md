# V1.1.7 从定稿到发布

写给执行发布的协调者。按顺序做第 0 到第 11 步，每步给出命令、输入、输出、怎样算过、失败后从哪一步重来。工具怎么来的、和 V1.1.6 有什么不同，见 [P1_NOTES.md](P1_NOTES.md)。

本文只写做法。冻结提交、测试数量、包的校验值和发布结果都以当时生成的证据为准，不预先写在这里。

## 身份

| 对象 | 值 |
| --- | --- |
| 发布、配置、美术、存档、Finder | `p1.1.7`、`p1.1.7`、`art1.1.7`、13、`1.1.7` |
| 内容 | 153 张卡及钻石文字；7 套起始骰组，其中 6 套有特性；六面骰和八面骰；7 种战利品 |
| 黄金样例 | `GoldenScoresV117.json`、`GoldenFunctionsV117.json`。`GoldenScoresV116.json` 仍在用，不删 |
| 编辑器与目标 | Unity 6000.6.7f1，Mono，Windows x64 与 macOS Universal |
| 目录 | `evidence/v117/unity/`、`Builds/v117/`、`Releases/p1.1.7/` |
| 分支与标签 | `codex/v1.1.7`、`p1.1.7-rc.1`（预发行） |

## 用哪个工作区

冻结、测试、构建、打包、回放、发布都在同一个工作区里做，中途不换。它要满足：

- 分支是 `codex/v1.1.7`，`origin` 是 GitHub 上的仓库。主目录 `E:\agent_workspace\gpt\game2` 符合。
- `ProjectSettings.asset` 是提交里的那一份。开发用的几个副本改过公司名和产品名，还用 `skip-worktree` 藏了起来，在那里 `identity` 会拒绝，报 `Git is told to hide local changes of …`。
- `core.autocrlf` 是 `false`。记录和配置按字节算散列。

每个新开的 PowerShell 窗口先运行：

```powershell
Set-Location E:\agent_workspace\gpt\game2
$env:PATH = "C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd;E:\anaconda3;$env:PATH"
$env:PYTHONIOENCODING = "utf-8"
$unity = "E:\unity\6000.6.7f1\Editor\Unity.exe"
$project = "$PWD\DicePrototype"
$logs = "$PWD\artifacts\cache\v117\freeze"
New-Item -ItemType Directory -Force $logs | Out-Null
$short = git rev-parse --short HEAD
function Invoke-Unity([string]$log, [string]$arguments) {
    $p = Start-Process $unity -PassThru -ArgumentList "-batchmode -projectPath `"$project`" -logFile `"$logs\$log`" $arguments"
    $null = $p.Handle; $p.WaitForExit(); "$log exit $($p.ExitCode)"
}
```

`$short` 要在冻结提交之后取，所以第 2 步提交完再运行一遍。

三条全程有效的规矩：

- 同一个工程同一时间只开一个 Unity。启动 Unity 的命令都等它退出再走下一步。
- 每次 Unity 运行之后执行 `git checkout -- DicePrototype/Assets/Game/Fonts/DiceChineseFallback.asset`，再看 `git status`。`ProjectAuditorSettings.asset` 可能被 Unity 改写，不提交，同样还原。
- 从第 3 步到第 8 步，HEAD 不动，工程目录不改。改了就从第 2 步重来。

## 0. 定稿配置

校准的结论只会改六套骰组的栏位数。来源只有一处：`tools/v117_rules.py` 的 `starting_sets`，每套末尾的两个数是开局和上限。改完做第 1 步，配置、玩家文字和回放记录都会跟着变。

下面这些测试另抄了一份期望值，也要改，并在 [TEST_CHANGES.md](TEST_CHANGES.md) 登记。名单是在临时副本里把六套都改成别的数、跑三个宿主和 Python 测出来的：

| 文件 | 用例 |
| --- | --- |
| `tests/test_v117_config.py` | `SETS_117` 表。有一套的上限不是开局加 2 时，还有 `test_the_five_new_names_and_nothing_else_changed` 末尾的 `{2}` |
| `Tests/EditMode/Rules/V116RulesTests.cs` | `V116_Config_IsP116WithSevenLootKinds…` |
| `Tests/EditMode/Rules/V117DieKindTests.cs` | `V117_TheSevenStartingSets`：开头的表；八面骰组开局变成 3 时还有末尾的 `maxOrdinaryControllerSlots = 3`，那时上限 3 已经合法，要换成 2 |
| `Tests/EditMode/Session/V116StartingSetSessionTests.cs` | `V116_S01_EverySetStartsWithIts…`、`V116_TheCrowdSetBuysTheExtraSlotOnce…` |
| `Tests/EditMode/Session/V117TraitSessionTests.cs` | `V117_C112NeverGivesTheTrait`：抽到几张受空栏位数限制，期望是 3 到 4 张 |
| `Tests/EditMode/Presentation/V116NewRunViewTests.cs` | `W7D_1_EachSetsPreviewIsTheSessionsNewRunOfThatSet` |
| `Tests/EditMode/Presentation/V117TraitViewTests.cs` | `V117_EverySetsCellNamesItsTraitAndItsSlots` |

PlayMode 用例没有这样试过。冻结前先在 1080p 单独跑一次和骰组有关的几组：

```powershell
powershell -File tools/unity_windowed_tests.ps1 -GameView 1920x1080 -Filter "PLAY_W7D,PLAY_V117" -Log "$logs\play-sets.log"
```

黄金样例不读栏位数，栏位变了也不用重写。

## 1. 重新生成依赖配置的文件

| 命令 | 写出什么 | 大约多久 |
| --- | --- | --- |
| `python tools/v117_config.py --activate` | `P0Config.json`、`CardText114.json` | 几秒 |
| `python tools/v117_golden.py write` | 两份 V117 黄金样例。只改栏位时内容不变 | 几秒 |
| `python tools/v117_player_texts.py write` | 玩家说明和发行说明里的栏位数，替换 `待定稿` | 几秒 |
| `python tools/v117_record_traces.py record --threads 10` | `evidence/v117/balance/` 里的九条回放记录、配置差异 `p117_config_diff.json`、清单 `p117_traces.json` | 半小时上下（校准同时在跑时实测 25 到 29 分钟） |

顺序不能换：后三条都读第一条写出的配置。

`record` 自己编译模拟器，自己给每条路线挑种子（从该路线的起始种子往上找第一个满足条件的），每条录两遍，逐字节比较，全部通过才替换旧文件。它若报 `none of the … seeds`，说明在给定范围内没有满足条件的局：加大 `--max-seeds`，或用 `--first-seed 路线=种子` 换一段再找，不要放宽条件。

检查：

```powershell
python tools/v117_config.py --check
python tools/v117_golden.py check
python tools/v117_player_texts.py check
python tools/v117_record_traces.py check --replay
python tools/replay_v117.py --check-inputs
```

算过：五条命令的返回码都是 0。失败：看是哪一条，重跑表里对应的那条。

再人工读一遍 `docs/PLAYER_README_V117.txt` 和 `docs/specs/v117/RELEASE_NOTES.md`。栏位以外的文字不会自动跟着配置变。

## 2. 冻结提交

先跑一次快的检查，避免带着明显的错误冻结：

```powershell
python -m unittest discover -s tests
```

一项都不许失败，等它跑完再提交。上次冻结之后改过界面的字号或布局，另外先量三档容易出问题的小窗口，六套风格各一次（换掉 `--theme` 和 `--run-id`）：

```powershell
python tools/v114_resolution.py run --phase after --theme default --size 1600x900 --size 1366x768 --size 1280x720 --run-id pre-freeze-default
```

返回码 0 才算过，这时状态写 INCOMPLETE 是正常的，因为没有量满十一档。不是 0 时，`report.json` 的 `findings`（量出的问题）和 `integrity`（没跑成或证据不全的档）都要看。然后按主题提交配置、黄金样例、测试、记录和文档。`git status` 里不能剩下工程、工具、测试的改动。记下这个提交，下文叫冻结提交。

## 3. 写构建身份

```powershell
python tools/v117_delivery.py identity
```

- 输入：冻结提交、配置、两份黄金样例、玩家说明与发行说明。
- 输出：`DicePrototype/Assets/Resources/BuildIdentity.json`（不进 Git，两个平台的包里都带着它）。
- 算过：返回码 0，打印出的 `sourceCommit` 是冻结提交。
- 失败：信息会说明是哪一样不对。改完从第 2 步重来。

`PlayerVerificationBindingTests` 的两项测试比较的就是这个文件和当前配置。这一步之前它们失败是正常的（本机留着 p1.1.6 的身份），之后必须通过。

## 4. Unity 全量测试

```powershell
Invoke-Unity discover.log "-executeMethod DiceCraft.Editor.V072BatchTests.Discover"
Invoke-Unity edit.log "-executeMethod DiceCraft.Editor.V072BatchTests.RunEditMode"
powershell -File tools/unity_windowed_tests.ps1 -GameView 1920x1080 -Log "$logs\play-1080.log"
powershell -File tools/unity_windowed_tests.ps1 -GameView 1280x720 -Log "$logs\play-720.log"
```

先做第 5 步再做这一步更省时间：全量测试只有 1080p 和 720p 两档，别的窗口大小的问题只有第 5 步查得出来，查出来就要从第 2 步重来。两步的证据不分先后，第 6 步的 PDB 审计在两步之后就行。

前两条不要加 `-quit`，它们自己退出。后两条开真实窗口，跑的时候不要动鼠标键盘。四条都不带筛选。

- 输出在 `evidence/v117/unity/`：`discovery-EditMode.json`、`discovery-PlayMode.json`，三份 `nunit-<时间>.xml` 和各自的 `.binding.json`。
- 用例数读发现清单：

```powershell
foreach ($mode in "EditMode","PlayMode") { "$mode " + (Get-Content "evidence\v117\unity\discovery-$mode.json" -Raw -Encoding utf8 | ConvertFrom-Json).names.Count }
```

- 算过：三份 XML 的 `total` 等于发现清单的数，`failed`、`skipped`、`inconclusive` 都是 0。
- 失败：只有帧时间或时长类的用例失败，先单独重跑那一项，确认是机器忙；确认之后那一整份报告仍要重跑，门禁只收完整的一次。代码、配置或测试有改动，从第 2 步重来。
- 跑完看 `git status`：旧用例的截图写到 `evidence/v117/ui/regress/`（不进 Git），不应有已跟踪的图片变动。

## 5. 分辨率矩阵

六套风格各一次，每次十一档窗口：

```powershell
foreach ($t in "default","swiss","sancai","comic","deco","glass") {
    $d = "artifacts/cache/v114/resolution/after/freeze-$short-v117-$t"
    python tools/v114_resolution.py run --phase after --theme $t --run-id "freeze-$short-v117-$t"
    git checkout -- DicePrototype/Assets/Game/Fonts/DiceChineseFallback.asset
    python tools/art_v114/background_sampling.py $d --out "$d/backgrounds.json"
    python tools/v114_resolution.py summarize $d --decisions "$d/backgrounds.json"
    if ($LASTEXITCODE) { throw $t }
}
$reports = "default","swiss","sancai","comic","deco","glass" | ForEach-Object { "artifacts/cache/v114/resolution/after/freeze-$short-v117-$_/report.json" }
python tools/v114_resolution.py index-themes $reports --out evidence/v117/review/matrices.json
```

- 输出：每套一份 `report.json`，索引 `evidence/v117/review/matrices.json`。共用的驱动沿用 V1.1.4 的目录名和标题。
- `run` 自己总会返回 1：大窗口里桌面原图不够大，要放大，按 V1.1.4 的规定只登记、不算缺陷。`background_sampling.py` 逐张核对放大的确实是桌面和菜单托盘的原图，`summarize` 再用它的结果重算。以 `summarize` 的返回码为准。
- 算过：六次 `summarize` 和索引的返回码都是 0。
- 失败：`report.json` 的 `integrity` 不空，是有的档没跑成或证据不全；`findings` 里剩下的都是真问题，例如 `RES02` 是字的墨迹不到 13 像素。单套可以换一个 `--run-id` 重跑，再重做索引。要改代码就从第 2 步重来。

## 6. 三个 .NET 宿主、Python 全套、PDB 审计

```powershell
python tools/v117_delivery.py hosts --out "evidence/v117/hosts/$short"
dotnet run --project evidence/v06/review/PdbAudit/PdbAudit.csproj -- . "evidence/v117/unity/pdb-$short.json"
```

- `hosts` 要求工作区干净，依次跑规则、会话、表现三个宿主和 Python 全套。输出 `hosts.json`、四份日志和三份逐例结果。
- PDB 审计核对 Unity 编译出的五个程序集就是当前源码。它要在第 4、5 步之后跑。之后 Unity 若重新编译过，门禁会报 `Recompiled after PDB audit`，重跑审计即可。它不覆盖旧文件，重跑要换一个输出名。
- 算过：两条返回码 0，`hosts.json` 里四项都有数量，审计里 `mismatches` 是 0。
- 失败：`hosts` 的目录不能重用，换一个名字再跑。

## 7. 门禁

```powershell
python tools/v117_delivery.py gate --edit evidence/v117/unity/<EditMode>.xml --play-1080 evidence/v117/unity/<1080>.xml --play-720 evidence/v117/unity/<720>.xml --pdb "evidence/v117/unity/pdb-$short.json" --hosts "evidence/v117/hosts/$short/hosts.json" --matrix evidence/v117/review/matrices.json --expect-edit-count <EditMode 数> --expect-play-count <PlayMode 数>
```

- 两个数填第 4 步从发现清单读到的数。
- 输出：`evidence/v117/unity/build-gate.json`。
- 算过：返回码 0，打印的两个通过数等于填的数。
- 失败：它会指出哪份报告、绑定、程序集或源码对不上。报告过期就重跑那份报告，源码变了就从第 2 步重来。

## 8. 两个平台的构建和打包

```powershell
Invoke-Unity build-windows.log "-quit -activeBuildProfile Assets/Settings/BuildProfiles/Windows_x64.asset -executeMethod DiceCraft.Editor.PrototypeBuild.BuildActiveProfile"
python tools/package_v117.py --platform windows --build-report evidence/v117/unity/build-windows-<GUID>.json
Invoke-Unity build-macos.log "-quit -activeBuildProfile Assets/Settings/BuildProfiles/macOS_Universal.asset -executeMethod DiceCraft.Editor.PrototypeBuild.BuildActiveProfile"
python tools/package_v117.py --platform macos --build-report evidence/v117/unity/build-macos-<GUID>.json
```

- 构建的输出：`Builds/v117/Windows/`、`Builds/v117/macOS/`，以及 `evidence/v117/unity/` 里同名的 `build-*.json` 和 `build-*.buildreport`。
- 打包的输出：`Releases/p1.1.7/DicePrototype-p1.1.7-win-x64.zip`、`Releases/p1.1.7/DicePrototype-p1.1.7-macos-universal.zip`，收据在 `evidence/v117/packages/`。
- 打包会查：门禁和构建是不是同一份、54 张按风格的插画、字体许可、两个平台的架构、八面骰的模型、数字网格和材质确实在包里（按路径和 GUID 查原生构建报告）、黄金样例不在包里、玩家说明没有 `待定稿`、macOS 的 Finder 版本和临时签名。
- 算过：两条打包命令返回码 0。这不能代替 Mac 真机启动。
- 失败：缺资源或多打了样例要改工程，从第 2 步重来。只是 `binary2text` 找不到，用 `--binary2text` 指给它。

## 9. 解压包回放

```powershell
python tools/replay_v117.py --release --out evidence/v117/replays/final
```

它会启动打包好的游戏，每局用单独的存档目录。标准一档主线跑六套风格，其余八条跑默认风格，共 14 局。跑的时候不要动鼠标键盘。

- 输入：Windows 包和它的收据、冻结提交里的九条记录、配置差异和清单。
- 输出：`evidence/v117/replays/final/index.json`，以及每局的截图、报告和日志。
- 算过：返回码 0，有 `index.json`。工具逐步比较状态散列，另查骰子种类和颗数、特性名称、特性不占栏位、八面骰的 7 和 8 真的掷出并计过分。
- 中断后继续：同一条命令加 `--resume evidence/v117/replays/final.attempt-<后缀>`，后缀在开头的 `Replay output:` 一行。已经核对过的整局会复用，没跑完的那局从头跑。
- 单条诊断：`python tools/replay_v117.py --trace evidence/v117/balance/p117_D1_oct_main.json --out evidence/v117/replays/diagnose-oct`。诊断结果不能用来发布。
- 失败：游戏的问题要改工程，从第 2 步重来。

## 10. 独立复核和审批记录

由没有参与开发的会话只读复核冻结提交，报告写到 `evidence/v117/review/final.md`，要有这样三行，各占一行：

- 冻结提交：完整的 40 位散列
- 规格符合性：通过
- 制作质量：通过

结论也可以是“有缺陷”或“未完成”，那时工具不收。写着别的提交、少一行、结论后面还跟着别的话、写在代码块、引用或注释里，或者全文还有一行说这两项之一没通过（例如表格里的“有缺陷”），工具也不收。提到以前几轮的结论时换个说法。有缺陷就修，从第 2 步重来。

```powershell
python tools/v117_delivery.py approvals-template --review evidence/v117/review/final.md
```

它打印一份 `approvals.json` 的骨架，引用和散列已经填好，结论全部留空。协调者照事实填写，存成 `evidence/v117/review/approvals.json`：

- `cp1`：`status` 填 `approved`，`authority` 填 `user`，`at` 填日期，`quote` 填用户的原话。日期和原话必须能在 `docs/STATE.md` 的 CP1 一行里找到，所以那一行不要改写。
- `independentReview`：复核者、实现者、`independent`、`readOnly`、`sourceCommit`（照报告里写的提交抄，不是照门禁抄）、两项结论。工具要求两项都是 `passed`，复核者不在实现者名单里。

然后：

- 在 `docs/specs/v117/RELEASE_NOTES.md` 末尾加上两个包的大小和 SHA-256（从 `evidence/v117/packages/` 的收据抄）。
- 提交发行说明、复核报告、审批记录、`docs/STATE.md` 和要留的证据。这个提交可以在冻结提交之后，但不能动工程、发布工具和回放记录。
- 复核报告或审批记录若不进 Git，在发行说明里各加一行注释：`<!-- V117 independent review SHA-256: <散列> -->`、`<!-- V117 approvals SHA-256: <散列> -->`。

## 11. 发布

先离线算一遍计划，不联网：

```powershell
python tools/publish_v117_release.py
```

- 算过：返回码 0。打印的计划里 `target` 是当前提交，两个附件的名字、大小和散列与收据一致。记下 `planSha256`。
- 失败：信息会说明缺哪一样。补齐后再算，不需要重新构建，除非动了工程、工具或记录。

核对无误后推送分支并执行。只推这个分支，不推 `main`：

```powershell
git push -u origin HEAD:refs/heads/codex/v1.1.7
python tools/publish_v117_release.py --expect-plan-sha256 <planSha256> --execute
```

- 工具先建草稿、上传、把两个包完整下载回来比较，再公开为 `p1.1.7-rc.1` 预发行。收据写到 `evidence/v117/delivery/`。
- 公开前会再查一遍远端分支、标签和草稿，有一样变了就停下。
- 失败：草稿还没公开时可以原样重跑，它会接着用同一个草稿。已经公开之后不要重发，先核对收据和远端。

发布后提交收据，更新 `docs/STATE.md`。
