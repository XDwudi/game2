# V1.1.5 冻结版本独立只读复核报告 · 第 6 轮

**规格符合性 · 有缺陷。** 复核者负责的 33 项中 31 项通过。两个实例共用正式记录时，可在没有写入错误的情况下丢失已保存的通关档位（D03）。旧目标断言的退役登记漏记三处（Z02）。

**制作质量 · 有缺陷。** 两个成品包的托管逻辑均复现通关档位回退。默认风格 720p 的小骰面边线缺笔，成品回放终局带有上一个页面的残留控件。

| 项目 | 记录 |
| --- | --- |
| 日期 | 2026-12-11，美国东部时间 |
| 冻结版本 | `codex/v1.1.5`，`6baca956ec207ff283b29c28b3bfb8268ed20182`。HEAD `2988a2f1000c991fb580dc37fc215ca1f04c0135`。`git diff --stat 6baca956 HEAD -- DicePrototype tools tests` 退出 0、输出为空。三目录的跟踪工作区文件也与冻结一致。 |
| 复核者 | Codex 独立第 6 轮会话 `01a265d0-b820-7a43-8310-21f5c11a8893` |
| 实施方 | Claude 协调会话，Codex W8A、W8B、W9A、W9B、W9D，W4、W5、W5B、W9C 子代理，以及第 4、5 轮后的实施方对抗检查和登记核查人员。 |
| 独立性 | 本会话及本轮只读核查助手未参与实施或前五轮复核。主审直接读图、核对数据与源码并作出结论。引擎和成品依据既有运行原件，独立复现使用 Windows 上的 Mono 6.13.0 与临时文件。未启动 Unity、Blender、模拟器或成品。 |
| 版本绑定 | Unity `6000.6.7f1`，Mono，配置 `p1.1.5`，存档结构 11。配置 SHA-256 `3f9df7c1842c2140c9869ee7290f5ed03fca8772122b2e67d9ac3ce48bbe3650`，黄金集 `a2edfb055ec955d202627d74ac54ed50863d362dc799b713fd1af5a8662fee61`，门禁 `72b2426f189258f4f8a89cea1b3b9a6cfd5e7071598bde3f81ca07594b1ba212`，输入索引 `5c6742b4ef51124c897ba9221473d328e17f4ccce356c922adda0a1077b7236b`。索引 32 份原件的散列全部相符。[输入索引][inputs] · [门禁][gate] · [复算][audit] |

## 原图复验

- **新局面板。** 打开六套风格各 1280×720、1920×1080 和 3440×1440 的 `01-new-run.png`，共 18 张。五个选项有间距，整词断行，标题、状态、终关目标完整在框内。终关目标依次为 48,000,000／65,000,000／116,000,000／155,000,000／460,000,000。D2–D5 置灰，选中项以浅底和勾标记，只有「开始」用主操作的强调样式。锁档无按钮及射线命中、文字边界都有双窗断言。超宽来自编辑器矩阵。[原图路径及散列][visual] · [默认 720p][panel-720] · [瑞士 1080p][panel-1080] · [黑金超宽][panel-wide] · [难度用例][difficulty-tests]
- **三张新卡。** 核看六风格双窗的商店、对局卡列、紧凑槽和三张单卡详情，共 72 份取证。C159 的竹节与纵向骰列、C160 的弧墙与回转、C161 的木桩与水线在紧凑槽可辨。三彩 C160、C161 的自动裁框保住墙端和水线。双窗 A01 断言 Sprite 使用对应主题且在框内；18 插画与 18 图标都有源、导出、导入和生成记录。[取证清单][visual] · [720p 三彩紧凑槽][art-compact] · [1080p 彩绘玻璃详情][art-detail] · [W8B][w8b] · [导入清单][art-install]
- **散点、颜色和实付。** 成品手册有一个散点行，显示 `Lv.0 / 12`、`×1`，指定升级只有一个散点项，颜色写「牌型倍率」。六主题双窗核看 48 张买／领前后图和两张散点领取图。散点和全红分别花 2 金币，余额 200→196，价签均为「2 已购买」。已购显示「当前 Lv.1 · ×3」「当前 1 级 · 牌型倍率 +3」，领散点显示「已升级：当前 Lv.2」「倍率 ×5」，未领项仍预览。状态与「当前」数值合读可说明已经获得的收益，与其他当前值写法一致。小图示缺笔见 F17。[成品手册][handbook] · [指定升级][study-1080] · [已购][bought] · [已领][claimed] · [原图索引][visual]
- **七局成品回放与计分。** 一档六主题及三档默认核看选档、预览与通关。D1 六套结果均显示「一档 · 已解锁 二档」，D3 预览和暂停读三档，终局显示「三档 · 已解锁 四档」。一档首三个普通基准目标 120／240／400，三档为 150／300／480。成品逐步明细把「含 全蓝 +1」留在牌型倍率步，`22 × 5 = 110` 与实得分相符。回音壁和步步高升各自一行由同手实际提交的双窗 U02 断言验证。回放终局残留见 F18。[回放索引][replays] · [三档选档][choose-d3] · [三档通关][end-d3] · [逐步明细][score-image] · [U02 用例][score-tests]

