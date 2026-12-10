# V1.1.5 冻结版本独立只读复核报告（第 3 轮）

**规格符合性 · 有缺陷。** 损坏的正式记录可能被作为有效记录载入，使五档可选，违反 V115-D03 的损坏回退要求（F07）。

**制作质量 · 有缺陷。** F-004 修正了已领取、已购买项目的等级和倍率文字，但已购买货架行仍显示下一次升级的报价。两笔各实际扣 2 金币的交易，买后各显示 3 金币（F08）。

| 项目 | 记录 |
| --- | --- |
| 日期 | 2026-12-10，美国东部时间 |
| 冻结版本 | `codex/v1.1.5`，`7cbb7a853b20740c82bf036840b95fba4f7f3aa6`。复核时 HEAD 为 `470ccc8c0fc58bb5871f2d23b2533cd997786fe2` |
| 复核者 | 第 3 轮主审，Codex 会话 `01a25ea5-dae5-7511-9e82-03630131ac71` |
| 实施方 | Claude 协调会话，Codex W8A、W8B、W9A、W9B、W9D 会话，W4、W5、W5B、W9C 子代理 |
| 独立性 | 主审与本轮只读核查助手均未参与本版开发。主审与前两轮复核者为不同会话。主审亲自从冻结 PNG 检查画面并作出两项结论。本轮未启动 Unity、游戏播放器、Blender 或模拟器。写入仅限本报告和指定复核缓存 |
| 版本绑定 | Unity `6000.6.7f1`，Mono，配置 `p1.1.5`，存档结构 11。配置 SHA-256 `3f9df7c1842c2140c9869ee7290f5ed03fca8772122b2e67d9ac3ce48bbe3650`，门禁 SHA-256 `4379ea392b26e66a0d7d6cd1147e4c89abb08c30233e62f1964df8931538bb54`，输入索引 SHA-256 `52ae1a1ff78a6b0adcffe6410a9997f7c7d49ad4af676c1d0218258191a06607`。[配置][config] · [门禁][gate] · [输入索引][inputs] |

`git diff --stat 7cbb7a85 HEAD -- DicePrototype tools tests` 为空，工作树同范围也无差异。冻结到 HEAD 的四个变更文件均为文档。另有一处复核前已存在的未提交发行说明改动，本次按输入索引核对构建。重算索引中的 28 个文件散列、门禁的 10,653 个文件散列、五个程序集的 372 份 PDB 源文档散列，均相符。三份 NUnit 叶用例、发现名单与门禁名单逐名相等。Windows 构建 GUID `5dbedb8131a3437fb86cabf07444e60d`，macOS 构建 GUID `cb0ba19e842b4169b6e6d24f366aec6d`。Windows 与 macOS ZIP 分别逐成员核对 313、315 个文件，CRC、文件 SHA-256 与包 SHA-256 均相符。两个构建报告分别有 9、89 条警告，错误均为零。成品图右下角的 “Development Build” 与两份构建配置的开发构建设置相符。[冻结流程][delivery] · [PDB 核对][pdb] · [Windows 包收据][win-package] · [macOS 包收据][mac-package]

## 原图复验与发现

