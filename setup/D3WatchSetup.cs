using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class D3WatchSetup
{
    private const string ProductName = "D3Tools";
    private const string LegacyName = "暗黑3自动恢复监控";
    private const string OverlayKey = @"Software\Classes\d3gear";
    private const string MainResource = "D3Watch.D3Watch.exe";
    private static readonly string InstallDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "D3Watch");
    private static readonly string DesktopDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    private static readonly string StartMenuDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", ProductName);
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\D3Watch";

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool MoveFileEx(string existing, string destination, int flags);

    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Length == 1 && args[0] == "/upgrade") {
            Install(Registry.GetValue(@"HKEY_CURRENT_USER\" + RunKeyPath, "D3Watch", null) != null);
            return 0;
        }
        if (args.Length == 1 && args[0] == "/check") return ReadProgram() == null ? 1 : 0;
        if (args.Length == 1 && args[0] == "/uninstall") return Uninstall();
        using (InstallForm form = new InstallForm()) return form.ShowDialog() == DialogResult.OK ? 0 : 1;
    }

    private static byte[] ReadProgram()
    {
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(MainResource)) {
            if (stream == null) return null;
            using (var reader = new BinaryReader(stream)) {
                byte[] program = reader.ReadBytes(checked((int)stream.Length));
                return Armory.IsComplete(Assembly.Load(program)) ? program : null;
            }
        }
    }

    private static void Install(bool startAtLogon)
    {
        byte[] program = ReadProgram();
        if (program == null) throw new InvalidDataException("安装包资源不完整，请重新获取安装包。");
        EnsureClosed();
        Directory.CreateDirectory(InstallDirectory);
        string command = Path.Combine(InstallDirectory, "D3Watch.exe");
        Armory.WriteFile(command, program);
        string setup = Path.Combine(InstallDirectory, "D3WatchSetup.exe");
        if (!String.Equals(Assembly.GetExecutingAssembly().Location, setup, StringComparison.OrdinalIgnoreCase))
            Armory.WriteFile(setup, File.ReadAllBytes(Assembly.GetExecutingAssembly().Location));
        CreateShortcut(Path.Combine(DesktopDirectory, ProductName + ".lnk"), command, InstallDirectory, "启动游戏监控与配装工坊");
        Directory.CreateDirectory(StartMenuDirectory);
        CreateShortcut(Path.Combine(StartMenuDirectory, ProductName + ".lnk"), command, InstallDirectory, "启动游戏监控与配装工坊");
        CreateShortcut(Path.Combine(StartMenuDirectory, "暗黑3配装工坊.lnk"), command, InstallDirectory, "打开本地配装工坊", "/armory");
        CreateShortcut(Path.Combine(StartMenuDirectory, "暗黑3按键助手.lnk"), command, InstallDirectory, "打开按键助手", "/keys");
        CreateShortcut(Path.Combine(StartMenuDirectory, "卸载 " + ProductName + ".lnk"), setup, InstallDirectory, "卸载 D3Tools", "/uninstall");

        using (RegistryKey protocol = Registry.CurrentUser.CreateSubKey(OverlayKey)) {
            protocol.SetValue("", "URL:D3Tools Gear Overlay");
            protocol.SetValue("URL Protocol", "");
            using (RegistryKey launch = protocol.CreateSubKey(@"shell\open\command"))
                launch.SetValue("", "\"" + command + "\" /overlay \"%1\"");
        }
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKeyPath))
        {
            key.SetValue("DisplayName", ProductName);
            key.SetValue("DisplayVersion", Armory.Version);
            key.SetValue("Publisher", "D3Watch");
            key.SetValue("InstallLocation", InstallDirectory);
            key.SetValue("UninstallString", "\"" + setup + "\" /uninstall");
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        using (RegistryKey run = Registry.CurrentUser.CreateSubKey(RunKeyPath))
        {
            if (startAtLogon)
                run.SetValue("D3Watch", "\"" + Path.Combine(InstallDirectory, "D3Watch.exe") + "\"");
            else run.DeleteValue("D3Watch", false);
        }
        DeleteFile(Path.Combine(DesktopDirectory, LegacyName + ".lnk"));
        string oldMenu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", LegacyName);
        foreach (string name in new[] { LegacyName, "卸载 " + LegacyName, "暗黑3配装工坊" })
            DeleteFile(Path.Combine(oldMenu, name + ".lnk"));
        try { Directory.Delete(oldMenu); } catch (IOException) { }
    }

    private static void CreateShortcut(string path, string target, string workingDirectory, string description, string arguments = "")
    {
        Type shellType = Type.GetTypeFromProgID("WScript.Shell");
        object shell = Activator.CreateInstance(shellType);
        object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
        Type type = shortcut.GetType();
        type.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { target });
        type.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { arguments });
        type.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDirectory });
        type.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
        type.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
        Marshal.FinalReleaseComObject(shortcut);
        Marshal.FinalReleaseComObject(shell);
    }

    private static void EnsureClosed()
    {
        System.Threading.Mutex active;
        if (System.Threading.Mutex.TryOpenExisting("D3Tools.Armory", out active)) {
            active.Dispose();
            throw new InvalidOperationException("请关闭配装工坊后重试。");
        }
        if (System.Threading.Mutex.TryOpenExisting("LocalD3ToolsKeyHelper", out active)) {
            active.Dispose();
            throw new InvalidOperationException("请关闭按键助手后重试。");
        }
        if (System.Threading.Mutex.TryOpenExisting("LocalD3WatchReconnect-Black", out active))
        {
            active.Dispose();
            throw new InvalidOperationException("请先在托盘退出监控，或关闭旧版监控，再重试。");
        }
    }

    private static int Uninstall()
    {
        if (MessageBox.Show("确定卸载 D3Tools吗？", ProductName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 1;
        try { EnsureClosed(); } catch (Exception error) { MessageBox.Show(error.Message); return 1; }
        using (RegistryKey run = Registry.CurrentUser.CreateSubKey(RunKeyPath)) run.DeleteValue("D3Watch", false);
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKeyPath, false);
        Registry.CurrentUser.DeleteSubKeyTree(OverlayKey, false);
        DeleteFile(Path.Combine(DesktopDirectory, ProductName + ".lnk"));
        foreach (string name in new[] { ProductName, "卸载 " + ProductName, "暗黑3配装工坊", "暗黑3按键助手" })
            DeleteFile(Path.Combine(StartMenuDirectory, name + ".lnk"));
        try { Directory.Delete(StartMenuDirectory); } catch (IOException) { }
        DeleteFile(Path.Combine(InstallDirectory, "D3Watch.exe"));
        foreach (string file in Armory.Files) DeleteFile(Path.Combine(Armory.DirectoryPath, file));
        foreach (string folder in new[] { "armory/assets", "armory" })
            try { Directory.Delete(Path.Combine(InstallDirectory, folder)); } catch (IOException) { }
        foreach (string file in new[] { "Watch-D3Reconnect.ps1", "Start-D3Watch.cmd", "Prompt.cs", "ReconnectPrompt.png", "D3Watch.log", "D3Speed-events.txt" })
            DeleteFile(Path.Combine(InstallDirectory, file));
        string setup = Path.Combine(InstallDirectory, "D3WatchSetup.exe");
        DeleteFile(setup);
        if (File.Exists(setup)) MoveFileEx(setup, null, 4);
        return 0;
    }

    private static void DeleteFile(string path) { try { if (File.Exists(path)) File.Delete(path); } catch { } }

    private sealed class InstallForm : Form
    {
        private readonly CheckBox startAtLogon;
        private readonly CheckBox runNow;
        private readonly CheckBox diagnostics;
        public InstallForm()
        {
            Text = "D3Tools " + Armory.Version + " 安装程序";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = MinimizeBox = false;
            ClientSize = new Size(510, 378);
            Font = new Font("Microsoft YaHei UI", 10F);
            Icon=Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            BackColor=Theme.Paper;
            ForeColor=Theme.Ink;
            var header=new Panel {Width=510,Height=84,BackColor=Theme.Side};
            header.Paint+=delegate(object sender, PaintEventArgs e){Theme.Pulse(e.Graphics,24,22,40);};
            header.Controls.Add(new Label {Text="D3Tools   /   游戏监控与配装工坊",ForeColor=Color.White,Left=78,Top=24,Height=40,Width=400,Font=new Font("Microsoft YaHei UI",16,FontStyle.Bold)});
            Controls.Add(header);
            Controls.Add(new Label { Left = 26, Top = 105, Width = 462, Height = 53, Text = "一次安装游戏监控、配装工坊与按键助手。可从开始菜单单独打开配装工坊和按键助手。" });
            Controls.Add(new Label { Left = 26, Top = 158, Width = 461, Height = 28, Text = "安装位置  " + InstallDirectory, AutoEllipsis = true });
            startAtLogon = new CheckBox { Left = 26, Top = 197, Width = 420, Height = 24, Text = "登录 Windows 后自动启动监控", Checked = Registry.GetValue(@"HKEY_CURRENT_USER\" + RunKeyPath, "D3Watch", null) != null };
            runNow = new CheckBox { Left = 26, Top = 232, Width = 420, Height = 24, Text = "安装完成后立即启动 D3Tools", Checked = true };
            diagnostics = new CheckBox {Left=26, Top=267, Width=440, Height=26, Text="仅诊断（魔兽世界电脑，关闭自动重连和暗黑 III 重启）",
                Checked=(int)Registry.GetValue(@"HKEY_CURRENT_USER\Software\D3Watch","OnlyDiagnostics",File.Exists(Path.Combine(InstallDirectory,"D3Watch.exe"))?0:1)==1 };
            Controls.Add(diagnostics);
            Button install = new Command {Primary=true,Left=347,Top=316,Width=136,Height=40,Text="安装"};
            install.Click += InstallClicked;
            Controls.AddRange(new Control[] { startAtLogon, runNow, install });
            AcceptButton = install;
        }

        private void InstallClicked(object sender, EventArgs args)
        {
            try
            {
                Install(startAtLogon.Checked);
                Registry.SetValue(@"HKEY_CURRENT_USER\Software\D3Watch","OnlyDiagnostics",diagnostics.Checked?1:0);
                if(runNow.Checked) Process.Start(Path.Combine(InstallDirectory,"D3Watch.exe"));
                MessageBox.Show("安装完成。桌面和开始菜单中已创建启动快捷方式。", ProductName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception error)
            {
                MessageBox.Show("安装失败。\r\n" + error.Message, ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
