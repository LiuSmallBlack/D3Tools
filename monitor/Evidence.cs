using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Watch {
    const string LoginHost="account.battlenet.com.cn";
    static readonly string Reports=Path.Combine(Path.GetDirectoryName(Log),"Incidents");
    Label diagnosis;
    string report, lastRoute;
    DateTime until, firstEvent;
    readonly Queue<Probe> probes=new Queue<Probe>();
    readonly Queue<Tuple<DateTime,string>> buffer=new Queue<Tuple<DateTime,string>>();
    readonly List<string> reasons=new List<string>();
    class Probe {
        public DateTime Time=DateTime.Now;
        public string Gateway, InternetA, InternetB, Login, Route, Tcp, Disk;
        public bool PublicOK {get {return InternetA.EndsWith("ms") || InternetB.EndsWith("ms");}}
        public bool LoginOK {get {return Login.EndsWith("ms");}}
        public string Display {get {return "网关 "+Gateway+"   公网 "+InternetA+" / "+InternetB+"   战网网站 "+Login;}}
    }
    [DllImport("iphlpapi.dll")] static extern uint GetBestInterface(uint address,out uint index);
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(IntPtr data,ref int length,bool sort,int family,int type,int reserved);
    static string TcpCounts(int[] ids) {
        var states=ids.ToDictionary(id=>id,id=>new int[3]);
        foreach(int family in new[]{2,23}) {
            int length=0;
            // TCP_TABLE_OWNER_PID_ALL, MIB_TCPROW_OWNER_PID and MIB_TCP6ROW_OWNER_PID.
            if(GetExtendedTcpTable(IntPtr.Zero,ref length,false,family,5,0)!=122) return "不可测";
            length+=4096;
            IntPtr data=Marshal.AllocHGlobal(length);
            try {
                if(GetExtendedTcpTable(data,ref length,false,family,5,0)!=0) return "不可测";
                int stride=family==2?24:56;
                int count=Marshal.ReadInt32(data);
                for(int i=0;i<count && 4+(i+1)*stride<=length;i++) {
                    int row=4+i*stride;
                    int pid=Marshal.ReadInt32(data,row+stride-4);
                    if(!states.ContainsKey(pid)) continue;
                    int state=Marshal.ReadInt32(data,row+(family==2?0:48));
                    if(state>=3) states[pid][state==5?0:state<5?1:2]++;
                }
            } finally {Marshal.FreeHGlobal(data);}
        }
        return string.Join(" ",states.Select(s=>"#"+s.Key+"="+string.Join("/",s.Value)));
    }
    static async Task<string> LoginProbe() {
        using(var client=new TcpClient()) {
            var elapsed=Stopwatch.StartNew();
            try {
                var connect=client.ConnectAsync(LoginHost,443);
                if(await Task.WhenAny(connect,Task.Delay(1400))!=connect) return "超时";
                await connect;
                return elapsed.ElapsedMilliseconds+"ms";
            } catch(SocketException e) {return e.SocketErrorCode.ToString();}
        }
    }
    static string RouteTo(string host,out string gateway) {
        gateway=null;
        uint index;
        if(GetBestInterface(BitConverter.ToUInt32(IPAddress.Parse(host).GetAddressBytes(),0),out index)!=0) return "无IPv4路由";
        foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces()) {
            if(adapter.OperationalStatus!=OperationalStatus.Up || !adapter.Supports(NetworkInterfaceComponent.IPv4)) continue;
            var props=adapter.GetIPProperties();
            if(props.GetIPv4Properties().Index!=index) continue;
            var gw=props.GatewayAddresses.FirstOrDefault(g=>g.Address.AddressFamily==AddressFamily.InterNetwork);
            if(gw!=null) gateway=gw.Address.ToString();
            return adapter.NetworkInterfaceType+"#"+index+" 网关="+(gateway??"无");
        }
        return "接口未知";
    }
    [DllImport("pdh.dll")] static extern uint PdhOpenQueryW(IntPtr source,IntPtr user,out IntPtr query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(IntPtr query,string path,IntPtr user,out IntPtr counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterValue(IntPtr counter,uint format,IntPtr type,out CounterValue value);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);
    [StructLayout(LayoutKind.Sequential)] struct CounterValue {public uint Status;public double Value;}
    IntPtr diskQuery,diskCounter;
    string DiskLoad() {
        if(diskQuery==IntPtr.Zero) {
            if(PdhOpenQueryW(IntPtr.Zero,IntPtr.Zero,out diskQuery)!=0) return "不可测";
            if(PdhAddEnglishCounterW(diskQuery,@"\PhysicalDisk(_Total)\% Idle Time",IntPtr.Zero,out diskCounter)!=0) return "不可测";
        }
        CounterValue value;
        if(diskCounter==IntPtr.Zero || PdhCollectQueryData(diskQuery)!=0 || PdhGetFormattedCounterValue(diskCounter,512,IntPtr.Zero,out value)!=0 || value.Status>1) return "--";
        return Math.Max(0,100-value.Value).ToString("F0")+"%";
    }
    async Task<Probe> Measure(int[] ids) {
        var sample=new Probe();
        string gateway;
        try {sample.Route=RouteTo("223.5.5.5",out gateway);}
        catch(NetworkInformationException) {sample.Route="路由读取失败";gateway=null;}
        sample.Tcp=TcpCounts(ids);
        sample.Disk=DiskLoad();
        var times=await Task.WhenAll(Latency(gateway),Latency("223.5.5.5"),Latency("119.29.29.29"),LoginProbe());
        sample.Gateway=times[0]; sample.InternetA=times[1]; sample.InternetB=times[2]; sample.Login=times[3];
        return sample;
    }
    string Assessment() {
        var window=probes.Where(p=>Math.Abs((p.Time-firstEvent).TotalSeconds)<=6).ToArray();
        if(reasons.Any(r=>r.Contains("ERROR_SESSION_DUPLICATE"))) return "战网报告重复登录（60）";
        if(reasons.Any(r=>r.Contains("0xC0000005"))) return "游戏进程访问冲突，请查看异常模块";
        if(window.Length<2) return "对照样本不足，暂无法定位";
        if(window.Select(p=>p.Route).Distinct().Count()>1) return "同期出口路由变化，检查网络切换";
        if(window.Count(p=>!p.PublicOK && !p.LoginOK)>=2) return "多处探测同时失败，检查出口与本地网络";
        if(window.Count(p=>p.PublicOK && !p.LoginOK)>=2) return "公网有响应，战网网站连接多次失败";
        if(window.All(p=>p.LoginOK && p.PublicOK) && reasons.Any(r=>r.Contains("SOCKET_CLOSED"))) return "战网连接关闭，同期公网与网站可达";
        if(window.All(p=>p.LoginOK && p.PublicOK)) return "公网与战网网站可达，游戏链路原因未定";
        return "对照探测结果不一致，原因未定";
    }
    void SaveEvidence(string line) {
        DateTime now=DateTime.Now;
        buffer.Enqueue(Tuple.Create(now,line));
        while(buffer.Count>0 && (now-buffer.Peek().Item1).TotalSeconds>60) buffer.Dequeue();
        if(report!=null) File.AppendAllText(report,line+Environment.NewLine,Encoding.UTF8);
    }
    void Incident(string reason) {
        try {
            DateTime now=DateTime.Now;
            if(report==null) {
                Directory.CreateDirectory(Reports);
                foreach(var old in new DirectoryInfo(Reports).GetFiles("????????-??????-???.txt").OrderByDescending(f=>f.LastWriteTimeUtc).Skip(99)) {
                    if(System.Text.RegularExpressions.Regex.IsMatch(old.Name,@"^[0-9]{8}-[0-9]{6}-[0-9]{3}[.]txt$")) old.Delete();
                }
                report=Path.Combine(Reports,now.ToString("yyyyMMdd-HHmmss-fff")+".txt");
                firstEvent=now;
                reasons.Clear();
                File.WriteAllLines(report,new[]{"本地时间 · 事件前至多 60 秒，最后一次关联事件后 30 秒",
                    "网关与公网 ICMP 223.5.5.5 / 119.29.29.29，网站 TCP "+LoginHost+":443，游戏 TCP #PID=已建立/握手/关闭中"}.Concat(buffer.Select(b=>b.Item2)),Encoding.UTF8);
            }
            until=now.AddSeconds(30);
            reasons.Add(reason);
            diagnosis.Text=now.ToString("HH:mm:ss  ")+Assessment();
            Detail("事件  "+reason+"  初判  "+Assessment());
        } catch(Exception e) {report=null;diagnosis.Text="事件保存失败  "+e.Message;}
    }
    void FinishReport(bool closing) {
        if(report==null || (!closing && DateTime.Now<until)) return;
        string result=Assessment();
        diagnosis.Text=firstEvent.ToString("HH:mm:ss  ")+result;
        Record((closing?"提前结束采样  ":"诊断结果  ")+result);
        report=null;
    }
    void ShowReports(object sender,EventArgs args) {
        try {
            Directory.CreateDirectory(Reports);
            Process.Start("explorer.exe",Reports);
        } catch(Exception e) {MessageBox.Show(e.Message);}
    }
}