- **难度面板。** 主审打开默认、瑞士、三彩、漫画、黑金和彩窗的 1280×720、1920×1080、3440×1440 共 18 张 `01-new-run` 原图，逐行放大查看。五个选项分别留有间隙，终关目标与解锁文字完整。“新卡”“构筑”等词保持完整，说明在逗号后断行。锁定项为灰色，“开始”是唯一使用主按钮强调样式的操作，所选难度以浅底和勾标识。两档 PlayMode 也通过了边界和锁定项点击检查。六份矩阵报告各含 11 档 × 15 页，独立重算 990 张 PNG 的散列均相符。[矩阵索引][matrices] · [默认 720p 原图][panel-720] · [瑞士 1080p 原图][panel-1080] · [彩窗超宽原图][panel-wide]
- **三张新卡。** 主审打开两档窗口、六套风格的 72 张 A01 原图。每套查看商店货架、五张时的对局卡列、满十张时的紧凑槽和三张详情。C159 的四层骰与竹竿、C160 的弧墙与回程、C161 的船和水桩在各自主题中可辨。三彩紧凑裁切少了墙端或桩下段，仍保留对应主体。图未压过卡名、角标或边框，紧凑槽读取对应主题图标。[原图目录][captures] · [三彩货架原图][art-shop] · [彩窗详情原图][art-detail] · [黑金紧凑槽原图][art-compact]
- **牌型与计分。** 牌型手册只有一行散点，起始 Lv.0／12、倍率 ×1。指定升级中散点 ×1→×3，全蓝和全红均标“牌型倍率”。一档成品首手得分明细显示基础 22、最终 110，逐步明细将“全蓝 +1”列在牌型倍率内，手算 `22 × (4 + 1) = 110`。回音壁与步步高升的一行一项由两份冻结 PlayMode 的组合用例直接断言。[手册原图][handbook] · [指定升级原图][study] · [逐步明细原图][score] · [组合用例][score-tests]
- **Windows 成品。** 从索引打开七局的选难度、关卡预览、暂停、计分、商店和结算，逐局核对一档六主题“已解锁 二档”与默认三档“已解锁 四档”。回放输入、七份 `tour.json`、七份玩家日志和 217 张 PNG 散列一致，回放工具的只读索引验证通过。两条轨迹都包含普通、高压、首领三个关卡段。各局运行到第 24 关 `RunWon`，一档各 360 步、三档 306 步，日志错误为零。[成品回放索引][replays] · [一档终局][finish-d1] · [三档选择][select-d3] · [三档终局][finish-d3]

