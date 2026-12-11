# V1.1.5 冻结版本独立只读复核（第 4 轮）

**规格符合性：有缺陷。** 部分损坏的正式记录被当成有效文件，错误解锁高档，并可能覆盖完好备份。能识别的坏文件也可能在下一次正式通关后原样留下（V115-D03，F09）。

**制作质量：有缺陷。** 恢复存档时仍接受与购买回执不符且明显不合理的价格，货架据此显示错误实付（F10）。本冻结应返工。

| 项目 | 记录 |
| --- | --- |
| 日期 | 2026-12-10，美国东部时间 |
| 冻结版本 | `codex/v1.1.5` · `b8b8d2e23ddb1032c26d96bd9a1f46b6ba7061db`。复核时 HEAD 为 `cad95d0f94d59f35f0c35ca732364820d876c002`。对 HEAD 及跟踪工作树分别核对 `DicePrototype/`、`tools/`、`tests/`，Git 差异均为空，返回 0。 |
| 复核者 | Codex 会话 `01a26283-b6d9-7823-aad2-762c5bceb838`，第 4 轮主审 |
| 实施方 | Claude 协调会话。Codex W8A、W8B、W9A、W9B、W9D 会话。W4、W5、W5B、W9C 子代理。 |
| 独立性 | 本会话及只读核查助手均未参与本版开发，也未担任前三轮复核。主审亲自打开原始 PNG 并判读画面。本轮使用既有 Unity、宿主与成品运行原件，并在独立 Mono 中载入冻结和成品程序集复验。Unity、Blender、模拟器、Player、构建及打包均未启动。新写入限本报告及简报指定的临时目录。 |
| 版本绑定 | Unity `6000.6.7f1`，Mono，配置 `p1.1.5`，存档结构 11。配置 SHA-256 `3f9df7c1842c2140c9869ee7290f5ed03fca8772122b2e67d9ac3ce48bbe3650`，门禁 SHA-256 `ff39085f1b584e3ac2be2d3e52b429e1b88e2afe1fd0f8995e5c07294a68a179`，输入索引 SHA-256 `09d7cfbf240f6e68c690065187a94694f68b3d0b33b5223e7fbcb03cea490ec5`。29 个索引路径及门禁的 10,801 项文件散列均相符。[输入索引][inputs] · [门禁][gate] · [配置][config] |

## 原图复验

**新局面板 D05。** 用输入索引核对六份报告及 990 张原图 SHA-256。打开默认、瑞士、三彩、漫画、黑金、玻璃的 `01-new-run.png`，每套检查 1280×720、1920×1080、3440×1440，共 18 张。五卡各自有间距，标题、状态、说明、最高 460,000,000 的目标数字都在边框内。“新卡”“构筑”“成型”等词保持完整，二至五档置灰。勾选卡用浅色底标识选择，唯一采用实色主操作样式的是“开始”。双窗 D02/D05 另断言锁档无按钮、无射线目标以及卡片和文字包围框不相交、不溢出。[矩阵索引][matrices] · [720p 漫画原图][panel-720] · [1080p 瑞士原图][panel-1080] · [超宽玻璃原图][panel-wide] · [双窗断言][difficulty-tests]

**牌型表、商店、战利品与计分 U01/U02。** 实图的牌型手册只有一行散点，Lv.0/12、×1。指定升级只有一格散点，×1 → ×3，并用“牌型倍率”显示全蓝和全红。六主题双窗的货架与战利品可读出散点和颜色的变化。Windows 回放逐步明细显示“牌型倍率（含 全蓝 +1）”，22 × 5 = 110，与计分结果一致。该手牌没有卡生效。回音壁和步步高升各自有一条明细，由冻结的双窗专项断言和计分链重建证实。[牌型手册][handbook] · [指定升级][study] · [逐步明细][score] · [双窗断言][score-tests]

**三张新卡 A01。** 从双窗的 72 张专项原始 PNG 打开每套风格的商店货架、标准对局卡、满十张时的紧凑槽，以及 C159、C160、C161 各自的详情。三张卡的竹节骰阶、回折石墙、盆船与水位桩在六套主题中均可辨认。紧凑图标保留三个主体的轮廓，三彩的 C160 墙端与 C161 桩尾收得更紧，主体仍可辨，符合入库裁切记录。双窗用例另核对实际 Sprite 属于该主题并位于卡框内。[货架原图][art-shop] · [详情原图][art-detail] · [紧凑槽原图][art-compact] · [开发记录与裁切][task] · [专项捕获][capture-tests]

