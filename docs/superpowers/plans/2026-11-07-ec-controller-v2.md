# EC Controller V2 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 从零构建一个 Windows 11 风格的 EC Controller，使用 WinRing0 读写 EC 寄存器，支持性能模式/电池上限、应用后校验、开机自动应用，并预留第二阶段远程控制接口。

**Architecture:** 拆分为 `ECController.Core` 业务库与 `ECController.App` WPF 客户端；EC 协议层通过 `IEcPort` 抽象，便于用假端口做单元测试。驱动作为嵌入资源释放到固定目录并校验 SHA-256。

**Tech Stack:** C# 14 / .NET 10，WPF，x64，自包含单文件发布，xUnit。

**Spec:** `docs/superpowers/specs/2026-11-07-ec-controller-v2-design.md`

## Global Constraints

- 目标框架：Core/App/Tests 均为 `net10.0-windows`；App 额外启用 `<UseWPF>true</UseWPF>`。
- 目标平台：`x64`，运行时标识 `win-x64`。
- 仅支持 Windows 10/11，重点验证 Windows 11。
- 配置文件编码：UTF-8；支持空行、`#`/`//` 注释、`[功能组]`、模式名、`地址=数据`。
- EC 端口：数据口 `0x62`，命令状态口 `0x66`；驱动设备名 `WinRing0_1_2_0`。
- 驱动资源名：`ECController.Core.Drivers.WinRing0x64.sys`。
- 驱动预期 SHA-256：`11BD2C9F9E2397C9A16E0990E4ED2CF0679498FE0FD418A3DFDAC60B5C160EE5`。
- 单实例、管理员权限；第一阶段不开放入站监听端口。
- 所有对外公共类型和签名以本计划 Interfaces 块为准。

## Review Focus

以下五类输入最容易让真实用户踩坑，每个都必须在所属任务里用测试钉住：

1. EC 配置里的非法十六进制、缺失模式名、地址值超出单字节时，解析器必须跳过并输出 warning，不能静默写入错误值。
2. EC 回读值不稳定时，应用结果必须判为失败，不能因为某一次偶然读到目标值而误判成功。
3. 一次应用包含多个寄存器时，单个寄存器写入失败不能阻断其余寄存器写入，最终结果要区分成功/失败/不一致。
4. `config.json` 不存在或损坏时必须回退到安全默认值，且损坏文件要备份，不能让程序启动失败。
5. 开机启动命令包含空格或引号时必须正确转义；回读命令必须与写入命令完全一致。

---

## Task 1: 解决方案与项目骨架

**Files:**
- Create: `ECController.sln`
- Create: `src/ECController.Core/ECController.Core.csproj`
- Create: `src/ECController.App/ECController.App.csproj`
- Create: `tests/ECController.Core.Tests/ECController.Core.Tests.csproj`
- Create: `tests/ECController.App.Tests/ECController.App.Tests.csproj`
- Create: `.gitignore`
- Create: `README.md`

**Interfaces:**
- Consumes: 无。
- Produces: 三个可编译项目；`ECController.App` 引用 `ECController.Core`；两个测试项目分别引用对应项目。

- [ ] **Step 1: 生成解决方案**

Run: `dotnet new sln -n ECController`

- [ ] **Step 2: 生成 Core 类库**

Run:

```powershell
dotnet new classlib -n ECController.Core -o src/ECController.Core -f net8.0
```

随后把 `ECController.Core.csproj` 的 `TargetFramework` 改为 `net8.0-windows`。

- [ ] **Step 3: 生成 WPF 应用**

Run:

```powershell
dotnet new wpf -n ECController.App -o src/ECController.App -f net8.0
```

随后把 `TargetFramework` 改为 `net8.0-windows`，并添加对 `ECController.Core` 的项目引用。

- [ ] **Step 4: 生成两个 xUnit 测试项目**

Run:

```powershell
dotnet new xunit -n ECController.Core.Tests -o tests/ECController.Core.Tests -f net8.0
dotnet new xunit -n ECController.App.Tests -o tests/ECController.App.Tests -f net8.0
```

把两个测试项目改为 `net8.0-windows`，分别添加对 Core/App 的项目引用。

- [ ] **Step 5: 加入解决方案并确认空测试通过**

Run:

```powershell
dotnet sln ECController.sln add src/ECController.Core src/ECController.App tests/ECController.Core.Tests tests/ECController.App.Tests
dotnet test ECController.sln
```