| 编号 | 复验方法、结果与影响 |
| --- | --- |
| F01 · 通过 | 核对 V1.1 原文第 0 节第 5 条、G6、§4.5 和用户答复 “Keep silent”。提交 `45044168` 只改文档，`a145dca2` 的黄金数据只变方案、规则细则两个输入散列及派生散列，样例与期望逐项一致。两档冻结 PlayMode 的 `PLAY_V11_OLDSAVE_IncompatibleSaveIsRemovedWithoutReminderAndMenuShowsNoSave` 通过，旧进行中存档静默清除，独立的正式记录保留。按勘误后的 D04 关闭。[用户决定][f01] · [V1.1 原文][v11-plan] · [1080p NUnit][nunit-1080] · [720p NUnit][nunit-720] |
| F02 · 通过 | 两档原图中三张卡在六主题的货架、详情和紧凑槽用本主题资源。冻结 `PLAY_V115_A01_NewCardArtInThePlayRowTheShopShelfAndTheDetailOfEveryStyle` 在两档通过，断言实际 Sprite 与框内边界。关闭。[原图目录][captures] · [A01 用例][capture-tests] · [美术映射][art-install] |
| F03 · 通过 | 逐项读 16 张卡的补充边界断言及 C60、C161、C135 真命令、去重、存档往返。18 个边界用例、10 个连携用例在相应宿主与 EditMode 均通过。关闭。[边界用例][boundary] · [连携用例][chain] · [规则结果][rules-host] · [会话结果][session-host] |
| F04 · 通过 | `PLAY_V115_U03_RealGrowthOfEachNewCounterReadsTheSameInAllFourViews` 以实际命令让 19 张新成长卡成长，核对对局卡、构筑图块、浮窗和整局结果。两档冻结运行均通过。关闭。[真实成长用例][growth-tests] · [1080p NUnit][nunit-1080] · [720p NUnit][nunit-720] |
| F05 · 通过 | 打开两档、六主题的 `u01-shelf-*`、`u01-loot-*`，散点可买或领取，颜色均写“牌型倍率”。两个 U01 用例也断言散点单行、指定升级与领取前后状态。关闭。[720p 货架][shelf-before] · [720p 战利品][loot-before] · [U01 用例][capture-tests] |
| F06 · 等级与倍率文案通过，报价有缺陷 | 对照 `a145dca2..7cbb7a85` 的 F-004、T-046 和两档冻结运行。打开六主题的 `f06-loot-claimed-*`、`f06-shelf-bought-*`，以及两张 `u01-loot-claimed-scatter.png`。领取后为“已升级：当前 Lv.2”“倍率 ×5”，购买后散点为“当前 Lv.1 · ×3”，全红为“当前 1 级 · 牌型倍率 +3”。这套写法明确区分已生效数值与购买前的变化，亦与商店卡面如“当前 牌型倍率 +4”的表达一致。未选战利品仍淡化并保留各自原预览。两档 `PLAY_V15_SE01_SE07_LootForegroundLayoutAndInk` 六主题各通过。已买行的金币报价仍有 F08。[已领原图][loot-after] · [已买原图][shelf-after] · [F-004 与 T-046][test-changes] |
| **F07 · 有缺陷 · D03** | 正式记录文件无备份时，把有效 JSON `{"schema":1,"historicalHighestHandScore":"100","highestDifficultyCleared":4}` 中第二个逗号改成句点（单比特变化）。用独立 Mono 分别加载 PDB／门禁绑定的冻结程序集及 Windows ZIP 中的交付程序集，调用实际 `FormalRecordStore`。标准 JSON 解析拒绝该输入，两个程序集均返回 `HighestDifficultyCleared=4`、`IsDifficultyUnlocked(5)=true`、`LastLoadIssue=null`。完整文件和档位 9 的对照分别正常读为 4 和回退为 0。生产读法只检查外括号并分别提取两项数值，没有识别分隔符损坏。受影响玩家能在记录损坏后继续选高档。现有 D03 自动用例覆盖无效档位和备份恢复，未覆盖这个输入。[损坏原件][bad-record] · [复现脚本][record-repro] · [运行结果][record-result] · [记录解析][record] · [冻结 D03 用例][record-tests] · [难度选择入口][difficulty-ui] |
| **F08 · 有缺陷 · F06 相关** | 对照同档窗口的 `u01-shelf-default.png` 和 `f06-shelf-bought-default.png`。散点、全红最初各标 2 金币，按 U01 夹具各点击一次后余额 200→196，等级也各升一级。此时两行按钮各显示金币图案和“3 已购买”。六风格、两档原图均可见。货架重绘时 `GoodsRow14` 仍从 `GetOfferNetPrice` 按已升等级取下一档价格，再与已购买状态一起绘制。金币扣减正确，已买行却让玩家看到高于实际支出的价格，F06 要求的购买后显示仍有这一处残留。T-046 和 U01 的新断言检查正文和倍率，未约束已买行的价格。[购买前原图][shelf-before] · [购买后原图][shelf-after] · [货架绘制][shop-row] · [报价与扣款][shop-price] |

## §11 的 33 项复核

33 项中 32 项通过，D03 有缺陷。主审重跑 `python tools/v115_config.py --check`、`python tools/v115_config.py --diff-rules` 和 `python tools/v115_golden.py check`，三条命令均退出 0。规则差分与 §4、§5、细则和 W4 已裁定读法逐项核对。黄金样例抽查包括 N015 蓝 6 在散点 1 级为 `6 × (3 + 1) = 24`，N019 的 C43 按升级前的 `17 × 7 = 119` 计分再把散点加一级，N072 六连使 C159 成为 ×3.5，`21 × 10 × 3.5 = 735`，N095 首颗再计两次使 C160 基础分加 50，`(17 + 6 + 50) × 2.5 = 182.5`，截尾得 182。[方案][plan] · [规则细则][delta] · [W4 读法][readings] · [黄金原件][golden] · [来源][provenance]

