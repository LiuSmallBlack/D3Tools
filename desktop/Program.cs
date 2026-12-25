using System;
using System.Diagnostics;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;

partial class Watch {
    static void OpenArmory(object sender, EventArgs args) {
        try {
            Process.Start(new ProcessStartInfo(Application.ExecutablePath, "/armory") { UseShellExecute = false });
        } catch (Exception error) {
            MessageBox.Show(error.Message, "无法打开配装工坊");
        }
    }

    [STAThread]
    static void Main(string[] args) {
        if (args.Length == 1 && args[0] == "/keys") {
            Application.EnableVisualStyles();
            try { KeyHelper.OverlayLink.Run(); }
            catch (Exception error) { MessageBox.Show(error.Message, "无法启动按键助手"); }
            return;
        }
        if (args.Length > 0 && args[0] == "/overlay") {
            if (args.Length != 2) return;
            try {
                GearCard[] card = GearCard.Parse(args[1]);
                new OverlayApp(card).Run(new[] { args[1] });
            } catch (Exception error) {
                MessageBox.Show(error.Message, "无法打开游戏浮层");
            }
            return;
        }
        if (args.Length == 1 && args[0] == "/armory") {
            Application.EnableVisualStyles();
            try { Workshop.Run(); }
            catch (Exception error) { MessageBox.Show(error.Message, "无法打开配装工坊"); }
            return;
        }
        Application.EnableVisualStyles();
        try {
            if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)) {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath) { UseShellExecute=true, Verb="runas" });
                return;
            }
            bool created;
            using(var mutex=new Mutex(true,"LocalD3WatchReconnect-Black",out created)) {
                if(!created) {
                    EventWaitHandle active;
                    if(EventWaitHandle.TryOpenExisting("D3Watch.Show",out active)) active.Set();
                    else MessageBox.Show("旧版监控正在运行，请先退出旧版。","D3Watch");
                    return;
                }
                using(show=new EventWaitHandle(false,EventResetMode.AutoReset,"D3Watch.Show"))
                using(var form=new Watch()) Application.Run(form);
            }
        } catch(Exception e) { MessageBox.Show(e.Message,"D3Watch 启动失败"); }
    }
}
