# V1.1.5 冻结版本独立只读复核报告（第 7 轮）

**规格符合性：有缺陷。** 正式解锁记录可在两个写入者之间回退（F19），旧测试的双实例不触发覆盖缩小（F21），两项违反 D03、Z02。

**制作质量：有缺陷。** 正常锁路径、七局成品回放和本轮抽看的界面通过相应复验。锁失效后仍可能覆盖已落盘的通关记录（F19），正式存档中同时改动实付价和所属回执可绕过一致性检查（F20），双实例回归覆盖仍有缺口（F21）。

| 项目 | 记录 |
| --- | --- |
| 日期 | 2026-12-11，美国东部时间 |
| 冻结版本 | `codex/v1.1.5`，`ad76e25c7f65a6156e31ab942a97bfde000feb8d`。实查 HEAD `35f3029c0f30f33fe5f335eb9355283976469a4f`，`git diff --stat ad76e25c HEAD -- DicePrototype tools tests` 与工作树对应路径的差异均为空。 |
| 复核者 | 第 7 轮独立主审，Codex 会话 `01a267ef-3d82-7670-b202-dcd8192f073a` |
| 实施方 | Claude 协调会话，Codex W8A、W8B、W9A、W9B、W9D，W4、W5、W5B、W9C 子代理，以及协调者在第 4–6 轮后的对抗检查、第 5 轮后的登记核对人员。 |
| 独立性 | 主审与本轮三个只读核查助手均未参与本版实施或前六轮复核。主审亲自核看冻结 PNG、验证门禁与成品回放原件并作出结论。独立复现只在获准的暂存目录中运行，未启动 Unity、Blender、模拟器或发行 Player，未构建或打包。 |
| 版本绑定 | Unity `6000.6.7f1`、Mono、配置 `p1.1.5`、存档结构 11。配置 SHA-256 `3f9df7c1842c2140c9869ee7290f5ed03fca8772122b2e67d9ac3ce48bbe3650`，黄金集 `a2edfb055ec955d202627d74ac54ed50863d362dc799b713fd1af5a8662fee61`，构建门禁 `bb7eae59b16ca5396652762a3c6a40ddaff9874898d121d2bf1c31be5a78fb54`，输入索引 `8aefe62a4ee169a44631098ab88e6500cc527b24aa8f3a0119273aebf22e59ff`。[输入索引][inputs] · [门禁][gate] · [复算][binding] |

## 原图复验

- **新局。** 从六份矩阵各打开 1280×720、1920×1080、3440×1440 的 `01-new-run.png`，共 18 张。五张卡成一排、互有间距，五个终关目标和锁定提示均在框内，说明在语意边界断行。二至五档置灰，双窗用例确认无按钮或射线命中。选中的一档有状态底色和勾，行动按钮只有「开始」使用强调色。三档成品回放能看到三档已选、一二档已通关、四五档锁定。[六份矩阵][matrices] · [默认 720p][panel] · [三档选档原图][d3-choice] · [难度用例][difficulty-tests]
- **三张新卡。** 打开两档窗口六风格共 72 张 A01 原件，核对货架、对局行、紧凑槽和三张独立详情。C159 的竹节骰、C160 的弧形回音墙、C161 的水位尺与小船能分别识别，紧凑槽也有各自图标，字号变化不遮主体。抽核三彩 C160、C161 的自动裁切和 C159 的人工裁切，主体仍在框内。18 套插画和图标的来源、落地文件及 Unity 元数据可追，默认三张与 CP1 的 r03 同字节。批次只读检查报 `BATCH_CHECK_OK W8B files=36 retired=0`，全套安装检查报 `INSTALL_CHECK_OK`。[原图及时间索引][visual] · [紧凑槽原图][art-compact] · [商店原图][art-shop] · [详情原图][art-detail] · [安装清单][art-manifest] · [W8B 报告][w8b]
- **散点、颜色与实付。** 打开两档窗口六风格的 48 张货架、战利品领取前后图及两张散点领取补图。手册中散点只有一行，`Lv.0 / 12`、`×1`。指定升级只有一个散点槽，颜色写「牌型倍率」。实付前后余额 200→196，散点、全红的已购价签各 2 金币。结清状态写「当前 Lv.1 · ×3」「当前 1 级 · 牌型倍率 +3」，领取散点后写「已升级：当前 Lv.2」「倍率 ×5」。结合「已购买」「已领取」，所得数值明确，和构筑等处的当前值写法一致。未结清状态仍显示预览或即时价。涨价服务及购买 O02 前后的可变价格由独立会话复现补证。[成品手册][handbook] · [指定升级][study] · [已购原图][bought] · [已领原图][claimed] · [取证用例][capture-tests] · [会话复现][shop-results]
- **计分和细线。** 打开成品得分明细与逐步明细，牌型倍率一步显示「含 全蓝 +1」，`22 × 5 = 110` 与实得分一致。双窗真实提交的 U02 另查回音壁、步步高升各一行。打开本冻结 720p 的 `f17-loot`、`f17-study`、`u01-loot-default`，以及矩阵 720p、1366×768、1600×900、1080p、1440p、3440×1440 的指定升级图，原先散点、顺子与一对的四边均能辨认。逐像素对照上一冻结，1080p 六风格的指定升级、得分明细、结算截图各自整张 RGB 相同，默认指定升级的顺子和散点局部在 1440p 和超宽也相同。720p 原图看见新局规则线、按钮高光线、得分明细行线、关卡卡片战利品线、结算标题线、结果印章内框。手册进阶规则和颜色标签页的分隔线另核源码，实绘证据限制见末节。[四边像素对照][edge-compare] · [720p 战利品][f17-loot] · [720p 结算][settlement] · [720p 得分明细][score720] · [逐步明细][steps] · [1080p 原像素对照][capture-binding]
- **七局 Windows 成品回放。** 逐局打开选档、首领后的 `29-RunWon-boss.png` 与 `30-final-RunWon.png`。一档六主题均显示「一档 · 已解锁 二档」，三档默认显示「三档 · 已解锁 四档」。14 张结果原图和对应 `tour.json` 中，均无上一页的继续键或达标勾，保留结果页自己的「上一手明细」和「全关完成」。再看双窗正常结算进入结果、结算揭示中直接继续的四张 F18 测试原图，观察一致。双窗用例另确认第一帧无旧勾，从结果页重播时正常显示本关印章，回到结果时清除，主菜单继续已达标关卡时只显示一个勾。[成品回放索引][replays] · [一档结果原图][d1-end] · [三档结果原图][d3-end] · [玩家入口测试原图][f18-ordinary] · [揭示中继续原图][f18-early] · [F17/F18 测试源码][f17-f18]