Expected: `Passed!`

- [ ] **Step 6: 写入 `.gitignore` 和空 README，然后提交**

Run:

```powershell
git add .
git commit -m "chore: scaffold EC Controller V2 solution"
```

## Task 2: EC 领域模型与配置解析

**Files:**
- Create: `src/ECController.Core/Models/EcItem.cs`
- Create: `src/ECController.Core/Models/EcMode.cs`
- Create: `src/ECController.Core/Models/EcGroup.cs`
- Create: `src/ECController.Core/Models/ParseResult.cs`
- Create: `src/ECController.Core/Config/AddressParser.cs`
- Test: `tests/ECController.Core.Tests/AddressParserTests.cs`

**Interfaces:**
- Consumes: 无。
- Produces:

```csharp
public sealed class EcItem
{
    public byte Address { get; init; }
    public byte Value { get; init; }
}

public sealed class EcMode
{
    public required string Name { get; init; }
    public List<EcItem> Items { get; } = new();
}

public sealed class EcGroup
{
    public required string Name { get; init; }
    public List<EcMode> Modes { get; } = new();
}

public sealed class ParseResult
{
    public List<EcGroup> Groups { get; } = new();
    public List<string> Warnings { get; } = new();
    public bool FileFound { get; set; }
}

public static class AddressParser
{
    public static ParseResult Parse(string text);
    public static ParseResult ParseFile(string path);
}
```

- [ ] **Step 1: 写失败测试**

在 `AddressParserTests.cs` 中写以下测试：

```csharp
[Fact]
public void Parse_reads_groups_modes_and_items()
{
    const string text = """
        # comment
        [性能模式]
        智能模式
        78=00
        79=A0
        [电池管理]
        100%
        E4=5F
        E5=64
        """;

    ParseResult result = AddressParser.Parse(text);

    Assert.Equal(2, result.Groups.Count);
    Assert.Equal("性能模式", result.Groups[0].Name);
    Assert.Equal("智能模式", result.Groups[0].Modes[0].Name);
    Assert.Equal(0x78, result.Groups[0].Modes[0].Items[0].Address);
    Assert.Equal(0x00, result.Groups[0].Modes[0].Items[0].Value);
    Assert.Empty(result.Warnings);
}

[Fact]
public void Parse_reports_invalid_hex_instead_of_crashing()
{
    ParseResult result = AddressParser.Parse("[性能模式]\n智能模式\nGG=00\n");

    Assert.NotEmpty(result.Warnings);
    Assert.Empty(result.Groups[0].Modes[0].Items);
}
```

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ECController.Core.Tests`
Expected: FAIL，类型不存在。

- [ ] **Step 3: 实现上述模型与 `AddressParser`**

`Parse(string text)` 按行解析；`[组名]` 创建 `EcGroup`；非注释、非等号行创建 `EcMode`；`地址=数据` 解析为 `EcItem`。地址/值只接受 1~2 位十六进制，非法项写入 `Warnings` 并跳过。`ParseFile` 使用 UTF-8 读取文件，文件不存在时 `FileFound=false`。

- [ ] **Step 4: 运行测试确认通过**

Run: `dotnet test tests/ECController.Core.Tests`
Expected: PASS。

- [ ] **Step 5: 提交**

```powershell
git add src/ECController.Core/Models src/ECController.Core/Config/AddressParser.cs tests/ECController.Core.Tests/AddressParserTests.cs
git commit -m "feat: parse EC address configuration"
```

## Task 3: 设置模型与 JSON 持久化

**Files:**
- Create: `src/ECController.Core/Models/BootSelection.cs`
- Create: `src/ECController.Core/Models/AppSettings.cs`
- Create: `src/ECController.Core/Config/SettingsManager.cs`
- Test: `tests/ECController.Core.Tests/SettingsManagerTests.cs`

**Interfaces:**
- Consumes: 无。
- Produces:

```csharp
public sealed class BootSelection
{
    public string Group { get; init; }
    public string Mode { get; init; }
}

public enum ThemePreference { System, Light, Dark }

public sealed class AppSettings
{
    public ThemePreference Theme { get; set; } = ThemePreference.System;
    public bool AutoStart { get; set; }
    public bool ApplyOnBoot { get; set; }
    public int BootDelaySeconds { get; set; } = 5;
    public List<BootSelection> BootSelections { get; set; } = new();
    public int WaitTimeMs { get; set; } = 5;
    public bool CloseToTray { get; set; } = true;
}

