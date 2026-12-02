using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using TempPanel.Sensors;
using TempPanel.Services;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using Cursors = System.Windows.Input.Cursors;
using Orientation = System.Windows.Controls.Orientation;

namespace TempPanel;

/// <summary>
/// Mini ventana siempre visible (Topmost conmutable). v3.1.0: el usuario elige
/// el dato principal y hasta cuatro secundarios desde Configuración; el
/// minigráfico conserva sus series conmutables. No roba el foco al aparecer y
/// no se cierra al usar otras apps: arrastra desde la cabecera o el gráfico.
/// </summary>
public partial class MiniWindow : Window
{
    private readonly AppConfig _config;
    private readonly Action _onConfigChanged;
    private readonly Action _onRestore;
    private readonly Action _onConfigure;
    private readonly Dictionary<string, List<double?>> _series = new();
    private readonly Dictionary<string, Border> _legendChips = new();
    private readonly Dictionary<string, SolidColorBrush> _brushes = new();
    private readonly Border[] _compactBorders;
    private readonly TextBlock[] _compactLabels;
    private readonly TextBlock[] _compactValues;
    private readonly List<Border> _expandedTiles = new();
    private readonly List<TextBlock> _expandedLabels = new();
    private readonly List<TextBlock> _expandedValues = new();
    private double _ramTotalMb = 1;
    private const int MaxPoints = 90;

    // Series disponibles en el gráfico: clave, etiqueta y color.
    private static readonly (string Key, string Label, string Color)[] SeriesDefs =
    {
        ("cpu",  "CPU",  "#4F8CFF"),
        ("temp", "Temp", "#22D3EE"),
        ("bat",  "Bat",  "#34D399"),
        ("ram",  "RAM",  "#A78BFA"),
        ("gpu",  "GPU",  "#F472B6"),
    };

    public MiniWindow(AppConfig config, Action onConfigChanged, Action onRestore, Action onConfigure)
    {
        InitializeComponent();
        _config = config;
        _onConfigChanged = onConfigChanged;
        _onRestore = onRestore;
        _onConfigure = onConfigure;
        _compactBorders = new[] { CompactBorder1, CompactBorder2 };
        _compactLabels = new[] { CompactLabel1, CompactLabel2 };
        _compactValues = new[] { CompactValue1, CompactValue2 };
        foreach (var d in SeriesDefs)
        {
            _series[d.Key] = new List<double?>();
            _brushes[d.Key] = BrushOf(d.Color);
        }
        BuildLegend();
        ApplyOptions();
        RestorePosition();
        Chart.SizeChanged += (_, __) => DrawChart();
        Closed += (_, __) => SavePosition();
    }

    /// <summary>Re-aplica tamaño, datos, series y leyenda desde la configuración.</summary>
    public void ApplyOptions()
    {
        try
        {
            Width = _config.MiniExpanded ? 424 : 360;
            Height = _config.MiniExpanded ? 440 : 238;
            CompactStats.Visibility = _config.MiniExpanded ? Visibility.Collapsed : Visibility.Visible;
            ExpandedStats.Visibility = _config.MiniExpanded ? Visibility.Visible : Visibility.Collapsed;
            ExpandButton.Content = _config.MiniExpanded ? "⤡" : "⤢";
            SyncPin();
            if (_config.MiniExpanded) BuildExpandedStats();
            ClampToScreen();
            UpdateLegendStates();
            DrawChart();
        }
        catch (Exception ex) { Sensors.AppLogger.Error("Mini ApplyOptions: " + ex.Message); }
    }

    public void Update(Snapshot snap)
    {
        Push(_series["cpu"], snap.Cpu.TotalLoad);
        Push(_series["temp"], snap.Cpu.PackageTemp);
        Push(_series["bat"], snap.Battery.Present ? snap.Battery.Percent : null);
        Push(_series["ram"], snap.Memory.UsedMb);
        Push(_series["gpu"], snap.Gpu.Load);
        if (snap.Memory.TotalMb.HasValue && snap.Memory.TotalMb.Value > 0)
            _ramTotalMb = snap.Memory.TotalMb.Value;

        UpdatePrimary(snap);
        UpdateCompact(snap);
        UpdateExpanded(snap);
        DrawChart();
    }

    public void UpdateFrameRate(Snapshot snap)
    {
        UpdatePrimary(snap);
        UpdateCompact(snap);
        UpdateExpanded(snap);
    }

    private void UpdatePrimary(Snapshot snap)
    {
        string key = _config.MiniPrimary;
        var info = MiniMetrics.Find(key);
        PrimaryCaption.Text = (info?.Caption ?? "DATO").ToUpperInvariant();
        PrimaryValue.Text = MiniMetrics.Value(key, snap, _config);
        PrimaryUnit.Text = MiniMetrics.Unit(key, _config);
        PrimaryValue.Foreground = BrushOf(MiniMetrics.ColorFor(key, snap, _config));
        PrimaryNote.Text = MiniMetrics.Note(key, snap, _config);
        PrimaryValue.FontSize = MiniMetrics.IsTime(key) || key == "session" ? 24 : 32;
    }

