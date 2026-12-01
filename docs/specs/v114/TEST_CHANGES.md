# V1.1.4 测试与证据变更

基线为 `cd0dd745`。验收条件见 [更新方案 §14](UPDATE_PLAN.md)。

| 工作包 | 旧检查 | 新检查及理由 | 证据 |
| --- | --- | --- | --- |
| W8 N2 | 表现宿主编译引用已退役的 V112GoldenTests.cs，表现测试实际读取 V113Golden | 宿主项目改为引用与生产测试相同的 V113GoldenTests.cs。黄金输入与期望沿用原件 | Windows、.NET 10.0.403，`dotnet run --project DicePrototype/Assets/Game/Runtime/Presentation/Validation~/PresentationValidation.csproj -c Release`，2,573/2,573。运行记录 `managed-20261201-173249.json` 位于宿主目录 |

### 工作包索引

- [W10 旧字号断言迁移表](TEST_CHANGES_SCALE.md) 按测试类列出迁移位置与保留的标准字号检查。
- [W5 弹窗与交易断言](TEST_CHANGES_PICK.md) 对照指定升级、自选改造、选面与旧交易路径。
- W6 的三个固定位置取代共享主位置。旧状态断言以相同的 `Roll`、`Confirm`、`Submit` 检查可用性、单行字形、40 像素命中与至多一个强调色。指针连续点击、动画结束后的防误触、30 帧抓取误差、2/7/10 张重排和取消另作真实窗口测试。
- W8 N4 的悬停时钟和取证时钟使用双精度单调时间。原有 300 毫秒显示、60 毫秒隐藏和首个可见帧的阈值保留。
