using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
using AutoDock.DeviceResearch.Models;
using AutoDock.DeviceResearch.Persistence;
using AutoDock.DeviceResearch.Services;
using AutoDock.EmulatorControl.Services;
using AutoDock.GameConnection.Services;

namespace AutoDock.DesktopUI;

internal sealed partial class MainForm : Form
{
    private static readonly string AdbPath = AdbExecutableLocator.Resolve();
    private static readonly TimeSpan RuntimeCheckInterval = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan AnrCheckInterval = TimeSpan.FromMinutes(5);

    private readonly List<DeviceRow> rows = [];
    private readonly HashSet<string> startRequestedKeys = new(StringComparer.Ordinal);
    private readonly HashSet<string> unsupportedAutoLoggedKeys = new(StringComparer.Ordinal);
    private readonly HashSet<string> unsupportedActivityLoggedKeys = new(StringComparer.Ordinal);
    private readonly HashSet<string> dailyTaskPanelDispatchedKeys = new(StringComparer.Ordinal);
    private readonly HashSet<string> dailyTaskDispatchInFlightKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CancellationTokenSource> heroRecruitmentRetryCancellations = new(StringComparer.Ordinal);
    private readonly HashSet<string> runtimeCheckQueuedKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CancellationTokenSource> loginClaimCancellations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, GameRecoveryState> gameRecoveryStates = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTimeOffset> runtimeCheckCompletedUtc = new(StringComparer.Ordinal);
    private readonly List<string> globalLogs = [];
    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 15000 };
    internal readonly DeviceListView deviceListPanel = new();
    internal readonly ActivityListView leftListPanel = new();
    internal readonly ActivityConfigurationPanel configurationPanel = new();
    internal readonly ActivityLogView activityLogView = new();
    private TitleBarControl? titleBar;
    private readonly Label activeDeviceBadge = new();
    private readonly ToolTip toolTip = new();
    private readonly BlueStacksInstanceService blueStacksInstances = new(AdbPath);
    private readonly AdbDeviceService adbDevices = new(AdbPath);
    private readonly LdPlayerInstanceService ldPlayerInstances = new(AdbPath);
    private readonly GameRuntimeMonitor gameRuntimeMonitor = new(AdbPath);
    private readonly GameLaunchService gameLauncher = new(AdbPath);
    private readonly CocosTaskPanelOpener cocosTaskPanelOpener = new(AdbPath);
    private readonly HeroRecruitmentTask1002Executor heroRecruitmentTask1002Executor;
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
    internal const int WmMouseWheel = 0x020A;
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
        heroRecruitmentTask1002Executor = new HeroRecruitmentTask1002Executor(cocosTaskPanelOpener);
        Text = "AutoDock 1.0.0.0";
        Size = new Size(800, 560);
        MinimumSize = new Size(640, 480);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        BackColor = DarkPalette.WindowBg;
        ForeColor = DarkPalette.TextPrimary;
        Font = new Font("Segoe UI", 9f);
        DoubleBuffered = true;
        Padding = new Padding(3);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = DarkPalette.WindowBg,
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
            using var pen = new Pen(DarkPalette.BorderColor, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        };

        LoadSavedEmulators();
        AddLog("AutoDock 1.0.0.0");
        AddLog("Đã mở AutoDock. Công tắc tự động mặc định tắt; cấu hình chức năng được giữ nguyên.");
        AddLog("Danh sách giả lập tự cập nhật mỗi 15 giây; chọn giả lập để theo dõi.");
        AddLog("Theo dõi game và tự khởi động lại khi công tắc tự động bật.");
        AddLog("Hỗ trợ thử nhận Nhiệm vụ Đăng nhập khi bật Làm nhiệm vụ ngày.");
        AddLog("Thu nhỏ sẽ chạy nền trong khay; bấm X để thoát hẳn.");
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
