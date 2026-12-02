using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AudioFool.Core.Art;
using Wpf.Ui.Controls;

namespace AudioFool;

/// <summary>
/// A plain viewer for one album cover, sized to the image's own shape.
/// Zooms inside its frame (2026-11-30, the user's request): the wheel or a touchpad
/// pinch at the pointer, + and − at the centre, 0 back to the whole cover; a drag
/// moves a zoomed cover. Closes on Escape, or on another double-click - the same
/// gesture that opened it.
/// </summary>
public partial class ArtWindow : FluentWindow
{
    private readonly BitmapSource _art;
    private readonly string _caption;
    private readonly ArtZoom _zoom;
    private readonly MatrixTransform _transform = new();

    /// <summary>The file's own width, which the bitmap may be capped below.</summary>
    private readonly int _nativeWidth;

    /// <summary>Where the last drag move was, in the frame; null when not dragging.</summary>
    private Point? _dragFrom;

    private bool _nativeAsked;

    public ArtWindow(BitmapSource art, string caption, Window owner)
    {
        InitializeComponent();
        Services.OwnerActivation.Attach(this);

        Owner = owner;
        // The title bar shows the window's Title (theme.dialogTitle).
        Title = caption;
        // The file's own size and format when known: the bitmap is capped at
        // 2,000 px, so its size alone would under-report a larger cover. Not the
        // caption again: the title bar says it (UI/UX review, 2026-11-22).
        var info = Services.AlbumArtService.InfoFor(art);
        _caption = info is not null
            ? $"{info.SizeText} · {info.FormatText}"
            : $"{art.PixelWidth} × {art.PixelHeight}";
        Caption.Text = _caption;
        _art = art;
        ArtImage.Source = art;
        ArtImage.RenderTransform = _transform;

        _nativeWidth = info?.Width ?? art.PixelWidth;
        _zoom = new ArtZoom(_nativeWidth);
        ArtView.SizeChanged += (_, _) =>
        {
            _zoom.SetFrame(ArtView.ActualWidth, ArtView.ActualHeight);
            ShowZoom();
        };
        ArtView.LostMouseCapture += (_, _) =>
        {
            _dragFrom = null;
            ShowPointer();
        };
        Loaded += (_, _) =>
        {
            _zoom.SetPixelsPerDip(VisualTreeHelper.GetDpi(this).PixelsPerDip);
            ShowZoom();
        };

        SizeToArt(art, owner);
    }

    /// <summary>
    /// Matches the window to the cover's aspect ratio, so a square cover doesn't
    /// sit in a tall window with dead space above and below. Only the cover is
    /// scaled; the title bar, caption, margins and frame keep their size.
    /// Clamped to the work area of the owner's monitor, and positioned over the
    /// owner as it is on screen rather than the screen centre.
    /// </summary>
    private void SizeToArt(BitmapSource art, Window owner)
    {
        var n = Theming.TokenResources.Current!.Numbers;
        var frame = 2 * n["layout.panelBorder"];
        // DesiredSize includes the caption's margin.
        Caption.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var chromeX = (2 * n["layout.windowMarginX"]) + frame;
        var chromeY = n["layout.titleBarHeight"] + Caption.DesiredSize.Height + frame;
        var margin = n["artViewer.screenMargin"];

        var work = Services.DialogPlacement.WorkAreaOf(owner);
        var maxWidth = work.Width - margin - chromeX;
        var maxHeight = work.Height - margin - chromeY;

        // Never blow a small cover up past its own resolution - it would just be
        // a soft, magnified version of itself.
        var scale = Math.Min(1.0, Math.Min(maxWidth / art.PixelWidth, maxHeight / art.PixelHeight));

        // Whole pixels, so the centred cover and its frame land on the pixel grid.
        // The caption's measured height isn't whole, so the sums are rounded up.
        Width = Math.Max(MinWidth, Math.Ceiling(Math.Floor(art.PixelWidth * scale) + chromeX));
        Height = Math.Max(MinHeight, Math.Ceiling(Math.Floor(art.PixelHeight * scale) + chromeY));

        Services.DialogPlacement.CentreOverOwner(this, owner, Width, Height);
    }

