using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TAE32.LLVirtualTest.App.Views.Dialogs;
using TAE32.LLVirtualTest.Core.Entities;
using TAE32.LLVirtualTest.Core.LlParse;
using TAE32.LLVirtualTest.Infrastructure.Sdk;
using TAE32.LLVirtualTest.Infrastructure.AppShell;
using TAE32.LLVirtualTest.Infrastructure.TestEngine;

namespace TAE32.LLVirtualTest.App.ViewModels.Pages;

public partial class TestManagementViewModel : ObservableObject
{
    private readonly ITestPlanStore _plans;
    private readonly ITestSuiteStore _suites;
    private readonly ITestBatchService _batches;
    private readonly ITestAnalyticsService _analytics;
    private readonly ITestReportService _reports;
    private readonly ILlTestCaseStore _cases;
    private readonly ILLTestEngine _engine;
    private readonly ISdkProjectService _projects;
    private readonly IAppDataService _data;
    private CancellationTokenSource? _batchCts;

    public ObservableCollection<TestPlan> Plans { get; } = new();
    public ObservableCollection<TestSuite> Suites { get; } = new();
    public ObservableCollection<LlTestCase> AvailableCases { get; } = new();
    public ObservableCollection<Guid> SelectedCaseIds { get; } = new();
    public ObservableCollection<TestBatchRun> History { get; } = new();
    public ObservableCollection<FailurePickItem> FailureRows { get; } = new();
    public ObservableCollection<TestReportArtifact> Artifacts { get; } = new();
    public ObservableCollection<string> PeripheralFilters { get; } = new();
    /// <summary>All parsed chip ModelName values across imported SDK projects.</summary>
    public ObservableCollection<string> ChipFilterOptions { get; } = new();
    private readonly Dictionary<string, Guid> _chipIdsByModel = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Guid> _chipSdkProjectByModel = new(StringComparer.OrdinalIgnoreCase);
    private bool _suppressPlanChipPeripheralReload;
    public ObservableCollection<int> AvailableCasePageSizeOptions { get; } = new() { 50, 100, 200, 300 };
    public ObservableCollection<string> SectionTabs { get; } = new()
    {
        "测试计划", "测试套件", "执行历史", "统计覆盖率", "失败分析", "报告管理"
    };

    [ObservableProperty] private string _selectedSection = "测试计划";
    [ObservableProperty] private Guid? _activeProjectId;
    [ObservableProperty] private TestPlan? _selectedPlan;
    [ObservableProperty] private TestSuite? _selectedSuite;
    [ObservableProperty] private TestBatchRun? _selectedBatch;
    [ObservableProperty] private FailurePickItem? _selectedFailureRow;
    [ObservableProperty] private string _failureSearchText = string.Empty;
    [ObservableProperty] private int _failurePageIndex = 1;
    [ObservableProperty] private int _failurePageSize = 50;
    [ObservableProperty] private int _failureTotalCount;
    [ObservableProperty] private int _failureTotalPages = 1;
    [ObservableProperty] private string _failurePageInfo = string.Empty;
    [ObservableProperty] private bool _canFailurePrev;
    [ObservableProperty] private bool _canFailureNext;
    [ObservableProperty] private bool _isAllFailuresOnPageSelected;
    private bool _suppressFailureAllSelectedSync;
    [ObservableProperty] private string _planName = string.Empty;
    [ObservableProperty] private string _planChip = string.Empty;
    [ObservableProperty] private string _planPeripheral = "(全部)";
    [ObservableProperty] private string _planTestType = "VirtualMcu";
    [ObservableProperty] private string _planSearchText = string.Empty;
    [ObservableProperty] private int _planPageIndex = 1;
    [ObservableProperty] private int _planPageSize = 50;
    [ObservableProperty] private int _planTotalCount;
    [ObservableProperty] private int _planTotalPages = 1;
    [ObservableProperty] private string _planPageInfo = string.Empty;
    [ObservableProperty] private bool _canPlanPrev;
    [ObservableProperty] private bool _canPlanNext;
    public ObservableCollection<string> PlanStatusFilterOptions { get; } = new()
    {
        "全部状态",
        "仅活动",
        "仅归档"
    };
    public ObservableCollection<string> CaseStatusFilterOptions { get; } = new()
    {
        "全部状态",
        nameof(LlTestCaseStatus.Draft),
        nameof(LlTestCaseStatus.Ready),
        nameof(LlTestCaseStatus.Disabled),
        nameof(LlTestCaseStatus.Unsupported)
    };
    public ObservableCollection<string> BatchStatusFilterOptions { get; } = new()
    {
        "全部状态",
        "Running",
        "Completed",
        "Cancelled",
        "Error"
    };
    public ObservableCollection<string> FailureStatusFilterOptions { get; } = new()
    {
        "全部状态",
        nameof(LlTestRunStatus.Failed),
        nameof(LlTestRunStatus.Error),
        nameof(LlTestRunStatus.Timeout),
        nameof(LlTestRunStatus.Skipped),
        nameof(LlTestRunStatus.StaticAnalysisFailed)
    };
    [ObservableProperty] private string _selectedPlanStatusFilter = "全部状态";
    [ObservableProperty] private string _selectedAvailableCaseStatusFilter = "全部状态";
    [ObservableProperty] private string _selectedHistoryStatusFilter = "全部状态";
    [ObservableProperty] private string _selectedExportBatchStatusFilter = "全部状态";
    [ObservableProperty] private string _selectedFailureStatusFilter = "全部状态";
    [ObservableProperty] private string _suiteName = string.Empty;
    [ObservableProperty] private string _suitePeripheral = "(全部)";
    [ObservableProperty] private TestStatistics _statistics = new();
    [ObservableProperty] private CoverageStats _coverage = new();
    [ObservableProperty] private string _coverageNotes = string.Empty;
    [ObservableProperty] private string _statsScopeHint = "全项目";
    [ObservableProperty] private string _functionCoverageText = "N/A";
    [ObservableProperty] private string _peripheralCoverageText = "N/A";
    [ObservableProperty] private string _registerCoverageText = "N/A";
    [ObservableProperty] private string _bitFieldCoverageText = "N/A";
    [ObservableProperty] private string _caseCoverageText = "N/A";
    [ObservableProperty] private string _failureDetail = string.Empty;
    [ObservableProperty] private string _statusText = "就绪（虚拟环境测试管理，非真实硬件）";
    [ObservableProperty] private string _progressText = string.Empty;
    [ObservableProperty] private double _progressPercent;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _busyOverlayText = string.Empty;
    [ObservableProperty] private string _busyStageText = "准备";
    [ObservableProperty] private string _busyPipelineHint =
        "流程：保存计划 → 生成用例 → 装载虚拟 MCU → 预热宏 → 逐条执行 → 汇总";
    [ObservableProperty] private bool _busyProgressIndeterminate = true;
    /// <summary>可复制的流程日志全文（只读 TextBox 绑定）。</summary>
    [ObservableProperty] private string _busyProcessText = string.Empty;
    [ObservableProperty] private string _selectedReportFormat = "Html";

    /// <summary>忙碌遮罩上的实时测试流程日志（白盒可见）。</summary>
    public ObservableCollection<BusyProcessStep> BusyProcessLog { get; } = new();

    /// <summary>「生成并按计划执行」前置检查项（缺什么在这里列清）。</summary>
    public ObservableCollection<PlanReadinessItem> PlanReadinessItems { get; } = new();
    [ObservableProperty] private string _planUsageHint =
        "用法：选芯片与外设范围 → 可先「保存计划」→ 再点「生成并按计划执行」（会按外设生成用例并批量跑）。下方会实时提示还缺什么。";
    [ObservableProperty] private string _planReadinessSummary = "正在检查前置条件…";
    [ObservableProperty] private bool _hasPlanBlockingGaps;
    [ObservableProperty] private bool _hasPlanWarningGaps;
    [ObservableProperty] private bool _showPlanReadinessPanel = true;

    public ObservableCollection<TestBatchRun> ExportBatchRows { get; } = new();
    [ObservableProperty] private ICollectionView? _exportBatchTableView;
    public ObservableCollection<string> ExportRunScopeOptions { get; } = new()
    {
        "当前选中批次",
        "自动（已选批次→该批全部；未选→每用例最新）",
        "全项目（每用例最新）",
        "全项目（全部运行历史）"
    };
    [ObservableProperty] private string _selectedExportRunScope = "自动（已选批次→该批全部；未选→每用例最新）";
    [ObservableProperty] private string _exportScopeHint =
        "在下方表格选中一批次；默认「自动」会导出该批全部运行记录（条数与「总数」一致，无上限）。";
    [ObservableProperty] private string _availableCaseSearchText = string.Empty;
    [ObservableProperty] private int _availableCasePageIndex = 1;
    [ObservableProperty] private int _availableCasePageSize = 100;
    [ObservableProperty] private int _availableCaseTotalCount;
    [ObservableProperty] private int _availableCaseTotalPages = 1;
    [ObservableProperty] private string _availableCasePageInfo = string.Empty;
    [ObservableProperty] private bool _canAvailableCasePrev;
    [ObservableProperty] private bool _canAvailableCaseNext;
    [ObservableProperty] private string _historySearchText = string.Empty;
    [ObservableProperty] private int _historyPageIndex = 1;
    [ObservableProperty] private int _historyPageSize = 50;
    [ObservableProperty] private int _historyTotalCount;
    [ObservableProperty] private int _historyTotalPages = 1;
    [ObservableProperty] private string _historyPageInfo = string.Empty;
    [ObservableProperty] private bool _canHistoryPrev;
    [ObservableProperty] private bool _canHistoryNext;
    [ObservableProperty] private string _exportBatchSearchText = string.Empty;
    [ObservableProperty] private int _exportBatchPageIndex = 1;
    [ObservableProperty] private int _exportBatchPageSize = 50;
    [ObservableProperty] private int _exportBatchTotalCount;
    [ObservableProperty] private int _exportBatchTotalPages = 1;
    [ObservableProperty] private string _exportBatchPageInfo = string.Empty;
    [ObservableProperty] private bool _canExportBatchPrev;
    [ObservableProperty] private bool _canExportBatchNext;
    [ObservableProperty] private string _artifactSearchText = string.Empty;
    [ObservableProperty] private int _artifactPageIndex = 1;
    [ObservableProperty] private int _artifactPageSize = 50;
    [ObservableProperty] private int _artifactTotalCount;
    [ObservableProperty] private int _artifactTotalPages = 1;
    [ObservableProperty] private string _artifactPageInfo = string.Empty;
    [ObservableProperty] private bool _canArtifactPrev;
    [ObservableProperty] private bool _canArtifactNext;
    [ObservableProperty] private TestReportArtifact? _selectedArtifact;

    public bool CanExecuteWhileIdle => !IsBusy;

    /// <summary>生成并按计划执行：空闲且无阻塞性前置缺口。</summary>
    public bool CanRunPlan => !IsBusy && !HasPlanBlockingGaps;

    partial void OnIsBusyChanged(bool value)
    {
        NotifyRunRelatedCommandsCanExecuteChanged();
        RunSuiteCommand.NotifyCanExecuteChanged();
        RunPeripheralCommand.NotifyCanExecuteChanged();
        SavePlanCommand.NotifyCanExecuteChanged();
        ExportReportCommand.NotifyCanExecuteChanged();
        ExportSelectedBatchReportCommand.NotifyCanExecuteChanged();
        RefreshCommand.NotifyCanExecuteChanged();
    }

    partial void OnHasPlanBlockingGapsChanged(bool value) => NotifyRunRelatedCommandsCanExecuteChanged();