### 本轮发现

**F15 · D03，共有正式记录的两个实例可静默回退已保存的档位。** 在临时路径写主记录（三档／100），创建两个 `FormalRecordStore`。一份正式记录提升最高单手，另一份记录 D4／501 通关。用一百万位且可读回的分数改变前一份写入耗时，重复时略调线程时序。冻结测试程序集和 Windows、macOS 两包内 Runtime DLL 在 Windows Mono 上分别复现 1／350、1／350、3／350 次。两次 `NoteRun` 都返回记录有提升，`LastWriteIssue` 都为空。重开读到完好的三档主文件，五档重新锁定。备份里的四档／501 证明该值已落盘再被替换。另以近 1 MiB 的合法扩展成员及普通分数 888 和 1000，在冻结测试程序集复现一次 5→4。小文件与普通分数的有限压力样本未见静默回退，未估算玩家发生率。项目允许多实例。`Persist` 读旧主文、合并，再独立执行 `File.Replace`，较晚的替换可用先前读取的档位。F-009 所记可报告、可重试的共享冲突无法涵盖该结果。[复现脚本][race-script] · [三程序集结果][race-results] · [Windows 抓到的主文和备份][race-win] · [普通分数补测][race-ordinary] · [记录源码][record-source] · [多实例配置][project-settings]

**F16 · Z02，T-002 少记三条退役的旧曲线断言。** 对 `V08BalanceTests.cs` 执行 `git diff ba9c7ba8 6baca956 --` 并查看改为 `V115_DifficultyCurvesFollowTheShapeRules` 的测试。旧方法钉住第 1／2／3／6／11／15／24 关的 160／320／500／5,500／54,000／300,000／32,000,000 共七个值。T-002 概括为「四个钉值」，也未列出具体是哪四个，无法追溯全部七条的退役。五档取代旧曲线有依据，新方法仍检查关数与形状。实际目标符合 W6 定稿。[完整差异][test-diff] · [T-002][register] · [冻结测试][curve-test]

**F17 · 默认风格 720p 的小骰面边线缺笔。** `u01-loot-default.png` 的未领取散点和一对小图底线缺失。独立矩阵 `1280x720/11-study.png` 的散点也缺底线，顺子部分边线不连续。1080p 指定升级及 720p 已领取图可看见完整边线。旧版 720p 指定升级的顺子也有缺笔，原有绘制问题延及新散点行。骰点、文字、倍率与状态仍可读，U01 规定项通过。该项为冻结原图可证实的轻微制作缺陷。[战利品原图][loot-before] · [720p 指定升级][study-720] · [1080p 对照][study-1080] · [旧版对照][study-old] · [绘制源码][pip-ui]

**F18 · Windows 成品回放终局保留上页控件。** 七局的 `29-RunWon-boss.png`、`30-final-RunWon.png` 均在显示解锁结果时保留右下角「查看整局结果」，顶边另留有勾。`tour.json` 分别记录 `SettlementContinue/Label` 和 `PersistentBadge/Check`。回放驱动直接发最终 `Continue`，等待短于首领结算揭示，结算收尾会再次激活旧按钮。普通结算入口有揭示期守卫，旧按钮只在回放路径实证。勾的普通可见性判断也未排除 `RunWon`，普通玩家入口尚缺直接原图。回放命令、终局及解锁与轨迹一致，Z03 通过；终局图带残留，尚缺干净的正常终局画面证据。[终局原图][end-d3] · [图层路径][visual] · [回放入口][replay-code] · [结算代码][settle-ui] · [达标勾可见性][badge-ui]

### 历轮发现复查

