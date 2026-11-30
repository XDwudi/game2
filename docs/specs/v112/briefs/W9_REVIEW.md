# W9 独立只读复核：p1.1.2-rc.1 发布前

## 你的身份与边界

- 你是独立复核者。没有参与 V1.1.2 的实现，也不与实施者共用上下文。
- **只读**：
  - 可写的只有 `evidence/v112/review/`（报告与你自己的核对脚本、输出），以及你的会话临时目录。
  - 不改游戏代码、配置、测试、验收标准、交付脚本、任务文件或 STATE，不提交，不推送。
  - 不启动 Unity 编辑器。
  - .NET 测试宿主会写文件：规则宿主改写被跟踪的 `evidence/v05/rules/nunit-managed-report.json`（先备份、跑完还原并核对哈希）；会话宿主给它一个临时目录参数；表现宿主写出的 `managed-*.json` 移到临时目录。
- 输入版本：
  - 冻结提交写在 `evidence/v112/unity/build-gate.json` 的 `sourceCommit`（协调者预计是 `28fe6af6`，以门禁为准），分支 `codex/v1.1.2`。
  - 规则 p1.1.2，存档结构 9，美术 art1.1.1，Unity 6000.6.7f1（Mono）。
  - 冻结之后的提交只许改文档与证据，不许改 `DicePrototype/Assets`、`Packages`、`ProjectSettings`。你要核对这一点。
- git 不在 PATH 上：`C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd`，调用 git 的 Python 工具也要先把它加进 PATH。Python 是 `E:\anaconda3\python.exe`。
- 不得把空返回、工具失败或零项检查算作通过。每条结论注明依据：文件路径、命令及其输出，或你亲看的图片。区分“通过 / 有缺陷 / 未完成 / 有理由的不适用”。

## 先读

1. `AGENTS.md`、`docs/STATE.md` 顶部 V1.1.2 一节、`docs/tasks/P0-V112.md`（工作包、验收契约）。
2. 验收条件全文：`docs/specs/v112/UPDATE_PROPOSAL.md` 第 2 节（遗留问题 L1–L13 的“验收”列）与第 3.8 节（BY-01 至 BY-10）；任务文件“验收契约”的补充。
3. 规则规格 `docs/specs/v112/RULES_DELTA.md`（核对发布说明时用；§3.5 末段是用户对独木桥、万籁俱寂的决定，§8 是界面显示，§10 是实现裁定）。
4. 实施备注：`docs/specs/v112/W6_CALIBRATION.md`（校准与 BY-01/02/03/07/08 的数字）、`W5B_L5_NOTES.md`、`W4B_NOTES.md`、`W4_OPEN_READINGS.md`、`TEST_CHANGES.md`（尤其 W9 两节：第一次全量的 9 条失败与第二次的 2 条，逐条归因与改动）。

## 已由用户决定，不要重新判

- 方案第 6 节 D1–D10 全部取推荐方案（2026-11-28）。
- 独木桥第二版（本关只算最高一手）实测损失 68%–70%，用户看数后保留（2026-11-29）。
- 万籁俱寂改为附魔失效 + 封印点数最大的一颗提交骰，用户在四个候选里选定（2026-11-29）。
- L5 同名叠加超出的 6 张卡如何处理，待用户决定；照实记录，不要替用户判。
- 1,500 局确认运行通关率约 33.7%（规定的 300 局 BY-07 另算）；终局目标是否再提高，等试玩后由用户定。
- BY-10 与 L13 是真人试玩，归用户。
- macOS 真机启动没有结果，照旧记为缺口，不算失败。

## 复核项

### A. 冻结证据

- 读 `evidence/v112/unity/build-gate.json`，确认以下几点：
  - 身份字段是 p1.1.2、art1.1.1、存档结构 9、Unity 6000.6.7f1、Mono，`sourceCommit` 是冻结提交。
  - 期望数量是 EditMode 7347、PlayMode 391。
  - 三份 NUnit 报告是 1 份 EditMode 加 2 份 PlayMode（1920×1080 与 1280×720）。
- 用你自己的脚本解析这三份 XML：
  - 叶子用例数、通过数，失败、跳过、不确定都为 0，没有重名，名字集合等于发现清单。
  - 两份 PlayMode 报告里 `PLAY_ART07_CardReadability_ThreeFontsAtActual720Or1080` 的输出写的分辨率与报告标称一致。
  - 报告的 SHA-256 与门禁记录一致。
- 绑定文件（`*.binding.json`）：started 与 finished 两份快照里的文件哈希，与冻结提交中同一路径的 blob 内容一致。至少全量比一份报告，另两份可抽样。
- PDB 审计文件 `mismatches` 为 0，五个程序集齐全；源文件校验和对冻结 blob 重算。
- `git diff --stat <冻结提交> HEAD -- DicePrototype/Assets DicePrototype/Packages DicePrototype/ProjectSettings` 为空。
- `evidence/v112/unity/` 下还有不进门禁的报告（第一次、第二次全量与 W9 之前的运行），它们的结论见 TEST_CHANGES W9 两节；核对这些记载与报告本身是否相符，诊断运行的报告已移到 `artifacts/cache/v112/unity/diagnostic/`。

### B. 安装包