    private void NotifyRunRelatedCommandsCanExecuteChanged() =>
        RunPlanCommand.NotifyCanExecuteChanged();

    public TestManagementViewModel(
        ITestPlanStore plans,
        ITestSuiteStore suites,
        ITestBatchService batches,
        ITestAnalyticsService analytics,
        ITestReportService reports,
        ILlTestCaseStore cases,
        ILLTestEngine engine,
        ISdkProjectService projects,
        IAppDataService data)
    {
        _plans = plans;
        _suites = suites;
        _batches = batches;
        _analytics = analytics;
        _reports = reports;
        _cases = cases;
        _engine = engine;
        _projects = projects;
        _data = data;
    }

    [RelayCommand(CanExecute = nameof(CanExecuteWhileIdle))]
    public async Task RefreshAsync()
    {
        var project = await _projects.GetCurrentAsync();
        ActiveProjectId = project?.Id;
        if (project is null)
        {
            StatusText = "无 SDK 项目（数据库为空时请先在「SDK 管理」导入或从备份恢复）";
            PeripheralFilters.Clear();
            PeripheralFilters.Add("(全部)");
            ChipFilterOptions.Clear();
            _chipIdsByModel.Clear();
            _chipSdkProjectByModel.Clear();
            SelectedCaseIds.Clear();
            await RefreshPlanReadinessAsync();
            await ReloadPlansAsync();
            await ReloadSuitesAsync();
            await ReloadCasesAsync();
            await ReloadHistoryAsync();
            await ReloadStatsAsync(includeCoverage: false);
            await ReloadFailuresAsync();
            await ReloadExportBatchListAsync();
            await ReloadArtifactsAsync();
            return;
        }

        await ReloadChipOptionsAsync(project.Id);
        await ReloadPeripheralFiltersForPlanChipAsync();
        await RefreshPlanReadinessAsync();

        // Only load the active tab (+ shared plan list used by suite/run actions).
        await ReloadPlansAsync();
        await ReloadSectionAsync(SelectedSection);
        StatusText = HasPlanBlockingGaps
            ? "测试管理已刷新；「生成并按计划执行」前请先处理下方缺少的前置项"
            : "测试管理已刷新（虚拟 MCU 数据）";
    }

