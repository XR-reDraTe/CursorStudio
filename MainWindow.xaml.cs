using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
using WpfDragEventArgs = System.Windows.DragEventArgs;
using WpfColor = System.Windows.Media.Color;
using WpfApplication = System.Windows.Application;
using WpfBrush = System.Windows.Media.Brush;

namespace CursorStudio;

public partial class MainWindow : Window
{
    private enum DrawingTool { Brush, Eraser, Eyedropper, Fill, Line }

    private int _canvasWidth = 32;
    private int _canvasHeight = 32;
    private byte[] _pixels = new byte[32 * 32 * 4];
    private DrawingTool _tool = DrawingTool.Brush;
    private WpfColor _drawColor = Colors.Black;
    private readonly WpfColor[] _palette =
    [
        WpfColor.FromRgb(0, 0, 0),
        WpfColor.FromRgb(255, 255, 255),
        WpfColor.FromRgb(255, 0, 0),
        WpfColor.FromRgb(0, 128, 0),
        WpfColor.FromRgb(0, 0, 255)
    ];
    private int _paletteIndex;
    private bool _drawing;
    private System.Windows.Point? _lineStart;
    private int _hotspotX;
    private int _hotspotY;
    private string _sourceName = "Cursor";
    private string[] _convertFileNames = [];
    private int _convertFileIndex;

    private static string SettingsFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CursorStudio", "settings.json");

    public MainWindow()
    {
        InitializeComponent();
        UpdateCurrentColorDisplay();
        ApplyTheme(LoadDarkTheme());
        NewCanvas();
        ShowPage(LandingPage);
    }

    private static bool LoadDarkTheme()
    {
        try
        {
            return File.Exists(SettingsFilePath) &&
                   JsonSerializer.Deserialize<bool>(File.ReadAllText(SettingsFilePath));
        }
        catch
        {
            return false;
        }
    }

