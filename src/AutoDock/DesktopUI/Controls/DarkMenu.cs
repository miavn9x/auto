namespace AutoDock.DesktopUI;

internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer() : base(new DarkMenuColorTable()) { }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var rect = new Rectangle(Point.Empty, e.Item.Size);
        using var bg = new SolidBrush(e.Item.Selected ? DarkPalette.RowSelectedBg : DarkPalette.TitleBarBg);
        e.Graphics.FillRectangle(bg, rect);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(DarkPalette.BorderColor, 1);
        e.Graphics.DrawRectangle(pen, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = DarkPalette.TextPrimary;
        base.OnRenderItemText(e);
    }
}

internal sealed class DarkMenuColorTable : ProfessionalColorTable
{
    public override Color MenuBorder => DarkPalette.BorderColor;
    public override Color MenuItemBorder => DarkPalette.BorderColor;
    public override Color MenuItemSelected => DarkPalette.RowSelectedBg;
    public override Color ToolStripDropDownBackground => DarkPalette.TitleBarBg;
    public override Color SeparatorDark => DarkPalette.BorderColor;
    public override Color SeparatorLight => DarkPalette.BorderColor;
}