public static class SettingsManager
{
    public static AppSettings Load(string path);
    public static bool Save(string path, AppSettings settings);
}
```

- [ ] **Step 1: 写失败测试**

在 `SettingsManagerTests.cs` 中写以下测试：

```csharp
[Fact]
public void Load_returns_defaults_when_file_missing()
{
    AppSettings s = SettingsManager.Load("missing.json");
    Assert.False(s.AutoStart);
    Assert.False(s.ApplyOnBoot);
    Assert.Equal(5, s.BootDelaySeconds);
}

[Fact]
public void Save_then_load_roundtrips_values()
{
    var settings = new AppSettings { AutoStart = true, BootDelaySeconds = 20 };
    SettingsManager.Save("settings.json", settings);
    AppSettings loaded = SettingsManager.Load("settings.json");
    Assert.True(loaded.AutoStart);
    Assert.Equal(20, loaded.BootDelaySeconds);
}

[Fact]
public void Load_backs_up_corrupt_file_and_returns_defaults()
{
    File.WriteAllText("settings.json", "{not json");
    AppSettings s = SettingsManager.Load("settings.json");
    Assert.False(s.AutoStart);
    Assert.True(File.Exists("settings.json.bad"));
}

[Fact]
public void Normalize_clamps_boot_delay_to_valid_range()
{
    var settings = new AppSettings { BootDelaySeconds = 999 };
    SettingsManager.Save("settings.json", settings);
    AppSettings loaded = SettingsManager.Load("settings.json");
    Assert.True(loaded.BootDelaySeconds <= 300);
    Assert.True(loaded.BootDelaySeconds >= 0);
}
```

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ECController.Core.Tests`
Expected: FAIL。

- [ ] **Step 3: 实现 `SettingsManager`**

使用 `System.Text.Json`，`PropertyNamingPolicy` 与设计文档字段一致。`Load` 遇到异常时记录日志、把原文件移动到 `<path>.bad` 并返回默认设置。`Save` 先写 `<path>.tmp`，成功后替换目标文件。

- [ ] **Step 4: 运行测试确认通过**

Run: `dotnet test tests/ECController.Core.Tests`
Expected: PASS。

- [ ] **Step 5: 提交**

```powershell
git add src/ECController.Core/Models/BootSelection.cs src/ECController.Core/Models/AppSettings.cs src/ECController.Core/Config/SettingsManager.cs tests/ECController.Core.Tests/SettingsManagerTests.cs
git commit -m "feat: persist app settings as JSON"
```

## Task 4: EC 协议抽象、应用与校验

**Files:**
- Create: `src/ECController.Core/Services/IEcPort.cs`
- Create: `src/ECController.Core/Services/IEcAccess.cs`
- Create: `src/ECController.Core/Services/AcpiEcAccess.cs`
- Create: `src/ECController.Core/Services/EcItemResult.cs`
- Create: `src/ECController.Core/Services/ApplyResult.cs`
- Create: `src/ECController.Core/Services/EcService.cs`
- Test: `tests/ECController.Core.Tests/EcServiceTests.cs`

**Interfaces:**
- Consumes: `EcMode`、`EcItem`。
- Produces:

```csharp
public interface IEcPort
{
    bool IsOpen { get; }
    void Initialize();
    byte ReadPort(byte port, int waitMs);
    void WritePort(byte port, byte value, int waitMs);
    void Dispose();
}

public interface IEcAccess
{
    bool IsReady { get; }
    void Initialize();
    byte Read(byte address, int waitMs);
    void Write(byte address, byte value, int waitMs);
    void Dispose();
}

public sealed class AcpiEcAccess : IEcAccess
{
    public AcpiEcAccess(IEcPort port);
}

public sealed class EcItemResult
{
    public byte Address { get; init; }
    public byte Target { get; init; }
    public byte? Actual { get; init; }
    public bool Matches { get; }
    public string Error { get; init; }
}

public sealed class ApplyResult
{
    public bool Success { get; init; }
    public IReadOnlyList<EcItemResult> Items { get; init; }
    public string Message { get; init; }
}

public sealed class EcService
{
    public EcService(IEcAccess access, int waitMs);
    public ApplyResult Apply(EcMode mode);
    public IReadOnlyList<EcItemResult> ReadCurrent(EcMode mode);
}
```

- [ ] **Step 1: 写失败测试**

用测试内的 `FakeEcAccess` 实现 `IEcAccess`，覆盖：

