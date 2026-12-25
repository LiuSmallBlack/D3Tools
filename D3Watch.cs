using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
partial class Watch : Form {
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Settings = @"Software\D3Watch";
    const string DefaultBattlePath = @"D:\b\Battle.net\Battle.net.exe";
    string battlePath = (string)Registry.GetValue(@"HKEY_CURRENT_USER\" + Settings, "BattlePath", DefaultBattlePath) ?? DefaultBattlePath;

    void ShowBattlePath() {
        bool exists = File.Exists(battlePath);
        pathLabel.Text = exists ? battlePath : "未找到 · " + battlePath;
        pathLabel.ForeColor = exists ? Ink : Orange;
        tip.SetToolTip(pathLabel, battlePath);
    }

    void ChooseBattlePath(object sender, EventArgs args) {
        using (var picker = new OpenFileDialog {
            Title = "选择战网程序 Battle.net.exe",
            Filter = "战网程序 (Battle.net.exe)|Battle.net.exe",
            RestoreDirectory = true
        }) {
            if (File.Exists(battlePath)) picker.InitialDirectory = Path.GetDirectoryName(battlePath);
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            string path = picker.FileName;
            if (!String.Equals(Path.GetFileName(path), "Battle.net.exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) {
                MessageBox.Show(this, "请选择战网安装目录下的 Battle.net.exe。", "战网程序");
                return;
            }
            try {
                Registry.SetValue(@"HKEY_CURRENT_USER\" + Settings, "BattlePath", path);
            } catch (Exception error) {
                MessageBox.Show(this, error.Message, "保存战网路径失败");
                return;
            }
            battlePath = path;
            ShowBattlePath();
            missing = null;
            nextRestart = DateTime.MinValue;
            Record("战网路径已保存");
        }
    }

    static void OpenArmory(object sender, EventArgs args) {
        try {
            Armory.Open();
        } catch (Exception error) {
            MessageBox.Show(error.Message, "无法打开配装工坊");
        }
    }

    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string Log = Path.Combine(Local,"D3Watch","D3Watch.log");
    static readonly string[] Games = {"Diablo III","Diablo III64","Diablo IIIra","Diablo III64ra"};
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval=3000 };
    readonly NotifyIcon tray = new NotifyIcon();
    readonly Bitmap reference;
    readonly CheckBox reconnect, restart, autostart;
    readonly NumericUpDown minutes;
    Label battle, game, dialog, status, clock;

    Command pause;
    readonly Color green=Color.FromArgb(0,112,86);
    bool paused, busy, exiting;
    DateTime? missing, pending;
    DateTime nextClick, nextRestart, lastBeat;
    const int ReconnectDelay=30;
    readonly Stopwatch promptWait=new Stopwatch();
    IntPtr waitingWindow;
    int missedFrames;
    string countdown;
    string lastSummary, lastError;
    static EventWaitHandle show;

    [STAThread]
    static void Main(string[] args) {
        if (args.Length == 1 && args[0] == "/armory") {
            OpenArmory(null, EventArgs.Empty);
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
    CheckBox Option(string text,int y,bool value) {
        var box=new Toggle {Text=text,Left=23,Top=y,Width=733,Height=46,Checked=value};
        preferences.Controls.Add(box);
        return box;
    }
    Watch() {
        Text="D3Tools " + Armory.Version + "   ·   游戏监控与配装工坊";
        Font=new Font("Microsoft YaHei UI",10);
        BackColor=Paper;
        ForeColor=Color.FromArgb(28,46,71);
        ClientSize=new Size(1038,686);
        DoubleBuffered=true;
        FormBorderStyle=FormBorderStyle.Sizable;
        StartPosition=FormStartPosition.CenterScreen;
        MaximizeBox=true;
        AutoScaleDimensions=new SizeF(96,96);
        AutoScaleMode=AutoScaleMode.Dpi;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Prompt.png"))
        using(var source=new Bitmap(stream)) reference=new Bitmap(source);
        SuspendLayout();
        BuildDashboard();
        wowOnly=Option("仅诊断（暂停战网重连和暗黑 III 重启）",53,
            (int)Registry.GetValue(@"HKEY_CURRENT_USER\"+Settings,"OnlyDiagnostics",File.Exists(battlePath)?0:1)==1);
        using(var key=Registry.CurrentUser.CreateSubKey(Settings)) {
            reconnect=Option("重复登录弹窗持续 "+ReconnectDelay+" 秒后点击「重新连接」",103,(int)key.GetValue("Reconnect",1)!=0);
            restart=Option("暗黑 III 退出后自动重启战网并启动国服",153,(int)key.GetValue("Restart",1)!=0);
            restartLabel=Put(preferences,restart.Text,23,153,305,46,10,Ink);
            restart.AccessibleName=restart.Text;
            restart.Text="";
            restartLabel.Click+=delegate {if(restart.Enabled) restart.Checked=!restart.Checked;};
            minutes=new NumericUpDown {Left=545,Top=163,Width=65,AccessibleName="重启等待分钟数",Minimum=1,Maximum=60,Value=Math.Max(1,Math.Min(60,(int)key.GetValue("Minutes",3)))};
            preferences.Controls.Add(minutes);minutes.BringToFront();
            minutes.Enabled=restart.Checked;
            minuteLabel=Put(preferences,"分钟后",615,158,73,35,10,Grey);
            minuteLabel.BringToFront();
        }
        using(var key=Registry.CurrentUser.CreateSubKey(RunKey)) autostart=Option("登录 Windows 后自动启动监控",203,key.GetValue("D3Watch")!=null);
        wowOnly.CheckedChanged+=Save;
        reconnect.Enabled=restart.Enabled=!wowOnly.Checked;
        minutes.Enabled=restart.Checked && !wowOnly.Checked;
        reconnect.CheckedChanged+=Save;
        restart.CheckedChanged+=Save;
        minutes.ValueChanged+=Save;
        autostart.CheckedChanged+=Save;
        ResumeLayout(true);
        MinimumSize=SizeFromClientSize(new Size(Px(660),Px(460)));
        ClientSizeChanged+=delegate {ResizeDashboard();};
        ResizeDashboard();
        LoadDay();RefreshFaults();
        Icon=Icon.ExtractAssociatedIcon(typeof(Watch).Assembly.Location);
        tray.Icon=Icon;
        tray.Text="暗黑 III 与魔兽世界诊断";
        tray.ContextMenuStrip=new ContextMenuStrip();
        tray.ContextMenuStrip.Items.Add("打开监控",null,delegate {Restore();});
        tray.ContextMenuStrip.Items.Add("配装工坊",null,OpenArmory);
        tray.ContextMenuStrip.Items.Add("退出程序",null,delegate {ExitWatch();});
        tray.BalloonTipClicked+=delegate {Restore();Page(false);Choose(0);if(events.Items.Count>0) events.SelectedIndex=0;};
        tray.DoubleClick+=delegate {Restore();};
        tray.Visible=true;
        FormClosing+=delegate(object sender,FormClosingEventArgs e) {
            if(!exiting && e.CloseReason==CloseReason.UserClosing) { e.Cancel=true; Hide(); }
        };
        FormClosed+=delegate {FinishReport(true); if(diskQuery!=IntPtr.Zero) PdhCloseQuery(diskQuery);sampling.Stop(); if(starts!=null) starts.Dispose(); timer.Stop(); tray.Dispose(); reference.Dispose();};
        timer.Tick+=delegate {if(show!=null && show.WaitOne(0)) Restore(); Poll();};
        sampling.Tick+=delegate {Sample();};
        Shown+=delegate {live=true;TraceLaunches(); sampling.Start(); Sample(); Record("D3Tools " + Armory.Version + " 已启动"); timer.Start(); Poll();};
    }
    void Restore() {Show(); if(WindowState==FormWindowState.Minimized) WindowState=FormWindowState.Normal; Activate();}
    void ExitWatch() {exiting=true; Close();}
    void Save(object sender,EventArgs args) {
        try {
            minutes.Enabled=restart.Checked;
            using(var key=Registry.CurrentUser.CreateSubKey(Settings)) {
                key.SetValue("Alerts",alerts.Checked?1:0);
                key.SetValue("OnlyDiagnostics",wowOnly.Checked?1:0);
                key.SetValue("Reconnect",reconnect.Checked?1:0);
                key.SetValue("Restart",restart.Checked?1:0);
                key.SetValue("Minutes",(int)minutes.Value);
            }
            if(sender==autostart) using(var key=Registry.CurrentUser.CreateSubKey(RunKey)) {
                if(autostart.Checked) key.SetValue("D3Watch","\""+Application.ExecutablePath+"\"");
                else key.DeleteValue("D3Watch",false);
            }
            if(sender==wowOnly || sender==restart || sender==minutes) missing=null;
            Record("设置已保存");
            Poll();
        } catch(Exception e) {MessageBox.Show(e.Message,"保存设置失败");}
    }
    void Record(string message) {
        Detail(message);
        GameEvent(DateTime.Now,message);
        RefreshFaults();
        try { File.AppendAllText(Log,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ")+"["+Process.GetCurrentProcess().Id+"] "+message+Environment.NewLine,Encoding.UTF8); }
        catch(Exception e) {diagnosis.Text="日志写入失败  "+e.Message;}
    }
    static int GameId() {
        foreach(string name in Games) {
            var games=Process.GetProcessesByName(name);
            if(games.Length==0) continue;
            int id=games[0].Id;
            foreach(var p in games) p.Dispose();
            return id;
        }
        return 0;
    }
    readonly System.Collections.Generic.Dictionary<string,long> cursors=new System.Collections.Generic.Dictionary<string,long>();
    string logFile, account="状态未知";
    long offset;
    DateTime lastLogin;
    string Account(Process[] clients) {
        if(clients.Length==0) return "客户端未运行";
        try {
            var dir=new DirectoryInfo(Path.Combine(Local,@"Battle.net\Logs"));
            var file=dir.GetFiles("battle.net-*.log").Where(f=>f.Length>5000).OrderByDescending(f=>f.LastWriteTimeUtc).FirstOrDefault();
            if(file==null || file.CreationTimeUtc<clients.Min(p=>p.StartTime.ToUniversalTime()).AddSeconds(-10)) return "等待登录记录";
            if(file.FullName!=logFile || file.Length<offset) {
                logFile=file.FullName;
                if(!cursors.TryGetValue(logFile,out offset) || file.Length<offset) {
                    offset=0;
                    account="等待登录记录";
                }
            }
            if(offset!=file.Length) using(var fs=new FileStream(logFile,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
                fs.Position=offset;
                using(var reader=new StreamReader(fs)) {
                    string line;
                    while((line=reader.ReadLine())!=null) {
                        if(offset>0 && line.Contains("Game is no longer running: d3cn")) Record("战网确认暗黑 III 已停止");
                        if(offset>0 && line.Contains("Launched ") && line.Contains("Diablo III")) Record("战网已执行游戏启动");
                        if(offset>0 && line.Contains("AgentClient CURL error=7")) Record("战网暂时无法连接本机 Agent");
                        BattleEvent(line);
                        if(line.Contains("Disconnected from Battle.net:") && offset>0) {
                            DateTime original;
                            if(line.Length<28 || !DateTime.TryParseExact(line.Substring(2,26),"yyyy-MM-dd HH:mm:ss.ffffff",
                                System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal,out original)) continue;
                            if(Math.Abs((DateTime.UtcNow-original).TotalSeconds)>30) continue;
                            var error=System.Text.RegularExpressions.Regex.Match(line,"ERROR_[A-Z_0-9]+");
                            string cause=error.Success?error.Value:"战网连接关闭";
                            Record("战网 "+original.ToLocalTime().ToString("HH:mm:ss.fff")+"  "+cause);
                            Incident(cause);
                        }
                        if(line.Contains("isOffline=false") || line.Contains("Logged into Battle.net successfully")) {
                            account="在线";
                            lastLogin=DateTime.UtcNow;
                        }
                        if(line.Contains("isOffline=true") || line.Contains("Disconnected from Battle.net:")) account="离线";
                    }
                    offset=fs.Position;
                    cursors[logFile]=offset;
                }
            }
            return account;
        } catch(Exception) {return "暂时无法读取战网日志";}
    }
    void CancelCountdown() {
        if(waitingWindow==IntPtr.Zero) return;
        waitingWindow=IntPtr.Zero;
        missedFrames=0;
        promptWait.Reset();
        timer.Interval=3000;
        if(!pending.HasValue) Record("弹窗消失或自动重连停用，已取消倒计时");
    }
    bool CheckDialog(Process[] clients,DateTime now) {
        countdown=null;
        var windows=Prompt.Windows(clients.Select(p=>p.Id).ToArray());
        foreach(IntPtr h in windows) {
            using(var b=Prompt.Grab(h)) {
                if(b==null || !Prompt.Match(b,reference)) continue;
                missedFrames=0;
                if(wowOnly.Checked || paused || !reconnect.Checked) {
                    CancelCountdown();
                    return true;
                }
                if(waitingWindow!=h) {
                    waitingWindow=h;
                    promptWait.Restart();
                    timer.Interval=1000;
                    Record("检测到重复登录，等待 "+ReconnectDelay+" 秒后重连");
                }
                int remaining=ReconnectDelay-(int)promptWait.Elapsed.TotalSeconds;
                if(remaining>0) {
                    countdown=remaining+" 秒后重连";
                    return true;
                }
                promptWait.Restart();
                nextClick=now.AddSeconds(10);
                if(Prompt.Click(h,b)) {
                    pending=DateTime.UtcNow;
                    Record("已发送重连点击，等待战网确认");
                } else {
                    Record("重连点击被阻止");
                }
                return true;
            }
        }
        if(waitingWindow!=IntPtr.Zero && windows.Contains(waitingWindow) && !paused && !wowOnly.Checked && reconnect.Checked && ++missedFrames<=2) {
            countdown="正在确认重连弹窗";
            return true;
        }
        CancelCountdown();
        return false;
    }
    async void Poll() {
        if(busy) return;
        busy=true;
        Process[] clients=new Process[0];
        try {
            if(day!=DateTime.Today) LoadDay();
            var now=DateTime.UtcNow;
            clients=Process.GetProcessesByName("Battle.net");
            int id=GameId();
            bool wow=WowRunning();
            wowStatus.Text=wow?"●  运行中":"○  未运行";
            wowStatus.ForeColor=wow?Color.Aquamarine:Color.LightSteelBlue;
            if(id!=0 || wowOnly.Checked || wow || paused || !restart.Checked) { missing=null; nextRestart=DateTime.MinValue; }
            else if(!missing.HasValue) missing=now;
            bool found=CheckDialog(clients,now);
            PromptState(found);
            string connection=Account(clients);
            if(found) connection="离线 · 重复登录";
            if(pending.HasValue && !found) {
                if(connection=="在线" && lastLogin>pending.Value) {Record("战网日志确认已恢复在线");pending=null;}
                else if(now>pending.Value.AddSeconds(30)) {Record("重连结果尚未确认");pending=null;}
            }
            status.Text=countdown ?? (paused?"自动操作已暂停":wowOnly.Checked?"仅诊断":"●  监控中");
            status.ForeColor=paused || countdown!=null?Orange:Theme.Green;
            clock.Text="最近检查   "+DateTime.Now.ToString("HH:mm:ss");
            battle.Text=connection;
            battle.ForeColor=connection=="在线"?green:Orange;
            game.Text=id==0?"未运行":"运行中    ·    PID  "+id;
            dialog.Text=found?"检测到重复登录弹窗":pending.HasValue?"等待重连结果":"未检测到";
            string summary=connection+"    暗黑 III "+game.Text+"    弹窗 "+dialog.Text;
            if(countdown!=null) dialog.Text=countdown;
            if(lastSummary!=summary || now>lastBeat.AddMinutes(1)) {
                Record(summary);
                lastSummary=summary;
                lastBeat=now;
            }
            if(missing.HasValue) {
                DateTime due=missing.Value.AddMinutes((int)minutes.Value);
                if(nextRestart>due) due=nextRestart;
                if(found || pending.HasValue || now<nextClick) game.Text+="    ·    等待重连处理";
                else if(now<due) game.Text+="    ·    距重启 "+(int)Math.Ceiling((due-now).TotalSeconds)+" 秒";
                else {
                    nextRestart=now.AddMinutes(5);
                    status.Text="正在重启战网";
                    browsePath.Enabled=wowOnly.Enabled=pause.Enabled=restart.Enabled=minutes.Enabled=false;
                    await Restart(clients);
                }
            }
            lastError=null;
        } catch(Exception e) {
            status.Text="操作异常";
            if(lastError!=e.Message) Record(lastError=e.Message);
        } finally {
            foreach(var p in clients) p.Dispose();
            busy=false;
            nowBattle.Text="●  "+battle.Text;
            nowBattle.ForeColor=battle.Text=="在线"?Color.Aquamarine:Color.LightSalmon;
            nowGame.Text=game.Text.Replace("    ·    "," · ").Replace("  秒","秒");
            tip.SetToolTip(nowGame,game.Text);
            nowGame.ForeColor=game.Text.StartsWith("运行中")?Color.Aquamarine:Color.LightSteelBlue;
            RefreshFaults();
            if(!exiting) {browsePath.Enabled=pause.Enabled=wowOnly.Enabled=true;reconnect.Enabled=restart.Enabled=!wowOnly.Checked;minutes.Enabled=restart.Checked && !wowOnly.Checked;}
        }
    }
    async Task Restart(Process[] clients) {
        string path = battlePath;
        if(!File.Exists(path)) throw new FileNotFoundException("找不到战网  "+path);
        if(WowRunning() || GameId()!=0) return;
        Record("游戏持续未运行，正在重启战网");
        var main=clients.FirstOrDefault(p=>p.MainWindowHandle!=IntPtr.Zero);
        if(main!=null) {
            main.CloseMainWindow();
            for(int i=0;i<8 && !main.HasExited;i++) await Task.Delay(500);
        }
        foreach(var p in clients) {
            if(exiting || WowRunning() || GameId()!=0) return;
            if(!p.HasExited) try { p.Kill(); } catch {if(!p.HasExited) throw;}
        }
        await Task.Delay(2000);
        if(exiting || WowRunning() || GameId()!=0) return;
        Process.Start(new ProcessStartInfo(path,"--exec=launch D3CN"){WorkingDirectory=Path.GetDirectoryName(path)});
        Record("已请求启动暗黑 III 国服");
    }
}