**Windows 成品回放 D02/D06/Z03。** 逐局打开两个跟踪中的选档、预览、暂停、计分、商店、高压、首领、战利品及终局代表原图。种子均为 5000。一档六套主题的结果均写“一档 · 已解锁 二档”，三档默认的开局图已选三档，终局写“三档 · 已解锁 四档”。一档、三档首关目标分别为 120、150，首个高压目标分别为 360、450。七份运行报告均到达第 24 关 `RunWon`，日志错误为 0。画面右下角的 Development Build 与两平台构建配置及 V1.1.4 发行设置一致。[回放索引][replays] · [一档六主题][trace-d1] · [一档解锁原图][finish-d1] · [三档选档原图][select-d3] · [三档解锁原图][finish-d3] · [交付约定][delivery]

## 本轮发现

**F09 · 正式记录的损坏识别与回写仍有缺口（接续 F07，V115-D03）。** 用独立 Mono 分别载入经 PDB 核对的冻结 Runtime 和两包内的 Runtime，三者结果一致。分别以以下对象为主文件，复验有、无完整备份两种情形。

1. 在 `{"highestDifficultyCleared":4,"historicalHighestHandScore":"100"}` 后将正常换行换成单字节 `0C`，或在附加 `note` 字符串成员中将一个 ASCII 字节换成 `FF`。两种主文件都读成通关四档，五档均可选，`LastLoadIssue` 为空。存在三档／40 的完好备份时仍读取坏主文件。随后正式通关四档、分数 501 时主文件被写回，完好备份被坏主文件取代。`TryParseRecord` 的宽泛 `Trim` 接受了非法 JSON 空白，读取使用的 UTF-8 解码会替换非法字节，使字符串通过后续语法校验。
2. 用第三轮的原样坏逗号主文件和三档／40 的完好备份。这次正确回退到备份。随后正式通关二档、分数 30，两项记录均未提高，`NoteRun` 返回 false，坏主文件原样保留，下一次载入仍报告损坏。这里存在独立于解析的回写问题，载入坏主文件时没有设定待写回状态。

原坏逗号及另八种坏结构或错误字段值在无备份时会回落到仅一档，有备份时按预期回退。正式四档通关并刷新记录时，正确识别的坏主文件被覆盖且完好备份逐字节保留。普通合法对象和带空白、成员换序、嵌套、转义键和字符串、单 BOM 的合法变体均读出四档／100。写入五档／501 后只替换对象内部两个被管理的值，外部 BOM 和空白被规范化。两个实际反例足以使 D03 有缺陷，其中重复通关反例也违反简报要求的下次正式通关修复。[冻结源码][record] · [旧复现材料][record-old] · [本轮 29 例／程序集脚本][record-repro] · [本轮三份执行结果][record-results] · [规则细则][delta]

**F10 · 已购货架行恢复时接受不合理实付（接续 F08）。** 在经 PDB 核对的冻结 Core 和两包内的 Core 上，独立 Mono 通过真实购买命令以 2 金币买散点。保留 `Purchased` 回执中的实付 2 和其他字段，只修改序列化存档载荷中该已购货架行的 `paidPrice`，反序列化并走会话恢复。三份程序集均拒绝 `-1`，均接受 `0`、`3`、`2147483647`，价格读取接口分别返回这三个值，货架与详情共用该读取路径。复现针对存档载荷的语义校验。磁盘适配器另查外层载荷的 SHA-256，随后调用同一个 `ValidateState`，所以单纯留下旧摘要的字节修改会更早被拒。本轮未启动 Player 复现篡改档；已在成品程序集证实接受同一矛盾状态。正常购买和正常恢复显示实付 2 的修正有效。[复现脚本][shop-repro] · [探针源码][shop-probe] · [三份执行结果][shop-results] · [实付校验][shop-validation] · [存档适配器][atomic] · [货架取价][shop-row]

## 前三轮发现复查

