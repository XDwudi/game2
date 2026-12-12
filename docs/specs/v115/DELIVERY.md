# V1.1.5 冻结与交付

对应[更新方案 §10、§11](UPDATE_PLAN.md)，做法沿用 [V1.1.4 的交付页](../v114/DELIVERY.md)。命令从仓库根目录运行。实际路径与结果记在[开发记录](../../tasks/P0-V115.md)和 STATE。

## 冻结提交

`codex/v1.1.5` 的 `ad76e25c7f65a6156e31ab942a97bfde000feb8d`：CP1 签署后的规则、文字、字体、六套风格美术，第 1 轮复核后补的测试，F01 的方案勘误，第 2 轮 F06 的修正，第 3 轮 F07、F08 的修正，第 4 轮 F09、F10 的修正与 DRAG02 的输入路由（T-047），第 5 轮 F11–F13 的修正（F-009）与补登的测试改写（T-048），以及第 6 轮 F15、F17、F18 的修正（F-010 至 F-012）与 T-002 的补列（F16）都已入库。

此前有八个冻结点作废，逐轮记录在 TEST_CHANGES 的运行记录：

- `0969f915`：Python 全套有一个发布夹具没跟着改（T-043）。
- `e32d2a7f`：发行构建的内容检查还是 p1.1.4 的数（F-003）。
- `d8f2debd`：独立复核第 1 轮 REWORK（F01–F05，[报告](../../../evidence/v115/review/round1-d8f2debd.md)）。
- `a145dca2`：独立复核第 2 轮，制作质量有缺陷（F06，[报告](../../../evidence/v115/review/round2-a145dca2.md)）。
- `7cbb7a85`：独立复核第 3 轮，规格符合性与制作质量都有缺陷（F07、F08，[报告](../../../evidence/v115/review/round3-7cbb7a85.md)）。
- `b8b8d2e2`：独立复核第 4 轮，规格符合性与制作质量都有缺陷（F09、F10，[报告](../../../evidence/v115/review/round4-b8b8d2e2.md)）。
- `e5e91620`：独立复核第 5 轮，规格符合性与制作质量都有缺陷（F11–F14，[报告](../../../evidence/v115/review/round5-e5e91620.md)）。
- `6baca956`：独立复核第 6 轮，规格符合性与制作质量都有缺陷（F15–F18，[报告](../../../evidence/v115/review/round6-6baca956.md)）。

- 冻结后到门禁、构建完成之前不再提交，因为门禁要求构建身份的 `sourceCommit` 等于 HEAD。
- 每次 Unity 运行前后执行 `git checkout -- DicePrototype/Assets/Game/Fonts/DiceChineseFallback.asset`。
- 规则宿主跑完后执行 `git checkout -- evidence/v05/rules/nunit-managed-report.json`。

## 身份与测试

1. `python tools/v115_delivery.py identity` 写 `Resources/BuildIdentity.json`（被 git 忽略）。同时核对：
   - 配置是 p1.1.5、存档结构 11；
   - 153 张卡的两个文字字段；
   - `v115_config.py --check` 与 `v115_golden.py check`。
2. 测试发现 `DiceCraft.Editor.V072BatchTests.Discover`（批处理）写出 `evidence/v115/unity/discovery-{EditMode,PlayMode}.json`。
3. 跑三次全量测试，每次都留 NUnit XML 与同名 `.binding.json`：
   - EditMode 全量 `V072BatchTests.RunEditMode`（批处理）；
   - PlayMode 全量 `powershell -File tools/unity_windowed_tests.ps1 -GameView 1920x1080`；
   - PlayMode 全量 `powershell -File tools/unity_windowed_tests.ps1 -GameView 1280x720`。
4. 六套风格的分辨率巡检，用 V1.1.4 的驱动：
   - 每套一次 `python tools/v114_resolution.py run --phase after --theme <风格> --run-id freeze-<短提交>-v115-<风格>`；
   - 再用 `python tools/v114_resolution.py index-themes <六个 report.json> --out evidence/v115/review/matrices.json` 建索引。
   - 新局面板的难度一排在 `01-new-run` 页，随 11 个窗口尺寸一起巡检。
