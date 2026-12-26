namespace AutoDock.DesktopUI;

/// <summary>Double-buffered scrollable panel with smooth wheel scrolling.</summary>
internal class DoubleBufferedPanel : Panel
{
    public DoubleBufferedPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        SetStyle(ControlStyles.Selectable, true);
        Scroll += (_, _) => Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (FindForm() == Form.ActiveForm) Focus();
    }

    internal bool ScrollByDelta(int delta)
    {
        if (AutoScrollMinSize.Height <= ClientSize.Height || delta == 0) return false;
        var currentY = -AutoScrollPosition.Y;
        var nextY = ComputeNextScrollY(currentY, AutoScrollMinSize.Height, ClientSize.Height, delta);
        if (nextY == currentY) return true;
        AutoScrollPosition = new Point(-AutoScrollPosition.X, nextY);
        Invalidate();
        return true;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (ScrollByDelta(e.Delta))
        {
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
            return;
        }

        base.OnMouseWheel(e);
    }

    internal static int ComputeNextScrollY(int currentY, int contentHeight, int viewportHeight, int delta)
    {
        var maxY = Math.Max(0, contentHeight - viewportHeight);
        var step = Math.Max(28, SystemInformation.MouseWheelScrollLines * 28 / 3);
        return Math.Clamp(currentY - Math.Sign(delta) * step, 0, maxY);
    }
}
