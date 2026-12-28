using System.Net.Http;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Shapes;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Security.Cryptography;

namespace AmericasLauncher;

public partial class MainWindow
{
    private IbraLiveSubtitlesWindow? _liveSubtitles;

    internal void AddLiveSubtitlesButton()
    {
        var panel = (StackPanel)IbraArabicTrainerStatus.Parent;
        var button = new Button
        {
            Content = "الترجمة العربية المباشرة / Live Arabic subtitles",
            Style = (Style)FindResource("CompactPrimaryButton"),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 4, 0, 8)
        };
        button.Click += (_, _) =>
        {
            if (_liveSubtitles is not null)
            {
                _liveSubtitles.Activate();
                return;
            }

            _liveSubtitles = new IbraLiveSubtitlesWindow { Owner = this };
            _liveSubtitles.Closed += (_, _) => _liveSubtitles = null;
            _liveSubtitles.Show();
        };
        panel.Children.Insert(panel.Children.IndexOf(IbraArabicTrainerStatus) + 1, button);
    }
}

internal sealed class IbraLiveSubtitlesWindow : Window
{
    private readonly PasswordBox _key = new();
    private readonly TextBox _region = new();
    private readonly Slider _fontSize = new() { Minimum = 18, Maximum = 64, Value = 30 };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button _start = new() { Content = "تحديد مكان الترجمة والبدء" };
    private CancellationTokenSource? _capture;
    private Window? _overlay;
    private static readonly HttpClient Translator = new() { Timeout = TimeSpan.FromSeconds(8) };

    public IbraLiveSubtitlesWindow()
    {
        Title = "الترجمة العربية المباشرة";
        Width = 510;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        var panel = new StackPanel { Margin = new Thickness(18) };
        var stop = new Button { Content = "إيقاف" };
        foreach (UIElement item in new UIElement[]
        {
            new TextBlock
            {
                Text = "فعّل Subtitle الإنكليزي وشغّل اللعبة بدون حواف على الشاشة الرئيسية. بعد البدء ارجع للعبة خلال 5 ثوانٍ وحدّد منطقة الترجمة بالسحب. يُرسل النص المقروء إلى Microsoft للترجمة.",
                TextWrapping = TextWrapping.Wrap
            },
            new Label { Content = "مفتاح Azure Translator" }, _key,
            new Label { Content = "منطقة Azure (اتركها فارغة للمورد Global)" }, _region,
            new Label { Content = "حجم الخط العربي" }, _fontSize, _start, stop, _status
        })
            panel.Children.Add(item);
        Content = panel;
        _start.Click += StartCapture;
        stop.Click += (_, _) => _capture?.Cancel();
        Closed += (_, _) => { _capture?.Cancel(); _overlay?.Close(); _overlay = null; };
    }

    private async void StartCapture(object sender, RoutedEventArgs e)
    {
        var key = _key.Password.Trim();
        if (key.Length == 0)
        {
            _status.Text = "أدخل مفتاح Azure Translator.";
            return;
        }

        var region = _region.Text.Trim();
        using var capture = new CancellationTokenSource();
        _capture = capture;
        _start.IsEnabled = false;
        var token = capture.Token;
        try
        {
            var ocr = OcrEngine.TryCreateFromLanguage(new Language("en-US"))
                ?? throw new InvalidOperationException("ثبّت دعم قراءة النص الإنكليزي في إعدادات اللغة في ويندوز.");
            _status.Text = "ارجع إلى اللعبة الآن. بعد خمس ثوانٍ اسحب حول مكان السطر الإنكليزي.";
            await Task.Delay(TimeSpan.FromSeconds(5), token);
            var game = GetForegroundWindow();
            var selected = SelectSubtitleArea(token);
            if (selected is null)
            {
                _status.Text = "أُلغي تحديد المنطقة.";
                return;
            }
            token.ThrowIfCancellationRequested();
            var (area, position) = selected.Value;
            var text = new TextBlock
            {
                Foreground = Brushes.White, TextAlignment = TextAlignment.Center,
                FlowDirection = FlowDirection.RightToLeft, TextWrapping = TextWrapping.Wrap,
                Padding = new Thickness(12, 5, 12, 5)
            };
            text.SetBinding(TextBlock.FontSizeProperty, new System.Windows.Data.Binding(nameof(Slider.Value)) { Source = _fontSize });
            _overlay = new Window
            {
                Left = position.Left, Top = position.Top >= 100 ? position.Top - 100 : position.Bottom + 2,
                Width = Math.Max(180, position.Width), Height = 98,
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = true, Background = Brushes.Transparent,
                Topmost = true, ShowActivated = false, ShowInTaskbar = false,
                Content = new Border { Background = new SolidColorBrush(Color.FromArgb(205, 0, 0, 0)), Child = text, VerticalAlignment = VerticalAlignment.Bottom }
            };
            _overlay.SourceInitialized += (_, _) =>
            {
                var handle = new WindowInteropHelper(_overlay).Handle;
                const int extendedStyle = -20;
                const int transparent = 0x20;
                const int noActivate = 0x08000000;
                SetWindowLong(handle, extendedStyle, GetWindowLong(handle, extendedStyle) | transparent | noActivate);
            };
            _status.Text = "الترجمة شغّالة عند الرجوع للعبة.";
            var cache = new Dictionary<string, string>(StringComparer.Ordinal);
            while (true)
            {
                token.ThrowIfCancellationRequested();
                if (!IsWindow(game)) break;
                if (GetForegroundWindow() != game)
                {
                    _overlay.Hide();
                    await Task.Delay(400, token);
                    continue;
                }

                var english = await ReadSubtitleAsync(ocr, area);
                token.ThrowIfCancellationRequested();
                if (Regex.IsMatch(english, "[A-Za-z]{2}"))
                {
                    if (!cache.TryGetValue(english, out var arabic))
                    {
                        arabic = await TranslateAsync(english, key, region, token);
                        if (cache.Count >= 512) cache.Clear();
                        cache.Add(english, arabic);
                    }
                    if (GetForegroundWindow() == game)
                    {
                        text.Text = arabic;
                        if (!_overlay.IsVisible) _overlay.Show();
                    }
                }
                else _overlay.Hide();

                await Task.Delay(400, token);
            }
            _status.Text = "انتهت جلسة الترجمة.";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            _status.Text = "توقفت الترجمة.";
        }
        catch (Exception ex)
        {
            _status.Text = "تعذّر تشغيل الترجمة. " + ex.Message;
        }
        finally
        {
            _overlay?.Close();
            _overlay = null;
            _capture = null;
            _start.IsEnabled = true;
        }
    }

