using System;
using System.Collections.Generic;

namespace AutoDock.Models
{
    public sealed class Preferences
    {
        public string Adb { get; set; }
        public List<int> OtherPorts { get; set; } = new List<int>();
    }
}