| 原发现 | 第 4 轮复查方法与结论 |
| --- | --- |
| F01 · D04 | **关闭。** 核对 V1.1 方案 §0 第 5 条、G6、§4.5 与 F01 的用户答复 “Keep silent”。提交 `45044168` 对 §1.3、§5.4、D04、§8.3 的勘误只改文档。两档的 `PLAY_V11_OLDSAVE_IncompatibleSaveIsRemovedWithoutReminderAndMenuShowsNoSave` 通过，覆盖进行中旧档、备份和遗留副本清除、菜单不显示存档、不弹提示。正式记录独立保留。用 Git 对比黄金文件和来源记录，只有两份方案的输入散列及派生黄金散列变化，2,582 个样例未变。[用户决定][f01] · [V1.1 原文][v11-plan] · [黄金来源][provenance] · [双窗原始 NUnit][nunit-1080] · [720p][nunit-720] |
| F02 · A01 | **关闭。** 看六主题双窗下本次冻结的 72 张专项图及安装映射。`PLAY_V115_A01_NewCardArtInThePlayRowTheShopShelfAndTheDetailOfEveryStyle` 双窗通过。详情使用本主题插画，紧凑槽使用本主题图标，货架画面中均无图案切出边框。[图像原件目录][captures] · [用例][capture-tests] |
| F03 · R03/R05 | **关闭。** 核 16 张卡原缺边界的断言及 18 项执行，另核 10 个连携会话用例。C60 真正修改骰面、C161 只听本手其他卡成长、C135 由真正用道具触发。用例覆盖去重、无效动作不计、同名实例、存档恢复。规则、会话宿主及冻结 EditMode 对应项通过。[边界源码][boundary] · [连携源码][chain] · [规则宿主][rules-host] · [会话宿主][session-host] |
| F04 · U03 | **关闭。** `PLAY_V115_U03_RealGrowthOfEachNewCounterReadsTheSameInAllFourViews` 双窗通过。逐读命令路径与实例断言，19 张新增计数卡用真实提交／用道具等命令成长一次，对局卡、“我的构筑”、浮窗及整局结果同步。35 张合集另有四视图用例。[真实成长用例][growth-tests] · [双窗原始 NUnit][nunit-1080] · [720p][nunit-720] |
| F05 · U01 | **关闭。** `PLAY_V115_U01_ScatterOnTheShelfAndScatterAndColoursInTheHandLoot` 双窗通过。亲看六主题双窗货架和战利品。散点货架 Lv.0 → Lv.1、×1 → ×3，牌型精研 Lv.0 → Lv.2、×1 → ×5，全蓝写“牌型倍率 +1 → +3”，颜色行不再沿用旧加成字样。[货架原图][shelf-before] · [战利品原图][loot-before] |
| F06 · 已领取／已购等级 | **关闭。** 核 F-004、T-046 和双窗各六个 `PLAY_V15_SE01_SE07`。打开双窗六主题 `f06-loot-claimed`、`f06-shelf-bought` 及 `u01-loot-claimed-scatter` 原图。已领显示“已升级：当前 Lv.2 倍率 ×5”，已购散点“当前 Lv.1 · ×3”、全红“当前 1 级 · 牌型倍率 +3”。无再次升级的箭头。与同屏卡文“当前 牌型倍率 +4”和详情页“当前”的读法一致，状态和当前值清楚。[修改登记][test-changes] · [已领原图][loot-after] · [已购原图][shelf-after] |
| F07 · 损坏正式记录 | **仍有缺陷。** F-005 的 19 项新增 EditMode 与表现宿主通过。独立 Mono 重跑第三轮原坏逗号及新增反例，原逗号错解锁已关闭，边界残留见 F09。[修改登记][test-changes] · [本轮执行结果][record-results] |
| F08 · 已购货架实付 | **普通交易显示已修复，存档校验仍有缺陷。** 核 F-006 购买时记价、Clone 保留字段、已购与未购报价分流。五个会话用例（散点、全红、O08、O10、非法字段）在宿主及 EditMode 通过。六主题双窗 `f06-shelf-bought` 都读“2 已购买”。默认两图钱包 200 → 196，实付 2 + 2。独立命令用例在买 O02 前以 4 买 I08，购 O02 后已买 I08 仍显示 4，未买 I03 报价从 3 降到 2。正常载荷保留实付，不合理的非负实付仍被接受，见 F10。[已购原图][shelf-after] · [会话源码][shop-tests] · [会话宿主][session-host] · [本轮执行结果][shop-results] |

## V115 验收逐条判定

按方案 §11 的 33 条复核者项目判定，32 条通过、D03 有缺陷。U01 的视觉要求通过，F08 的存档复查是简报单列项目，F10 仍构成制作质量缺陷。B07、B08、B10 的结论覆盖报告与原始数据的一致性。[方案 §11][plan] · [任务书][brief]

