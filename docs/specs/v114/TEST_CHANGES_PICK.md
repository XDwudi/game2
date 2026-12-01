# V1.1.4 指定升级、自选改造与选面测试登记

依据 [更新方案 §9、§14](UPDATE_PLAN.md)。CP1 只检查默认风格。其他风格沿用原入口，等用户签署样例后推广。

| 原有 PlayMode 用例 | 旧断言 | 修订后的断言 | 依据 |
| --- | --- | --- | --- |
| ShopBoundary 的 ShopCapacityDiscountAndStudyUiRefreshAcrossTransactions | 列表名称含等级和「现在打不出」，价格按钮点击即购买 | 名称、等级、状态、价格各读对应的可见文本，选中后按右侧确认。保留两次购买、次数上限、价格递增、金币扣除、槽位与商店状态检查 | §9.1 |
| V11TextP0 的 SelfUpgradeTitleCountsUsesFromTheConfiguration | 点击对子价格按钮后核对标题剩余次数 | 增加右侧确认，仍按配置和实际使用次数核对标题 | §9.1 |
| V111Interactions 的 CustomUpgradeListBuysTwiceThenTheEntryIsGreyed | 每行价格按钮兼作购买入口 | 核对金币图标旁的数字与会话报价。选中项后检查右侧唯一确认按钮。当店两次、双面只扣一次、整骰改造以及次数用完后的入口检查继续执行 | §9.2–9.3 |
| V111Interactions 的 CustomUpgradeListGivesTheReasonWhenGoldIsShort | 买不起的一行禁用，文字带「现在不能买」前缀 | 该行允许选中，确认按钮禁用，逐项核对「还差 N 金币」 | §9.2 |
| V21CardWrap 的 AllShopFacePickStepsKeepWholeLines | 默认风格的 S2 标题和提示按骰子旁的 308 设计单位排字 | 默认风格的大骰上移，标题和提示使用整行 440 设计单位。仍以原始文案重算断行、检查实际字形，覆盖全部升级与非法面；字号维度变更另见字号登记 | §9.3、§12A |

新增 PICK01 在选中前后核对金币、命令序号与次数，确认后核对实际扣款。PICK02 遍历十项改造，核对其单屏边界、可用性及实际前后骰子数据。PICK03 检查文字的渲染、遮挡与边界以及唯一强调按钮。PICK04 在真实自选入口经过三步，选两个面并核对预览，取消后核对保存状态。货架入口沿用 V14 SH08，战利品沿用 V15 SE10，满骰换骰沿用 ShopTargetCancellationAndPermanentDiceBoundariesPreserveOffers。

实机用例生成 `artifacts/cache/v114/w5/<宽>x<高>/` 下的 `study.png`、`custom-upgrades.png`、`face-S1.png`、`face-S2.png`、`face-S3.png`。捕获之旅增加 `study114`、`custom-upgrade114`。P05 的体验结论由用户在 CP1 填写。实际 NUnit 结果、运行配置与截图随审阅包归档。
