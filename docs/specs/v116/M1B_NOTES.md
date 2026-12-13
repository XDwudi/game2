# V1.1.6 M1B 说明：自动合成、重复卡提醒的数据、会话一侧的钻石效果

任务书：[briefs/M1B_MERGE_SESSION.md](briefs/M1B_MERGE_SESSION.md)。规则依据：[RULES_DELTA.md](RULES_DELTA.md) §3、2.6-d、§8、12-c。改动过的既有断言列在 [TEST_CHANGES.md](TEST_CHANGES.md) §4 的 M1B-1 一节。本文目前只有 **M1B-1**；M1B-2 没有开始。

## 1 M1B-1 的提交

| 提交 | 内容 |
| --- | --- |
| `7a20ed2ef` | 合成的纯规则函数、会话里统一的“给卡”入口与自动合成、存档不变量、合成当店的回收价上限、重复卡提醒的数据；样例 `mergeResult` 12 条与 `sellPrice` 的 SP-16、SP-17（含 `mergedPartPrices`）接入对拍；规则与会话的新测试 |
| `27ed8bb91` | 两个补充用例（百变模仿在合成后的重新绑定、上限在合成时定下）；一处文档注释的位置 |
| 之后一个提交 | 本文与 TEST_CHANGES §4（只有文档） |

## 2 做法

- **纯规则（`ControllerRules`）**：`MergeCopies`（卡牌列里某张卡活着的一星副本，唯一卡恒为空）、`WouldMerge`、`Merge`（由三张卡按卡牌列顺序算出结果，不改动它们）、`ApplyMerge`（把结果写到留下的那张卡上）。结果是 `MergeResult`：留下谁、移除谁、留下的附魔及各自来自哪张卡、折现的附魔与金币、已成长值与追赶值各取自谁、卖价加成与基金之和、养成计数的最大值、其余状态来自谁。昙花一现把已过关数记在 `growth` 里，取最小；其余卡取最大；相同时取最靠左的。
- **统一入口（`GameSession.GrantController`）**：货架购买、领取首领奖励里的卡、滥竽充数三处都经它把卡放到卡牌列最右；在商店里顺带登记“本店取得”与实付价；正式对局随后调用合成检查，调试对局不检查（3-i）；最后调用 `SyncDiamondLoot`。会话代码里只剩这一处 `controllers.Add`。
- **合成（`GameSession.MergeCopies`）**：同名一星非唯一卡满 3 张时在同一条命令里合成：留下的卡原位、实例编号不变、星级 2；另外两张移出卡牌列；折现金币入账；不抽随机数。回执的效果记录依次是：
  - `ControllersMerged`：`sourceId` 是卡的编号，`detail` 是“留下:移除:移除”，`oldValue` 是留下那张在卡牌列里的位置（从 0 起），`newValue` 是合成后的卡牌数。
  - `MergeEnchantmentKept`（留在钻石卡上的每个附魔一条）：`sourceId` 是附魔，`detail` 是它来自的卡。
  - `MergeEnchantmentCashed`（每个被舍去的重复附魔一条）：`sourceId` 是附魔，`detail` 是它原来所在的卡，`newValue` 是折现的金币。
  - `MergeStateTaken` 六条，`sourceId` 依次是 `growth`、`growthCatchup`、`saleBonus`、`fund`、`cultivation`、`other`：`detail` 是取用的那张卡（三项合并的写留下的卡），`newValue` 是钻石卡上的值（`other` 为 0）。
- **3-f**：`ValidatePurchase` 里，会立刻合成的卡不查栏位与 10 张上限；金币、附魔合法性、唯一卡等其余检查不变。`PurchaseError` 走同一个函数，所以界面问到的结果一致。
- **存档不变量**：正式对局里同名的活着的一星非唯一卡不到 3 张（`SameNameCopiesRejected`）。“主线里一星卡至多 1 个附魔、钻石卡至多 3 个”是 M1A 加的，没有动。
- **合成当店的上限**：`ShopState.mergedSaleCaps` 记每张本店合成、仍持有的钻石卡的上限，值是合成前一刻三张各自回收价之和（各自含“本店取得不按全价”“不高于实付价”）。钻石卡沿用留下那张的 `acquiredControllerIds` 与 `paidControllerPrices` 记录，另外两张的记录删除。卖出时记录一并删除；离店后商店状态整体丢弃，上限随之消失。回收价统一由 `ControllerRules.ShopSalePrice` 算（一般价 → 实付价封顶 → 合成上限封顶），会话的 `SalePrice` 只负责查三项记录。存档校验：列表不为空引用、条目不重复、每条指向一张持有的非唯一钻石卡、数值不为负。新字段进状态散列（散列按字段反射计算）。
- **购买回执的校验**：`ValidatePaidPrices` 原来核对“剩余金币 = 原有 − 价格 + 折现奖励”，现在把合成折现的金币（`MergeEnchantmentCashed`）一并算进去。
- **重复卡提醒（§8）**：`DuplicateCardViews()`、`DuplicateCardViewsIn(view)`、`DuplicateCardViewOf(offerId)` 给出 `DuplicateCardView`：`ownedOneStar`、`ownsDiamond`、`wouldMerge`、`mergePreview`。每次都从当前状态现算，所以买、卖、领奖之后自然跟着变。`mergePreview`：留下的实例与位置、移除的两个实例（另一张持有的、货架或奖励上的这一张）、留下的附魔、折现明细与金币、取用的已成长值与追赶值及其来源、钻石读数（成长卡与昙花一现才有，`hasReading`）、合成后的卡牌数。预览与实际合成用同一个 `ControllerRules.Merge`。
- 钻石读数由新的 `ControllerRules.TryGrowthReading` 给出：非唯一成长卡是 `GrowthReading`（2.3-b），昙花一现是钻石参数下的“起始 − 已过关数 × 每关衰减”（2.3-c）。