    private List<string> SecondaryKeys()
    {
        return (_config.MiniSecondary ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(k => k.ToLowerInvariant())
            .Where(k => MiniMetrics.Find(k) != null && k != _config.MiniPrimary)
            .Distinct(StringComparer.Ordinal)
            .Take(4)
            .ToList();
    }

    private void UpdateCompact(Snapshot snap)
    {
        var keys = SecondaryKeys();
        for (int i = 0; i < 2; i++)
        {
            if (i < keys.Count)
            {
                string key = keys[i];
                var info = MiniMetrics.Find(key);
                _compactBorders[i].Visibility = Visibility.Visible;
                _compactLabels[i].Text = info?.Label ?? "—";
                _compactValues[i].Text = MiniMetrics.FullText(key, snap, _config);
                _compactValues[i].Foreground = BrushOf(MiniMetrics.ColorFor(key, snap, _config));
            }
            else
            {
                _compactBorders[i].Visibility = Visibility.Collapsed;
            }
        }
    }

    private void BuildExpandedStats()
    {
        ExpandedStats.Children.Clear();
        _expandedTiles.Clear();
        _expandedLabels.Clear();
        _expandedValues.Clear();
        var keys = SecondaryKeys();
        foreach (string key in keys)
        {
            var info = MiniMetrics.Find(key);
            var value = new TextBlock
            {
                Text = "—",
                Foreground = BrushOf(info?.Color ?? "#22D3EE"),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold
            };
            var label = new TextBlock
            {
                Text = info?.Label ?? "—",
                Foreground = BrushOf("#7189AD"),
                FontSize = 8.5
            };
            var panel = new StackPanel();
            panel.Children.Add(label);
            panel.Children.Add(value);
            var tile = new Border
            {
                Width = 92,
                MinHeight = 40,
                Background = BrushOf("#121F36"),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(9, 5, 9, 5),
                Margin = new Thickness(0, 0, 6, 6),
                Child = panel
            };
            ExpandedStats.Children.Add(tile);
            _expandedTiles.Add(tile);
            _expandedLabels.Add(label);
            _expandedValues.Add(value);
        }
    }

    private void UpdateExpanded(Snapshot snap)
    {
        if (!_config.MiniExpanded) return;
        var keys = SecondaryKeys();
        // Si cambió el número/orden de datos, se reconstruyen las fichas.
        if (_expandedTiles.Count != keys.Count)
        {
            BuildExpandedStats();
        }
        for (int i = 0; i < _expandedValues.Count && i < keys.Count; i++)
        {
            string key = keys[i];
            var info = MiniMetrics.Find(key);
            _expandedLabels[i].Text = info?.Label ?? "—";
            _expandedValues[i].Text = MiniMetrics.FullText(key, snap, _config);
            _expandedValues[i].Foreground = BrushOf(MiniMetrics.ColorFor(key, snap, _config));
        }
    }

    private static void Push(List<double?> list, double? v)
    {
        list.Add(v);
        if (list.Count > MaxPoints) list.RemoveRange(0, list.Count - MaxPoints);
    }

    private static SolidColorBrush BrushOf(string hex)
    {
        try
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
            b.Freeze();
            return b;
        }
        catch
        {
            var b = new SolidColorBrush(Color.FromRgb(0x22, 0xD3, 0xEE));
            b.Freeze();
            return b;
        }
    }

    // ---------- Leyenda conmutable ----------
    private void BuildLegend()
    {
        Legend.Children.Clear();
        _legendChips.Clear();
        foreach (var d in SeriesDefs)
        {
            var dot = new Ellipse { Width = 7, Height = 7, Fill = _brushes[d.Key], VerticalAlignment = VerticalAlignment.Center };
            var text = new TextBlock { Text = d.Label, Foreground = BrushOf("#9FB2D4"), FontSize = 10, Margin = new Thickness(4, 0, 0, 0) };
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(dot);
            row.Children.Add(text);
            var chip = new Border
            {
                Background = BrushOf("#141F36"),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(7, 3, 8, 3),
                Margin = new Thickness(0, 0, 5, 0),
                Cursor = Cursors.Hand,
                Child = row,
                ToolTip = "Clic para mostrar u ocultar esta serie"
            };
            string key = d.Key;
            chip.MouseLeftButtonUp += (_, __) => ToggleSeries(key);
            _legendChips[key] = chip;
            Legend.Children.Add(chip);
        }
    }

