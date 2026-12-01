# W10 文字缩放测试变更

适用需求为 D7、V114-S01 和 V114-S02。统一理由为「需求撤销：文字缩放取消（用户 2026-12-01，D7）」。以下位置以 cd0dd745 的文件和行号为准。字号循环只保留标准字号，保留各场景、样式、输入、存档、分辨率与几何断言。截图与验证记录的 fontScale 保持 1，fontPercent 保持 100。

## 单独调整的断言

| 用例 | 原断言 | V1.1.4 断言 |
| --- | --- | --- |
| V16 设置页、Art07 设置关闭 | 点击文字缩放、循环三档，再验证其他选项和模态行为 | 确认旧按钮不存在，仍实测设置项、快捷键与关窗行为 |
| Art07 冷启动、恢复和载入界面 | 旧偏好恢复 150% | 预置旧键后启动，断言键已清除，继续验证载入、遮罩和存档行为 |
| Art07 得分明细滚动（Font125、Font150 两个入口） | 同一测试体分别按两个放大档重复全套来源和滚轮验证 | 退役这两个重复入口，Font100 逐项运行原测试体。历史得分与只读检查保留 |
| V21 自动断行矩阵 | 全字号混合计数超过 7,000 并逐项验证 | 标准字号至少 5,454 项，保留逐行约束、词表例外和逐主题内容覆盖。基线 artifacts/cache/v11/w21/wrap/layouts.tsv 六种风格各 909 行属于标准字号 |
| V13 卡面图库 | 两种风格 × 两档字号 × 全部图库页 | 两种风格 × 全部图库页，仍检查每页文字、对比度和几何 |
| W20Xb 紧凑卡模板 | 两种不同尺寸，其中小尺寸跑两个字号，共三个样本 | 保留两个实际尺寸与池复用检查，逐风格核对完整画面 |

| V21 选面断行与截图 | 32 个状态 × 2 档字号 | 31 个可达状态与一个非法目标全部在标准字号下检查，共 32 张 |
| V25 首领徽章的四个实机画面 | 六风格 ×（七类对局徽章 + 胜利 + 商店 + 结算）× 两档字号，共 120 次 | 六风格 × 同一组 10 次，共 60 次；核对徽章实际贴图、尺寸、文字、替代图禁用与缺图日志 |

## 逐文件位置

编号指向变更前的行。设置/读取字号的测试准备语句、依赖该字号的字形断言和按字号重复的循环分别列出。对应的新断言见上表，其他逐项采用原式代入标准字号。

