using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AutoDock.GameConnection.Services;

internal sealed record CocosTaskClaimMarker(
    bool DailyAvailable,
    int SelectedIndex,
    bool TaskRowFound,
    int? StateIndex,
    bool ClaimInvoked,
    bool ResponseCallbackObserved,
    bool AlreadyClaimed,
    bool RewardClaimedObserved,
    bool? ProgressComplete,
    string? Error);

/// <summary>
/// Opens the daily TaskView and performs the bounded task 1001 login reward claim
/// through the verified Cocos JavaScript bridge. A client callback is never
/// treated as independent server confirmation.
/// </summary>
public sealed class CocosTaskPanelOpener(string adbPath)
{
    private static readonly TimeSpan AdbTimeout = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan CompileTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan HelperTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan LogcatWaitTimeout = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan LogcatPollInterval = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan LogcatCommandTimeout = TimeSpan.FromSeconds(8);
    private static readonly SemaphoreSlim HelperCompileGate = new(1, 1);
    private readonly AdbCommandRunner adb = new(adbPath);

    public async Task<string> ClaimLoginTask1001Async(
        string serial,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serial);

        var pidResult = await adb.RunAsync(
            ["-s", serial, "shell", "pidof", AdbDeviceService.GamePackage],
            AdbTimeout,
            cancellationToken);
        var gamePid = ExtractFirstPid(pidResult.Output);
        if (pidResult.ExitCode != 0 || gamePid is null)
            throw new InvalidOperationException(
                $"Game chưa chạy trên {serial}. Hãy mở game trước.");

        var javacPath = FindJavaTool("javac.exe");
        var javaPath = FindJavaTool("java.exe");
        var classDirectory = await EnsureCompiledHelperAsync(javacPath, cancellationToken);
        int? forwardPort = null;

        try
        {
            var forwardResult = await adb.RunAsync(
                ["-s", serial, "forward", "tcp:0", $"jdwp:{gamePid}"],
                AdbTimeout,
                cancellationToken);
            var portText = forwardResult.Output.Trim();
            if (forwardResult.ExitCode != 0 ||
                !int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out var port) ||
                port <= 0)
            {
                throw new InvalidOperationException(
                    "Không kết nối được với game để nhận thưởng.");
            }
            forwardPort = port;

            var requestId = Guid.NewGuid().ToString("N");
            var resultMarker = $"AUTODOCK_DAILY_RESULT:{requestId}:";
            var javascript = BuildClaimJavascript(resultMarker);
            var helperResult = await RunProcessAsync(
                javaPath,
                [
                    "--add-modules", "jdk.jdi",
                    "-cp", classDirectory,
                    "CocosGameThreadInvoke",
                    port.ToString(CultureInfo.InvariantCulture),
                    javascript
                ],
                HelperTimeout,
                cancellationToken);
            if (helperResult.ExitCode != 0)
                throw new InvalidOperationException(
                    "Không gửi được yêu cầu nhận thưởng đến game.");

            var marker = await WaitForMarkerAsync(serial, resultMarker, cancellationToken);
            if (marker is null)
                throw new InvalidOperationException(
                    $"Không nhận được phản hồi từ game trong {LogcatWaitTimeout.TotalSeconds:0} giây.");

            var message = ValidateClaimMarker(marker, serial);