    private void ToggleSeries(string key)
    {
        _config.ToggleMiniSeries(key);
        _onConfigChanged();
        UpdateLegendStates();
        DrawChart();
    }

    private void UpdateLegendStates()
    {
        foreach (var d in SeriesDefs)
        {
            if (_legendChips.TryGetValue(d.Key, out var chip))
                chip.Opacity = _config.IsMiniSeriesEnabled(d.Key) ? 1.0 : 0.35;
        }
    }

    // ---------- Gráfico ----------
    private void DrawChart()
    {
        Chart.Children.Clear();
        if (Chart.ActualWidth <= 0 || Chart.ActualHeight <= 0) return;
        double w = Chart.ActualWidth, h = Chart.ActualHeight;

        var gridBrush = new SolidColorBrush(Color.FromArgb(34, 148, 163, 184));
        for (int g = 1; g <= 3; g++)
        {
            double y = h * g / 4.0;
            Chart.Children.Add(new Line
            {
                X1 = 0, X2 = w, Y1 = y, Y2 = y,
                Stroke = gridBrush, StrokeThickness = 1
            });
        }

        if (_config.IsMiniSeriesEnabled("temp"))
            DrawArea(_series["temp"], TempRange(_series["temp"]), _brushes["temp"], w, h);
        else if (_config.IsMiniSeriesEnabled("cpu"))
            DrawArea(_series["cpu"], (100.0, 0.0), _brushes["cpu"], w, h);

        foreach (var d in SeriesDefs)
        {
            if (!_config.IsMiniSeriesEnabled(d.Key)) continue;
            var (max, min) = RangeFor(d.Key);
            DrawSeries(_series[d.Key], max, min, _brushes[d.Key], w, h);
        }
    }

    private (double? Max, double? Min) RangeFor(string key) => key switch
    {
        "cpu" or "gpu" or "bat" => (100.0, 0.0),
        "ram" => (_ramTotalMb, 0.0),
        _ => TempRange(_series["temp"]),
    };

    private static (double? Max, double? Min) TempRange(List<double?> vals)
    {
        var v = vals.Where(x => x.HasValue).Select(x => x!.Value).ToList();
        if (v.Count < 2) return (null, null);
        double min = v.Min() - 1, max = v.Max() + 1;
        if (max - min < 6) { double c = (max + min) / 2; min = c - 3; max = c + 3; }
        return (max, min);
    }

    private void DrawArea(List<double?> vals, (double? Max, double? Min) range, SolidColorBrush brush, double w, double h)
    {
        var pts = MiniChart.ComputePoints(vals, w, h, range.Max, range.Min);
        if (pts.Count < 2) return;
        var smooth = MiniChart.Smooth(pts);
        var poly = new Polygon
        {
            Fill = new LinearGradientBrush(brush.Color, Color.FromArgb(0, brush.Color.R, brush.Color.G, brush.Color.B),
                new Point(0, 0), new Point(0, 1)),
            Opacity = 0.20,
            Points = new PointCollection()
        };
        foreach (var p in smooth) poly.Points.Add(new System.Windows.Point(p.X, p.Y));
        poly.Points.Add(new System.Windows.Point(w, h));
        poly.Points.Add(new System.Windows.Point(0, h));
        Chart.Children.Add(poly);
    }

    private void DrawSeries(List<double?> vals, double? fixedMax, double? fixedMin, SolidColorBrush brush, double w, double h)
    {
        var pts = MiniChart.ComputePoints(vals, w, h, fixedMax, fixedMin);
        if (pts.Count < 2) return;
        var smooth = MiniChart.Smooth(pts);

        var glow = new SolidColorBrush(Color.FromArgb(48, brush.Color.R, brush.Color.G, brush.Color.B));
        var halo = new Polyline { Stroke = glow, StrokeThickness = 5, Points = new PointCollection() };
        foreach (var p in smooth) halo.Points.Add(new System.Windows.Point(p.X, p.Y));
        Chart.Children.Add(halo);

        var line = new Polyline
        {
            Stroke = brush,
            StrokeThickness = 1.9,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Points = new PointCollection()
        };
        foreach (var p in smooth) line.Points.Add(new System.Windows.Point(p.X, p.Y));
        Chart.Children.Add(line);

        var last = smooth[^1];
        var dot = new Ellipse { Width = 6, Height = 6, Fill = brush };
        Canvas.SetLeft(dot, last.X - 3);
        Canvas.SetTop(dot, last.Y - 3);
        Chart.Children.Add(dot);
    }

    // ---------- Posición ----------
    private void RestorePosition()
    {
        double left = _config.MiniLeft ?? (SystemParameters.WorkArea.Width - Width - 16);
        double top = _config.MiniTop ?? (SystemParameters.WorkArea.Height - Height - 48);
        Left = left; Top = top;
        ClampToScreen();
    }