| 条件 | 结论 | 方法、原件和结果 |
| --- | --- | --- |
| V115-R01 | 通过 | 执行 `python -B tools/v115_config.py --check` 与 `--diff-rules`，把 188 行差异对照方案 §4、§5 和 RULES_DELTA，包括 50 改、3 新、散点/C43、颜色、唯一性、成长及难度、存档。冻结五档配置与校准定稿相同。[配置生成器][config-tool] · [配置][config] · [规则细则][delta] |
| V115-R02 | 通过 | 执行 `python -B tools/v115_golden.py check`。2,582 计分样例含 271 个独立手写向量和 2,311 个沿用样例，另有 183 个规则函数、8 个货架价及 13 个解锁向量。冻结黄金用例 2,776/2,776。抽算 N006 散点 17 × (1+2×5) = 187，N096 去除两次封印再计后 E=3，(0+3+12+75)×3.5 = 315。N178 先向下取整至 172、后发 20 金，N179 110 分后发 10 金。[黄金文件][golden] · [来源][provenance] · [EditMode][nunit-edit] |
| V115-R03 | 通过 | 逐卡对照 53 张配置与触发、未触发、边界用例，37 张在黄金原件，另 16 张在边界用例。额外逐项查 §4.7 的 R-01 至 R-13 标签及命中断言，冻结规则宿主同名通过。见 F03。[边界用例][boundary] · [黄金原件][golden] · [规则宿主][rules-host] |
| V115-R04 | 通过 | 查规则与会话用例。N044 先以成长前值算 6×3.5×7 = 147，再成长 +50。N114 的 GrowthHalf 读 400+150，N115 的模仿重复读 +600 而本体只成长一次 +100。会话往返保留两个 C161 的实例值，并验证同名、重复命令与提交时序。[黄金原件][golden] · [连携用例][chain] · [会话宿主][session-host] |
| V115-R05 | 通过 | 逐读并查冻结宿主的 10 个真实命令连携用例。C60 提交有效修改两面或结算 15 面均只计一次，买改造和自选改造各只计一次。C161 对两个其他同名实例的成长分别计数并能往返。C135 真实用道具后 +5，免费或重放不计。[连携用例][chain] · [会话宿主][session-host] |
| V115-R06 | 通过 | 搜索冻结 `Core/Rules` 和 `Core/Session` 并读 Git 差异。未见小顺、大顺、再计向加成区加分、线性回旋镖或可切换四连。顺子基础为 5，C29 每实例减 1、下限 2；C158 走 `BigInteger.Pow`；C160 的再计补偿进基础分。[规则源码][rules-src] · [会话源码][session-src] · [规则细则][delta] |
| V115-D01 | 通过 | 独立复算五档 ×24 正常目标、40 个适用高压目标与 80 个首领百分比结果，偶数及 3/2 均成立。五档首关 120／140／150／160／160，终关 4,800 万／6,500 万／1.16 亿／1.55 亿／4.6 亿。D5 第 2 关 420 → 630。配置访问器断言在冻结宿主和 EditMode 通过。[配置用例][config-tests] · [配置][config] |
| V115-D02 | 通过 | 两窗用例核首次只能一档、正式通关开下一档与记住选择，表现宿主核正式记录重开及排除调试、练习。七个 Windows 成品报告中，一档六主题均 0→1，三档默认 2→3，终局显示下一档解锁。[难度用例][difficulty-tests] · [表现宿主][presentation-host] · [回放索引][replays] |
| V115-D03 | 有缺陷 | 表现宿主和 EditMode 的版本兼容、备份回退既有用例及 F-005 通过。独立 Mono 对 PDB 对应冻结程序集和两个 ZIP 内的程序集各测 29 项，两个坏字节场景误开五档并轮换掉完好备份，普通较低档通关也未清理已识别的坏主文件。见 F09。[记录源码][record] · [三份执行结果][record-results] |
| V115-D04 | 通过 | 按签署勘误核对旧结构静默删除；双窗旧档、开局保存往返及会话拒绝非法档位都通过。正常进行中难度只在开局设定。正式记录和进行中进度分文件。见 F01。[勘误][f01] · [原始 NUnit][nunit-edit] · [双窗][nunit-1080] · [720p][nunit-720] |
| V115-D05 | 通过 | 打开六主题 720p、1080p、3440×1440 的 18 张原图，结合 D02/D05 截断、相交、锁档禁用断言。五卡内文按整词断行、置灰正确，“开始”为主强调色按钮。[矩阵][matrices] · [原图示例][panel-wide] · [难度用例][difficulty-tests] |
| V115-D06 | 通过 | 双窗 D06 两用例校验同档预览、暂停、结果、菜单记录及真实通关提示。D2 夹具与实际 D1、D3 成品回放交叉核对，选档、目标和解锁行一致。[难度用例][difficulty-tests] · [三档终局][finish-d3] |
| V115-D07 | 通过 | 查 `StageNormalTarget` 唯一读取难度数组，`StageRiskTarget` 派生，`stages[]` 无重复目标。配置反例三项均通过。复算相邻档同关 96 次比较无降序，115 个相邻关步长落在 31/28 至 14/5，满足 1.10–2.80；偶数与 1.5 倍见 D01。[配置用例][config-tests] · [配置校验][config-validation] |
| V115-U01 | 通过 | 手册、货架、指定升级、战利品原图均支持散点升级，颜色写“牌型倍率”，无重复散点行。双窗两项 U01 通过，F05、F06 已关闭。实付恢复漏洞另见 F10。[手册][handbook] · [指定升级][study] · [工作图][captures] |
| V115-U02 | 通过 | 核冻结 EditMode 的 166 个 `ScoreExplanationTests` 与双窗 U02。端到端断言最后一步等于实际分，全红 +1.5 进牌型倍率，回音壁、步步高升各一行，颜色不进加成行。Windows 原始逐步明细另手算 22×5=110，吻合实际。[逐步明细][score] · [计分链测试][score-edit-tests] · [双窗用例][score-tests] |
| V115-U03 | 通过 | 双窗 `All35CountersAgreeOnTableShopHoverAndResult` 及 19 张真实成长用例通过。对照成长前后四处同一实例读数和增量，见 F04。[真实成长用例][growth-tests] · [双窗][nunit-1080] · [720p][nunit-720] |
| V115-T01 | 通过 | 比对 153 张配置与 CardText114 的短句及角标，最长 16 字。签署表 54 行含 53 张计划卡和 C43 随散点调整，内存重算文字改动表相符。双窗 153 卡面用例通过。断行脚本核 249 词、1,295 条，术语脚本核 140 个文件、3,659 条字符串，违规和失效例外均为零。[文字表][card-text] · [文字改动][text-changes] · [CP1][cp1] |
| V115-A01 | 通过 | 整套安装检查 `INSTALL_CHECK_OK`，批次 `BATCH_CHECK_OK W8B files=36 retired=0`。核 18 张来源记录及同数图标，开发记录的 Unity 导入、冻结双窗 A01 和本轮 72 张实图吻合。见 F02。[入库清单][art-install] · [美术报告][art-report] · [裁切与导入][task] · [原图区][captures] |
| V115-S01 | 通过 | 复核 W5 输出 300,000 手零差异、新规则 70 个计数全非零（最少 28），891 份 C53 结果零差异。原配置可用 Git 重算散列，相对冻结只差五档目标数组，核心规则源码无差异。W6 五档原始 228,480 项预测自检零差异、零运行错误。[W5 原件][sim-verify] · [W5 说明][w5] · [W6 原始路径与汇总][w6-results] |
| V115-B01 | 通过 | 逐档用原始种子复算。5000–5299 胜场 143／116／78／61／17（47.7／38.7／26.0／20.3／5.7%）。5000–6499 胜场 723／631／458／307／66（48.2／42.1／30.5／20.5／4.4%）。分别落入 §11 的两组区间。[W6 校准][w6] · [数据与检查][w6-results] |
| V115-B02 | 通过 | 逐档用所有败局作分母，首领败局为 336/777、365/869、433/1,042、520/1,193、599/1,434，均 ≤50%。[数据与检查][w6-results] |
| V115-B03 | 通过 | 一至四档前八关败局分别 73、79、111、106／1,500，均 ≤10%。冻结前六关逐值对照 p1.1.4，一至四档均 ≤旧目标，一至三档逐档更宽松，第五档第 2–6 关高于四档。[配置][config] · [数据与检查][w6-results] |
| V115-B04 | 通过 | 以到达该关的局数作分母，五档最低单关通过率依次为 90.72%、89.89%、81.21%、77.53%、64.08%，均在第 24 关，满足前四档 75%、五档 60% 下限。[数据与检查][w6-results] |
| V115-B05 | 通过 | 三档 458 个通关局，同点 247（53.9%），其余 211（46.1%）。葫芦 95、散点 50、对子 30，各至少 5%。另有颜色 20、顺子 15、无升级 1。[三档原件][d3-data] · [W6 检查][w6-results] |
| V115-B06 | 通过 | 复算终局等级 2,736/13,965＝19.6%，购买和战利品事件 2,597/12,864＝20.2%。依 CP1 明确签署接纳这项贴线结果。[三档原件][d3-data] · [签署决定][cp1] |
| V115-B07 | 通过 | 三档通关构筑中的 C125 抛光匠 196/458（42.8%）、C58 老当益壮 195/458（42.6%）超过 40%，报告两张齐全，交由用户判断。[原件][d3-data] · [报告][w6-results] |
| V115-B08 | 通过 | 复算指定 17 组各 40 局（种子 1000–1039）及 102 个四关段中位数。14 组可比的同目标旧规则基线均达到，另 3 组含新卡。按旧目标比较，11 个非对照可比组仅 4 组达到，另有对照 18 对 28。最高四关段中位数 4.156（单刀赴会＋观众席，第 5–8 关），无一超 8。以上原件与披露相符，交由用户判断。[送卡原件][grants] · [报告][grant-report] |
| V115-B09 | 通过 | 旧、新逐行配对 1,733 个场景，75 组低于 0.9，经方案的例外排除后 14 组，满足 90、20 上限。核构筑与骰数、容量、提交、掷骰参数，262 处成长输入按各版本能力设置。[旧逐行结果][combos-old] · [新逐行结果][combos-new] · [对照报告][combo-report] |
| V115-B10 | 通过 | 三档前 300 局的 78 个通关局中，C112、C05、C103、C83、C26、C136、C88、C07、C155、C85、C68、C102 持有均为零且购买率均 ≤5%，12 张与报告一致，交由用户判断。[三档原件][d3-data] · [统计][w6-results] |
| V115-B11 | 通过 | 逐对核对 35 组 `same/L` 为八骰且配对成长相同。最高总分 612,582,117.1875 ÷ 617,287,584.375 = 0.992377，逐组最低比 0.958704，均达到 0.95。[旧逐行结果][combos-old] · [新逐行结果][combos-new] |
| V115-Z01 | 通过 | 逐名比对三份 NUnit、两份发现清单及门禁，无差异或重名。EditMode 8,263/8,263，两窗各 565/565，零失败、零跳过。宿主结果逐项通过，规则 4,598、会话 658、表现 2,875、Python 783。复算五个程序集的 DLL/PDB 及 373 个源文件校验。1080p 前两轮失败原件保留，采用同冻结第 3 次全量运行，详见剩余缺口。[门禁][gate] · [EditMode][nunit-edit] · [1080p][nunit-1080] · [720p][nunit-720] · [发现清单][discovery-edit] · [PlayMode 发现][discovery-play] · [宿主索引][hosts] · [PDB][pdb] |
| V115-Z02 | 通过 | 看基线至冻结测试差异与登记抽查。T-026 两分数重算 69,498／507,546，原 10×、皇冠、计时、连锁断言保留。T-036 用当架两行升级且保留旧非升级行、逐字墨迹。T-043 随 CP1 新输入修夹具，保留拒绝断言并加缺／空索引反例。T-045 184→187，ID、字节和显示检查保留。T-046 对已领增加等级和无箭头断言，保留未领要求。第三轮至冻结 EditMode 增 24 例，PlayMode 名单无减少。[测试登记][test-changes] · [规则用例登记][rule-test-changes] · [门禁][gate] |
| V115-Z03 | 通过 | 两 ZIP 流式逐成员比对散列、CRC 和清单。Windows 新目录解压的 313 个文件与收据吻合。核查七个 `tour.json`、`Player.log`、两条轨迹和全部 217 张原图的散列及运行身份，普通、高压、首领段与结果齐全。D1 各 360/360 步，D3 306/306，七局均第 24 关 `RunWon`，错误 0。[Windows 收据][win-package] · [回放索引][replays] · [交付 §回放][delivery] |

