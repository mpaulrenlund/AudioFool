namespace AudioFool.Core.Settings;

/// <summary>
/// Where the mini player opens: the bottom-right corner of the main display's work
/// area (the screen less the taskbar), a margin in from both edges, every time it
/// opens (the user's call, 2026-12-07). Nothing is remembered between uses, so it
/// never opens on a monitor that has gone.
/// </summary>
public static class MiniPlayerPlacement
{
    /// <summary>
    /// The window's top-left corner, in the work area's units. A window too big for
    /// the corner keeps its top-left on the work area rather than going off it.
    /// </summary>
    public static (double Left, double Top) BottomRight(
        double workLeft, double workTop, double workRight, double workBottom,
        double width, double height, double margin) =>
        (Math.Max(workLeft, workRight - width - margin),
         Math.Max(workTop, workBottom - height - margin));
}
