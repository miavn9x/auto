using AutoDock.Models;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;

namespace AutoDock.Services
{
    public interface IBridge
    {
        List<Instance> Scan(IEnumerable<int> ports, CancellationToken ct);
        Bitmap Capture(Instance device, CancellationToken ct);
        Size DisplaySize(Instance device, CancellationToken ct);
        void EnsureGame(Instance device, CancellationToken ct);
        void Send(Instance device, Point a, Point? b, int ms, bool back, CancellationToken ct);
        string Info(Instance device, CancellationToken ct);
    }
}