    /// <summary>
    /// Puts the zoom on screen: the cover's scale and place in the frame, clipped
    /// to it, the pointer, and the zoom level after the caption while zoomed in
    /// ("3000 × 3000 · JPG · 250%"). The whole cover isn't clipped: a clip there
    /// shifts some of its pixels by a level against the viewer before zoom
    /// (ThemeLab, 1,331 pixels).
    /// </summary>
    private void ShowZoom()
    {
        _transform.Matrix = new Matrix(_zoom.Zoom, 0, 0, _zoom.Zoom, _zoom.OffsetX, _zoom.OffsetY);
        ArtView.ClipToBounds = _zoom.IsZoomed;
        ShowPointer();
        Caption.Text = _zoom.IsZoomed ? $"{_caption} · {_zoom.Percent:0}%" : _caption;
        LoadNativeWhenNeeded();
    }

    /// <summary>
    /// Over a zoomed cover, an open hand, closed while it is being dragged (the
    /// user's request, 2026-11-30); the arrow at the whole cover, with nothing to drag.
    /// </summary>
    private void ShowPointer() =>
        ArtView.Cursor = !_zoom.IsZoomed ? null
            : _dragFrom is null ? Services.HandCursors.Open(this)
            : Services.HandCursors.Closed(this);

    /// <summary>
    /// Zoomed past what the capped copy holds, swaps in the file decoded at its own
    /// size, once. Until it is decoded the copy shows, enlarged.
    /// </summary>
    private async void LoadNativeWhenNeeded()
    {
        if (_nativeAsked || _nativeWidth <= _art.PixelWidth || _zoom.ShownPixelWidth <= _art.PixelWidth)
            return;

        _nativeAsked = true;
        var art = _art;
        var native = await Task.Run(() => Services.AlbumArtService.DecodeNative(art));
        if (native is not null && IsVisible)
            ArtImage.Source = native;
    }

    /// <summary>
    /// Escape, or Ctrl+D, the shortcut that opens the viewer (the user's call,
    /// session 46). A held Ctrl+D only opens it: the repeats land here.
    /// </summary>
    internal static bool ClosesOn(Key key, ModifierKeys modifiers, bool isRepeat) =>
        key is Key.Escape || (key is Key.D && modifiers == ModifierKeys.Control && !isRepeat);

    /// <summary>
    /// +1 for a step in (+, the = key beside it on some layouts, or the keypad's),
    /// −1 for a step out, 0 for the whole cover; null for any other key. With Ctrl
    /// too, as in a browser; not with Alt or the Windows key, which are the system's.
    /// </summary>
    internal static int? ZoomKey(Key key, ModifierKeys modifiers)
    {
        if ((modifiers & (ModifierKeys.Alt | ModifierKeys.Windows)) != 0)
            return null;

        return key switch
        {
            Key.OemPlus or Key.Add => +1,
            Key.OemMinus or Key.Subtract => -1,
            Key.D0 or Key.NumPad0 => 0,
            _ => null,
        };
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (ClosesOn(e.Key, Keyboard.Modifiers, e.IsRepeat))
        {
            Close();
            e.Handled = true;
            return;
        }

        if (ZoomKey(e.Key, Keyboard.Modifiers) is { } step)
        {
            if (step == 0)
                _zoom.Reset();
            else
                _zoom.Step(step);

            ShowZoom();
            e.Handled = true;
            return;
        }

        base.OnPreviewKeyDown(e);
    }

    /// <summary>
    /// The wheel zooms at the pointer, anywhere in the window (over the caption,
    /// at the frame's nearest edge). A precision touchpad's pinch arrives as the
    /// wheel with Ctrl held, so it zooms too.
    /// </summary>
    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        var at = e.GetPosition(ArtView);
        _zoom.ZoomByWheel(e.Delta, at.X, at.Y);
        ShowZoom();
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            Close();
            e.Handled = true;
            return;
        }

        // A press on a zoomed cover starts a drag.
        var at = e.GetPosition(ArtView);
        if (_zoom.IsZoomed && new Rect(ArtView.RenderSize).Contains(at) && ArtView.CaptureMouse())
        {
            _dragFrom = at;
            ShowPointer();
            e.Handled = true;
            return;
        }

        base.OnMouseLeftButtonDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (_dragFrom is not { } from)
            return;

        var at = e.GetPosition(ArtView);
        _zoom.PanBy(at.X - from.X, at.Y - from.Y);
        _dragFrom = at;
        ShowZoom();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (_dragFrom is not null)
        {
            ArtView.ReleaseMouseCapture();
            e.Handled = true;
            return;
        }

        base.OnMouseLeftButtonUp(e);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        _zoom.SetPixelsPerDip(newDpi.PixelsPerDip);
        ShowZoom();
    }
}
