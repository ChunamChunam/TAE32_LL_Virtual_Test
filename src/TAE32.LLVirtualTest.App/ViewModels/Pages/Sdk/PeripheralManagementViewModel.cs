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
                SerialNumber = p.SerialNumber?.ToString() ?? "—",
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
        foreach (var row in _all)
        {
            if (chip is not null && !string.Equals(row.ChipName, chip, StringComparison.OrdinalIgnoreCase))
                continue;
            if (term is not null
                && !row.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                && !row.DetectionStatus.Contains(term, StringComparison.OrdinalIgnoreCase)
                && !row.RelatedFiles.Contains(term, StringComparison.OrdinalIgnoreCase))
                continue;
            Items.Add(row);
        }
    }

    public sealed class PeripheralRow
    {
        public string SerialNumber { get; set; } = "";
        public string Name { get; set; } = "";
        public string ChipName { get; set; } = "";
        public int InlineFunctionCount { get; set; }
        public string RelatedFiles { get; set; } = "";
        public string DetectionStatus { get; set; } = "";
        public string Confidence { get; set; } = "";
    }
}