    private static (System.Drawing.Rectangle Pixels, Rect Position)? SelectSubtitleArea(CancellationToken token)
    {
        var canvas = new Canvas { Background = new SolidColorBrush(Color.FromArgb(45, 0, 0, 0)) };
        var border = new Rectangle { Stroke = Brushes.Cyan, StrokeThickness = 2, IsHitTestVisible = false };
        canvas.Children.Add(border);
        var selector = new Window
        {
            Left = 0, Top = 0, Width = SystemParameters.PrimaryScreenWidth, Height = SystemParameters.PrimaryScreenHeight,
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true,
            Background = Brushes.Transparent, Topmost = true, ShowInTaskbar = false,
            Content = canvas, Cursor = System.Windows.Input.Cursors.Cross
        };
        (System.Drawing.Rectangle, Rect)? selected = null;
        Point? origin = null;
        selector.PreviewKeyDown += (_, args) => { if (args.Key == System.Windows.Input.Key.Escape) selector.Close(); };
        canvas.MouseLeftButtonDown += (_, args) => { origin = args.GetPosition(canvas); canvas.CaptureMouse(); };
        canvas.MouseMove += (_, args) =>
        {
            if (origin is not Point anchor) return;
            var rect = new Rect(anchor, args.GetPosition(canvas));
            Canvas.SetLeft(border, rect.X);
            Canvas.SetTop(border, rect.Y);
            border.Width = rect.Width;
            border.Height = rect.Height;
        };
        canvas.MouseLeftButtonUp += (_, args) =>
        {
            if (origin is not Point anchor) return;
            canvas.ReleaseMouseCapture();
            var rect = new Rect(anchor, args.GetPosition(canvas));
            if (rect.Width < 30 || rect.Height < 15) return;
            var first = canvas.PointToScreen(rect.TopLeft);
            var last = canvas.PointToScreen(rect.BottomRight);
            var bounds = System.Drawing.Rectangle.FromLTRB((int)first.X, (int)first.Y, (int)last.X, (int)last.Y);
            selected = (bounds, rect);
            selector.Close();
        };
        using var registration = token.Register(() => selector.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (selector.IsVisible) selector.Close();
        })));
        selector.ShowDialog();
        return selected;
    }

    private static async Task<string> ReadSubtitleAsync(OcrEngine ocr, System.Drawing.Rectangle area)
    {
        using var bitmap = new System.Drawing.Bitmap(area.Width, area.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
            graphics.CopyFromScreen(area.Location, System.Drawing.Point.Empty, area.Size);
        var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, area.Width, area.Height),
            System.Drawing.Imaging.ImageLockMode.ReadOnly, bitmap.PixelFormat);
        var pixels = new byte[area.Width * area.Height * 4];
        try
        {
            for (int row = 0; row < area.Height; row++)
                Marshal.Copy(data.Scan0 + row * data.Stride, pixels, row * area.Width * 4, area.Width * 4);
        }
        finally { bitmap.UnlockBits(data); }
        using var image = SoftwareBitmap.CreateCopyFromBuffer(CryptographicBuffer.CreateFromByteArray(pixels),
            BitmapPixelFormat.Bgra8, area.Width, area.Height, BitmapAlphaMode.Ignore);
        var result = await ocr.RecognizeAsync(image);
        return result.Text.Trim();
    }

    private static async Task<string> TranslateAsync(string text, string key, string region, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post,
            "https://api.cognitive.microsofttranslator.com/translate?api-version=3.0&from=en&to=ar");
        request.Headers.Add("Ocp-Apim-Subscription-Key", key);
        if (region.Length > 0) request.Headers.Add("Ocp-Apim-Subscription-Region", region);
        request.Content = JsonContent.Create(new[] { new { Text = text } });
        using var response = await Translator.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        return json.RootElement[0].GetProperty("translations")[0].GetProperty("text").GetString() ?? "";
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(nint window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(nint window, int index, int value);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(nint window);
}
