using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using AutoDock.Models;
using AutoDock.Services;
using static AutoDock.Views.Theme;

namespace AutoDock.Views
{
    internal class SettingsDialog : Form
    {
        public Preferences Result { get; private set; }
        public SettingsDialog(Preferences current)
        {
            Text = "Cấu hình ADB";
            BackColor = Color.White;
            Font = Theme.Font();
            ForeColor = Ink;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = MinimizeBox = false;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(555, 340);
            this.Add(Label("Kết nối BlueStacks", 22, true), 24, 16, 440, 34);
            this.Add(Label("Đường dẫn ADB", 14, true), 24, 66, 400, 23);
            var path = this.Add(new TextBox { Text = current.Adb }, 25, 95, 410, 26);
            this.Add(Button("Duyệt…", () =>
            {
                using (var dialog = new OpenFileDialog { Filter = "ADB|HD-Adb.exe;adb.exe" })
                    if (dialog.ShowDialog(this) == DialogResult.OK) path.Text = dialog.FileName;
            }), 445, 91, 85, 32);
            this.Add(Label("Cổng bổ sung trên 127.0.0.1", 14, true), 24, 135, 430, 24);
            var ports = this.Add(new TextBox { Text = string.Join(", ", current.OtherPorts) }, 25, 163, 505, 27);
            this.Add(Label("Để trống để quét cấu hình BlueStacks. Có thể thêm 5555, 5565…", 13, false, Muted), 24, 191, 510, 25);
            this.Add(Label("Ngôn ngữ Windows OCR    " + Vision.Languages(), 14, true, Accent), 24, 228, 500, 28);
            this.Add(Button("Hủy", Close), 287, 277, 99, 38);
            this.Add(Button("Lưu và quét", () =>
            {
                try
                {
                    string file = path.Text.Trim().Trim('"');
                    if (!File.Exists(file)) throw new IOException("Không tìm thấy ADB.");
                    var numbers = ports.Text.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).Distinct().ToList();
                    if (numbers.Any(p => p < 1 || p > 65535)) throw new Exception("Cổng cần nằm trong khoảng 1 đến 65535.");
                    Result = new Preferences { Adb = file, OtherPorts = numbers };
                    DialogResult = DialogResult.OK;
                }
                catch (Exception e) { MessageBox.Show(this, e.Message); }
            }, true), 396, 277, 134, 38);
        }
    }
}
