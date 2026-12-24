using System;
using System.Collections.Generic;

namespace AutoDock.Models
{
    public sealed class Reading
    {
        public DateTime Time = DateTime.Now;
        public string Device;
        public string Key;
        public string Value;
    }
}

