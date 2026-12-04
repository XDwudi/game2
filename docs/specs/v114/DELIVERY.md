# V1.1.4 冻结与交付

本页对应 [更新方案 §13.4、§14](UPDATE_PLAN.md)。命令从仓库根目录运行。带尖括号的位置填写本次真实证据路径或完整发现数。冻结、测试、打包、回放与发布分别留存结果。

## 身份与测试

1. 用户签署 CP1、六套风格推广完毕后，在 `codex/v1.1.4` 提交最终配置与工程。配置版本为 `p1.1.4`，存档结构为 10，表现版本为 `art1.1.4`。执行 `python tools/v114_delivery.py identity`。工具比较 p1.1.3 的规则字段，核对 150 张卡的两个文字字段和黄金样例文件。V114 黄金文件沿用 V113 格式，只改配置版本。
2. 用 `TestEvidence.DiscoverAll` 对应的工程测试发现入口生成 `evidence/v114/unity/discovery-EditMode.json` 与 `discovery-PlayMode.json`。保留每次 NUnit XML 和同名 `.binding.json`。先跑全量 EditMode，再分别跑 1920×1080、1280×720 全量 PlayMode。
3. 使用 `tools/v114_resolution.py run --phase after --theme <风格> --run-id <该风格的本次目录>` 在冻结提交依次采集六套风格。每套保留 11 个窗口各 15 页的原始 JSON、PNG、NUnit、编辑器日志和程序集绑定。使用 `python tools/v114_resolution.py index-themes <六个 report.json 的路径> --out evidence/v114/review/matrices.json` 归档六份报告。门禁和打包均按索引重新核对原始画面及实际主题。超宽和 4K 使用编辑器离屏截图。
4. 在同一提交上运行 `python tools/v114_delivery.py hosts --out evidence/v114/hosts/<本次目录>`。规则、会话、表现三个 .NET 宿主将逐例结果写入该目录，Python 全套保留原始输出。运行 `dotnet run --project evidence/v06/review/PdbAudit/PdbAudit.csproj -- . evidence/v114/unity/<本轮唯一文件名>.json`。该工具从五个实际 DLL 读取 CodeView GUID，与各自的 Portable PDB 标识配对，并校验 PDB 记录的源码散列；保留每次的原始 JSON。

§12A.3 规定按原件报告桌面放大和已达到原图密度上限的托盘。先用 `tools/art_v114/background_sampling.py <该轮目录> --out <该轮目录>/backgrounds.json` 核对这一帧实际使用的贴图、原图尺寸和截图散列，然后用 `tools/v114_resolution.py summarize <该轮目录> --decisions <该轮目录>/backgrounds.json` 更新该轮结果。其它图片的放大继续逐项处理。§14 S07 的 2 像素上限适用于默认风格的四档墨线；其它尺寸和风格的墨线观测保留在原始帧及 `additional_edge_observations` 中。

```text
python tools/v114_delivery.py gate --edit <EditMode.xml> --play-1080 <1080p.xml> --play-720 <720p.xml> --expect-edit-count <EditMode发现数> --expect-play-count <PlayMode发现数> --hosts <hosts.json> --matrix evidence/v114/review/matrices.json --pdb <PDB审计.json>
```

## 构建、打包与回放

分别使用工程 Windows x64 与 macOS Universal 的 Build Profile 调用 `DiceCraft.Editor.PrototypeBuild.BuildActiveProfile`。保存 Unity 的原生 BuildReport 和带平台、GUID 及文件散列的 JSON。

```text
python tools/package_v114.py --platform windows --build-report <Windows构建.json>
python tools/package_v114.py --platform macos --build-report <macOS构建.json>
python tools/replay_v114.py --trace <p1.1.4完整轨迹.json> --out evidence/v114/replays/<本次目录>
```

打包要求 `docs/PLAYER_README_V114.txt`、两平台许可证和冻结时的原生构建证据。Windows 回放从新目录解压并对六套正式风格逐一运行，核对终局、页面序列、构建身份及错误日志。macOS 真机启动另列为未验证。

## 人工签署与预发行

2026-12-02，用户指定“一个未参与开发的 Codex 会话，只读复核冻结版本”。协调者在冻结后分配独立会话，提供冻结提交、两平台构建证据、测试、六风格实图与回放。报告分别记录规格符合性和制作质量，并列明实际复核者及实施者。本次选择不改变 CP1 签署时的决定文件与截图索引。

已指派会话「V1.1.4 冻结版本独立只读复核」（`01a23696-8f1a-79c0-9244-968e11b42424`）。该会话已确认接收并等待冻结材料。接收指派的回复仅作交接记录，复核结论以它收到冻结材料后的报告为准。

生成 CP1 页面时，将 W10 改版前两种窗口与默认样例的两次取证报告写入本机 `artifacts/cache/v114/review-inputs.json`。其 `before` 与 `sample` 对象各以 `1920x1080`、`1280x720` 为键，值为相应 NUnit XML 的项目相对路径。运行 `python tools/v114_review.py --require-complete`。每组截图按用例运行的 UTC 时间、通过结果及前后程序集 MVID 核对，目录里较新的 W1 中间轮次不会替换 W10 的改版前截图。分辨率巡检的两端另外按 `--before-run`、`--sample-run` 指定。

CP1 用户决定留存原文。交付协调者可根据真实决定整理 `evidence/v114/review/approvals.json`，其中每个文件引用是含 `path`、`sha256` 的对象，路径相对仓库根目录。CP1 的审阅包 HTML 与同目录 `evidence-index.json` 一起绑定，索引中每张截图按 SHA-256 复核。

| 字段 | 记录内容 |
| --- | --- |
| `version` | `p1.1.4` |
| `cp1` | 用户决定产生后记录 `status`（通过时为 `approved`）、`authority`（`user`）、ISO 日期 `at`，以及 `decision`、`reviewPack`、`evidenceIndex` 三个文件引用 |
| `cp1Followup` | 签署样例时保留了 954 条字高观测与 30 条墨线观测。冻结后保存原巡检的 `sampleReport` 引用、冻结 `sourceCommit` 与构建门禁中的六主题 `matrix` 引用。发布工具核对原问题类别及六份冻结报告逐项清零，签署页保留当时的测量结果。 |
| `independentReview` | `reviewer`、`implementers`、布尔字段 `independent` 与 `readOnly`、冻结 `sourceCommit`、`report` 文件引用，以及 `specification`、`productionQuality` 两项结论。两项都为 `passed` 方可制作发布计划 |

独立报告写入 `evidence/v114/review/final.md`。若报告与审批记录未由 Git 跟踪，在已提交的发布说明中分别加入 `<!-- V114 independent review SHA-256: <报告散列> -->` 和 `<!-- V114 approvals SHA-256: <审批记录散列> -->`。执行 `python tools/publish_v114_release.py --notes <发布说明.md> --replays <index.json>` 在本机核对发布计划。版本分支、远程指向、标签与已存在附件的检查沿用 V1.1.3 流程。实际上传使用 `--execute`，可加 `--expect-plan-sha256` 核对先前在本机生成的计划。CP2 用户试玩在预发行后进行。
