# V1.1.6 交付工具和验证步骤

依据[方案 §9.6、§10](DEV_PLAN.md)与 [CP1 决定](CP1_DECISION.md)，沿用 [V1.1.5 交付链](../v115/DELIVERY.md)。本文记录工具接口与工具测试。实际冻结点、Unity、成品回放、独立复核与远端结果以[任务记录](../../tasks/P0-V116.md)及相应证据为准。

## 身份与版本

| 对象 | 绑定值 |
| --- | --- |
| 发布、配置、美术、存档、Finder | `p1.1.6`、`p1.1.6`、`art1.1.6`、12、`1.1.6` |
| 内容 | 153 张卡及钻石文字、29 张唯一卡、6 个起始骰组、7 种战利品、无尽逐组 ×4 |
| 黄金样例 | `GoldenScoresV116.json`，含 3,175 份计分样例 |
| 编辑器与目标 | Unity 6000.6.7f1，Mono，Windows x64 与 macOS Universal |
| 文件 | `evidence/v116/unity/`、`Builds/v116/`、`Releases/p1.1.6/` |

提交项目源码、工具、测试和 CP1 文档后，从根目录运行 `python tools/v116_delivery.py identity`。它检查游戏工程干净、配置与卡面目录逐字节一致、钻石文案和黄金样例可再生，再写本机构建身份。冻结到构建结束期间保持 HEAD 不变。编辑器写操作串行。每次运行后检查项目差异，尤其是动态字形缓存。保留失败记录和无关工作。

## Q01 与 Q02

1. 依次用编辑器批处理执行 `DiceCraft.Editor.V072BatchTests.Discover` 和 `DiceCraft.Editor.V072BatchTests.RunEditMode`。这两个方法异步退出，勿加 `-quit`。用 `discovery-EditMode.json`、`discovery-PlayMode.json` 的实际完整用例数。
2. 分别运行 `powershell -File tools/unity_windowed_tests.ps1 -GameView 1920x1080 -Log <新日志>` 与 1280×720 同名命令。不要设置筛选条件。保存 XML 和同名绑定。
3. 六套风格 `default`、`swiss`、`sancai`、`comic`、`deco`、`glass` 逐一运行 `python tools/v114_resolution.py run --phase after --theme <风格> --run-id freeze-<短提交>-v116-<风格>`。共用驱动仍写 `artifacts/cache/v114/resolution/after/<run-id>/`，其 Markdown 标题沿用原版本。实际检查用 JSON 与本轮 Unity 证据，核对源码、配置、探针、程序集、完整的 11 档 GameView、每档 15 页和原始测量结果。用 `python tools/v114_resolution.py index-themes <六个 report.json> --out evidence/v116/review/matrices.json` 建索引。L7 与无尽入口的针对性验证另见 PlayMode。
4. `python tools/v116_delivery.py hosts --out evidence/v116/hosts/<新目录>` 运行三个 .NET 宿主和 Python 全套。要求非空、零失败、零跳过，核对提交与逐例结果。
5. `dotnet run --project evidence/v06/review/PdbAudit/PdbAudit.csproj -- . evidence/v116/unity/<新审计文件>.json` 核对五个程序集和源文件。
6. `python tools/v116_delivery.py gate --edit <XML> --play-1080 <XML> --play-720 <XML> --expect-edit-count <实际 Edit 数> --expect-play-count <实际 Play 数> --hosts <hosts.json> --matrix evidence/v116/review/matrices.json --pdb <审计文件>`。任一报告与发现清单、实际尺寸、绑定、程序集、源码或身份不符均拒绝。

## 双平台构建与 Q03

针对 `Assets/Settings/BuildProfiles/Windows_x64.asset` 与 `Assets/Settings/BuildProfiles/macOS_Universal.asset` 分别使用 `-activeBuildProfile` 调用 `DiceCraft.Editor.PrototypeBuild.BuildActiveProfile`。编辑器构建前后核对同一份门禁，保留原生 BuildReport 和逐文件散列。依次运行下列命令。

```text
python tools/package_v116.py --platform windows --build-report <Windows 构建 JSON>
python tools/package_v116.py --platform macos --build-report <macOS 构建 JSON>
```

打包重新核查门禁、原生报告、架构、字体许可与 54 对资源路径和 GUID。每套风格必须实际打入 1 张菜单图、7 张战利品图和 1 张无尽入口图，且各自的原生对象字节数大于零。两个包都包含 `docs/PLAYER_README_V116.txt`。macOS 另查 Finder 版本与补入许可后的临时签名。原生架构与签名检查不代替真机启动、Gatekeeper 或 Metal 验证。

运行 `python tools/replay_v116.py --release --out evidence/v116/replays/final` 从 Windows ZIP 全新解压并运行。发布计划要求核验回放索引，一档六套、三档通关及 §9.6 三条新路线的实跑证据与当前 ZIP 绑定。回放缺失或验证失败均阻断发布。

### 固定回放输入

