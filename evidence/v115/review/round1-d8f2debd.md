# V1.1.5 冻结版本独立只读复核报告

**规格符合性：有缺陷。** V115-D04 要求清除旧存档后提示玩家。冻结版沿用静默清除，双窗 PlayMode 也明确断言没有提示。

**制作质量：未完成。** 六套主题的新局面板及 Windows 成品选档、计分和解锁画面已复验。现有原图未覆盖三张新卡的商店、详情和紧凑槽，也缺少商店货架与战利品的升级画面取证。

| 项目 | 记录 |
|---|---|
| 日期 | 2026-12-08，美国东部时间 |
| 冻结版本 | `codex/v1.1.5`，`d8f2debdfe7afa3ab2b9ac4a9517e8c0823603c1`。当前分支 HEAD 为 `617f28db5c990f1ff51552c6ee50d9e0ca7e312b`。`git diff --stat d8f2debd HEAD -- DicePrototype tools tests` 为空，三个目录的已跟踪工作树文件也无差异。 |
| 复核者 | Codex 独立只读复核会话 `01a254b3-c7f3-7231-a3b7-1f38ca97a9bb` |
| 实施方 | Claude 协调会话。Codex W8A、W8B、W9A、W9B 会话。W4、W5、W5B、W9C 子代理。 |
| 独立性与运行范围 | 本会话未参与 V1.1.5 的实施。直接读取已封存的运行记录、原始 PNG、ZIP 与冻结源码，并运行只读检查。游戏运行证据来自实施方的冻结测试、分辨率巡检和解压回放。 |
| 版本绑定 | Unity `6000.6.7f1`、Mono、规则 `p1.1.5`、美术 `art1.1.5`、存档结构 11。复算配置 SHA-256 `3f9df7c1842c2140c9869ee7290f5ed03fca8772122b2e67d9ac3ce48bbe3650`，门禁 SHA-256 `e18bd748182fbf6dc16c0f75ee874a5d31e9f63957a67e4d43c570e1f93682c1`。总索引 SHA-256 `81b5108b4c778edbfd956ec55fdbbc9bd3f99f7ee5ddf67d5ea557cf32638308`，索引内 25 份文件的散列逐一相符。[总索引](../../../artifacts/cache/v115/review/inputs.json) · [门禁](../unity/build-gate.json) |

## 原图复验与发现

- **新局面板。** 从六份报告定位并打开 18 张 `01-new-run.png`。尺寸为 1280×720、1920×1080、3440×1440。五个框互不重叠，状态、说明和终关目标留在框内。复核五句说明的实际断行，“新卡”“构筑”等词完整。未解锁档显示灰底，选中档以浅色底和勾选标记表示，只有“开始”采用主动作按钮的实色与立体边。双窗用例证实锁档不可点。六套完整矩阵的 990 张 PNG 和 990 份帧 JSON 均与索引匹配。[矩阵索引](matrices.json) · [瑞士 720p](../../../artifacts/cache/v114/resolution/after/freeze-d8f2debd-v115-swiss-r1/1280x720/01-new-run.png) · [漫画 1080p](../../../artifacts/cache/v114/resolution/after/freeze-d8f2debd-v115-comic-r1/1920x1080/01-new-run.png) · [玻璃超宽](../../../artifacts/cache/v114/resolution/after/freeze-d8f2debd-v115-glass-r1/3440x1440/01-new-run.png)
- **手册和计分。** Windows 手册只列一行散点，显示 Lv.0 / 12、×1。指定升级里散点由 ×1 升到 ×3，全蓝、全红两行均写“牌型倍率”。另打开 720p 编辑器实际捕获的“颜色与红组”页，两行均写“牌型倍率”，该图处于调试上限环境。成品逐步明细显示“两对 ×4、全蓝 +1”共同形成 ×5，基础 22 到 110，颜色未进入加成行。回音壁和步步高升各一行有双窗自动断言。[成品手册](../replays/final/trace-01/default/01-handbook.png) · [指定升级](../replays/final/trace-01/default/15-study114.png) · [颜色页实图](../../../artifacts/cache/v111/w9a/1280x720/handbook-colors.png) · [逐步明细](../replays/final/trace-01/default/12-score-steps.png)
- **Windows 成品回放。** 打开一档六主题与三档默认的选档、关卡预览、暂停和终局原图。种子 5000 的一档首关目标 120，六局均在第 24 关通关，显示“已解锁 二档”。三档预置二档通关记录，选三档后首关目标 150，终局显示“已解锁 四档”。日志、轨迹和 217 张原图的散列逐项吻合。图中右下角的 `Development Build` 与该版构建配置一致。[回放索引](../replays/final/index.json) · [一档选档](../replays/final/trace-01/default/03-new-run.png) · [一档终局](../replays/final/trace-01/default/30-final-RunWon.png) · [三档选档](../replays/final/trace-02/default/03-new-run.png) · [三档终局](../replays/final/trace-02/default/30-final-RunWon.png)
- **三张新卡的源图与图标。** 从入库清单打开六套主题各三张 1254×1254 RGBA 原图和 160×160 图标，在 64 px、32 px 检视缩图。步步高升的四骰竹节、回音壁的骰与弧墙、水涨船高的盆船与水位桩在六套均可区分。三彩图标自动裁框的取舍与记录一致，C160 墙端与 C161 桩下段缩短，骰、墙、船仍在。交互场景覆盖见 F02。[源图与图标清单](../../../tools/art_v11/install_manifests/v115-install.json) · [三彩裁切对照](../../../artifacts/cache/v115/art/crops/auto-vs-override.png) · [入库记录](../../../docs/tasks/P0-V115.md:130)

