using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Words = System.Collections.Generic.Dictionary<string,string>;

internal sealed partial class Workshop {
    void Render() {
        stage.Invalidate();
        editor.SuspendLayout();
        editor.AutoScrollPosition=Point.Empty;
        while(editor.Controls.Count>0) {
            var control=editor.Controls[0];
            hints.SetToolTip(control,null);
            control.Dispose();
        }
        for(int i=0;i<tabs.Length;i++) {
            ((ForgeButton)tabs[i]).Selected=i==page;
            tabs[i].Invalidate();
        }
        for(int i=0;i<slots.Length;i++) {
            var button=(ForgeButton)slots[i];
            button.Visible=i<Gear.Length && !(companion && i==12 && Actor!="templar");
            if(!button.Visible) continue;
            string id=Gear[i].id;
            button.Text=id==""?db.slots[i]+" · 空位":db.Item(id);
            button.Selected=i==selected && page==0;
            Equipment item;
            db.items.TryGetValue(id,out item);
            button.Sprite=item==null?-1:i==10?10:item.icon;
            button.Quality=item==null?"":item.Quality;
            button.ForeColor=item==null?Muted:Ivory;
            button.AccessibleName=(button.Selected?"已选 · ":"")+button.Quality+" "+button.Text;
            hints.SetToolTip(button,db.slots[i]+" · "+button.AccessibleName);
            button.Invalidate();
        }
        switch(page) {
            case 0: EquipmentPanel(); break;
            case 1: SkillsPanel(); break;
            case 2: CubePanel(); break;
            case 3: SeasonPanel(); break;
            case 4: Checklist(); break;
        }
        editor.ResumeLayout(true);
    }
    void SwitchActor() {
        int index=actor.SelectedIndex-1;
        var old=plan.follower;
        if(index>=0) {
            var next=db.presets[index];
            if(old==null || old.hero!=next.hero || old.mode!=next.mode) {
                if(old!=null && MessageBox.Show(this,"用所选预设替换当前随从的装备和技能？","切换随从",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
                    actor.SelectedIndex=companion?1+Array.FindIndex(db.presets,x=>x.hero==old.hero && x.mode==old.mode):0;
                    return;
                }
                plan.follower=Json.Copy(next);
                actor.Items[0]=db.names[plan.hero]+" · 随从："+db.names[next.hero];
                Changed();
            }
        }
        companion=index>=0;
        selected=page=0;
        Render();
    }
    void Pick(string label,int y,Words options,string current,Action<string> change,int x=16,int width=0,bool empty=true) {
        if(width==0) width=editor.ClientSize.Width-38;
        int offset=label.Length==0?0:92;
        if(offset>0) LabelAt(editor,label,x,y,offset);
        var menu=Put(editor,Dropdown(),x+offset,y,width-offset,28);
        var keys=options.Keys.ToList();
        if(empty) { keys.Insert(0,""); menu.Items.Add("未选择"); }
        menu.Items.AddRange(options.Values.ToArray());
        menu.SelectedIndex=keys.IndexOf(current);
        menu.DropDownWidth=Math.Max(360,menu.Width);
        if(x+width>=editor.ClientSize.Width-48) menu.Anchor|=AnchorStyles.Right;
        menu.SelectionChangeCommitted += delegate {
            if(menu.SelectedIndex<0) return;
            var key=keys[menu.SelectedIndex];
            if(key==current) return;
            change(key);
            Changed();
            BeginInvoke(new Action(Render));
        };
    }
    static Words Options(IEnumerable<string> list) { return list.Distinct().ToDictionary(k=>k,k=>k); }
    Words ItemOptions(Func<string,Equipment,bool> include) {
        return db.items.Where(x=>include(x.Key,x.Value)).OrderBy(x=>x.Value.name).ToDictionary(x=>x.Key,x=>x.Value.Quality+" · "+x.Value.name);
    }
    void Equip(int slot,string key) {
        var next=new Roll { id=key };
        if(key!="" && !companion) {
            var baseline=db.variants[plan.theme][plan.template].gear[slot];
            var allowed=db.items[key].options[Actor];
            next.must.AddRange(baseline.must.Where(allowed.Contains));
            next.alt.AddRange(baseline.alt.Where(allowed.Contains));
        }
        Gear[slot]=next;
        if(companion) return;
        if(slot==11 && plan.theme=="ether") plan.special.Clear();
        if(slot==11 && Gear[12].id!="" && !db.Fits(Actor,Gear,12,Gear[12].id,plan.theme)) Gear[12]=new Roll();
        if(plan.special.ContainsKey("slot") && plan.gear.Select((r,i)=>r.id=="" && i.ToString()==plan.special["slot"]).Any(x=>x)) plan.special.Clear();
    }
    void Section(string label,int x,int count) {
        Put(editor,new Label { Text=label+"   "+count, ForeColor=Emphasis, Font=heading },x,128,225,26);
    }
    void StatLine(int x,int y,int width,string text,string group,Action remove) {
        int offset=group==""?0:52;
        if(offset>0) Put(editor,new Label { Text=group, Font=small, BackColor=Tile,
            ForeColor=Ivory, TextAlign=ContentAlignment.MiddleCenter },x,y,offset,34);
        var label=Put(editor,new Label { Text=text, BackColor=Tile, AutoEllipsis=true, UseMnemonic=false,
            TextAlign=ContentAlignment.MiddleLeft, Padding=new Padding(6,0,0,0) },x+offset,y,width-offset-34,34);
        hints.SetToolTip(label,text);
        var clear=ActionButton(editor,"×",x+width-34,y,34,delegate { remove(); Changed(); Render(); });
        clear.ForeColor=Muted;
        clear.AccessibleName="移除"+text;
        hints.SetToolTip(clear,clear.AccessibleName);
    }
    void EquipmentPanel() {
        var r=Gear[selected];
        var available=ItemOptions((k,x)=>k==r.id || (db.Fits(Actor,Gear,selected,k,plan.theme) &&
            (companion || (!plan.cube.Contains(k) && Special("power")!=k)) &&
            (selected!=9 && selected!=10 || Gear[19-selected].id!=k)));
        Pick(db.slots[selected],16,available,r.id,k=>Equip(selected,k));
        if(r.id=="") return;
        var item=db.items[r.id];
        var picker=(ComboBox)editor.Controls[editor.Controls.Count-1];
        picker.Font=heading;
        picker.ForeColor=slots[selected].ForeColor;
        var effect=Put(editor,new Label { Text=string.IsNullOrEmpty(item.effect)?db.names[Actor]+"  ·  "+db.Season(plan):item.effect,
            BackColor=Tile, ForeColor=Emphasis, Padding=new Padding(10,0,10,0), TextAlign=ContentAlignment.MiddleLeft,
            AutoEllipsis=true, UseMnemonic=false },16,58,editor.ClientSize.Width-38,58);
        effect.Anchor|=AnchorStyles.Right;
        hints.SetToolTip(effect,effect.Text);
        int column=(editor.ClientSize.Width-54)/2;
        int right=32+column;
        Section("必选词条",16,r.must.Count);
        Section("备选与替换关系",right,r.alt.Count);
        int y=160, other=160;
        foreach(var key in r.must.OrderBy(k=>db.stats[k].secondary)) {
            var stat=db.stats[key];
            StatLine(16,y,column,stat.name,stat.secondary?"次要":"主要",delegate { r.must.Remove(key); });
            y+=39;
        }
        foreach(var key in r.alt) {
            StatLine(right,other,column,db.Alternate(plan,r,selected,key,companion),"",delegate { r.alt.Remove(key); });
            other+=39;
        }
        var options=item.options[Actor].Except(r.must).Except(r.alt).ToDictionary(k=>k,k=>(db.stats[k].secondary?"次要 · ":"主要 · ")+db.stats[k].name);
        Pick("添加必选",y+4,options,"",k=>{
            var old=r.must.FirstOrDefault(a=>db.stats[a].group==db.stats[k].group);
            if(old!=null) { r.must.Remove(old); r.alt.Add(old); }
            r.must.Add(k);
        },16,column);
        Pick("添加备选",other+4,options,"",k=>r.alt.Add(k),right,column);
    }
    void SkillsPanel() {
        if(companion) {
            var f=plan.follower;
            var data=db.followers[Actor];
            if(Gear[13].id==data.relics[1]) {
                LabelAt(editor,"专属物品已解锁全部技能",16,16,570);
                for(int i=0;i<8;i++) LabelAt(editor,data.skills[i],16,60+i*42,560);
            } else for(int i=0;i<4;i++) {
                int n=i;
                Pick("技能 "+(i+1),20+i*51,Enumerable.Range(i*2,2).ToDictionary(j=>j.ToString(),j=>data.skills[j]),f.skills[i].ToString(),k=>f.skills[n]=int.Parse(k),16,560,false);
            }
            return;
        }
        var h=db.heroes[Actor];
        for(int i=0;i<6;i++) {
            var pair=plan.active[i];
            var skills=h.skills.Where(x=>x.Key==pair[0] || !plan.active.Any(a=>a[0]==x.Key)).ToDictionary(x=>x.Key,x=>x.Value.name);
            Pick(Cards.Keys[i],16+i*47,skills,pair[0],k=>{pair[0]=k;pair[1]="";},16,325);
            if(pair[0]!="") Pick("",16+i*47,h.skills[pair[0]].runes,pair[1],k=>pair[1]=k,355,250);
        }
        for(int i=0;i<4;i++) {
            int n=i;
            var passive=h.passive.Where(x=>x.Key==plan.passive[n] || !plan.passive.Contains(x.Key)).ToDictionary(x=>x.Key,x=>x.Value);
            Pick("被动 "+(i+1),312+i*45,passive,plan.passive[i],k=>{plan.passive[n]=k; if(k==Special("passive")) plan.special.Remove("passive");});
        }
    }
    bool Power(string k,Equipment x) {
        return x.power && !x.eth && (x.heroes.Length==0 || x.heroes.Contains(plan.hero)) && !plan.gear.Any(g=>g.id==k) && !plan.cube.Contains(k);
    }
    void CubePanel() {
        LabelAt(editor,db.names[plan.hero]+" · 魔盒萃取",16,16,400);
        var labels=Cards.Categories(plan);
        for(int i=0;i<labels.Length;i++) {
            int n=i;
            var options=ItemOptions((k,x)=>k==plan.cube[n] || (Power(k,x) && Special("power")!=k && (n==3 || plan.theme=="free" || x.category==n)));
            Pick(labels[i],54+i*54,options,plan.cube[i],k=>plan.cube[n]=k);
        }
        for(int i=0;i<3;i++) {
            int n=i;
            Pick("传奇宝石 "+(i+1),300+i*54,Options(db.gems.Where(k=>k==plan.gems[n] || !plan.gems.Contains(k))),plan.gems[n],k=>plan.gems[n]=k);
        }
    }
    string Special(string k) { string value; return plan.special.TryGetValue(k,out value)?value:""; }
    void Field(string label,int y,string key,Words options) {
        Pick(label,y,options,Special(key),k=>{plan.special[key]=k; plan.special.Remove(key+"Bonus");});
    }
    void SeasonPanel() {
        LabelAt(editor,db.themes[plan.theme][1],16,10,590,65);
        var h=db.heroes[plan.hero];
        switch(plan.theme) {
            case "conflict": Field("连杀节点",84,"target",Options(db.streaks)); break;
            case "custom": Note("主题名称",84,plan.custom,k=>plan.custom=k); break;
            case "light":
                Field("圣化部位",84,"slot",Enumerable.Range(0,13).Where(i=>plan.gear[i].id!="").ToDictionary(i=>i.ToString(),i=>db.Item(plan.gear[i].id)));
                Field("职业威能",130,"power",Options(h.powers)); break;
            case "shard":
                Field("头盔碎片",84,"head",Options(db.primaryShards));
                Field("武器碎片",176,"weapon",Options(db.weaponShards));
                foreach(var key in new[]{"head","weapon"}) if(db.shardPowers.ContainsKey(Special(key)))
                    Field("三级特效",key=="head"?130:222,key+"Bonus",Options(db.shardPowers[Special(key)]));
                break;
            case "ether":
                LabelAt(editor,"在角色装备的主手栏选择无形武器。",16,84,585);
                Equipment main;
                if(db.items.TryGetValue(plan.gear[11].id,out main) && main.eth) {
                    Field("额外被动",130,"passive",h.passive.Where(x=>!plan.passive.Contains(x.Key)).ToDictionary(x=>x.Key,x=>x.Value));
                    Field("附加威能",176,"power",ItemOptions((k,x)=>x.category==0 && Power(k,x)));
                }
                break;
        }
        Note("主题笔记",284,plan.seasonNote,k=>plan.seasonNote=k);
        Note("方案说明",385,plan.notes,k=>plan.notes=k);
    }
    void Note(string label,int y,string value,Action<string> set) {
        LabelAt(editor,label,16,y,100);
        var box=Put(editor,new TextBox { BackColor=Tile, ForeColor=Ivory, Multiline=true, Text=value, ScrollBars=ScrollBars.Vertical },116,y,490,80);
        box.TextChanged+=delegate { set(box.Text); Changed(); };
    }
    void Checklist() {
        var grid=Put(editor,new ListView { ShowItemToolTips=true, BackColor=Slate, ForeColor=Ivory, BorderStyle=BorderStyle.None, View=View.Details,FullRowSelect=true,GridLines=false,HeaderStyle=ColumnHeaderStyle.Nonclickable },8,8,editor.ClientSize.Width-16,editor.ClientSize.Height-16);
        grid.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right|AnchorStyles.Bottom;
        grid.Columns.Add("装备",155); grid.Columns.Add("必选词条",290); grid.Columns.Add("备选",Math.Max(120,grid.Width-450));
        for(int i=0;i<Gear.Length;i++) {
            if(companion && i==12 && Actor!="templar") continue;
            var r=Gear[i];
            var row=new ListViewItem(new[]{r.id==""?db.slots[i]+" · 空位":db.items[r.id].Quality+" · "+db.Item(r.id),string.Join(" · ",r.must.Select(k=>db.stats[k].name)),string.Join(" · ",r.alt.Select(k=>db.Alternate(plan,r,i,k,companion)))});
            row.ToolTipText=string.Join("\n",row.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(cell=>cell.Text));
            row.ForeColor=slots[i].ForeColor;
            row.BackColor=i%2==0?Tile:Slate;
            row.Tag=i;
            grid.Items.Add(row);
        }
        grid.ItemActivate+=delegate { if(grid.SelectedItems.Count>0) { selected=(int)grid.SelectedItems[0].Tag; page=0; Render(); } };
    }
    void ChangeSeason(string key) {
        var old=db.variants[plan.theme][plan.template];
        var next=Json.Copy(db.variants[key][plan.template]);
        for(int i=0;i<13;i++) {
            if(Json.Encode(plan.gear[i]).SequenceEqual(Json.Encode(old.gear[i])) ||
                (plan.gear[i].id!="" && db.items[plan.gear[i].id].eth)) plan.gear[i]=next.gear[i];
        }
        if(!db.Fits(plan.hero,plan.gear,12,plan.gear[12].id,key)) plan.gear[12]=new Roll();
        if(plan.passive.SequenceEqual(old.passive)) plan.passive=next.passive;
        if(plan.gems.SequenceEqual(old.gems)) plan.gems=next.gems;
        if(plan.active.SelectMany(a=>a).SequenceEqual(old.active.SelectMany(a=>a))) plan.active=next.active;
        var previous=plan.cube;
        plan.theme=key;
        plan.special=next.special;
        plan.cube=Enumerable.Repeat("",next.cube.Length).ToArray();
        foreach(var id in (previous.SequenceEqual(old.cube)?next.cube:previous.Concat(next.cube))) {
            if(id=="" || plan.cube.Contains(id) || plan.gear.Any(r=>r.id==id)) continue;
            int n=key=="free"?Array.IndexOf(plan.cube,""):db.items[id].category;
            if(n>=0 && plan.cube[n]=="") plan.cube[n]=id;
            else if(key=="shadow" && plan.cube[3]=="") plan.cube[3]=id;
        }
        if(key=="ether" && plan.cube.Contains(Special("power"))) plan.special.Remove("power");
        Changed(); Browse(); Render();
    }
}