## 3 黄金样例对拍

- `functions.mergeResult` 12 条（MG-01 至 MG-12）全部字段、`sellPrice` 的 SP-16 与 SP-17（含新比对的 `mergedPartPrices`）：**0 处不一致**，第一次运行即如此，没有需要裁定的歧义。`sellPrice` 其余 19 条在加上 `mergedPartPrices`（为空）之后仍然一致。
- `mergeResult` 的 `readings`（钻石读数、三张合计，各有不减半与减半两个数）也在比对之内：游戏一侧用 `TryGrowthReading` 分别读合成后的钻石卡与三张一星卡。
- 仍未对拍的：`sellPrice` 的 `extraGold`（2.6-e，M1B-2），`grantCount`、`mercenaryDice`、`giftOffer`、`freeUnlocksPerHand`（M1B-2），`endlessTargets`（M3）。
- 会话测试另把 SP-16、SP-17 两个场景经真实的购买、合成、卖出走了一遍，数值与向量相同。
- 独立性：没有打开 `tools/v116_golden.py`。有一次在仓库里按关键字（`mergeResult` 等）检索 `*.cs` 与 `*.py` 时，结果里带出了这个文件的 20 来行：一行函数分派表、一行输入字段名、一行编号前缀、一行标签清单，其余是 `mergeResult` 各向量的中文描述（与样例文件里的 `description` 相同）；没有计算逻辑。这发生在合成实现写完之后、第一次对拍之前；之后的检索都排除了 `tools/`。

## 4 规则细则没有逐字写到、由我取了读法的地方（请协调者过目）

| 编号 | 问题 | 采用的读法 | 影响 |
| --- | --- | --- | --- |
| M-01 | 2.6-d 的“合成前三张各自回收价之和”是合成那一刻定下，还是卖出时按当时的持有重新算 | 合成那一刻定下（“合成前”修饰的是回收价）；存一个数 | 只有合成之后、同一家店里回收大王的有无发生变化时两种读法才不同：先合成再买回收大王，上限仍是不带全价的和；带着回收大王合成后卖掉回收大王，上限仍是带全价的和（钻石自己的半价更低，实际取半价）。两种读法下买进再卖出都不赚。样例只有一个时点，两种读法都与它一致。由 `V116_TheCapIsWhatThePartsWereWorthWhenTheyMerged` 钉住，要改读法改这一个用例与 `MergeCopies` 里取上限的一行 |
| M-02 | 留下的那张卡本身是本店买的：钻石卡既有它的实付价记录（3-k），又有合成上限（2.6-d） | 两个上限都生效，取小的 | 三张都在同一家店里买（砍价后各 2 金币）：三张分开卖共 3，钻石卡只能卖 2（留下那张的实付价）。条文是“不高于”，没有保证等于三张之和 |
| M-03 | 第三张是飘忽不定时，获得它要抽的当前颜色还抽不抽 | 照“获得卡牌”的现行规则抽（效果随机流 1 次），然后合成取最靠左那张的颜色 | 3-g “合成不消耗随机数”指合成本身；获得卡的抽取是先发生的另一件事。别的卡买第三张时整条命令不抽随机数 |
| M-04 | 调试对局里 `wouldMerge` | 恒为假（调试对局不合成），`ownedOneStar` 照实数（可以大于 2） | 8-c 的“是否立刻合成” |
| M-05 | 已领完的奖励组里没被选的卡、已售出的货架卡 | `DuplicateCardViews` 列出所有未售出的卡（含已关闭奖励组里的，界面本来就不让选）；已售出的不列，但 `DuplicateCardViewOf` 仍可查到它的持有数 | 只影响界面取数的范围 |
| M-06 | `mergePreview` 的“钻石读数”对哪些卡给 | 非唯一成长卡与昙花一现；单位与这张卡的成长读数相同（百分之一或整数基础分） | 其余卡 `hasReading` 为假 |