**F01 · 旧局清除时没有提示，影响 D04。** 用隔离配置在 V1.1.4 留一个进行中的正式对局，退出后以同一存档位置启动 V1.1.5。冻结源码按信封里的版本号识别并清除旧文件，`Load()` 在没有本版存档时返回空且保留空提示。双窗通过的 `PLAY_V11_OLDSAVE_IncompatibleSaveIsRemovedWithoutReminderAndMenuShowsNoSave` 用旧结构夹具确认了这一行为。玩家只看到“暂无存档 · 开始你的第一局”。历史 V1.1 用户决定要求静默清除，现行 V1.1.5 的 §5.4、规则增量 §9 和 D04 均写明需要提示。按本次明确验收条件判为有缺陷。[冻结存档入口](../../../DicePrototype/Assets/Game/Runtime/AtomicSaveStore.cs:100) · [冻结用例](../../../DicePrototype/Assets/Game/Tests/PlayMode/Art07SettlementLegacyPlayModeTests.cs:115) · [现行方案](../../../docs/specs/v115/UPDATE_PLAN.md)

**F02 · 三张新卡缺少指定场景的实图，制作质量未完成。** 在已绑定的矩阵中按资源路径和卡名查 C159–C161，在回放中核对取样的货架、终局构筑及帧文案。矩阵的 `14-illustrations` 只展示旧卡，回放取样也未取得这三张卡在六套主题的货架、详情和紧凑槽原图。旧的 `PLAY_W9A_NewArtInThePlayRowTheShopAndTheDetailOfEveryStyle` 用的是 C154–C156。源图、导入与像素取舍可查，实图裁切、遮挡及与邻卡的组合效果仍欠证据。[矩阵插画原图](../../../artifacts/cache/v114/resolution/after/freeze-d8f2debd-v115-default-r1/1280x720/14-illustrations.png) · [旧取证夹具](../../../DicePrototype/Assets/Game/Tests/PlayMode/W9aReviewCapturePlayModeTests.cs:84) · [W8B 报告](../../../docs/specs/v115/W8B_REPORT.md)