1. `Apply_writes_each_address_then_verifies`：写入 `[0x78, 0x79]`，读回相同值，`Success=true`。
2. `Apply_returns_failure_when_readback_is_unstable`：假访问器返回交替值，`Success=false` 且 `Message` 含“不稳定”。
3. `Apply_keeps_going_when_one_item_write_fails`：第一个地址写失败，第二个地址成功，`Items.Count==2`，`Success=false`。

`AcpiEcAccess` 的协议测试使用 `FakePort`，断言写命令序列为 `0x81`、地址、数据，读命令序列为 `0x80`、地址。

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ECController.Core.Tests`
Expected: FAIL。

- [ ] **Step 3: 实现 `AcpiEcAccess` 和 `EcService`**

`AcpiEcAccess` 使用端口 `0x66`/`0x62`，按设计文档的读写时序实现。`EcService.Apply` 先逐项写入，写入完成后等待稳定时间，再连续读取同一值作为可信值，最后与目标比较；单个项错误不中断其他项。`ReadCurrent` 只读不写。

- [ ] **Step 4: 运行测试确认通过**

Run: `dotnet test tests/ECController.Core.Tests`
Expected: PASS。

- [ ] **Step 5: 提交**

```powershell
git add src/ECController.Core/Services tests/ECController.Core.Tests/EcServiceTests.cs
git commit -m "feat: implement EC apply and verify service"
```

## Task 5: 内嵌驱动资源管理

**Files:**
- Create: `src/ECController.Core/Driver/IDriverResource.cs`
- Create: `src/ECController.Core/Driver/IFileSystem.cs`
- Create: `src/ECController.Core/Driver/FileSystem.cs`
- Create: `src/ECController.Core/Driver/EmbeddedDriverManager.cs`
- Test: `tests/ECController.Core.Tests/EmbeddedDriverManagerTests.cs`

**Interfaces:**
- Consumes: 无。
- Produces:

```csharp
public interface IDriverResource
{
    byte[] ReadAllBytes(string name);
}

public interface IFileSystem
{
    bool FileExists(string path);
    byte[] ReadAllBytes(string path);
    void WriteAllBytes(string path, byte[] data);
    void CreateDirectory(string path);
    string Combine(string path1, string path2);
}

public sealed class FileSystem : IFileSystem
{
}

public sealed class EmbeddedDriverManager
{
    public const string ResourceName = "ECController.Core.Drivers.WinRing0x64.sys";
    public const string ExpectedSha256 = "11BD2C9F9E2397C9A16E0990E4ED2CF0679498FE0FD418A3DFDAC60B5C160EE5";

    public EmbeddedDriverManager(string resourceName, string expectedSha256);
    public string Prepare(IDriverResource resource, IFileSystem fileSystem);
}
```

- [ ] **Step 1: 写失败测试**

在 `EmbeddedDriverManagerTests.cs` 中写以下测试：

```csharp
[Fact]
public void Prepare_writes_file_when_target_missing();

[Fact]
public void Prepare_does_not_rewrite_when_existing_hash_matches();

[Fact]
public void Prepare_throws_when_existing_hash_differs();

[Fact]
public void Prepare_creates_parent_directory();
```

测试数据使用固定字节数组，并先计算其 SHA-256 传给构造函数。

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ECController.Core.Tests`
Expected: FAIL。

- [ ] **Step 3: 实现 `EmbeddedDriverManager`**

释放目录固定为 `%ProgramData%\ECController\Drivers\1.2.0.5\WinRing0x64.sys`。先读资源并校验 SHA-256，再按需写文件。真实 `FileSystem` 使用 `Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)`。

- [ ] **Step 4: 运行测试确认通过**

Run: `dotnet test tests/ECController.Core.Tests`
Expected: PASS。

- [ ] **Step 5: 提交**

```powershell
git add src/ECController.Core/Driver/IDriverResource.cs src/ECController.Core/Driver/IFileSystem.cs src/ECController.Core/Driver/FileSystem.cs src/ECController.Core/Driver/EmbeddedDriverManager.cs tests/ECController.Core.Tests/EmbeddedDriverManagerTests.cs
git commit -m "feat: extract and verify embedded kernel driver"
```

## Task 6: WinRing0 端口与内核服务管理

