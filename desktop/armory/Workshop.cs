using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading;

internal sealed partial class Workshop : Form {
    readonly Library db = Library.Load();
    readonly string path = Path.Combine(Armory.DirectoryPath,"builds.json");
    readonly ComboBox source = Dropdown(), hero = Dropdown(), season = Dropdown(), actor = Dropdown();
    readonly ListBox plans = new ListBox { BorderStyle=BorderStyle.None, IntegralHeight=false };
    readonly TextBox name = new TextBox { MaxLength=80 };
    readonly Label status = new Label { ForeColor=Muted, AutoEllipsis=true };
    readonly Panel editor = new Panel { AutoScroll=true, BackColor=Slate };
    readonly Button[] slots = new Button[14];
    readonly Button[] tabs = new Button[5];
    readonly List<Plan> live = new List<Plan>();
    List<Plan> saved = new List<Plan>();
    Plan plan;
    bool dirty, syncing, companion;
    int selected, page;
    string Actor { get { return companion ? plan.follower.hero : plan.hero; } }
    Roll[] Gear { get { return companion ? plan.follower.gear : plan.gear; } }
    internal static void Run() {
        bool first;
        using (var signal = new EventWaitHandle(false,EventResetMode.AutoReset,"D3Tools.Armory.Show"))
        using (var mutex = new Mutex(true,"D3Tools.Armory",out first)) {
            if (!first) { signal.Set(); return; }
            using (var window = new Workshop())
            using (var timer = new System.Windows.Forms.Timer { Interval=200 }) {
                timer.Tick += delegate {
                    if (!signal.WaitOne(0)) return;
                    if (window.WindowState==FormWindowState.Minimized) window.WindowState=FormWindowState.Normal;
                    window.Activate();
                };
                timer.Start();
                Application.Run(window);
            }
        }
    }
    static T Put<T>(Control parent,T c,int x,int y,int width,int height) where T:Control {
        parent.Controls.Add(c);
        c.SetBounds(x,y,width,height);
        return c;
    }
    static Button ActionButton(Control parent,string title,int x,int y,int width,Action action,bool primary=false) {
        var button=Put(parent,new ForgeButton { Text=title, Primary=primary, BackColor=Tile, ForeColor=Ivory },x,y,width,34);
        button.Click += delegate { action(); };
        return button;
    }
    static void LabelAt(Control parent,string title,int x,int y,int width,int height=26) {
        Put(parent,new Label { Text=title, AutoEllipsis=true, UseMnemonic=false, TextAlign=ContentAlignment.MiddleLeft },x,y,width,height);
    }
    Workshop() {
        Text="D3Tools  ·  配装工坊";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Font=new Font("Microsoft YaHei UI",14,GraphicsUnit.Pixel);
        BackColor=Night;
        ForeColor=Ivory;
        StartPosition=FormStartPosition.CenterScreen;
        DoubleBuffered=true;
        SuspendLayout();
        ClientSize=new Size(1240,660);
        MinimumSize=Size;
        var screen=Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize=new Size(Math.Max(1240,Math.Min(1460,screen.Width-70)),Math.Max(660,Math.Min(850,screen.Height-95)));
        Directory.CreateDirectory(Armory.DirectoryPath);
        if (File.Exists(path)) {
            try { saved=db.Restore(path); }
            catch(Exception ex) { throw new InvalidDataException("无法读取配装，请检查 " + path + "\n" + ex.Message); }
        }
        brand.Font=new Font(Font.FontFamily,21,FontStyle.Bold,GraphicsUnit.Pixel);
        Controls.Add(brand);
        plans.BackColor=Slate;
        plans.ForeColor=Ivory;
        plans.DrawMode=DrawMode.OwnerDrawFixed;
        plans.ItemHeight=54;
        plans.DrawItem+=PaintPlan;
        name.BackColor=Tile;
        name.ForeColor=Ivory;
        name.BorderStyle=BorderStyle.FixedSingle;
        name.Font=heading;
        Put(this,source,16,58,205,30).Items.AddRange(new[]{"流派库","我的配装","国服实装 · 玩家上传","国服单人天梯"});
        Put(this,hero,16,96,205,30).Items.Add("全部职业");
        hero.Items.AddRange(db.heroes.Keys.Select(k=>db.names[k]).ToArray());
        hero.SelectedIndex=0;
        source.SelectedIndex=saved.Count==0?0:1;
        source.SelectionChangeCommitted += delegate { Browse(); if(source.SelectedIndex>=2) RefreshLive(); };
        hero.SelectionChangeCommitted += delegate { Browse(); };
        Put(this,plans,16,136,205,388);
        plans.MouseMove+=(sender,e)=>{
            int index=plans.IndexFromPoint(e.Location);
            string tip=index<0?"":plans.Items[index].ToString();
            if(hints.GetToolTip(plans)!=tip) hints.SetToolTip(plans,tip);
        };
        plans.SelectedIndexChanged += delegate {
            var row=plans.SelectedItem as Entry;
            if (row==null || row.plan==null) return;
            if (LeavePlan()) LoadPlan(row.plan);
            else plans.ClearSelected();
        };
        tools[0]=ActionButton(this,"刷新国服",16,534,98,RefreshLive);
        tools[1]=ActionButton(this,"删除方案",123,534,98,Delete);
        tools[2]=ActionButton(this,"导入 JSON",16,577,98,Import);
        tools[3]=ActionButton(this,"导出备份",123,577,98,Export);
        Put(this,season,110,16,111,30).Items.AddRange(db.themes.Values.Select(x=>x[0]).ToArray());
        season.SelectionChangeCommitted += delegate { ChangeSeason(db.themes.Keys.ElementAt(season.SelectedIndex)); };
        Put(this,name,238,16,275,30);
        name.TextChanged += delegate { if (!syncing) { plan.name=name.Text; Changed(); } };
        Put(this,actor,525,16,200,30).Items.Add("角色");
        actor.Items.AddRange(db.presets.Select(f=>db.names[f.hero]+" · "+db.followerModes[f.mode]).ToArray());
        actor.SelectionChangeCommitted += delegate { SwitchActor(); };
        actions[0]=ActionButton(this,"保存",740,12,83,delegate { SavePlan(false); },true);
        actions[1]=ActionButton(this,"另存为",832,12,96,delegate { SavePlan(true); });
        actions[2]=ActionButton(this,"游戏浮层",939,12,151,delegate {
            Guard(delegate {
                string url=new Cards(db,selected).Pack(plan,saved.Where(x=>x.id!=plan.id),companion);
                Process.Start(new ProcessStartInfo(Application.ExecutablePath,"/overlay "+url) { UseShellExecute=false });
            });
        },true);
        string[] labels={"装备词条","技能符文","魔盒与宝石","赛季与备注","全身清单"};
        for(int i=0;i<tabs.Length;i++) {
            int index=i;
            tabs[i]=ActionButton(this,labels[i],238+i*172,56,164,delegate { page=index; Render(); });
            ((ForgeButton)tabs[i]).Tab=true;
        }
        Controls.Add(stage);
        stage.Paint+=PaintStage;
        for(int i=0;i<slots.Length;i++) {
            int index=i;
            slots[i]=ActionButton(stage,"",0,0,100,delegate { selected=index; page=0; Render(); });
            slots[i].Font=small;
            slots[i].BackColor=Slate;
            ((ForgeButton)slots[i]).Sheet=icons;
        }
        Put(this,editor,456,101,634,515);
        Put(this,status,16,621,1070,24);
        FormClosing += (s,e)=> { if(!LeavePlan()) e.Cancel=true; };
        Arrange();
        Resize+=delegate {
            if(WindowState==FormWindowState.Minimized) return;
            int previous=editor.Width;
            Arrange();
            if(plan!=null && page==0 && previous!=editor.Width) Render();
        };
        ResumeLayout(true);
        LoadPlan(saved.FirstOrDefault() ?? db.variants["conflict"][0]);
        Browse();
    }
    class Entry {
        internal Plan plan;
        internal string title;
        public override string ToString() { return title; }
    }
    void Browse() {
        plans.BeginUpdate();
        plans.Items.Clear();
        string filter=hero.SelectedIndex<=0?null:db.heroes.Keys.ElementAt(hero.SelectedIndex-1);
        if(source.SelectedIndex==3) ShowRanks(filter);
        else {
            IEnumerable<Plan> rows=db.variants[plan.theme];
            if(source.SelectedIndex==1) rows=saved;
            if(source.SelectedIndex==2) rows=feed==null?(IEnumerable<Plan>)db.examples:live;
            foreach(var p in rows.Where(x=>filter==null || x.hero==filter))
                plans.Items.Add(new Entry { plan=p, title=db.names[p.hero]+" · "+p.name+(source.SelectedIndex==1?" · "+db.Season(p):"") });
        }
        plans.EndUpdate();
        plans.Invalidate();
    }
    void LoadPlan(Plan p) {
        plan=Json.Copy(p);
        syncing=true;
        name.Text=plan.name;
        syncing=false;
        season.SelectedIndex=db.themes.Keys.ToList().IndexOf(plan.theme);
        companion=false;
        actor.Items[0]=db.names[plan.hero]+(plan.follower==null?"":" · 随从："+db.names[plan.follower.hero]);
        actor.SelectedIndex=0;
        selected=page=0;
        dirty=false;
        status.Text=db.names[p.hero]+" · "+db.Season(p)+" · "+(string.IsNullOrEmpty(p.id)?"点击保存可加入我的配装":"已保存");
        Render();
    }
    void Changed() { dirty=true; status.Text=db.names[plan.hero]+" · "+db.Season(plan)+" · 有未保存修改"; }
    bool LeavePlan() {
        if (!dirty) return true;
        var answer=MessageBox.Show(this,"保存当前配装的修改？","配装工坊",MessageBoxButtons.YesNoCancel);
        return answer==DialogResult.No || (answer==DialogResult.Yes && SavePlan(false));
    }
    bool Guard(Action action) {
        try { action(); return true; }
        catch(Exception error) { MessageBox.Show(this,error.Message,"配装工坊"); return false; }
    }
    void Commit(List<Plan> next) {
        Library.Save(path,next);
        saved=next;
        Browse();
    }
    bool SavePlan(bool copy) {
        return Guard(delegate {
            if(!db.Valid(plan)) throw new InvalidDataException("请检查配装名称和词条。");
            var p=Json.Copy(plan);
            if(copy || string.IsNullOrEmpty(p.id)) p.id=Guid.NewGuid().ToString("N");
            if(copy && saved.Any(x=>x.name==p.name)) p.name+=" · 副本";
            Commit(new[]{p}.Concat(saved.Where(x=>x.id!=p.id)).ToList());
            plan.id=p.id;
            name.Text=p.name;
            dirty=false;
            status.Text="已保存到我的配装 · "+p.name;
        });
    }
    void Delete() {
        if(string.IsNullOrEmpty(plan.id)) { status.Text="请先选择已保存的方案。"; return; }
        if(MessageBox.Show(this,"删除已保存的「"+plan.name+"」？","配装工坊",MessageBoxButtons.YesNo)==DialogResult.Yes)
            Guard(delegate { Commit(saved.Where(x=>x.id!=plan.id).ToList()); plan.id=""; Changed(); });
    }
    void Import() {
        using(var dialog=new OpenFileDialog { Filter="配装备份|*.json" }) {
            if(dialog.ShowDialog(this)!=DialogResult.OK) return;
            Guard(delegate {
                var copies=db.Restore(dialog.FileName);
                foreach(var p in copies) p.id=Guid.NewGuid().ToString("N");
                Commit(copies.Concat(saved).ToList());
                source.SelectedIndex=1; hero.SelectedIndex=0; Browse();
                status.Text="已新增 "+copies.Count+" 套配装";
            });
        }
    }
    void Export() {
        using(var dialog=new SaveFileDialog { Filter="配装备份|*.json", FileName="D3Tools-配装.json" }) {
            if(dialog.ShowDialog(this)!=DialogResult.OK) return;
            Guard(delegate {
                if(string.Equals(dialog.FileName,path,StringComparison.OrdinalIgnoreCase)) throw new IOException("请选择配装库以外的文件。");
                var data=saved.ToList();
                if(dirty || data.Count==0) {
                    if(!db.Valid(plan)) throw new InvalidDataException("请检查配装名称和词条。");
                    data.Insert(0,plan);
                }
                Library.Save(dialog.FileName,data);
                status.Text="备份已导出";
            });
        }
    }
}
