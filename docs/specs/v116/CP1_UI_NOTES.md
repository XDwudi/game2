# V1.1.6 默认界面确认后的修订

依据 [CP1 审阅清单](CP1_REVIEW.md) 和用户 2026-12-19 “CP1全部按建议，继续完成V1.1.6的开发、测试和发布。” 对比起点为 `c74948d1d`。由 cp1_ui 负责数字与卡面代码、相关测试和本页。主协调者独占 Unity 编辑器，统一集成与执行。验收依据为 [方案 §10](DEV_PLAN.md) 及已确认的 K1–K12，用户在 CP2 判断整版体验。

## 范围与准备

- 沿用 Unity 6000.6.7f1、uGUI 2.6.0、TextMesh Pro 和现有 UI 组件。读取本项目安装包的多分辨率设计、Canvas Scaler、基本布局、Rect Transform 和 TextMesh Pro 文档。未改场景、字体、玩法、存档结构、卡牌数值或主题资源加载。
- K1、K2 走已有的 `PlayerNumberFormat`。分数和目标从 100 万开始用单位，满 1 亿后仍沿用亿、万亿、亿亿的写法。金币逐位，两个骰子购买预览也保留扣款后的全部数字。明确要求精确值的明细仍可用 `Unlimited`。
- K3、K4 保留四角菱形、星标和原“唯一”签。商店、大卡、紧凑卡在卡名右侧加“钻石”签。两签共用按实际字形定尺寸的代码，前景与底色对调。单附魔钻石大卡的徽记移到插画左侧，给卡名让位。最小的构筑、结算图块沿用图形标记，不在狭小的图块上叠字。瑞士与装饰艺术主题加强边框对比，瑞士主题把已有一星和只有钻石的相同灰底分开。
- K6 只改小窗口货架。角标贴在图案上沿，优先占用左侧留白，插画仍得到无角标时的全部高度。1080p 与战利品沿用原来的角标行。K5、K7–K12 的已确认布局和文案保持不变。

## 用例变更

| 编号 | 文件与覆盖 | 期望依据 |
|---|---|---|
| CP1-UI-01 | `V116NumberFormatTests` 改写旧门槛、负号和窄栏断言。首条用例名称中的 OneYi 改为 OneMillion。保留显式旧门槛对照，补 999,999、100 万、9,999 万进位、精确千分位与大额金币。 | K1、K2。原 86,000,000 改为 8,600 万，99,999,999 改为约 1 亿。 |
| CP1-UI-02 | `V116NewRunViewTests` 的第一档终关目标改为 8,600 万。其余四档不变。`V116NumbersDebugPlayModeTests` 仍渲染新旧门槛对照，新增两列值的断言。 | K1。 |
| CP1-UI-03 | `V116NewRunPlayModeTests` 在每套风格按顺序切换六个骰组，检查记录、锁定与回退。`V116NumbersDebugPlayModeTests` 切换风格后重新打开得分明细和逐步明细。 | S02、E08。刷新主画面无法证明已打开的弹窗重新排版。 |
| CP1-UI-04 | `V116CardFacePlayModeTests` 新增钻石签的可见、位置、非交互、无覆盖与层级断言。153 张钻石 × 三种尺寸沿用字形检查并增加全部标记检查。六主题样例覆盖五附魔与最长卡名。五附魔对局、悬停、详情逐主题核对。 | K3、K4、U01。 |
| CP1-UI-05 | 保留三张定值例，另加 `PLAY_W7C_4_EveryGrowthDiamondReadsTheSameInFourPlaces`。七手各五张钻石，35 张成长和倒计时卡每张都必须触发，核对卡面、悬停、详情、逐步明细。囤积居奇按一件道具，见好就收按实际剩余投掷次数换算。 | U03。 |
| CP1-UI-06 | W7a、b、c、d 画面改存 `evidence/v116/postcp1/ui/`，原 CP1 审阅截图保留。增加小卡两种尺寸、720p 货架六主题截图。 | 隔离修改前后证据。 |
| CP1-UI-07 | `V116ShopLootPlayModeTests` 让战利品四种重复状态也逐主题测边框差异。新增 `PLAY_W7B_1_ClaimAndSaleUpdateTheSameOfferWithoutShrinkingItsArtAt720p`，从战利品领取第二张，核对货架同名商品变成第三张，再连续卖两次。逐主题比较同一商品在三个状态下的插画尺寸和角标位置。 | K6、U04。正常同一批次不出重复定义，战利品与货架可以有同名卡。 |
| CP1-UI-08 | `PLAY_W7B_4_TheMergeEndsTheSameAtEverySpeed` 扩到六套风格 × 标准、快速、减少动态、即时、跳过。标准速度逐主题核对购买前悬停、演出和回执，所有状态与屏幕摘要须相同。 | U02。 |

## 验证记录

- `dotnet run --project DicePrototype/Assets/Game/Runtime/Presentation/Validation~/PresentationValidation.csproj -c Release -- artifacts/cache/v116/postcp1/ui/presentation-host01.json` 通过 3,008/3,008。该宿主覆盖纯表现逻辑，Unity 卡面和交互另验。
- 720p 首轮因 W8a 的测试代码编译错误中断，无通过结论。修复后 `evidence/v116/unity/nunit-20261219-171742.xml` 通过 14/14，含 35 张卡四处读数、459 个钻石卡面、五档终关目标与无尽大数。六套风格的大卡边框带内，一星和钻石的像素差异占比 31.8%–62.3%。查看新局、数字对照、紧凑卡、六主题卡面、货架和对局截图，确认 720p 终关显示“8,600 万”，数字读数和钻石签可见。第三张卡的“购买即合成钻石”贴纸虽未遮挡主体，文字偏窄，随后将高度充足时的可用宽度放到纸面 92%，同时增加 CP1-UI-07、08 的覆盖。前述 14 项不代表这些后续改动通过。
- Unity EditMode 分项 `evidence/v116/unity/nunit-20261219-172038.xml` 通过 29/29，含 `V116NumberFormatTests` 全部 11 项和 `V116NewRunViewTests` 全部 4 项。
