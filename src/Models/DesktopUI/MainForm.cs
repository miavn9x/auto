using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
using AutoDock.DeviceResearch.Models;
using AutoDock.DeviceResearch.Persistence;
using AutoDock.DeviceResearch.Services;
using AutoDock.EmulatorControl.Services;
using AutoDock.V2.Services;

namespace AutoDock.App;

internal sealed partial class MainForm : Form
{
    private const string AdbPath = @"C:\Program Files\BlueStacks_nxt\HD-Adb.exe";
    // Palette matching the dark reference UI
    private static readonly Color WindowBg = Color.FromArgb(14, 19, 25);
    private static readonly Color TitleBarBg = Color.FromArgb(24, 31, 39);
    private static readonly Color PanelBg = Color.FromArgb(20, 26, 33);
    private static readonly Color RowHoverBg = Color.FromArgb(27, 36, 46);
    private static readonly Color RowSelectedBg = Color.FromArgb(34, 57, 78);
    private static readonly Color PillBg = Color.FromArgb(29, 38, 49);
    private static readonly Color BorderColor = Color.FromArgb(38, 50, 64);
    private static readonly Color CheckboxBorder = Color.FromArgb(115, 130, 145);
    private static readonly Color TextPrimary = Color.FromArgb(228, 235, 242);
    private static readonly Color TextMuted = Color.FromArgb(145, 160, 175);
    private static readonly Color AccentRed = Color.FromArgb(238, 57, 77);
    private static readonly Color OnlineBlue = Color.FromArgb(56, 159, 214);

    private readonly List<DeviceRow> rows = [];
    private readonly HashSet<string> startRequestedKeys = new(StringComparer.Ordinal);
    private readonly HashSet<string> unsupportedAutoLoggedKeys = new(StringComparer.Ordinal);
    private readonly HashSet<string> runtimeCheckQueuedKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<string, GameRecoveryState> gameRecoveryStates = new(StringComparer.Ordinal);
    private readonly List<string> globalLogs = [];
    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 5000 };
    private readonly DoubleBufferedPanel deviceListPanel = new();
    private readonly DoubleBufferedPanel leftListPanel = new();
    private readonly Panel configurationPanel = new();
    private readonly RichTextBox activityLogBox = new();
    private readonly Label adbBadge = new();
    private readonly Label deviceCountLabel = new();
    private readonly Label activeDeviceBadge = new();
    private readonly ToolTip toolTip = new();
    private Button? saveListButton;
    private readonly BlueStacksInstanceService blueStacksInstances = new();
    private readonly GameRuntimeMonitor gameRuntimeMonitor = new(AdbPath);
    private readonly GameLaunchService gameLauncher = new(AdbPath);
    private readonly GameEventBannerService gameEventBannerService = new(AdbPath);
    private readonly GameAccountConflictService gameAccountConflictService = new(AdbPath);
    private readonly DeviceOperationCoordinator deviceOperations = new();
    private DeviceResearchService deviceResearchService = null!;
    private bool listDirty;
    private bool shuttingDown;

    private TabButtonControl? activitiesTab;
    private TabButtonControl? configurationTab;
    private IMessageFilter? wheelFilter;
    private enum LeftPanelTab { Activities, Configuration }
    private LeftPanelTab activeLeftPanelTab = LeftPanelTab.Activities;
    private string? activeDeviceKey;
    private int hoveredDeviceIndex = -1;
    private int hoveredDeviceDeleteIndex = -1;
    private int hoveredDeviceMenuIndex = -1;
    private int hoveredActivityIndex = -1;
    private int hoveredActivitySettingsIndex = -1;
    private string? selectedActivitySettingsTitle;
    private string? lastDeviceSummary;
    private string? lastAdbError;
    private bool scanning;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

    private const int WmNclButtonDown = 0xA1;
    private const int WmNcHitTest = 0x84;
    private const int WmMouseWheel = 0x020A;
    private const int HtCaption = 0x2;
    private const int HtLeft = 10;
    private const int HtRight = 11;
    private const int HtTop = 12;
    private const int HtTopLeft = 13;
    private const int HtTopRight = 14;
    private const int HtBottom = 15;
    private const int HtBottomLeft = 16;
    private const int HtBottomRight = 17;
    private const int ResizeBorder = 6;

    public MainForm()
    {
        Text = "AutoDock 1.0.0.0";
        Size = new Size(800, 560);
        MinimumSize = new Size(640, 480);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        BackColor = WindowBg;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 9f);
        DoubleBuffered = true;
        Padding = new Padding(3);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = WindowBg,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 340));

        root.Controls.Add(BuildTitleBar(), 0, 0);
        root.Controls.Add(BuildDeviceSection(), 0, 1);
        root.Controls.Add(BuildWorkArea(), 0, 2);
        Controls.Add(root);

        Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        };

        LoadSavedEmulators();
        AddLog("AutoDock 1.0.0.0");
        AddLog("Mở AutoDock: công tắc tổng auto mặc định OFF cho mọi giả lập; checkbox chức năng con chỉ là cấu hình.");
        AddLog("ADB tự cập nhật danh sách giả lập mỗi 5 giây. Chọn/bỏ chọn để theo dõi.");
        AddLog("Giám sát process game, activity và phản hồi ADB; chỉ tự phục hồi game khi checkbox auto bật.");
        AddLog("Chưa có connector game; tác vụ và nhận thưởng chưa khả dụng.");
        AddLog("Thu nhỏ: AutoDock tiếp tục chạy trong khay. Bấm X hoặc chọn Thoát hẳn: dừng AutoDock và toàn bộ auto.");
        InitializeBackgroundMode();

        Shown += async (_, _) =>
        {
            var workingArea = Screen.PrimaryScreen?.WorkingArea ?? Screen.FromHandle(Handle).WorkingArea;
            MaximizedBounds = workingArea;
            Location = new Point(
                workingArea.Left + Math.Max(0, (workingArea.Width - Width) / 2),
                workingArea.Top + Math.Max(0, (workingArea.Height - Height) / 2));
            wheelFilter ??= new MouseWheelFilter(this);
            Application.AddMessageFilter(wheelFilter);
            await RefreshDevicesAsync();
            refreshTimer.Start();
        };
        refreshTimer.Tick += async (_, _) => await RefreshDevicesAsync();
        FormClosed += (_, _) =>
        {
            refreshTimer.Stop();
            if (wheelFilter is not null) Application.RemoveMessageFilter(wheelFilter);
        };
    }

}