- 读 `evidence/v112/packages/` 下的收据与构建报告。
- 把 Windows 和 macOS 两个 zip 各解压到你的临时目录（不要解到仓库里），然后核对：
  - 包内的构建身份与门禁身份一致，包内配置与冻结提交的 `P0Config.json` 一致。
  - 文件清单与收据一致，大小与 SHA-256 一致。
  - 玩家说明里的版本号是 p1.1.2，与 `docs/PLAYER_README_V112.txt` 一致。
  - L2：macOS `Info.plist` 的 `CFBundleShortVersionString` 是 1.1.2。
- macOS 资源封印照 p1.1.1 复核的做法核对。

### C. 实机回放

- 读 `evidence/v112/replays/final/index.json`，确认以下几点：
  - 六套主题都有记录，各主题都走完全部步骤，终局阶段与最终关和轨迹一致。
  - 日志错误为 0。
  - 包的 SHA-256 与 B 项一致，轨迹文件的哈希与 index 一致，轨迹的规则版本是 p1.1.2。
- 亲看截图。至少每套主题看：开局对局、首领关的关卡情报（带“应对”一行）、首领关的对局、商店、关末结算、终局。挑首领关时优先挑 RULES_DELTA §8 有显示要求的减益：过路费（投掷按钮上的“−2 金”）、乾坤颠倒（骰子上的“按 x 计”）、出头鸟或万籁俱寂（提交预览里将被封印的骰子）、削级 / 打回原形 / 返璞归真（“本关按 x 级计算”）、凡人 / 釜底抽薪（“（减半）”）、缴械（“本手失效”）、独木桥（顶栏“本关只算最高一手”）。回放里没有遇到的减益，可以看冻结提交两档 PlayMode 全量运行生成的截图（`artifacts/cache/v112/w7/` 下，文件时间落在门禁报告的运行区间内），并写明来源。
- 逐张检查：文字截断或单字成行、角标盖住图标、占位图或缺图、数字和公式读数与轨迹或存档矛盾、商店全蓝 / 全红行（L1：“x 级 · 加成 +y”完整可见）。
- 写明你看了哪些文件。

### D. 规则与数值（BY-01 至 BY-09，遗留问题）

- 自己重跑并记录数字：
  - 规则宿主、会话宿主、表现宿主（协调者最近的数字是 4100 / 636 / 2481；命令与 p1.1.1 复核报告 `evidence/v111/review/final.md` D 节相同）。
  - Python：`python -m unittest discover -s tests -v`（L10 要求整套通过），至少还要单独报告 v112 黄金样例那一组。
  - 模拟器对拍：`dotnet tools/balance_sim/bin/Release/net10.0/BalanceSim.dll verify --n <你选的次数>`，覆盖不齐时加大次数。
- 核对 W6_CALIBRATION 引用的定稿运行（`evidence/v112/balance/` 下 `run_p112_t4_600`、`run_p112_final_1500`、全矩阵减益实验等）：文件里记录的配置哈希（L9）等于冻结提交 `P0Config.json` 的哈希；文件很大，用短脚本按需读字段。
- 规定的 300 局（种子 5000–5299）你自己跑一遍 `run --first 5000 --seeds 300 --threads 8`（参数以 `--help` 为准；会跑二十分钟以上），和登记的结果逐局比。
- 逐条给出 BY-01 至 BY-09 的结论与依据；BY-10 记为待用户。BY-04、BY-06 用配置检查；BY-09 结合 C 项与 PlayMode 的 U 系列测试（`V112BossPlayModeTests.cs`）。
- 遗留问题 L1–L13 按方案第 2 节“验收”列逐条给结论；L5 写明哪几张超出、证据在哪，处理方式记“待用户”。

### E. 发布说明核对

- 逐句对照 `docs/RELEASE_NOTES_V112_RC1.md` 里玩家能看到的说法，与冻结提交的 `DicePrototype/Assets/Game/Data/P0Config.json`、`RULES_DELTA` 是否一致。例如：
  - 减益从 39 个减为 31 个，删掉的九个名字。
  - 九个换效果的减益的说法，三个调数值的减益的新旧数值。
  - 乾坤颠倒的规则。
  - 首领关第 9、12、15、18、21、24 关的目标，第 6 关仍是 4,000；第 24 关原来 700 万。
  - 普通关、高压关“提高 7%–26%”的范围与起始关。
  - 已知问题里的三条是否属实（调试对局 150% 顶栏、模拟通关率、六张同名叠加卡）。
- 说法不准确就列出原句和事实。
- 包大小与 “W25 SHA-256” 一行由协调者在你交报告后再填，不算缺陷。

### F. 结论

- 分开给两个结论：**规格符合性**（对照 BY 条件、遗留问题验收与任务契约）和**制作质量**（安装包、画面、文字、证据链）。
- 列出缺陷，每条写严重程度：阻塞本次预发行，或可以带着发布、在说明里写明。写清复现路径或证据位置。
- 写一段“没有检查到的东西”。

## 交付

- 报告写成 `evidence/v112/review/final.md`，用中文。
- 报告第一段写清：冻结提交、复核时间、你实际运行过的命令及其结果数字、两个总结论。
- 核对脚本放 `evidence/v112/review/scripts/`，输出放 `evidence/v112/review/out/`（大文件不要放进去）。
- 交回时简短汇报：两个结论、阻塞项、非阻塞缺陷、未检查项。
