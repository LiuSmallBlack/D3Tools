using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

partial class Watch {
    readonly HashSet<DateTime> fastExits=new HashSet<DateTime>();
    readonly HashSet<DateTime> speedRestarts=new HashSet<DateTime>();
    static string MarkerFile { get {return Path.Combine(Path.GetDirectoryName(Log),"D3Speed-events.txt");} }
    delegate bool WindowCallback(IntPtr hwnd,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,WindowCallback callback,IntPtr data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder name,int capacity);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint message,IntPtr size,StringBuilder text,uint flags,uint timeout,out IntPtr result);

    static readonly Regex SpeedLine=new Regex(@"\[(\d\d:\d\d:\d\d)\]\s*(已拉闸|开始重启[:：]超时|结束D3)");
    void ReadActions(string text,DateTime started,DateTime now) {
        DateTime date=now.Date;
        var matches=SpeedLine.Matches(text);
        var actions=new List<Tuple<DateTime,string>>();
        DateTime last=now.AddSeconds(2);
        for(int i=matches.Count-1;i>=0;i--) {
            TimeSpan time;
            if(!TimeSpan.TryParse(matches[i].Groups[1].Value,out time)) continue;
            if(date+time>last) date=date.AddDays(-1);
            last=date+time;
            if(last<now.Date.AddMinutes(-1) || last<started.AddSeconds(-1)) break;
            actions.Add(Tuple.Create(last,matches[i].Groups[2].Value));
        }
        DateTime timeout=DateTime.MinValue;
        actions.Reverse();
        foreach(var action in actions) {
            if(action.Item2=="已拉闸") fastExits.Add(action.Item1);
            else if(action.Item2=="结束D3") {
                if((action.Item1-timeout).TotalSeconds<=60) speedRestarts.Add(action.Item1);
            } else timeout=action.Item1;
        }
    }
    void RefreshActions() {
        int count=fastExits.Count+speedRestarts.Count;
        var sources=new Dictionary<int,DateTime>();
        foreach(var p in Process.GetProcessesByName("D3Speed")) using(p) {
            try {sources[p.Id]=p.StartTime;}
            catch(InvalidOperationException) {} catch(System.ComponentModel.Win32Exception) {}
        }
        if(sources.Count==0) return;
        // Include hidden windows when D3Speed is minimized to the tray.
        EnumWindows(delegate(IntPtr root,IntPtr unused) {
            int pid;
            GetWindowThreadProcessId(root,out pid);
            if(!sources.ContainsKey(pid)) return true;
            EnumChildWindows(root,delegate(IntPtr child,IntPtr data) {
                var cls=new StringBuilder(128);
                GetClassName(child,cls,cls.Capacity);
                if(cls.ToString().IndexOf("RICHEDIT",StringComparison.OrdinalIgnoreCase)<0) return true;
                int owner;
                GetWindowThreadProcessId(child,out owner);
                if(owner!=pid) return true;
                var text=new StringBuilder(131072);
                IntPtr length;
                if(SendMessageTimeout(child,13,(IntPtr)text.Capacity,text,2,350,out length)!=IntPtr.Zero && length.ToInt64()>0)
                    ReadActions(text.ToString(),sources[pid],DateTime.Now);
                return true;
            },IntPtr.Zero);
            return true;
        },IntPtr.Zero);
        if(count==fastExits.Count+speedRestarts.Count) return;
        try {
            File.WriteAllLines(MarkerFile,fastExits.Select(t=>"exit "+t.Ticks).Concat(speedRestarts.Select(t=>"restart "+t.Ticks)));
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
    void LoadActions() {
        fastExits.Clear();speedRestarts.Clear();
        try {
            if(File.Exists(MarkerFile)) foreach(string line in File.ReadLines(MarkerFile)) {
                var parts=line.Split(' ');
                long ticks;
                if(parts.Length!=2 || !long.TryParse(parts[1],out ticks) || ticks<day.AddMinutes(-1).Ticks || ticks> DateTime.Now.AddSeconds(2).Ticks) continue;
                if(parts[0]=="exit") fastExits.Add(new DateTime(ticks));
                if(parts[0]=="restart") speedRestarts.Add(new DateTime(ticks));
            }
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
        RefreshActions();
    }
    static bool NearAction(HashSet<DateTime> actions,DateTime when) {
        // D3Watch samples the game log every two seconds. Allow a second for timestamp rounding.
        return actions.Any(t=>t<=when && (when-t).TotalSeconds<=3);
    }
    static bool DisconnectSignal(string value) {
        return Regex.IsMatch(value,@"^(Disconnected|connection (reset|lost|closed))$",RegexOptions.IgnoreCase);
    }
}