前三轮后的 Git 差异与登记吻合。第一轮后补用例、F01 文字勘误和黄金重绑。第二轮后 F-004 和 T-046。第三轮后 F-005、F-006，EditMode 8,239 → 8,263，两窗各 565 不变。五个作废点分别对应 Python 夹具、构建内容守卫及三轮独立发现。旧包、报告与回放按历史归档记录区分，本轮依据输入索引重新检查当前产物。[运行记录][test-changes] · [交付][delivery] · [第 1 轮][round1] · [第 2 轮][round2] · [第 3 轮][round3]

## 剩余缺口

- **冻结返工。** F09 可误开难度并覆盖好备份，正常重复通关也可能无法修复坏主文件。F10 可接受并显示矛盾的实付。两项均在冻结和成品的管理程序集上复现。[正式记录结果][record-results] · [实付结果][shop-results]
- **macOS 真机未验证。** 两平台构建报告、原始报告与包收据的绑定均相符。Windows 0 错误／9 警告，macOS 0 错误／89 警告。Windows ZIP 465,875,711 字节、313 项，macOS 506,301,450 字节、315 项。macOS 包内六个通用 Mach-O 均有 x86_64、arm64 切片。macOS 启动、Gatekeeper 与 Metal 画面缺真机证据。在 Windows Mono 中读取 macOS 包内 DLL 只覆盖托管逻辑。[Windows 构建][win-build] · [macOS 构建][mac-build] · [macOS 包][mac-package]
- **1080p 测试夹具的焦点依赖。** 首两次全量运行右键取消 DRAG02 失败，第二次另有资源诊断等待空闲超时。查登记与保留的失败 XML，DRAG02 的右键夹具没有像 Esc 一步那样固定输入转发，最终同冻结第三轮全过，未删项或调低阈值。本轮没有重新触发失焦实测。[第一次 1080p][nunit-1080-first] · [第二次 1080p][nunit-1080-second] · [运行登记][test-changes]
- **校准复现资料。** 方案 §3.8 另列“满堂彩＋三足鼎立”的校准复测，找到早期 35/40 的试算，当前 W6 原件缺定稿三档复测。B08 指定 17 组的分段中位数按记录中的每手目标口径复算一致；改用关末目标时有 12 个中位数变化，最高值与超 8 的组数相同。B09/B11 的旧版逐行结果可复算，旧结果引用的历史搭配规格原字节未能取得，逐行结果也未记录各骰面。[方案][plan] · [早期试算][grant-early] · [送卡报告][grant-report] · [旧逐行结果][combos-old]
- **用户判断。** CP1 的三个索引原件和签署索引里的 11 个文件散列均相符。T02、A02 按 CP1 记载的用户签署范围生效，另五主题重绘观感与 X01 难度体验留待 CP2，当前未完成。B07、B08、B10 本轮只判报告一致。[用户决定][cp1] · [签署索引][cp1-index] · [开发记录][task]

