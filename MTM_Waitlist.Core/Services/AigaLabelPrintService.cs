using System.Globalization;

using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Printing;
using Microsoft.UI.Xaml.Shapes;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Models;

using Windows.Foundation;
using Windows.Graphics.Printing;
using Windows.Storage.Streams;

namespace MTM_Waitlist.Module_Core.Services;

/// <summary>
/// Fixed-layout AIGA production label print document. It mirrors the active Visual reports:
/// <c>MTAIGARPT1</c> Finished Part Label and <c>MTAIGARPT2</c> In Process Part Label.
/// </summary>
/// <remarks>
/// The design canvas is 792 × 612 design units (the 11 × 8.5 inch landscape sheet in points), wrapped in a
/// Viewbox so the printer page scales it to fit. The Windows print dialog chooses the queue.
/// </remarks>
public sealed class AigaLabelPrintService
{
    private const double DesignWidth = 792;
    private const double DesignHeight = 612;
    private const string FontArial = "Arial";
    private const string FontTimes = "Times New Roman";
    private const string FontCode39 = "Code 39 JK";
    private const string CompanyName = "Manitowoc Tool and Manufacturing, LLC";

    // DirectWrite's default line box starts the first baseline at (ascent + lineGap / 2) / unitsPerEm
    // of the font size. The reference label's text is positioned by baseline, so these factors turn a
    // baseline into the Canvas.Top a TextBlock needs.
    private const double ArialBaselineFactor = 0.921630859375;
    private const double TimesBaselineFactor = 0.912353515625;
    private const double Code39BaselineFactor = 0.845;

    // Shrink-to-fit stops here: a printed label smaller than this is worse than one that merely fills its box.
    private const double MinimumFittedFontSize = 8;

    private static readonly SolidColorBrush s_black = new(Colors.Black);
    private static readonly SolidColorBrush s_white = new(Colors.White);
    private static readonly SolidColorBrush s_green = new(ColorHelper.FromArgb(0xFF, 0x00, 0xFF, 0x00));
    private static readonly SolidColorBrush s_yellow = new(ColorHelper.FromArgb(0xFF, 0xFF, 0xFF, 0x00));
    private static readonly SolidColorBrush s_pink = new(ColorHelper.FromArgb(0xFF, 0xFF, 0xA0, 0xFA));

    private Window? _window;
    private PrintDocument? _printDocument;
    private AigaLabelResolution? _currentResolution;
    private string _currentLoadQty = string.Empty;
    private string _currentEmployeeId = string.Empty;
    private DateTimeOffset _currentPrintedAt = DateTimeOffset.Now;
    private BitmapImage? _logoImage;
    private readonly List<UIElement> _pages = new();

    public bool IsRegistered { get; private set; }

    public async Task<bool> PrintAsync(
        Window window,
        AigaLabelResolution resolution,
        string loadQty,
        string employeeId)
    {
        if (!IsRegistered)
        {
            Register(window);
        }

        if (!IsRegistered || _printDocument is null || !PrintSessionHost.IsSupported())
        {
            return false;
        }

        _currentResolution = resolution;
        _currentLoadQty = loadQty;
        _currentEmployeeId = employeeId;
        _currentPrintedAt = DateTimeOffset.Now;
        await EnsureLogoAsync();

        return await PrintSessionHost.ShowPrintDialogAsync(
            window,
            _printDocument,
            "AIGA Label Report",
            PrintOrientation.Landscape);
    }

    public void Register(Window window)
    {
        if (IsRegistered)
        {
            return;
        }

        try
        {
            if (!PrintSessionHost.EnsureRegistered(window))
            {
                IsRegistered = false;
                return;
            }

            _window = window;
            _printDocument = new PrintDocument();
            _printDocument.Paginate += OnPaginate;
            _printDocument.GetPreviewPage += OnGetPreviewPage;
            _printDocument.AddPages += OnAddPages;
            IsRegistered = true;
        }
        catch (Exception exception)
        {
            AppLog.Warn(
                "Printing",
                $"The AIGA label print manager could not be registered: {exception.GetType().Name}: {exception.Message}");

            IsRegistered = false;
        }
    }

