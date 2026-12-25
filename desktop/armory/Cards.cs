using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Text;

internal sealed class Cards {
    readonly Library db;
    readonly int selected;
    internal Cards(Library library, int slot) { db = library; selected = slot; }
    internal static readonly string[] Keys = { "左键", "右键", "1", "2", "3", "4" };
    internal static string[] Categories(Plan p) {
        if (p.theme == "shadow") return new[] { "武器", "护甲", "饰品", "额外" };
        if (p.theme == "free") return new[] { "不限类别", "不限类别", "不限类别" };
        return new[] { "武器", "护甲", "饰品" };
    }
    static string Clean(string value, int max) {
        return new string(value.Where(c => !char.IsControl(c)).Take(max).ToArray());
    }
    string Card(Plan p, Companion f, string title, int flow) {
        var rows = new List<string>();
        var gear = f == null ? p.gear : f.gear;
        string actor = f == null ? p.hero : f.hero;
        int start = 0;
        for (int i = 0; i < gear.Length; i++) {
            if (i == 12 && f != null && actor != "templar") continue;
            if (i == selected) start = rows.Count;
            var r = gear[i];
            Equipment item;
            db.items.TryGetValue(r.id,out item);
            var fields = new[] { db.slots[i], db.Item(r.id),
                string.Join(" · ",r.must.Where(k=>!db.stats[k].secondary).Select(k=>db.stats[k].name)),
                string.Join(" · ",r.must.Where(k=>db.stats[k].secondary).Select(k=>db.stats[k].name)),
                string.Join(" · ",r.alt.Select(k=>db.Alternate(p,r,i,k,f!=null))), i.ToString(),
                (item == null ? -1 : i == 10 ? 10 : item.icon).ToString(),
                item == null ? "" : item.set ? "set" : item.eth ? "eth" : "leg" };
            rows.Add(string.Join("\t", fields.Select(v => Clean(v,256))));
        }
        rows.Insert(0,string.Join("\t",Clean(title,80),start,f==null?"hero":actor,flow,db.portraits[actor]));
        if (f != null) {
            var data = db.followers[actor];
            var skills = gear[13].id == data.relics[1] ? data.skills : f.skills.Select(i=>data.skills[i]).ToArray();
            for (int i=0;i<skills.Length;i++) rows.Add("S\t技能 " + (i+1) + "\t" + skills[i]);
        } else {
            var h = db.heroes[actor];
            for (int i=0;i<6;i++) {
                var pair = p.active[i];
                Skill skill;
                string rune = "";
                if (h.skills.TryGetValue(pair[0],out skill) && !skill.runes.TryGetValue(pair[1],out rune)) rune = "无符文";
                rows.Add(string.Join("\t","S",Keys[i],skill==null?"未选择":skill.name,rune));
            }
            foreach (string k in p.passive) rows.Add("S\t被动\t" + (k==""?"未选择":h.passive[k]));
            var labels = Categories(p);
            for (int i=0;i<labels.Length;i++) rows.Add("C\t" + labels[i] + "\t" + db.Item(p.cube[i]) + "\t");
        }
        return string.Join("\n",rows);
    }
    internal string Pack(Plan plan, IEnumerable<Plan> saved, bool companion) {
        var blocks = new List<string> { companion ? plan.follower.hero : "hero" };
        foreach (var f in db.presets.Where(x=>x.mode=="push"))
            blocks.Add(Card(null,f,db.names[f.hero]+" · 冲层预设",-1));
        int flow = 0;
        var templates = db.variants[plan.theme].OrderByDescending(x => x.hero == plan.hero);
        foreach (var p in new[]{plan}.Concat(saved).Concat(templates).Take(200)) {
            string label = flow==0 ? "当前" : string.IsNullOrEmpty(p.id) ? "模板" : "我的";
            string block = Card(p,null,string.Join(" · ",label,db.names[p.hero],p.name,db.Season(p)),flow);
            if (p.follower!=null) block += "\n\n"+Card(p,p.follower,db.names[p.follower.hero]+" · 方案",flow);
            blocks.Add(block);
            flow++;
        }
        while (blocks.Count > 4) {
            byte[] data = Encoding.UTF8.GetBytes(string.Join("\n\n",blocks));
            using (var buffer = new MemoryStream()) {
                using (var gzip = new GZipStream(buffer, CompressionMode.Compress,true)) gzip.Write(data,0,data.Length);
                if (data.Length <= 1048576 && buffer.Length <= 17500)
                    return "d3gear:pack/" + Convert.ToBase64String(buffer.ToArray()).TrimEnd('=').Replace('+','-').Replace('/','_');
            }
            blocks.RemoveRange(4+(flow+1)/2,flow/2);
            if (flow==1) break;
            flow=(flow+1)/2;
        }
        throw new InvalidDataException("当前配装超出浮层容量。");
    }
}