## 本轮发现

**F19 · 正式通关记录在锁不可用时仍可能回退（D03，F15 延伸）。** 用 `concurrency.py` 从门禁绑定的 Runtime DLL 与两个 ZIP 中的 Runtime DLL 启动独立 Windows Mono 子进程。先存三档已通关、最高单手 100，把记录旁的 `.lock` 建成目录，然后并发记录一条百万位最高分与一次四档通关（另一进程的分数 501）。Windows 成品 DLL 在 350 轮中有 21 轮两个进程均返回成功、`LastWriteIssue` 为空且 `PendingWrite=false`，但落盘记录未保留两个字段各自的最大值。保留样本 `folder-long-1`、`folder-long-5` 的主文件最终仍为三档，备份已含四档和 501。重开使用有效主文件，五档重新锁定。其余 329 轮报告了写入失败及待写。门禁绑定 DLL 与 Mac ZIP 里的 DLL 在 Windows Mono 上分别复现 31/350、17/350。日志中有 `LastLockIssue`，但应用仍把写入视为成功，无法据此自动重试。有效锁文件仍能保护正常并发路径。源码在锁文件不可打开时走无锁替换，本分支须按记录实际回退判为缺陷。[并发复现工具][record-probe] · [Windows 结果][record-windows] · [故障主文件][record-example] · [同轮备份][record-backup] · [正式记录源码][record-source]

同一问题在 macOS 原生路径也有静态证据。独立从 ZIP 提取的 `libmonobdwgc-2.0.dylib` SHA-256 为 `005f7294cf7b20b8d9f059f3651756d9f6f9ca42acf5a3e05a2b964c5dcd33fa`。x86_64 与 arm64 两切片中，`FileShare.None` 由进程内表及互斥量执行，记录路径使用的原生打开无跨进程独占文件锁。托管层的静态锁同样只覆盖一个进程。两份游戏进程共用存档时因此缺乏已承诺的互斥能力，判为 D03 缺陷。此项为发布库的静态判定，macOS 原生运行复现未完成。[Intel 切片][native-intel] · [Apple 芯片切片][native-arm] · [两个成品包][mac-package]

**F20 · 实付价和所属购买回执一起改可通过读档校验（F10 延伸）。** 用冻结的一档种子 5000 的真实命令到第 10 关商店。先买散点 `OFFER_00148` 花 2，再买七豹 `OFFER_00147` 花 4，钱包记录为 39→37→33。完整存档重开显示散点实付 2。仅把第一笔散点的 `paidPrice` 和其 `Purchased.oldValue` 改为 0，把该效果的 `newValue` 与同笔 Buy 的 `goldAfter` 改为 39。保留第二笔的 37→33 和最终钱包 33。冻结源编译的隔离 Core、Windows ZIP Core 和 macOS ZIP Core 均接收，重新打开货架的实付读数为 0。相邻真实购买回执仍保留 2 金币断差。当前校验仅核单笔内部的等式，能挡住孤立改价和挪效果，未兑现 F10 要求的随同回执改动也应拒绝。正常购买和升级效果复验通过。[真实会话复现源码][shop-probe] · [三份程序集结果][shop-results] · [校验实现][shop-validation] · [旧测试登记 F-008][register]

