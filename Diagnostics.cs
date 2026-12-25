using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Watch {
    static readonly string[] WowNames={"Wow","WowClassic","WowClassicT","WowT","WowB","WowClassicB","Wow-64"};
    readonly Dictionary<int,Process> tracked=new Dictionary<int,Process>();
    readonly Dictionary<string,long> offsets=new Dictionary<string,long>();
    readonly Queue<string> recent=new Queue<string>();
    readonly System.Windows.Forms.Timer sampling=new System.Windows.Forms.Timer {Interval=2000};
    static readonly string Samples=Path.Combine(Path.GetDirectoryName(Log),"GameDiagnostics.log");
    static readonly Regex Signals=new Regex(@"WOW[0-9]{6,10}|ERROR_SESSION_DUPLICATE|ERROR_NETWORK_MODULE_[A-Z_]+|realm connection disconnected|client disconnected|disconnect requested|disconnecting socket by request|disconnected|connection (lost|closed|reset)|timed out|timeout|access violation|fatal error|unhandled exception|device removed|device hung|out of memory|game shutdown|shutdown complete|exiting game|0xC0000005",RegexOptions.IgnoreCase);
    CheckBox wowOnly;
    Label telemetry;
    bool collecting;
    DateTime eventStart=DateTime.UtcNow.AddMinutes(-1);
    long idle,kernel,user;
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idleTime,out long kernelTime,out long userTime);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr hwnd);
    string LoadInfo() {
        long i,k,u;
        GetSystemTimes(out i,out k,out u);
        long total=k-kernel+u-user;
        string cpu=kernel==0 || total<=0?"--":Math.Max(0,100-100*(i-idle)/total).ToString();
        idle=i; kernel=k; user=u;
        var memory=new Microsoft.VisualBasic.Devices.ComputerInfo();
        return "CPU "+cpu+"%  可用内存 "+(memory.AvailablePhysicalMemory/1048576)+" MB";
    }
    void Detail(string message) {
        string line=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz ")+message;
        recent.Enqueue(line);
        while(recent.Count>2400) recent.Dequeue();
        try {
            SaveEvidence(line);
            var file=new FileInfo(Samples);
            if(file.Exists && file.Length>8388608) {
                File.Delete(Samples+".1");
                File.Move(Samples,Samples+".1");
            }
            File.AppendAllText(Samples,line+Environment.NewLine,Encoding.UTF8);
        } catch(Exception e) {telemetry.Text="诊断日志写入失败  "+e.Message;}
    }
    void Export(object sender,EventArgs args) {
        using(var save=new SaveFileDialog {Filter="诊断记录|*.txt", FileName="游戏诊断-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt"}) {
            if(save.ShowDialog(this)!=DialogResult.OK) return;
            try {
                File.WriteAllLines(save.FileName,recent.ToArray(),Encoding.UTF8);
                Record("已导出本次运行的最近记录");
            } catch(Exception e) {MessageBox.Show(e.Message);}
        }
    }
    void Scan(string file,bool first) {
        if(!File.Exists(file)) return;
        try {
            using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
                long pos;
                if(!offsets.TryGetValue(file,out pos)) pos=0;
                if(first) pos=stream.Length;
                if(pos>stream.Length) pos=0;
                offsets[file]=pos;
                if(pos==stream.Length) return;
                stream.Position=Math.Max(pos,stream.Length-65536);
                var hits=new HashSet<string>();
                using(var reader=new StreamReader(stream)) {
                    string line;
                    while((line=reader.ReadLine())!=null) {
                        foreach(Match hit in Signals.Matches(line)) hits.Add((line.Contains("[Telemetry]")?"遥测 ":"")+hit.Value);
                    }
                    offsets[file]=stream.Position;
                }
                if(Path.GetFileName(file).Equals("D3Debug.txt",StringComparison.OrdinalIgnoreCase) && hits.Any(DisconnectSignal)) {
                    RefreshActions();
                    if(NearAction(fastExits,DateTime.Now)) hits.RemoveWhere(DisconnectSignal);
                }
                if(hits.Count>0) {
                    string entry=Path.GetFileName(file)+"  "+string.Join(" / ",hits.Take(8));
                    Record(entry);
                    if(hits.Any(hit=>!hit.StartsWith("遥测 "))) Incident(entry);
                }
            }
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
    readonly Dictionary<int,string[]> files=new Dictionary<int,string[]>();
    readonly Dictionary<int,string> names=new Dictionary<int,string>();
    void ExitDetected(Process p) {
        if(exiting || !tracked.ContainsValue(p)) return;
        tracked.Remove(p.Id);
        string reason=names[p.Id]+" 进程退出 PID "+p.Id;
        try {
            if(files.ContainsKey(p.Id)) foreach(var file in files[p.Id]) Scan(file,false);
            if(Games.Contains(names[p.Id],StringComparer.OrdinalIgnoreCase)) RefreshActions();
            int code=p.ExitCode;
            reason+=" 0x"+code.ToString("X8");
            string hint=code==0?"零退出码":code==unchecked((int)0xC0000005)?"访问冲突":code==unchecked((int)0xC0000409)?"快速失败":"非零退出码";
            Record(names[p.Id]+" 已退出  PID "+p.Id+"  0x"+code.ToString("X8")+"  "+hint+"  运行 "+(int)(p.ExitTime-p.StartTime).TotalSeconds+" 秒");
        } catch(Exception e) {Record("进程退出，退出码读取失败  "+e.Message);}
        finally {Incident(reason); names.Remove(p.Id);files.Remove(p.Id);p.Dispose();}
    }
    string Track() {
        foreach(var p in tracked.Values.ToArray()) if(p.HasExited) ExitDetected(p);
        foreach(string name in Games.Concat(WowNames)) foreach(var p in Process.GetProcessesByName(name)) {
            if(tracked.ContainsKey(p.Id)) {p.Dispose();continue;}
            try {
                string label=p.ProcessName;
                tracked.Add(p.Id,p);
                names[p.Id]=label;
                p.SynchronizingObject=this;
                p.Exited+=delegate {ExitDetected(p);};
                p.EnableRaisingEvents=true;
                Record("跟踪 "+label+"  PID "+p.Id);
                string dir=Path.GetDirectoryName(p.MainModule.FileName);
                files[p.Id]=Games.Contains(name)?new[]{Path.Combine(dir,"D3Debug.txt")}:
                    new[]{"Connection.log","WowConnection.log","gx.log"}.Select(n=>Path.Combine(dir,"Logs",n)).ToArray();
                foreach(var file in files[p.Id]) Scan(file,true);
            } catch(Exception e) {Record("跟踪进程异常  "+e.Message);}
        }
        var lines=new List<string>();
        foreach(var p in tracked.Values.ToArray()) {
            try {
                p.Refresh();
                if(p.HasExited) continue;
                string state=p.MainWindowHandle!=IntPtr.Zero && IsHungAppWindow(p.MainWindowHandle)?" 窗口无响应":"";
                lines.Add(p.ProcessName+" #"+p.Id+" "+p.WorkingSet64/1048576+"MB"+state);
                if(files.ContainsKey(p.Id)) foreach(var file in files[p.Id]) Scan(file,false);
            } catch(InvalidOperationException) {} catch(System.ComponentModel.Win32Exception) {}
        }
        return string.Join("  ",lines);
    }
    static async Task<string> Latency(string host) {
        if(host==null) return "无网关";
        try {
            using(var ping=new Ping()) {
                var result=await ping.SendPingAsync(host,900);
                return result.Status==IPStatus.Success?result.RoundtripTime+"ms":result.Status.ToString();
            }
        } catch(Exception) {return "不可测";}
    }
    static List<string> ReadEvents(DateTime start,DateTime end) {
        var result=new List<string>();
        foreach(string channel in new[]{"Application","System"}) {
            string query=string.Format("*[System[TimeCreated[@SystemTime >= '{0:o}' and @SystemTime < '{1:o}'] and (EventID=1000 or EventID=1001 or EventID=1002 or EventID=4101 or EventID=2004 or EventID=10400 or EventID=27 or EventID=17 or EventID=18)]]",start,end);
            try {
                using(var reader=new EventLogReader(new EventLogQuery(channel,PathType.LogName,query))) {
                    EventRecord entry;
                    while((entry=reader.ReadEvent())!=null) using(entry) {
                        string info=entry.TimeCreated.Value.ToString("HH:mm:ss")+" "+entry.ProviderName+" #"+entry.Id;
                        if(channel=="Application") {
                            var values=entry.Properties.Select(x=>Convert.ToString(x.Value)).ToArray();
                            if(!values.Any(x=>Games.Concat(WowNames).Any(n=>x.Equals(n+".exe",StringComparison.OrdinalIgnoreCase)))) continue;
                            if(entry.Id==1000 && values.Length>=7) info+="  "+values[0]+" 模块 "+Path.GetFileName(values[3])+" 异常码 "+values[6];
                        } else if(!Regex.IsMatch(entry.ProviderName,"Display|WHEA|NDIS|Resource-Exhaustion|e[12].*express|Netwtw",RegexOptions.IgnoreCase)) continue;
                        result.Add(info);
                    }
                }
            } catch(EventLogException e) {result.Add(channel+" 事件读取失败 "+e.Message);}
        }
        return result;
    }
    async void Sample() {
        if(collecting || exiting) return;
        collecting=true;
        try {
            string processes=Track();
            FinishReport(false);
            DateTime now=DateTime.UtcNow;
            if(now>=eventStart.AddSeconds(12)) {
                var events=await Task.Run(()=>ReadEvents(eventStart,now));
                if(exiting) return;
                eventStart=now;
                foreach(string item in events) Record(item);
            }
            if(processes.Length==0 && report==null) {telemetry.Text="等待游戏启动";return;}
            string load=LoadInfo();
            int[] ids=tracked.Keys.ToArray();
            var probe=await Task.Run(()=>Measure(ids));
            if(exiting) return;
            probes.Enqueue(probe);
            while(probes.Count>90) probes.Dequeue();
            telemetry.Text=probe.Display+"   磁盘 "+probe.Disk;
            Detail(probe.Time.ToString("HH:mm:ss.fff ")+processes+"  "+load+"  磁盘 "+probe.Disk+"  "+probe.Route+"  "+probe.Display+"  TCP "+probe.Tcp);
            if(lastRoute!=null && probe.Route!=lastRoute) Record("网络出口变化  "+lastRoute+" → "+probe.Route);
            lastRoute=probe.Route;
        } catch(Exception e) {if(!exiting) telemetry.Text="诊断异常  "+e.Message;}
        finally {collecting=false;}
    }
    System.Management.ManagementEventWatcher starts;
    void TraceLaunches() {
        try {
            starts=new System.Management.ManagementEventWatcher("SELECT * FROM Win32_ProcessStartTrace WHERE ProcessName='Battle.net.exe' OR ProcessName='Battle.net Launcher.exe'");
            starts.EventArrived+=delegate(object sender,System.Management.EventArrivedEventArgs args) {
                try {
                    int parent=Convert.ToInt32(args.NewEvent["ParentProcessID"]);
                    string source="未知";
                    try {using(var process=Process.GetProcessById(parent)) source=process.ProcessName;} catch(Exception) {}
                    string info="战网进程 "+args.NewEvent["ProcessID"]+"  父进程 "+source+"  PID "+parent;
                    if(!exiting) BeginInvoke(new Action(()=>Detail(info)));
                } catch(InvalidOperationException) {}
            };
            starts.Start();
        } catch(Exception e) {Record("战网启动来源跟踪不可用  "+e.Message);}
    }
    static bool WowRunning() {
        foreach(var name in WowNames) {
            var games=Process.GetProcessesByName(name);
            foreach(var p in games) p.Dispose();
            if(games.Length>0) return true;
        }
        return false;
    }
}
