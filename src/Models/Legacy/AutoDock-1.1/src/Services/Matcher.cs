using System;
using System.Drawing;
using System.Linq;
using System.Threading;

namespace AutoDock.Services
{
    // A sparse colour check rejects most positions. Every accepted position is scored on the full patch.
    public static class Matcher
    {
        public static Rectangle? Search(Bitmap frame, Bitmap sample, Rectangle search, int required, CancellationToken ct, out double score)
        {
            int fw = frame.Width, w = sample.Width, h = sample.Height;
            byte[] a = Vision.Pixels(frame), b = Vision.Pixels(sample);
            search.Intersect(new Rectangle(Point.Empty, frame.Size));
            var pos = Enumerable.Range(0, 36).Select(i => ((i / 6 * 2 + 1) * h / 12) * w + (i % 6 * 2 + 1) * w / 12).ToArray();
            int[] mean = Enumerable.Range(0, 3).Select(c => (int)pos.Average(p => b[4 * p + c])).ToArray();
            var sorted = pos.OrderByDescending(p => Math.Abs(b[4 * p] - mean[0]) + Math.Abs(b[4 * p + 1] - mean[1]) + Math.Abs(b[4 * p + 2] - mean[2])).ToArray();
            var si = sorted.Select(p => 4 * p).ToArray();
            var fi = sorted.Select(p => 4 * (p / w * fw + p % w)).ToArray();
            if (Enumerable.Range(0, 3).All(c => sorted.Max(p => b[p * 4 + c]) - sorted.Min(p => b[p * 4 + c]) < 16))
                throw new ArgumentException("Ảnh quá ít chi tiết. Hãy lấy mẫu có chữ hoặc biểu tượng.");
            score = 0;
            Rectangle? result = null;
            int maxDelta = (100 - required) * 255 / 100;
            int lastX = search.Right - w, lastY = search.Bottom - h;
            long maxError = (long)Math.Pow((100 - required) * 2.55, 2) * 3 * w * h;
            for (int y = search.Top; y <= lastY; y++)
            {
                if ((y & 7) == 0) ct.ThrowIfCancellationRequested();
                int start = 4 * (y * fw + search.Left);
                for (int x = search.Left; x <= lastX; x++, start += 4)
                {
                    int sum = 0, i = 0;
                    for (; i < si.Length; i++)
                    {
                        int p = start + fi[i], q = si[i];
                        sum += Math.Abs(a[p] - b[q]) + Math.Abs(a[p + 1] - b[q + 1]) + Math.Abs(a[p + 2] - b[q + 2]);
                        if ((i == 3 || i == 11 || i == 35) && sum > (i + 1) * 3 * (maxDelta + 6) + 65) break;
                    }
                    if (i < si.Length) continue;
                    long err = 0;
                    for (int row = 0; row < h && err <= maxError; row++)
                    {
                        int p = start + row * fw * 4, q = row * w * 4;
                        for (int end = q + w * 4; q < end; q += 4, p += 4)
                        {
                            int db = a[p] - b[q], dg = a[p + 1] - b[q + 1], dr = a[p + 2] - b[q + 2];
                            err += db * db + dg * dg + dr * dr;
                        }
                    }
                    if (err > maxError) continue;
                    score = 100.0 - Math.Sqrt((double)err / (3 * w * h)) / 2.55;
                    result = new Rectangle(x, y, w, h);
                    if (err == 0) return result;
                    maxError = err - 1;
                }
            }
            return result;
        }
    }
}