| 编号 | 结论 | 方法、原件与结果 |
| --- | --- | --- |
| V115-R01 | 通过 | 对照 `--diff-rules` 的 188 行与方案 §4、§5，覆盖 50 张改动卡、3 张新卡、C43 的散点联动、颜色、牌型、难度与存档结构。生产配置与生成器一致。最初目标由 W6 定稿曲线替换。[配置][config] · [规则细则][delta] · [W6 校准][w6] |
| V115-R02 | 通过 | 黄金数据重新生成比对通过。2,582 个计分样例中迁移 2,311、独立手算 271，另有 183 个函数、8 个货架及 13 个解锁样例。冻结规则宿主与 EditMode 的 `V113GoldenTests` 各 2,776 项通过。核对 §8.1 和来源记录，抽算如上。[黄金原件][golden] · [来源][provenance] · [规则结果][rules-host] |
| V115-R03 | 通过 | 黄金来源逐卡核到 53 张的触发与不触发，37 张边界由黄金直接覆盖，其余 16 张由 `V115BoundaryTests` 补齐。核对 §4.7 的 13 组用例及 C43 散点专项。补充的 18 项在规则宿主与 EditMode 均通过，见 F03。[来源][provenance] · [边界用例][boundary] · [规则结果][rules-host] |
| V115-R04 | 通过 | N044 的 C18 用成长前的 +6 得 147 分，再增加 0.5。N115 的 C41 和被模仿的 C11 都读 +6，只有原 C11 成长一次。N114 的 `GrowthHalf` 把已成长的 +3 按 +1.5 读，起始 +4 照常用。规则宿主通过黄金断言，会话宿主通过原成长存档往返及新增 C60、C135、C161 的真实命令和往返断言。[黄金原件][golden] · [连携用例][chain] · [规则结果][rules-host] · [会话结果][session-host] |
| V115-R05 | 通过 | `V115ChainEventSessionTests` 的 10 项在会话宿主和 EditMode 通过。真实命令覆盖 C60 多次改单次成长 +30、触顶不长及商店购买改造 +50，C161 两张不同卡成长合计 +0.5 并排除同名卡与提交外成长，C135 用道具每次 +5 并排除免费解锁。核对重复命令与重载断言。[连携用例][chain] · [会话结果][session-host] |
| V115-R06 | 通过 | 搜索 `Core/Rules`、`Core/Session` 并读规则差异。顺子以 5 为基础，C29 每个来源降 1、最低 2，共一个牌型。C160 只给自身按真实再计加基础分，C158 逐次乘 `1.12ⁿ`。未发现小／大顺、全局再计加分、线性回旋镖或顺子基础长度改 4 的开关。[规则源码][rules-src] · [会话源码][session-src] |
| V115-D01 | 通过 | 将五曲线的 120 个普通目标与会话测试期望逐档核对，40 个高压目标逐个乘 3/2，首领的 160% 与 250% 在五档八个首领位置共 80 个结果均为偶数。例如五档第 2 关 420→630。核对冻结五档会话与高压选择覆盖。[配置][config] · [会话结果][session-host] |
| V115-D02 | 通过 | 两档 PlayMode 核新玩家仅 D1 可选，持久化用例核正式通关、重读记录及调试／练习排除。Windows 成品重放一档 0→1、三档 2→3 的解锁结果。[难度 PlayMode][difficulty-tests] · [正式记录用例][record-tests] · [回放索引][replays] |
| V115-D03 | **有缺陷** | 核对记录没有配置版本键、旧文件保留历史单手成绩。已有无效档位用例均通过。实际冻结记录加载对单比特 JSON 分隔符损坏仍返回四档通关、五档可选，见 F07。[记录解析][record] · [正式记录用例][record-tests] · [损坏输入][bad-record] |
| V115-D04 | 通过 | 依 F01 勘误核对存档版本守护、难度序列化和继续挑战。一局只有新局命令选择难度，读回同一难度；两档旧存档守护验证清除且无提示，正式记录分开。详见 F01。[用户决定][f01] · [会话结果][session-host] · [720p NUnit][nunit-720] |
| V115-D05 | 通过 | 六主题 × 三个窗口原图与两档 PlayMode 包含五卡边界、不重叠、锁项不能选。实图确认文字完整、按整词断行、只有“开始”用强调按钮样式。[矩阵索引][matrices] · [难度用例][difficulty-tests] |
| V115-D06 | 通过 | PlayMode 检查预览、暂停、整局结果、菜单记录行和首次通关提示。成品回放中同一局的档位一致，核到 D1/D3 结果分别解锁 D2/D4。[难度用例][difficulty-tests] · [一档终局][finish-d1] · [三档终局][finish-d3] |
| V115-D07 | 通过 | 配置目标只在 `difficulties[].normalTargets`。重算偶数、派生高压、同关随档不降与相邻步长，实际范围 31/28 至 14/5。冻结反例检查奇数、步长与档次倒挂。[配置][config] · [配置反例][config-tests] · [规则结果][rules-host] |
| V115-U01 | 通过 | 本条所列四处均核对散点可升级、颜色写“牌型倍率”、无重复散点行。两档的两项 U01 通过，原图复验见 F05、F06。已买行的价格显示另见 F08。[手册原图][handbook] · [指定升级原图][study] · [货架原图][shelf-before] · [战利品原图][loot-before] |
| V115-U02 | 通过 | 166 个冻结 EditMode `ScoreExplanationTests` 通过。两档 U02 对全红五连、C03、C159、C160 的实际提交断言比分重建、颜色位于牌型倍率，回音壁与步步高升各一行。成品图另核全蓝 22×5=110。[EditMode NUnit][nunit-edit] · [组合用例][score-tests] · [逐步明细][score] |
| V115-U03 | 通过 | 两档各核 35 张的四处一致，并执行本版新增的 19 张真正成长后的同步检查。对局卡、构筑图块、浮窗、整局结果一致，见 F04。[真实成长用例][growth-tests] · [1080p NUnit][nunit-1080] · [720p NUnit][nunit-720] |
| V115-T01 | 通过 | 比对 153 张卡配置与实际 `CardText114.json` 的短句和角标，最长 16 字。签署表共 54 行，含 53 张设计改动卡及 C43 散点跟随文案。内存重算文字改动表一致。两档 153 卡面用例通过。断行词表检查 249 词、1,295 条，术语检查 140 个文件、3,659 条字符串，违规与失效例外均零。[卡面表][card-text] · [文字改动][text-changes] · [CP1 决定][cp1] |
| V115-A01 | 通过 | 执行 `install_art.py --check` 与 V1.1.5 批次只读检查，输出 `INSTALL_CHECK_OK`、`BATCH_CHECK_OK W8B files=36 retired=0`。核 18 套插画／图标、选用版本及裁切记录。W8B 交接时的 36 项待入库差异在协调者入库后消除，双窗 A01 通过且原图核对完成，见 F02。[美术复盘][art-report] · [入库记录][task] · [安装清单][art-install] |
| V115-S01 | 通过 | 核 W5 原始 JSON 与日志，300,000 手 0 差异，70 项新规则覆盖均大于 0、最少 28。W5 配置散列复算与报告一致；相对冻结仅五档目标数组变化，核心源码无差异。W6 五档 228,480 次规划器自检及运行错误均为 0。判定以可复核的 30 万手原件为准。[W5 原始报告][sim-verify] · [W5 运行说明][w5] · [W6 结果与原始路径][w6-results] |
| V115-B01 | 通过 | 依种子复算原始整局数据。各档前 300 局胜场为 143／116／78／61／17（47.7／38.7／26.0／20.3／5.7%），各档 1,500 局胜场为 723／631／458／307／66（48.2／42.1／30.5／20.5／4.4%），均在各自要求区间。[W6 校准][w6] · [运行路径及结果][w6-results] |
| V115-B02 | 通过 | 各档首领关失败占所有失败为 336/777、365/869、433/1,042、520/1,193、599/1,434，全在 50% 以内。[整局结果入口][w6-results] |
| V115-B03 | 通过 | 一至四档前八关失败分别 73、79、111、106／1,500，均 ≤10%。逐关对照前六关目标，一至四档均 ≤旧版，一至三档逐档更松，五档第 2–6 关均高于四档。[配置][config] · [整局结果入口][w6-results] |
| V115-B04 | 通过 | 以实际到达该关的局数作分母，五档最低单关通过率分别 90.72%、89.89%、81.21%、77.53%、64.08%，均出现在第 24 关，满足 75%／60% 下限。[整局结果入口][w6-results] |
| V115-B05 | 通过 | 三档 458 个通关局，同点 247（53.9%）、其余 211（46.1%）。葫芦 95、散点 50、对子 30，三类分别达到 5%；颜色 20、顺子 15、无升级 1。[三档原始整局数据][d3-data] · [统计记录][w6-results] |
| V115-B06 | 通过 | 独立复算终局等级 2,736/13,965＝19.6%，购买与战利品事件 2,597/12,864＝20.2%。CP1 明确接受这项贴线结果，颜色数值未改。[三档原始整局数据][d3-data] · [CP1 决定][cp1] |
| V115-B07 | 通过 | 报告与数据一致。三档通关构筑中 C125 抛光匠 196/458（42.8%）、C58 老当益壮 195/458（42.6%）超过 40%，两张均列出。依简报由用户判断。[三档原始整局数据][d3-data] · [统计记录][w6-results] |
| V115-B08 | 通过 | 报告与指定 17×40 局原始数据一致。14 组有同目标旧规则基线，胜场均达到；另 3 组含新卡。按旧目标比较，11 个非对照可比组仅 4 组达到，另有对照 18 对 28。复算 102 个四关段中位数，最高 4.156（单刀赴会＋观众席，第 5–8 关），无一超过 8。依简报由用户判断。[送卡原始数据][grants] · [送卡报告][grant-report] |
| V115-B09 | 通过 | 旧、新结果逐行配对 1,733 组。低于 0.9 倍 75 组，按规定排除后 14 组，对应上限 90、20。两侧构筑、骰数、容量、提交和掷骰参数相同，262 组成长输入按记录用各版本参数。[旧版逐行结果][combos-old] · [新版逐行结果][combos-new] · [比较记录][combo-report] |
| V115-B10 | 通过 | 报告与三档前 300 局数据一致，78 个通关局中 12 张冷门卡均零持有，购买率均 ≤5%。清单为 C112、C05、C103、C83、C26、C136、C88、C07、C155、C85、C68、C102。依简报由用户判断。[三档原始整局数据][d3-data] · [逐卡购买率][w6-results] |
| V115-B11 | 通过 | 比对 35 对 `same/L` 记录，均为八骰且各配对的成长输入相同。最高总分 `612582117.1875 / 617287584.375 = 0.992377`，最小逐组比 0.958704，均达到 0.95 门槛。[旧版逐行结果][combos-old] · [新版逐行结果][combos-new] · [比较记录][combo-report] |
| V115-Z01 | 通过 | 三份 NUnit 与发现、门禁逐名一致并无重名。EditMode 8,239／8,239，两窗各 565／565，零失败、零跳过。读取规则 4,598、会话 653、表现 2,856 项结果全过，Python 日志 783 项 OK。门禁及 PDB 绑定重算相符。[门禁][gate] · [宿主索引][hosts] · [PDB 核对][pdb] |
| V115-Z02 | 通过 | 对照登记与 Git 差异。T-026 按新倍率重算 69,498／507,546，原 10× 爆发阈值和皇冠、计时、链条断言保留。T-036 取当架实际两条升级，原非升级行和逐字墨迹检查保留。T-043 随 CP1 新输入修夹具，保留原拒绝断言并增加缺索引、空索引拒绝。T-045 只将资产计数 184→187。T-046 区分已领和未领并增加等级及无箭头约束。相对第一轮增加 28 项 EditMode 和双窗各 3 项 PlayMode，相对第二轮逐名相同。抽查未见删除测试、降低阈值或减少无关断言。[测试登记][test-changes] · [规则用例登记][rule-test-changes] · [门禁][gate] |
| V115-Z03 | 通过 | 独立校验 ZIP、成品索引和原始日志。Windows 新目录解压记录核对 313 个文件。两条种子 5000 完整轨迹包含普通、高压、首领段和选档、解锁，D1 六主题各 360 步、D3 默认 306 步，七局均在第 24 关 `RunWon`、日志错误 0。按 §10 和 DELIVERY 的实际回放定义核验 §11 的“三段回放”。[Windows 包收据][win-package] · [成品回放][replays] · [冻结流程][delivery] |

