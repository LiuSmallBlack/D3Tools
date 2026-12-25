using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Windows.Forms;

public class Board { public int season; public object[][] rows; }
public class Snapshot : Upload { public string hero; public string[][] active; public string[] passive, cube, gems; }
public class Feed {
    public string theme;
    public int season;
    public Snapshot[] builds;
    public Dictionary<string,Board> boards;
    internal IEnumerable<Plan> ConvertPlans(Library db) {
        foreach(var row in builds) {
            Plan p;
            try {
                var match=db.variants[theme].Where(x=>x.hero==row.hero).OrderByDescending(x=>x.gear.Count(r=>r.id!="" && row.items.Contains(r.id))).First();
                p=Json.Copy(match);
                p.name=db.Item(row.items[11])+" · "+row.player;
                p.gear=row.items.Select((k,i)=>new Roll { id=k, must=row.observed[i].Distinct().ToList() }).ToArray();
                p.active=row.active;
                // D3Speed sometimes omits the unreported fourth passive.
                p.passive=row.passive.Length==3 ? row.passive.Concat(new[]{""}).ToArray() : row.passive;
                p.gems=row.gems;
                p.cube=row.cube.Concat(Enumerable.Repeat("",4)).Take(p.cube.Length).ToArray();
                p.special.Clear();
                p.upload=new Upload { player=row.player, captured=row.captured, items=row.items, observed=row.observed, theme=theme };
                if(row.observed.Length!=13 || row.player==null || !db.Valid(p) || p.gear.Where((r,i)=>r.id!="" && !db.Fits(p.hero,p.gear,i,r.id,theme)).Any()) continue;
            } catch(Exception) { continue; } // Ignore incomplete snapshots independently.
            yield return p;
        }
    }
}
internal sealed partial class Workshop {
    Feed feed;
    bool fetching;
    void ShowRanks(string filter) {
        string key=filter??plan.hero;
        Board board;
        if(feed==null || !feed.boards.TryGetValue(key,out board) || board==null || board.rows==null) {
            plans.Items.Add("暂无单人榜数据"); return;
        }
        plans.Items.Add(db.names[key]+(board.season==feed.season?" · 本轮":" · 往期归档"));
        foreach(var row in board.rows) if(row!=null && row.Length>=3)
            plans.Items.Add(string.Format("#{0}   {1}   {2} 层",row[0],row[1],row[2]));
    }
    async void RefreshLive() {
        if(fetching) return;
        fetching=true;
        status.Text="正在同步国服数据…";
        try {
            using(var client=new WebClient())
            using(var timeout=new Timer { Interval=12000 }) {
                timeout.Tick+=delegate { client.CancelAsync(); };
                timeout.Start();
                var data=await client.DownloadDataTaskAsync(new Uri("http://113.249.111.107:10007/live/cn.json"));
                if(IsDisposed) return;
                var next=Json.Parse<Feed>(data);
                if(next.boards==null || !db.themes.ContainsKey(next.theme)) throw new FormatException();
                var rows=next.ConvertPlans(db).ToList();
                feed=next;
                live.Clear(); live.AddRange(rows);
                status.Text="单人榜仅提供成绩。玩家实装来自 D3Speed 公开上传，组队情况未知。";
            }
        } catch(Exception) {
            if(!IsDisposed) status.Text="国服同步失败，显示上次数据或内置实装。";
        } finally {
            fetching=false;
            if(!IsDisposed && source.SelectedIndex>=2) Browse();
        }
    }
}
