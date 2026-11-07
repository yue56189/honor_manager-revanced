# EC Controller V2

Windows 11 风格的 EC 控制器，用于读写笔记本 EC 寄存器，管理性能模式和电池充电上限。

## 开发环境

- Windows 10/11 x64
- .NET 10 SDK

## 项目结构

- `src/ECController.Core`：EC 模型、配置解析、读写校验、驱动管理和开机自启。
- `src/ECController.App`：WPF 客户端。
- `tests/`：单元测试。

## 运行测试

```powershell
dotnet test ECController.slnx
```