    public void Unregister()
    {
        if (_printDocument is not null)
        {
            _printDocument.Paginate -= OnPaginate;
            _printDocument.GetPreviewPage -= OnGetPreviewPage;
            _printDocument.AddPages -= OnAddPages;
        }

        if (_window is not null)
        {
            PrintSessionHost.Unregister(_window);
        }

        _window = null;
        _printDocument = null;
        _pages.Clear();
        IsRegistered = false;
    }

    private async Task EnsureLogoAsync()
    {
        if (_logoImage is not null)
        {
            return;
        }

        var logoPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Brand", "aiga-label-logo.jpg");
        try
        {
            if (!File.Exists(logoPath))
            {
                AppLog.Warn("Printing", $"The AIGA label logo is missing at '{logoPath}'; the label prints without it.");
                return;
            }

            var bytes = await File.ReadAllBytesAsync(logoPath);
            using var stream = new InMemoryRandomAccessStream();
            using (var writer = new DataWriter(stream))
            {
                writer.WriteBytes(bytes);
                await writer.StoreAsync();
                await writer.FlushAsync();
                writer.DetachStream();
            }

            stream.Seek(0);
            var image = new BitmapImage();
            await image.SetSourceAsync(stream);
            _logoImage = image;
        }
        catch (Exception exception)
        {
            AppLog.Warn(
                "Printing",
                $"The AIGA label logo could not be loaded from '{logoPath}': {exception.GetType().Name}: {exception.Message}");
        }
    }

    private void OnPaginate(object sender, PaginateEventArgs e)
    {
        _pages.Clear();
        var pageDescription = e.PrintTaskOptions.GetPageDescription(0);
        var pageWidth = Math.Max(1, pageDescription.PageSize.Width);
        var pageHeight = Math.Max(1, pageDescription.PageSize.Height);
        _pages.Add(BuildPage(pageWidth, pageHeight));
        _printDocument?.SetPreviewPageCount(_pages.Count, PreviewPageCountType.Final);
    }

    private void OnGetPreviewPage(object sender, GetPreviewPageEventArgs e)
    {
        if (_printDocument is not null && e.PageNumber >= 1 && e.PageNumber <= _pages.Count)
        {
            _printDocument.SetPreviewPage(e.PageNumber, _pages[e.PageNumber - 1]);
        }
    }

    private void OnAddPages(object sender, AddPagesEventArgs e)
    {
        if (_printDocument is null)
        {
            return;
        }

        foreach (var page in _pages)
        {
            _printDocument.AddPage(page);
        }

        _printDocument.AddPagesComplete();
    }

    private FrameworkElement BuildPage(double pageWidth, double pageHeight)
    {
        var design = BuildDesign();
        var page = new Grid
        {
            Width = pageWidth,
            Height = pageHeight,
            Background = s_white,
        };
        page.Children.Add(new Viewbox
        {
            Width = pageWidth,
            Height = pageHeight,
            Stretch = Stretch.Uniform,
            Child = design,
        });
        return page;
    }

    private Canvas BuildDesign()
    {
        var resolution = _currentResolution ?? new AigaLabelResolution();
        return resolution.IsInProcessPart
            ? BuildInProcessDesign(resolution)
            : BuildFinishedDesign(resolution);
    }

