using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;
using AutoDock.Models;

namespace AutoDock.Services
{
    // Convert the mouse-event subset of a BlueStacks export to an editable AutoDock script.
    public static class BlueStacksMacro
    {
        static double Number(IDictionary<string, object> item, string key)
        {
            if (!item.TryGetValue(key, out var raw) || raw == null ||
                !double.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double n) || double.IsNaN(n) || double.IsInfinity(n))
                throw new InvalidDataException("Giá trị " + key + " trong macro không hợp lệ.");
            return n;
        }

        static Point Location(IDictionary<string, object> item)
        {
            double x = Number(item, "X"), y = Number(item, "Y");
            if (x < 0 || y < 0 || x > 100 || y > 100)
                throw new InvalidDataException("Macro cần tọa độ phần trăm từ 0 đến 100.");
            return new Point(Math.Min(1079, (int)Math.Round(x * 10.8)), Math.Min(1919, (int)Math.Round(y * 19.2)));
        }

        public static Script Read(string path)
        {
            const int limit = 8000000;
            if (new FileInfo(path).Length > limit) throw new InvalidDataException("Tệp macro vượt quá 8 MB.");
            var serializer = new JavaScriptSerializer { MaxJsonLength = limit, RecursionLimit = 20 };
            var data = serializer.DeserializeObject(File.ReadAllText(path)) as IDictionary<string, object>;
            if (data == null || !data.TryGetValue("Events", out var list) || !(list is object[] events))
                throw new InvalidDataException("Chọn tệp JSON xuất từ Trình quản lý macro của BlueStacks.");

            var script = new Script { Name = Path.GetFileNameWithoutExtension(path) + " - ADB", Interval = 0 };
            int lastTime = 0, downAt = -1, releasedAt = 0;
            Point down = Point.Empty;
            foreach (var entry in events)
            {
                if (!(entry is IDictionary<string, object> item) || !item.TryGetValue("EventType", out var type))
                    throw new InvalidDataException("Thiếu loại thao tác trong macro.");
                double timestamp = Number(item, "Timestamp");
                if (timestamp < lastTime || timestamp > int.MaxValue || timestamp != Math.Floor(timestamp))
                    throw new InvalidDataException("Thời gian trong macro không hợp lệ.");
                int time = lastTime = (int)timestamp;
                switch (type as string)
                {
                    case "MouseDown":
                        if (downAt >= 0) throw new InvalidDataException("Chưa hỗ trợ nhiều điểm chạm đồng thời.");
                        if (time > releasedAt)
                            script.Steps.Add(new Step { Kind = ActionKind.Delay, Duration = time - releasedAt });
                        downAt = time;
                        down = Location(item);
                        break;
                    case "MouseMove":
                    case "MouseDrag":
                        // ADB swipe connects the start and end in a straight line.
                        break;
                    case "MouseUp":
                        if (downAt < 0) throw new InvalidDataException("Macro thiếu điểm bắt đầu.");
                        var end = Location(item);
                        int duration = Math.Max(1, time - downAt);
                        bool tap = duration < 450 && Math.Abs(end.X - down.X) < 6 && Math.Abs(end.Y - down.Y) < 6;
                        script.Steps.Add(new Step {
                            Kind = tap ? ActionKind.Tap : ActionKind.Swipe, X = down.X, Y = down.Y,
                            EndX = end.X, EndY = end.Y, Duration = duration
                        });
                        releasedAt = time;
                        downAt = -1;
                        break;
                    default:
                        throw new InvalidDataException("Macro có thao tác chưa hỗ trợ. Hãy ghi lại bằng chạm, giữ và vuốt.");
                }
                if (script.Steps.Count > 500) throw new InvalidDataException("Hãy chia macro thành các đoạn tối đa 500 bước, gồm cả bước chờ.");
            }
            if (downAt >= 0 || script.Steps.Count == 0) throw new InvalidDataException("Macro trống hoặc thiếu điểm kết thúc.");
            script.Validate();
            return script;
        }
    }
}
