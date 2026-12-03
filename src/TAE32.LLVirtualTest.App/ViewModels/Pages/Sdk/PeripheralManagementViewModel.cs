using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TAE32.LLVirtualTest.App.ViewModels.Pages;

public partial class PeripheralManagementViewModel : ObservableObject
{
    private readonly IAppDataService _data;
    private readonly List<PeripheralRow> _all = new();

    public ObservableCollection<PeripheralRow> Items { get; } = new();
    public ObservableCollection<string> ChipFilterOptions { get; } = new() { "全部芯片" };

    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private string _selectedChipFilter = "全部芯片";

    public PeripheralManagementViewModel(IAppDataService data) => _data = data;

    [RelayCommand]
    public async Task RefreshAsync()
    {
        _all.Clear();
        var list = await _data.GetPeripheralsAsync();
        foreach (var p in list)
        {
            _all.Add(new PeripheralRow
            {
                DiscoverySerial = p.SerialNumber,
                Name = p.Name,
                ChipName = p.Chip?.ModelName ?? "—",
                InlineFunctionCount = p.InlineFunctionCount,
                RelatedFiles = p.RelatedFilesJson ?? "尚未解析",
                DetectionStatus = p.DetectionStatus ?? "—",
                Confidence = p.Confidence ?? "—"
            });
        }

        RebuildChipFilters();
        ApplyFilter();
    }

    [RelayCommand]
    private void Search() => ApplyFilter();

    partial void OnSelectedChipFilterChanged(string value) => ApplyFilter();

    private void RebuildChipFilters()
    {
        var keep = SelectedChipFilter;
        ChipFilterOptions.Clear();
        ChipFilterOptions.Add("全部芯片");
        foreach (var c in _all.Select(x => x.ChipName).Where(x => !string.IsNullOrWhiteSpace(x) && x != "—").Distinct().OrderBy(x => x))
            ChipFilterOptions.Add(c);
        SelectedChipFilter = ChipFilterOptions.Contains(keep) ? keep : "全部芯片";
    }

    private void ApplyFilter()
    {
        Items.Clear();
        var term = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim();
        var chip = string.IsNullOrWhiteSpace(SelectedChipFilter) || SelectedChipFilter == "全部芯片"
            ? null
            : SelectedChipFilter;
        IEnumerable<PeripheralRow> q = _all;
        if (chip is not null)
            q = q.Where(row => string.Equals(row.ChipName, chip, StringComparison.OrdinalIgnoreCase));
        if (term is not null)
        {
            q = q.Where(row =>
                row.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || row.DetectionStatus.Contains(term, StringComparison.OrdinalIgnoreCase)
                || row.RelatedFiles.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        // List 序号 = current filtered row index (1..N). Discovery serial is per-chip and can repeat.
        var index = 1;
        foreach (var row in q
                     .OrderBy(r => r.ChipName, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(r => r.DiscoverySerial ?? int.MaxValue)
                     .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase))
        {
            row.Index = index++;
            Items.Add(row);
        }
    }

    public sealed class PeripheralRow
    {
        /// <summary>Display 序号 in the current filtered list (unique, contiguous).</summary>
        public int Index { get; set; }

        /// <summary>Per-chip discovery serial from scan JSON (may repeat across chips).</summary>
        public int? DiscoverySerial { get; set; }

        public string Name { get; set; } = "";
        public string ChipName { get; set; } = "";
        public int InlineFunctionCount { get; set; }
        public string RelatedFiles { get; set; } = "";
        public string DetectionStatus { get; set; } = "";
        public string Confidence { get; set; } = "";
    }
}