| 历轮发现 | 第 6 轮方法与结论 |
| --- | --- |
| F01（D04） | 原问题关闭。V1.1 §0 第 5 条、G6、§4.5 与用户答复「Keep silent」一致。`45044168` 只改文档。`d8f2debd..a145dca2` 两份黄金相关文件仅重绑两份方案散列与派生散列，2,582 例内容相同。双窗 `PLAY_V11_OLDSAVE_IncompatibleSaveIsRemovedWithoutReminderAndMenuShowsNoSave` 通过，旧正式记录 4,321 分仍可读并新增档位。[原文][v11] · [用户决定][f01] · [双窗结果][audit] · [记录用例][record-tests] |
| F02（A01） | 原问题关闭。双窗 `PLAY_V115_A01_NewCardArtInThePlayRowTheShopShelfAndTheDetailOfEveryStyle` 通过，六风格商店、对局、紧凑槽和详情实图及源件见原图复验。[取证][visual] · [A01 用例][capture-tests] |
| F03（R03、R05） | 原问题关闭。核对 16 张卡的 18 条冻结边界例与 C60、C161、C135 的 10 条真实命令连携例，规则和会话宿主与冻结 EditMode 均通过。[边界][boundary] · [连携][chain] · [宿主][hosts] |
| F04（U03） | 原问题关闭。`PLAY_V115_U03_RealGrowthOfEachNewCounterReadsTheSameInAllFourViews` 双窗通过，19 张新成长卡真实成长后四处一致。另核 35 张两态全量测试。[真实成长][growth] · [全量用例][growth-all] · [双窗名录][audit] |
| F05（U01） | 原问题关闭。`PLAY_V115_U01_ScatterOnTheShelfAndScatterAndColoursInTheHandLoot` 双窗通过。六风格两处实图的散点可升，颜色用语相符。[原图索引][visual] · [用例][capture-tests] |
| F06（已买或已领的升级文字） | 原问题关闭。复核 F-004、T-046 和 `f06-loot-claimed`、`f06-shelf-bought`、`u01-loot-claimed-scatter` 原图。已交易项显示本次交易后的等级和倍率，未交易项预览下一次升级。写法与其他当前值相符。[登记][register] · [领取源码][loot-ui] · [货架源码][shop-ui] · [已买图][bought] · [已领图][claimed] |
| F07（D03） | 原复现关闭。坏分隔符（逗号改句点）与越界档位按损坏。核对 F-005，冻结源码对应 PDB 绑定的 Runtime DLL，以及两包内 Runtime DLL 的独立复现相同。[原夹具][f07-old] · [本次结果][records-regression] |
| F08（已购实付） | 原复现关闭。除原图外独立执行购买，散点 2、全红 2、涨价服务 O08 为 8。买 O02 后已购 I08 保持 4，未买 I03 报价 3→2。回执和余额与已购显示相符。[已购图][bought] · [会话复现][shop-results] · [价格用例][price-tests] |
| F09（D03） | 原复现关闭。按 F-007 和对抗补项复测逐位置坏字节、外来空白、非法 UTF-8、双 BOM、重复键、错误类型、超限，以及合法四类空白、单 BOM、成员重排、嵌套、转义键和字符串、非 ASCII。损坏无备份只开放 D1，有完好备份时读备份，下次正式记录可恢复，备份不动。合法对象回写保留其他成员，外围 BOM 与空白按既定读法归一。受管字段规范写法覆盖程序产生的有效记录。练习、调试不写。解锁提示用 `ClearedByLastNote`。F15 涉及另一种交错。[原夹具][f09-old] · [登记][register] · [本次 232×3 明细][records-regression] |
| F10（读档实付校验） | 原复现关闭。由冻结源码独立编译的 Core DLL 和两包 Core DLL 实跑。D1 种子 5000 走合法命令进店，C21 实付 4，余额 6→2，卖后 4。常规及售后读档、从已购普通局复制调试工作区可用。只改实付、实付和回执价格一同改，或把购买效果移给 Continue／另一件商品的 Buy 都拒绝。两窗六风格价签见原图。[原夹具][f10-old] · [校验][price-source] · [本次输出][shop-results] · [价签][bought] |
| F11（D03，持续占用） | 原复现关闭。只读、共享写与删除的句柄保持到写入。完好主文未被替换，主文坏且备份打不开也不写。释放后 `Recheck` 取较高值，文件不动。之后正式记录可写回暂存的较高值。菜单和新局共用重读入口。[原夹具][f11-old] · [补充结果][records-extra] · [菜单源码][record-ui] |
| F12（D03，大小上限） | 原复现关闭。精确 1 MiB 无换行、邻近上限分数增位及超限拒写均通过。扩展字段放不下时写仅含受管值的可读主文，原完好记录进入备份。两字段也放不下时保持原文件并标待写。合法 500,000 层数组、170,000 层对象可读，300,000 位分数反复记录没有每次解析大整数。[原夹具][f11-old] · [补充结果][records-extra] |
| F13（D03，加载之后才坏） | 原复现关闭。载入后截断、坏字节、删除、换成较低完好记录，下次未提升的正式记录也修复。坏或缺失的主文不成为备份，已存当前值、练习和调试不写。两个实例依次写会合并最大值，重叠写见 F15。[回归][records-regression] · [补充结果][records-extra] |
| F14（Z02） | 原三处关闭。T-048 补登挑战开局目标、商店文字及商店顶栏首领基准，也覆盖 V06、V18、V10 的同类迁移。场景及比较保留。T-002 另见 F16。[T-048][register] · [基线差异][test-diff] |

