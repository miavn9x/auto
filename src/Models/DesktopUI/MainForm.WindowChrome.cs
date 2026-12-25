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
    private static void DrawCheckbox(Graphics g, Rectangle rect, bool isChecked)
    {
        using var pen = new Pen(isChecked ? OnlineBlue : CheckboxBorder, 1.3f);
        g.DrawRectangle(pen, rect);
        if (!isChecked) return;

        using var checkPen = new Pen(OnlineBlue, 1.8f);
        g.DrawLines(checkPen,
        [
            new Point(rect.Left + 3, rect.Top + 7),
            new Point(rect.Left + 6, rect.Top + 10),
            new Point(rect.Left + 11, rect.Top + 4)
        ]);
    }

    private static void DrawEmulatorIcon(Graphics g, int x, int y)
    {
        // Minimal stacked layers icon inspired by BlueStacks
        using var green = new SolidBrush(Color.FromArgb(62, 185, 95));
        using var blue = new SolidBrush(Color.FromArgb(50, 145, 220));
        using var orange = new SolidBrush(Color.FromArgb(230, 140, 45));
        g.FillRectangle(blue, x, y + 8, 13, 4);
        g.FillRectangle(orange, x, y + 4, 13, 4);
        g.FillRectangle(green, x, y, 13, 4);
    }

    private Button TitleIconButton(string text, string tip)
    {
        var btn = new Button
        {
            Text = text,
            Width = 30,
            Height = 32,
            FlatStyle = FlatStyle.Flat,
            BackColor = TitleBarBg,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9f),
            Margin = new Padding(0),
            TabStop = false
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = RowHoverBg;
        toolTip.SetToolTip(btn, tip);
        return btn;
    }

    private void DragWindow(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(Handle, WmNclButtonDown, HtCaption, 0);
    }

    private void ToggleMaximize()
    {
        MaximizedBounds = Screen.FromHandle(Handle).WorkingArea;
        WindowState = WindowState == FormWindowState.Maximized
            ? FormWindowState.Normal
            : FormWindowState.Maximized;
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != WmNcHitTest || WindowState != FormWindowState.Normal) return;

        var raw = m.LParam.ToInt64();
        var screenPoint = new Point(unchecked((short)(raw & 0xFFFF)), unchecked((short)((raw >> 16) & 0xFFFF)));
        var p = PointToClient(screenPoint);

        var left = p.X <= ResizeBorder;
        var right = p.X >= ClientSize.Width - ResizeBorder;
        var top = p.Y <= ResizeBorder;
        var bottom = p.Y >= ClientSize.Height - ResizeBorder;

        if (top && left) m.Result = (IntPtr)HtTopLeft;
        else if (top && right) m.Result = (IntPtr)HtTopRight;
        else if (bottom && left) m.Result = (IntPtr)HtBottomLeft;
        else if (bottom && right) m.Result = (IntPtr)HtBottomRight;
        else if (left) m.Result = (IntPtr)HtLeft;
        else if (right) m.Result = (IntPtr)HtRight;
        else if (top) m.Result = (IntPtr)HtTop;
        else if (bottom) m.Result = (IntPtr)HtBottom;
    }

}