    private Canvas BuildFinishedDesign(AigaLabelResolution resolution)
    {
        var canvas = NewCanvas();

        // Title bar (green fill) and form title.
        AddBox(canvas, 36.6, 36.0, 317.52, 23.4, s_green, null, 0);
        AddText(canvas, resolution.LabelTitle, 36.6, 55.08, 20.045, FontArial, bold: true, width: 317.52, alignment: TextAlignment.Center);

        AddText(canvas, CompanyName, 42.12, 75.24, 17.017, FontArial);
        AddLogo(canvas, 513.12, 78.96, 243.96, 138.48);

        // Barcodes and their human-readable field values.
        AddText(canvas, resolution.PartBarcodeText, 43.345, 154.655, 72.104, FontCode39);
        AddText(canvas, "PART: ", 36.0, 196.8, 13.051, FontArial);
        AddText(canvas, resolution.PartNumber, 78.35, 196.8, 45.065, FontTimes);
        AddText(canvas, resolution.PartDescription, 36.01, 244.43, 28.048, FontTimes, width: 721.8, wrap: true);

        AddLine(canvas, 36.0, 262.56, 721.8);
        AddLine(canvas, 36.0, 363.36, 721.8);
        AddLine(canvas, 36.0, 416.76, 721.8);

        AddText(canvas, "QTY: ", 56.28, 340.68, 12.041, FontArial);
        AddText(canvas, _currentLoadQty, 96.37, 340.67, 48.093, FontArial);
        AddText(canvas, AigaLabelResolution.LoadQtyBarcodeText(_currentLoadQty), 276.97, 340.688, 72.104, FontCode39);

        // The right-hand box is blank on the finished label.
        AddBox(canvas, 523.63, 277.0, 230.73, 73.55, null, s_black, 0.36075);

        // Date, time and employee ID.
        AddText(canvas, "Date:", 54.84, 399.72, 12.041, FontArial);
        AddText(canvas, _currentPrintedAt.ToString("MM/dd/yyyy", CultureInfo.InvariantCulture), 97.68, 399.72, 20.045, FontArial);
        AddText(canvas, _currentPrintedAt.ToString("hh:mm:ss tt", CultureInfo.InvariantCulture), 271.08, 399.72, 20.045, FontArial);
        AddText(canvas, "Employee ID:", 438.6, 399.72, 12.041, FontArial);
        AddText(canvas, _currentEmployeeId, 512.76, 399.73, 24.011, FontArial);

        // Work-order barcode, display value and revision.
        AddText(canvas, resolution.WorkOrderBarcodeText, 126.49, 484.318, 60.062, FontCode39);
        AddText(canvas, resolution.WorkOrderDisplay, 284.17, 514.32, 32.014, FontArial);
        AddText(canvas, resolution.Revision, 658.2, 514.33, 10.022, FontArial, width: 100);

        return canvas;
    }

    private Canvas BuildInProcessDesign(AigaLabelResolution resolution)
    {
        var canvas = NewCanvas();

        // In-process template: yellow title bar, large full-width next-step band, smaller top barcode and logo.
        AddBox(canvas, 36.65, 36.65, 267.72, 21.51, s_yellow, null, 0);
        AddText(canvas, resolution.LabelTitle, 36.65, 54.18, 19.0, FontArial, bold: true, width: 267.72, alignment: TextAlignment.Center);
        AddText(canvas, CompanyName, 37.45, 74.1, 16.5, FontArial);
        AddLogo(canvas, 537.5, 79.0, 217.5, 122.3);

        AddText(canvas, resolution.PartBarcodeText, 121.91, 143.42, 58.75, FontCode39);
        AddText(canvas, "PART:", 56.57, 184.85, 11.0, FontArial);
        AddText(canvas, resolution.PartNumber, 100.39, 185.65, 42.5, FontTimes);
        AddText(canvas, resolution.PartDescription, 42.23, 228.68, 34.5, FontTimes, width: 714.0, wrap: true);

        AddLine(canvas, 35.86, 249.39, 721.08, 1.8);
        AddLine(canvas, 35.86, 303.57, 721.08, 1.8);
        AddLine(canvas, 35.86, 409.55, 721.08, 1.8);
        AddLine(canvas, 35.86, 505.16, 721.08, 1.8);

        AddText(canvas, "QTY:", 39.04, 294.81, 10.5, FontArial);
        AddText(canvas, _currentLoadQty, 70.91, 294.81, 32.0, FontArial);
        AddText(canvas, AigaLabelResolution.LoadQtyBarcodeText(_currentLoadQty), 214.33, 294.81, 47.5, FontCode39);

        AddText(canvas, "Date:", 363.33, 294.81, 10.5, FontArial);
        AddText(canvas, _currentPrintedAt.ToString("MM/dd/yyyy", CultureInfo.InvariantCulture), 398.39, 294.81, 16.0, FontArial);
        AddText(canvas, _currentPrintedAt.ToString("hh:mm:ss tt", CultureInfo.InvariantCulture), 507.55, 294.81, 16.0, FontArial);
        AddText(canvas, "Employee ID:", 616.71, 294.81, 10.5, FontArial);
        AddText(canvas, _currentEmployeeId, 687.62, 294.81, 16.0, FontArial);

        const double nextOperationBoxLeft = 80.47;
        const double nextOperationBoxWidth = 119.52;
        const double nextResourceBoxLeft = 311.54;
        const double nextResourceBoxWidth = 435.84;

        AddCenteredLabel(canvas, "Next Operation Step:", nextOperationBoxLeft + (nextOperationBoxWidth / 2), 346.6, 18.5, FontArial);
        AddText(canvas, "Next Resource ID:", 432.65, 346.6, 18.5, FontArial);
        AddBox(canvas, nextOperationBoxLeft, 352.18, nextOperationBoxWidth, 55.77, s_pink, null, 0);
        AddBox(canvas, nextResourceBoxLeft, 352.18, nextResourceBoxWidth, 55.77, s_pink, null, 0);

        // Both values are centered across their pink highlight and shrunk to fit, so a long value stays inside
        // its highlight instead of running past its right edge.
        AddCenteredFittedText(canvas, resolution.NextOperation, nextOperationBoxLeft, nextOperationBoxWidth, 398.39, 49.0, FontArial);
        AddCenteredFittedText(canvas, resolution.NextResourceId, nextResourceBoxLeft, nextResourceBoxWidth, 398.39, 44.5, FontArial);

        AddText(canvas, resolution.WorkOrderBarcodeText, 36.0, 475.68, 58.4, FontCode39, width: 721.8, alignment: TextAlignment.Center);
        AddText(canvas, resolution.WorkOrderDisplay, 36.0, 499.58, 24.5, FontArial, width: 721.8, alignment: TextAlignment.Center);
        AddText(canvas, resolution.Revision, 648.58, 516.31, 9.8, FontArial);

        return canvas;
    }