    private async Task ReloadChipOptionsAsync(Guid activeProjectId)
    {
        var allChips = await _data.GetChipsAsync();
        var activeProjectChips = allChips.Where(c => c.SdkProjectId == activeProjectId).ToList();

        _chipIdsByModel.Clear();
        _chipSdkProjectByModel.Clear();
        ChipFilterOptions.Clear();

        // One SDK package normally yields one chip family; merge options from every imported project.
        foreach (var group in allChips
                     .Where(c => !string.IsNullOrWhiteSpace(c.ModelName))
                     .GroupBy(c => c.ModelName.Trim(), StringComparer.OrdinalIgnoreCase)
                     .OrderByDescending(g => g.Any(c => c.SdkProjectId == activeProjectId))
                     .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            var preferred = group.FirstOrDefault(c => c.SdkProjectId == activeProjectId) ?? group.First();
            var model = preferred.ModelName.Trim();
            if (_chipIdsByModel.ContainsKey(model)) continue;
            _chipIdsByModel[model] = preferred.Id;
            _chipSdkProjectByModel[model] = preferred.SdkProjectId;
            ChipFilterOptions.Add(model);
        }

        // Keep an existing plan chip visible even if not in current parse set.
        if (!string.IsNullOrWhiteSpace(PlanChip)
            && !ChipFilterOptions.Contains(PlanChip, StringComparer.OrdinalIgnoreCase))
            ChipFilterOptions.Insert(0, PlanChip);

        _suppressPlanChipPeripheralReload = true;
        try
        {
            if (ChipFilterOptions.Count == 0)
            {
                PlanChip = string.Empty;
                return;
            }

            // Prefer current selection; else default to the active SDK project's parsed chip.
            if (string.IsNullOrWhiteSpace(PlanChip)
                || !ChipFilterOptions.Contains(PlanChip, StringComparer.OrdinalIgnoreCase))
            {
                var defaultName = activeProjectChips.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c.ModelName))?.ModelName.Trim();
                PlanChip = !string.IsNullOrWhiteSpace(defaultName) && ChipFilterOptions.Contains(defaultName, StringComparer.OrdinalIgnoreCase)
                    ? defaultName
                    : ChipFilterOptions[0];
            }
        }
        finally
        {
            _suppressPlanChipPeripheralReload = false;
        }
    }

    private Guid? ResolveSelectedChipId()
    {
        if (string.IsNullOrWhiteSpace(PlanChip)) return null;
        return _chipIdsByModel.TryGetValue(PlanChip.Trim(), out var id) ? id : null;
    }

    /// <summary>SDK project for the plan's selected chip (not the globally-active project alone).</summary>
    private Guid? ResolvePlanSdkProjectId()
    {
        if (!string.IsNullOrWhiteSpace(PlanChip)
            && _chipSdkProjectByModel.TryGetValue(PlanChip.Trim(), out var sid))
            return sid;
        return ActiveProjectId;
    }

    /// <summary>Switch working SDK to the chip selected in the test plan.</summary>
    private async Task EnsureActiveProjectMatchesPlanChipAsync()
    {
        var sid = ResolvePlanSdkProjectId();
        if (sid is not Guid target || ActiveProjectId == target)
            return;

        await _projects.SetCurrentAsync(target);
        ActiveProjectId = target;
    }

    /// <summary>按当前「芯片型号」刷新外设范围，排除其它型号外设。</summary>
    private async Task ReloadPeripheralFiltersForPlanChipAsync()
    {
        var keep = NormalizePeripheralFilter(PlanPeripheral);
        PeripheralFilters.Clear();
        PeripheralFilters.Add("(全部)");

        Guid? sdkProjectId = null;
        Guid? chipId = null;
        if (!string.IsNullOrWhiteSpace(PlanChip))
        {
            var key = PlanChip.Trim();
            if (_chipSdkProjectByModel.TryGetValue(key, out var sid))
                sdkProjectId = sid;
            if (_chipIdsByModel.TryGetValue(key, out var cid))
                chipId = cid;
        }

        sdkProjectId ??= ActiveProjectId;
        if (sdkProjectId is Guid pid)
        {
            var list = await _data.GetPeripheralsAsync(pid);
            IEnumerable<Peripheral> scoped = list;
            if (chipId is Guid cid)
                scoped = list.Where(p => p.ChipId is null || p.ChipId == cid);

            foreach (var name in scoped
                         .Select(p => p.Name)
                         .Where(n => !string.IsNullOrWhiteSpace(n))
                         .Distinct(StringComparer.OrdinalIgnoreCase)
                         .OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
                PeripheralFilters.Add(name);
        }

        PlanPeripheral = PeripheralFilters.Contains(keep) ? keep : "(全部)";
    }

    partial void OnPlanChipChanged(string value)
    {
        if (_suppressPlanChipPeripheralReload) return;
        _ = ReloadPeripheralFiltersThenReadinessAsync();
    }

    partial void OnPlanPeripheralChanged(string value)
    {
        if (_suppressPlanChipPeripheralReload) return;
        _ = RefreshPlanReadinessAsync();
    }

    private async Task ReloadPeripheralFiltersThenReadinessAsync()
    {
        try
        {
            await EnsureActiveProjectMatchesPlanChipAsync();
        }
        catch (Exception ex)
        {
            StatusText = $"切换芯片 SDK 失败：{ex.Message}";
        }

        await ReloadPeripheralFiltersForPlanChipAsync();
        await RefreshPlanReadinessAsync();
    }

    partial void OnSelectedSectionChanged(string value) => _ = ReloadSectionAsync(value);

    private async Task ReloadSectionAsync(string section)
    {
        switch (section)
        {
            case "测试计划":
                await ReloadPlansAsync();
                break;
            case "测试套件":
                await ReloadSuitesAsync();
                await ReloadCasesAsync();
                break;
            case "执行历史":
                await ReloadHistoryAsync();
                break;
            case "统计覆盖率":
                await ReloadStatsAsync(includeCoverage: true);
                break;
            case "失败分析":
                await ReloadFailuresAsync();
                break;
            case "报告管理":
                await ReloadExportBatchListAsync();
                await ReloadArtifactsAsync();
                break;
        }
    }

    [RelayCommand(CanExecute = nameof(CanExecuteWhileIdle))]
    private async Task SavePlanAsync()
    {
        if (string.IsNullOrWhiteSpace(PlanName))
        {
            StatusText = "请填写计划名称，或使用「生成并按计划执行」（可自动命名并保留计划）";
            return;
        }

        await SavePlanInnerAsync();
    }

    [RelayCommand]
    private async Task DuplicatePlanAsync()
    {
        if (SelectedPlan is null) return;
        await _plans.DuplicateAsync(SelectedPlan.Id);
        await ReloadPlansAsync();
    }

    [RelayCommand]
    private async Task ArchivePlanAsync()
    {
        if (SelectedPlan is null) return;
        await _plans.ArchiveAsync(SelectedPlan.Id);
        StatusText = $"已归档计划：{SelectedPlan.Name}";
        await ReloadPlansAsync();
    }

    [RelayCommand]
    private async Task RestorePlanAsync()
    {
        if (SelectedPlan is null) return;
        await _plans.RestoreAsync(SelectedPlan.Id);
        StatusText = $"已恢复计划为活动：{SelectedPlan.Name}";
        await ReloadPlansAsync();
    }

    [RelayCommand]
    private async Task SearchPlansAsync()
    {
        PlanPageIndex = 1;
        await ReloadPlansAsync();
    }

    [RelayCommand]
    private async Task PlanPreviousPageAsync()
    {
        if (PlanPageIndex <= 1) return;
        PlanPageIndex--;
        await ReloadPlansAsync();
    }

    [RelayCommand]
    private async Task PlanNextPageAsync()
    {
        if (PlanPageIndex >= PlanTotalPages) return;
        PlanPageIndex++;
        await ReloadPlansAsync();
    }

    partial void OnPlanPageSizeChanged(int value)
    {
        PlanPageIndex = 1;
        _ = ReloadPlansAsync();
    }

    partial void OnSelectedPlanStatusFilterChanged(string value)
    {
        PlanPageIndex = 1;
        _ = ReloadPlansAsync();
    }

    [RelayCommand]
    private async Task SaveSuiteAsync()
    {
        if (ActiveProjectId is not Guid pid || string.IsNullOrWhiteSpace(SuiteName)) return;
        await _suites.UpsertAsync(new TestSuiteEditModel
        {
            Id = SelectedSuite?.Id,
            SdkProjectId = pid,
            TestPlanId = SelectedPlan?.Id,
            Name = SuiteName.Trim(),
            PeripheralName = string.IsNullOrWhiteSpace(SuitePeripheral) || SuitePeripheral == "(全部)"
                ? null
                : SuitePeripheral,
            TestCaseIds = SelectedCaseIds.ToList(),
            Status = "Active"
        });
        StatusText = $"套件已保存（{SelectedCaseIds.Count} 个真实用例）";
        await ReloadSuitesAsync();
    }

    [RelayCommand]
    private void ToggleCaseSelection(LlTestCase? c)
    {
        if (c is null) return;
        if (SelectedCaseIds.Contains(c.Id)) SelectedCaseIds.Remove(c.Id);
        else SelectedCaseIds.Add(c.Id);
        StatusText = $"套件已选 {SelectedCaseIds.Count} 个用例";
    }

    [RelayCommand]
    private async Task SearchAvailableCasesAsync()
    {
        AvailableCasePageIndex = 1;
        await ReloadCasesAsync();
    }

    partial void OnSuitePeripheralChanged(string value)
    {
        AvailableCasePageIndex = 1;
        _ = ReloadCasesAsync();
    }

    partial void OnAvailableCasePageSizeChanged(int value)
    {
        AvailableCasePageIndex = 1;
        _ = ReloadCasesAsync();
    }

    [RelayCommand]
    private async Task AvailableCasePreviousPageAsync()
    {
        if (AvailableCasePageIndex <= 1) return;
        AvailableCasePageIndex--;
        await ReloadCasesAsync();
    }

    [RelayCommand]
    private async Task AvailableCaseNextPageAsync()
    {
        if (AvailableCasePageIndex >= AvailableCaseTotalPages) return;
        AvailableCasePageIndex++;
        await ReloadCasesAsync();
    }

    [RelayCommand]
    private async Task SearchHistoryAsync()
    {
        HistoryPageIndex = 1;
        await ReloadHistoryAsync();
    }

    partial void OnHistoryPageSizeChanged(int value)
    {
        HistoryPageIndex = 1;
        _ = ReloadHistoryAsync();
    }

    [RelayCommand]
    private async Task HistoryPreviousPageAsync()
    {
        if (HistoryPageIndex <= 1) return;
        HistoryPageIndex--;
        await ReloadHistoryAsync();
    }

    [RelayCommand]
    private async Task HistoryNextPageAsync()
    {
        if (HistoryPageIndex >= HistoryTotalPages) return;
        HistoryPageIndex++;
        await ReloadHistoryAsync();
    }

    [RelayCommand]
    private async Task SearchExportBatchesAsync()
    {
        ExportBatchPageIndex = 1;
        await ReloadExportBatchListAsync();
    }

    partial void OnExportBatchPageSizeChanged(int value)
    {
        ExportBatchPageIndex = 1;
        _ = ReloadExportBatchListAsync();
    }

    [RelayCommand]
    private async Task ExportBatchPreviousPageAsync()
    {
        if (ExportBatchPageIndex <= 1) return;
        ExportBatchPageIndex--;
        await ReloadExportBatchListAsync();
    }

    [RelayCommand]
    private async Task ExportBatchNextPageAsync()
    {
        if (ExportBatchPageIndex >= ExportBatchTotalPages) return;
        ExportBatchPageIndex++;
        await ReloadExportBatchListAsync();
    }

    [RelayCommand]
    private async Task DeleteHistorySelectedAsync()
    {
        if (SelectedBatch is null)
        {
            StatusText = "请先在列表中选中一条批次记录";
            return;
        }

        if (string.Equals(SelectedBatch.Status, "Running", StringComparison.OrdinalIgnoreCase))
        {
            StatusText = "该批次正在 Running，无法删除（请先取消或等待结束）";
            return;
        }

        if (!ConfirmDialog.Show(
                "删除执行历史",
                $"确认删除所选批次？\n状态: {SelectedBatch.Status} · 范围: {SelectedBatch.ScopeKind} · 总数: {SelectedBatch.TotalCount}\n不会删除各用例的 LlTestRun 明细。",
                confirmLabel: "删除",
                dangerConfirm: true))
            return;

        var n = await _batches.DeleteManyAsync(new[] { SelectedBatch.Id });
        StatusText = n > 0 ? "已删除所选批次记录" : "未删除（可能为 Running）";
        await ReloadHistoryAsync();
        await ReloadStatsAsync();
        await ReloadFailuresAsync();
    }

    [RelayCommand]
    private async Task DeleteHistoryPageAsync()
    {
        if (ActiveProjectId is null)
        {
            StatusText = "请先选择 SDK 项目";
            return;
        }

        if (History.Count == 0)
        {
            StatusText = "本页无批次记录";
            return;
        }

        var running = History.Count(h =>
            string.Equals(h.Status, "Running", StringComparison.OrdinalIgnoreCase));
        var deletable = History.Count - running;
        if (deletable == 0)
        {
            StatusText = "本页均为 Running 批次，未删除（请取消执行或等待完成）";
            return;
        }

        var note = running > 0
            ? $"（本页 {running} 条 Running 将跳过）"
            : string.Empty;
        if (!ConfirmDialog.Show(
                "删除执行历史",
                $"确认删除本页 {deletable} 条批次记录？{note}\n不会删除各用例的 LlTestRun 明细。",
                confirmLabel: "删除",
                dangerConfirm: true))
            return;

        var n = await _batches.DeleteManyAsync(History.Select(h => h.Id));
        StatusText = n > 0
            ? $"已删除本页 {n} 条批次记录{note}"
            : "未删除任何记录";
        await ReloadHistoryAsync();
        if (SelectedBatch is null)
        {
            await ReloadStatsAsync();
            await ReloadFailuresAsync();
        }
    }

    [RelayCommand]
    private async Task DeleteHistoryAllAsync()
    {
        if (ActiveProjectId is not Guid pid)
        {
            StatusText = "请先选择 SDK 项目";
            return;
        }

        if (HistoryTotalCount == 0)
        {
            StatusText = "当前筛选下无批次记录";
            return;
        }

        var scope = string.IsNullOrWhiteSpace(HistorySearchText)
            ? "当前项目下全部批次"
            : $"当前搜索条件下全部 {HistoryTotalCount} 条批次";
        if (!ConfirmDialog.Show(
                "删除执行历史",
                $"确认删除 {scope}？\n不会删除 LlTestRun 明细。Status=Running 的批次将保留。",
                confirmLabel: "删除全部",
                dangerConfirm: true))
            return;

        var search = string.IsNullOrWhiteSpace(HistorySearchText) ? null : HistorySearchText.Trim();
        var status = NormalizeStatusFilter(SelectedHistoryStatusFilter);
        var n = await _batches.DeleteFilteredAsync(pid, search, statusFilter: status);
        HistoryPageIndex = 1;
        StatusText = $"已删除 {n} 条批次记录（Running 未删）";
        await ReloadHistoryAsync();
        await ReloadStatsAsync();
        await ReloadFailuresAsync();
    }

    [RelayCommand]
    private async Task RunSuiteAsync()
    {
        if (ActiveProjectId is not Guid pid || SelectedSuite is null) return;
        await RunBatchInternalAsync(new TestBatchRunRequest
        {
            SdkProjectId = pid,
            TestSuiteId = SelectedSuite.Id,
            TestPlanId = SelectedPlan?.Id,
            ScopeKind = "Suite",
            ScopeValue = SelectedSuite.Name
        });
    }

    [RelayCommand(CanExecute = nameof(CanRunPlan))]
    private async Task RunPlanAsync()
    {
        try
        {
            await EnsureActiveProjectMatchesPlanChipAsync();
        }
        catch (Exception ex)
        {
            StatusText = $"切换芯片 SDK 失败：{ex.Message}";
            MessageDialog.Show("无法生成/执行", $"所选芯片未能切换到对应 SDK：\n{ex.Message}");
            return;
        }

        if (ResolvePlanSdkProjectId() is not Guid pid)
        {
            StatusText = "请先选择芯片型号（或其对应 SDK）";
            return;
        }

        // Re-check immediately before generate — panel may be stale after navigating away.
        await RefreshPlanReadinessAsync();
        if (HasPlanBlockingGaps)
        {
            var missing = PlanReadinessItems
                .Where(x => !x.IsOk && x.IsBlocking)
                .Select(x => $"· {x.Title}：{x.Detail}\n  → {x.Hint}")
                .ToList();
            var msg =
                "前置检查未通过，已拦截「生成并按计划执行」。\n\n" +
                string.Join("\n", missing) +
                "\n\n请先补齐缺少项后再试。";
            StatusText = "已拦截：请先处理前置检查中的「缺少」项（如寄存器映射）";
            MessageDialog.Show("无法生成/执行", msg);
            return;
        }

        if (HasPlanWarningGaps)
        {
            var warns = PlanReadinessItems
                .Where(x => !x.IsOk && !x.IsBlocking)
                .Select(x => $"· {x.Title}：{x.Detail}")
                .ToList();
            if (!ConfirmDialog.Show(
                    "前置检查有建议项",
                    "下列项未就绪，仍可继续，但生成质量可能很差：\n\n" +
                    string.Join("\n", warns) +
                    "\n\n是否仍要生成并执行？",
                    confirmLabel: "仍要继续",
                    cancelLabel: "先去处理"))
            {
                StatusText = "已取消：请先处理前置检查中的建议项";
                return;
            }
        }

        // Always persist a plan before generate/execute (auto-name when blank).
        EnsurePlanNameForRun();

        IsBusy = true;
        BeginBusyProcess("生成并按计划执行");
        AppendBusyStep("Prepare", "保存测试计划…");
        BusyOverlayText = "正在保存测试计划…";
        BusyStageText = "保存计划";
        try
        {
            var plan = await SavePlanInnerAsync();
            if (plan is null)
            {
                StatusText = "保存测试计划失败";
                AppendBusyStep("Prepare", "保存测试计划失败", failed: true);
                return;
            }

            AppendBusyStep("Prepare", $"计划已保存：{plan.Name}（芯片 SDK 已对齐）");

            var periFilter = NormalizePeripheralFilter(plan.PeripheralFilter ?? PlanPeripheral);
            var targets = IsAllPeripherals(periFilter)
                ? PeripheralFilters.Where(p => !IsAllPeripherals(p) && !string.IsNullOrWhiteSpace(p)).ToList()
                : new List<string> { periFilter! };

            var generatedCountBox = new int[1];
            BusyStageText = "生成用例（并行）";
            // Peripheral-level parallelism only; per-peripheral function gen is also capped (≤4).
            var genDop = Math.Min(
                ClangCompilerService.ResolveCpuParallelism(),
                Math.Max(1, targets.Count));
            AppendBusyStep("Generate",
                targets.Count == 1
                    ? $"并行生成外设 {targets[0]}…"
                    : $"并行生成 {targets.Count} 个外设（{genDop} 线程）…");

            var syncCtx = SynchronizationContext.Current;
            await Parallel.ForEachAsync(
                targets,
                new ParallelOptions { MaxDegreeOfParallelism = genDop },
                async (periLocal, ct) =>
                {
                    void Ui(Action a)
                    {
                        if (syncCtx is null) a();
                        else syncCtx.Post(_ => a(), null);
                    }

                    Ui(() =>
                    {
                        BusyOverlayText = $"正在生成用例：{periLocal}…";
                        StatusText = BusyOverlayText;
                    });

                    var (_, saved) = await _engine
                        .GenerateAndSaveForPeripheralAsync(pid, periLocal, cancellationToken: ct)
                        .ConfigureAwait(false);
                    Interlocked.Add(ref generatedCountBox[0], saved);
                    Ui(() => AppendBusyStep("Generate", $"外设 {periLocal} 生成 {saved} 条用例"));
                }).ConfigureAwait(true);
            var generatedCount = generatedCountBox[0];

            BusyOverlayText = $"已生成 {generatedCount} 条用例，正在并行批量执行…";
            StatusText = BusyOverlayText;
            AppendBusyStep("Generate", $"生成合计 {generatedCount} 条，进入并行批量执行");
            await ReloadCasesAsync();

            await RunBatchInternalAsync(new TestBatchRunRequest
            {
                SdkProjectId = pid,
                TestPlanId = plan.Id,
                ScopeKind = "Plan",
                ScopeValue = IsAllPeripherals(periFilter) ? "(全部)" : periFilter,
                ChipModelName = string.IsNullOrWhiteSpace(PlanChip) ? plan.ChipModelName : PlanChip.Trim(),
                ChipId = ResolveSelectedChipId() ?? plan.ChipId
            }, manageBusyFlag: false);

            await ReloadPlansAsync();
            SelectedPlan = Plans.FirstOrDefault(x => x.Id == plan.Id) ?? SelectedPlan;

            // Keep batch outcome visible (do not hide TotalCount=0 behind a generic "完成").
            var batch = SelectedBatch;
            if (batch is null)
                StatusText = $"计划已保存：{plan.Name}（未拿到批次结果）";
            else if (batch.TotalCount == 0)
                StatusText =
                    $"计划已保存：{plan.Name}；生成 {generatedCount} 条，但批次可执行用例为 0" +
                    $"（外设={batch.ScopeValue ?? periFilter ?? "(全部)"}）。请检查该外设是否已有 Ready 用例。";
            else
                StatusText =
                    $"计划已保存并执行：{plan.Name}；生成 {generatedCount}，" +
                    $"批次 {batch.Status} Total={batch.TotalCount} Passed={batch.PassedCount} Failed={batch.FailedCount}";
        }
        catch (Exception ex)
        {
            StatusText = "按计划执行失败：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
            BusyOverlayText = string.Empty;
            BusyProgressIndeterminate = true;
        }
    }

    /// <summary>
    /// Fill <see cref="PlanName"/> before run/save when blank so the plan is always retained.
    /// </summary>
    private void EnsurePlanNameForRun()
    {
        if (!string.IsNullOrWhiteSpace(PlanName))
        {
            PlanName = PlanName.Trim();
            return;
        }

        if (SelectedPlan is not null && !string.IsNullOrWhiteSpace(SelectedPlan.Name))
        {
            PlanName = SelectedPlan.Name;
            return;
        }

        var peri = NormalizePeripheralFilter(PlanPeripheral);
        var periPart = IsAllPeripherals(peri) ? "全部外设" : peri!;
        var chip = string.IsNullOrWhiteSpace(PlanChip)
            ? (ChipFilterOptions.FirstOrDefault() ?? "未识别芯片")
            : PlanChip.Trim();
        PlanName = $"{chip} · {periPart} · {DateTime.Now:yyyyMMdd-HHmmss}";
    }

    private async Task<TestPlan?> SavePlanInnerAsync()
    {
        await EnsureActiveProjectMatchesPlanChipAsync();
        if (ResolvePlanSdkProjectId() is not Guid pid || string.IsNullOrWhiteSpace(PlanName)) return null;
        var entity = await _plans.UpsertAsync(new TestPlanEditModel
        {
            Id = SelectedPlan?.Id,
            SdkProjectId = pid,
            ChipId = ResolveSelectedChipId() ?? SelectedPlan?.ChipId,
            Name = PlanName.Trim(),
            ChipModelName = string.IsNullOrWhiteSpace(PlanChip) ? null : PlanChip.Trim(),
            PeripheralFilter = NormalizePeripheralFilter(PlanPeripheral) is var p && !IsAllPeripherals(p) ? p : null,
            TestType = PlanTestType,
            SdkVersion = (await _projects.GetByIdAsync(pid))?.Version,
            Status = "Active"
        });
        StatusText = "测试计划已保存";
        await ReloadPlansAsync();
        SelectedPlan = Plans.FirstOrDefault(x => x.Id == entity.Id);
        if (SelectedPlan is null)
        {
            // Prefer explicit select by id; fall back so run path still has a plan handle.
            SelectedPlan = entity;
            if (Plans.All(x => x.Id != entity.Id))
                Plans.Insert(0, entity);
        }

        return SelectedPlan;
    }

    [RelayCommand]
    private async Task RunPeripheralAsync()
    {
        if (ActiveProjectId is not Guid pid) return;

        // Suite peripheral: concrete = that module; "(全部)" = every peripheral.
        var periFilter = NormalizePeripheralFilter(SuitePeripheral);
        var targets = IsAllPeripherals(periFilter)
            ? PeripheralFilters.Where(p => !IsAllPeripherals(p) && !string.IsNullOrWhiteSpace(p)).ToList()
            : new List<string> { periFilter! };

        if (targets.Count == 0)
        {
            StatusText = "没有可执行的外设";
            return;
        }

        if (IsAllPeripherals(periFilter))
        {
            // Run all cases in project (all peripherals).
            await RunBatchInternalAsync(new TestBatchRunRequest
            {
                SdkProjectId = pid,
                ScopeKind = "Plan",
                ScopeValue = "(全部)",
                TestPlanId = SelectedPlan?.Id
            });
            return;
        }

        await RunBatchInternalAsync(new TestBatchRunRequest
        {
            SdkProjectId = pid,
            ScopeKind = "Peripheral",
            ScopeValue = periFilter
        });
    }

    private static TestReportRunScope MapExportRunScope(string? label) => label switch
    {
        "当前选中批次" => TestReportRunScope.SelectedBatchOnly,
        "全项目（全部运行历史）" => TestReportRunScope.ProjectAllRuns,
        "自动（已选批次→该批全部；未选→每用例最新）" or "自动（跟批次选择）" => TestReportRunScope.Auto,
        _ => TestReportRunScope.ProjectLatestPerCase
    };

    private TestReportRunScope ResolveEffectiveExportScope()
    {
        var scope = MapExportRunScope(SelectedExportRunScope);
        return scope == TestReportRunScope.Auto
            ? SelectedBatch is not null ? TestReportRunScope.SelectedBatchOnly : TestReportRunScope.ProjectLatestPerCase
            : scope;
    }

    private void RefreshExportScopeHint()
    {
        var effective = ResolveEffectiveExportScope();
        ExportScopeHint = effective switch
        {
            TestReportRunScope.SelectedBatchOnly when SelectedBatch is not null =>
                $"将导出：{SelectedBatch.ScopeKind} · {SelectedBatch.Status} · 共 {SelectedBatch.TotalCount} 条。",
            TestReportRunScope.SelectedBatchOnly =>
                "请在下表选中一条批次。",
            TestReportRunScope.ProjectAllRuns =>
                "将导出本项目全部历史运行。",
            _ =>
                "未选批次时将导出全项目「每用例最新一次」；要整批导出请选中批次，范围用「当前选中批次」或「自动」。"
        };
        ExportReportCommand.NotifyCanExecuteChanged();
        ExportSelectedBatchReportCommand.NotifyCanExecuteChanged();
    }

    private async Task ReloadExportBatchListAsync()
    {
        ExportBatchRows.Clear();
        if (ActiveProjectId is not Guid pid)
        {
            ExportBatchTotalCount = 0;
            ExportBatchTotalPages = 1;
            ExportBatchPageInfo = "无项目";
            CanExportBatchPrev = false;
            CanExportBatchNext = false;
            RebuildExportBatchTableView();
            return;
        }

        var search = string.IsNullOrWhiteSpace(ExportBatchSearchText) ? null : ExportBatchSearchText.Trim();
        var status = NormalizeStatusFilter(SelectedExportBatchStatusFilter);
        var skip = Math.Max(0, (ExportBatchPageIndex - 1) * ExportBatchPageSize);
        var (list, total) = await _batches.ListHistoryPagedAsync(
            pid, search, skip: skip, take: ExportBatchPageSize, statusFilter: status);
        ExportBatchTotalCount = total;
        ExportBatchTotalPages = Math.Max(1, (int)Math.Ceiling(total / (double)Math.Max(1, ExportBatchPageSize)));
        if (ExportBatchPageIndex > ExportBatchTotalPages) ExportBatchPageIndex = ExportBatchTotalPages;
        if (ExportBatchPageIndex < 1) ExportBatchPageIndex = 1;
        var from = total == 0 ? 0 : skip + 1;
        var to = total == 0 ? 0 : Math.Min(total, skip + list.Count);
        ExportBatchPageInfo = $"共 {total} 条　第 {ExportBatchPageIndex}/{ExportBatchTotalPages} 页　{from}-{to}";
        CanExportBatchPrev = ExportBatchPageIndex > 1;
        CanExportBatchNext = ExportBatchPageIndex < ExportBatchTotalPages;

        foreach (var b in list)
            ExportBatchRows.Add(b);
        RebuildExportBatchTableView();

        var selectedId = SelectedBatch?.Id;
        var onPage = selectedId is Guid sid ? ExportBatchRows.FirstOrDefault(x => x.Id == sid) : null;
        if (onPage is not null)
            SelectedBatch = onPage;
        else if (SelectedBatch is null)
            SelectedBatch = ExportBatchRows.FirstOrDefault();
    }

    private void RebuildExportBatchTableView()
    {
        var cvs = new CollectionViewSource { Source = ExportBatchRows };
        // 不用 DataGrid 行分组（WPF 下表头与单元格易错位）；按类型排序实现视觉上的「分组」。
        cvs.SortDescriptions.Add(new SortDescription(nameof(TestBatchRun.ScopeKind), ListSortDirection.Ascending));
        cvs.SortDescriptions.Add(new SortDescription(nameof(TestBatchRun.StartedAtUtc), ListSortDirection.Descending));
        ExportBatchTableView = cvs.View;
    }

    private bool CanExportReport()
    {
        if (IsBusy || ActiveProjectId is null) return false;
        if (ResolveEffectiveExportScope() == TestReportRunScope.SelectedBatchOnly && SelectedBatch is null)
            return false;
        return true;
    }

    private static string NormalizePeripheralFilter(string? value)
        => string.IsNullOrWhiteSpace(value) || value == "全部" || value == "(全部)"
            ? "(全部)"
            : value.Trim();

    private static bool IsAllPeripherals(string? value)
        => string.IsNullOrWhiteSpace(value) || value == "全部" || value == "(全部)";

    [RelayCommand]
    private Task RetryNonPassedAsync() => RetryFromSelectedBatchAsync("NonPassed", "非通过重跑");

    [RelayCommand]
    private Task RetryAssertionFailedAsync() => RetryFromSelectedBatchAsync("Failed", "仅断言失败");

    [RelayCommand]
    private Task RetryErrorsAsync() => RetryFromSelectedBatchAsync("Error", "仅错误");

    /// <summary>Back-compat alias used by older bindings; same as non-passed retry.</summary>
    [RelayCommand]
    private Task RetryFailedAsync() => RetryNonPassedAsync();

    private async Task RetryFromSelectedBatchAsync(string retryMode, string label)
    {
        if (ActiveProjectId is not Guid pid || SelectedBatch is null)
        {
            StatusText = "请先在执行历史中选中一个批次";
            return;
        }

        if (string.Equals(SelectedBatch.Status, "Running", StringComparison.OrdinalIgnoreCase))
        {
            StatusText = "源批次仍在 Running，无法重跑";
            return;
        }

        var nonPassHint = SelectedBatch.FailedCount
                          + SelectedBatch.ErrorCount
                          + SelectedBatch.SkippedCount
                          + SelectedBatch.TimeoutCount
                          + SelectedBatch.CancelledCount;
        StatusText = $"{label}：源批次 {SelectedBatch.ScopeKind}（非通过合计约 {nonPassHint}，以实际筛选为准）…";

        await RunBatchInternalAsync(new TestBatchRunRequest
        {
            SdkProjectId = pid,
            ScopeKind = "FailedRetry",
            ScopeValue = retryMode,
            RetryMode = retryMode,
            RetryFailedOnly = true,
            SourceBatchRunId = SelectedBatch.Id,
            TestPlanId = SelectedBatch.TestPlanId,
            TestSuiteId = SelectedBatch.TestSuiteId
        });
    }

    [RelayCommand]
    private void CancelBatch()
    {
        try { _batchCts?.Cancel(); } catch { /* ignore */ }
        StatusText = "正在取消批量执行（将中止当前编译/原生进程）…";
        BusyOverlayText = "正在取消…请稍候";
        BusyStageText = "取消中";
        AppendBusyStep("Finish", "用户请求取消，正在中止当前用例/编译…", failed: true);
    }

    [RelayCommand]
    private void OpenBatchLogFolder()
    {
        var dir = SelectedBatch?.LogDirectory;
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
        {
            StatusText = "当前批次没有可用的日志目录（请重新跑一批以生成完整记录）";
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{dir}\"",
                UseShellExecute = true
            });
            StatusText = $"已打开批次日志：{dir}";
        }
        catch (Exception ex)
        {
            StatusText = "打开日志目录失败：" + ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(CanExportReport))]
    private Task ExportReportAsync() => ExportReportCoreAsync(null);

    [RelayCommand(CanExecute = nameof(CanExportSelectedBatchReport))]
    private Task ExportSelectedBatchReportAsync()
    {
        SelectedExportRunScope = "当前选中批次";
        return ExportReportCoreAsync(TestReportRunScope.SelectedBatchOnly);
    }

    private bool CanExportSelectedBatchReport()
        => CanExportReport() && SelectedBatch is not null;

    private async Task ExportReportCoreAsync(TestReportRunScope? forceScope)
    {
        if (ActiveProjectId is not Guid pid) return;
        if (ResolveEffectiveExportScope() == TestReportRunScope.SelectedBatchOnly && SelectedBatch is null)
        {
            StatusText = "请先在「执行历史」选中一条批次。";
            return;
        }
        IsBusy = true;
        BeginBusyProcess("导出测试报告");
        BusyStageText = "导出报告";
        BusyOverlayText = "正在生成报告…";
        BusyPipelineHint = "流程：汇总批次结果 → 渲染报告 → 写出文件";
        try
        {
            var scope = forceScope ?? MapExportRunScope(SelectedExportRunScope);
            var fmt = SelectedReportFormat.ToLowerInvariant() switch
            {
                "pdf" => TestReportFormat.Pdf,
                "excel" or "csv" => TestReportFormat.Excel,
                _ => TestReportFormat.Html
            };
            var effectiveScope = scope == TestReportRunScope.Auto
                ? SelectedBatch is not null ? TestReportRunScope.SelectedBatchOnly : TestReportRunScope.ProjectLatestPerCase
                : scope;
            var title = SelectedBatch is not null && effectiveScope == TestReportRunScope.SelectedBatchOnly
                ? $"批次报告 {Converters.BeijingTime.Format(SelectedBatch.StartedAtUtc)} · {SelectedBatch.TotalCount} 条 · {SelectedBatch.ScopeKind}"
                : $"TAE32 LL Virtual Test — {SelectedPlan?.Name ?? "项目汇总"}";
            var batchId = SelectedBatch?.Id;
            AppendBusyStep("Export", $"格式={SelectedReportFormat}，范围={effectiveScope}");
            var result = await Task.Run(() => _reports.GenerateAsync(new TestReportRequest
            {
                SdkProjectId = pid,
                BatchRunId = batchId,
                RunScope = scope,
                Format = fmt,
                Title = title
            })).ConfigureAwait(true);
            StatusText = result.Message;
            AppendBusyStep("Finish", result.Message, passed: true);
            await ReloadArtifactsAsync();
            if (File.Exists(result.FilePath))
                Process.Start(new ProcessStartInfo { FileName = result.FilePath, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusText = "导出失败：" + ex.Message;
            AppendBusyStep("Finish", StatusText, failed: true);
        }
        finally
        {
            IsBusy = false;
            BusyOverlayText = string.Empty;
            BusyProgressIndeterminate = true;
        }
    }

    [RelayCommand]
    private async Task OpenSourceAsync(FailureAnalysisItem? item)
    {
        item ??= SelectedFailureRow?.Item;
        if (string.IsNullOrWhiteSpace(item?.SourceFile))
        {
            StatusText = "源码路径未知";
            return;
        }

        string? sdkRoot = null;
        if (ActiveProjectId is Guid pid)
            sdkRoot = (await _projects.GetByIdAsync(pid))?.SdkRootPath;

        if (!SdkSourcePathResolver.TryResolve(item.SourceFile, sdkRoot, out var absolutePath))
        {
            StatusText = "源码文件不存在。请确认 SDK 根路径与仓库内 SDKContent 仍有效。路径：" + item.SourceFile;
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo { FileName = absolutePath, UseShellExecute = true });
            StatusText = "已打开 " + absolutePath;
        }
        catch (Exception ex)
        {
            StatusText = "打开失败：" + ex.Message;
            MessageBox.Show(
                "无法打开文件：\n" + absolutePath + "\n\n" + ex.Message,
                "TAE32 LL Virtual Test",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    [RelayCommand]
    private void OpenArtifact(TestReportArtifact? artifact)
    {
        artifact ??= SelectedArtifact;
        if (artifact is null)
        {
            StatusText = "请先选择一条报告记录";
            return;
        }

        var path = artifact.FilePath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            StatusText = "报告文件不存在或路径无效";
            return;
        }

        Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        StatusText = "已打开报告：" + path;
    }

    [RelayCommand]
    private async Task SearchArtifactsAsync()
    {
        ArtifactPageIndex = 1;
        await ReloadArtifactsAsync();
    }

    partial void OnArtifactPageSizeChanged(int value)
    {
        ArtifactPageIndex = 1;
        _ = ReloadArtifactsAsync();
    }

    [RelayCommand]
    private async Task ArtifactPreviousPageAsync()
    {
        if (ArtifactPageIndex <= 1) return;
        ArtifactPageIndex--;
        await ReloadArtifactsAsync();
    }

    [RelayCommand]
    private async Task ArtifactNextPageAsync()
    {
        if (ArtifactPageIndex >= ArtifactTotalPages) return;
        ArtifactPageIndex++;
        await ReloadArtifactsAsync();
    }

    [RelayCommand]
    private async Task DeleteArtifactSelectedAsync()
    {
        if (SelectedArtifact is null)
        {
            StatusText = "请先在列表中选中一条报告";
            return;
        }

        if (!ConfirmDialog.Show(
                "删除报告",
                $"确认删除所选报告？\n{SelectedArtifact.Title}\n{SelectedArtifact.FilePath}",
                confirmLabel: "删除",
                dangerConfirm: true))
            return;

        var n = await _reports.DeleteManyAsync(new[] { SelectedArtifact.Id });
        StatusText = n > 0 ? "已删除所选报告" : "删除失败";
        await ReloadArtifactsAsync();
    }

    [RelayCommand]
    private async Task DeleteArtifactsPageAsync()
    {
        if (ActiveProjectId is null)
        {
            StatusText = "请先选择 SDK 项目";
            return;
        }

        if (Artifacts.Count == 0)
        {
            StatusText = "本页无报告记录";
            return;
        }

        if (!ConfirmDialog.Show(
                "删除报告",
                $"确认删除本页 {Artifacts.Count} 条报告记录及对应磁盘文件？",
                confirmLabel: "删除",
                dangerConfirm: true))
            return;

        var n = await _reports.DeleteManyAsync(Artifacts.Select(a => a.Id));
        StatusText = $"已删除本页 {n} 条报告";
        await ReloadArtifactsAsync();
    }

    [RelayCommand]
    private async Task DeleteArtifactsAllAsync()
    {
        if (ActiveProjectId is not Guid pid)
        {
            StatusText = "请先选择 SDK 项目";
            return;
        }

        if (ArtifactTotalCount == 0)
        {
            StatusText = "当前筛选下无报告";
            return;
        }

        var scope = string.IsNullOrWhiteSpace(ArtifactSearchText)
            ? "当前项目下全部报告"
            : $"当前搜索条件下全部 {ArtifactTotalCount} 条报告";
        if (!ConfirmDialog.Show(
                "删除报告",
                $"确认删除 {scope} 及对应磁盘文件？",
                confirmLabel: "删除全部",
                dangerConfirm: true))
            return;

        var search = string.IsNullOrWhiteSpace(ArtifactSearchText) ? null : ArtifactSearchText.Trim();
        var n = await _reports.DeleteFilteredAsync(pid, search);
        ArtifactPageIndex = 1;
        StatusText = $"已删除 {n} 条报告";
        await ReloadArtifactsAsync();
    }

    partial void OnSelectedPlanChanged(TestPlan? value)
    {
        if (value is null) return;
        PlanName = value.Name;
        var chip = value.ChipModelName;
        if (!string.IsNullOrWhiteSpace(chip)
            && !ChipFilterOptions.Contains(chip, StringComparer.OrdinalIgnoreCase))
            ChipFilterOptions.Insert(0, chip);

        // 先设芯片与外设，再按芯片刷新外设列表（避免异步竞态冲掉计划里的外设）
        _suppressPlanChipPeripheralReload = true;
        try
        {
            PlanChip = !string.IsNullOrWhiteSpace(chip)
                ? chip
                : (ChipFilterOptions.FirstOrDefault() ?? string.Empty);
            PlanPeripheral = NormalizePeripheralFilter(value.PeripheralFilter);
        }
        finally
        {
            _suppressPlanChipPeripheralReload = false;
        }

        PlanTestType = value.TestType ?? "VirtualMcu";
        _ = ReloadPeripheralFiltersThenReadinessAsync();
        _ = ReloadSuitesAsync();
    }

    partial void OnSelectedSuiteChanged(TestSuite? value)
    {
        if (value is null) return;
        SuiteName = value.Name;
        SuitePeripheral = string.IsNullOrWhiteSpace(value.PeripheralName) ? "(全部)" : value.PeripheralName;
        _ = LoadSuiteCaseIdsAsync(value.Id);
    }

    partial void OnSelectedFailureRowChanged(FailurePickItem? value) => _ = LoadFailureDetailAsync(value);

    private async Task LoadFailureDetailAsync(FailurePickItem? value)
    {
        if (value is null)
        {
            FailureDetail = string.Empty;
            return;
        }

        FailureDetail = "加载详情…";
        var v = await _analytics.GetFailureDetailAsync(value.Item.RunId) ?? value.Item;
        value.Item.CompileLogExcerpt = v.CompileLogExcerpt;
        value.Item.AssertionResultsJson = v.AssertionResultsJson;
        value.Item.AccessTraceJson = v.AccessTraceJson;
        value.Item.RelatedRegisters = v.RelatedRegisters;
        value.Item.ExecutionLogExcerpt = v.ExecutionLogExcerpt;
        value.Item.ParametersJson = v.ParametersJson;
        value.Item.InitialRegistersJson = v.InitialRegistersJson;
        value.Item.RegisterWritesSummary = v.RegisterWritesSummary;
        value.Item.StagesJson = v.StagesJson;
        FailureDetail =
            $"用例: {v.CaseName}\n函数: {v.FunctionName}\n源码: {v.SourceFile}\n状态: {v.Status}\n原因: {v.FailureReason}\n寄存器: {v.RelatedRegisters}\n\n"
            + "--- 操作过程（执行阶段） ---\n"
            + (string.IsNullOrWhiteSpace(v.StagesJson) ? "（无）" : v.StagesJson.Trim()) + "\n\n"
            + "--- 执行日志 ---\n"
            + (string.IsNullOrWhiteSpace(v.ExecutionLogExcerpt) ? "（无）" : v.ExecutionLogExcerpt.Trim()) + "\n\n"
            + "--- 编译摘录 ---\n"
            + (string.IsNullOrWhiteSpace(v.CompileLogExcerpt) ? "（无）" : v.CompileLogExcerpt.Trim()) + "\n\n"
            + "--- 断言 ---\n"
            + (string.IsNullOrWhiteSpace(v.AssertionResultsJson) ? "（无）" : v.AssertionResultsJson.Trim()) + "\n\n"
            + "--- 寄存器写入一览 ---\n"
            + (string.IsNullOrWhiteSpace(v.RegisterWritesSummary) ? "（无）" : v.RegisterWritesSummary.Trim()) + "\n\n"
            + "--- 轨迹 ---\n"
            + (string.IsNullOrWhiteSpace(v.AccessTraceJson) ? "（无）" : v.AccessTraceJson.Trim());
    }

    partial void OnIsAllFailuresOnPageSelectedChanged(bool value)
    {
        if (_suppressFailureAllSelectedSync) return;
        foreach (var row in FailureRows)
            row.IsSelected = value;
    }

    [RelayCommand]
    private async Task SearchFailuresAsync()
    {
        FailurePageIndex = 1;
        await ReloadFailuresAsync();
    }

    partial void OnFailurePageSizeChanged(int value)
    {
        FailurePageIndex = 1;
        _ = ReloadFailuresAsync();
    }

    [RelayCommand]
    private async Task FailurePreviousPageAsync()
    {
        if (FailurePageIndex <= 1) return;
        FailurePageIndex--;
        await ReloadFailuresAsync();
    }

    [RelayCommand]
    private async Task FailureNextPageAsync()
    {
        if (FailurePageIndex >= FailureTotalPages) return;
        FailurePageIndex++;
        await ReloadFailuresAsync();
    }

    [RelayCommand]
    private async Task DeleteSelectedFailuresAsync()
    {
        var ids = FailureRows.Where(r => r.IsSelected).Select(r => r.Item.RunId).ToList();
        if (ids.Count == 0 && SelectedFailureRow is not null)
            ids.Add(SelectedFailureRow.Item.RunId);
        if (ids.Count == 0)
        {
            StatusText = "请勾选要删除的失败运行记录";
            return;
        }

        if (!ConfirmDialog.Show(
                "删除运行记录",
                $"确认删除选中的 {ids.Count} 条失败/错误/超时运行记录？（不删除测试用例）",
                confirmLabel: "删除",
                dangerConfirm: true))
            return;

        var n = await _cases.DeleteRunsAsync(ids);
        StatusText = $"已删除 {n} 条运行记录";
        await ReloadFailuresAsync();
        await ReloadStatsAsync();
    }

    [RelayCommand]
    private async Task DeleteFailuresPageAsync()
    {
        if (ActiveProjectId is null)
        {
            StatusText = "请先选择 SDK 项目";
            return;
        }

        if (FailureRows.Count == 0)
        {
            StatusText = "本页无失败记录";
            return;
        }

        if (!ConfirmDialog.Show(
                "删除运行记录",
                $"确认删除本页 {FailureRows.Count} 条失败/错误/超时运行记录？",
                confirmLabel: "删除本页",
                dangerConfirm: true))
            return;

        var n = await _cases.DeleteRunsAsync(FailureRows.Select(r => r.Item.RunId));
        StatusText = $"已删除本页 {n} 条运行记录";
        await ReloadFailuresAsync();
        await ReloadStatsAsync();
    }

    [RelayCommand]
    private async Task DeleteFailuresAllAsync()
    {
        if (ActiveProjectId is not Guid pid)
        {
            StatusText = "请先选择 SDK 项目";
            return;
        }

        if (FailureTotalCount == 0)
        {
            StatusText = "当前筛选下无失败记录";
            return;
        }

        var batchNote = SelectedBatch is null
            ? ""
            : "（限于当前所选批次）";
        var scope = string.IsNullOrWhiteSpace(FailureSearchText)
            ? $"当前条件下全部 {FailureTotalCount} 条失败/错误/超时记录{batchNote}"
            : $"搜索条件下全部 {FailureTotalCount} 条记录{batchNote}";
        if (!ConfirmDialog.Show(
                "删除运行记录",
                $"确认删除 {scope}？\n不删除测试用例本身。",
                confirmLabel: "删除全部",
                dangerConfirm: true))
            return;

        var search = string.IsNullOrWhiteSpace(FailureSearchText) ? null : FailureSearchText.Trim();
        var status = NormalizeStatusFilter(SelectedFailureStatusFilter);
        var n = await _analytics.DeleteFailureRunsFilteredAsync(pid, SelectedBatch?.Id, search, status);
        FailurePageIndex = 1;
        StatusText = $"已删除 {n} 条运行记录";
        await ReloadFailuresAsync();
        await ReloadStatsAsync();
    }

    private async Task LoadSuiteCaseIdsAsync(Guid suiteId)
    {
        SelectedCaseIds.Clear();
        foreach (var id in await _suites.GetCaseIdsAsync(suiteId))
            SelectedCaseIds.Add(id);
    }

    private async Task RunBatchInternalAsync(TestBatchRunRequest request, bool manageBusyFlag = true)
    {
        if (manageBusyFlag)
        {
            IsBusy = true;
            BeginBusyProcess("批量执行（虚拟 MCU）");
            BusyOverlayText = "正在批量执行（虚拟 MCU）…";
        }

        BusyStageText = "批量执行";
        BusyProgressIndeterminate = false;
        ProgressPercent = 0;
        _batchCts = new CancellationTokenSource();
        TestBatchProgress? latest = null;
        var flushScheduled = false;
        void ApplyProgressChrome(TestBatchProgress p)
        {
            // 装载/预热阶段 Completed=0，用不确定进度条；逐条执行用确定进度。
            BusyProgressIndeterminate = p.Stage is "LoadMcu" or "WarmupMacros";
            ProgressPercent = p.Total <= 0
                ? 0
                : p.Stage switch
                {
                    // 正在跑第 N 条时用 N/Total，避免长时间卡在上一档 Completed。
                    "RunCase" => Math.Min(100, (p.Completed + 1) * 100.0 / p.Total),
                    _ => p.Percent
                };

            // Prefer Message (includes "正在执行 k/N") — Completed stays 0 until first case finishes.
            ProgressText = string.IsNullOrWhiteSpace(p.Message)
                ? $"{p.Completed}/{p.Total} {p.CurrentCaseName}"
                : p.Message;
            StatusText = p.Message;
            BusyOverlayText = string.IsNullOrWhiteSpace(p.Message)
                ? $"执行中 {p.Completed}/{p.Total}：{p.CurrentCaseName}"
                : p.Message;
            BusyStageText = p.Stage switch
            {
                "LoadMcu" => "装载虚拟 MCU",
                "WarmupMacros" => "预热宏目录",
                "RunCase" => "逐条执行用例",
                "CaseDone" => "逐条执行用例",
                "Finish" => "汇总结果",
                _ => BusyStageText
            };
        }

        var progress = new Progress<TestBatchProgress>(p =>
        {
            // Every step must hit the process log (do not coalesce away intermediate CaseDone lines).
            var isDetail = string.Equals(p.Stage, "CaseDetail", StringComparison.Ordinal);
            Application.Current.Dispatcher.BeginInvoke(() =>
            {
                AppendBusyStep(
                    string.IsNullOrWhiteSpace(p.Stage) ? "Run" : p.Stage,
                    string.IsNullOrWhiteSpace(p.Message)
                        ? $"{p.Completed}/{p.Total} {p.CurrentCaseName}"
                        : p.Message,
                    failed: IsFailedCaseStatus(p.CaseStatus)
                            || (isDetail && p.Message.Contains("失败", StringComparison.Ordinal)),
                    passed: string.Equals(p.CaseStatus, "Passed", StringComparison.OrdinalIgnoreCase)
                            || (isDetail && (p.Message.Contains("通过", StringComparison.Ordinal)
                                             || p.Message.Contains("编译通过", StringComparison.Ordinal))));
            }, DispatcherPriority.Background);

            // CaseDetail 绝不能覆盖 latest，否则合并刷新时会吃掉 RunCase/CaseDone，进度条永远停在 0。
            if (isDetail) return;

            latest = p;
            if (flushScheduled) return;
            flushScheduled = true;
            Application.Current.Dispatcher.BeginInvoke(() =>
            {
                flushScheduled = false;
                if (latest is not null)
                    ApplyProgressChrome(latest);
            }, DispatcherPriority.Background);
        });
        try
        {
            // Whole batch off UI thread; progress updates marshal via BeginInvoke above.
            var token = _batchCts.Token;
            var batch = await Task.Run(
                    () => _batches.RunAsync(request, progress, token), token)
                .ConfigureAwait(true);
            StatusText = batch.TotalCount == 0 && request.SourceBatchRunId is not null
                ? $"重跑未选中任何用例（模式={request.RetryMode ?? "NonPassed"}）。请确认已选中含非通过结果的源批次。"
                : $"批次完成：{batch.Status} Passed={batch.PassedCount} Failed={batch.FailedCount} Error={batch.ErrorCount}（虚拟环境）";
            if (!string.IsNullOrWhiteSpace(batch.LogDirectory))
            {
                StatusText += $"；完整日志目录：{batch.LogDirectory}";
                AppendBusyStep("Finish", $"完整测试记录已写入：{batch.LogDirectory}");
            }
            AppendBusyStep("Finish", StatusText,
                failed: batch.Status is "Error" or "Cancelled",
                passed: batch.Status == "Completed" && batch.FailedCount == 0 && batch.ErrorCount == 0);
            SelectedBatch = batch;
            await ReloadHistoryAsync();
            if (SelectedSection is "统计覆盖率")
                await ReloadStatsAsync(includeCoverage: true);
            else
                await ReloadStatsAsync(includeCoverage: false);
            if (SelectedSection is "失败分析")
                await ReloadFailuresAsync();
        }
        catch (OperationCanceledException)
        {
            StatusText = "批量执行已取消";
            AppendBusyStep("Finish", StatusText, failed: true);
        }
        catch (Exception ex)
        {
            StatusText = "批量执行失败：" + ex.Message;
            AppendBusyStep("Finish", StatusText, failed: true);
        }
        finally
        {
            if (manageBusyFlag)
            {
                IsBusy = false;
                BusyOverlayText = string.Empty;
                BusyProgressIndeterminate = true;
            }
            _batchCts = null;
        }
    }

    private void BeginBusyProcess(string title)
    {
        BusyProcessLog.Clear();
        BusyProcessText = string.Empty;
        BusyProgressIndeterminate = true;
        ProgressPercent = 0;
        BusyPipelineHint = "流程：保存计划 → 生成用例 → 装载虚拟 MCU → 预热宏 → 逐条执行 → 汇总";
        AppendBusyStep("Prepare", title);
    }

    private void AppendBusyStep(string stage, string detail, bool failed = false, bool passed = false)
    {
        if (string.IsNullOrWhiteSpace(detail)) return;
        // Avoid flooding identical consecutive lines (e.g. rapid CaseDone+RunCase pairs with same text).
        if (BusyProcessLog.Count > 0
            && string.Equals(BusyProcessLog[^1].Detail, detail, StringComparison.Ordinal))
            return;

        // Trim one-at-a-time before Add so ItemsControl never sees a Remove+Add burst
        // that desyncs the container generator (can crash the dispatcher).
        var trimmed = false;
        if (BusyProcessLog.Count >= 200)
        {
            BusyProcessLog.RemoveAt(0);
            trimmed = true;
        }

        var step = new BusyProcessStep(
            DateTime.Now.ToString("HH:mm:ss"),
            stage,
            detail.Trim(),
            failed ? "✕" : (passed ? "✓" : "●"));
        BusyProcessLog.Add(step);

        // 仅供「复制日志」；界面 TextBox 由 Page 对集合做 AppendText，不走 Text Binding。
        var line = $"{step.Time} {step.Marker} {step.Detail}";
        if (trimmed || string.IsNullOrEmpty(BusyProcessText))
        {
            BusyProcessText = string.Join(
                Environment.NewLine,
                BusyProcessLog.Select(s => $"{s.Time} {s.Marker} {s.Detail}"));
        }
        else
        {
            BusyProcessText += Environment.NewLine + line;
        }
    }

    [RelayCommand]
    private void CopyBusyLog()
    {
        var text = string.IsNullOrWhiteSpace(BusyProcessText)
            ? string.Join(Environment.NewLine, BusyProcessLog.Select(s => $"{s.Time} {s.Marker} {s.Detail}"))
            : BusyProcessText;
        if (string.IsNullOrWhiteSpace(text)) return;
        try
        {
            Clipboard.SetText(text);
            StatusText = "已复制流程日志";
        }
        catch (Exception ex)
        {
            StatusText = "复制失败：" + ex.Message;
        }
    }

    private static bool IsFailedCaseStatus(string? status) =>
        status is not null
        && status is not "Passed" and not "Skipped"
        && !string.IsNullOrWhiteSpace(status);

    private async Task ReloadPlansAsync()
    {
        if (ActiveProjectId is not Guid pid)
        {
            Plans.Clear();
            PlanTotalCount = 0;
            PlanTotalPages = 1;
            PlanPageInfo = "无项目";
            CanPlanPrev = false;
            CanPlanNext = false;
            return;
        }

        var search = string.IsNullOrWhiteSpace(PlanSearchText) ? null : PlanSearchText.Trim();
        var status = SelectedPlanStatusFilter switch
        {
            "仅活动" => "Active",
            "仅归档" => "Archived",
            _ => null // 全部状态：含历史归档
        };
        var skip = Math.Max(0, (PlanPageIndex - 1) * PlanPageSize);
        var (list, total) = await _plans.ListPagedAsync(pid, search, status, skip, PlanPageSize);
        PlanTotalCount = total;
        PlanTotalPages = Math.Max(1, (int)Math.Ceiling(total / (double)Math.Max(1, PlanPageSize)));
        if (PlanPageIndex > PlanTotalPages) PlanPageIndex = PlanTotalPages;
        if (PlanPageIndex < 1) PlanPageIndex = 1;
        var from = total == 0 ? 0 : skip + 1;
        var to = total == 0 ? 0 : Math.Min(total, skip + list.Count);
        PlanPageInfo = $"共 {total} 条　第 {PlanPageIndex}/{PlanTotalPages} 页　{from}-{to}";
        CanPlanPrev = PlanPageIndex > 1;
        CanPlanNext = PlanPageIndex < PlanTotalPages;

        var selectedId = SelectedPlan?.Id;
        Plans.Clear();
        foreach (var p in list)
            Plans.Add(p);
        SelectedPlan = Plans.FirstOrDefault(x => x.Id == selectedId) ?? Plans.FirstOrDefault();
    }

    private async Task ReloadSuitesAsync()
    {
        if (ActiveProjectId is not Guid pid)
        {
            Suites.Clear();
            SelectedSuite = null;
            return;
        }
        Suites.Clear();
        foreach (var s in await _suites.ListAsync(pid, SelectedPlan?.Id))
            Suites.Add(s);
        SelectedSuite ??= Suites.FirstOrDefault();
    }

    private async Task ReloadCasesAsync()
    {
        if (ActiveProjectId is not Guid pid)
        {
            AvailableCases.Clear();
            AvailableCaseTotalCount = 0;
            AvailableCaseTotalPages = 1;
            AvailableCasePageInfo = "无项目";
            CanAvailableCasePrev = false;
            CanAvailableCaseNext = false;
            return;
        }

        var peri = string.IsNullOrWhiteSpace(SuitePeripheral) || SuitePeripheral == "(全部)" ? null : SuitePeripheral;
        var search = string.IsNullOrWhiteSpace(AvailableCaseSearchText) ? null : AvailableCaseSearchText.Trim();
        var status = NormalizeStatusFilter(SelectedAvailableCaseStatusFilter);
        var skip = Math.Max(0, (AvailableCasePageIndex - 1) * AvailableCasePageSize);
        var (list, total) = await _cases.ListPagedAsync(pid, peri, search, skip, AvailableCasePageSize, status);
        AvailableCaseTotalCount = total;
        AvailableCaseTotalPages = Math.Max(1, (int)Math.Ceiling(total / (double)Math.Max(1, AvailableCasePageSize)));
        if (AvailableCasePageIndex > AvailableCaseTotalPages) AvailableCasePageIndex = AvailableCaseTotalPages;
        if (AvailableCasePageIndex < 1) AvailableCasePageIndex = 1;
        var from = total == 0 ? 0 : skip + 1;
        var to = total == 0 ? 0 : Math.Min(total, skip + list.Count);
        AvailableCasePageInfo = $"共 {total} 条　第 {AvailableCasePageIndex}/{AvailableCaseTotalPages} 页　{from}-{to}";
        CanAvailableCasePrev = AvailableCasePageIndex > 1;
        CanAvailableCaseNext = AvailableCasePageIndex < AvailableCaseTotalPages;

        AvailableCases.Clear();
        foreach (var c in list)
            AvailableCases.Add(c);
    }

    private async Task ReloadHistoryAsync()
    {
        if (ActiveProjectId is not Guid pid)
        {
            History.Clear();
            HistoryTotalCount = 0;
            HistoryTotalPages = 1;
            HistoryPageInfo = "无项目";
            CanHistoryPrev = false;
            CanHistoryNext = false;
            return;
        }

        var search = string.IsNullOrWhiteSpace(HistorySearchText) ? null : HistorySearchText.Trim();
        var status = NormalizeStatusFilter(SelectedHistoryStatusFilter);
        var skip = Math.Max(0, (HistoryPageIndex - 1) * HistoryPageSize);
        var (list, total) = await _batches.ListHistoryPagedAsync(
            pid, search, skip: skip, take: HistoryPageSize, statusFilter: status);
        HistoryTotalCount = total;
        HistoryTotalPages = Math.Max(1, (int)Math.Ceiling(total / (double)Math.Max(1, HistoryPageSize)));
        if (HistoryPageIndex > HistoryTotalPages) HistoryPageIndex = HistoryTotalPages;
        if (HistoryPageIndex < 1) HistoryPageIndex = 1;
        var from = total == 0 ? 0 : skip + 1;
        var to = total == 0 ? 0 : Math.Min(total, skip + list.Count);
        HistoryPageInfo = $"共 {total} 条　第 {HistoryPageIndex}/{HistoryTotalPages} 页　{from}-{to}";
        CanHistoryPrev = HistoryPageIndex > 1;
        CanHistoryNext = HistoryPageIndex < HistoryTotalPages;

        var selectedId = SelectedBatch?.Id;
        History.Clear();
        foreach (var h in list)
            History.Add(h);
        SelectedBatch = History.FirstOrDefault(x => x.Id == selectedId) ?? History.FirstOrDefault();
        RefreshExportScopeHint();
    }

    partial void OnSelectedBatchChanged(TestBatchRun? value)
    {
        FailurePageIndex = 1;
        RefreshExportScopeHint();
        // Only refresh data needed by the current tab (avoid coverage + failures on every selection).
        if (SelectedSection is "统计覆盖率")
            _ = ReloadStatsAsync(includeCoverage: true);
        else if (SelectedSection is "失败分析")
            _ = ReloadFailuresAsync();
        else if (SelectedSection is "执行历史")
            _ = ReloadStatsAsync(includeCoverage: false);
    }

    partial void OnSelectedExportRunScopeChanged(string value) => RefreshExportScopeHint();

    private async Task ReloadStatsAsync(bool includeCoverage = true)
    {
        if (ActiveProjectId is not Guid pid) return;
        var s = await _analytics.GetStatisticsAsync(pid, SelectedBatch?.Id);
        Statistics = s;
        StatsScopeHint = SelectedBatch is null
            ? "全项目累计"
            : $"所选批次 · {SelectedBatch.Status} · {SelectedBatch.ScopeKind}";

        if (!includeCoverage) return;

        var c = await _analytics.GetCoverageAsync(pid);
        Coverage = c;
        CoverageNotes = c.Notes ?? string.Empty;
        FunctionCoverageText = Pct(c.FunctionCoveragePercent);
        PeripheralCoverageText = Pct(c.PeripheralCoveragePercent);
        RegisterCoverageText = Pct(c.RegisterAccessCoveragePercent);
        BitFieldCoverageText = Pct(c.BitFieldCoveragePercent);
        CaseCoverageText = Pct(c.CaseCoveragePercent);
    }

    private async Task ReloadFailuresAsync()
    {
        if (ActiveProjectId is not Guid pid)
        {
            FailureRows.Clear();
            FailureTotalCount = 0;
            FailureTotalPages = 1;
            FailurePageInfo = "无项目";
            CanFailurePrev = false;
            CanFailureNext = false;
            return;
        }

        var search = string.IsNullOrWhiteSpace(FailureSearchText) ? null : FailureSearchText.Trim();
        var status = NormalizeStatusFilter(SelectedFailureStatusFilter);
        var skip = Math.Max(0, (FailurePageIndex - 1) * FailurePageSize);
        var (list, total) = await _analytics.GetFailuresPagedAsync(
            pid, SelectedBatch?.Id, search, skip, FailurePageSize, status);
        FailureTotalCount = total;
        FailureTotalPages = Math.Max(1, (int)Math.Ceiling(total / (double)Math.Max(1, FailurePageSize)));
        if (FailurePageIndex > FailureTotalPages) FailurePageIndex = FailureTotalPages;
        if (FailurePageIndex < 1) FailurePageIndex = 1;
        var from = total == 0 ? 0 : skip + 1;
        var to = total == 0 ? 0 : Math.Min(total, skip + list.Count);
        FailurePageInfo = $"共 {total} 条　第 {FailurePageIndex}/{FailureTotalPages} 页　{from}-{to}";
        CanFailurePrev = FailurePageIndex > 1;
        CanFailureNext = FailurePageIndex < FailureTotalPages;

        var selectedRunId = SelectedFailureRow?.Item.RunId;
        FailureRows.Clear();
        foreach (var f in list)
        {
            var row = new FailurePickItem(f);
            row.SelectionChanged += _ => RefreshFailureSelectionUi();
            FailureRows.Add(row);
        }

        SelectedFailureRow = FailureRows.FirstOrDefault(x => x.Item.RunId == selectedRunId) ?? FailureRows.FirstOrDefault();
        RefreshFailureSelectionUi();
    }

    private void RefreshFailureSelectionUi()
    {
        _suppressFailureAllSelectedSync = true;
        IsAllFailuresOnPageSelected = FailureRows.Count > 0 && FailureRows.All(r => r.IsSelected);
        _suppressFailureAllSelectedSync = false;
    }

    private async Task ReloadArtifactsAsync()
    {
        if (ActiveProjectId is not Guid pid)
        {
            Artifacts.Clear();
            ArtifactTotalCount = 0;
            ArtifactTotalPages = 1;
            ArtifactPageInfo = "无项目";
            CanArtifactPrev = false;
            CanArtifactNext = false;
            return;
        }

        var search = string.IsNullOrWhiteSpace(ArtifactSearchText) ? null : ArtifactSearchText.Trim();
        var skip = Math.Max(0, (ArtifactPageIndex - 1) * ArtifactPageSize);
        var (list, total) = await _reports.ListArtifactsPagedAsync(pid, search, skip, ArtifactPageSize);
        ArtifactTotalCount = total;
        ArtifactTotalPages = Math.Max(1, (int)Math.Ceiling(total / (double)Math.Max(1, ArtifactPageSize)));
        if (ArtifactPageIndex > ArtifactTotalPages) ArtifactPageIndex = ArtifactTotalPages;
        if (ArtifactPageIndex < 1) ArtifactPageIndex = 1;
        var from = total == 0 ? 0 : skip + 1;
        var to = total == 0 ? 0 : Math.Min(total, skip + list.Count);
        ArtifactPageInfo = $"共 {total} 条　第 {ArtifactPageIndex}/{ArtifactTotalPages} 页　{from}-{to}";
        CanArtifactPrev = ArtifactPageIndex > 1;
        CanArtifactNext = ArtifactPageIndex < ArtifactTotalPages;

        var selectedId = SelectedArtifact?.Id;
        Artifacts.Clear();
        foreach (var a in list)
            Artifacts.Add(a);
        SelectedArtifact = Artifacts.FirstOrDefault(x => x.Id == selectedId) ?? Artifacts.FirstOrDefault();
    }

    private static string Pct(double? v) => v is null ? "N/A" : $"{v:F1}%";

    private static string? NormalizeStatusFilter(string? selected) =>
        string.IsNullOrWhiteSpace(selected) || selected == "全部状态" ? null : selected.Trim();

    partial void OnSelectedAvailableCaseStatusFilterChanged(string value)
    {
        AvailableCasePageIndex = 1;
        _ = ReloadCasesAsync();
    }

    partial void OnSelectedHistoryStatusFilterChanged(string value)
    {
        HistoryPageIndex = 1;
        _ = ReloadHistoryAsync();
    }

    partial void OnSelectedExportBatchStatusFilterChanged(string value)
    {
        ExportBatchPageIndex = 1;
        _ = ReloadExportBatchListAsync();
    }

    partial void OnSelectedFailureStatusFilterChanged(string value)
    {
        FailurePageIndex = 1;
        _ = ReloadFailuresAsync();
    }

    [RelayCommand]
    private Task CheckPlanReadinessAsync() => RefreshPlanReadinessAsync();

    /// <summary>
    /// 按当前芯片/外设范围刷新「生成并按计划执行」前置清单，把缺少项直接列在测试计划页。
    /// </summary>
    private async Task RefreshPlanReadinessAsync()
    {
        PlanReadinessItems.Clear();
        var periFilter = NormalizePeripheralFilter(PlanPeripheral);
        var periScope = IsAllPeripherals(periFilter) ? null : periFilter;
        var periLabel = IsAllPeripherals(periFilter) ? "全部外设" : periFilter!;
        var chipLabel = string.IsNullOrWhiteSpace(PlanChip) ? "（未选）" : PlanChip.Trim();

        if (ResolvePlanSdkProjectId() is not Guid pid)
        {
            PlanReadinessItems.Add(new PlanReadinessItem(
                "SDK 项目",
                false,
                isBlocking: true,
                "尚未激活 SDK 项目",
                "请到「SDK 管理」导入/激活 SDK 后再回来。"));
            PlanReadinessItems.Add(new PlanReadinessItem(
                "芯片型号",
                false,
                isBlocking: true,
                "无可用芯片",
                "导入 SDK 扫描结果后会出现芯片型号。"));
            PlanReadinessItems.Add(new PlanReadinessItem(
                "外设列表",
                false,
                isBlocking: true,
                "无外设",
                "请在「SDK 管理」完成扫描导入。"));
            PlanReadinessItems.Add(new PlanReadinessItem(
                "Clang 编译器",
                false,
                isBlocking: true,
                "未检查",
                "请到「自动化测试」→「获取内置」Clang。"));
            HasPlanBlockingGaps = true;
            HasPlanWarningGaps = false;
            PlanReadinessSummary = "缺少 SDK 项目：无法生成/执行。请先到「SDK 管理」。";
            return;
        }

        // 1) SDK
        var project = await _projects.GetByIdAsync(pid);
        var sdkOk = project is not null;
        PlanReadinessItems.Add(new PlanReadinessItem(
            "SDK 项目",
            sdkOk,
            isBlocking: true,
            sdkOk ? $"{project!.Name} · {project.Version ?? "—"}" : "项目记录缺失",
            "请到「SDK 管理」重新导入或激活。"));

        // 2) Chip
        var chipOk = !string.IsNullOrWhiteSpace(PlanChip) && ChipFilterOptions.Count > 0;
        PlanReadinessItems.Add(new PlanReadinessItem(
            "芯片型号",
            chipOk,
            isBlocking: true,
            chipOk ? chipLabel : "未选择或未解析到芯片",
            "请在「芯片管理」确认，或回「SDK 管理」重新扫描导入。"));

        // 3) Peripherals
        var periCount = PeripheralFilters.Count(p => !IsAllPeripherals(p));
        var periOk = periCount > 0 && (!IsAllPeripherals(periFilter) || periCount > 0);
        if (!IsAllPeripherals(periFilter) && !PeripheralFilters.Contains(periFilter!))
            periOk = false;
        PlanReadinessItems.Add(new PlanReadinessItem(
            "外设范围",
            periOk,
            isBlocking: true,
            periOk
                ? (IsAllPeripherals(periFilter) ? $"共 {periCount} 个外设（将全部生成）" : $"{periLabel}（当前芯片下）")
                : (periCount == 0 ? "当前芯片下无外设" : $"外设「{periLabel}」不在列表中"),
            "请到「外设管理」核对模块；或改选「(全部)」/有效外设名。"));

        // 4) Inline LL functions in scope
        var chipName = string.IsNullOrWhiteSpace(PlanChip) ? null : PlanChip.Trim();
        var inlineCount = await _data.CountFunctionsAsync(
            pid, peripheralName: periScope, chipName: chipName, form: "inline_definition");
        // Fallback without chipName if chip tagging is incomplete on older imports.
        if (inlineCount == 0 && chipName is not null)
            inlineCount = await _data.CountFunctionsAsync(
                pid, peripheralName: periScope, form: "inline_definition");
        var inlineOk = inlineCount > 0;
        PlanReadinessItems.Add(new PlanReadinessItem(
            "LL inline 函数",
            inlineOk,
            isBlocking: true,
            inlineOk ? $"范围内 {inlineCount} 个（生成原料）" : $"范围内 0 个（{chipLabel} / {periLabel}）",
            "请到「LL 函数库」确认该芯片/外设是否有 inline 定义；若列表为空请回「SDK 管理」重新导入。"));

        // 5) Deep parse (warning — generator may still work, quality drops)
        var parsedSuccess = await _data.CountFunctionsAsync(
            pid, peripheralName: periScope, chipName: chipName, form: "inline_definition",
            parseStatus: nameof(LlParseStatus.Success));
        var parsedPartial = await _data.CountFunctionsAsync(
            pid, peripheralName: periScope, chipName: chipName, form: "inline_definition",
            parseStatus: nameof(LlParseStatus.Partial));
        if (parsedSuccess + parsedPartial == 0 && chipName is not null)
        {
            parsedSuccess = await _data.CountFunctionsAsync(
                pid, peripheralName: periScope, form: "inline_definition",
                parseStatus: nameof(LlParseStatus.Success));
            parsedPartial = await _data.CountFunctionsAsync(
                pid, peripheralName: periScope, form: "inline_definition",
                parseStatus: nameof(LlParseStatus.Partial));
        }
        var parsedCount = parsedSuccess + parsedPartial;
        var parseOk = parsedCount > 0;
        PlanReadinessItems.Add(new PlanReadinessItem(
            "LL 深度解析",
            parseOk,
            isBlocking: false,
            parseOk
                ? $"已解析 {parsedCount}/{Math.Max(inlineCount, parsedCount)}（Success+Partial）"
                : "范围内尚未深度解析",
            "请到「LL 函数库」执行深度解析，否则生成用例质量会很差甚至为 0。"));

        // 6) Registers (needed by virtual MCU)
        Guid? chipId = ResolveSelectedChipId();
        var registerCount = await _data.CountRegistersAsync(pid, chipId: chipId, hideReserved: true);
        if (registerCount == 0 && chipId is not null)
            registerCount = await _data.CountRegistersAsync(pid, hideReserved: true);
        var regOk = registerCount > 0;
        PlanReadinessItems.Add(new PlanReadinessItem(
            "寄存器映射",
            regOk,
            isBlocking: true,
            regOk ? $"已解析约 {registerCount} 个寄存器" : "尚未解析寄存器",
            "请到「寄存器管理」对当前芯片执行解析；虚拟 MCU 依赖寄存器映射才能执行。"));

        // 7) Clang
        var clangOk = false;
        var clangDetail = "未检查";
        try
        {
            var env = await _engine.CheckCompilerAsync(pid);
            clangOk = env.ClangFound;
            clangDetail = clangOk
                ? (string.IsNullOrWhiteSpace(env.ClangVersion) ? "已找到 clang" : env.ClangVersion!)
                : (env.Missing.Count > 0 ? string.Join("；", env.Missing.Take(3)) : (env.Summary ?? "未找到 clang"));
        }
        catch (Exception ex)
        {
            clangDetail = "检查失败：" + ex.Message;
        }

        PlanReadinessItems.Add(new PlanReadinessItem(
            "Clang 编译器",
            clangOk,
            isBlocking: true,
            clangDetail,
            "请到「自动化测试」→「获取内置」Clang（或配置本机 clang.exe），否则批量执行会编译失败。"));

        HasPlanBlockingGaps = PlanReadinessItems.Any(x => !x.IsOk && x.IsBlocking);
        HasPlanWarningGaps = PlanReadinessItems.Any(x => !x.IsOk && !x.IsBlocking);
        if (!HasPlanBlockingGaps && !HasPlanWarningGaps)
        {
            PlanReadinessSummary =
                $"前置齐全：{chipLabel} / {periLabel}，可直接「生成并按计划执行」。";
        }
        else if (HasPlanBlockingGaps)
        {
            var missing = PlanReadinessItems.Where(x => !x.IsOk && x.IsBlocking).Select(x => x.Title);
            PlanReadinessSummary = "还缺：" + string.Join("、", missing) + "（点「生成并按计划执行」也会拦截并提示）";
        }
        else
        {
            var missing = PlanReadinessItems.Where(x => !x.IsOk).Select(x => x.Title);
            PlanReadinessSummary = "可继续，但建议先处理：" + string.Join("、", missing);
        }
    }
}

public sealed class PlanReadinessItem
{
    public PlanReadinessItem(string title, bool isOk, bool isBlocking, string detail, string hint)
    {
        Title = title;
        IsOk = isOk;
        IsBlocking = isBlocking;
        Detail = detail;
        Hint = hint;
        StatusMark = isOk ? "✓" : (isBlocking ? "✕" : "!");
        StatusLabel = isOk ? "就绪" : (isBlocking ? "缺少" : "建议");
    }

    public string Title { get; }
    public bool IsOk { get; }
    public bool IsBlocking { get; }
    public string Detail { get; }
    public string Hint { get; }
    public string StatusMark { get; }
    public string StatusLabel { get; }
}

public sealed class FailurePickItem : ObservableObject
{
    private bool _isSelected;

    public FailurePickItem(FailureAnalysisItem item) => Item = item;

    public FailureAnalysisItem Item { get; }
    public string CaseName => Item.CaseName;
    public string FunctionName => Item.FunctionName;
    public string Status => Item.Status;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value))
                SelectionChanged?.Invoke(this);
        }
    }

    public event Action<FailurePickItem>? SelectionChanged;
}

/// <summary>忙碌遮罩流程日志的一行。</summary>
public sealed record BusyProcessStep(string Time, string Stage, string Detail, string Marker);