冻结前将 [Q03 的八条轨迹](W9_REPLAY.md)及 `evidence/v116/balance/w9_config_diff.json` 纳入 Git。确切清单由 `tools/replay_v116.py` 的 `RELEASE_TRACES` 与 `DIFF` 共同提供。按顺序为标准一档主线、标准三档主线、标准一档无尽、赤红、深蓝、阶梯、精兵、人海。全部用种子 5000，无尽单独用种子 5347。

- 完整回放在启动 Player 前、回放索引审核时都从构建身份的 `sourceCommit` 重读 9 个 Git 对象，核对路径、顺序与 SHA-256。索引还要与当前文件、E07 配置差异重算结果、逐步状态、实际截图和日志一致。允许用 `--trace` 单独诊断，发布必须通过完整索引检查。
- `publish_v116_release.py` 将这 9 个文件列入冻结提交与发布目标提交的差异检查，并在 `verify_release_sources` 中核对跟踪状态和工作区内容。换用其他轨迹、冻结后改动提交或工作区本地替换都不能放行。
- 文字检查只在 `Screen/Roll/Label`、`Screen/Confirm/Label`、`Screen/Submit/Label` 的完整对应动作文案末尾允许 `[K]`，包含重掷的两种间隔和锁定、提交的颗数。设置页绑定控件可单独显示 `K`。正文中的变量 K、错按钮、伪路径和重复键仍被拒绝。
- 即使没有异常堆栈，`Player.log` 中的“表现降级为最终结果”也会导致回放失败。缺失插画、标题字体、空日志、Unity 异常的既有检查仍生效。

## Q04 与 Q05

独立复核者必须未参与开发，分别给出规格符合性和制作质量结论。将报告放在 `evidence/v116/review/final.md`。同目录 `approvals.json` 写实际报告、人员与源提交。CP1 采用 `status=approved`、`authority=user`、`at=2026-12-19` 及三个路径和散列引用 `decision`、`reviewPack`、`evidenceIndex`。工具从签署基线 `c74948d1d` 重读原始文件，核对审阅页、153 张文字表、两张 K11 原画和 93 张截图共 97 个 Git 对象。后续重拍同名截图不会改变签署基线。

独立复核的 `reviewer` 和 `implementers` 按实际身份登记，`independent`、`readOnly` 均须为真，`sourceCommit` 等于冻结提交，`report` 含真实报告路径与 SHA-256。仅在 `specification` 和 `productionQuality` 均为 `passed` 时放行。上版个案授权不沿用。

提交面向玩家的 `docs/specs/v116/RELEASE_NOTES.md`、复核和审批记录。先运行 `python tools/publish_v116_release.py --replays <回放索引>` 做离线检查。确认目标、两包与计划散列一致后，普通推送 `git push -u origin HEAD:refs/heads/codex/v1.1.6`，再给发布命令加 `--expect-plan-sha256 <计划散列> --execute`。不推 main 或 ZIP。工具使用已有 Git 凭据助手并检查远端分支、标签和附件，先上传到草稿，逐包完整回下载并比较大小与 SHA-256，再公开为 `p1.1.6-rc.1` 预发行。收据写入 `evidence/v116/delivery/`。CP2 由用户试玩。

公开草稿前会再次读取草稿 ID、`target_commitish`、预发行状态、标签名、标题、正文及附件清单，再查询远端分支和标签。目标提交不符、分支移动或消失、标签指向不同提交、标签在传输过程中创建或删除，都会在发出公开请求前中止。公开后再次核对远端和附件。

## 测试改动与验证边界

| 编号 | 改动 | 预检结果 |
| --- | --- | --- |
| W9D-01 | `tests/test_v115_delivery.py` 的版本与原生构建门禁断言改读 V1.1.5 真实冻结 `ad76e25c7` 的同一份编辑器源码。所有原断言保留，现行编辑器由 W9D-02 验证 | 13/13 |
| W9D-02 | 新增 `tests/test_v116_delivery.py`。版本、证据目录、黄金、存档、CP1 索引、双项独立结论、宿主、分辨率矩阵和负例 | 11/11 |
| W9D-03 | 新增 `tests/test_v116_delivery_packages.py`。合成原生报告与本地临时仓库检验 54 张图、架构、许可、签名、打包读回、审批绑定、回放拒绝透传、草稿重试及下载不一致拒绝。另加两组草稿和远端目标变化负例、两组回放输入冻结及跟踪负例 | 20/20 |
| W9D-04 | `tests/test_replay_v116.py` 新增三项。冻结输入路径、次序和散列，诊断子集，快捷键例外的正反例，以及表现降级警告拒绝 | 13/13（含原 10 项） |

以上是 2026-12-19 工具预检。W9D-03 对实际 Unity 报告转换、回放、签名入口和网络使用隔离夹具。预检没有发布或运行编辑器。另一次 Python 全套预检按协调者安排中断，不计为通过，冻结验证由协调者统一执行。