    private static Canvas NewCanvas() => new()
    {
        Width = DesignWidth,
        Height = DesignHeight,
        Background = s_white,
    };

    private void AddLogo(Canvas canvas, double left, double top, double width, double height)
    {
        if (_logoImage is null)
        {
            return;
        }

        var logo = new Image
        {
            Width = width,
            Height = height,
            Stretch = Stretch.Uniform,
            Source = _logoImage,
        };
        Canvas.SetLeft(logo, left);
        Canvas.SetTop(logo, top);
        canvas.Children.Add(logo);
    }

    private static void AddText(
        Canvas canvas,
        string text,
        double left,
        double baseline,
        double fontSize,
        string fontFamily,
        bool bold = false,
        double width = double.NaN,
        TextAlignment alignment = TextAlignment.Left,
        bool wrap = false)
    {
        var block = new TextBlock
        {
            Text = text ?? string.Empty,
            FontSize = fontSize,
            FontFamily = new FontFamily(fontFamily),
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            Foreground = s_black,
            TextAlignment = alignment,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MaxLines = wrap ? 1 : 0,
            TextTrimming = wrap ? TextTrimming.CharacterEllipsis : TextTrimming.None,
        };
        if (!double.IsNaN(width))
        {
            block.Width = width;
        }

        Canvas.SetLeft(block, left);
        Canvas.SetTop(block, baseline - BaselineFactor(fontFamily) * fontSize);
        canvas.Children.Add(block);
    }

    private static double BaselineFactor(string fontFamily) => fontFamily switch
    {
        FontTimes => TimesBaselineFactor,
        FontCode39 => Code39BaselineFactor,
        _ => ArialBaselineFactor,
    };

