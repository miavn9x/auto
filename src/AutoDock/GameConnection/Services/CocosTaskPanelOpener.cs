using System.Diagnostics;
using System.Text;

namespace AutoDock.GameConnection.Services;

/// <summary>Requests the game's daily task panel through the verified Cocos JavaScript bridge.</summary>
internal sealed class CocosTaskPanelOpener
{
    private static readonly TimeSpan ProcessTimeout = TimeSpan.FromSeconds(40);

    public async Task<string> OpenDailyTaskPanelAsync(
        string serial,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serial);

        var scriptPath = Path.Combine(AppContext.BaseDirectory, "tools", "open-daily-task-v3.ps1");
        if (!File.Exists(scriptPath))
            throw new FileNotFoundException("Thiếu công cụ mở bảng nhiệm vụ cạnh AutoDock.", scriptPath);

        var startInfo = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-ExecutionPolicy");
        startInfo.ArgumentList.Add("Bypass");
        startInfo.ArgumentList.Add("-File");
        startInfo.ArgumentList.Add(scriptPath);
        startInfo.ArgumentList.Add("-OpenOnly");
        startInfo.ArgumentList.Add("-Serial");
        startInfo.ArgumentList.Add(serial);

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
            throw new InvalidOperationException("Không khởi chạy được công cụ Cocos task panel.");

        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ProcessTimeout);

        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // The process may exit between HasExited and Kill.
            }

            if (cancellationToken.IsCancellationRequested) throw;
            throw new TimeoutException("Yêu cầu mở bảng nhiệm vụ quá 40 giây; đã dừng tiến trình hỗ trợ.");
        }

        var output = await outputTask;
        var error = await errorTask;
        if (process.ExitCode != 0)
        {
            var details = string.Join(Environment.NewLine,
                new[] { output.Trim(), error.Trim() }.Where(text => text.Length > 0));
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(details)
                    ? $"Cocos task panel opener thoát với mã {process.ExitCode}."
                    : $"Cocos task panel opener thoát với mã {process.ExitCode}:{Environment.NewLine}{details}");
        }

        return $"Đã gửi yêu cầu JavaScript mở bảng Nhiệm Vụ Hàng Ngày trên {serial}.";
    }
}