**Files:**
- Create: `src/ECController.Core/Driver/EcAccessException.cs`
- Create: `src/ECController.Core/Driver/DriverLoadException.cs`
- Create: `src/ECController.Core/Driver/WinRing0Native.cs`
- Create: `src/ECController.Core/Driver/KernelDriverService.cs`
- Create: `src/ECController.Core/Driver/WinRing0Port.cs`
- Test: `tests/ECController.Core.Tests/WinRing0PortTests.cs`

**Interfaces:**
- Consumes: `IEcPort`、`EmbeddedDriverManager`。
- Produces:

```csharp
public sealed class EcAccessException : Exception
{
    public int Win32ErrorCode { get; }
    public static string DescribeWin32Error(int code);
}

public sealed class DriverLoadException : Exception
{
    public IReadOnlyList<string> Details { get; }
}

public static class KernelDriverService
{
    public const string ServiceName = "WinRing0_1_2_0";
    public const string DeviceName = "WinRing0_1_2_0";
    public static void EnsureDriverLoaded(string driverPath);
    public static void DeleteDriverService();
    public static string NormalizeImagePath(string path);
}

public sealed class WinRing0Port : IEcPort
{
    public WinRing0Port(string driverPath);
}
```

- [ ] **Step 1: 写失败测试**

覆盖纯函数：

1. `NormalizeImagePath` 把 `\??\C:\x.sys`、`\\?\C:\x.sys` 归一为 `C:\x.sys`。
2. `DescribeWin32Error(2)` 返回含“找不到”的说明；`DescribeWin32Error(5)` 返回含“管理员”的说明。
3. `WinRing0Port` 暴露的端口常量正确（状态口 `0x66`，数据口 `0x62`）。

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ECController.Core.Tests`
Expected: FAIL。

- [ ] **Step 3: 实现 WinRing0 P/Invoke 与设备读写**

`WinRing0Native` 定义 `CreateFile`、`DeviceIoControl`、`CloseHandle` 及 `advapi32` 服务管理函数。`WinRing0Port.Initialize()` 先调用 `KernelDriverService.EnsureDriverLoaded(driverPath)`，再打开 `\\.\WinRing0_1_2_0`；`ReadPort`/`WritePort` 使用 WinRing0 的 IOCTL。失败时抛 `EcAccessException` 或 `DriverLoadException`。

- [ ] **Step 4: 运行测试确认通过**

Run: `dotnet test tests/ECController.Core.Tests`
Expected: PASS（只验证纯函数，不加载真实驱动）。

- [ ] **Step 5: 提交**

```powershell
git add src/ECController.Core/Driver tests/ECController.Core.Tests/WinRing0PortTests.cs
git commit -m "feat: access WinRing0 kernel device"
```

## Task 7: 开机自启管理

**Files:**
- Create: `src/ECController.Core/Startup/StartupCommand.cs`
- Create: `src/ECController.Core/Startup/IStartupManager.cs`
- Create: `src/ECController.Core/Startup/RegistryStartupManager.cs`
- Create: `src/ECController.Core/Startup/TaskSchedulerStartupManager.cs`
- Create: `src/ECController.Core/Startup/StartupManager.cs`
- Test: `tests/ECController.Core.Tests/StartupCommandTests.cs`

**Interfaces:**
- Consumes: `AppSettings`。
- Produces:

```csharp
public static class StartupCommand
{
    public static string Build(string exePath, string arguments);
    public static bool Same(string expected, string actual);
}

public interface IStartupManager
{
    bool IsEnabled();
    bool Apply(bool enable);
    string GetCommand();
}

public sealed class StartupManager : IStartupManager
{
    public StartupManager(string exePath, string arguments);
}
```

- [ ] **Step 1: 写失败测试**

测试 `Build` 对含空格路径和参数加引号、转义内嵌引号；`Same` 忽略大小写差异并正确比较含空格的命令；空参数时不输出多余空格。

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ECController.Core.Tests`
Expected: FAIL。

- [ ] **Step 3: 实现注册表回退与任务计划程序**

`RegistryStartupManager` 维护 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 的 `ECController` 值。`TaskSchedulerStartupManager` 使用 COM `Schedule.Service` 创建“当前用户登录时、最高权限、不显示窗口”的任务。`StartupManager` 优先用任务计划程序，失败时回退注册表，`GetCommand` 返回实际生效命令。

- [ ] **Step 4: 运行测试确认通过**

Run: `dotnet test tests/ECController.Core.Tests`
Expected: PASS（只验证命令构造，不注册真实任务）。

- [ ] **Step 5: 提交**