**F21 · 旧双实例不触发检查缩成单实例样例（Z02）。** 在 `git diff ba9c7ba8 ad76e25c -- DicePrototype/Assets/Game/Tests tests` 对照 `V11GoldenTests.GoldenV11_ConditionalCardsAlsoHaveTwoUntriggeredCopies`。旧断言要求两个启用实例确实同时不触发。冻结后 C20、C29、C36、C37、C67、C68、C103 的分支改查各自 `<卡>:miss` 标签及预期无该卡触发，无第二个启用实例的校验。七个替换样例 N244、N052、N264、N267、N249、N253、N142 均只有一个启用实例。另扫 2,582 个冻结样例，C29 有单独覆盖 N056，C66 沿用旧双实例样例，其余六张卡缺少双实例自然同时不触发的样例。新规则要求改条件输入，第二个实例即使不满足条件仍错误触发的回归因此失去原测试的覆盖。T-015 登记了样例替换，未记载覆盖范围缩小。[逐段登记核对][test-map] · [旧测试差异][test-diff] · [实例扫描][golden-misses] · [冻结测试源码][v11-golden] · [T-015][register]

## 前六轮发现逐条复核

历史八个冻结点的作废原因和先后关系与 `TEST_CHANGES.md`、`DELIVERY.md` 一致。本轮核对了相邻六轮的 Git 变更，检查按新冻结重做。F07、F09、F11–F13、F15 的隔离行为复现使用 Windows 上的 Mono 6.13.0，分别加载门禁 PDB 绑定的冻结 Runtime 和从两份封包重新提取、校验过的 Runtime。记录回归和补测在三份程序集上分别各通过 232 项、23 项。F10 另使用冻结源编译的隔离 Core 与两包 Core。两包的托管复现共享 Windows 宿主。[八个作废点][delivery] · [门禁][gate] · [记录回归][record-regression] · [记录补测][record-extra] · [回执复现][shop-results]

