# A2 交接包：八面骰画面

你是实施者。协调者是主会话里的 Claude，负责范围、验收与集成。请完整读完本文件再动手；事实以仓库文件为准，发现矛盾先停下列出。

前提：S1（商店）、S2（存量修正）、R1（规则代码）、A1（模型）都已合入 `codex/v1.1.7`。

**你不在主目录工作。** 你的工作区是独立副本 `E:/agent_workspace/gpt/wt-v117-d8`，分支 `codex/v1.1.7-d8`，里面的 `DicePrototype` 有自己的 Library，只有你写。副本的 `ProjectSettings.asset` 改了公司名和产品名（`DiceCraftDev` / `DiceCraft P0 d8`），这样编辑器偏好和存档目录与主目录分开；这处改动已经用 `skip-worktree` 藏起来，**不要提交它，也不要改回去**。偏好是空的，如果有用例因为这个失败，在报告里写明，不要改用例。

同时有另一个子代理在主目录做新局面板与特性（[N1](N1_NEWRUN_TRAIT.md)）。它先做平面骰面（N1-D，也就是下面第 6 条）并单独提交。你需要时用 `git fetch origin codex/v1.1.7` 合并进自己的分支；交付前必须合并一次最新的 `codex/v1.1.7` 再跑验收。你的分支由协调者合回主线，你不写主目录、不推送。

## 目标

八面骰在所有出现骰子的地方都正确、清楚、和六面骰同一套做工：对局桌面、锁定与提交、商店、我的骰子、骰子页、选面、战利品、替换、调试台、结果页。面上印数字（方案 D5）。**六面骰的画面逐像素不变。**

## 先读

- [DEV_PLAN.md](../DEV_PLAN.md) §2.5、[RULES_DELTA.md](../RULES_DELTA.md) 第 2 节、`docs/specs/v117/R1_NOTES.md` 的接口一节。
- `ArtSource/Art117/Dice/README.md` 与 `face_map_d8.json`；`docs/art/STYLE_GUIDE.md` 骰子部分。
- 代码：`Runtime/DiceTable*.cs`、`Runtime/Shaders/Dice114Body.shader`、`Runtime/Presentation/{Art07FaceTransition,Art07PrefabView}.cs`、`Editor/Art07AssetLibrary.cs`、`UI/GameApp.Art073Dice.cs`、`UI/GameApp.Art073DiceLibrary.cs`、`UI/Art073DieView.cs`、`UI/GameApp.Shop14.cs`（面的缩略图）、`UI/GameApp.ShopFacePick14.cs`、`UI/GameApp.Pickers114.cs`、`UI/GameApp.Art07Effects.cs`、`UI/GameApp.Art07PostEffects.cs`。

## 已知的六面写死点

- `DiceTable.Normals`（6 个轴向）、`FaceIndex` 把编号夹到 0–5、`Visual` 里各个长度 6 的数组、`DisplayInternal` 里 `f<6` 和 `pip>6` 抛异常、面网格缓存键 `(pip-1)*6+…+marks*36`、休息姿态 `h%6`、`SupportHeight114` 只算圆角立方体、`UpdateFaceVisibility`。
- 着色器 `_FaceFlags114[6]` 与按最大坐标轴判断面的 `Face()`，金面描边用方形边界。
- `FacingOf073` 循环 6 面；骰子页写着“相对的面：1 和 6、2 和 5、3 和 4”；查看骰子的提示写着“六个面”。

- [R1_NOTES.md](../R1_NOTES.md) 第 7 节“写死六面的地方”的四条清单（点数上限与对面、按六个面循环、“六面”的说法、“6 点”的说法）都归本包，除了 `FacePips117`、`HandNumbers117`、`FaceStrip14` 三处平面骰面（归 N1-D）。行号会有出入，按搜索词找。

先自己把清单补全，写进 `docs/specs/v117/A2_NOTES.md`，再动手。

## 做法要求