```powershell
git add src/ECController.Core/Startup tests/ECController.Core.Tests/StartupCommandTests.cs
git commit -m "feat: manage autostart via task scheduler with registry fallback"
```

## Task 8: 远程控制契约与占位传输

**Files:**
- Create: `src/ECController.Core/Remote/RemoteCommand.cs`
- Create: `src/ECController.Core/Remote/RemoteResponse.cs`
- Create: `src/ECController.Core/Remote/RemoteStatus.cs`
- Create: `src/ECController.Core/Remote/IRemoteTransport.cs`
- Create: `src/ECController.Core/Remote/NullRemoteTransport.cs`
- Test: `tests/ECController.Core.Tests/RemoteContractTests.cs`

**Interfaces:**
- Consumes: 无。
- Produces:

```csharp
public enum RemoteCommandType { ListModes, ReadCurrent, ApplyMode, GetStatus, GetLogs }

public sealed class RemoteCommand
{
    public RemoteCommandType Type { get; init; }
    public string Group { get; init; }
    public string Mode { get; init; }
}

public sealed class RemoteResponse
{
    public bool Success { get; init; }
    public string Message { get; init; }
    public string JsonPayload { get; init; }
}

public sealed class RemoteStatus
{
    public bool Connected { get; init; }
    public string ServerAddress { get; init; }
}

public interface IRemoteTransport
{
    bool IsEnabled { get; }
    RemoteStatus GetStatus();
    Task<RemoteResponse> SendAsync(RemoteCommand command, CancellationToken ct = default);
}

public sealed class NullRemoteTransport : IRemoteTransport
{
}
```

- [ ] **Step 1: 写失败测试**

用 `System.Text.Json` 对 `RemoteCommand`、`RemoteResponse`、`RemoteStatus` 做 roundtrip；`NullRemoteTransport.SendAsync` 返回 `Success=false` 且 `IsEnabled=false`。

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ECController.Core.Tests`
Expected: FAIL。

- [ ] **Step 3: 实现上述类型**

只定义契约和空实现，不实现网络连接。

- [ ] **Step 4: 运行测试确认通过**

Run: `dotnet test tests/ECController.Core.Tests`
Expected: PASS。

- [ ] **Step 5: 提交**

```powershell
git add src/ECController.Core/Remote tests/ECController.Core.Tests/RemoteContractTests.cs
git commit -m "feat: define remote control contract placeholder"
```

## Task 9: 日志

**Files:**
- Create: `src/ECController.Core/Logging/LogFormatter.cs`
- Create: `src/ECController.Core/Logging/Logger.cs`
- Test: `tests/ECController.Core.Tests/LogFormatterTests.cs`

**Interfaces:**
- Consumes: 无。
- Produces:

```csharp
public static class LogFormatter
{
    public static string Format(DateTimeOffset timestamp, string level, string message, Exception ex);
}

public static class Logger
{
    public static void Info(string message);
    public static void Warn(string message, Exception ex = null);
    public static void Error(string message, Exception ex = null);
}
```

- [ ] **Step 1: 写失败测试**

测试 `LogFormatter.Format` 包含 ISO 8601 时间、级别、消息和异常类型/消息；无异常时不输出“异常”。

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ECController.Core.Tests`
Expected: FAIL。

- [ ] **Step 3: 实现文件日志**

日志写到 `%LocalAppData%\ECController\Logs\yyyy-MM-dd.log`，线程安全，不抛异常。

- [ ] **Step 4: 运行测试确认通过**

Run: `dotnet test tests/ECController.Core.Tests`
Expected: PASS。

- [ ] **Step 5: 提交**

```powershell
git add src/ECController.Core/Logging tests/ECController.Core.Tests/LogFormatterTests.cs
git commit -m "feat: add file logging"
```

## Task 10: App 启动、管理员权限与单实例

**Files:**
- Create: `src/ECController.App/StartupArgs.cs`
- Create: `src/ECController.App/SingleInstanceGuard.cs`
- Create: `src/ECController.App/app.manifest`
- Modify: `src/ECController.App/App.xaml.cs`
- Test: `tests/ECController.App.Tests/StartupArgsTests.cs`

**Interfaces:**
- Consumes: 无。
- Produces:

```csharp
public sealed class StartupArgs
{
    public bool ApplyOnly { get; init; }
    public bool ShowUi { get; init; }
    public static StartupArgs Parse(string[] args);
}

public sealed class SingleInstanceGuard : IDisposable
{
    public SingleInstanceGuard(string name);
    public bool IsFirstInstance { get; }
    public void Dispose();
}
```

