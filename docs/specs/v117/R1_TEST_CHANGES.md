# V1.1.7 规则包 R1：测试改动表

规矩沿用前几版：不删失败的测试，不放宽阈值；改一条既有断言必须指到规则条目，改前改后都写在这里。规则依据是 [RULES_DELTA.md](RULES_DELTA.md)。编号从 T-101 开始。

## 1 动规则之前：V1.1.5 复核修正带来的夹具改动

基线（2026-12-24，提交 `f6cfbedd1`，没有任何规则改动）：规则宿主 5,455/5,455；会话宿主 717/775，失败 58；表现宿主 3,022/3,025，失败 3。

61 条失败是同一个原因：`ValidateGoldChain`（正式对局里，每条命令回执的金币要和前后回执、钱包接得上）是 V1.1.5 时写的，只跑过当时的夹具。V1.1.6 新加的夹具把调试工作区改回正式对局时直接写 `x.gold = 200`，最后一条回执没有跟着改，于是读档被拒。61 条都停在夹具自己造状态的那一步，没有一条是游戏命令走出来的。无尽、合成、钻石升级的金币都在命令回执里（`MergeEnchantmentCashed`、`LootGold`、`RecycleBonus`），和这条检查没有冲突。

| 编号 | 夹具 | 改前 | 改后 | 依据 |
| --- | --- | --- | --- | --- |
| T-101 | `SessionTestSupport` | — | 新增 `LastReceiptLeavesTheGold` 与 `EditNormal`：夹具改了金币时，最后一条回执的 `goldAfter` 一起改成钱包里的数 | V1.1.5 复核第 7 轮 F20（同 T-049 的做法） |
| T-101 | `V116DiamondSessionTests`、`V116MergeSessionTests`、`V116EndlessMainLineTests`、`V116EndlessSessionTests`、`V116StartingSetSessionTests` 的 `Normal`、`NormalShop`、`Then`，和一处直接 `Edit(Shop(), …)` | 只写 `x.gold` | 走上面两个入口 | 同上 |
| T-101 | `V116EndlessSessionTests` 的 E04、E05 两条、`…E05_AMergeInEndless…` | 先领战利品，再把金币写成 500 / 999 | 先给金币再领战利品，领取的回执自己就对得上；断言没有改 | 同上 |
| T-101 | 表现宿主 `V116ShopLootViewTests.Edit` | 只写 `x.gold` | 金币变了就改最后一条回执 | 同上 |

没有改任何断言的期望值。改后：会话宿主 775/775，表现宿主 3,025/3,025。

PlayMode 夹具不在本包可写范围，也没有运行：`V116ShopLootPlayModeTests` 的 `W7bEdit116` 用同样的写法给正式对局 50 或 200 金币，预计会遇到同一条拒绝，集成时要照 T-101 补。
