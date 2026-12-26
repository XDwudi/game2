# P1 实施记录：发布工具、版本号、发布记录

依据：[briefs/P1_DELIVERY.md](briefs/P1_DELIVERY.md)。从冻结到发布怎么做见 [DELIVERY.md](DELIVERY.md)，测试改动见 [TEST_CHANGES.md](TEST_CHANGES.md) 的 P1 一节。分支 `codex/v1.1.7-delivery`，从 `eb2ae2112` 开。没有冻结、打包、回放、推送或联网，没有启动过玩家程序。

## 做了什么

### 版本与身份

- `PrototypeBuild.cs`、`TestEvidence.cs`、`V072BatchTests.cs`、`GameApp.Art07.cs`、`ProjectSettings.asset` 的 `bundleVersion` 都换成本版的值，证据写到 `evidence/v117/unity/`，构建写到 `Builds/v117/`。构建身份和门禁绑定两份 V117 黄金样例。
- `GoldenScoresV116.json` 不能删：`V113GoldenTests`、`V116RulesTests`、`V111ShopTests` 直接用它的样例，`tools/v117_golden.py` 每次都把它的 3,175 份样例按本版规则重算一遍，`tests/test_v117_golden.py` 也读它。
- 工程里剩下的 `p1.1.6` 都是历史：旧样例的来历、旧记录的重放、注释里的出处。逐处看过，没有动。
- 五组旧 PlayMode 用例的截图改写到 `evidence/v117/ui/regress/`，不进 Git。

### 工具

| 文件 | 做什么 |
| --- | --- |
| `tools/v117_release_evidence.py` | 内容审核（153 张卡、七套骰组和特性、两种骰子、七种战利品、两份样例、三个生成器）、CP1 与独立复核的核对。宿主和分辨率矩阵的读法直接用 V1.1.6 的 |
| `tools/v117_delivery.py` | `identity`、`hosts`、`gate`、`approvals-template` |
| `tools/v117_player_texts.py` | 把配置里的栏位数写进玩家说明和发行说明，`check` 核对名称、骰子数、特性、栏位，不许剩 `待定稿` |
| `tools/v117_record_traces.py` | 选种子、录两遍、核对、写九条记录、配置差异和清单 |
| `tools/package_v117.py` | 打包。新增：八面骰的四个资源必须在包里，黄金样例不许在包里 |
| `tools/replay_v117.py` | 解压包回放和索引审核。新增：开局骰子、特性、特性不占栏位、八面骰的 7 和 8 |
| `tools/publish_v117_release.py` | 离线的发布计划，加 `--execute` 才联网。它从不推送 |