- [ ] **Step 1: 写失败测试**

测试 `StartupArgs.Parse`：`--apply-only`、`--show-ui`、未知参数、大小写不敏感、无参数默认 `ApplyOnly=false`。

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ECController.App.Tests`
Expected: FAIL。

- [ ] **Step 3: 实现参数解析、UAC 提权和单实例**

`app.manifest` 使用 `requireAdministrator`。非管理员时通过 `runas` 重启自身；启动时创建全局互斥体，若已有实例且 `ApplyOnly=true`，静默退出；`ShowUi=true` 时强制显示 UI。

- [ ] **Step 4: 运行测试确认通过**

Run: `dotnet test tests/ECController.App.Tests`
Expected: PASS（只验证参数解析）。

- [ ] **Step 5: 提交**

```powershell
git add src/ECController.App/StartupArgs.cs src/ECController.App/SingleInstanceGuard.cs src/ECController.App/app.manifest src/ECController.App/App.xaml.cs tests/ECController.App.Tests/StartupArgsTests.cs
git commit -m "feat: add admin elevation and single instance"
```

## Task 11: ViewModel 与命令

**Files:**
- Create: `src/ECController.App/ViewModels/ViewModelBase.cs`
- Create: `src/ECController.App/ViewModels/RelayCommand.cs`
- Create: `src/ECController.App/ViewModels/MainViewModel.cs`
- Create: `src/ECController.App/ViewModels/BootSettingsViewModel.cs`
- Create: `src/ECController.App/ViewModels/SettingsViewModel.cs`
- Test: `tests/ECController.App.Tests/MainViewModelTests.cs`
- Test: `tests/ECController.App.Tests/BootSettingsViewModelTests.cs`

**Interfaces:**
- Consumes: `AddressParser`、`SettingsManager`、`EcService`、`IEcAccess`、`IStartupManager`、`IRemoteTransport`、`Logger`。
- Produces:

```csharp
public abstract class ViewModelBase : INotifyPropertyChanged
{
}

public sealed class RelayCommand : ICommand
{
    public RelayCommand(Action execute, Func<bool> canExecute = null);
}

public sealed class MainViewModel : ViewModelBase
{
    public ObservableCollection<EcGroup> Groups { get; }
    public EcGroup SelectedGroup { get; set; }
    public EcMode SelectedMode { get; set; }
    public bool IsBusy { get; }
    public string StatusText { get; }
    public ICommand ApplySelectedModeCommand { get; }
    public ICommand ReadCurrentCommand { get; }
}

public sealed class BootSettingsViewModel : ViewModelBase
{
    public bool AutoStart { get; set; }
    public bool ApplyOnBoot { get; set; }
    public int BootDelaySeconds { get; set; }
    public IReadOnlyList<BootSelection> BootSelections { get; }
    public ICommand SaveCommand { get; }
}

public sealed class SettingsViewModel : ViewModelBase
{
    public ThemePreference Theme { get; set; }
    public bool CloseToTray { get; set; }
    public ICommand SaveCommand { get; }
}
```

- [ ] **Step 1: 写失败测试**

`MainViewModelTests` 用 `FakeEcAccess` 覆盖：应用成功时 `StatusText` 含“成功”；失败时含“失败”；读取当前值填充结果。`BootSettingsViewModelTests` 覆盖：保存后 `BootSelections` 与设置一致；关闭 `ApplyOnBoot` 后不产生选择项。

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ECController.App.Tests`
Expected: FAIL。

- [ ] **Step 3: 实现 ViewModel**

ViewModel 只调用接口，不直接操作 WPF 控件；所有耗时调用通过 `Task.Run` 或 `async` 执行，`IsBusy` 在操作期间阻止命令重复触发。

- [ ] **Step 4: 运行测试确认通过**

Run: `dotnet test tests/ECController.App.Tests`
Expected: PASS。

- [ ] **Step 5: 提交**

```powershell
git add src/ECController.App/ViewModels tests/ECController.App.Tests/MainViewModelTests.cs tests/ECController.App.Tests/BootSettingsViewModelTests.cs
git commit -m "feat: implement MVVM view models"
```

## Task 12: Win11 风格 WPF 界面

