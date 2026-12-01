# V1.1.4 测试与证据变更

基线为 `cd0dd745`。验收条件见 [更新方案 §14](UPDATE_PLAN.md)。

| 工作包 | 旧检查 | 新检查及理由 | 证据 |
| --- | --- | --- | --- |
| W8 N2 | 表现宿主编译引用已退役的 V112GoldenTests.cs，表现测试实际读取 V113Golden | 宿主项目改为引用与生产测试相同的 V113GoldenTests.cs。黄金输入与期望沿用原件 | Windows、.NET 10.0.403，`dotnet run --project DicePrototype/Assets/Game/Runtime/Presentation/Validation~/PresentationValidation.csproj -c Release`，2,573/2,573。运行记录 `managed-20261201-173249.json` 位于宿主目录 |