| 文件 | 测试设置、矩阵及记录行 | 断言行 |
| --- | --- | --- |
| Art07ScreenRecorder | 16、29、94、99、114、126、139、140、303、398 | — |
| PlayerVerification.V06 | 274、289、295、296、305、309 | 290、297 |
| V21WrapMatrix | 65、86 | — |
| V21WrapTests | 88、115、117、139、267 | 291 |
| Art071ComboEdgesPlayModeTests | 26、42、75 | — |
| Art071MenuTablePlayModeTests | 52、127、169、185、188、195、199、200 | 53 |
| Art071StylePlayModeTests | 18、20、89 | 32、173 |
| Art071TemporaryDicePlayModeTests | 65、85、253 | 273 |
| Art073PlayModeTests | 189、191、231 | — |
| Art07BreakdownLayoutPlayModeTests | 32、33、61、64、78、110、187 | — |
| Art07CardReadabilityPlayModeTests | 213、254、261 | 255、278 |
| Art07DiceAffordanceModalPlayModeTests | 18、33、39 | — |
| Art07DiceAffordancePlayModeTests | 20、133 | — |
| Art07DiceInteractionPlayModeTests | 36、75 | — |
| Art07DiceLabelsPlayModeTests | 20、39、57、78 | — |
| Art07DiceSaveRetryPlayModeTests | 26 | — |
| Art07ExtraCapturePlayModeTests | 76、79、146 | 77、80 |
| Art07GuideLayoutPlayModeTests | 23、24、39、41、72、74、76、95、97 | 147 |
| Art07LoadingUiPlayModeTests | 56 | 75 |
| Art07PostEffectsPlayModeTests | 147、151、157、160 | — |
| Art07PostReworkPlayModeTests | 89 | 104、108 |
| Art07QualifiedLayoutPlayModeTests | 63、67、117 | — |
| Art07RemoteScrollPlayModeTests | 30、52 | — |
| Art07ResourceDiagnosticPlayModeTests | 220 | — |
| Art07ResultRowsPlayModeTests | 23、25、75 | — |
| Art07ScoreDrawerPlayModeTests | 21、53、93 | — |
| Art07ScoreLabelsPlayModeTests | 21、110、112、127、136、161、202 | — |
| Art07SettlementBackdropPlayModeTests | 18、31、33、69、86、104 | 90 |
| Art07SettlementLegacyPlayModeTests | 22、47、91、97、100、129、131 | — |
| Art07ShopInterestPlayModeTests | 32 | 26 |
| Art07StageMotionPlayModeTests | — | 66 |
| Art07StatusRecoveryPlayModeTests | 21、23、42、48、54、60、103、105 | — |
| Art07ToastPlayModeTests | 28、62、84 | 50、106、112 |
| Art07UpgradeVisualPlayModeTests | 19、22、24、74、83、84、108、113、117、119、151 | 25、120 |
| Art07WalletPlayModeTests | 29 | — |
| GameplayPlayModeTests | 59 | — |
| V10PlayModeTests | 205、206、207、209、210、236 | — |
| V112BossPlayModeTests | 199、240、242、250、252、265、267、271、294、296、316、360、362、378、413、417、419、448、492、495、520、543、545、564、607、609、629、650、677、679、705、707 | — |
| V11PlayScreenAxPlayModeTests | 556、592、594、618、757、759、780 | 711 |
| V11PlayScreenPlayModeTests | 98、100、101、116、118、150 | — |
| V11PlayScreenW11bPlayModeTests | 24、340、342、372、376、421、443、445、482 | 404 |
| V11PlayScreenW11cPlayModeTests | 71、73、112 | — |
| V13CardTemplatePlayModeTests | 174、192、194、205、210、282、330、354、356、412、417 | 216 |
| V14ShopPlayModeTests | 33、53、55、76、81、161、230、246、248、253、263、279、384、385、395、396、412、413、450、483、502、504、512、517 | 62、194 |
| V15LootCoveragePlayModeTests | 272、273、274、275、276、278、288、534、608 | 539 |
| V15LootPlayModeTests | 53、60、114 | — |
| V15ResultsAndEntryPlayModeTests | 88、90、136、210、213 | — |
| V15SettlementPlayModeTests | 42、56、226、235、318、326、330、394 | 57、112、334 |
| V16AccessibilityMetricsPlayModeTests | 32、36、38、60、67 | — |
| V16DisplayAndThemeInputPlayModeTests | 79、83、86、105 | — |
| V16GuideAndModalPlayModeTests | 15、23、25、45 | 37 |
| V16MenuSettingsPlayModeTests | 14、16、17、40、47、48、61、63、85、102 | 23、35 |
| V16StagesPlayModeTests | 21、34、36、47、96、98、112、114、149 | — |
| V16bPopupMatrixPlayModeTests | 32、37 | — |
| V17MenuTrayPlayModeTests | 104、106、204 | — |
| V17SubmitIconPlayModeTests | 69、78、80、103 | — |
| V18ChapterRolloutPlayModeTests | 108、110、147、186、188、204 | — |
| V18ChapterTablesPlayModeTests | 60、62 | — |
| V21CardWrapPlayModeTests | 24、44、46、130、167、169、210 | 71 |
| V21TitleFontPlayModeTests | 60、150 | — |
| V24AppendixPlayModeTests | 35、40、68 | 70 |
| V24ContentTextPlayModeTests | 180、182 | — |
| V24ScreenWalkPlayModeTests | 41、277 | 265 |
| W20XPointerIsolationPlayModeTests | 216 | — |
| W20XbReviewCapturePlayModeTests | 34、67、579、587、604、610、611、612、615、623 | 106、696 |
| W20Z2TemplateAndFramePlayModeTests | 22、30、66、72、83、87、103、143、169、194、198、211、218、222、227 | — |
| W22iArtInstallPlayModeTests | 63、236、238、257、261 | — |
| W25BossEmblemPlayModeTests | 44、46、60、62、75、77、91、93、109 | — |
| W9aReviewCapturePlayModeTests | 138、145、147、172、202、204、220 | — |
| W9bLayoutPlayModeTests | 18、135、137、146、155、160、167、169、193、198、204、206、236、241、258、260、296 | — |

## 耗时与验证

全量 PlayMode 采用 NUnit 根节点的 duration（秒），不把编辑器启动、导入和写出绑定混入测试执行时长。p1.1.3 对照取自该版本最终门禁采用的两份报告。[上版测试记录](../v113/TEST_CHANGES.md)