四个作废冻结的原因与 Git、运行记录及归档一致。`0969f915` 的 Python 发布夹具失败触发 T-043，`e32d2a7f` 的发行构建计数守卫遗漏由 F-003 更正。第一、二轮冻结 `d8f2debd` 与 `a145dca2` 的包和回放均已另存，旧报告中 `replays/final` 的链接需在相应 `superseded-<提交>/final` 查阅。本报告使用输入索引绑定的第三轮结果。[运行记录][test-changes] · [第一轮报告][round1] · [第二轮报告][round2] · [冻结流程][delivery]

## 剩余缺口

- **当前冻结的返工项。** F07 的损坏正式记录回退、F08 的已购买货架报价均有复现证据。D03 的缺陷与已通过的自动用例并存，报告保留二者。
- **macOS 本机验证未完成。** 包与构建证明已核验。逐头读取六个通用二进制，均有 x86_64、arm64 切片。macOS 真机启动、Gatekeeper 和 Metal 画面缺实证。[macOS 包收据][mac-package] · [冻结流程][delivery]
- **校准复现缺口。** 方案 §3.8 在 §11 指定的 17 组之外另点名“满堂彩＋三足鼎立”复测。本轮在现有 W6 三档数据未找到该组。B09、B11 的旧版逐行输入与结果仍可重算；历史元数据引用的临时规格文件当前散列与当次记录不同，缺少旧规格原字节。[方案][plan] · [送卡报告][grant-report] · [旧版逐行结果][combos-old]
- **用户判断。** T02、A02 归用户，已核对 CP1 三个输入散列及其签署索引内 11 项文件散列。B06 的贴线接受有用户签署，B07、B08、B10 的数据已复核。X01 的 CP2 实际试玩仍未完成。[CP1 决定][cp1] · [签署索引][cp1-index]

