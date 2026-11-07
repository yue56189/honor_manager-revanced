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

## 发布

```powershell
.\publish\publish.ps1
```

发布输出位于 `publish\output`，主程序为 `ECController.App.exe`。

## 杀毒软件说明

程序把 WinRing0 驱动内嵌在 exe 中，并在需要时释放到：

```text
%ProgramData%\ECController\Drivers\1.2.0.5\WinRing0x64.sys
```

WinRing0 具备端口直读能力，可能被安全软件误报。请把 `ECController.App.exe` 和上述驱动目录加入 Defender/第三方杀软白名单。驱动文件被删除后，程序下次启动会自动恢复。

当前驱动签名为 Noriyuki MIYAZAKI，证书已过期。真机测试后如果误报或兼容性问题明显，应替换为证书有效的 WinRing0 衍生驱动。