## 5 运行结果（本机，2026-12-13）

| 验收项 | 命令 | 结果 |
| --- | --- | --- |
| M1B1-1 配置与生成器 | `python tools/v116_config.py --check` | 一致 |
| M1B1-1 规则宿主 | `RulesNUnitValidation.csproj`（提交 `27ed8bb91`） | 5,279 / 5,279（基线 5,262，+17） |
| M1B1-1 会话宿主 | `SessionValidation.csproj`（同上） | 709 / 709（基线 682，+27） |
| M1B1-1 表现宿主 | `PresentationValidation.csproj`（同上） | 2,914 / 2,914 |
| M1B1-1 Python | `python -m unittest tests.test_v116_golden tests.test_v116_config` | 15 项全过。本段没有改任何 Python 文件；全套没有跑（约 47 分钟，任务书要求不跑），已知的 5 处 `tests/test_v21_title_chars.py` 失败与本段无关 |
| M1B1-2 会话用例 | `Session/V116MergeSessionTests` | 27 项全过；逐项对应见 TEST_CHANGES §4 |
| M1B1-3 样例对拍 | 规则宿主里的 `GOLD113-FN-MG-01…12`、`GOLD113-FN-SP-16`、`-SP-17` | 0 处不一致 |
| M1B1-4 Unity EditMode | `Unity.exe -batchmode -projectPath DicePrototype -executeMethod DiceCraft.Editor.V072BatchTests.RunEditMode` | 提交 `27ed8bb91`：9,034 项，9,032 通过，2 失败；报告 `evidence/v115/unity/nunit-20261213-110923.xml`（未入库）。两处失败都是 `PlayerVerificationBindingTests.VERIFY_RecoveryRoleReportBindsActualConfigWithoutReplayInitialization`（比对未入库的构建身份文件，M1A_NOTES §5，与本段无关）；没有新增失败。此前在 `7a20ed2ef` 上跑过一次：9,032 项，9,030 通过，同样 2 处失败（`nunit-20261213-104927.xml`）。基线 8,990，+44（规则 17、会话 27） |

另做了一轮变异检查（临时改代码、跑会话宿主、再改回，没有提交）：不记合成上限 → 7 项失败；去掉 3-f 的豁免 → 2 项；追赶值改成跟着已成长值最大的那张取 → 2 项；去掉“至多两张”的校验 → 1 项。失败的都是 `V116MergeSessionTests` 里对应的用例。

## 6 留给后面的事

- **M1B-2**：
  - `sellPrice` 的 `extraGold`：`ControllerRules.ShopSalePrice` 只算卖价；3 金币要在 `GameSession.Sell` 里另记一笔。“不是在当前这家店里取得的卡”按 `acquiredControllerIds` 判断，本店合成的钻石卡沿用留下那张的记录（SP-17：留下的是旧卡，所以另给 3）。
  - 滥竽充数的钻石（送出多张）继续走 `GrantController`；它不送已持有的卡，所以仍不会触发合成，但入口是统一的。
  - `GameSession.Shop.cs` 的 `BargainDelta`、`GenerateShop` 里礼物组的 `giftPicks * sources` 等仍是“来源个数 × 一星参数”，M1A_NOTES §7 的清单没有变。
- **界面（W7）**：
  - 货架与奖励面板要读 `DuplicateCardViews`；合成的回执效果（`ControllersMerged` 等）还没有任何表现。
  - 界面有三处自己数栏位与张数（8-e 要求界面不自己数），在会合成的购买上会给出错的信息：`UI/GameApp.Shop14.cs` 的 `ShopAvailability14`（先于 `PurchaseError` 自己判断“卡牌已满 / 卡牌栏位已满”，栏位满或 10 张满时会把第三张标成买不了，与 3-f 不符）；同文件货架标题旁“先卖出一张再买”的提示；`UI/GameApp.V05.cs` 第 186–194 行的“买下后：卡牌栏位 x → y · 共 n 张”“已有 n 张同名卡牌；买下后共 n+1 张，每张各自生效”（没有算合成）。本包按任务书没有动界面；会话一侧接受这笔购买，`PurchaseError` 返回空。
  - 已售出的卡牌报价仍带着它当时的实例数据；合成后这个实例已不在卡牌列里（界面现在没有按它查卡牌列的地方）。
- **PlayMode**：没有跑。正式对局里买到第三张同名一星卡的 PlayMode 用例现在会合成；会话宿主与 EditMode 里没有这样的既有用例。
- **模拟器（W5）**：`tools/balance_sim` 的副本没有合成，按任务书没有动。
- 存档结构仍是 12；`ShopState.mergedSaleCaps` 是新增字段，p1.1.6 还没有发布过，没有兼容问题。
