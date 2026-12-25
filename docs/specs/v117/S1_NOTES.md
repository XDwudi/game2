# S1 实施记录：商店重排与改名

依据：[briefs/S1_SHOP_LAYOUT.md](briefs/S1_SHOP_LAYOUT.md)、[DEV_PLAN.md](DEV_PLAN.md) §3。测试改动见 [TEST_CHANGES.md](TEST_CHANGES.md) 的 S1 两节。截图在 `evidence/v117/ui/s1/`。

## 1. 分区与对象名

单位是 1920×1080 参考单位，720p 用同一套数字。

| 分区 | 根节点 | 矩形 x, y, w, h | 与交接包的差别 |
| --- | --- | --- | --- |
| 卡牌 | `ControllerShelf` | 16, 92, 1404, 423 | 无 |
| 牌型升级 | `ShopHands` | 16, 523, 404, 396 | 无 |
| 道具 | `ShopItems` | 428, 523, 616, 396 | 无 |
| 商店服务 | `ShopServices` | 1052, 523, 368, 396 | 无 |
| 买骰子 | `DiceCounter` | 1432, 92, 472, 254 | 无。沿用旧名，因为新手引导按这个名字找它 |
| 改骰面 | `FaceCounter` | 1432, 354, 472, **317** | 交接包写 296 |
| 我的骰子 | `OwnedStrip` | 1432, **679**, 472, **289** | 交接包写 658 / 306 |
| 下一关 | `LeaveShop` | 1432, **976**, 472, **96** | 交接包写 972 / 100 |

交接包说“我的骰子”和“下一关”不变，但表里的数字和代码里原来的位置差几个单位。这里以“不变”为准，保留原位置，多出来的 21 个单位给了改骰面。

- `ShopProducts` 没有了，拆成 `ShopHands`、`ShopItems`、`ShopServices`。
- 标题：`HandsTitle117`、`ItemsTitle117`、`ServicesTitle117`、`DiceCounterTitle`（沿用）、`FacesTitle117`。
- 标题旁的小字：`HandsNote117`、`ItemsNote117`、`ServicesNote117`、`DiceNote117`。
- 空位：`ClosedCardSlot117_<i>`、`ClosedItemSlot117_<i>`。空区文字：`HandsEmpty117`、`ItemsEmpty117`、`ServicesEmpty117`、`NoDiceOffers`、`NoUpgrades`。
- 服务的小标签：`ServiceTag117`。
- 翻页按钮：前缀 `Hands` / `Items` / `Services` / `Counter` / `Faces` 加 `Prev14`、`Page14`、`Next14`。道具每页 6 件，其余每页 2 件。正常商店不会翻页，只有调试工作区会。
- 交接包第 6 条列出的名字都没有变。

代码在 `UI/GameApp.Shop117.cs` 和 `UI/DashedFrame117.cs`。商品种类落在哪一区只由 `GameApp.ShopZoneOf117` 决定。

## 2. 怎么分清

| 区 | 形状 | 标题条 |
| --- | --- | --- |
| 牌型升级 | 横条，左边是牌型的骰子小图 | 风格原来的标题色 |
| 道具 | 方格，道具卡的纸面 | 墨色混 45 % 紫 |
| 商店服务 | 深色铭牌，金色边，左下一个小标签 | 墨色混 40 % 金 |
| 买骰子 | 两张并排的骰子卡，有全部的面 | 墨色混 45 % 青 |
| 改骰面 | 横条，左边是工具图 | 同上 |

瑞士风格的色板里没有紫和绿，所以道具与骰子两区的标题条在这套风格里都是灰，靠形状和标题字区分；商店服务是暗红。

## 3. 货架短句

小方格、铭牌和横条放不下配置里的整句。规矩是不显示半句，所以在 `GameApp.ShelfWords117` 里另写了一份更短的说法，只在货架上用；悬停和详情仍是配置里的完整规则。道具不超过 3 格时用高方格，直接写配置原文。

这些短句是本包暂拟的，**请协调者或 S2 过一遍文字**。`V117ShopZoneTests` 核对其中的数字与配置一致；S2 改配置文字时不会自动改到这里。

