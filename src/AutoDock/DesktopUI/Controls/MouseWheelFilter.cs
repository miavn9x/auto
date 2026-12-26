namespace AutoDock.DesktopUI;

internal sealed class MouseWheelFilter(MainForm owner) : IMessageFilter
{
    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg != MainForm.WmMouseWheel || Form.ActiveForm != owner) return false;

        var rawWParam = m.WParam.ToInt64();
        var delta = unchecked((short)((rawWParam >> 16) & 0xFFFF));
        if (delta == 0) return false;

        var cursor = Cursor.Position;
        if (IsInside(owner.deviceListPanel, cursor))
            return owner.deviceListPanel.ScrollByDelta(delta);

        if (owner.leftListPanel.Visible && IsInside(owner.leftListPanel, cursor))
            return owner.leftListPanel.ScrollByDelta(delta);

        if (owner.configurationPanel.Visible && IsInside(owner.configurationPanel, cursor))
            return ScrollPanel(owner.configurationPanel, delta);

        return false;
    }

    private static bool IsInside(Control control, Point screenPoint) =>
        control.Visible && control.ClientRectangle.Contains(control.PointToClient(screenPoint));

    private static bool ScrollPanel(ScrollableControl panel, int delta)
    {
        var contentHeight = panel.DisplayRectangle.Height;
        if (contentHeight <= panel.ClientSize.Height) return false;
        var currentY = -panel.AutoScrollPosition.Y;
        var nextY = DoubleBufferedPanel.ComputeNextScrollY(currentY, contentHeight, panel.ClientSize.Height, delta);
        panel.AutoScrollPosition = new Point(-panel.AutoScrollPosition.X, nextY);
        return true;
    }
}