| 源与窗口 | 结果 | NUnit 执行时长 | 原始报告 |
| --- | --- | ---: | --- |
| p1.1.3 冻结源 f361ba20，1920 × 1080 | 391 通过，0 失败、跳过及不确定 | 4,828.998 s | [NUnit](../../../evidence/v113/unity/nunit-20261201-130044.xml) |
| p1.1.3 冻结源 f361ba20，1280 × 720 | 391 通过，0 失败、跳过及不确定 | 4,556.476 s | [NUnit](../../../evidence/v113/unity/nunit-20261201-141812.xml) |
| W10 首轮，1920 × 1080，修正前 | 386 通过，2 失败，0 跳过及不确定，共 388 项 | 3,306.493 s | [NUnit](../../../evidence/v113/unity/nunit-20261201-183329.xml) · [绑定](../../../evidence/v113/unity/nunit-20261201-183329.binding.json) · [原始日志](../../../evidence/v114/unity/w10-1080-a.log) |
| W10 3593dc62，1280 × 720 | 394 通过，0 失败、跳过及不确定 | 3,150.085 s | [NUnit](../../../evidence/v114/unity/nunit-20261201-202825.xml) · [绑定](../../../evidence/v114/unity/nunit-20261201-202825.binding.json) · [87 张采集与帧时间](../../../evidence/v114/unity/w10-720-full-a-albums.json) · [15 页巡检](../../../evidence/v114/unity/w10-720-full-a-measures.json) |
| W10 3593dc62，1920 × 1080 | 394 通过，0 失败、跳过及不确定 | 3,289.720 s | [NUnit](../../../evidence/v114/unity/nunit-20261201-212441.xml) · [绑定](../../../evidence/v114/unity/nunit-20261201-212441.binding.json) · [87 张采集与帧时间](../../../evidence/v114/unity/w10-1080-full-b-albums.json) · [15 页巡检](../../../evidence/v114/unity/w10-1080-full-b-measures.json) |

W10 两档在同一工程串行运行，新用例数包含本版新增的采集探针。720p 比 p1.1.3 的对应全量减少 1,406.391 秒（30.87%），1080p 减少 1,539.278 秒（31.88%）。两档起止源码和程序集一致，FW14 的 32 项与 V25 的 60 项均通过。两个编辑器退出后分别核对、归档并还原动态字体。

首轮两处失败都发生在各个标准字号场景完成之后。FW14 对 U01、U02、U03、U04、U06、U08、U09、U10、U11 实测 S1/S2/S3，对整骰 U05 和 O04 实测 S1/S3，对 U06 的非法目标再测一次 S3，合计 32。检查保留每帧截图、TMP 换行与宽度、确认按钮状态以及状态/存档无改动。V25 对 default、swiss、sancai、comic、deco、glass 分别测七组对局徽章 B05/B27/B24/B25/B12/B11/B38、B38 胜利画面、B12 商店提示与 B11 结算；每套 10 次。保留对局 72、终局/结算 176、商店 22 设计单位的标准字号几何。修正的两条计数分别由 64 改为 32、120 改为 60，对应 D7 移除的第二档字号。正误分别随复跑记录。

NUnit 起止源和程序集清单一致。动态 DiceChineseFallback 的起止 SHA-256 均为 `ad4bd727b9dbbb1cdbe302c41404c2682632a2d93f0c83e7eeaa18ecfa4cffc0`。编辑器关闭时在写绑定之后自动序列化出 `51f06b6aa4a88c281cd1749983a1d335b41738496e9341610e721519d66fd5b0`，已归档该副本并还原到与 HEAD、起止绑定均一致的字节。

### 1080p 单独取证

Unity 6000.6.7f1 在窗口中运行 PERF10、CAPTURE01、CAPTURE02 和两项 CP1 测试。基线为 p1.1.3 配置加 W10 单一字号。三轮都没有跳过或不确定项，起止源文件和已加载程序集一致。

| 轮次 | 通过 / 总数 | NUnit 时长 | 实际结果 |
| --- | --- | ---: | --- |
| [A](../../../evidence/v114/unity/nunit-20261201-192135.xml) | 4 / 5 | 30.190 s | 生成 2 张卡面后遇销毁的样板容器，保留当轮全部原文件。 |
| [B](../../../evidence/v114/unity/nunit-20261201-192802.xml) | 4 / 5 | 29.640 s | 八种画板使用相同的池化名称，延迟销毁影响下一张。逐卡像素检查在第二张拦住空板。W5 与拖动的普通商店已取得。 |
| [C](../../../evidence/v114/unity/nunit-20261201-193102.xml) | 5 / 5 | 55.790 s | 每种画板独立命名，8 张画板逐张验证全部 12 张插图的位置及像素，各卡另有普通、附魔两态的浮窗及详情。 |

C 轮 87 张 PNG 已逐张核对分辨率、原生裁切尺寸、PNG 可解析性和 SHA-256。骰子共 17 张，卡牌 56 张，学习、定制与选面 5 张，动作和拖动 9 张。商店使用 seed 5000 的普通挑战指令重放，拖动的四张指定卡落在标准五槽以内，截图断言检查调试标签。360 个计时帧全部聚焦，RTX 3080 的基线 MSAA 为 1，墙钟中位为 1.5271 ms、P95 为 1.6860 ms。三轮分别在编辑器退出后核对、归档并还原动态字体。[C 轮资产及帧时间绑定](../../../evidence/v114/unity/w10-1080-cp1-c-albums.json) · [C 轮起止绑定](../../../evidence/v114/unity/nunit-20261201-193102.binding.json)
