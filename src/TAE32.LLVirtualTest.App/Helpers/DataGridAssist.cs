using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace TAE32.LLVirtualTest.App.Helpers;

/// <summary>
/// Applies shared DataGrid behaviors (ellipsis ElementStyle on all text columns).
/// </summary>
public static class DataGridAssist
{
    public static readonly DependencyProperty EnableEllipsisProperty =
        DependencyProperty.RegisterAttached(
            "EnableEllipsis",
            typeof(bool),
            typeof(DataGridAssist),
            new PropertyMetadata(false, OnEnableEllipsisChanged));

    public static bool GetEnableEllipsis(DependencyObject obj) =>
        (bool)obj.GetValue(EnableEllipsisProperty);

    public static void SetEnableEllipsis(DependencyObject obj, bool value) =>
        obj.SetValue(EnableEllipsisProperty, value);

    private static void OnEnableEllipsisChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not DataGrid grid)
            return;

        if (e.NewValue is true)
        {
            grid.Loaded -= OnGridLoaded;
            grid.Loaded += OnGridLoaded;
            grid.AutoGeneratingColumn -= OnAutoGeneratingColumn;
            grid.AutoGeneratingColumn += OnAutoGeneratingColumn;
            if (grid.IsLoaded)
                ApplyEllipsis(grid);
        }
        else
        {
            grid.Loaded -= OnGridLoaded;
            grid.AutoGeneratingColumn -= OnAutoGeneratingColumn;
        }
    }

    private static void OnGridLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is DataGrid grid)
            ApplyEllipsis(grid);
    }

    private static void OnAutoGeneratingColumn(object? sender, DataGridAutoGeneratingColumnEventArgs e)
    {
        if (sender is not DataGrid grid)
            return;
        if (e.Column is DataGridTextColumn textCol)
            EnsureElementStyle(grid, textCol);
    }

    private static void ApplyEllipsis(DataGrid grid)
    {
        foreach (var column in grid.Columns)
        {
            if (column is DataGridTextColumn textCol)
                EnsureElementStyle(grid, textCol);
        }
    }

    private static void EnsureElementStyle(DataGrid grid, DataGridTextColumn column)
    {
        // Keep an explicitly authored ElementStyle if it already sets trimming.
        if (column.ElementStyle is not null
            && column.ElementStyle.Setters.OfType<Setter>()
                .Any(s => s.Property == TextBlock.TextTrimmingProperty))
            return;

        var style = TryFindEllipsisStyle(grid);
        if (style is null)
            return;

        // Merge: base on existing ElementStyle when present so other setters remain.
        if (column.ElementStyle is null)
        {
            column.ElementStyle = style;
            return;
        }

        var merged = new Style(typeof(TextBlock), column.ElementStyle);
        foreach (var setter in style.Setters)
            merged.Setters.Add(setter);
        column.ElementStyle = merged;
    }

    private static Style? TryFindEllipsisStyle(FrameworkElement fe)
    {
        if (fe.TryFindResource("DataGridEllipsisTextStyle") is Style s)
            return s;

        // Fallback if resource key missing.
        return new Style(typeof(TextBlock))
        {
            Setters =
            {
                new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis),
                new Setter(TextBlock.TextWrappingProperty, TextWrapping.NoWrap),
                new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center),
                new Setter(FrameworkElement.ToolTipProperty,
                    new Binding(nameof(TextBlock.Text)) { RelativeSource = RelativeSource.Self })
            }
        };
    }
}