1. 骰子种类一律问规则层（`KindOf`、`KindOfFace`），界面不自己判断编号。
2. **数字要正着看。** 点没有上下，数字有。落定、休息、锁定、预览时，朝上那面的数字上方朝屏幕上方，允许现有的小角度偏转。面的“上方向”从 `face_map_d8.json` 导入成代码常量，写测试核对。
   - **面的位置和朝向由代码按上面那张表摆**，和现在六面骰的 `Normals` 一样；不要读主体 FBX 里的 `Face_E..` 标记。模型是按 Unity (x,y,z) = Blender (x,z,−y) 做的，这个换算不含左右手翻转，而 Unity 导入 FBX 时会翻一次，所以标记导入后很可能左右对调（E01 落到 E03 的位置）。这是协调者按约定推出来的，还没在 Unity 里实测。八面骰主体左右对称，白模本身不受影响。
   - 数字网格导入后的朝向先实测：用 2 和 3 各摆一面，确认不是镜像、不倒，再定一个固定的修正旋转，写进测试。不要用负缩放修镜像。
3. 掷骰动画沿用现有的两段滚动片段和时长；落定时平放在桌面上，不悬空、不陷进去。`SupportHeight` 要按圆角八面体算。
4. 六套风格都要有：瓷面、描边、阴影、高光、网点沿用各风格现有参数。金面、光滑、粗糙、玻璃、临时、加权小三角在三角形面上都要画得出、分得清。金面的描边沿三角形走。
5. 数字的颜色仍是红蓝。金面上的数字按现有金面点的做法加墨边。
6. **平面缩略图**（由 N1-D 做，本包直接用；合并之前先不管这几处）：八面骰的面画成带数字的小方块，和六面骰的面同样大小，八个排成 4×2。为了一眼分出种类，八面骰的方块切掉四个角（八边形）。1–6 点在八面骰上也印数字，不画点。
7. 骰子页写出种类（“八面骰”），相对的面写“1 和 8、2 和 7、3 和 6、4 和 5”。
8. 骰子复制可能把六面骰变成八面骰，反过来也有：提交后的演出要能换模型，不能报错，也不能闪回旧模型。
9. 破碎沿用现有碎片。看起来不对时在报告里说明，不要自己加新效果。
10. 八面骰的点击、拖动热区与六面骰一样大。
11. 性能：八面骰同屏 10 颗时，帧时间不高于六面骰的 1.15 倍。

## 验收

| 编号 | 条件 | 证据 |
| --- | --- | --- |
| A2-1 | 六面骰画面不变 | 同一场景、同一镜头，改动前后逐像素比对，六套风格 |
| A2-2 | 八个面都能掷出、都正着看，显示的数字等于规则给的点数 | PlayMode 测试，八个面、两段滚动片段、六套风格 |
| A2-3 | 两种骰子混放时各处都对 | 对局、商店、我的骰子、骰子页、选面、替换、战利品的截图，1080p 与 720p |
| A2-4 | 各种面的样子分得清 | 每套风格一张：普通红蓝、金、光滑、粗糙、玻璃、临时、加权 |
| A2-5 | EditMode、PlayMode、三个 .NET 宿主全部通过 | 总数、通过数 |

截图放 `evidence/v117/ui/a2/`。先只做**默认风格**，把截图交回来，协调者看过再铺其余五套。

## 边界与环境

- 可写：`UI/**`、`Runtime/**`（规则与会话除外）、`Editor/Art07AssetLibrary.cs`、相关着色器与预制体、`DicePrototype/Assets/Art/Art117/**`、测试、`docs/specs/v117/A2_NOTES.md`、`TEST_CHANGES.md`、`evidence/v117/ui/a2/**`。不改 `Core/**`；缺只读查询就停下来提。
- 模型 FBX 只从 `E:/agent_workspace/gpt/game2/artifacts/cache/v117/d8/` 搬进来，不手改。
- 八面骰组开局、特性和校准都会用到你的画面：八面骰组现在一开局就报错（`DiceTable` 抛异常），本包做完要能从新局面板选八面、打完一手、进商店。
- 其余环境与规矩同 [S2_FIXES.md](S2_FIXES.md) 的“环境与规矩”一节。