V1.1.6 的五个工具一个字没改。`tools/v114_resolution.py` 也没改：它在 evidence/*/unity/ 里找新出的报告，不认版本号。

门禁、打包、发布计划都不写死复核结论。`approvals.json` 里 CP1 的日期和原话必须能在 `docs/STATE.md` 的 CP1 一行里找到，确认页必须和提交 `a64a3aae1` 里的同一份逐字节相同。

### 回放记录

- 模拟器新增 `seeds` 模式：从起始种子往上找，给出满足条件的最小种子。结果只取决于配置，和线程数无关。
- 种子的规则：每条路线从 5000 开始，无尽从 5347 开始（V1.1.6 用的那个，那一局是为“满栏合成、钻石升级、进无尽”三个条件挑的）。条件写在 `tools/replay_v117.py` 的 `ROUTES` 里，配置变了重跑 `record` 就会重挑。
- 每条记录的文件头写明开局的骰子种类、特性、栏位和占用数，步骤上标出“买到八面骰”“改了一个面”“掷出 7 或 8”“7 或 8 计了分”。模拟器和游戏里的回放编译同一份判断代码 `Runtime/Verification/ReplayState117.cs`。
- 预置的解锁记录是 V1.1.6 格式的：标准骰组通关过一档，其余六套就开放。这样顺带查到旧记录能带过来。
- `VerifyCoreTrace116` 改名 `VerifyCoreTrace117`，只认本版配置录的记录，多查开局和标记。

下面是校准前那份配置（SHA-256 `a8a2566b…`）录出的九条。栏位定稿后（`556713e3…`，2026-12-26）已由协调者全部重录：八面主线换成种子 5005、350 步，其余种子和步数不变，两遍逐字节相同，`check --replay` 又录一遍仍相同。第二轮复核改了一句首领说明，配置变成 `1e5a2c96…`，同一天再全部重录一次，种子和步数都没有变，检查同样通过。入库的是最后这一套，以 `p117_traces.json` 为准。

| 路线 | 种子 | 步数 | 到哪里 | 录到了什么（括号里是第一次出现的步） |
| --- | --- | --- | --- | --- |
| `D1_std_main` | 5000 | 322 | 通关第 24 关 | 改面（85） |
| `D3_std_main` | 5000 | 435 | 通关第 24 关 | 改面（82） |
| `D1_std_endless` | 5347 | 519 | 通关后打到无尽第 3 关 | 满栏合成（140）、钻石升级（198）、进无尽（373） |
| `D1_oct_main` | 5000 | 276 | 通关第 24 关 | 掷出 7（5）和 8（17），7 计分（7）、8 计分（20），买到八面骰（51），改八面骰的面（109） |
| `D1_red_through-three` | 5000 | 44 | 打完三关，停在第 4 关前 | 改面（40） |
| `D1_elite_through-three` | 5000 | 38 | 同上 | — |
| `D1_ladder_through-three` | 5000 | 47 | 同上 | 改面（45） |
| `D1_pairs_through-three` | 5000 | 36 | 同上 | — |
| `D1_gold_through-three` | 5000 | 35 | 同上 | — |

一次完整的 `record`（找种子、录两遍、比对）用了 29 分钟（6:07 到 6:36），换栏位的那次 25 分钟（6:40 到 7:05），两次都是在校准占着 10 个线程的时候跑的。八面骰和无尽两条最慢，机器空下来会快。

## 和任务书不一致的地方

1. V1.1.6 的说明文件叫 `W9_DELIVERY.md` 和 `W9_REPLAY.md`，任务书给的链接是对的，但没有叫 `DELIVERY.md` 的旧文件。
2. 任务书说打包工具“现在只有旧文件名”的排除名单。V1.1.6 的打包工具里没有这样的名单。新工具从原生构建报告里查：`Assets/Game/Data/` 下除 `P0Config.json` 以外的样例文件出现在包里就拒绝，新旧样例都算。
3. 八面骰没有数字贴图，也没有自己的材质文件。数字是网格，骰身和数字用六面骰也在用的着色器。查的是四个资源：`DieModel117_d8.asset`、`dice_body_d8_v117.fbx`、`dice_numerals_v117.fbx`、`Dice114Body.shader`，按路径和 GUID。
4. `PLAY_V26_ReleaseNavigationSmoke…` 不读记录文件，它自带九条命令。改的是版本号。
5. 工作区的 `ProjectSettings.asset` 改过公司名和产品名，并用 `skip-worktree` 藏着，`git status` 看不出来。在这样的工作区冻结，测试和构建绑定的就不是提交里的文件。`identity` 和 `gate` 现在会查出来并拒绝，所以冻结要在主目录做。提交里只改了 `bundleVersion` 一行。
6. 任务书没有要的几样：`approvals-template`（打印审批记录的骨架，结论留空）、`tools/v117_player_texts.py`、`tests/test_v117_delivery_doc.py`（逐条核对 DELIVERY.md 里的命令）、一组在编辑器里走打包回放代码的 PlayMode 用例。

## 验收

EditMode 和 PlayMode 的数字读自 `evidence/v117/unity/` 里的原始 NUnit XML。这些 XML 是开发中的运行，没有进 Git，冻结时要重跑。`artifacts/` 也不进 Git。

| 编号 | 命令 | 结果 | 证据 |
| --- | --- | --- | --- |
| P1-1 | `python -m unittest tests.test_v117_delivery tests.test_v117_delivery_packages tests.test_v117_player_texts tests.test_v117_delivery_doc tests.test_replay_v117` | 72 项全过（22、20、4、4、22） | `tests/` |
| P1-1 | `python -m unittest tests.test_v116_delivery tests.test_v116_delivery_packages tests.test_replay_v116 tests.test_v116_balance_sim` | 67 项全过。`test_v116_delivery.py` 有两项改成和发行提交比，见 TEST_CHANGES P1-05 | `tests/` |
| P1-2 | `python tools/v117_record_traces.py record`，再 `check --replay` | 九条都录到，两遍逐字节相同；`check --replay` 又录一遍，仍然相同 | `evidence/v117/balance/` |
| P1-2 | 游戏规则重放：EditMode `V117ReleaseTraceTests` | 每步状态散列都对上，含在下面的 EditMode 全量里 | 同 P1-3 |
| P1-2 | `record --config artifacts/cache/v117/p1/slots_minus1.json --out artifacts/cache/v117/p1/slots_minus1` | 六套栏位各减 1 的配置也录全，两遍相同 | `artifacts/cache/v117/p1/slots_minus1/` |
| P1-3 | EditMode 全量，`V072BatchTests.RunEditMode` | 9,776 项，9,774 过，2 败。失败的正是 `PlayerVerificationBindingTests` 两项 | `nunit-20261226-124000.xml` |
| P1-3 | 三个 .NET 宿主和 Python 全套，`python tools/v117_delivery.py hosts` | 在提交 `72088ff45` 上全过：规则 5,658，会话 892，表现 3,033，Python 999 | `artifacts/cache/v117/p1/hosts-72088ff45/hosts.json` |
| P1-4 | PlayMode，`-Filter PLAY_V115_,PLAY_V15_SE,PLAY_V26_,PLAY_V117_P1` | 1080p 52/52，720p 52/52，四个指定用例都在里面 | `nunit-20261226-115506.xml`、`nunit-20261226-121117.xml` |
| P1-4 | PlayMode，截图改了去处的五组 `PLAY_W7A` 到 `PLAY_W7D`、`PLAY_W8A`、`PLAY_W8B`、`PLAY_W9_L7` | 1080p 40/40，720p 40/40 | `nunit-20261226-112835.xml`、`nunit-20261226-113523.xml` |
| P1-5 | 每次 PlayMode 之后 `git status --short` | 没有已跟踪的图片变动 | — |
| P1-6 | 见下表 | 都拒绝 | `tests/` |
| P1-7 | `python -m unittest tests.test_v117_delivery_doc` | 4 项全过：每条 Python 命令对照 `--help`，Unity 入口、脚本、路径、链接都存在 | `tests/test_v117_delivery_doc.py` |

`PlayerVerificationBindingTests` 两项失败，是因为本机不进 Git 的 `BuildIdentity.json` 还是 p1.1.6 的。冻结时 `v117_delivery.py identity` 按新配置重写它，这两项就比较同一份配置，应当转绿。这一步没有试过。

P1-6 的错误输入和拒绝它的测试：

| 输入 | 测试 |
| --- | --- |
| 版本不一致 | `test_a_wrong_version_or_a_stale_identity_is_refused`、`test_a_build_of_another_version_or_with_other_golden_files_is_refused`、`test_mac_bundle_must_name_this_version` |
| 包里带样例 | `test_no_sample_file_may_be_in_the_player` |
| 缺八面骰资源 | `test_every_part_of_the_eight_sided_die_must_be_packed_under_its_path_and_guid` |
| 少一条回放 | `test_a_missing_replay_blocks_the_release`、`test_a_missing_repeated_or_moved_route_blocks_the_release` |
| 缺审批或散列不对 | `test_missing_or_changed_approvals_are_refused`、`test_the_recorded_decision_and_the_page_the_user_saw_are_required` |

另外试了两样冻结时要用的东西：PDB 审计 5 个程序集、460 份源码、0 处不一致（`artifacts/cache/v117/p1/pdb-p1.json`）；分辨率矩阵的驱动在本版上跑了默认风格 1280×720 一档，1/1 通过（`artifacts/cache/v114/resolution/after/p1-smoke/`）。

换栏位要改哪些测试，也在临时副本里试过：六套全换成别的数，按 DELIVERY.md 第 0 步的表改完期望值，规则宿主 5,658/5,658，表现宿主 3,033/3,033，`test_v117_config` 14/14。会话宿主 892 项里剩 10 项：8 项是回放记录还没按新配置重录，2 项是那个副本没有检出 V1.1.5 的旧记录。

## 没做的

- 没有构建、打包、回放，也没有跑过 `identity` 和 `gate` 的真实流程。这些工具只有单元测试和离线的假包验证过，第一次真跑在冻结时。
- 没有跑 PlayMode 全量，也没有跑完整的十一档分辨率。
- Mac 真机启动不在这个任务里。

## 协调者接着做

1. 合并。`codex/v1.1.7` 上比本分支多三个提交（第一轮独立复核的修复）。`git merge-tree` 试合并只有一处冲突：TEST_CHANGES.md 的结尾，两边各加了一节，都保留即可。 合并后重跑 EditMode 和三个宿主。
2. 校准结束后按 [DELIVERY.md](DELIVERY.md) 第 0 步改栏位和表里的测试，按第 1 步重新生成。现在入库的九条记录属于现在这份配置，配置一变就要重录。
3. 读一遍玩家说明和发行说明的正文。第一轮复核的修复要不要写进发行说明，由协调者定。
4. 在主目录冻结，按 DELIVERY.md 第 2 到第 11 步走。CP1 那一行在 `docs/STATE.md` 里不要改写，门禁按原文找日期和原话。
5. `docs/STATE.md` 里 P1 的状态由协调者更新，本分支没有动。
