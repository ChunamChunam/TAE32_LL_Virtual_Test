using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TAE32.LLVirtualTest.App.ViewModels.Pages;

public partial class DashboardViewModel : ObservableObject
{
    private readonly IAppDataService _data;

    [ObservableProperty] private int _sdkProjectCount;
    [ObservableProperty] private int _chipCount;
    [ObservableProperty] private int _peripheralCount;
    [ObservableProperty] private int _llFunctionCount;
    [ObservableProperty] private int _inlineFunctionCount;
    [ObservableProperty] private string _scanStatusText = "加载中…";
    [ObservableProperty] private string _lastImportText = "—";
    [ObservableProperty] private string _peripheralOverviewHint = "外设 Inline 函数规模（来自已导入 SQLite）";

    public ObservableCollection<DashboardPeripheralRow> PeripheralOverview { get; } = new();

    public DashboardViewModel(IAppDataService data) => _data = data;

    [RelayCommand]
    public async Task RefreshAsync()
    {
        var s = await _data.GetDashboardStatsAsync();
        SdkProjectCount = s.SdkProjectCount;
        ChipCount = s.ChipCount;
        PeripheralCount = s.PeripheralCount;
        LlFunctionCount = s.LlFunctionCount;
        InlineFunctionCount = s.InlineFunctionCount;
        ScanStatusText = s.ScanStatusText;
        LastImportText = s.LastImportedAtUtc is DateTime t
            ? Converters.BeijingTime.Format(t)
            : "尚未导入";

        await ReloadPeripheralOverviewAsync();
    }

    private async Task ReloadPeripheralOverviewAsync()
    {
        PeripheralOverview.Clear();
        var list = await _data.GetPeripheralsAsync();
        if (list.Count == 0)
        {
            PeripheralOverviewHint = "暂无外设数据，请先在 SDK 管理中扫描并导入";
            return;
        }

        var maxInline = Math.Max(1, list.Max(x => x.InlineFunctionCount));
        const double maxBar = 160;
        var index = 1;
        foreach (var p in list.OrderByDescending(x => x.InlineFunctionCount).ThenBy(x => x.Name))
        {
            PeripheralOverview.Add(new DashboardPeripheralRow
            {
                Index = index++,
                Name = p.Name,
                ChipName = p.Chip?.ModelName ?? "—",
                InlineFunctionCount = p.InlineFunctionCount,
                AllFormsFunctionCount = p.AllFormsFunctionCount ?? 0,
                BarWidth = Math.Max(4, maxBar * p.InlineFunctionCount / maxInline)
            });
        }

        PeripheralOverviewHint = $"外设 Inline 函数规模 · 共 {list.Count} 个模块（按 Inline 数量降序）";
    }

    public sealed class DashboardPeripheralRow
    {
        public int Index { get; set; }
        public string Name { get; set; } = "";
        public string ChipName { get; set; } = "";
        public int InlineFunctionCount { get; set; }
        public int AllFormsFunctionCount { get; set; }
        public double BarWidth { get; set; }
    }
}