[inputs]: ../../../artifacts/cache/v115/review/inputs.json
[brief]: ../../../docs/specs/v115/briefs/W9R_INDEPENDENT_REVIEW.md
[gate]: ../unity/build-gate.json
[config]: ../../../DicePrototype/Assets/Game/Data/P0Config.json
[golden]: ../../../DicePrototype/Assets/Game/Data/GoldenScoresV115.json
[provenance]: ../rules/golden-provenance.json
[config-tool]: ../../../tools/v115_config.py
[plan]: ../../../docs/specs/v115/UPDATE_PLAN.md#11-验收条件
[delta]: ../../../docs/specs/v115/RULES_DELTA.md
[delivery]: ../../../docs/specs/v115/DELIVERY.md
[pdb]: ../unity/pdb-audit-b8b8d2e2.json
[win-package]: ../packages/DicePrototype-p1.1.5-win-x64.zip.json
[mac-package]: ../packages/DicePrototype-p1.1.5-macos-universal.zip.json
[win-build]: ../unity/build-windows-a021583d6f2d4f28b67edccc29012da8.json
[mac-build]: ../unity/build-macos-d78a74dbda8a47b08590858fbcdb3440.json
[matrices]: matrices.json
[panel-720]: ../../../artifacts/cache/v114/resolution/after/freeze-b8b8d2e2-v115-comic-r1/1280x720/01-new-run.png
[panel-1080]: ../../../artifacts/cache/v114/resolution/after/freeze-b8b8d2e2-v115-swiss-r1/1920x1080/01-new-run.png
[panel-wide]: ../../../artifacts/cache/v114/resolution/after/freeze-b8b8d2e2-v115-glass-r1/3440x1440/01-new-run.png
[captures]: ../../../artifacts/cache/v115/review-captures/
[art-shop]: ../../../artifacts/cache/v115/review-captures/1280x720/a01-shop-sancai.png
[art-detail]: ../../../artifacts/cache/v115/review-captures/1920x1080/a01-detail-C161-glass.png
[art-compact]: ../../../artifacts/cache/v115/review-captures/1280x720/a01-compact-deco.png
[shelf-before]: ../../../artifacts/cache/v115/review-captures/1920x1080/u01-shelf-default.png
[shelf-after]: ../../../artifacts/cache/v115/review-captures/1920x1080/f06-shelf-bought-default.png
[loot-before]: ../../../artifacts/cache/v115/review-captures/1280x720/u01-loot-default.png
[loot-after]: ../../../artifacts/cache/v115/review-captures/1280x720/u01-loot-claimed-scatter.png
[handbook]: ../replays/final/trace-01/default/01-handbook.png
[study]: ../replays/final/trace-01/default/15-study114.png
[score]: ../replays/final/trace-01/default/12-score-steps.png
[trace-d1]: ../replays/final/trace-01/
[finish-d1]: ../replays/final/trace-01/default/30-final-RunWon.png
[select-d3]: ../replays/final/trace-02/default/03-new-run.png
[finish-d3]: ../replays/final/trace-02/default/30-final-RunWon.png
[replays]: ../replays/final/index.json
[f01]: ../../../docs/specs/v115/F01_DECISION.md
[v11-plan]: ../../../docs/specs/v11/DEV_PLAN.md
[round1]: round1-d8f2debd.md
[round2]: round2-a145dca2.md
[round3]: round3-7cbb7a85.md
[nunit-edit]: ../unity/nunit-20261210-162329.xml
[nunit-1080]: ../unity/nunit-20261210-231819.xml
[nunit-720]: ../unity/nunit-20261210-195209.xml
[nunit-1080-first]: ../unity/nunit-20261210-173355.xml
[nunit-1080-second]: ../unity/nunit-20261210-184518.xml
[discovery-edit]: ../unity/discovery-EditMode.json
[discovery-play]: ../unity/discovery-PlayMode.json
[test-changes]: ../../../docs/specs/v115/TEST_CHANGES.md
[rule-test-changes]: ../../../docs/specs/v115/TEST_CHANGES_RULES.md
[text-changes]: ../../../docs/specs/v115/TEXT_CHANGES.md
[card-text]: ../../../docs/specs/v115/CARD_TEXT.md
[cp1]: ../../../docs/specs/v115/CP1_DECISION.md
[cp1-index]: ../../../docs/specs/v115/CP1_INDEX.json
[art-install]: ../../../tools/art_v11/install_manifests/v115-install.json
[art-report]: ../../../docs/specs/v115/W8B_REPORT.md
[task]: ../../../docs/tasks/P0-V115.md#L132
[score-tests]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V115ScorePlayModeTests.cs
[score-edit-tests]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Rules/ScoreExplanationTests.cs
[difficulty-tests]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V115DifficultyPlayModeTests.cs
[capture-tests]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V115ReviewCapturePlayModeTests.cs
[growth-tests]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V115GrowthEventsPlayModeTests.cs
[boundary]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Rules/V115BoundaryTests.cs
[chain]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Session/V115ChainEventSessionTests.cs
[config-tests]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Rules/V115ConfigTests.cs
[config-validation]: ../../../DicePrototype/Assets/Game/Core/Rules/ConfigValidation.cs
[rules-src]: ../../../DicePrototype/Assets/Game/Core/Rules/
[session-src]: ../../../DicePrototype/Assets/Game/Core/Session/
[record]: ../../../DicePrototype/Assets/Game/Runtime/FormalRecordStore.cs#L116
[record-old]: ../../../artifacts/cache/v115/review/w9r-round3-f07-repro.py
[record-repro]: ../../../artifacts/cache/v115/review/w9r-round4-records-repro.py
[record-results]: ../../../artifacts/cache/v115/review/w9r-round4-records-repro/results.json
[shop-tests]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Session/V115ShopPriceSessionTests.cs
[shop-validation]: ../../../DicePrototype/Assets/Game/Core/Session/GameSession.Validation.cs#L303
[atomic]: ../../../DicePrototype/Assets/Game/Runtime/AtomicSaveStore.cs#L185
[shop-row]: ../../../DicePrototype/Assets/Game/UI/GameApp.Shop14.cs#L393
[shop-repro]: ../../../artifacts/cache/v115/review/w9r-round4-shop-repro.py
[shop-probe]: ../../../artifacts/cache/v115/review/w9r-round4-shop-repro.cs
[shop-results]: ../../../artifacts/cache/v115/review/w9r-round4-shop-results.txt
[hosts]: ../hosts/freeze-b8b8d2e2/hosts.json
[rules-host]: ../hosts/freeze-b8b8d2e2/rules-results.json
[session-host]: ../hosts/freeze-b8b8d2e2/session-results.json
[presentation-host]: ../hosts/freeze-b8b8d2e2/presentation-results.json
[w5]: ../../../docs/specs/v115/W5_NOTES.md
[w6]: ../../../docs/specs/v115/W6_CALIBRATION.md
[w6-results]: ../balance/W6_FINAL_CHECKS.txt
[sim-verify]: ../../../artifacts/cache/v115/w5/verify_p115.json
[d3-data]: ../../../artifacts/cache/v115/w6/r4/run_r4_D3_5000x1500.json
[grants]: ../../../artifacts/cache/v115/w6/grants/
[grant-early]: ../../../artifacts/cache/v115/sim115r4/results/g4f_fullhouse.json
[grant-report]: ../balance/B08_GRANTS.md
[combos-old]: ../../../artifacts/cache/v115/sim115r4/results/full_base.jsonl
[combos-new]: ../../../artifacts/cache/v115/w6/combos/full_p115.jsonl
[combo-report]: ../balance/combos_compare_p115.md