5. `python tools/v115_delivery.py hosts --out evidence/v115/hosts/<本次目录>`：规则、会话、表现三个 .NET 宿主与 Python 全套。
6. PDB 核对：`dotnet run --project evidence/v06/review/PdbAudit/PdbAudit.csproj -- . evidence/v115/unity/<本轮文件名>.json`。
7. 门禁：

```text
python tools/v115_delivery.py gate --edit <EditMode.xml> --play-1080 <1080p.xml> --play-720 <720p.xml> --expect-edit-count 8305 --expect-play-count 570 --hosts <hosts.json> --matrix evidence/v115/review/matrices.json --pdb <PDB审计.json>
```

## 构建、打包与回放

- 用工程的 Windows x64 与 macOS Universal 构建配置，各调用一次 `DiceCraft.Editor.PrototypeBuild.BuildActiveProfile`，产物放 `Builds/v115/`。
- 打包，玩家说明是 `docs/PLAYER_README_V115.txt`：
  - `python tools/package_v115.py --platform windows --build-report <Windows构建.json>`
  - `python tools/package_v115.py --platform macos --build-report <macOS构建.json>`
- 回放（V115-Z03）：

```text
python tools/replay_v115.py --trace evidence/v115/balance/trace_p115_D1_5000.json --trace evidence/v115/balance/trace_p115_D3_5000.json --out evidence/v115/replays/<本次目录>
```

  - 一档的轨迹在六套风格各回放一次；三档用默认风格，回放前先写入“已通关二档”的记录。
  - 每次都包含新局面板里选难度的一步，并核对通关后解锁下一档。
- macOS 真机启动、Gatekeeper 与 Metal 画面没有条件验证，照旧写“未验证”。

## 独立复核与预发行

- 独立复核由一个没有参与本版开发的会话只读执行，分别给出规格符合性与制作质量两个结论，报告写入 `evidence/v115/review/final.md`。实施方包括：
  - 本会话（Claude 协调与实现）；
  - Codex 的 W8A、W8B、W9A、W9B、W9D 会话；
  - W4、W5、W5B、W9C 子代理，第 4 轮之后做只读对抗检查的子代理，第 5 轮之后做对抗检查与登记核对的两个子代理，以及第 6 轮之后做两轮对抗检查的子代理。
- `evidence/v115/review/approvals.json`：
  - `cp1` 引用 [CP1_DECISION](CP1_DECISION.md)、审阅包 [CP1_REVIEW](CP1_REVIEW.md) 与签署文件索引 `CP1_INDEX.json`；
  - `independentReview` 引用复核报告。
- 发布说明 `docs/specs/v115/RELEASE_NOTES.md` 在构建后写，用注释绑定复核报告与审批记录的 SHA-256。
- 发布计划：`python tools/publish_v115_release.py --notes docs/specs/v115/RELEASE_NOTES.md --replays <index.json>`，核对后加 `--execute`。
  - 推送的是版本分支 `codex/v1.1.5`，不推 `main`。
  - 预发行标签 `p1.1.5-rc.1`。
- CP2 由用户在预发行后试玩。

## 第 7 轮复核之后的发布（用户决定）

- 冻结 `ad76e25c` 的独立复核第 7 轮两个结论都是“有缺陷”（F19–F21，[报告](../../../evidence/v115/review/round7-ad76e25c.md)，即 `final.md`）。用户 2026-12-12 决定以这个冻结发布、发现作为已知问题、不改代码、不再复核，见 [R7_DECISION](R7_DECISION.md)。第 7 轮之后写好的修正在本地分支 `codex/v1.1.5-r7-fixes`，不在本版。
- `approvals.json` 照实写第 7 轮的两个结论（`defects`），以 `releaseDecision` 引用 R7_DECISION 的 SHA-256；实施方加上第 7 轮之后做对抗检查的子代理。
- 冻结的发布工具只接受两个结论都通过的审批记录，所以发布经 `evidence/v115/delivery/publish_p115_with_user_decision.py` 运行：只把这一项换成“结论照实为有缺陷、并有用户的发布决定”，工具的其余检查照常。复核报告与审批记录随发布提交入库，由工具按发布提交核对，发布说明不再另加散列注释。