F-009 的余险中，文件持续不可访问时暂存内存、关游戏前可能未写，符合现有 I/O 失败后待写重试的做法。已识别的读取与替换失败有待写信号。两次替换造成静默回退时无待写信号，F15 不能按已知共享冲突接受。[登记][register] · [补充用例][records-extra] · [并发原件][race-results]

## §11 复核者逐条判定

| 编号 | 结论 | 方法与原件 |
| --- | --- | --- |
| V115-R01 | 通过 | 实跑 `python -B tools/v115_config.py --check`、`--diff-rules`，对照 §4、§5 和规则细则。188 个路径含 50 张改动卡、三张新卡和 §4.2 联动的 C43，以及牌型、颜色、难度、存档、内容数和 48 个退役关卡目标字段。唯一卡只加 C159，奖励及关卡类型保持。曲线按 §8.3 的 W6 定稿。[方案][plan] · [规则细则][rules] · [差异输出][config-diff] |
| V115-R02 | 通过 | 实跑 `python -B tools/v115_golden.py check`。黄金集和来源与独立生成器逐字相符，2,311 条继承输入与 271 条新增，共 2,582 条通过冻结比较。另核 §8.1 的纯函数、8 货架和 13 解锁。独立手算 N024 `floor(11×(2.5+1))=38`，N071 `15×10×1.5=225`，N095 `floor((17+6+2×25)×2.5)=182`，N113 `18×(4+7)=198` 后成长 +1，N183 `16×(4+1+4)×(1+1+2)=576` 后 C161 成长 +0.5。[黄金原件][golden] · [来源][provenance] · [W4 记录][w4] · [EditMode][nunit-edit] |
| V115-R03 | 通过 | 53 张卡逐个核黄金触发／不触发，自然总触发的八张用失效验证不触发。37 张有黄金边界，另 16 张有 18 条规则边界例。按 RULES_DELTA §12 对到方案 §4.7 的 13 个裁定，均有具名通过用例。[黄金标签][provenance] · [边界断言][boundary] · [规则宿主][host-rules] |
| V115-R04 | 通过 | 核 N113、N183 先用旧值再应用成长计划。旧值后成长会话、C60 的 GrowthHalf、C161 的实例去重及保存往返通过。核源码模仿不另开成长计划，减益只读一半增长量。[规则细则][rules] · [边界][boundary] · [会话宿主][host-session] |
| V115-R05 | 通过 | 十条会话结果逐名通过。永久骰面由提交、结算、货架、自选改动时 C60 每事件一次；C161 只计本次其他成长实例；C135 普通使用和 I13 各扣一次各长一次，C154 免费撤回无扣次。存档往返与重发命令不重复。[连携用例][chain] · [会话宿主][host-session] |
| V115-R06 | 通过 | 搜索 `Core/Rules`、`Core/Session` 并读基线差异。顺子从 5 起，C29 每来源减 1 至 2，回音壁加整手基础分，回旋镖为 1.12 的幂。未见小顺／大顺、全局再计加分、线性回旋镖或常规长度改 4 的开关。[计分源码][scoring] · [配置校验][config-validation] |
| V115-D01 | 通过 | 整数复算 120 个普通目标、40 个可选高压目标及 B11／B31 在五档八个首领关的 80 个偶数关系。第 2 关覆盖 360／420／450／480／630。逐关用例验证读值，成品预览及校准日志与会话目标相符。[配置][config] · [难度复算][curves] · [配置测试][difficulty-config] · [成品][replays] |
| V115-D02 | 通过 | 双窗新玩家只有 D1 可选，D1 通过后 D2 可选，支持记忆和锁档回退。表现宿主验证重启、调试、工作区和练习隔离。七局常规成品记录分别 0→1、2→3。共有路径见 D03。[双窗难度用例][difficulty-tests] · [记录测试][record-tests] · [七局存档][save-sim] |
| V115-D03 | 有缺陷 | 三份程序集各 232＋23 个独立复现条件符合预期，冻结 Unity 与表现宿主各 54 条 D03 通过。加载旧记录及 F07、F09、F11–F13 的原复现通过。共有路径的 F15 使完好主记录静默回退并重新锁档。[原场景回归][records-regression] · [补充用例][records-extra] · [并发原件][race-results] |
| V115-D04 | 通过 | 按 F01 用户勘误及双窗旧局静默清除，校验未知或缺失档位。七局保存包实际载荷散列、schema 11、档位与 `RunWon` 相符。局内目标持续读 `RunState.difficultyId`。[用户决定][f01] · [保存包复算][save-sim] · [会话源码][session-source] |
| V115-D05 | 通过 | 六风格三尺寸 18 原图复验，双窗实测卡片与文字边界、禁用命中及主操作。超宽为离屏矩阵。[矩阵][matrices] · [原图路径和散列][visual] · [双窗用例][difficulty-tests] |
| V115-D06 | 通过 | 双窗 D06 验证预览、暂停、结果、菜单与解锁提示，成品可见三档选择与四档解锁，六主题一档均解锁二档。[双窗用例][difficulty-tests] · [三档选档][choose-d3] · [三档终局][end-d3] |
| V115-D07 | 通过 | `difficulties[].normalTargets` 是唯一来源，`stages[]` 无目标字段。复算 115 个步长、120 个正偶数和升档不降，三个配置用例涵盖长度、顺序、格式、奇数、首领倍数与步长反例及 1.10 边界。[难度复算][curves] · [配置测试][difficulty-config] · [规则宿主][host-rules] |
| V115-U01 | 通过 | 成品手册、指定升级及两窗六主题货架、战利品原图核读，两条 U01 双窗通过。散点唯一且可升级，颜色写「牌型倍率」。小图缺笔另见 F17。[手册][handbook] · [指定升级][study-1080] · [取证][visual] · [用例][capture-tests] |
| V115-U02 | 通过 | `ScoreExplanationTests` 核分步重建和不一致拒绝。双窗实际提交 C03／C159／C160 的全红顺子，颜色 +1.5 在牌型倍率步，两张新卡各一行，重建尾值等于实得分。成品抽图 22×5＝110。[EditMode][nunit-edit] · [双窗用例][score-tests] · [成品明细][score-image] |
| V115-U03 | 通过 | 两窗 35 张卡两状态四入口一致，19 张新增成长卡经真实命令成长后四处同步。核读旧成长回归及冻结结果。[全量用例][growth-all] · [真实成长][growth] · [双窗名录][audit] |
| V115-T01 | 通过 | 核冻结配置、卡文及目录，53 张规格卡加 C43。227 条卡牌文字和 4 条首领文字有登记，在内存重生后与原文件逐字相同。卡面角标与短句相同，最长 16 码点，双窗实际 153 张卡面测试通过。词表 249 词与 1,295 条，术语 140 文件、3,659 条，0 违规、0 失效允许项。[文字登记][text-changes] · [卡文][card-text] · [复算][curves] · [术语原输出][glossary] |
| V115-A01 | 通过 | `install_art.py --check` 及批次 `--check` 通过，36 件，无退役。18 插画、18 紧凑图标的源、导入件、生成记录与默认 CP1 散列相符。双窗运行 Sprite 断言和 72 份原图相符。[W8B][w8b] · [导入清单][art-install] · [结果与原图][visual] |
| V115-S01 | 通过 | W5 原始 `verify` 300,000 手零差异，70 项新规则计数均正，最低 28。核 `f46fdf64..6baca956`，规则核心与快速计分不变，会话后续变动为购买记录与校验。`verify` 的目标独立抽样。八份 W6 原始日志的 228,480 次可预测提交零差异，含 C53 等不可预知分支从规划器自检计数排除。采用有原始文件的 300,000 手。[W5 原始数据][verify] · [W5 说明][w5] · [W6 自检复算][save-sim] |
| V115-B01 | 通过 | 复算五档种子 5000–5299 共 143／116／78／61／17 胜；1,500 局 723／631／458／307／66 胜，均在对应区间。候选 SHA 与每次实际运行的生效档位目标相符。[原始样本][w6raw] · [复算][balance] |
| V115-B02 | 通过 | 按失败关类型重计，五档首领占 43.24%／42.00%／41.55%／43.59%／41.77%，均 ≤50%。[原始样本][w6raw] · [复算][balance] |
| V115-B03 | 通过 | 一至四档至第 8 关结束前分别失败 73、79、111、106／1,500，均 ≤10%。一至四档前六关不高于 p1.1.4，一至三档逐档更松。五档第 2–6 关高于四档。[配置][config] · [复算][balance] |
| V115-B04 | 通过 | 按到达每关的样本重算，五档最低均在 24 关，90.72%／89.89%／81.21%／77.53%／64.08%，满足下限。[原始样本][w6raw] · [复算][balance] |
| V115-B05 | 通过 | 三档 458 胜局，同点 247（53.93%），葫芦 95、散点 50、对子 30、颜色 20、顺子 15、未升级 1。已分类的非同点 45.85%，计入未分类为 46.07%。葫芦、散点、对子过 5%。[原始输出][w6d3] · [复算][balance] |
| V115-B06 | 通过 | 终局等级 2,736／13,965＝19.59%，按购买及战利品升级事件为 2,597／12,864＝20.19%。CP1 已签贴线。重新核对清单及 11 份签署文件散列。[CP1 决定][cp1] · [签署索引][cp1-index] · [复算][balance] |
| V115-B07 | 通过 | 报告与数据相符，三档胜局只有抛光匠 C125（196／458，42.79%）与老当益壮 C58（195／458，42.58%）超过 40%。取舍归用户。[原始输出][w6d3] · [复算][balance] |
| V115-B08 | 通过 | 报告与数据相符。17 组各 40 局，重算种子 1000–1039 和 102 个关段中位数。同难度的 14 个可比组全部不少于旧规则，三组含新卡。旧目标直接比时 11 个非对照可比组只有 4 组达到，对照为 18 对 28。最高 4.156（单刀赴会＋观众席，第 5–8 关），无 >8。两口径已披露，取舍归用户。[原件][grants] · [送卡报告][grant-report] · [复算][balance] |
| V115-B09 | 通过 | 以组合、阶段、角色与卡组配对 1,733 行，每组 500 手。75 组低于 0.9，排除约定情形后 14 组。262 行成长输入因旧版能力不同而异，种子、骰数、容量、提交数及掷骰等共通输入一致。[旧逐行输出][combos-old] · [新逐行输出][combos-new] · [复算][balance] |
| V115-B10 | 通过 | 报告与数据相符。三档 300 局，买入／出现 ≤5% 且通关持有 ≤1% 为 12 张，C112、C05、C103、C83、C26、C136、C88、C07、C155、C85、C68、C102，少于 20。取舍归用户。[三档原件][w6d3] · [复算][balance] |
| V115-B11 | 通过 | 八骰同点后期 35 行，最高一关 612,582,117／617,287,584＝0.992377，逐组最低 0.958704，达到 0.95。[旧逐行输出][combos-old] · [新逐行输出][combos-new] · [复算][balance] |
| V115-Z01 | 通过 | XML 实际 `fullname` 与发现清单、门禁逐名比对，EditMode 8,299，1080p、720p PlayMode 各 565，零重名、失败、跳过或不确定。规则／会话／表现／Python 4,598／661／2,908／783。11,079 门禁文件、五组 DLL/PDB、373 源文档与 990 张矩阵 PNG 散列相符。[门禁][gate] · [EditMode][nunit-edit] · [1080p][nunit-1080] · [720p][nunit-720] · [宿主][hosts] · [独立复算][audit] |
| V115-Z02 | 有缺陷 | 直接取 `git diff ba9c7ba8 6baca956 -- DicePrototype/Assets/Game/Tests tests`。以 61 个已存在文件的改段按方法、夹具和断言对照两份登记，另有 22 个新增文件，无删除或重命名文件。T-048 对 F14 的修复有效。T-002 有新发现 F16，重点核对见下。[基线差异][test-diff] · [登记][register] · [规则登记][register-rules] |
| V115-Z03 | 通过 | 核 Windows 新解压目录的实际 Player 原件。选档对应轨迹新局步；其余一档各 360 条、三档 306 条受理。七局 `RunWon`、第 24 关、退出 0、错误 0。两轨迹、七组日志及报告、217 原图、Windows ZIP 313 成员散列与 CRC 相符。三档先预置二档已通关。终局截图残留另见 F18。[回放][replays] · [Windows 包清单][win-package] · [复算][audit] |

