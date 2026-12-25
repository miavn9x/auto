using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
using AutoDock.DeviceResearch.Models;
using AutoDock.DeviceResearch.Persistence;
using AutoDock.DeviceResearch.Services;
using AutoDock.EmulatorControl.Services;
using AutoDock.V2.Services;

namespace AutoDock.App;

internal sealed partial class MainForm
{
    private sealed class DoubleBufferedPanel : Panel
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
    }

    private static int ComputeNextScrollY(int currentY, int contentHeight, int viewportHeight, int delta)
    {
        var maxY = Math.Max(0, contentHeight - viewportHeight);
        var step = Math.Max(28, SystemInformation.MouseWheelScrollLines * 28 / 3);
        return Math.Clamp(currentY - Math.Sign(delta) * step, 0, maxY);
    }

    private sealed class MouseWheelFilter(MainForm owner) : IMessageFilter
    {
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != WmMouseWheel || Form.ActiveForm != owner) return false;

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
            var nextY = ComputeNextScrollY(currentY, contentHeight, panel.ClientSize.Height, delta);
            panel.AutoScrollPosition = new Point(-panel.AutoScrollPosition.X, nextY);
            return true;
        }
    }

    private sealed class TabButtonControl : Control
    {
        private bool isActive;

        public TabButtonControl(string text, bool active)
        {
            Text = text;
            isActive = active;
            AutoSize = false;
            Height = 28;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            Cursor = Cursors.Hand;
            Margin = new Padding(0, 0, 12, 0);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            Width = TextRenderer.MeasureText(text, Font).Width + 10;
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool IsActive
        {
            get => isActive;
            set
            {
                if (isActive == value) return;
                isActive = value;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(PanelBg);
            var color = isActive ? AccentRed : TextPrimary;
            TextRenderer.DrawText(
                e.Graphics,
                Text,
                Font,
                new Rectangle(0, 0, Width, Height - 4),
                color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            if (isActive)
            {
                using var pen = new Pen(AccentRed, 2);
                e.Graphics.DrawLine(pen, 2, Height - 2, Width - 3, Height - 2);
            }
        }
    }

    private sealed class DeviceRow(DeviceResearchRecord profile, List<ActivityItem> activities)
    {
        public DeviceResearchRecord Profile { get; } = profile;
        public bool Selected { get => Profile.AutoRequested; set => Profile.AutoRequested = value; }
        public string Key => Profile.Key;
        public string Name => Profile.DisplayName;
        public string Serials => string.Join(" · ", Profile.Serials);
        public string State => !Profile.IsPresent ? "OFFLINE" : Profile.LastKnownState;
        public string Game => Profile.Game;
        public string? CurrentSerial { get; set; }
        public bool CurrentSerialAmbiguous { get; set; }
        public bool GameInstalled => !string.Equals(Profile.Game, "Chưa cài", StringComparison.OrdinalIgnoreCase);
        public GameRuntimeSnapshot? RuntimeStatus { get; set; }
        public string? EventBannerCheckProcessId { get; set; }
        public string? EventBannerHandledProcessId { get; set; }
        public string? EventBannerLastMessage { get; set; }
        public DateTimeOffset EventBannerCheckUntilUtc { get; set; }
        public string? AccountConflictPendingProcessId { get; set; }
        public string? AccountConflictHandledProcessId { get; set; }
        public CancellationTokenSource? AccountConflictRestartCancellation { get; set; }
        public List<ActivityItem> Activities { get; } = activities;
        public List<string> Logs { get; } = [];
    }

    private sealed class ActivityItem(string title, string statusBadge, string note)
    {
        public bool Enabled { get; set; }
        public string Title { get; } = title;
        public string StatusBadge { get; } = statusBadge;
        public string Note { get; } = note;
    }

    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkMenuColorTable()) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var rect = new Rectangle(Point.Empty, e.Item.Size);
            using var bg = new SolidBrush(e.Item.Selected ? RowSelectedBg : TitleBarBg);
            e.Graphics.FillRectangle(bg, rect);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = TextPrimary;
            base.OnRenderItemText(e);
        }
    }

    private sealed class DarkMenuColorTable : ProfessionalColorTable
    {
        public override Color MenuBorder => BorderColor;
        public override Color MenuItemBorder => BorderColor;
        public override Color MenuItemSelected => RowSelectedBg;
        public override Color ToolStripDropDownBackground => TitleBarBg;
        public override Color SeparatorDark => BorderColor;
        public override Color SeparatorLight => BorderColor;
    }
}
