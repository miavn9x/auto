using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;

namespace AutoDock.GameConnection.Services;

public enum EventBannerStatus { NotFound, Closed, CouldNotConfirm, Failed }
internal enum EventTemplateMask { AllPixels, BrightText, RedOrBright }

public sealed record EventBannerResult(EventBannerStatus Status, string Message);

/// <summary>Recognizes the consent banner and follows its visible in-game navigation controls.</summary>
public sealed class GameEventBannerService(string adbPath)
{
    private const int ReferenceWidth = 1080;
    private const int ReferenceHeight = 1920;
    private static readonly Bitmap CtaTemplate = LoadTemplate("EventBannerCta.png");
    private static readonly Bitmap NoShowLabelTemplate = LoadTemplate("EventBannerNoShowLabel.png");
    private static readonly Bitmap EventBackTemplate = LoadTemplate("EventPageBackButton.png");
    private readonly AdbCommandRunner adb = new(adbPath);

    public async Task<EventBannerResult> TryCloseAsync(
        string serial,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(700), cancellationToken);
            using var initial = await CaptureAsync(serial, cancellationToken);
            if (!IsBanner(initial))
                return new(EventBannerStatus.NotFound, "Không thấy banner sự kiện trên màn hình hiện tại.");

            if (!IsNoShowChecked(initial))
            {
                await TapAsync(serial, initial, 335, 1835, cancellationToken);
                await Task.Delay(TimeSpan.FromMilliseconds(350), cancellationToken);
            }

            await TapAsync(serial, initial, 550, 1665, cancellationToken);
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);

            using var eventPage = await CaptureAsync(serial, cancellationToken);
            if (!MatchesAtReferencePosition(eventPage, EventBackTemplate, 0, 1712, EventTemplateMask.RedOrBright))
                return new(EventBannerStatus.CouldNotConfirm,
                    "Đã chọn không hiện hôm nay và bấm Đi Đến Sự Kiện, nhưng chưa nhận diện được nút quay lại; dừng để tránh chạm nhầm.");

            await TapAsync(serial, eventPage, 77, 1790, cancellationToken);
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);

            using var returned = await CaptureAsync(serial, cancellationToken);
            return IsBanner(returned) || MatchesAtReferencePosition(
                returned, EventBackTemplate, 0, 1712, EventTemplateMask.RedOrBright)
                ? new(EventBannerStatus.CouldNotConfirm, "Đã bấm quay lại nhưng màn hình game chưa được xác nhận.")
                : new(EventBannerStatus.Closed, "Đã đánh dấu không hiện hôm nay, vào trang sự kiện rồi quay lại game.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new(EventBannerStatus.Failed, "Đã hủy xử lý banner sự kiện.");
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            return new(EventBannerStatus.Failed, "Không xử lý được banner sự kiện: " + ex.Message);
        }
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
        if (!process.Start()) throw new IOException("Không khởi chạy được ADB để đọc màn hình.");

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

        var error = await errorTask;
        if (process.ExitCode != 0) throw new IOException("ADB screencap lỗi: " + error.Trim());

        using var imageStream = new MemoryStream(output.ToArray());
        using var decoded = new Bitmap(imageStream);
        if (decoded.Width < 1 || decoded.Height < 1 ||
            Math.Abs(decoded.Width / (double)decoded.Height - 9.0 / 16) > 0.01)
            throw new InvalidOperationException("Banner chỉ được dò trên màn hình game dọc 9:16.");
        return new Bitmap(decoded);
    }

    private async Task TapAsync(
        string serial,
        Bitmap screen,
        int referenceX,
        int referenceY,
        CancellationToken cancellationToken)
    {
        var x = (int)Math.Round(referenceX * screen.Width / (double)ReferenceWidth);
        var y = (int)Math.Round(referenceY * screen.Height / (double)ReferenceHeight);
        var result = await adb.RunAsync(
            ["-s", serial, "shell", "input", "tap", x.ToString(), y.ToString()],
            TimeSpan.FromSeconds(4), cancellationToken);
        if (result.ExitCode != 0) throw new IOException("ADB không gửi được thao tác chạm: " + result.Error.Trim());
    }

    private static bool IsBanner(Bitmap screen) =>
        MatchesAtReferencePosition(screen, CtaTemplate, 397, 1626) &&
        MatchesAtReferencePosition(screen, NoShowLabelTemplate, 365, 1810, EventTemplateMask.BrightText);

    private static bool IsNoShowChecked(Bitmap screen)
    {
        var scaleX = screen.Width / (double)ReferenceWidth;
        var scaleY = screen.Height / (double)ReferenceHeight;
        var left = (int)Math.Round(305 * scaleX);
        var top = (int)Math.Round(1810 * scaleY);
        var right = (int)Math.Round(365 * scaleX);
        var bottom = (int)Math.Round(1860 * scaleY);
        var greenPixels = 0;
        for (var y = top; y < Math.Min(bottom, screen.Height); y++)
        for (var x = left; x < Math.Min(right, screen.Width); x++)
        {
            var color = screen.GetPixel(x, y);
            if (color.G > 140 && color.G > color.R * 1.25 && color.G > color.B * 1.05)
                greenPixels++;
        }
        return greenPixels > 50;
    }

    private static bool MatchesAtReferencePosition(
        Bitmap screen,
        Bitmap template,
        int referenceX,
        int referenceY,
        EventTemplateMask mask = EventTemplateMask.AllPixels)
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
        for (var ty = 0; ty < height; ty += 2)
        for (var tx = 0; tx < width; tx += 2)
        {
            var expected = scaled.GetPixel(tx, ty);
            if (mask == EventTemplateMask.BrightText && expected.R + expected.G + expected.B < 450) continue;
            if (mask == EventTemplateMask.RedOrBright &&
                !((expected.R > 150 && expected.R > expected.G * 1.25 && expected.R > expected.B * 1.25) ||
                  (expected.R > 185 && expected.G > 185 && expected.B > 185))) continue;
            var actual = screen.GetPixel(x + tx, y + ty);
            compared++;
            if (Math.Abs(expected.R - actual.R) + Math.Abs(expected.G - actual.G) +
                Math.Abs(expected.B - actual.B) <= 90)
                close++;
        }
        return compared > 0 && close / (double)compared >= 0.9;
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
