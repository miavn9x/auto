using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Web.Script.Serialization;

namespace AutoDock.Models
{
    public sealed class Script
    {
        public static readonly Rectangle Screen = new Rectangle(0, 0, 1080, 1920);
        public int Version { get; set; } = 1;
        public string Name { get; set; } = "Kịch bản mới";
        public List<Step> Steps { get; set; } = new List<Step>();
        public int Loops { get; set; } = 1;
        public int Interval { get; set; } = 800;
        [ScriptIgnore]
        public bool RequiresImage => Steps.Any(s => s.IsImage || s.IsOcr || s.Kind == ActionKind.Resources);
        public void Validate()
        {
            if (Version != 1 || Name == null || Name.Length > 120 || Steps == null || Steps.Count > 500 || Steps.Any(s => s == null) ||
                Loops < 0 || Loops > 100000 || Interval < 0 || Interval > 3600000)
                throw new InvalidDataException("Kịch bản không hợp lệ hoặc khác phiên bản.");
            foreach (var step in Steps) step.Validate();
        }
        public Script Copy() => new Script { Name = Name, Loops = Loops, Interval = Interval, Steps = Steps.Select(s => s.Copy()).ToList() };
    }
}