[inputs]: ../../../artifacts/cache/v115/review/inputs.json
[gate]: ../unity/build-gate.json
[config]: ../../../DicePrototype/Assets/Game/Data/P0Config.json
[golden]: ../../../DicePrototype/Assets/Game/Data/GoldenScoresV115.json
[provenance]: ../rules/golden-provenance.json
[plan]: ../../../docs/specs/v115/UPDATE_PLAN.md#11-验收条件
[delta]: ../../../docs/specs/v115/RULES_DELTA.md
[readings]: ../../../docs/specs/v115/W4_OPEN_READINGS.md
[delivery]: ../../../docs/specs/v115/DELIVERY.md
[pdb]: ../unity/pdb-audit-7cbb7a85.json
[win-package]: ../packages/DicePrototype-p1.1.5-win-x64.zip.json
[mac-package]: ../packages/DicePrototype-p1.1.5-macos-universal.zip.json
[matrices]: matrices.json
[panel-720]: ../../../artifacts/cache/v114/resolution/after/freeze-7cbb7a85-v115-default-r1/1280x720/01-new-run.png
[panel-1080]: ../../../artifacts/cache/v114/resolution/after/freeze-7cbb7a85-v115-swiss-r1/1920x1080/01-new-run.png
[panel-wide]: ../../../artifacts/cache/v114/resolution/after/freeze-7cbb7a85-v115-glass-r1/3440x1440/01-new-run.png
[captures]: ../../../artifacts/cache/v115/review-captures/
[art-shop]: ../../../artifacts/cache/v115/review-captures/1280x720/a01-shop-sancai.png
[art-detail]: ../../../artifacts/cache/v115/review-captures/1920x1080/a01-detail-C161-glass.png
[art-compact]: ../../../artifacts/cache/v115/review-captures/1280x720/a01-compact-deco.png
[shelf-before]: ../../../artifacts/cache/v115/review-captures/1280x720/u01-shelf-default.png
[shelf-after]: ../../../artifacts/cache/v115/review-captures/1280x720/f06-shelf-bought-default.png
[loot-before]: ../../../artifacts/cache/v115/review-captures/1280x720/u01-loot-default.png
[loot-after]: ../../../artifacts/cache/v115/review-captures/1280x720/u01-loot-claimed-scatter.png
[handbook]: ../replays/final/trace-01/default/01-handbook.png
[study]: ../replays/final/trace-01/default/15-study114.png
[score]: ../replays/final/trace-01/default/12-score-steps.png
[finish-d1]: ../replays/final/trace-01/default/30-final-RunWon.png
[select-d3]: ../replays/final/trace-02/default/03-new-run.png
[finish-d3]: ../replays/final/trace-02/default/30-final-RunWon.png
[replays]: ../replays/final/index.json
[f01]: ../../../docs/specs/v115/F01_DECISION.md
[v11-plan]: ../../../docs/specs/v11/DEV_PLAN.md
[round1]: round1-d8f2debd.md
[round2]: round2-a145dca2.md
[nunit-edit]: ../unity/nunit-20261210-004652.xml
[nunit-1080]: ../unity/nunit-20261210-015700.xml
[nunit-720]: ../unity/nunit-20261210-030304.xml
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
[difficulty-tests]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V115DifficultyPlayModeTests.cs
[capture-tests]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V115ReviewCapturePlayModeTests.cs
[growth-tests]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V115GrowthEventsPlayModeTests.cs
[boundary]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Rules/V115BoundaryTests.cs
[chain]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Session/V115ChainEventSessionTests.cs
[config-tests]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Rules/V115ConfigTests.cs
[record-tests]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Presentation/V115DifficultyRecordTests.cs#L88
[rules-src]: ../../../DicePrototype/Assets/Game/Core/Rules/
[session-src]: ../../../DicePrototype/Assets/Game/Core/Session/
[record]: ../../../DicePrototype/Assets/Game/Runtime/FormalRecordStore.cs#L118
[difficulty-ui]: ../../../DicePrototype/Assets/Game/UI/GameApp.Difficulty115.cs#L25
[bad-record]: ../../../artifacts/cache/v115/review/w9r-round3-f07-corrupt.json
[record-repro]: ../../../artifacts/cache/v115/review/w9r-round3-f07-repro.py
[record-result]: ../../../artifacts/cache/v115/review/w9r-round3-f07-repro.json
[shop-row]: ../../../DicePrototype/Assets/Game/UI/GameApp.Shop14.cs#L393
[shop-price]: ../../../DicePrototype/Assets/Game/Core/Session/GameSession.Shop.cs#L51
[hosts]: ../hosts/freeze-7cbb7a85/hosts.json
[rules-host]: ../hosts/freeze-7cbb7a85/rules-results.json
[session-host]: ../hosts/freeze-7cbb7a85/session-results.json
[w5]: ../../../docs/specs/v115/W5_NOTES.md
[w6]: ../../../docs/specs/v115/W6_CALIBRATION.md
[w6-results]: ../balance/W6_FINAL_CHECKS.txt
[sim-verify]: ../../../artifacts/cache/v115/w5/verify_p115.json
[d3-data]: ../../../artifacts/cache/v115/w6/r4/run_r4_D3_5000x1500.json
[grants]: ../../../artifacts/cache/v115/w6/grants/
[grant-report]: ../balance/B08_GRANTS.md
[combos-old]: ../../../artifacts/cache/v115/sim115r4/results/full_base.jsonl
[combos-new]: ../../../artifacts/cache/v115/w6/combos/full_p115.jsonl
[combo-report]: ../balance/combos_compare_p115.md