            var pidAfterResult = await adb.RunAsync(
                ["-s", serial, "shell", "pidof", AdbDeviceService.GamePackage],
                AdbTimeout,
                cancellationToken);
            var pidAfter = ExtractFirstPid(pidAfterResult.Output);
            if (pidAfterResult.ExitCode != 0 ||
                !string.Equals(pidAfter, gamePid, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Game đã khởi động lại trong lúc nhận thưởng; chưa xác định được trạng thái nhận thưởng.");
            }

            return message;
        }
        finally
        {
            if (forwardPort is int activePort)
            {
                try
                {
                    await adb.RunAsync(
                        ["-s", serial, "forward", "--remove", $"tcp:{activePort}"],
                        TimeSpan.FromSeconds(8),
                        CancellationToken.None);
                }
                catch (Exception ex) when (ex is IOException or TimeoutException or InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    // Best-effort cleanup of a temporary JDWP forward.
                }
            }

        }
    }

    internal async Task<string> InvokeJavascriptAndReadMarkerAsync(
        string serial,
        string resultMarker,
        string javascript,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serial);
        ArgumentException.ThrowIfNullOrWhiteSpace(resultMarker);
        ArgumentException.ThrowIfNullOrWhiteSpace(javascript);

        var pidResult = await adb.RunAsync(
            ["-s", serial, "shell", "pidof", AdbDeviceService.GamePackage], AdbTimeout, cancellationToken);
        var gamePid = ExtractFirstPid(pidResult.Output);
        if (pidResult.ExitCode != 0 || gamePid is null)
            throw new InvalidOperationException($"Game chưa chạy trên {serial}.");

        var javacPath = FindJavaTool("javac.exe");
        var javaPath = FindJavaTool("java.exe");
        var classDirectory = await EnsureCompiledHelperAsync(javacPath, cancellationToken);
        int? forwardPort = null;
        try
        {
            var forward = await adb.RunAsync(
                ["-s", serial, "forward", "tcp:0", $"jdwp:{gamePid}"], AdbTimeout, cancellationToken);
            if (forward.ExitCode != 0 ||
                !int.TryParse(forward.Output.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port <= 0)
                throw new InvalidOperationException("Không kết nối được với game qua JDWP.");
            forwardPort = port;

            var helper = await RunProcessAsync(
                javaPath,
                ["--add-modules", "jdk.jdi", "-cp", classDirectory,
                 "CocosGameThreadInvoke", port.ToString(CultureInfo.InvariantCulture), javascript],
                HelperTimeout,
                cancellationToken);
            if (helper.ExitCode != 0)
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(helper.Error) ? "Gọi Cocos game thread thất bại." : helper.Error.Trim());

            var deadline = DateTime.UtcNow + LogcatWaitTimeout;
            while (DateTime.UtcNow < deadline)
            {
                var logcat = await adb.RunAsync(
                    ["-s", serial, "logcat", "-d", "-t", "3000", "-s", "Cocos:D", "*:S"],
                    LogcatCommandTimeout,
                    cancellationToken);
                var payload = FindLatestMarkerPayload(logcat.Output, resultMarker);
                if (!string.IsNullOrWhiteSpace(payload))
                {
                    var pidAfterResult = await adb.RunAsync(
                        ["-s", serial, "shell", "pidof", AdbDeviceService.GamePackage], AdbTimeout, cancellationToken);
                    if (pidAfterResult.ExitCode != 0 ||
                        !string.Equals(ExtractFirstPid(pidAfterResult.Output), gamePid, StringComparison.Ordinal))
                        throw new InvalidOperationException("Game process đã đổi trong lúc chạy Chiêu Mộ.");
                    return payload;
                }
                await Task.Delay(LogcatPollInterval, cancellationToken);
            }
            throw new TimeoutException("Game chưa trả marker kết quả trong thời gian chờ.");
        }
        finally
        {
            if (forwardPort is int activePort)
            {
                try
                {
                    await adb.RunAsync(["-s", serial, "forward", "--remove", $"tcp:{activePort}"],
                        TimeSpan.FromSeconds(8), CancellationToken.None);
                }
                catch (Exception ex) when (ex is IOException or TimeoutException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
            }
        }
    }

    internal Task TapRecruitmentResultContinueAsync(
        string serial,
        CancellationToken cancellationToken = default) =>
        TapScreenFractionAsync(serial, 0.50, 0.79, cancellationToken);

    internal async Task ReturnFromRecruitmentToTaskViewAsync(
        string serial,
        bool resultPopupOpen,
        CancellationToken cancellationToken = default)
    {
        if (resultPopupOpen)
        {
            await TapScreenFractionAsync(serial, 0.50, 0.54, cancellationToken);
            await Task.Delay(500, cancellationToken);
        }

        await TapScreenFractionAsync(serial, 0.06, 0.93, cancellationToken);
    }

    private async Task TapScreenFractionAsync(
        string serial,
        double xFraction,
        double yFraction,
        CancellationToken cancellationToken)
    {
        var sizeResult = await adb.RunAsync(
            ["-s", serial, "shell", "wm", "size"],
            AdbTimeout,
            cancellationToken);
        if (sizeResult.ExitCode != 0)
            throw new InvalidOperationException("Không đọc được kích thước màn hình để bấm nút Chiêu Mộ.");

        var sizeText = sizeResult.Output
            .Split(new[] { (char)13, (char)10 }, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line[(line.LastIndexOf(':') + 1)..].Trim())
            .LastOrDefault(value => value.Contains('x'));
        var dimensions = sizeText?.Split('x', StringSplitOptions.TrimEntries);
        if (dimensions is not { Length: 2 } ||
            !int.TryParse(dimensions[0], NumberStyles.None, CultureInfo.InvariantCulture, out var width) ||
            !int.TryParse(dimensions[1], NumberStyles.None, CultureInfo.InvariantCulture, out var height) ||
            width <= 0 || height <= 0)
        {
            throw new InvalidOperationException("Kích thước màn hình giả lập không hợp lệ.");
        }

        var x = Math.Clamp((int)Math.Round(width * xFraction), 1, width - 1);
        var y = Math.Clamp((int)Math.Round(height * yFraction), 1, height - 1);
        var tapResult = await adb.RunAsync(
            ["-s", serial, "shell", "input", "tap",
             x.ToString(CultureInfo.InvariantCulture), y.ToString(CultureInfo.InvariantCulture)],
            AdbTimeout,
            cancellationToken);
        if (tapResult.ExitCode != 0)
            throw new InvalidOperationException("Không gửi được thao tác chạm tới màn hình Chiêu Mộ.");
    }

    private static async Task<string> EnsureCompiledHelperAsync(
        string javacPath,
        CancellationToken cancellationToken)
    {
        var assembly = typeof(CocosTaskPanelOpener).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith("CocosGameThreadInvoke.java", StringComparison.Ordinal));
        if (resourceName is null)
            throw new InvalidOperationException("Thiếu thành phần kết nối game trong AutoDock.");

        await using var resource = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("Không đọc được thành phần kết nối game.");
        using var helperBytes = new MemoryStream();
        await resource.CopyToAsync(helperBytes, cancellationToken);

        var cacheKeyBytes = helperBytes.ToArray()
            .Concat(Encoding.UTF8.GetBytes(javacPath))
            .ToArray();
        var cacheKey = Convert.ToHexString(SHA256.HashData(cacheKeyBytes));
        var cacheDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AutoDock",
            "cocos-js-helper",
            cacheKey);
        var compiledClassPath = Path.Combine(cacheDirectory, "CocosGameThreadInvoke.class");
        if (File.Exists(compiledClassPath)) return cacheDirectory;

        await HelperCompileGate.WaitAsync(cancellationToken);
        try
        {
            if (File.Exists(compiledClassPath)) return cacheDirectory;

            var stagingDirectory = Path.Combine(
                Path.GetTempPath(),
                "autodock-cocos-js-compile-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stagingDirectory);
            try
            {
                var helperPath = Path.Combine(stagingDirectory, "CocosGameThreadInvoke.java");
                await File.WriteAllBytesAsync(helperPath, helperBytes.ToArray(), cancellationToken);
                var compiled = await RunProcessAsync(
                    javacPath,
                    ["--add-modules", "jdk.jdi", "-d", stagingDirectory, helperPath],
                    CompileTimeout,
                    cancellationToken);
                if (compiled.ExitCode != 0)
                    throw new InvalidOperationException(
                        "Không khởi tạo được kết nối điều khiển game.");

                Directory.CreateDirectory(cacheDirectory);
                foreach (var classFile in Directory.GetFiles(stagingDirectory, "*.class"))
                {
                    File.Copy(
                        classFile,
                        Path.Combine(cacheDirectory, Path.GetFileName(classFile)),
                        overwrite: true);
                }
            }
            finally
            {
                try
                {
                    if (Directory.Exists(stagingDirectory))
                        Directory.Delete(stagingDirectory, recursive: true);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // A locked temporary compile directory must not mask the result.
                }
            }
        }
        finally
        {
            HelperCompileGate.Release();
        }

        return cacheDirectory;
    }

    internal static string BuildClaimJavascript(string resultMarker)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resultMarker);

        const string claimTaskExpressionTemplate = """
const comp = view._mc_daily_task || {};
const findRenderedRow = () => {
    const list = comp._lst_daily_task;
    const rows = list && list._children ? list._children : [];
    return rows.find(candidate => candidate && candidate.name === "1001" && candidate.itemData && Number(candidate.itemData.id) === 1001);
};
const findModelTask = () => {
    const collections = [];
    if (comp._taskResp) {
        if (comp._taskResp.dailyTask) collections.push(comp._taskResp.dailyTask);
        if (comp._taskResp.dailyTasks) collections.push(comp._taskResp.dailyTasks);
    }
    if (comp._dailyTasks) collections.push(comp._dailyTasks);
    for (const collection of collections) {
        const candidates = Array.isArray(collection) ? collection : [collection];
        const task = candidates.find(candidate => candidate && Number(candidate.id) === 1001);
        if (task) return task;
    }
    return null;
};
const isTaskClaimed = (row, task) => !!(row && row._ctl_state && row._ctl_state.selectedIndex === 2) || !!(row && row._task && row._task.rewardClaimed === true) || !!(row && row.itemData && row.itemData.rewardClaimed === true) || !!(task && task.rewardClaimed === true);
const emitClaimMarker = payload => console.log("__MARKER__" + JSON.stringify(payload));
const inspectTask = waitDeadline => {
    const row = findRenderedRow();
    const task = findModelTask();
    const data = row && row.itemData ? row.itemData : task;
    const stateIndex = row && row._ctl_state ? row._ctl_state.selectedIndex : -1;
    const progressComplete = data && data.progress !== undefined && data.targetProgress !== undefined ? Number(data.progress) >= Number(data.targetProgress) : null;
    if (isTaskClaimed(row, task)) {
        emitClaimMarker({ dailyAvailable, selectedIndex, taskId: 1001, taskRowFound: !!row, stateIndex, claimInvoked: false, responseCallbackObserved: true, alreadyClaimed: true, rewardClaimedObserved: true, progressComplete, error: null });
        return;
    }
    if (!row) {
        if (Date.now() < waitDeadline) {
            setTimeout(() => inspectTask(waitDeadline), 150);
            return;
        }
        emitClaimMarker({ dailyAvailable, selectedIndex, taskId: 1001, taskRowFound: false, stateIndex: -1, claimInvoked: false, responseCallbackObserved: false, alreadyClaimed: false, rewardClaimedObserved: false, progressComplete, error: "Task 1001 rendered row was not found by ID" });
        return;
    }
    if (stateIndex === 0 || progressComplete === false) {
        emitClaimMarker({ dailyAvailable, selectedIndex, taskId: 1001, taskRowFound: true, stateIndex, claimInvoked: false, responseCallbackObserved: false, alreadyClaimed: false, rewardClaimedObserved: false, progressComplete, error: "Task 1001 is not completed yet" });
        return;
    }
    if (stateIndex !== 1) {
        emitClaimMarker({ dailyAvailable, selectedIndex, taskId: 1001, taskRowFound: true, stateIndex, claimInvoked: false, responseCallbackObserved: false, alreadyClaimed: false, rewardClaimedObserved: false, progressComplete, error: "Task 1001 is not in claim-ready state" });
        return;
    }
    if (typeof row._onBtnOperate !== "function") {
        emitClaimMarker({ dailyAvailable, selectedIndex, taskId: 1001, taskRowFound: true, stateIndex, claimInvoked: false, responseCallbackObserved: false, alreadyClaimed: false, rewardClaimedObserved: false, progressComplete, error: "Task 1001 operate handler is unavailable" });
        return;
    }
    row._onBtnOperate();
    const responseDeadline = Date.now() + 30000;
    const waitForResponse = () => {
        const currentRow = findRenderedRow();
        const currentTask = findModelTask();
        const responseCallbackObserved = isTaskClaimed(currentRow, currentTask) || isTaskClaimed(row, null) || !!(row._task && row._task.rewardClaimed === true) || !!(row.itemData && row.itemData.rewardClaimed === true);
        if (responseCallbackObserved || Date.now() >= responseDeadline) {
            emitClaimMarker({ dailyAvailable, selectedIndex, taskId: 1001, taskRowFound: true, stateIndex, claimInvoked: true, responseCallbackObserved, alreadyClaimed: false, rewardClaimedObserved: responseCallbackObserved, progressComplete: true, serverReadback: "not independently verified", error: responseCallbackObserved ? null : "Task 1001 claim callback was not observed within 30 seconds" });
            return;
        }
        setTimeout(waitForResponse, 150);
    };
    setTimeout(waitForResponse, 100);
};
inspectTask(Date.now() + 2000);
""";
        var claimTaskExpression = claimTaskExpressionTemplate.Replace("__MARKER__", resultMarker, StringComparison.Ordinal);
        const string template = """
(() => {
    if (typeof System === 'undefined' || typeof System.get !== 'function') throw new Error('Cocos module registry unavailable');
    const ui = System.get('chunks:///_virtual/UIManager.ts').UIManager;
    const win = System.get('chunks:///_virtual/UIWindowType.ts').UIWindowType;
    if (!ui || !win || !ui.instance || typeof ui.instance.show !== 'function') throw new Error('UIManager.show unavailable');
    const manager = ui.instance;
    const taskViewType = win.TASK_VIEW;
    const alreadyOpen = manager._windows.some(candidate => candidate && candidate.cfg && candidate.cfg.id === taskViewType);
    if (!alreadyOpen) manager.show(taskViewType, 1);
    const deadline = Date.now() + 10000;
    const selectDailyTab = () => {
        const entry = manager._windows.find(candidate => candidate && candidate.cfg && candidate.cfg.id === taskViewType);
        const view = entry && entry.view;
        if (view && typeof view._onBtnDailyTask === 'function') {
            const dailyAvailable = !!view._isDailyOpen;
            view._onBtnDailyTask();
            const selectedIndex = view._ctl_panel ? view._ctl_panel.selectedIndex : -1;
            __CLAIM_TASK_EXPRESSION__
            return;
        }
        if (Date.now() >= deadline) {
            console.log('__MARKER__' + JSON.stringify({ dailyAvailable: false, selectedIndex: -1, error: 'TaskView did not load' }));
            return;
        }
        setTimeout(selectDailyTab, 100);
    };
    setTimeout(selectDailyTab, 100);
})();
""";
        return template
            .Replace("__CLAIM_TASK_EXPRESSION__", claimTaskExpression, StringComparison.Ordinal)
            .Replace("__MARKER__", resultMarker, StringComparison.Ordinal);
    }

    internal static CocosTaskClaimMarker ParseClaimMarker(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new JsonException("Marker không phải JSON object.");

        return new CocosTaskClaimMarker(
            ReadBoolean(root, "dailyAvailable"),
            ReadInteger(root, "selectedIndex", -1),
            ReadBoolean(root, "taskRowFound"),
            ReadNullableInteger(root, "stateIndex"),
            ReadBoolean(root, "claimInvoked"),
            ReadBoolean(root, "responseCallbackObserved"),
            ReadBoolean(root, "alreadyClaimed"),
            ReadBoolean(root, "rewardClaimedObserved"),
            ReadNullableBoolean(root, "progressComplete"),
            ReadString(root, "error"));
    }

    internal static string? FindLatestMarkerPayload(string logcatOutput, string resultMarker)
    {
        ArgumentNullException.ThrowIfNull(logcatOutput);
        ArgumentException.ThrowIfNullOrWhiteSpace(resultMarker);

        string? payload = null;
        foreach (var line in logcatOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var markerIndex = line.IndexOf(resultMarker, StringComparison.Ordinal);
            if (markerIndex >= 0)
                payload = line[(markerIndex + resultMarker.Length)..].Trim();
        }
        return payload;
    }

    internal static string ValidateClaimMarker(CocosTaskClaimMarker marker, string serial)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serial);

        const string notReceived = "Nhiệm vụ Đăng nhập: chưa nhận được.";
        if (!marker.DailyAvailable ||
            marker.SelectedIndex != 1 ||
            (!marker.AlreadyClaimed && !marker.TaskRowFound))
        {
            throw new InvalidOperationException(notReceived);
        }
        if (marker.AlreadyClaimed)
            return "Nhiệm vụ Đăng nhập: đã xong.";
        if (!marker.ClaimInvoked)
        {
            if (marker.ProgressComplete == false)
                return notReceived;
            throw new InvalidOperationException(notReceived);
        }
        if (!marker.ResponseCallbackObserved || !marker.RewardClaimedObserved)
            throw new InvalidOperationException(notReceived);

        return "Nhiệm vụ Đăng nhập: đã nhận.";
    }

    private async Task<CocosTaskClaimMarker?> WaitForMarkerAsync(
        string serial,
        string resultMarker,
        CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + LogcatWaitTimeout;
        while (true)
        {
            var logcat = await adb.RunAsync(
                ["-s", serial, "logcat", "-d", "-t", "3000", "-s", "Cocos:D", "*:S"],
                LogcatCommandTimeout,
                cancellationToken);
            var payload = FindLatestMarkerPayload(logcat.Output, resultMarker);
            if (!string.IsNullOrWhiteSpace(payload))
            {
                try
                {
                    return ParseClaimMarker(payload);
                }
                catch (JsonException ex)
                {
                    throw new InvalidOperationException("Không đọc được kết quả phản hồi từ game.", ex);
                }
            }

            if (DateTime.UtcNow >= deadline) return null;
            await Task.Delay(LogcatPollInterval, cancellationToken);
        }
    }

    private static async Task ExtractHelperAsync(string destinationPath, CancellationToken cancellationToken)
    {
        var assembly = typeof(CocosTaskPanelOpener).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith("CocosGameThreadInvoke.java", StringComparison.Ordinal));
        if (resourceName is null)
            throw new InvalidOperationException("Thiếu thành phần kết nối game trong AutoDock.");

        await using var resource = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("Không đọc được thành phần kết nối game.");
        await using var destination = new FileStream(
            destinationPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 8192,
            useAsync: true);
        await resource.CopyToAsync(destination, cancellationToken);
    }

    private static string FindJavaTool(string executableName)
    {
        var candidates = new List<string>();
        var javaHome = Environment.GetEnvironmentVariable("JAVA_HOME");
        if (!string.IsNullOrWhiteSpace(javaHome))
            candidates.Add(Path.Combine(javaHome.Trim().Trim('"'), "bin", executableName));

        var path = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(path))
        {
            foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var cleaned = directory.Trim().Trim('"');
                if (cleaned.Length > 0)
                    candidates.Add(Path.Combine(cleaned, executableName));
            }
        }

        return candidates
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(File.Exists)
            ?? throw new FileNotFoundException(
                "Thiếu Java để kết nối với game. Hãy cài JDK và thêm vào PATH hoặc JAVA_HOME.",
                executableName);
    }

    private static string? ExtractFirstPid(string output)
    {
        var first = output.Trim()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault();
        return first is not null && first.All(char.IsAsciiDigit) ? first : null;
    }

    private static bool ReadBoolean(JsonElement root, string propertyName) =>
        root.TryGetProperty(propertyName, out var property) &&
        property.ValueKind == JsonValueKind.True;

    private static int ReadInteger(JsonElement root, string propertyName, int fallback) =>
        root.TryGetProperty(propertyName, out var property) &&
        property.ValueKind == JsonValueKind.Number &&
        property.TryGetInt32(out var value)
            ? value
            : fallback;

    private static int? ReadNullableInteger(JsonElement root, string propertyName) =>
        root.TryGetProperty(propertyName, out var property) &&
        property.ValueKind == JsonValueKind.Number &&
        property.TryGetInt32(out var value)
            ? value
            : null;

    private static bool? ReadNullableBoolean(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var property)) return null;
        return property.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }

    private static string? ReadString(JsonElement root, string propertyName) =>
        root.TryGetProperty(propertyName, out var property) &&
        property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;

    private static async Task<ToolProcessResult> RunProcessAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var argument in arguments) startInfo.ArgumentList.Add(argument);

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
            throw new InvalidOperationException("Không khởi chạy được thành phần kết nối game.");

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            var outputTask = process.StandardOutput.ReadToEndAsync(timeoutSource.Token);
            var errorTask = process.StandardError.ReadToEndAsync(timeoutSource.Token);
            await process.WaitForExitAsync(timeoutSource.Token);
            return new ToolProcessResult(process.ExitCode, await outputTask, await errorTask);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            TryKill(process);
            throw new TimeoutException(
                $"Bước kết nối game quá thời gian chờ ({timeout.TotalSeconds:0} giây); đã dừng.");
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            throw;
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // The process may have exited between the check and Kill.
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Best-effort termination.
        }
    }

    private sealed record ToolProcessResult(int ExitCode, string Output, string Error);
}
