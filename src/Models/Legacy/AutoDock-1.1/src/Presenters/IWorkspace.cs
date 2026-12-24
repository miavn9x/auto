using System.Collections.Generic;
using System.Drawing;
using AutoDock.Models;

namespace AutoDock.Presenters
{
    public interface IWorkspace
    {
        void ShowDevices(List<Instance> items, HashSet<int> selected, Instance active);
        void ShowScreen(Bitmap image, Instance active);
        void Mark(Rectangle area);
        void ShowProgram(Script script, int index, bool changed);
        void SetBusy(bool scanning, bool working);
        void Message(string line, bool error);
        void Receive(List<Reading> rows);
        void Alert(string text);
        void Information(string text);
        bool Confirm(string text);
        void SetState(int port, string state);
        bool Live { get; set; }
        void Dispatch(System.Action action);
    }
}
