# W9B 任务书：V1.1.5 交付脚本（给 Codex）

协调者：Claude。分支 `codex/v1.1.5`（不要切换分支，不要推送）。本任务只写 Python 脚本与它们的单元测试，不运行 Unity、不运行模拟器、不改游戏代码。

## 1 目标

照 V1.1.4 的交付链为 V1.1.5 各复制一份脚本，换成 V1.1.5 的身份，回放加上“按难度开局”的检查。依据：[UPDATE_PLAN](../UPDATE_PLAN.md) §10（冻结与发布链、回放要覆盖的内容）、§11 的 V115-Z01…Z03。

## 2 要建的文件（可写路径，只有这些）

| 新文件 | 来源 | 要改的 |
| --- | --- | --- |
| `tools/v115_release_evidence.py` | `tools/v114_release_evidence.py` | 版本、黄金文件、证据目录 |
| `tools/v115_delivery.py` | `tools/v114_delivery.py` | `GOLDEN = GoldenScoresV115.json`；发布 `p1.1.5`、规则 `p1.1.5`、存档结构 `11`；`ART_VERSION = "art1.1.5"`；证据目录 `evidence/v115/unity/`；门禁结果 schema `v115-build-gate-1`；报错文字里的版本号 |
| `tools/package_v115.py` | `tools/package_v114.py` | `VERSION = "p1.1.5"`；`GATE`、证据目录改 v115；`README = "docs/PLAYER_README_V115.txt"`（这个文件由协调者写，你不要建）；包 schema `v115-player-package-1`；尺寸基线照旧引用 p1.0.0 |
| `tools/replay_v115.py` | `tools/replay_v114.py` | 见 §3 |
| `tools/publish_v115_release.py` | `tools/publish_v114_release.py` | 标签 `p1.1.5-rc.1`、预发行、v115 的证据路径；发布说明的文字由协调者给（读 `docs/specs/v115/RELEASE_NOTES.md`，这个文件你不要建，脚本缺它就报错停下） |
| `tests/test_v115_delivery.py` 等 | 现有 `tests/test_v114_delivery.py`、`tests/test_package_v113.py` 一类 | 照原测试逐条改成 v115；原测试一个都不删、不改 |

所有新脚本只引用 v115 的证据路径（`evidence/v115/...`、`artifacts/cache/v115/...`、`Releases/p1.1.5/...`）；仍然复用的公共模块（`quality_check`、`v11_macos_seal`、`v11_build_report`、`package_v10` 等）照旧 import，不要复制。

## 3 回放（`replay_v115.py`）

- 命令行：`--trace` 可以给多次（每个轨迹一份结果），`--out`、`--timeout` 同 v114。
- 轨迹的第一步 `NewRun` 带 `difficultyId`（模拟器 `trace` 写出的格式；缺省即 `D1`）。玩家端在新局面板上点这一档再开局，并在回报 `report.json` 里写 `difficultyId`、`clearedTierBefore`、`clearedTierAfter`（协调者已在 `Art073CaptureTour.Release11.cs` 加好）。
- 每次启动玩家前，捕获目录下的存档目录（`<捕获目录>/saves/`）是这次运行独享的。轨迹的难度是 `Dk` 且 k ≥ 2 时，先在那里写正式记录文件 `formal-records.json`，内容恰好是 `{"schema":1,"historicalHighestHandScore":"0","highestDifficultyCleared":k-1}` 加换行，让这一档在面板上可选；k = 1 时不写（全新玩家）。
- 检查：回报的 `difficultyId` 等于轨迹的；`clearedTierBefore` 等于写入的值（k = 1 时为 0）；终局 `RunWon` 时 `clearedTierAfter` = max(之前, k)，`RunFailed` 时不变；`rulesVersion` 为 `p1.1.5`、`artVersion` 为 `art1.1.5`；其余检查（日志错误 0、截图、身份绑定、六套风格菜单像素互不相同）照 v114。
- 风格：一档轨迹照 v114 跑六套风格；其余轨迹只跑默认风格。在索引里按轨迹分组记录。

## 4 不要做的

- 不运行 Unity、BalanceSim、打包或发布命令；不连网络；不碰 `Releases/`、`evidence/` 下已有的文件。
- 不改 `tools/*v114*`、`tools/*v113*` 等旧脚本与它们的测试，不改 `DicePrototype/**`、`docs/**`（本任务书除外不写文档）。
- 不提交（协调者审阅后提交）。

## 5 交付与验收

- 新脚本与新测试；`python -m unittest tests.test_v115_delivery`（以及你新增的其他测试模块）全部通过；运行前把 git 加进 PATH：`C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd`。
- 在 `docs/specs/v115/briefs/W9B_NOTES.md` 写：每个新文件相对来源改了哪些地方（逐条），新增的测试，跑过的命令与结果，没做或拿不准的地方。不要写“通过”以外没跑过的结论。