**Files:**
- Create: `src/ECController.App/Theme/Colors.xaml`
- Create: `src/ECController.App/Theme/Styles.xaml`
- Create: `src/ECController.App/Views/MainWindow.xaml`
- Create: `src/ECController.App/Views/MainWindow.xaml.cs`
- Create: `src/ECController.App/Views/RemotePlaceholderView.xaml`
- Create: `src/ECController.App/Views/RemotePlaceholderView.xaml.cs`
- Modify: `src/ECController.App/App.xaml`

**Interfaces:**
- Consumes: Task 11 的 ViewModel。
- Produces: 可运行的 WPF 主窗口。

- [ ] **Step 1: 定义主题资源**

实现 `Colors.xaml`（浅色/深色色板）和 `Styles.xaml`（圆角卡片、导航按钮、状态卡、按钮、开关、列表样式）。

- [ ] **Step 2: 绑定主窗口**

`MainWindow` 使用左侧导航、右侧卡片；首页展示 EC/驱动状态，性能模式、电池管理、开机应用、设置、远程占位页分别绑定对应 ViewModel。

- [ ] **Step 3: 应用 Mica 和系统圆角**

在窗口加载时调用 DWM API 启用 Mica，并保持系统圆角；主题切换即时更新资源字典。

- [ ] **Step 4: 运行应用做界面冒烟检查**

Run: `dotnet run --project src/ECController.App`
Expected: 窗口可打开，深浅色切换、导航、按钮禁用状态正常，无未处理异常。

- [ ] **Step 5: 提交**

```powershell
git add src/ECController.App/Theme src/ECController.App/Views src/ECController.App/App.xaml
git commit -m "feat: add Windows 11 style UI"
```

## Task 13: 嵌入驱动资源与单文件发布

**Files:**
- Modify: `src/ECController.Core/ECController.Core.csproj`
- Modify: `src/ECController.App/ECController.App.csproj`
- Add: `src/ECController.Core/Drivers/WinRing0x64.sys`（从旧项目复制）
- Create: `publish/publish.ps1`

**Interfaces:**
- Consumes: `EmbeddedDriverManager.ResourceName`。
- Produces: 可发布的 `ECController.exe`。

- [ ] **Step 1: 把驱动作为嵌入资源编译进 Core**

在 `ECController.Core.csproj` 中加入：

```xml
<EmbeddedResource Include="Drivers\WinRing0x64.sys">
  <LogicalName>ECController.Core.Drivers.WinRing0x64.sys</LogicalName>
</EmbeddedResource>
```

- [ ] **Step 2: 配置 WPF 应用单文件发布**

在 `ECController.App.csproj` 中设置 `PlatformTarget=x64`、`RuntimeIdentifier=win-x64`、`PublishSingleFile=true`、`SelfContained=true`、`IncludeNativeLibrariesForSelfExtract=true`、`ApplicationManifest=app.manifest`。

- [ ] **Step 3: 编写发布脚本并发布**

`publish.ps1` 执行：

```powershell
dotnet publish src/ECController.App/ECController.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

Expected: 输出 `ECController.exe`。

- [ ] **Step 4: 验证单文件和嵌入资源**

检查发布目录只有 `ECController.exe` 及必要配置；运行 `ECController.exe --show-ui`，确认驱动可从嵌入资源释放到 `%ProgramData%\ECController\Drivers`。

- [ ] **Step 5: 提交**

```powershell
git add src/ECController.Core/Drivers/WinRing0x64.sys src/ECController.Core/ECController.Core.csproj src/ECController.App/ECController.App.csproj publish/publish.ps1
git commit -m "build: publish self-contained single file with embedded driver"
```

## Task 14: 真机验收与发布说明

**Files:**
- Create: `docs/manual-verification.md`
- Modify: `README.md`

**Interfaces:**
- Consumes: Task 13 的发布产物。
- Produces: 完整验收清单和发布说明。

- [ ] **Step 1: 编写真机验收清单**

覆盖：首次启动 UAC、驱动加载、智能模式和 Hunter 模式切换、电池上限切换、应用后回读校验、开机自动应用、失败时日志和托盘提示。

- [ ] **Step 2: 编写杀毒软件处理说明**

说明驱动内嵌原理、白名单路径、被隔离后的自动恢复步骤，以及当前 WinRing0 证书过期带来的风险。

- [ ] **Step 3: 在目标真机按清单执行并记录结果**

所有项通过后才进入第二阶段远程控制设计。

- [ ] **Step 4: 提交**

```powershell
git add docs/manual-verification.md README.md
git commit -m "docs: add verification and release notes"
```
