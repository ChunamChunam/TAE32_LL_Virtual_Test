using System.IO;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TAE32.LLVirtualTest.App.Services;

public sealed partial class UiScaleService : ObservableObject
{
    /// <summary>最小界面缩放：禁止再小，避免布局被压没。</summary>
    public const double MinScale = 1.0;

    /// <summary>最大界面缩放。</summary>
    public const double MaxScale = 1.5;

    public static IReadOnlyList<double> Presets { get; } = new[] { 1.0, 1.1, 1.25, 1.5 };

    private static string ScaleFilePath => Path.Combine(AppPaths.DataDirectory, "ui-scale.json");

    [ObservableProperty] private double _scale = 1.0;

    public UiScaleService()
    {
        TryLoad();
        Scale = Clamp(Scale);
    }

    partial void OnScaleChanged(double value)
    {
        var clamped = Clamp(value);
        if (Math.Abs(clamped - value) > 0.0001)
        {
            // 回写钳制后的值，避免 ComboBox/反序列化落到下限以下
            Scale = clamped;
            return;
        }

        OnPropertyChanged(nameof(ScaleTransform));
        TrySave();
    }

    public System.Windows.Media.ScaleTransform ScaleTransform => new(Scale, Scale);

    public static double Clamp(double value) =>
        Math.Clamp(value, MinScale, MaxScale);

    public void TryLoad()
    {
        try
        {
            if (!File.Exists(ScaleFilePath)) return;
            var json = File.ReadAllText(ScaleFilePath);
            var doc = JsonSerializer.Deserialize<UiScaleFile>(json);
            if (doc is { Scale: > 0 })
                Scale = Clamp(doc.Scale);
        }
        catch
        {
            // ignore corrupt file
        }
    }

    private void TrySave()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDirectory);
            var json = JsonSerializer.Serialize(new UiScaleFile { Scale = Scale });
            File.WriteAllText(ScaleFilePath, json);
        }
        catch
        {
            // non-fatal
        }
    }

    private sealed class UiScaleFile
    {
        public double Scale { get; set; } = 1.0;
    }
}
