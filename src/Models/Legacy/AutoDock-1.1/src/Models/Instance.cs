namespace AutoDock.Models
{
    public sealed class Instance
    {
        public int Port;
        public string Name;
        public bool Online;
        public string Serial => "127.0.0.1:" + Port;
        public string Label => Name + "  ·  " + Port;
    }
}