| 前轮编号 | 结论 | 复核方法与原件 |
| --- | --- | --- |
| F01 | 通过 | 对照 F01 用户决定和 V1.1 方案 §0 第 5 条、G6、§4.5，静默丢弃旧进行中存档。核对 `45044168` 只勘误文档，`a145dca2` 的 2,582 条黄金输入和结果均相同，只改规则细则与方案两个绑定散列，来源记录附带更新派生散列。双窗旧档守护用例通过，正式单手记录仍为 4,321。[用户决定][f01] · [V1.1 原文][v11-plan] · [差异与用例核对][test-summary] |
| F02 | 通过 | 双窗 A01 用例通过，逐套打开 72 张原图。货架、详情与紧凑图标绑定明确。安装批次 36 个文件校验通过。[原图索引][visual] · [取证用例][capture-tests] |
| F03 | 通过 | 逐查 16 卡 18 项规则边界及三条连携的 10 项真实会话测试，双宿主原结果均通过。去重、成长顺序、存档往返都有断言。[边界用例][boundary] · [连携用例][chain] · [宿主][hosts] |
| F04 | 通过 | 双窗 U03 的新增 19 张卡都经真实命令长一次，再比四处的值。35 张总表另查对局、构筑图块、浮窗、结果各位置的格式。[成长事件用例][growth] · [双窗实际结果][binding] |
| F05 | 通过 | 双窗 U01 的货架、战利品用例通过。两档各六风格核看散点与颜色改名，指定升级和成品手册均只有一个散点行。[U01 源码][capture-tests] · [指定升级原图][study] · [成品手册][handbook] |
| F06 | 通过 | 对读 F-004、T-046 及双窗 U01，已结清状态取当前等级和倍率，未领取仍是预览。六风格领取和购买前后图核看通过。「已领取／已购买」与「当前」同屏给出足够上下文。[买后原图][bought] · [领取原图][claimed] · [T-046][register] |
| F07 | 通过 | 重跑旧三组记录测试，同样跨三份程序集。非法档或损坏回到一档。好备份可恢复，正式记录保留较大值，写入错误保留待写。对照 F-005 的格式约定。[记录回归][record-regression] · [冻结用例][record-tests] |
| F08 | 通过 | 双窗已购散点、颜色各 2 金币。隔离会话里散点 2、全红 2、O08 8、I08 4、O02 3，报价、实付与显示一致。买 O02 后已购 I08 保持 4，未购 I03 报价由 3 到 2。另见 F20 对损坏回执的结论。[实付原图][bought] · [独立会话结果][shop-results] |
| F09 | 通过 | 冻结与两包重跑原样例，另测解码失败、非 JSON 空白、非法 UTF-8、双 BOM、重复键、类型错和体积上限。读完好备份并保持其字节，废坏主文件靠下一次正式记录修复，练习和调试无写入。四种空白、单 BOM、顺序、嵌套、转义键、其他成员中的转义串、非 ASCII 成员均读出，写回保留对象中其余成员原字节，外层 BOM 和空白可规范化。受管字段使用冻结明订的规范格式。[原复现重跑][record-round4] · [扩展输入][record-regression] |
| F10 | 有缺陷 | 原回执复现关闭。单独改实付、多改一处回执价但保持原钱包、把效果挪到 Continue 或别笔 Buy 都被拒。正常购买、出售、读档及复制调试工作区通过。新增的整笔回执一致篡改被三份程序集接受，见 F20。[回执结果][shop-results] · [已购原图][bought] |
| F11 | 通过 | 三份程序集均重跑。主记录读写期间持续被占用时不替换，主文件坏且备份打开失败时也不写。解占后取更高值再写，读取重新可用时 `Recheck` 恢复读数且不写，配合菜单与新局实时读取的源码和冻结测试。[记录回归][record-regression] · [冻结用例][record-tests] |
| F12 | 通过 | 恰好 1 MiB 且无换行的完好文件可写回并重开，分数变长致超限时拒写、保留旧文件和待写状态。深层合法嵌套可读，300,000 位分数连续 20 条记录未触发 BigInteger 缓存解析，三份程序集 78–81 ms。[记录回归][record-regression] · [长分数补测][record-extra] |
| F13 | 通过 | 在打开后截断、删除或换低有效主记录，再送没有提高值的正式记录，可恢复缓存的较高值。坏或缺失的主文件不会成为备份。完好的当前记录、练习或调试均不额外写。同路径两个对象的正常合并另复验。F-009 所记外部程序改文件的剩余风险可在其外部干预、错误报告及待写边界内接受，并发无锁已实证降低，见 F19。[记录回归][record-regression] · [同路径补测][record-extra] |
| F14 | 通过 | 用旧测试差异逐段对 T-048，七文件八处目标来源迁移列全，开局钱包、章节、促销及首领目标比较仍保留。[审计地图][test-map] · [T-048][register] |
| F15 | 有缺陷 | F-010 两轮对抗检查见登记。用有效锁复跑每程序集 5×350 同进程双对象及独立补充 60 次，均无丢失。每程序集另跑 120 短分数、120 百万位分数的双进程，每轮交错独立读取，无写入失败、读回退或丢失。杀持锁进程后可用陈旧文件，持锁超时约 2,007 ms 一次，后续尝试 0 ms，解锁约 8 ms 写回，只读锁可用。ACL 拒绝写目录时报告失败并待写，恢复后重试通过。缺失或旧记录的读取均不产生文件。锁变为目录则发现 F19，macOS 缺跨进程锁也按缺陷处理。[正常并发][record-normal] · [异常锁原始结果][record-windows] · [F-010][register] |
| F16 | 通过 | T-002 列明第 1、2、3、6、11、15、24 关原钉值 160、320、500、5,500、54,000、300,000、32,000,000。退役七值后保留 24 关、步长 1.10–2.80、高压 1.5、普通奖励 5、高压额外 5 和八个高压关。五档形状与目标循环通过。[T-002][register] · [审计地图][test-map] |
| F17 | 未完成 | 原四边缺笔问题复验通过。 720p 两组实际截图及 720p、768p、900p 矩阵中的目标小格四边闭合。双窗 F17 与 F18 像素、几何保护用例通过。1080p 逐像素对比见原图复验。手册两标签页的分隔线有源码厚度依据，缺冻结像素原件。[720p 小点数格][f17-loot] · [指定升级前后][edge-compare] · [双窗用例与原图时间][capture-binding] · [手册分隔线实现][handbook-source] |
| F18 | 通过 | 七局的两张结果画面及 `tour.json` 不再有 `SettlementContinue`、`PersistentBadge`。双窗冻结结果页两进入路径的原图和四项测试均通过，其中正常进入用例还验证从结果页重播会显示上手印章，回到结果页后清除。[七局原件][replays] · [双窗固化用例][f17-f18] · [原图时间绑定][capture-binding] |

## §11 的 33 项独立结论