牌型升级横条的“Lv.0 ×6 → ×9.5”只有数字和符号，比汉字矮，所以 720p 下字号按 18 像素算（汉字是 16），否则墨迹只有 12 像素，过不了 RES02 的 13 像素。全红、全蓝那行放不下一行时只在“ · ”处换行，不拆“牌型倍率”。

## 4. 八面骰

- 骰子卡、选面页、悬停、奖励骰的面都按 `faces.Length` 排。6 个面以内与原来一样；8 个面是 4×2（`FacesPerRow117`、`FaceRows117`）。
- 货架卡与悬停里的平面点数只在 `FacePips117` 一处画。它现在只会画 1–6 点，7、8 点会画错，由 A2 改。
- 还按六个面写的地方，A2 要处理：`HandNumbers117` 只认 1–6 点；`ColourWords14`、`CountWords14` 和骰子表的数组按 6 个下标取。
- `Art073DiceLibrary.cs` 的面条固定从 x 876 起、每格 64、间隔 32，八个面会排得很长，本包没有改（不在商店里）。

## 5. 字体

“扩充卡牌栏”等新名字不缺字。两个新字缺：

- “摆”：琉璃、三彩、漫画、装饰四套风格的标题字体里没有。
- “赛”：同上四套，另外 `DiceChineseBold` 里也没有，由动态后备字体补上。

正文字体 `DiceChinese` 的固定字表里也没有“充、摆、赛”，以及货架短句里的“它、己、掉、难”，这些照常由动态后备字体补上。

画面上都能显示。标题里补上的字比旁边的字细，琉璃风格“加赛一手”的“赛”看得出来。`tests/test_v21_title_chars.py` 会因此失败，要重新生成字体子集才能过。字体文件不在本包范围内，没有动。

## 6. 没有改到的旧名

`asset_map.json`、`docs/GAME_CONTENT_REFERENCE.md`、`docs/GAME_OVERVIEW.md` 里还是五个旧名，都不在可写路径里。

O03（加入骰子）核对过：`GameSession.Shop.cs` 选服务时排除了它，服务货架不会出现。`ServiceTag117` 里仍按“立即生效”留了一条。

## 7. 看图时发现的旧问题（没有改）

商店底部“我的构筑”右边的道具格，六套风格都有一道十字形的糊影盖在图标后面。12-20 的 V1.1.6 截图（`artifacts/cache/v111/w9a/1920x1080/art-shop-*.png`）里就有，不是这次造成的。画它的是 `GameApp.Shop14.cs` 里的 `ShopItem_` 按钮，60 单位见方。原因没有查证，可能是九宫格的边框对这么小的格子太宽。

## 8. 怎么跑 Unity

先关掉这个工程的编辑器。每次运行前后都要还原字体资产：

```text
git checkout -- DicePrototype/Assets/Game/Fonts/DiceChineseFallback.asset
```

- 只编译：`Unity.exe -batchmode -projectPath E:\agent_workspace\gpt\game2\DicePrototype -executeMethod DiceCraft.Editor.V072BatchTests.Discover -logFile <日志>`
- EditMode 全量：方法换成 `DiceCraft.Editor.V072BatchTests.RunEditMode`。
- PlayMode：`powershell -File tools/unity_windowed_tests.ps1 -GameView 1920x1080 -Filter "PLAY_V117_S1" -Log <日志>`，720p 换成 `1280x720`。日志里 `V072_TESTS_FINISHED` 是总数，`V072_CASE` 是失败的用例。
- `PLAY_V117_S1` 六个用例把截图和测量结果写到 `artifacts/cache/v117/s1/<宽x高>/`（不进 Git）。`zones.txt` 列布局问题，`words.txt` 列每件商品货架文字的问题（包括在词中间换行），再列每句的换行和宽度，两份第一行都应是 `PROBLEMS 0`。

跑完会改写别的包的已跟踪文件，提交前还原：`evidence/v116/unity/`、`evidence/v116/postcp1/ui/w7b/`、`evidence/v116/ui/`、`evidence/v05/rules/nunit-managed-report.json`。三个 .NET 宿主要从仓库根目录跑，从 `Assets/Game` 跑会找不到配置。