Z02 逐段对照评分期望与夹具、旧配置及卡文、图像字形、内容来源和发行校验。T-026 重算 69,498／507,546／104，爆分档和十倍门槛保留。T-036 检查实际店里的两项升级及 I08、O04、O08，I07 原范围不变。T-043 跟随 CP1 签署格式且增空索引和缺审阅页拒绝。T-045 扩到 187 并保留集合和字节检查。T-046 补严已领取等级和无箭头断言。T-047 按原取消结果断言，只改虚拟右键事件焦点路由。T-048 覆盖八处目标迁移。R-074 明确登记结构校验已淘汰的 C11 数字键入口，缺项、未知键与类型断言保留。比较中未发现为让测试通过而删除测试、降低质量阈值或减少与本版无关的断言。T-002 的旧值数量仍有 F16。[基线差异][test-diff] · [登记][register] · [规则登记][register-rules]

## 剩余缺口与适用范围

- **冻结处置。** 核对七个作废点 `0969f915`、`e32d2a7f`、`d8f2debd`、`a145dca2`、`7cbb7a85`、`b8b8d2e2`、`e5e91620` 及对应失效原因与后续的重跑记录。本报告仅判 `6baca956`。F15、F16 使本次冻结未达到两项复核通过的预发行条件。[交付契约][delivery] · [冻结运行登记][register] · [任务书][brief]
- **平台与警告。** 构建 Windows 0 错误／9 警告，macOS 0 错误／89 警告。两包分别为 465,878,638 字节／313 项、506,304,267 字节／315 项，重新核对全部成员散列和 CRC。macOS 包清单有六个 Universal 二进制和临时签名收据。macOS 真机启动、Gatekeeper 与 Metal 画面均**未完成**；包内托管程序集本轮使用 Windows Mono 复现。成品水印与构建配置 `m_Development: 1` 一致。Windows 七份 Player 日志的四项 URP shader stripping 警告在 V1.1.4 亦见，错误计数为 0。移动端和本版专项性能测试按方案有理由不适用。[Windows 构建][win-build] · [macOS 构建][mac-build] · [macOS 包][mac-package] · [两包复算][audit] · [Player 日志核对][visual] · [Windows 构建配置][win-profile]
- **用户判断与证据限制。** T02、A02 按实际 CP1 签署范围，默认插画已签，另五套风格观感与 X01 真人体验待 CP2。B07、B08、B10 只判报告与数据一致。§3.8 另提的满堂彩＋三足鼎立查到早期 35／40 试算，未见定稿三档复测。B09、B11 旧搭配规格的原字节和逐骰面未随现有样本留存，复算依据是共通配置字段的逐行配对。回音壁与步步高升同手有双窗断言，缺对应成品原图。F18 中的普通玩家终局尚缺干净的成品原图。[CP1][cp1] · [校准][calibration] · [旧逐行输出][combos-old] · [U02 双窗用例][score-tests]