    private static void SaveDarkTheme(bool dark)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFilePath)!);
        File.WriteAllText(SettingsFilePath, JsonSerializer.Serialize(dark));
    }

    private void ApplyTheme(bool dark)
    {
        var resources = WpfApplication.Current.Resources;
        resources["WindowBackgroundBrush"] = new SolidColorBrush(dark ? WpfColor.FromRgb(30, 30, 30) : Colors.White);
        resources["PanelBackgroundBrush"] = new SolidColorBrush(dark ? WpfColor.FromRgb(45, 45, 45) : WpfColor.FromRgb(240, 240, 240));
        resources["BorderBrush"] = new SolidColorBrush(dark ? WpfColor.FromRgb(85, 85, 85) : WpfColor.FromRgb(192, 192, 192));
        resources["PrimaryTextBrush"] = new SolidColorBrush(dark ? WpfColor.FromRgb(224, 224, 224) : Colors.Black);
        resources["SecondaryTextBrush"] = new SolidColorBrush(dark ? WpfColor.FromRgb(153, 153, 153) : WpfColor.FromRgb(102, 102, 102));
        resources["AccentBrush"] = new SolidColorBrush(dark ? WpfColor.FromRgb(79, 195, 247) : WpfColor.FromRgb(0, 120, 215));
        resources["CanvasBackgroundBrush"] = new SolidColorBrush(dark ? WpfColor.FromRgb(42, 42, 42) : Colors.White);
        resources["GridLineBrush"] = new SolidColorBrush(dark ? WpfColor.FromRgb(58, 58, 58) : WpfColor.FromRgb(224, 224, 224));
        ThemeButton.Content = dark ? "☾" : "☼";
    }

    private void ThemeButton_Click(object sender, RoutedEventArgs e)
    {
        var dark = ThemeButton.Content?.ToString() == "☼";
        ApplyTheme(dark);
        SaveDarkTheme(dark);
    }

    private void ShowPage(UIElement page)
    {
        LandingPage.Visibility = page == LandingPage ? Visibility.Visible : Visibility.Collapsed;
        CanvasPage.Visibility = page == CanvasPage ? Visibility.Visible : Visibility.Collapsed;
        ConvertPage.Visibility = page == ConvertPage ? Visibility.Visible : Visibility.Collapsed;
    }

    private void NewCanvas_Click(object sender, RoutedEventArgs e)
    {
        NewCanvas();
        ShowPage(CanvasPage);
    }

    private void ConvertPage_Click(object sender, RoutedEventArgs e) => ShowPage(ConvertPage);
    private void Back_Click(object sender, RoutedEventArgs e) => ShowPage(LandingPage);

    private void NewCanvas()
    {
        _canvasWidth = 32;
        _canvasHeight = 32;
        _pixels = new byte[_canvasWidth * _canvasHeight * 4];
        _sourceName = "Cursor";
        _hotspotX = 0;
        _hotspotY = 0;
        HotspotXBox.Text = "0";
        HotspotYBox.Text = "0";
        CanvasSizeText.Text = "32 × 32 px";
        RenderCanvas();
    }

    private void ClearCanvas_Click(object sender, RoutedEventArgs e)
    {
        Array.Clear(_pixels);
        RenderCanvas();
    }

    private void SetTool(DrawingTool tool)
    {
        _tool = tool;
        BrushButton.Background = tool == DrawingTool.Brush ? (WpfBrush)FindResource("AccentBrush") : (WpfBrush)FindResource("PanelBackgroundBrush");
        EraserButton.Background = tool == DrawingTool.Eraser ? (WpfBrush)FindResource("AccentBrush") : (WpfBrush)FindResource("PanelBackgroundBrush");
        EyedropperButton.Background = tool == DrawingTool.Eyedropper ? (WpfBrush)FindResource("AccentBrush") : (WpfBrush)FindResource("PanelBackgroundBrush");
        FillButton.Background = tool == DrawingTool.Fill ? (WpfBrush)FindResource("AccentBrush") : (WpfBrush)FindResource("PanelBackgroundBrush");
        LineButton.Background = tool == DrawingTool.Line ? (WpfBrush)FindResource("AccentBrush") : (WpfBrush)FindResource("PanelBackgroundBrush");
    }

    private void BrushTool_Click(object sender, RoutedEventArgs e) => SetTool(DrawingTool.Brush);
    private void EraserTool_Click(object sender, RoutedEventArgs e) => SetTool(DrawingTool.Eraser);
    private void EyedropperTool_Click(object sender, RoutedEventArgs e) => SetTool(DrawingTool.Eyedropper);
    private void FillTool_Click(object sender, RoutedEventArgs e) => SetTool(DrawingTool.Fill);
    private void LineTool_Click(object sender, RoutedEventArgs e) => SetTool(DrawingTool.Line);

    private void ChooseColor_Click(object sender, RoutedEventArgs e)
    {
        _paletteIndex = (_paletteIndex + 1) % _palette.Length;
        SetDrawColor(_palette[_paletteIndex]);
    }

    private void SetDrawColor(WpfColor color)
    {
        _drawColor = color;
        UpdateCurrentColorDisplay();
    }

    private void UpdateCurrentColorDisplay()
    {
        CurrentColorOverlay.Fill = new SolidColorBrush(_drawColor);
        CurrentColorSwatch.ToolTip = $"#{_drawColor.A:X2}{_drawColor.R:X2}{_drawColor.G:X2}{_drawColor.B:X2}";
    }

    private void CanvasImage_MouseDown(object sender, MouseButtonEventArgs e)
    {
        var point = GetCanvasPoint(e);
        SetCanvasHotspot(point);
        _drawing = true;
        CanvasImage.CaptureMouse();

        if (_tool == DrawingTool.Fill)
        {
            FloodFill(point, _drawColor);
            RenderCanvas();
            _drawing = false;
        }
        else if (_tool == DrawingTool.Eyedropper)
        {
            SetDrawColor(GetPixel(point));
            _drawing = false;
        }
        else if (_tool == DrawingTool.Line)
        {
            _lineStart = point;
        }
        else
        {
            SetPixel(point, _tool == DrawingTool.Eraser ? Colors.Transparent : _drawColor);
            RenderCanvas();
        }
    }

    private void CanvasImage_MouseMove(object sender, WpfMouseEventArgs e)
    {
        if (!_drawing || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }
        var point = GetCanvasPoint(e);
        SetCanvasHotspot(point);
        if (_tool == DrawingTool.Brush || _tool == DrawingTool.Eraser)
        {
            SetPixel(point, _tool == DrawingTool.Eraser ? Colors.Transparent : _drawColor);
            RenderCanvas();
        }
    }

    private void CanvasImage_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_tool == DrawingTool.Line && _lineStart is System.Windows.Point start)
        {
            DrawLine((int)start.X, (int)start.Y, (int)GetCanvasPoint(e).X, (int)GetCanvasPoint(e).Y, _drawColor);
            RenderCanvas();
        }
        _lineStart = null;
        _drawing = false;
        CanvasImage.ReleaseMouseCapture();
    }

    private System.Windows.Point GetCanvasPoint(WpfMouseEventArgs e)
    {
        var position = e.GetPosition(CanvasImage);
        var x = (int)(position.X / CanvasImage.ActualWidth * _canvasWidth);
        var y = (int)(position.Y / CanvasImage.ActualHeight * _canvasHeight);
        return new System.Windows.Point(
            Math.Clamp(x, 0, _canvasWidth - 1),
            Math.Clamp(y, 0, _canvasHeight - 1));
    }

    private void SetCanvasHotspot(System.Windows.Point point)
    {
        _hotspotX = (int)point.X;
        _hotspotY = (int)point.Y;
        HotspotXBox.Text = _hotspotX.ToString();
        HotspotYBox.Text = _hotspotY.ToString();
    }

    private void SetPixel(System.Windows.Point point, WpfColor color)
    {
        var x = (int)point.X;
        var y = (int)point.Y;
        var offset = (y * _canvasWidth + x) * 4;
        _pixels[offset] = (byte)(color.B * color.A / 255);
        _pixels[offset + 1] = (byte)(color.G * color.A / 255);
        _pixels[offset + 2] = (byte)(color.R * color.A / 255);
        _pixels[offset + 3] = color.A;
    }

    private WpfColor GetPixel(System.Windows.Point point)
    {
        var offset = (((int)point.Y * _canvasWidth) + (int)point.X) * 4;
        var a = _pixels[offset + 3];
        return a == 0 ? Colors.Transparent : WpfColor.FromArgb(a,
            (byte)Math.Min(255, _pixels[offset + 2] * 255 / a),
            (byte)Math.Min(255, _pixels[offset + 1] * 255 / a),
            (byte)Math.Min(255, _pixels[offset] * 255 / a));
    }

    private void FloodFill(System.Windows.Point start, WpfColor color)
    {
        var target = GetPixel(start);
        if (target == color)
        {
            return;
        }
        var pending = new Stack<System.Windows.Point>();
        pending.Push(start);
        while (pending.Count > 0)
        {
            var point = pending.Pop();
            var x = (int)point.X;
            var y = (int)point.Y;
            if (x < 0 || y < 0 || x >= _canvasWidth || y >= _canvasHeight || GetPixel(point) != target)
            {
                continue;
            }
            SetPixel(point, color);
            pending.Push(new System.Windows.Point(x - 1, y));
            pending.Push(new System.Windows.Point(x + 1, y));
            pending.Push(new System.Windows.Point(x, y - 1));
            pending.Push(new System.Windows.Point(x, y + 1));
        }
    }

    private void DrawLine(int x0, int y0, int x1, int y1, WpfColor color)
    {
        var dx = Math.Abs(x1 - x0);
        var sx = x0 < x1 ? 1 : -1;
        var dy = -Math.Abs(y1 - y0);
        var sy = y0 < y1 ? 1 : -1;
        var error = dx + dy;
        while (true)
        {
            SetPixel(new System.Windows.Point(x0, y0), color);
            if (x0 == x1 && y0 == y1)
            {
                break;
            }
            var e2 = 2 * error;
            if (e2 >= dy)
            {
                error += dy;
                x0 += sx;
            }
            if (e2 <= dx)
            {
                error += dx;
                y0 += sy;
            }
        }
    }

    private WriteableBitmap RenderCanvas()
    {
        var bitmap = new WriteableBitmap(_canvasWidth, _canvasHeight, 96, 96, PixelFormats.Bgra32, null);
        bitmap.WritePixels(new Int32Rect(0, 0, _canvasWidth, _canvasHeight), _pixels, _canvasWidth * 4, 0);
        CanvasImage.Source = bitmap;
        CanvasPreview.Source = bitmap;
        DrawCanvasGrid();
        return bitmap;
    }

    private void CanvasGridOverlay_SizeChanged(object sender, SizeChangedEventArgs e) => DrawCanvasGrid();

    private void DrawCanvasGrid()
    {
        CanvasGridOverlay.Children.Clear();
        var cellWidth = CanvasGridOverlay.ActualWidth / _canvasWidth;
        var cellHeight = CanvasGridOverlay.ActualHeight / _canvasHeight;
        if (cellWidth <= 0 || cellHeight <= 0)
        {
            return;
        }

        var brush = (WpfBrush)FindResource("GridLineBrush");
        for (var x = 1; x < _canvasWidth; x++)
        {
            CanvasGridOverlay.Children.Add(new System.Windows.Shapes.Line
            {
                X1 = x * cellWidth,
                X2 = x * cellWidth,
                Y1 = 0,
                Y2 = CanvasGridOverlay.ActualHeight,
                Stroke = brush,
                StrokeThickness = 0.5,
                SnapsToDevicePixels = true
            });
        }

        for (var y = 1; y < _canvasHeight; y++)
        {
            CanvasGridOverlay.Children.Add(new System.Windows.Shapes.Line
            {
                X1 = 0,
                X2 = CanvasGridOverlay.ActualWidth,
                Y1 = y * cellHeight,
                Y2 = y * cellHeight,
                Stroke = brush,
                StrokeThickness = 0.5,
                SnapsToDevicePixels = true
            });
        }
    }

    private async void BrowsePng_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "PNG image(*.png)|*.png",
            Multiselect = true
        };
        if (dialog.ShowDialog() == true)
        {
            await LoadPngFilesAsync(dialog.FileNames);
        }
    }

    private void DropArea_Click(object sender, MouseButtonEventArgs e)
    {
        // The drop area handles file drops through its Drag/Drop handlers.
    }

    private void ConvertPage_DragOver(object sender, WpfDragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void ConvertPage_Drop(object sender, WpfDragEventArgs e)
    {
        if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(System.Windows.DataFormats.FileDrop);
            await LoadPngFilesAsync(files);
        }
    }

    private async Task LoadPngFilesAsync(string[] fileNames)
    {
        var pngFiles = fileNames
            .Where(path => string.Equals(Path.GetExtension(path), ".png", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (pngFiles.Length == 0)
        {
            System.Windows.MessageBox.Show("Please choose a PNG image.", "CursorStudio");
            return;
        }

        if (await LoadPngAsync(pngFiles[0]))
        {
            _convertFileNames = pngFiles;
            _convertFileIndex = 0;
            UpdatePreviewIndex();
        }
    }

    private async Task<bool> LoadPngAsync(string fileName)
    {
        await Task.Run(() => { });
        try
        {
            var decoder = BitmapDecoder.Create(new Uri(fileName), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames[0];
            if (frame.PixelWidth > 256 || frame.PixelHeight > 256)
            {
                System.Windows.MessageBox.Show("CUR format supports up to 256 × 256 pixels.", "CursorStudio");
                return false;
            }
            var source = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
            _canvasWidth = source.PixelWidth;
            _canvasHeight = source.PixelHeight;
            _pixels = new byte[_canvasWidth * _canvasHeight * 4];
            source.CopyPixels(_pixels, _canvasWidth * 4, 0);
            _sourceName = Path.GetFileNameWithoutExtension(fileName);
            _hotspotX = 0;
            _hotspotY = 0;
            ConvertHotspotXBox.Text = "0";
            ConvertHotspotYBox.Text = "0";
            OriginalPreview.Source = source;
            ConvertPreview.Source = source;
            ImageSizeText.Text = $"{_canvasWidth} × {_canvasHeight} px";
            _convertFileIndex = Array.IndexOf(_convertFileNames, fileName);
            UpdatePreviewIndex();
            ShowPage(ConvertPage);
            return true;
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Failed to read PNG file: {ex.Message}", "CursorStudio");
            return false;
        }
    }

    private async void PreviousPreview_Click(object sender, RoutedEventArgs e)
    {
        await ChangePreviewAsync(-1);
    }

    private async void NextPreview_Click(object sender, RoutedEventArgs e)
    {
        await ChangePreviewAsync(1);
    }

    private async Task ChangePreviewAsync(int offset)
    {
        if (_convertFileNames.Length < 2)
        {
            return;
        }

        var previousIndex = _convertFileIndex;
        _convertFileIndex = (_convertFileIndex + offset + _convertFileNames.Length) % _convertFileNames.Length;
        if (!await LoadPngAsync(_convertFileNames[_convertFileIndex]))
        {
            _convertFileIndex = previousIndex;
            UpdatePreviewIndex();
        }
    }

    private void UpdatePreviewIndex()
    {
        PreviewIndexText.Text = _convertFileNames.Length == 0
            ? "0 / 0"
            : $"{_convertFileIndex + 1} / {_convertFileNames.Length}";
    }

    private void OriginalPreview_MouseDown(object sender, MouseButtonEventArgs e)
    {
        var point = e.GetPosition(OriginalPreview);
        var scale = Math.Min(180.0 / _canvasWidth, 180.0 / _canvasHeight);
        var drawnWidth = _canvasWidth * scale;
        var drawnHeight = _canvasHeight * scale;
        var x = (int)((point.X - (180 - drawnWidth) / 2) / scale);
        var y = (int)((point.Y - (180 - drawnHeight) / 2) / scale);
        _hotspotX = Math.Clamp(x, 0, _canvasWidth - 1);
        _hotspotY = Math.Clamp(y, 0, _canvasHeight - 1);
        ConvertHotspotXBox.Text = _hotspotX.ToString();
        ConvertHotspotYBox.Text = _hotspotY.ToString();
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (ConvertPage.Visibility == Visibility.Visible && _convertFileNames.Length == 0)
        {
            System.Windows.MessageBox.Show("Please import a PNG file.", "CursorStudio");
            return;
        }
        if (_pixels.Length == 0)
        {
            System.Windows.MessageBox.Show("Please create a canvas or import a PNG file.", "CursorStudio");
            return;
        }
        if (!TryReadHotspot(out var hotspotX, out var hotspotY))
        {
            System.Windows.MessageBox.Show($"Hotspot coordinates must be valid: X 0–{_canvasWidth - 1}, Y 0–{_canvasHeight - 1}.", "CursorStudio");
            return;
        }
        if (ConvertPage.Visibility == Visibility.Visible && _convertFileNames.Length > 1)
        {
            await ExportMultiplePngsAsync(hotspotX, hotspotY);
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Windows Cursor (*.cur)|*.cur",
            FileName = _sourceName
        };
        if (dialog.ShowDialog() == true)
        {
            try
            {
                var png = EncodePng();
                await File.WriteAllBytesAsync(dialog.FileName, BuildCursorFile(png, _canvasWidth, _canvasHeight, hotspotX, hotspotY));
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Failed to export: {ex.Message}", "CursorStudio");
            }
        }
    }

    private async Task ExportMultiplePngsAsync(int hotspotX, int hotspotY)
    {
        var folderDialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Choose a folder for the converted CUR files"
        };
        if (folderDialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var outputs = new List<(string Path, byte[] Data)>();
            foreach (var fileName in _convertFileNames)
            {
                var decoder = BitmapDecoder.Create(new Uri(fileName), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                var frame = decoder.Frames[0];
                if (frame.PixelWidth > 256 || frame.PixelHeight > 256)
                {
                    throw new InvalidDataException($"{Path.GetFileName(fileName)} exceeds CUR's 256 × 256 pixel limit.");
                }
                if (hotspotX >= frame.PixelWidth || hotspotY >= frame.PixelHeight)
                {
                    throw new InvalidDataException($"The hotspot is outside {Path.GetFileName(fileName)} ({frame.PixelWidth} × {frame.PixelHeight}).");
                }

                var source = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
                var outputPath = Path.Combine(folderDialog.FolderName, Path.GetFileNameWithoutExtension(fileName) + ".cur");
                outputs.Add((outputPath, BuildCursorFile(EncodePng(source), source.PixelWidth, source.PixelHeight, hotspotX, hotspotY)));
            }

            var duplicatePath = outputs
                .GroupBy(output => output.Path, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(group => group.Count() > 1);
            if (duplicatePath != null)
            {
                throw new InvalidDataException($"Multiple PNGs have the same file name: {Path.GetFileName(duplicatePath.Key)}.");
            }

            var existingFiles = outputs.Where(output => File.Exists(output.Path)).Select(output => output.Path).ToArray();
            if (existingFiles.Length > 0 && System.Windows.MessageBox.Show(
                    $"{existingFiles.Length} CUR file(s) already exist in the selected folder. Overwrite them?",
                    "CursorStudio", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            foreach (var output in outputs)
            {
                await File.WriteAllBytesAsync(output.Path, output.Data);
            }
            System.Windows.MessageBox.Show($"Converted {outputs.Count} PNG files.", "CursorStudio");
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Failed to convert PNG files: {ex.Message}", "CursorStudio");
        }
    }

    private bool TryReadHotspot(out int hotspotX, out int hotspotY)
    {
        hotspotX = 0;
        hotspotY = 0;
        if (ConvertPage.Visibility == Visibility.Visible)
        {
            return int.TryParse(ConvertHotspotXBox.Text, out hotspotX) &&
                   int.TryParse(ConvertHotspotYBox.Text, out hotspotY) &&
                   hotspotX >= 0 && hotspotX < _canvasWidth &&
                   hotspotY >= 0 && hotspotY < _canvasHeight;
        }
        return int.TryParse(HotspotXBox.Text, out hotspotX) &&
               int.TryParse(HotspotYBox.Text, out hotspotY) &&
               hotspotX >= 0 && hotspotX < _canvasWidth &&
               hotspotY >= 0 && hotspotY < _canvasHeight;
    }

    private byte[] EncodePng()
    {
        return EncodePng(RenderCanvas());
    }

    private static byte[] EncodePng(BitmapSource bitmap)
    {
        using var stream = new MemoryStream();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static byte[] BuildCursorFile(byte[] png, int width, int height, int hotspotX, int hotspotY)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0);
        writer.Write((ushort)2);
        writer.Write((ushort)1);
        writer.Write((byte)(width == 256 ? 0 : width));
        writer.Write((byte)(height == 256 ? 0 : height));
        writer.Write((byte)0);
        writer.Write((byte)0);
        writer.Write((ushort)hotspotX);
        writer.Write((ushort)hotspotY);
        writer.Write((uint)png.Length);
        writer.Write((uint)22);
        writer.Write(png);
        return stream.ToArray();
    }
}

/// ■       ■   ■ ■ ■ ■             ■ ■ ■ ■     ■ ■ ■ ■ ■   ■ ■ ■ ■     ■ ■ ■ ■         ■       ■ ■ ■ ■ ■   ■ ■ ■ ■ ■
///   ■   ■     ■       ■           ■       ■   ■           ■       ■   ■       ■     ■   ■         ■       ■
///     ■       ■ ■ ■ ■     ■ ■ ■   ■ ■ ■ ■     ■ ■ ■ ■     ■       ■   ■ ■ ■ ■     ■ ■ ■ ■ ■       ■       ■ ■ ■ ■
///   ■   ■     ■       ■           ■       ■   ■           ■       ■   ■       ■   ■       ■       ■       ■
/// ■       ■   ■       ■           ■       ■   ■ ■ ■ ■ ■   ■ ■ ■ ■     ■       ■   ■       ■       ■       ■ ■ ■ ■ ■