    /// <summary>
    /// Draws a single line of text centered across a highlight of <paramref name="width"/> starting at
    /// <paramref name="left"/>, at <paramref name="baseline"/> when it fits there at <paramref name="fontSize"/>
    /// and at the largest smaller size that fits when it does not.
    /// </summary>
    private static void AddCenteredFittedText(
        Canvas canvas,
        string text,
        double left,
        double width,
        double baseline,
        double fontSize,
        string fontFamily)
    {
        var block = new TextBlock
        {
            Text = text ?? string.Empty,
            FontSize = fontSize,
            FontFamily = new FontFamily(fontFamily),
            Foreground = s_black,
            TextWrapping = TextWrapping.NoWrap,
        };

        var fittedSize = FitFontSize(block, width, fontSize);

        // Width and alignment are set only after measuring: an explicit Width makes DesiredSize report that
        // width instead of the natural text width, which would hide the overflow the fit is there to find.
        block.FontSize = fittedSize;
        block.Width = width;
        block.TextAlignment = TextAlignment.Center;

        Canvas.SetLeft(block, left);
        Canvas.SetTop(block, baseline - BaselineFactor(fontFamily) * fittedSize);
        canvas.Children.Add(block);
    }

    /// <summary>
    /// Draws a single line of text centered horizontally on <paramref name="centerX"/> at the given baseline,
    /// at its own width so the whole label stays visible either side of the point it is centered on.
    /// </summary>
    private static void AddCenteredLabel(
        Canvas canvas,
        string text,
        double centerX,
        double baseline,
        double fontSize,
        string fontFamily)
    {
        var block = new TextBlock
        {
            Text = text ?? string.Empty,
            FontSize = fontSize,
            FontFamily = new FontFamily(fontFamily),
            Foreground = s_black,
            TextWrapping = TextWrapping.NoWrap,
        };

        block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(block, centerX - (block.DesiredSize.Width / 2));
        Canvas.SetTop(block, baseline - BaselineFactor(fontFamily) * fontSize);
        canvas.Children.Add(block);
    }

    /// <summary>
    /// Measures a single-line block with unbounded width (offering it the box width would hide the overflow)
    /// and steps its font size down until the line fits <paramref name="availableWidth"/>, then returns the size
    /// it settled on.
    /// </summary>
    private static double FitFontSize(TextBlock block, double availableWidth, double fontSize)
    {
        const int maxPasses = 8;
        var fitted = fontSize;
        for (var pass = 0; pass < maxPasses; pass++)
        {
            block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var next = NextFittedFontSize(block.DesiredSize.Width, availableWidth, fitted);
            if (next >= fitted)
            {
                break;
            }

            fitted = next;
            block.FontSize = fitted;
        }

        return fitted;
    }

    /// <summary>
    /// The font size to try next for a line measured at <paramref name="currentFontSize"/>: the same size when
    /// it already fits the available width or is already at the floor, otherwise a proportionally smaller size
    /// rounded down to half a point and at least half a point smaller, so a caller's measure loop always ends.
    /// </summary>
    internal static double NextFittedFontSize(
        double measuredWidth,
        double availableWidth,
        double currentFontSize,
        double minFontSize = MinimumFittedFontSize)
    {
        if (!double.IsFinite(measuredWidth) || !double.IsFinite(availableWidth) || !double.IsFinite(currentFontSize))
        {
            return currentFontSize;
        }

        if (!double.IsFinite(minFontSize) || minFontSize < 0)
        {
            minFontSize = 0;
        }

        if (availableWidth <= 0 || currentFontSize <= minFontSize || measuredWidth <= availableWidth)
        {
            return currentFontSize;
        }

        var exact = currentFontSize * (availableWidth / measuredWidth);
        var stepped = Math.Floor(exact * 2) / 2;
        return Math.Max(minFontSize, Math.Min(currentFontSize - 0.5, stepped));
    }

    private static void AddLine(Canvas canvas, double left, double top, double width, double height = 2.4)
    {
        AddBox(canvas, left, top, width, height, s_black, null, 0);
    }

    private static void AddBox(
        Canvas canvas,
        double left,
        double top,
        double width,
        double height,
        Brush? fill,
        Brush? stroke,
        double strokeThickness)
    {
        var rectangle = new Rectangle
        {
            Width = width,
            Height = height,
            Fill = fill,
            Stroke = stroke,
            StrokeThickness = strokeThickness,
        };
        Canvas.SetLeft(rectangle, left);
        Canvas.SetTop(rectangle, top);
        canvas.Children.Add(rectangle);
    }
}