[inputs]: ../../../artifacts/cache/v115/review/inputs.json
[brief]: ../../../docs/specs/v115/briefs/W9R_INDEPENDENT_REVIEW.md
[plan]: ../../../docs/specs/v115/UPDATE_PLAN.md
[rules]: ../../../docs/specs/v115/RULES_DELTA.md
[delivery]: ../../../docs/specs/v115/DELIVERY.md
[gate]: ../unity/build-gate.json
[audit]: ../../../artifacts/cache/v115/review/r6-evidence.txt
[visual]: ../../../artifacts/cache/v115/review/r6-visual-verification.json
[matrices]: matrices.json
[panel-720]: ../../../artifacts/cache/v114/resolution/after/freeze-6baca956-v115-default-r1/1280x720/01-new-run.png
[panel-1080]: ../../../artifacts/cache/v114/resolution/after/freeze-6baca956-v115-swiss-r1/1920x1080/01-new-run.png
[panel-wide]: ../../../artifacts/cache/v114/resolution/after/freeze-6baca956-v115-deco-r1/3440x1440/01-new-run.png
[study-720]: ../../../artifacts/cache/v114/resolution/after/freeze-6baca956-v115-default-r1/1280x720/11-study.png
[study-1080]: ../../../artifacts/cache/v114/resolution/after/freeze-6baca956-v115-default-r1/1920x1080/11-study.png
[study-old]: ../../../artifacts/cache/v114/resolution/after/freeze-529cc34b-default/1280x720/11-study.png
[art-compact]: ../../../artifacts/cache/v115/review-captures/1280x720/a01-compact-sancai.png
[art-detail]: ../../../artifacts/cache/v115/review-captures/1920x1080/a01-detail-C161-glass.png
[bought]: ../../../artifacts/cache/v115/review-captures/1280x720/f06-shelf-bought-default.png
[claimed]: ../../../artifacts/cache/v115/review-captures/1280x720/u01-loot-claimed-scatter.png
[loot-before]: ../../../artifacts/cache/v115/review-captures/1280x720/u01-loot-default.png
[handbook]: ../replays/final/trace-01/default/01-handbook.png
[choose-d3]: ../replays/final/trace-02/default/03-new-run.png
[end-d3]: ../replays/final/trace-02/default/30-final-RunWon.png
[score-image]: ../replays/final/trace-02/default/12-score-steps.png
[replays]: ../replays/final/index.json
[w8b]: ../../../docs/specs/v115/W8B_REPORT.md
[art-install]: ../../../tools/art_v11/install_manifests/v115-install.json
[race-script]: ../../../artifacts/cache/v115/review/r6-records-race-relock.py
[race-results]: ../../../artifacts/cache/v115/review/r6-records-race-relock/results.json
[race-win]: ../../../artifacts/cache/v115/review/r6-records-race-relock/windows-package/
[race-ordinary]: ../../../artifacts/cache/v115/review/r6-records-race-followup/results.json
[record-source]: ../../../DicePrototype/Assets/Game/Runtime/FormalRecordStore.cs#L467
[record-tests]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Presentation/V115DifficultyRecordTests.cs
[record-ui]: ../../../DicePrototype/Assets/Game/UI/GameApp.Records111.cs#L31
[records-regression]: ../../../artifacts/cache/v115/review/r6-records-regression/results.json
[records-extra]: ../../../artifacts/cache/v115/review/r6-records-extra/results.json
[project-settings]: ../../../DicePrototype/ProjectSettings/ProjectSettings.asset#L102
[register]: ../../../docs/specs/v115/TEST_CHANGES.md
[register-rules]: ../../../docs/specs/v115/TEST_CHANGES_RULES.md
[curve-test]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Session/V08BalanceTests.cs#L170
[test-diff]: ../../../artifacts/cache/v115/review/r6-test-audit-diff.txt
[pip-ui]: ../../../DicePrototype/Assets/Game/UI/GameApp.Art07Shop.cs#L224
[v11]: ../../../docs/specs/v11/DEV_PLAN.md
[f01]: ../../../docs/specs/v115/F01_DECISION.md
[f07-old]: ../../../artifacts/cache/v115/review/w9r-round3-f07-repro.py
[f09-old]: ../../../artifacts/cache/v115/review/w9r-round4-records-repro.py
[f10-old]: ../../../artifacts/cache/v115/review/w9r-round4-shop-repro.cs
[f11-old]: ../../../artifacts/cache/v115/review/r5-records-repro.py
[shop-results]: ../../../artifacts/cache/v115/review/r6-shop-probe/results.txt
[price-source]: ../../../DicePrototype/Assets/Game/Core/Session/GameSession.Validation.cs
[price-tests]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Session/V115ShopPriceSessionTests.cs
[loot-ui]: ../../../DicePrototype/Assets/Game/UI/GameApp.Loot15.cs
[shop-ui]: ../../../DicePrototype/Assets/Game/UI/GameApp.Shop14.cs
[replay-code]: ../../../DicePrototype/Assets/Game/Runtime/Verification/Art073CaptureTour.Release11.cs#L251
[settle-ui]: ../../../DicePrototype/Assets/Game/UI/GameApp.Art07Settlement.cs#L31
[badge-ui]: ../../../DicePrototype/Assets/Game/UI/GameApp.Art07PostEffects.cs#L202
[capture-tests]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V115ReviewCapturePlayModeTests.cs
[difficulty-tests]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V115DifficultyPlayModeTests.cs
[difficulty-config]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Rules/V115ConfigTests.cs
[score-tests]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V115ScorePlayModeTests.cs
[growth]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V115GrowthEventsPlayModeTests.cs
[growth-all]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V114GrowthJourneyPlayModeTests.cs
[boundary]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Rules/V115BoundaryTests.cs
[chain]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Session/V115ChainEventSessionTests.cs
[nunit-edit]: ../unity/nunit-20261211-101251.xml
[nunit-1080]: ../unity/nunit-20261211-112306.xml
[nunit-720]: ../unity/nunit-20261211-122922.xml
[hosts]: ../hosts/freeze-6baca956/hosts.json
[host-rules]: ../hosts/freeze-6baca956/rules-results.json
[host-session]: ../hosts/freeze-6baca956/session-results.json
[config]: ../../../DicePrototype/Assets/Game/Data/P0Config.json
[config-validation]: ../../../DicePrototype/Assets/Game/Core/Rules/ConfigValidation.cs
[session-source]: ../../../DicePrototype/Assets/Game/Core/Session/GameSession.cs
[scoring]: ../../../DicePrototype/Assets/Game/Core/Rules/ScoreCalculator.cs
[golden]: ../../../DicePrototype/Assets/Game/Data/GoldenScoresV115.json
[provenance]: ../rules/golden-provenance.json
[config-diff]: ../../../artifacts/cache/v115/review/r6-config-diff.txt
[curves]: ../../../artifacts/cache/v115/review/r6-rules-text.txt
[save-sim]: ../../../artifacts/cache/v115/review/r6-save-sim.txt
[w4]: ../../../docs/specs/v115/W4_NOTES.md
[w5]: ../../../docs/specs/v115/W5_NOTES.md
[verify]: ../../../artifacts/cache/v115/w5/verify_p115.json
[text-changes]: ../../../docs/specs/v115/TEXT_CHANGES.md
[card-text]: ../../../docs/specs/v115/CARD_TEXT.md
[glossary]: ../../../artifacts/cache/v115/review/r6-glossary.json
[calibration]: ../../../docs/specs/v115/W6_CALIBRATION.md
[cp1]: ../../../docs/specs/v115/CP1_DECISION.md
[cp1-index]: ../../../docs/specs/v115/CP1_INDEX.json
[w6raw]: ../../../artifacts/cache/v115/w6/
[w6d3]: ../../../artifacts/cache/v115/w6/r4/run_r4_D3_5000x1500.json
[grants]: ../../../artifacts/cache/v115/w6/grants/
[grant-report]: ../balance/B08_GRANTS.md
[combos-old]: ../../../artifacts/cache/v115/sim115r4/results/full_base.jsonl
[combos-new]: ../../../artifacts/cache/v115/w6/combos/full_p115.jsonl
[balance]: ../../../artifacts/cache/v115/review/r6-balance.txt
[win-build]: ../unity/build-windows-5bc1fa447313477ba370e326eeb7fee4.json
[mac-build]: ../unity/build-macos-ec638acf43b94716abc0910ab5b78615.json
[win-package]: ../packages/DicePrototype-p1.1.5-win-x64.zip.json
[mac-package]: ../packages/DicePrototype-p1.1.5-macos-universal.zip.json
[win-profile]: ../../../DicePrototype/Assets/Settings/BuildProfiles/Windows_x64.asset
