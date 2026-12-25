using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

partial class Watch {
    class Fault {
        public override string ToString() {
            return Time.ToString("HH:mm:ss")+" "+Title+" "+Evidence+(End.HasValue?" 恢复于 "+End.Value.ToString("HH:mm:ss"):"");
        }
        public DateTime Time;
        public DateTime? End;
        public string Kind, Title, Evidence, Source, Recovery;
        public string Duration {
            get {
                if(!End.HasValue) return "";
                var span=End.Value-Time;
                return span.TotalSeconds<60 ? Math.Max(1,Math.Round(span.TotalSeconds))+" 秒" : (int)span.TotalMinutes+" 分 "+span.Seconds+" 秒";
            }
        }
    }
    readonly List<Fault> faults=new List<Fault>();
    readonly HashSet<DateTime> loginEvents=new HashSet<DateTime>();
    Fault offline;
    readonly List<Fault> pendingPrompts=new List<Fault>();
    bool wasPrompt;
    string lastId;
    DateTime day=DateTime.Today;
    bool dirty=true;
    bool live;
    DateTime lastAlert;
    void Alert(string title,string message) {
        if(!live || !alerts.Checked || !tray.Visible) return;
        if(DateTime.UtcNow<lastAlert.AddSeconds(2)) return;
        lastAlert=DateTime.UtcNow;
        tray.ShowBalloonTip(5000,title,message,System.Windows.Forms.ToolTipIcon.Warning);
    }
    void AddFault(DateTime at,string kind,string title,string evidence,string source) {
        faults.Add(new Fault {Time=at,Kind=kind,Title=title,Evidence=evidence,Source=source});
        dirty=true;
        if(kind!="线索" && kind!="标记" && (DateTime.Now-at).TotalSeconds<30) Alert(title,at.ToString("HH:mm:ss  ")+evidence);
    }
    void PromptState(bool visible) {
        if(visible && !wasPrompt && (offline==null || offline.Kind!="重复登录")) {
            AddFault(DateTime.Now,"重复登录","战网重复登录","检测到弹窗","重复登录弹窗，等待战网确认");
            pendingPrompts.Add(faults.Last());
        }
        wasPrompt=visible;
    }
    void BattleEvent(string line) {
        bool lost=line.Contains("Disconnected from Battle.net:");
        if(!lost && !line.Contains("isOffline=false") && !line.Contains("Logged into Battle.net successfully")) return;
        DateTime at;
        if(line.Length<28 || !DateTime.TryParseExact(line.Substring(2,26),"yyyy-MM-dd HH:mm:ss.ffffff",CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,out at)) return;
        at=at.ToLocalTime();
        if(at.Date!=day || !loginEvents.Add(at)) return;
        if(lost) {
            bool duplicate=line.Contains("ERROR_SESSION_DUPLICATE");
            var code=Regex.Match(line,@"ERROR_[A-Z_0-9]+").Value;
            string reason=duplicate?"检测到重复会话 · 60":line.Contains("SOCKET_CLOSED")?"连接关闭 · 1016":"战网服务连接中断";
            var prompt=duplicate?pendingPrompts.OrderBy(f=>Math.Abs((f.Time-at).TotalSeconds)).FirstOrDefault(f=>Math.Abs((f.Time-at).TotalSeconds)<12):null;
            if(prompt!=null) {
                pendingPrompts.Remove(prompt);
                prompt.Time=at;prompt.Source=code;prompt.Evidence=reason;
                offline=prompt;
                dirty=true;
                return;
            }
            AddFault(at,duplicate?"重复登录":"战网断线",duplicate?"战网重复登录":"战网断线",reason,code);
            offline=faults.Last();
        } else if(offline!=null && at>=offline.Time) {
            offline.End=at;
            offline.Recovery="战网恢复在线";
            offline=null;
            dirty=true;
        }
    }
    void GameEvent(DateTime at,string msg) {
        if(at.Date!=day) return;
        if(msg.Contains("手动标记：")) {AddFault(at,"标记","手动标记","卡顿或掉线",msg);return;}
        if(msg.StartsWith("D3Debug.txt") || msg.StartsWith("Connection.log") || msg.StartsWith("WowConnection.log")) {
            if(!Regex.IsMatch(msg,"Disconnected|connection (reset|lost|closed)|WOW[0-9]+",RegexOptions.IgnoreCase)) return;
            bool wow=!msg.StartsWith("D3Debug");
            if(!wow && NearAction(fastExits,at)) return;
            string code=Regex.Match(msg,"WOW[0-9]+").Value;
            bool explicitLoss=wow && (code.Length>0 || Regex.IsMatch(msg,"realm connection disconnected|client disconnected",RegexOptions.IgnoreCase));
            AddFault(at,explicitLoss?"魔兽断线":"线索",wow?"魔兽世界连接中断":"暗黑 III 连接中断",code.Length>0?code:"游戏日志记录断开",msg);
            return;
        }
        bool wowGame=msg.StartsWith("Wow",StringComparison.OrdinalIgnoreCase) || msg.StartsWith("跟踪 Wow",StringComparison.OrdinalIgnoreCase);
        string title=wowGame?"魔兽世界退出":"暗黑 III 退出";
        var match=Regex.Match(msg,@"PID +([0-9]+)");
        string id=match.Groups[1].Value;
        bool gone=msg.Contains("暗黑 III 未运行");
        if((msg.Contains(" 已退出  PID") && (msg.StartsWith("Diablo") || wowGame)) || (gone && lastId!=null)) {
            if(gone) msg="原进程 PID "+lastId+" 消失，旧版未记录退出码";
            if(!wowGame) lastId=null;
            var code=Regex.Match(msg,"0x[A-F0-9]{8}").Value;
            var prior=faults.LastOrDefault(f=>f.Kind=="线索" && f.Title.StartsWith(wowGame?"魔兽":"暗黑") && f.Time<=at && (at-f.Time).TotalSeconds<=10);
            string evidence=code.Length==0?"进程消失 · 无退出码":"退出码 "+code;
            if(prior!=null) evidence="断开后 "+(int)(at-prior.Time).TotalSeconds+" 秒退出";
            if(code=="0xC0000005") evidence="访问冲突 · 0xC0000005";
            if(!wowGame && NearAction(speedRestarts,at)) evidence="D3Speed 超时重启";
            var existing=faults.LastOrDefault(f=>f.Title==title && !f.End.HasValue && (at-f.Time).TotalSeconds<5);
            if(existing!=null && !gone) {existing.Evidence=evidence;existing.Source=msg;dirty=true;return;}
            if(existing==null) AddFault(at,"游戏退出",title,evidence,msg+(prior==null?"":Environment.NewLine+prior.Source));
        } else if(id.Length>0 && (msg.Contains("暗黑 III 运行中") || msg.StartsWith("跟踪 Diablo") || msg.StartsWith("跟踪 Wow"))) {
            if(!wowGame) lastId=id;
            var fault=faults.LastOrDefault(f=>f.Title==title && !f.End.HasValue && f.Time<=at);
            if(fault!=null) {fault.End=at;fault.Recovery="检测到新进程 PID "+id;dirty=true;}
        }
    }
    void LoadDay() {
        day=DateTime.Today;
        LoadActions();
        faults.Clear(); pendingPrompts.Clear(); loginEvents.Clear(); offline=null; lastId=null;
        dirty=true;
        try {
            string date=day.ToString("yyyy-MM-dd");
            var lines=File.Exists(Log)?File.ReadLines(Log).Where(l=>l.StartsWith(date)).ToArray():new string[0];
            // The earlier local connection test used a dummy WowT process with exit code 37.
            var tests=new HashSet<string>(lines.Where(l=>l.IndexOf(']')>19 && l.Contains("WowT 已退出") && l.Contains("0x00000025") && l.EndsWith("运行 5 秒"))
                .Select(l=>l.Substring(0,16)+l.Substring(19,l.IndexOf(']')-19)));
            foreach(string line in lines) {
                if(!line.StartsWith(date) || line.Length<24) continue;
                int start=line.IndexOf("] ");
                if(start>19 && tests.Contains(line.Substring(0,16)+line.Substring(19,start-19)) && (line.Contains("WowT") || line.Contains("WOW51900319"))) continue;
                DateTime time;
                if(start>0 && DateTime.TryParse(line.Substring(0,19),out time)) GameEvent(time,line.Substring(start+2));
            }
            var folder=new DirectoryInfo(Path.Combine(Local,@"Battle.net\Logs"));
            if(folder.Exists) foreach(var file in folder.GetFiles("battle.net-*.log").Where(f=>f.LastWriteTime>=day && f.Length>5000).OrderBy(f=>f.Name)) {
                using(var stream=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                using(var reader=new StreamReader(stream)) {
                    string line;
                    while((line=reader.ReadLine())!=null) BattleEvent(line);
                }
            }
        } catch(IOException) {diagnosis.Text="部分历史记录正在使用";}
        catch(UnauthorizedAccessException) {diagnosis.Text="无法读取部分历史记录";}
    }
}