**F03 · 边界与连携的运行覆盖不足，影响 R03、R05。** 在黄金来源的 `v115_card_coverage` 中，53 张均有命中和未命中，37 张有明确边界标签。其余 16 张为 C03、C06、C14、C24、C60、C65、C80、C82、C83、C92、C105、C137、C142、C144、C153、C158。部分命中本身接近边界，但未能为这 16 张逐一确认独立边界断言。会话宿主可定位到 C60 的旧商店改骰成长用例，C161 的新用例核对计分成长计划。未定位到逐一验证卡牌改面后 C60、提交后 C161、实际使用道具后 C135 各自只累计一次的冻结会话用例。现有记录不足以判定三条连携全过。[黄金来源](../rules/golden-provenance.json) · [会话结果](../hosts/freeze-d8f2debd/session-results.json) · [实际用道具入口](../../../DicePrototype/Assets/Game/Core/Session/GameSession.cs:591)

**F04 · 35 张成长卡的四处读数已验，实际成长后的同步覆盖仅查到 C56，影响 U03。** 复查 `PLAY_V115_U03_All35CountersAgreeOnTableShopHoverAndResult`。该用例在三个场景各预填 0 和一个成长量，检查对局、构筑图块、浮窗及结果页。真实提交前后的四处对照用例为 C56。两档测试均通过；其余卡的实际增长事件及四处读数同步仍缺对应运行结果。[35 卡夹具赋值](../../../DicePrototype/Assets/Game/Tests/PlayMode/V114GrowthJourneyPlayModeTests.cs:227) · [C56 真实提交用例](../../../DicePrototype/Assets/Game/Tests/PlayMode/V114GrowthJourneyPlayModeTests.cs:327)

**F05 · 颜色与散点的部分升级入口缺实图，影响 U01。** 双窗的 U01 用例覆盖手册与指定升级，两处文字和散点唯一性已确认。打开成品 `14-Shop-normal`、`27-loot` 和矩阵的同类页时，取样货架未摆颜色升级，战利品抽到的是卡牌。源码把颜色的“牌型倍率”文案接入两个入口，现有画面不足以判断这两处的实际可读性与散点呈现。[颜色及散点用例](../../../DicePrototype/Assets/Game/Tests/PlayMode/V115ScorePlayModeTests.cs:25) · [商店原图](../replays/final/trace-01/default/14-Shop-normal.png) · [战利品原图](../replays/final/trace-01/default/27-loot.png) · [战利品文案入口](../../../DicePrototype/Assets/Game/UI/GameApp.Loot15.cs:243)

## §11 逐条判定

以下 33 项编号均带 `V115-` 前缀。B07、B08、B10 的结论只判定报告与原始数据的一致性。T02、A02 按 CP1 签署范围归用户，X01 留给 CP2。CP1 索引的 11 个签署文件散列均相符。[验收条件](../../../docs/specs/v115/UPDATE_PLAN.md) · [CP1 决定](../../../docs/specs/v115/CP1_DECISION.md) · [CP1 索引](../../../docs/specs/v115/CP1_INDEX.json)

