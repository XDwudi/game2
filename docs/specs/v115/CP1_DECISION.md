# V1.1.5 检查点 CP1 决定

2026-12-07。协调者问“CP1 的草稿与贴线的 B06 是否照现在的样子通过”，用户答复“Pass all”。审阅包是提交 `0b6f9da1` 上的 [CP1_REVIEW.md](CP1_REVIEW.md)。

## 签署的内容

1. **三张新卡的名称、卡面与插画**（V115-T02、V115-A02）：
   - 名称：C159 步步高升、C160 回音壁、C161 水涨船高。
   - 卡面与首句按 [CARD_TEXT.md](CARD_TEXT.md)。
   - 插画采用默认风格样张各自的 r03（`cp1/C159-r03.png`、`C160-r03.png`、`C161-r03.png`），作为推广到另外五套风格的主体参考。
2. **50 张改动卡与 3 张新卡的文字表**：[CARD_TEXT.md](CARD_TEXT.md)，与 p1.1.4 的对照见 [TEXT_CHANGES.md](TEXT_CHANGES.md)。包括审阅包 §2 列出的三处写法：
   - 成长卡写“条件；每次 +N”；
   - 简单顺子的叠加写在细则；
   - 空城计角标“加成 +4 ×1.5”。
3. **五档难度**：
   - 名称一档至五档。
   - 说明按审阅包 §3 的表。
   - 新局面板的样式按审阅包里的两张截图。
   - 已知的词中断行（审阅包 §3）随断行词表重新生成一起修，不改文字。
4. **四条规则读法照现在的做法**：
   - R1：多张简单顺子叠加，最少 2 个；
   - Q5：“恰好”；
   - Q7：升级后所有人从一档开始；
   - O-01：转成乘法的四张卡不限同名。
5. **V115-B06 贴线接受**：三档下颜色占升级次数，按终局等级算 19.6%，只数购买与战利品事件 20.2%（限 20%）。颜色数值不改。
   - B07、B08、B10 是“复核者报告、用户判断”的项，报告在 [W6_CALIBRATION](W6_CALIBRATION.md)。它们没有在这次的问题里单独列出，按用户的“全部通过”记为没有异议；用户另有意见时再改。

## 签署时的文件（SHA-256）

| 文件 | SHA-256 |
| --- | --- |
| `docs/specs/v115/CP1_REVIEW.md` | `03ec25c0b83eed9019438f70f048fa37057157a5c7b439719ec3ad14b0e2fb3c` |
| `docs/specs/v115/CARD_TEXT.md` | `500a2fdee0bf359af76f80731ef809bad4b002fab0f7e49ffa61ce681b3d1049` |
| `docs/specs/v115/TEXT_CHANGES.md` | `876b457784446ba45080f044cb685bd93c80656179a7cdf55782c9a5dc83c13b` |
| `docs/specs/v115/cp1/C159-r03.png` | `be6ffe91bf4fd19fdea1490db29ee756bc730d0dc9270ac78f53a251ceddce02` |
| `docs/specs/v115/cp1/C160-r03.png` | `796e955667f6064676f197fdbb9a96c6a7fcd5643c86394d79c9fda4df140fb7` |
| `docs/specs/v115/cp1/C161-r03.png` | `70f16fcdada2d9460e37ffb634c69cc6e83a742881da1e354bfee087b506b243` |
| `docs/specs/v115/cp1/newcards-contact.png` | `7e2793ef81bf9b9268be972a6673542f690a39a59914f33691a2e39d3cda41c0` |
| `docs/specs/v115/cp1/newrun-1920x1080.png` | `0540b16c3415bff81bcf5aebcc4e1c77ea4cfed58096d4e36813e2f13cb250b0` |
| `docs/specs/v115/cp1/newrun-1280x720.png` | `7dc98391fbcec3a80c93d442edbd109baa5b16718bea87b997f79962f76881d1` |
| `docs/specs/v115/W4_OPEN_READINGS.md` | `4b009bdfdd1fb89b946fcb57e872a37e27da79fc9f94265ff8682c7494e592a7` |
| `docs/specs/v115/W6_CALIBRATION.md` | `09c03afc205014a3d981350cfad14bd224c0e16797204ad98dd1c4cf53ab528b` |

## 由此开始的工作

- 三张新卡推广到另外五套风格，六套图标（W8B，Codex，任务书 `briefs/W8B_THEME_ART.md`）。
- 默认风格的生产源：签署的三次运行已逐字节复制到 `ArtSource/Art11/default/illustrations/<ID>/r03/`，记录不改（其中路径指向生成时的 `ArtSource/AIConcepts/v115-newcards/`）。
- 标题字表与断行词表按定稿文字重新生成（断行词表加入难度说明），重烘字体。
- 冻结、构建、回放、独立复核与预发行（W9）。CP2 由用户在候选版发布后试玩。