| 编号 | 结论 | 方法和冻结结果 |
| --- | --- | --- |
| V115-R01 | 通过 | 独立执行 `python -B tools/v115_config.py --check` 与 `--diff-rules`。生成配置、目录一致。逐行对照 §4、§5 和规则细则的 188 条非文案差异，包括 118 项卡字段、C43 的散点可升条件、颜色与牌型数值、原 48 个关卡目标字段迁移。[规则差异][config-diff] · [方案][plan] · [规则细则][rules-delta] |
| V115-R02 | 通过 | 执行 `python -B tools/v115_golden.py check`，配置、来源与黄金精确一致。核 2,311 条继承输入全部保留、271 条新增、28 条规则例、8 组货架与 13 组解锁。2,582 个计分 ID 在冻结规则宿主及 EditMode 按名全过。手算 N071，15×10×1.5=225，N095，17+3+3+2×25=73，⌊73×2.5⌋=182，N183，16×(4+1+4)×(1+1+2)=576，之后 C161 随两张别卡各成长 +0.25。[黄金集][golden] · [独立来源记录][provenance] · [宿主][hosts] |
| V115-R03 | 通过 | 核 53 张触发和不触发标签，必触发牌采用禁用实例检验不触发。37 卡有黄金边界，其余 16 卡用 18 个专门边界例补足。§4.7 的 13 条均有对应用例。规则宿主及 EditMode 全过。双实例旧覆盖的另项要求见 F21。[规则边界][boundary] · [黄金来源][provenance] · [宿主][hosts] |
| V115-R04 | 通过 | 核规则、会话现存用例，计分用成长前值，每个实例每手一次，模仿取原卡成长且不成长，GrowthHalf 只折已成长部分，持久值不变。N182 手算 ⌊20×2.5×(1+1+0.15)⌋=107。真实命令存档往返的值和状态散列一致。[黄金][golden] · [连携及往返][chain] · [宿主][hosts] |
| V115-R05 | 通过 | 会话脚本的 10 条结果与冻结 EditMode 对应。C60 永久面被改只 +0.3 一次，已到 6 无事件。C161 逐个其它成长实例计数，排除同名。C135 的道具按实际消耗或每次电荷触发，免费撤回无事件。加查跨存档往返和重复命令状态散列。[连携用例][chain] · [宿主][hosts] |
| V115-R06 | 通过 | 搜索 `Core/Rules` 与 `Core/Session` 并逐段核规则差异。只剩普通顺子，C29 按 5−张数、最低 2；C160 为卡自身的再计基础分；C158 为幂式。未发现小／大顺拆分、全局再计增分、线性回旋镖、固定四连可切换分支。[规则源码][core-rules] · [规则细则][rules-delta] |
| V115-D01 | 通过 | 复算 120 个普通目标、40 个高压、80 个首领比例组合，第 2 关高压为 360／420／450／480／630，所用首领比例组合结果均偶数。另将实际模拟的 136,231 条关卡目标按难度、普通／高压及首领倍数对照冻结配置，全同，五档均有第 24 关。[配置][config] · [复算][calibration] · [宿主][hosts] |
| V115-D02 | 通过 | 双窗难度用例核新玩家只选一档、记忆可选档、真正通关后解锁与重开。记录与会话用例查练习及调试不解锁。六局一档从 0→1，三档从预置 2→3。异常并发持久化的独立缺陷见 D03。[难度用例][difficulty-tests] · [记录用例][record-tests] · [回放][replays] |
| V115-D03 | 有缺陷 | 坏档、升级保留及上轮常规复现通过，F19 的锁目录和 macOS 原生缺互斥路径使跨进程更高通关值可丢失。[记录回归][record-regression] · [并发证据][record-windows] · [源码][record-source] |
| V115-D04 | 通过 | 按勘误口径，旧进行中存档静默清除，旧正式记录保留；双窗守护测试通过。会话难度存档往返与创建时固定的检测通过。[F01 用户决定][f01] · [用例结果][test-summary] · [冻结宿主][hosts] |
| V115-D05 | 通过 | 比六主题 18 张新局画面和双窗 PlayMode 布局、墨迹、按钮、射线测量。五档不重叠、无截字，词内不断行，锁定不可点，只有主行动键使用强调色。[矩阵][matrices] · [原图入口][panel] · [难度用例][difficulty-tests] |
| V115-D06 | 通过 | 双窗实际状态测试核同局预览、暂停、结果和菜单记录，真实通过一档提示二档解锁。三档成品预览、暂停为三档，结果写三档及解锁四档。[用例][difficulty-tests] · [三档实际记录][d3-tour] |
| V115-D07 | 通过 | 唯一目标表为 `difficulties`。复算 115 个相邻步长，最小 1.107142857、最大 2.8，同关随档不降。偶数、1.5 倍、步长和档序的反例均有冻结规则、会话结果。[配置][config] · [复算][calibration] · [宿主][hosts] |
| V115-U01 | 通过 | 双窗两组用例和实图核手册、散点升级、指定升级和战利品。散点可升且无重复行，颜色均为「牌型倍率」，领完显示当前值。回执校验另见 F20。[成品手册][handbook] · [指定升级][study] · [U01 双窗用例][score-tests] · [已购原图][bought] |
| V115-U02 | 通过 | 双窗 U02 真实提交、`ScoreExplanationTests` 166 例及原图。牌型一步含颜色，回音壁、步步高升各一行，逐步计算末值等于实得分。复验成品 22×5=110。[双窗用例][score-tests] · [计分原图][steps] · [门禁复算][binding] |
| V115-U03 | 通过 | 核全 35 张卡四视图用例及其中新增 19 张的真实成长前后。两个分辨率均通过，成长后对局、构筑、浮窗、结果读同一当前值。[真实成长用例][growth] · [双窗取证][binding] |
| V115-T01 | 通过 | 内存重生成与 `TEXT_CHANGES` 完全一致，227 个卡字段和 4 个首领字段，53 张改动或新卡另加受散点规则影响的 C43 核卡面与目录，短句最长 16 字。双窗 `CARD02` 核全 153 张卡。断行词表 249 词／1,295 项，术语扫 140 文件／3,660 字符串，违规 0。[文字登记][text-changes] · [术语原输出][glossary] · [门禁][binding] |
| V115-A01 | 通过 | 六主题各三张、共 18 张插画和 18 图标，逐项核来源 SHA、RGBA、安装和导入，默认签署 r03 同字节。打开 72 张实图确认三个规格入口与对局行。[来源和截图索引][visual] · [批次清单][art-manifest] |
| V115-S01 | 通过 | 读 W5 的原始 `verify`，300,000 手 0 差异，70 项新规则计数最小 28，覆盖缺口 0。另复算 W6 五档共 228,480 次预测提交，实得分零差异、零错误。对照冻结快速计分与 Core 规则文件，计分函数未变，之后的会话改动涉及实付存储与校验。[快速计分原记录][sim-verify] · [五档复算][calibration] · [W5 来源与口径][w5] |
| V115-B01 | 通过 | 从八份 W6 原始运行按种子重数。300 局各为 143／116／78／61／17 胜，1,500 局各 723／631／458／307／66 胜。各档均在指定区间，运行所用该档曲线、其余规则有效字段对应冻结配置。[校准记录][w6] · [复算][calibration] |
| V115-B02 | 通过 | 1,500 局中首领失败／总失败为 336/777、365/869、433/1,042、520/1,193、599/1,434，各低于 50%。[复算][calibration] |
| V115-B03 | 通过 | 一至四档第 8 关结束前失败 73、79、111、106／1,500。按关对照前六关上限和一至三档梯度，五档第 2–6 关高于四档。[配置][config] · [复算][calibration] |
| V115-B04 | 通过 | 最低单关通过率依次 90.72%、89.89%、81.21%、77.53%、64.08%，均出现在第 24 关。一至四档 ≥75%、五档 ≥60%。[复算][calibration] |
| V115-B05 | 通过 | 三档 458 胜，同点 247、葫芦 95、散点 50、对子 30、颜色 20、顺子 15、无主线 1。即同点 53.93%，其余 46.07%，三类非同点主线各超过 5%。[复算][calibration] |
| V115-B06 | 通过 | 三档终局等级 2,736/13,965=19.59%，仅购买及战利品 2,597/12,864=20.19%。与原报告圆整 19.6%／20.2% 一致，后者贴线已获 CP1 签署。[复算][calibration] · [CP1 决定][cp1] |
| V115-B07 | 通过 | 三档 458 份通关构筑中仅 C125 为 196/458、C58 为 195/458，均超过 40%。取舍由用户判断。[校准记录][w6] · [复算][calibration] |
| V115-B08 | 通过 | 核 17 组各 40 局，14/14 个同难度配对不少于旧规则；按旧目标直比的 11 个非对照组仅 4 组达到，对照组从 28 降至 18。102 个四关段中位数最大 4.1556，无一超过 8。取舍由用户判断。[送卡原报告][b08] · [复算][calibration] |
| V115-B09 | 通过 | 逐键配对 1,733 组，每组 500 手。低于旧规则 0.9 倍有 75 组，扣除指定类别余 14 组，低于 90／20 上限。[对照原件][combos] · [复算][calibration] |
| V115-B10 | 通过 | 重数三档种子 5000–5299，购买 ≤5% 且胜局持有 ≤1% 的正是报告 12 张，C102、C85、C05、C07、C68、C88、C112、C26、C136、C83、C155、C103，均无胜局持有。取舍由用户判断。[校准记录][w6] · [复算][calibration] |
| V115-B11 | 通过 | `same/L` 的 35 个后期八骰同点样本，汇总新旧比 0.992377，逐行最低 0.958705，均达 0.95。[对照原件][combos] · [复算][calibration] |
| V115-Z01 | 通过 | 三份 NUnit 和门禁、独立发现列表逐名逐次相等，8,305／570／570 项全过，零失败、跳过或无结论。开始／结束绑定各 7,688 文件，5 份程序集、374 个 PDB 源文件散列一致。四宿主 4,598／661／2,914／783 通过。门禁 11,247 项和六矩阵 990 张原图散列均核验。[门禁][gate] · [宿主][hosts] · [复算][binding] |
| V115-Z02 | 有缺陷 | 逐段对照 61 个旧文件、411 差异段，24 个新增文件（含元数据），零文件删除。T-002 的七值、T-026 的 ≥10 倍和重算成绩、T-036 的原货架范围、T-043 的版本授权与取证检查、T-045 的 184→187、T-046 的状态断言和 T-048 的八处都核实。T-015 缩减双实例不触发断言，见 F21。[逐段地图][test-map] · [全部 diff][test-diff] · [登记][register] |
| V115-Z03 | 通过 | 按索引核对新解压 Windows 包逐文件取证。七局选档对应首条轨迹，一档之后各 360 命令，三档 306，均第 24 关 `RunWon`、退出 0、错误 0。217 图片、七日志与七报告逐散列匹配，两 ZIP 的 313／315 个文件逐项校验及 CRC 通过。[成品回放][replays] · [Windows 包][win-package] · [复算][binding] |