| 编号 | 方法与原件结果 | 结论 |
|---|---|---|
| R01 | 运行 `v115_config.py --check`、`--diff-rules`。逐项对 §4、§5 核对颜色、牌型、50 张卡的参数与触发类型、C159–C161 新增与唯一池、散点引出的 C43 联动、五档曲线、旧关卡目标移除、结构与内容数。曲线与定稿校准配置一致。[规则增量](../../../docs/specs/v115/RULES_DELTA.md) · [定稿曲线](../../../docs/specs/v115/W6_CALIBRATION.md) | 通过 |
| R02 | 运行 `v115_golden.py check`，生成结果和来源记录逐字节一致。独立 Python 期望值含 271 个手算新例与 2,311 个旧输入重算。冻结 EditMode 的沿用类名 `V113GoldenTests` 对 `GoldenScoresV115.json` 的 2,582 个计分例、183 个规则函数向量逐例通过，另核 8 个货架和 13 个解锁向量。手算 N071 得 15×10×1.5＝225，N095 得 floor((23+2×25)×2.5)＝182，N178／179 得 floor(23×2.5×3)＝172 与 20×2.5×2.2＝110，对应成长 +0.20／+0.10。[独立来源](../rules/golden-provenance.json) · [黄金数据](../../../DicePrototype/Assets/Game/Data/GoldenScoresV115.json) · [EditMode](../unity/nunit-20261208-022340.xml) | 通过 |
| R03 | 查规则宿主、来源覆盖表和冻结 EditMode。命中、未命中 53/53，R-01 至 R-13 全有对应例。37/53 有明确边界标记，余项详见 F03。[规则宿主](../hosts/freeze-d8f2debd/rules-results.json) | 未完成 |
| R04 | 对照成长读取与应用代码、黄金的模仿和成长计划、B35 会话用例与 `SAVE_V09_GrowthPoolRetriggerSlotsAndStageIncomeSurviveARealJsonRoundTrip`。N183 用成长前的值计算 16×9×4＝576，两张其他卡各写一次，C161 只得一个 +0.50 条目。模仿无独立成长，GrowthHalf 只影响读取，真实 JSON 往返保持已存的成长值。[规则宿主](../hosts/freeze-d8f2debd/rules-results.json) · [会话宿主](../hosts/freeze-d8f2debd/session-results.json) | 通过 |
| R05 | 查会话结果及 C60、C161、C135 真实入口。已核提交和结算的改面标记、成长计划与道具事件连接到正确实例。三条各自的正式命令及去重断言缺冻结运行结果。见 F03。[提交入口](../../../DicePrototype/Assets/Game/Core/Session/GameSession.Submission.cs:514) · [会话结果](../hosts/freeze-d8f2debd/session-results.json) | 未完成 |
| R06 | 对冻结 `Core/Rules` 与 `Core/Session` 搜索否决分支，再读相对基线的 15 个变更文件。统一长度函数从 5 开始，按 C29 来源逐张减到至少 2。C158 用 112/100 的幂，C160 仅为卡牌提供基础分。未发现小顺／大顺分型、全局再计加分、线性回旋镖或全局 4 连开关。[计分源码](../../../DicePrototype/Assets/Game/Core/Rules/ScoreCalculator.cs:59) · [规则读法](../../../docs/specs/v115/W4_OPEN_READINGS.md) | 通过 |
| D01 | 独算 120 个普通目标和 40 个高压目标。第 2 关高压五档为 360、420、450、480、630，第 23 关为 6000 万、8100 万、1.35 亿、2.1 亿、5.25 亿。B11 厚墙 ×1.6 的 30 个可配目标、B31 天堑 ×2.5 的 5 个目标均为偶数。冻结的逐档逐关断言与会话目标路径一致。[曲线用例](../../../DicePrototype/Assets/Game/Tests/EditMode/Rules/V115ConfigTests.cs:31) · [会话入口](../../../DicePrototype/Assets/Game/Core/Session/GameSession.cs:224) | 通过 |
| D02 | 核双窗按钮与正式通关用例、记录重开和调试／练习排除用例、七份回放的记录前后值。一档六次 0→1，三档一次 2→3。[难度用例](../../../DicePrototype/Assets/Game/Tests/PlayMode/V115DifficultyPlayModeTests.cs) · [成品回放](../replays/final/index.json) | 通过 |
| D03 | 核正式记录的结构与 D03 两组 EditMode 用例。记录独立于规则版本。旧记录保留最高单手，坏档在有可读备份时恢复，无可读备份时回到仅一档且无异常。[持久化用例](../../../DicePrototype/Assets/Game/Tests/EditMode/Presentation/V115DifficultyRecordTests.cs) · [EditMode](../unity/nunit-20261208-022340.xml) | 通过 |
| D04 | 难度字段进入本局状态及序列化，档位选定后续局读取该字段。旧结构的清除已验，现行要求的通知与冻结实现及双窗用例相反。见 F01。[存档入口](../../../DicePrototype/Assets/Game/Runtime/AtomicSaveStore.cs:100) · [720p PlayMode](../unity/nunit-20261208-043656.xml) | 有缺陷 |
| D05 | 六主题三个尺寸的 18 张新局图逐一检查。复核无重叠、无越框、按整词断行、灰态锁档和唯一主动作强调色。选中档的浅底和勾选按 CP1 认可的选中态计。加双窗几何与锁定交互用例。[原图入口](matrices.json) · [1080p PlayMode](../unity/nunit-20261208-033201.xml) | 通过 |
| D06 | 比较成品选档、关卡预览、暂停和终局难度。D06 双窗用例另检查菜单的最高通关档、调试赢局无解锁和首次正式赢局提示。[双窗用例](../../../DicePrototype/Assets/Game/Tests/PlayMode/V115DifficultyPlayModeTests.cs:95) · [回放](../replays/final/index.json) | 通过 |
| D07 | 对照唯一目标源 `difficulties[].normalTargets`，复算相邻关步长 1.10714–2.80，同一关跨档非递减。查冻结反例，覆盖档数、曲线长度、非偶数、TargetPercent 后奇数、上下步长与档间倒退。[配置反例](../../../DicePrototype/Assets/Game/Tests/EditMode/Rules/V115ConfigTests.cs:50) | 通过 |
| U01 | 复看手册、指定升级与实际颜色页。唯一散点行、升级值和“牌型倍率”通过双窗断言。普通货架和战利品的对应升级未在实图中得到验证。见 F05。[双窗用例](../../../DicePrototype/Assets/Game/Tests/PlayMode/V115ScorePlayModeTests.cs:25) | 未完成 |
| U02 | 手算成品 110 分并核 `ScoreExplanationTests`。两档 U02 用例在有 C03、C159、C160 的真实提交后打开逐步明细，核到“全红 +1.5”属于牌型倍率、回音壁和步步高升各一行、重建总分等于实际分。[成品明细](../replays/final/trace-01/default/12-score-steps.png) · [双窗用例](../../../DicePrototype/Assets/Game/Tests/PlayMode/V115ScorePlayModeTests.cs:74) | 通过 |
| U03 | 35 项配置清单与两种成长预填状态的四处读数均通过双窗。实际触发后的四处同步仅定位到 C56 用例。见 F04。[1080p PlayMode](../unity/nunit-20261208-033201.xml) · [720p PlayMode](../unity/nunit-20261208-043656.xml) | 未完成 |
| T01 | 双窗 `PLAY_V115_CARD02_All153FacesUseConfiguredValuesAndText` 覆盖全部 153 张。按签署文字表核 53 张，短句最长 16 码点。另查 C43 联动文案。只读重算 `TEXT_CHANGES.md` 字节一致，231 行变更。断行词表 249 词对 1,295 条文字，术语扫描 140 文件／3,654 字符串，违规和失效例外均为零。[文字登记](../../../docs/specs/v115/TEXT_CHANGES.md) · [签署卡文](../../../docs/specs/v115/CARD_TEXT.md) | 通过 |
| A01 | 18 组来源记录与 36 个入库文件齐全。只读 `install_art.py --batch … --check` 返回 `BATCH_CHECK_OK W8B files=36 retired=0`。两份 Unity 集成日志记录 187 个默认插画、3 项重导入及 1,000 项主题资源。冻结 W22i 测试通过。运行构图取证另见 F02。[入库清单](../../../tools/art_v11/install_manifests/v115-install.json) · [插画导入日志](../../../artifacts/cache/v115/unity/integrate-V09Setup.log) · [主题导入日志](../../../artifacts/cache/v115/unity/integrate-V22iArtSetup.log) | 通过 |
| S01 | W5 原始 `verify` 为 300,000 手、0 差异，70 个新规则计数均为正，最低 28。核对该输入配置相对冻结版的非文字差异仅为曲线，`verify` 自己抽样关卡目标。W5 冻结实现至本版快速计分及规则核心无差异。W6 五档合计 228,480 次提交预测、0 差异。协调者记载的 400,000 次为补充，结论采用可核原始结果。[W5 原始数据](../../../artifacts/cache/v115/w5/verify_p115.json) · [W6 路径与结果](../balance/W6_FINAL_CHECKS.txt) | 通过 |
| B01 | 按种子、档位、配置 SHA 核原始运行，合并无重叠的批次。候选配置的当前档曲线与定稿一致。种子 5000–5299 的胜局数为 143、116、78、61、17，每档 300 局。每档 1,500 局为 723、631、458、307、66，通关率 48.2%、42.1%、30.5%、20.5%、4.4%，两套阈值均满足。[运行路径](../balance/W6_FINAL_CHECKS.txt) | 通过 |
| B02 | 按每局失败关的类型复算首领失败占比，五档为 336/777、365/869、433/1042、520/1193、599/1434，均 ≤50%。[运行路径](../balance/W6_FINAL_CHECKS.txt) | 通过 |
| B03 | 一至四档到第 8 关结束的失败数为 73、79、111、106，每档 1,500 局，均 ≤10%。前六关按项与 p1.1.4 比较，一至四档不过基线，一至三档逐档放宽，五档第 2–6 关严格高于四档。[曲线与运行记录](../../../docs/specs/v115/W6_CALIBRATION.md) | 通过 |
| B04 | 按到达该关的局数重算各关通过率。五档各自最低均在第 24 关，分别为 90.72%、89.89%、81.21%、77.53%、64.08%，满足四档 75% 与五档 60% 下限。[运行路径](../balance/W6_FINAL_CHECKS.txt) | 通过 |
| B05 | 重算三档 458 个通关构筑。247 局同点（53.9%），葫芦 95、散点 50、对子 30，三类各超过 5%。颜色 20、顺子 15、无升级 1。即使排除无升级局，非同点仍占全部通关局 45.9%。[三档统计](../balance/W6_FINAL_CHECKS.txt) | 通过 |
| B06 | 从终局等级复算 2,736/13,965＝19.6%，从购买、指定升级及战利品事件复算 2,597/12,864＝20.2%。采用用户已签署的贴线接受。[CP1 签署](../../../docs/specs/v115/CP1_DECISION.md) · [事件复算](../balance/w6_d3stats.py) | 通过 |
| B07 | 逐局按持有卡 ID 去重。只有 C125 抛光匠 42.8%、C58 老当益壮 42.6% 超过 40%，与报告一致。[原始三档运行](../../../artifacts/cache/v115/w6/r4/run_r4_D3_5000x1500.json) | 通过 |
| B08 | 查 17×40 局及对应旧版原始结果。14 组有同目标基线且胜局均不少于基线，3 组涉及旧版无此卡。和方案旧目标比较是 4/11 组不少于旧值。没有段中位数超过 8，原始汇总最高约 4.156（单刀赴会＋观众席）。[两种基线及逐组数据](../balance/B08_GRANTS.md) | 通过 |
| B09 | 将旧／新 1,733 行按编号和构筑标签配对，重算低于 0.9 倍共 75 行，去掉约定三类后 14 行。两套规格的设定成长值有 262 行不同，例如中期 C11 的 800／1,500，结论对应方案所指定的构筑对照。[混合对照及原始路径](../balance/combos_compare_p115.json) | 通过 |
| B10 | 用三档种子 5000–5299 的 300 局重算，购买率以出现次数为分母，78 个通关局做终局持有统计。12 张为滥竽充数、再来三次、精兵简政、顺水推舟、红色主义、雇佣兵、杂牌军、骰子复制、状元插金花、三足鼎立、谢幕、背水一战，均与报告一致。[逐卡比例](../balance/W6_FINAL_CHECKS.txt) | 通过 |
| B11 | 核 same/L 的 35 个同构筑对照，其设定成长值逐项相同。最高关卡总分约 612,582,117／617,287,584，比例 0.9924。逐组最低 0.9587，超过 0.95。[同点对照](../balance/combos_compare_p115.md) | 通过 |
| Z01 | 三份原始 NUnit 的实际用例全名逐一比对冻结发现名单及门禁名单。EditMode 8,211，1080p 与 720p 各 562，无重名、漏项、失败、跳过或不确定项。规则／会话／表现宿主原始结果分别 4,580／643／2,856，Python 783，均通过。门禁 10,357 个文件逐项散列匹配。5 个程序集的 MVID 和 DLL SHA 对应两份发现名单，368 个 PDB 文档散列与工作树相符。[门禁及绑定](../unity/build-gate.json) · [PDB](../unity/pdb-audit-d8f2debd.json) · [宿主](../hosts/freeze-d8f2debd/hosts.json) | 通过 |
| Z02 | 对基线测试树核差异和两份登记，抽查 T-026、T-036、T-043、T-045。T-026 保留 50,000 目标及十倍、动画、安全区等检查，按冻结规则复算为 507,546。T-036 由原种子的两件升级改为按实抽升级逐件检查，钉住件数并保留 I08/O04/O08 和实墨门槛。新种子货架不覆盖原来的特定颜色升级画面，见 F05。T-043 迁移签署文件夹具并保持拒绝条件。T-045 184→187，其余集合、资源字节及绘制条件保留。未发现为通过而删用例或降低与版本无关的阈值。旧冻结的 Python 失败、构建前发现的 F-003 均有记录与新版重验。[测试改动](../../../docs/specs/v115/TEST_CHANGES.md) · [规则断言登记](../../../docs/specs/v115/TEST_CHANGES_RULES.md) · [冻结处置](../../../docs/specs/v115/DELIVERY.md) | 通过 |
| Z03 | ZIP 的 SHA 及全部 313 个成员与 Windows 收据逐项吻合。逐份核七套播放器记录与轨迹 SHA、解压路径、构建 GUID、档位、命令计数、终局和日志。一档每局接受 360 条开局后命令，三档 306 条，均在第 24 关 `RunWon`、日志错误 0。选档与下一档解锁均有实图及记录前后值。[成品回放](../replays/final/index.json) · [Windows 收据](../packages/DicePrototype-p1.1.5-win-x64.zip.json) | 通过 |