    private void ClampToScreen()
    {
        double vl = SystemParameters.VirtualScreenLeft, vt = SystemParameters.VirtualScreenTop;
        double vw = SystemParameters.VirtualScreenWidth, vh = SystemParameters.VirtualScreenHeight;
        if (double.IsNaN(Left) || Left < vl || Left > vl + vw - Width) Left = Math.Max(vl, vl + vw - Width - 16);
        if (double.IsNaN(Top) || Top < vt || Top > vt + vh - Height) Top = Math.Max(vt, vt + vh - Height - 48);
    }

    private void SavePosition()
    {
        try
        {
            if (double.IsNaN(Left) || double.IsNaN(Top)) return;
            _config.MiniLeft = Left;
            _config.MiniTop = Top;
            _onConfigChanged();
        }
        catch { }
    }

    /// <summary>Vuelve a la esquina inferior derecha (desde Configuración).</summary>
    public void ResetPosition()
    {
        _config.MiniLeft = null;
        _config.MiniTop = null;
        _onConfigChanged();
        RestorePosition();
    }

    private void SyncPin()
    {
        PinButton.Opacity = Topmost ? 1.0 : 0.45;
        PinButton.ToolTip = Topmost ? "Siempre encima (clic para desactivar)" : "No siempre encima (clic para fijar)";
    }

    // ---------- Eventos de ventana ----------
    private void Bar_Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            try { DragMove(); } catch { }
            SavePosition();
        }
    }

    private void PinButton_Click(object sender, RoutedEventArgs e)
    {
        Topmost = !Topmost;
        SyncPin();
    }

    private void PinMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi) Topmost = mi.IsChecked;
        SyncPin();
    }

    private void ExpandButton_Click(object sender, RoutedEventArgs e)
    {
        _config.MiniExpanded = !_config.MiniExpanded;
        _onConfigChanged();
        ApplyOptions();
        SavePosition();
    }

    private void Configure_Click(object sender, RoutedEventArgs e) => _onConfigure();

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Restore();

    private void Restore()
    {
        SavePosition();
        try { Close(); } catch { }
        _onRestore();
    }
}

/// <summary>
/// Cálculo puro de puntos para el minigráfico (testeable, sin UI):
/// escala con máximo/mínimo opcionales y suavizado Catmull-Rom.
/// </summary>
public static class MiniChart
{
    public static List<(double X, double Y)> ComputePoints(IList<double?> values, double w, double h,
        double? fixedMax = null, double? fixedMin = null)
    {
        var pts = new List<(double X, double Y)>();
        if (w <= 0 || h <= 0) return pts;
        var vals = values.Where(v => v.HasValue).Select(v => v!.Value).ToList();
        if (vals.Count < 2) return pts;
        double max = fixedMax ?? vals.Max();
        double min = fixedMin ?? 0;
        if (max - min < 1e-9) { max += 1; min -= 1; }
        for (int i = 0; i < vals.Count; i++)
        {
            double x = w * i / (vals.Count - 1);
            double t = (vals[i] - min) / (max - min);
            double y = h - 3 - (h - 6) * Math.Min(1, Math.Max(0, t));
            pts.Add((x, y));
        }
        return pts;
    }

    /// <summary>Suaviza una polilínea con splines Catmull-Rom (densifica puntos).</summary>
    public static List<(double X, double Y)> Smooth(IList<(double X, double Y)> points, int perSegment = 8)
    {
        var src = points.ToList();
        if (src.Count < 3 || perSegment < 1) return src;
        var outp = new List<(double X, double Y)> { src[0] };
        for (int i = 0; i < src.Count - 1; i++)
        {
            var p0 = src[Math.Max(0, i - 1)];
            var p1 = src[i];
            var p2 = src[i + 1];
            var p3 = src[Math.Min(src.Count - 1, i + 2)];
            for (int s = 1; s <= perSegment; s++)
            {
                double t = (double)s / perSegment;
                double t2 = t * t, t3 = t2 * t;
                double x = 0.5 * ((2 * p1.X) + (-p0.X + p2.X) * t + (2 * p0.X - 5 * p1.X + 4 * p2.X - p3.X) * t2 + (-p0.X + 3 * p1.X - 3 * p2.X + p3.X) * t3);
                double y = 0.5 * ((2 * p1.Y) + (-p0.Y + p2.Y) * t + (2 * p0.Y - 5 * p1.Y + 4 * p2.Y - p3.Y) * t2 + (-p0.Y + 3 * p1.Y - 3 * p2.Y + p3.Y) * t3);
                if (double.IsNaN(x) || double.IsNaN(y) || double.IsInfinity(x) || double.IsInfinity(y)) continue;
                outp.Add((x, y));
            }
        }
        return outp;
    }
}
