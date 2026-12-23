using System.Collections.ObjectModel;
using System.Windows.Input;
using ECController.Core.Models;
using ECController.Core.Services;

namespace ECController.App.ViewModels;

/// <summary>
/// 一个控制页（「性能控制」/「电量控制」）的视图模型：只负责一个功能组（如「性能模式」「电池管理」）的读写。
/// 两页共用同一个 <see cref="ApplyOptions"/> 实例，所以「应用后读回校验」勾选状态始终同步。
/// </summary>
public sealed class ModeGroupViewModel : ViewModelBase
{
    /// <summary>打开程序时默认选中的模式名（性能页存在该模式时优先选中）。</summary>
    public const string DefaultModeName = "Hunter5";

    private readonly EcService _ecService;

    private EcMode? _selectedMode;
    private bool _isBusy;
    private string _statusText = "就绪";

    /// <summary>
    /// 创建控制页视图模型。
    /// </summary>
    /// <param name="title">页面标题（「性能控制」/「电量控制」）。</param>
    /// <param name="emptyHint">没有归到本页的功能组时显示的空态文案。</param>
    /// <param name="group">属于本页的功能组；为 null 表示空态。</param>
    /// <param name="ecService">EC 读写服务。</param>
    /// <param name="options">两页共享的「应用后读回校验」开关。</param>
    public ModeGroupViewModel(
        string title,
        string emptyHint,
        EcGroup? group,
        EcService ecService,
        ApplyOptions options)
    {
        Title = string.IsNullOrWhiteSpace(title) ? string.Empty : title;
        EmptyHint = emptyHint ?? string.Empty;
        Group = group;
        _ecService = ecService ?? throw new ArgumentNullException(nameof(ecService));
        Options = options ?? throw new ArgumentNullException(nameof(options));

        if (group is not null)
        {
            foreach (EcMode mode in group.Modes)
                Modes.Add(mode);
        }

        _selectedMode = Modes.FirstOrDefault(m =>
            string.Equals(m.Name, DefaultModeName, StringComparison.OrdinalIgnoreCase))
            ?? (Modes.Count > 0 ? Modes[0] : null);

        ApplyCommand = new RelayCommand(
            async () => await ApplyAsync(),
            () => CanOperate);
        ReadCurrentCommand = new RelayCommand(
            async () => await ReadAsync(),
            () => CanOperate);
    }

    /// <summary>页面标题。</summary>
    public string Title { get; }

    /// <summary>空态文案（没有归到本页的功能组时显示）。</summary>
    public string EmptyHint { get; }

    /// <summary>属于本页的功能组；为 null 表示空态。</summary>
    public EcGroup? Group { get; }

    /// <summary>本页是否有功能组（有组才显示操作区）。</summary>
    public bool HasGroup => Group is not null;

    /// <summary>本页是否处于空态（没有功能组）。</summary>
    public bool IsEmpty => Group is null;

    /// <summary>所属功能组名（空态时为空串）。</summary>
    public string GroupName => Group?.Name ?? string.Empty;

    /// <summary>本页功能组下的模式列表。</summary>
    public ObservableCollection<EcMode> Modes { get; } = new();

    /// <summary>两页共享的「应用后读回校验」开关。</summary>
    public ApplyOptions Options { get; }

    /// <summary>读取/应用的结果行（地址 / 目标值 / 实际值 / 状态 / 说明）。</summary>
    public ObservableCollection<EcItemResult> Results { get; } = new();

    /// <summary>当前选中的模式；默认优先 <see cref="DefaultModeName"/>，否则取第一个模式。</summary>
    public EcMode? SelectedMode
    {
        get => _selectedMode;
        set
        {
            if (Set(ref _selectedMode, value))
                RaiseCommandState();
        }
    }

    /// <summary>是否正在读写 EC（期间两个命令都不可用）。</summary>
    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (Set(ref _isBusy, value))
                RaiseCommandState();
        }
    }

    /// <summary>状态文本（「就绪」/「正在读取 EC...」/「成功：...」/「失败：...」）。</summary>
    public string StatusText
    {
        get => _statusText;
        private set => Set(ref _statusText, value);
    }

    /// <summary>应用当前选中的模式（是否回读校验取共享开关 <see cref="ApplyOptions.VerifyAfterApply"/>）。</summary>
    public ICommand ApplyCommand { get; }

    /// <summary>读取当前选中模式下各地址的当前值。</summary>
    public ICommand ReadCurrentCommand { get; }

    private bool CanOperate => !IsBusy && SelectedMode is not null;

    /// <summary>
    /// 应用当前选中的模式：写入 EC，并按共享开关决定是否回读校验。
    /// 结果行写入 <see cref="Results"/>，状态文案以「成功：」/「失败：」开头。
    /// </summary>
    public async Task ApplyAsync()
    {
        EcMode? mode = SelectedMode;

        if (mode is null)
        {
            StatusText = "失败：未选择模式。";
            return;
        }

        bool verify = Options.VerifyAfterApply;

        IsBusy = true;
        StatusText = verify ? "正在应用并校验..." : "正在应用...";

        try
        {
            ApplyResult result = await Task.Run(() => _ecService.Apply(mode, verify));
            ReplaceResults(result.Items);
            StatusText = result.Success ? "成功：" + result.Message : "失败：" + result.Message;
        }
        catch (Exception ex)
        {
            StatusText = "失败：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// 读取当前选中模式下每个地址的当前值（只读不写），结果写入 <see cref="Results"/>。
    /// </summary>
    public async Task ReadAsync()
    {
        EcMode? mode = SelectedMode;

        if (mode is null)
        {
            StatusText = "失败：未选择模式。";
            return;
        }

        IsBusy = true;
        StatusText = "正在读取 EC...";
        Results.Clear();

        try
        {
            IReadOnlyList<EcItemResult> results = await Task.Run(() => _ecService.ReadCurrent(mode));

            foreach (EcItemResult result in results)
                Results.Add(result);

            StatusText = "读取完成。";
        }
        catch (Exception ex)
        {
            StatusText = "失败：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>用一批结果替换结果表（应用完成后展示这次写入/校验的结果）。</summary>
    private void ReplaceResults(IReadOnlyList<EcItemResult> items)
    {
        Results.Clear();

        foreach (EcItemResult item in items)
            Results.Add(item);
    }

    private void RaiseCommandState()
    {
        (ApplyCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (ReadCurrentCommand as RelayCommand)?.RaiseCanExecuteChanged();
    }
}