## 剩余缺口

- macOS 原生启动、Gatekeeper 和 Metal 未完成。Mac 包内容与绑定可核，托管 DLL 在 Windows Mono 上的结果不代表 macOS 实机。F19 的 Mac 缺互斥有两架构静态证据，仍待真机复现并观察用户入口。[Mac 包][mac-package] · [Intel 静态核查][native-intel] · [Apple 芯片静态核查][native-arm]
- F17 的手册「颜色与红组」「进阶规则」分隔线尚无从本冻结的两标签页原图验得。源码两处与其它已见细线共用 `Hairline115`，双窗 U01 有颜色文字断言，成品手册原图停留在牌型页。保留为扩展实绘取证未完成，已复验的四边缺笔问题关闭。F-011 另记打开手册或指定升级后改窗口尺寸时细线在重开前保持旧宽，未有本轮同窗动态取证。[手册源码][handbook-source] · [成品原图][handbook] · [F-011][register]
- T02、A02、X01 归用户。CP1 签署包 11 个文件散列相符，含文字、难度与默认 r03。另五主题的观感和真人难度手感、发育空间、解锁流程留 CP2。B07、B08、B10 复核范围是报告与数据。B08 已注明旧目标和同目标基线差异。§3.8 单列的满堂彩＋三足鼎立早期试算 35／40，定稿三档未发现该组合的单列复测。B09／B11 旧逐行产物可配对，旧试算规格原字节未纳入本轮冻结证据。[CP1 决定][cp1] · [送卡原报告][b08] · [校准复算][calibration]
- 两份原生构建报告均成功、零构建错误，Windows 有 9 条、macOS 89 条构建警告。成品图角落的「Development Build」来自冻结开发构建配置，和 V1.1.4 同口径。Windows 成品回放、冻结窗口测试是本轮核读的实际运行证据。项目状态、审批、源码和原有取证文件均保持原样。[交付记录][delivery] · [门禁复算][binding] · [Windows 包][win-package] · [Mac 包][mac-package]

