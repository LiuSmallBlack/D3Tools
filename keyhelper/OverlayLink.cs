using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace KeyHelper
{
    // Only display data crosses the boundary from the browser overlay. Key actions
    // are always configured locally in the helper.
    internal static class OverlayLink
    {
        private const string Path = @"HKEY_CURRENT_USER\Software\D3Watch\KeyHelper";
        internal const string Instance = "LocalD3ToolsKeyHelper";
        private const string Wake = "LocalD3ToolsKeyHelperShow";

        internal static void Open(object sender, EventArgs args)
        {
            try { System.Diagnostics.Process.Start(Application.ExecutablePath, "/keys"); }
            catch (Exception error) { MessageBox.Show(error.Message, "无法启动按键助手"); }
        }

        internal static void Run()
        {
            bool created;
            using (var mutex = new System.Threading.Mutex(false, Instance, out created)) {
                if (!created) {
                    System.Threading.EventWaitHandle existing;
                    if (System.Threading.EventWaitHandle.TryOpenExisting(Wake, out existing))
                        using (existing) existing.Set();
                    return;
                }
                using (var wake = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, Wake))
                using (var window = new HelperForm(wake)) Application.Run(window);
            }
        }

        internal static void Publish(GearCard build)
        {
            if (build.Skills.Count < 6) return;
            var rows = new string[7];
            rows[0] = build.Title;
            for (int i = 0; i < 6; i++) rows[i + 1] = String.Join("\t", build.Skills[i]);
            Registry.SetValue(Path, "Build", String.Join("\n", rows));
        }

        internal static string Read()
        {
            return Registry.GetValue(Path, "Build", "") as string ?? "";
        }

        internal static GearCard Decode(string data)
        {
            string[] rows = data.Split('\n');
            if (rows.Length != 7) return null;
            var card = new GearCard { Title = rows[0] };
            for (int i = 1; i < rows.Length; i++) {
                var fields = rows[i].Split('\t');
                if (fields.Length < 3 || fields.Length > 4) return null;
                card.Skills.Add(fields);
            }
            return card;
        }

        internal static void Status(string text)
        {
            Registry.SetValue(Path, "Status", text);
        }

        internal static string Status()
        {
            System.Threading.Mutex active;
            if (!System.Threading.Mutex.TryOpenExisting(Instance, out active)) return "按键助手";
            active.Dispose();
            return Registry.GetValue(Path, "Status", "按键助手") as string ?? "按键助手";
        }
    }
}
