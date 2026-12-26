using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;

namespace AutoDock.GameConnection.Services;

public enum AccountConflictStatus { NotFound, RestartPressed, Failed }

public sealed record AccountConflictResult(AccountConflictStatus Status, string Message);

/// <summary>Matches the observed account-conflict message and its restart button before tapping.</summary>
public sealed class GameAccountConflictService(string adbPath)
{
    private const int ReferenceWidth = 1080;
    private const int ReferenceHeight = 1920;
    private static readonly Bitmap MessageTemplate = LoadTemplate("AccountConflictMessage.png");
    private static readonly Bitmap RestartButtonTemplate = LoadTemplate("AccountConflictRestartButton.png");
    private readonly AdbCommandRunner adb = new(adbPath);

    public async Task<bool> IsRestartDialogVisibleAsync(
        string serial,
        CancellationToken cancellationToken = default)
    {
        using var screen = await CaptureAsync(serial, cancellationToken);
        return IsConflictDialog(screen);
    }

    public async Task<AccountConflictResult> TryPressRestartAsync(
        string serial,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var screen = await CaptureAsync(serial, cancellationToken);
            if (!IsConflictDialog(screen))
                return new(AccountConflictStatus.NotFound, "Không thấy đúng thông báo đăng nhập ở thiết bị khác và nút Khởi Động Lại.");

            var x = (int)Math.Round(540 * screen.Width / (double)ReferenceWidth);
            var y = (int)Math.Round(1275 * screen.Height / (double)ReferenceHeight);
            var result = await adb.RunAsync(
                ["-s", serial, "shell", "input", "tap", x.ToString(), y.ToString()],
                TimeSpan.FromSeconds(4), cancellationToken);
            if (result.ExitCode != 0)
                return new(AccountConflictStatus.Failed, "ADB không bấm được nút Khởi Động Lại: " + result.Error.Trim());

            return new(AccountConflictStatus.RestartPressed,
                $"Đã bấm nút Khởi Động Lại sau khi nhận diện thông báo tài khoản đăng nhập ở thiết bị khác trên {serial}.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new(AccountConflictStatus.Failed, "Đã hủy thao tác restart sau thông báo đăng nhập thiết bị khác.");
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            return new(AccountConflictStatus.Failed, "Không xử lý được thông báo đăng nhập ở thiết bị khác: " + ex.Message);
        }
    }

    private static bool IsConflictDialog(Bitmap screen) =>
        MatchesAtReferencePosition(screen, MessageTemplate, 90, 835) &&
        MatchesAtReferencePosition(screen, RestartButtonTemplate, 375, 1205);

    private static bool MatchesAtReferencePosition(Bitmap screen, Bitmap template, int referenceX, int referenceY)
    {
        var scaleX = screen.Width / (double)ReferenceWidth;
        var scaleY = screen.Height / (double)ReferenceHeight;
        var x = (int)Math.Round(referenceX * scaleX);
        var y = (int)Math.Round(referenceY * scaleY);
        var width = Math.Max(1, (int)Math.Round(template.Width * scaleX));
        var height = Math.Max(1, (int)Math.Round(template.Height * scaleY));
        if (x < 0 || y < 0 || x + width > screen.Width || y + height > screen.Height) return false;

        using var scaled = new Bitmap(width, height);
        using (var graphics = Graphics.FromImage(scaled))
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(template, new Rectangle(0, 0, width, height));
        }

        var compared = 0;
        var close = 0;
        for (var ty = 1; ty < height; ty += 3)
        for (var tx = 1; tx < width; tx += 3)
        {
            var expected = scaled.GetPixel(tx, ty);
            var actual = screen.GetPixel(x + tx, y + ty);
            compared++;
            if (Math.Abs(expected.R - actual.R) + Math.Abs(expected.G - actual.G) + Math.Abs(expected.B - actual.B) <= 90)
                close++;
        }
        return compared > 0 && close / (double)compared >= 0.88;
    }

    private async Task<Bitmap> CaptureAsync(string serial, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(adbPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in new[] { "-s", serial, "exec-out", "screencap", "-p" })
            start.ArgumentList.Add(argument);

        using var process = new Process { StartInfo = start };
        if (!process.Start()) throw new IOException("Không chạy được ADB để đọc màn hình.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        using var output = new MemoryStream();
        var copyTask = process.StandardOutput.BaseStream.CopyToAsync(output, timeout.Token);
        var errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            await Task.WhenAll(copyTask, errorTask);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw new TimeoutException("ADB không chụp được màn hình trong 8 giây.");
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw;
        }

        var error = await errorTask;
        if (process.ExitCode != 0) throw new IOException("ADB screencap lỗi: " + error.Trim());
        using var imageStream = new MemoryStream(output.ToArray());
        using var decoded = new Bitmap(imageStream);
        if (decoded.Width < 1 || decoded.Height < 1 ||
            Math.Abs(decoded.Width / (double)decoded.Height - 9.0 / 16) > 0.01)
            throw new InvalidOperationException("Popup chỉ được dò trên màn hình game dọc 9:16.");
        return new Bitmap(decoded);
    }

    private static Bitmap LoadTemplate(string fileName)
    {
        var resourceName = $"AutoDock.GameConnection.Resources.{fileName}";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("Thiếu mẫu giao diện: " + fileName);
        using var template = new Bitmap(stream);
        return new Bitmap(template);
    }
}