[inputs]: ../../../artifacts/cache/v115/review/inputs.json
[gate]: ../../../evidence/v115/unity/build-gate.json
[binding]: ../../../artifacts/cache/v115/review/r7-primary/binding.txt
[matrices]: ../../../evidence/v115/review/matrices.json
[panel]: ../../../artifacts/cache/v114/resolution/after/freeze-ad76e25c-v115-default-r1/1280x720/01-new-run.png
[d3-choice]: ../../../evidence/v115/replays/final/trace-02/default/03-new-run.png
[difficulty-tests]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V115DifficultyPlayModeTests.cs
[visual]: ../../../artifacts/cache/v115/review/r7-primary/views/visual-verification.json
[art-compact]: ../../../artifacts/cache/v115/review-captures/1280x720/a01-compact-sancai.png
[art-shop]: ../../../artifacts/cache/v115/review-captures/1920x1080/a01-shop-glass.png
[art-detail]: ../../../artifacts/cache/v115/review-captures/1280x720/a01-detail-C161-sancai.png
[art-manifest]: ../../../tools/art_v11/install_manifests/v115-install.json
[w8b]: ../../../docs/specs/v115/W8B_REPORT.md
[handbook]: ../../../evidence/v115/replays/final/trace-01/default/01-handbook.png
[study]: ../../../artifacts/cache/v114/resolution/after/freeze-ad76e25c-v115-default-r1/1280x720/11-study.png
[bought]: ../../../artifacts/cache/v115/review-captures/1280x720/f06-shelf-bought-default.png
[claimed]: ../../../artifacts/cache/v115/review-captures/1280x720/u01-loot-claimed-scatter.png
[capture-tests]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V115ReviewCapturePlayModeTests.cs
[shop-results]: ../../../artifacts/cache/v115/review/r7-testaudit/shop-extended.txt
[edge-compare]: ../../../artifacts/cache/v115/review/r7-primary/views/study-compare-0.png
[f17-loot]: ../../../artifacts/cache/v115/review-captures/1280x720/f17-loot.png
[settlement]: ../../../artifacts/cache/v114/resolution/after/freeze-ad76e25c-v115-default-r1/1280x720/08-settlement.png
[score720]: ../../../artifacts/cache/v114/resolution/after/freeze-ad76e25c-v115-default-r1/1280x720/06-score.png
[steps]: ../../../evidence/v115/replays/final/trace-02/default/12-score-steps.png
[capture-binding]: ../../../artifacts/cache/v115/review/r7-primary/capture-binding.txt
[replays]: ../../../evidence/v115/replays/final/index.json
[d1-end]: ../../../evidence/v115/replays/final/trace-01/default/30-final-RunWon.png
[d3-end]: ../../../evidence/v115/replays/final/trace-02/default/30-final-RunWon.png
[d3-tour]: ../../../evidence/v115/replays/final/trace-02/default/tour.json
[f18-ordinary]: ../../../artifacts/cache/v115/review-captures/1280x720/f18-run-won-default.png
[f18-early]: ../../../artifacts/cache/v115/review-captures/1280x720/f18-continue-during-receipt-default.png
[f17-f18]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V115ReviewRound6PlayModeTests.cs
[record-probe]: ../../../artifacts/cache/v115/review/r7-records/concurrency.py
[record-windows]: ../../../artifacts/cache/v115/review/r7-records/concurrency-windows-package/results.json
[record-example]: ../../../artifacts/cache/v115/review/r7-records/concurrency-windows-package/folder-long-1.json
[record-backup]: ../../../artifacts/cache/v115/review/r7-records/concurrency-windows-package/folder-long-1.json.backup
[record-source]: ../../../DicePrototype/Assets/Game/Runtime/FormalRecordStore.cs
[native-intel]: ../../../artifacts/cache/v115/review/r7-records/native-lock-x86_64.txt
[native-arm]: ../../../artifacts/cache/v115/review/r7-records/native-lock-arm64.txt
[mac-package]: ../../../evidence/v115/packages/DicePrototype-p1.1.5-macos-universal.zip.json
[win-package]: ../../../evidence/v115/packages/DicePrototype-p1.1.5-win-x64.zip.json
[shop-probe]: ../../../artifacts/cache/v115/review/r7-testaudit/ExtendedProbe.cs
[shop-validation]: ../../../DicePrototype/Assets/Game/Core/Session/GameSession.Validation.cs
[register]: ../../../docs/specs/v115/TEST_CHANGES.md
[test-map]: ../../../artifacts/cache/v115/review/r7-testaudit/audit-map.md
[test-diff]: ../../../artifacts/cache/v115/review/r7-testaudit/all-test.diff
[test-summary]: ../../../artifacts/cache/v115/review/r7-testaudit/audit-results.txt
[golden-misses]: ../../../artifacts/cache/v115/review/r7-testaudit/golden-misses.txt
[v11-golden]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Rules/V11GoldenTests.cs
[delivery]: ../../../docs/specs/v115/DELIVERY.md
[record-regression]: ../../../artifacts/cache/v115/review/r7-records/r6-records-regression/results.json
[record-extra]: ../../../artifacts/cache/v115/review/r7-records/r6-records-extra/results.json
[record-round4]: ../../../artifacts/cache/v115/review/r7-records/r6-records-round4.log
[record-normal]: ../../../artifacts/cache/v115/review/r7-records/r6-records-race-followup.log
[f01]: ../../../docs/specs/v115/F01_DECISION.md
[v11-plan]: ../../../docs/specs/v11/DEV_PLAN.md
[boundary]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Rules/V115BoundaryTests.cs
[chain]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Session/V115ChainEventSessionTests.cs
[hosts]: ../../../evidence/v115/hosts/freeze-ad76e25c/hosts.json
[growth]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V115GrowthEventsPlayModeTests.cs
[record-tests]: ../../../DicePrototype/Assets/Game/Tests/EditMode/Presentation/V115DifficultyRecordTests.cs
[config-diff]: ../../../artifacts/cache/v115/review/r7-primary/config-diff.txt
[plan]: ../../../docs/specs/v115/UPDATE_PLAN.md
[rules-delta]: ../../../docs/specs/v115/RULES_DELTA.md
[golden]: ../../../DicePrototype/Assets/Game/Data/GoldenScoresV115.json
[provenance]: ../../../evidence/v115/rules/golden-provenance.json
[core-rules]: ../../../DicePrototype/Assets/Game/Core/Rules
[config]: ../../../DicePrototype/Assets/Game/Data/P0Config.json
[calibration]: ../../../artifacts/cache/v115/review/r7-rules/calibration-audit.log
[score-tests]: ../../../DicePrototype/Assets/Game/Tests/PlayMode/V115ScorePlayModeTests.cs
[text-changes]: ../../../docs/specs/v115/TEXT_CHANGES.md
[glossary]: ../../../artifacts/cache/v115/review/r7-primary/glossary.json
[sim-verify]: ../../../artifacts/cache/v115/w5/verify_p115.json
[w5]: ../../../docs/specs/v115/W5_NOTES.md
[w6]: ../../../docs/specs/v115/W6_CALIBRATION.md
[cp1]: ../../../docs/specs/v115/CP1_DECISION.md
[b08]: ../../../evidence/v115/balance/B08_GRANTS.md
[combos]: ../../../evidence/v115/balance/combos_compare_p115.json
[handbook-source]: ../../../DicePrototype/Assets/Game/UI/GameApp.V05.cs