## 产品绑定与剩余缺口

| 产物 | 构建 GUID | ZIP 大小 | ZIP SHA-256 |
|---|---|---:|---|
| Windows x64 | `cea02c5217594662a3cf814e138c367e` | 465,882,741 字节 | `cabb7e5d9a49ad570a7901b0fcccabd2fa50330934dca313cf62d9ed3bbf11f5` |
| macOS Universal | `69f73bccee234089826859c1a5248941` | 506,299,612 字节 | `8fbb8df506bad340d6084039aa57b08374106ae55c6abfae576a0ce51a8210d4` |

- **冻结处置。** `0969f915 → e32d2a7f` 的产品范围差异只是 Python 发布包签署索引夹具。旧轮 3 失败、3 错误均保留。下一冻结的 F-003 修正在构建入口将旧的 150 卡／13 牌型改为 153／14。最终版本重跑三套 NUnit、宿主和矩阵，随后双平台零构建错误出包。[冻结运行记录](../../../docs/specs/v115/TEST_CHANGES.md:97) · [构建检查](../../../DicePrototype/Assets/Game/Editor/PrototypeBuild.cs)
- **macOS 实机未验证。** ZIP 315 个成员逐项匹配收据，六个 Universal 可执行文件的 Mach-O 头均含 x86_64 与 arm64。构建 80 条告警。真机启动、Gatekeeper 和 Metal 画面缺实际设备证据。[Mac 构建](../unity/build-macos-69f73bccee234089826859c1a5248941.json) · [Mac 收据](../packages/DicePrototype-p1.1.5-macos-universal.zip.json)
- **冻结复核缺口。** F01 是已确认的规格差异。F02、F03、F04、F05 各有尚待补齐的画面或定向运行证据。移动端在本轮桌面包范围外，未验证。CP2 的难度手感、发育空间、选档与解锁体验仍由用户试玩判定。[复核任务书](../../../docs/specs/v115/briefs/W9R_INDEPENDENT_REVIEW.md) · [交付契约](../../../docs/specs/v115/DELIVERY.md)
