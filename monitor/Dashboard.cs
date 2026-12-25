using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Watch {
    static readonly Color Paper=Theme.Paper, Ink=Theme.Ink, Grey=Theme.Grey, Red=Theme.Hex("BE354D"), Orange=Theme.Hex("A95102");
    readonly Panel options=new Panel(), dashboard=new Panel();
    readonly ListBox events=new ListBox();
    readonly SummaryTile[] cards=new SummaryTile[3];
    readonly Command[] filters=new Command[7];
    readonly string[] categories={"故障","游戏退出","战网断线","重复登录","魔兽断线","线索","标记"};
    readonly Color[] colors={Red,Orange,Theme.Accent};
    Label nowGame,nowBattle,detailText,empty,today,wowStatus,detailHeading;
    Panel preferences,side,heading,info,panelEvents;
    readonly Panel settingsContent=new Panel();
    readonly System.Collections.Generic.List<Command> navigation=new System.Collections.Generic.List<Command>();
    Label restartLabel,minuteLabel,eventTitle,brand,battleTitle,gameTitle,dialogTitle;
    Command mark,logButton,browsePath;
    Label pathLabel;
    CheckBox alerts;
    Command config,overview;
    int category;
    readonly ToolTip tip=new ToolTip {AutoPopDelay=16000};
    readonly Font numberFont=new Font("Segoe UI",10.25f);
    readonly Font strongFont=new Font("Microsoft YaHei UI",9.5f,FontStyle.Bold);
    Label Put(Control parent,string text,int x,int y,int width,int height,float size,Color color,bool bold=false) {
        var label=new Label {Text=text,Left=x,Top=y,Width=width,Height=height,TextAlign=ContentAlignment.MiddleLeft,
            Font=new Font(Font.FontFamily,size,bold?FontStyle.Bold:FontStyle.Regular),ForeColor=color,AutoEllipsis=true};
        parent.Controls.Add(label);
        return label;
    }
    Command Btn(Control parent,string text,int x,int y,int width,EventHandler click,string symbol="") {
        var button=new Command {Text=text,Left=x,Top=y,Width=width,Height=40,Symbol=symbol,
            BackColor=parent.BackColor,ForeColor=Ink,Font=new Font(Font.FontFamily,10)};
        button.Click+=click;
        parent.Controls.Add(button);
        return button;
    }
    Command Nav(Control side,string text,string symbol,int y,EventHandler click) {
        var b=Btn(side,text,14,y,172,click,symbol);
        b.Navigation=true;
        navigation.Add(b);
        tip.SetToolTip(b,text);
        return b;
    }
    void Page(bool settings) {
        dashboard.Visible=!settings;options.Visible=settings;
        overview.Selected=!settings;config.Selected=settings;
        overview.Invalidate();config.Invalidate();
    }
    Label Service(Control side,string name,int y) {
        Put(side,name,24,y,164,24,9,Theme.Hex("AEBBD6"));
        return Put(side,"检测中",24,y+22,166,31,10,Color.White,true);
    }
    void BuildDashboard() {
        side=new Panel {BackColor=Theme.Side};
        side.SetBounds(0,0,200,686);
        Controls.Add(side);
        side.Paint+=delegate(object sender,PaintEventArgs e) {
            Theme.Pulse(e.Graphics,brand.Visible?Px(22):Px(15),Px(25),Px(35));
        };
        brand=Put(side,"D3Tools",64,20,133,44,16,Color.White,true);
        brand.Font=new Font("Segoe UI",17,FontStyle.Bold);
        overview=Nav(side,"监控概览","",94,delegate {Page(false);});
        overview.Selected=true;
        config=Nav(side,"监控设置","",139,delegate {Page(true);});
        Nav(side,"事件报告","",184,ShowReports);
        Nav(side,"导出诊断","",229,Export);
        Nav(side,"配装工坊","",274,OpenArmory);
        Nav(side,"按键助手","\uE765",319,KeyHelper.OverlayLink.Open);
        nowBattle=Service(side,"战网账号",369);
        nowGame=Service(side,"暗黑 III",428);
        wowStatus=Service(side,"魔兽世界",487);
        Nav(side,"收至托盘","",565,delegate {Hide();});
        Nav(side,"退出程序","",610,delegate {ExitWatch();});
        foreach(var panel in new[]{dashboard,options}) {
            panel.SetBounds(200,0,838,686);
            Controls.Add(panel);
        }
        options.Visible=false;
        Put(dashboard,"今日概览",26,17,155,45,18,Ink,true);
        status=Put(dashboard,"检测中",182,22,163,37,10,Theme.Green,true);
        clock=Put(dashboard,"",28,61,244,24,9,Grey);
        today=Put(dashboard,"",517,22,161,39,10,Grey);
        mark=Btn(dashboard,"标记掉线",678,23,132,delegate {
            Record("手动标记：刚才卡顿或掉线");Incident("手动标记");Choose(6);events.SelectedIndex=0;
        },"");
        mark.Primary=true;
        for(int i=0;i<3;i++) {
            int index=i;
            var tile=new SummaryTile {Text=categories[i+1],Tint=colors[i],Symbol=new[]{"","",""}[i]};
            tile.SetBounds(28+265*i,97,252,129);
            dashboard.Controls.Add(tile);
            tile.Click+=delegate {Choose(index+1);};
            tile.BackColor=Paper;
            cards[i]=tile;
        }
        panelEvents=new Surface();
        panelEvents.SetBounds(28,246,782,414);
        dashboard.Controls.Add(panelEvents);
        eventTitle=Put(panelEvents,"事件记录",18,12,128,40,13,Ink,true);
        for(int i=0;i<filters.Length;i++) {
            int index=i;
            filters[i]=Btn(panelEvents,i==0?"全部故障":categories[i],150+i*88,15,85,delegate {Choose(index);});
            filters[i].Height=34;
            filters[i].Font=new Font(Font.FontFamily,9.5f);
        }
        heading=new Panel {BackColor=Theme.Hex("F5F7FB")};
        heading.SetBounds(0,63,782,36);
        panelEvents.Controls.Add(heading);
        string[] cols={"发生时间","事件类型","判断依据","恢复时间","间隔"};
        for(int i=0;i<cols.Length;i++) Put(heading,cols[i],cells[i]-2,0,99,36,9,Grey,true);
        events.SetBounds(0,99,782,259);
        events.DrawMode=DrawMode.OwnerDrawFixed;events.ItemHeight=43;
        events.BorderStyle=BorderStyle.None;events.IntegralHeight=false;
        events.DrawItem+=PaintEventRow;
        events.KeyDown+=delegate(object sender,KeyEventArgs args) {
            if(args.KeyCode==Keys.Enter && detailText.Text.Length>0) {
                args.SuppressKeyPress=true;
                MessageBox.Show(this,detailText.Text,"事件详情");
            }
        };
        events.AccessibleName="今日事件，按发生时间倒序";
        events.SelectedIndexChanged+=delegate {ShowEvidence();};
        panelEvents.Controls.Add(events);
        empty=Put(panelEvents,"",20,192,730,55,11,Grey);
        empty.TextAlign=ContentAlignment.MiddleCenter;empty.BringToFront();
        detailHeading=Put(panelEvents,"事件详情",20,360,84,47,9,Theme.Accent,true);
        detailText=Put(panelEvents,"",107,359,657,48,9,Grey);
        detailText.Cursor=Cursors.Hand;
        detailText.Click+=delegate {if(detailText.Text.Length>0) MessageBox.Show(this,detailText.Text,"事件详情");};
        BuildOptions();
    }
    void BuildOptions() {
        options.AutoScroll=true;
        options.Controls.Add(settingsContent);
        Put(settingsContent,"监控设置",26,17,250,45,18,Ink,true);
        Put(settingsContent,"更改后自动保存",28,61,320,24,9,Grey);
        pause=Btn(settingsContent,"暂停自动操作",646,23,164,delegate {
            paused=!paused;missing=null;
            pause.Text=paused?"继续自动操作":"暂停自动操作";
            Record(paused?"已暂停自动操作":"已恢复监控");Poll();
        });
        pause.Primary=true;
        preferences=new Surface();
        preferences.SetBounds(28,97,782,312);
        settingsContent.Controls.Add(preferences);
        Put(preferences,"战网程序",23,9,95,40,10,Ink,true);
        pathLabel=Put(preferences,"",120,9,522,40,10,Ink);
        browsePath=Btn(preferences,"浏览…",654,9,102,ChooseBattlePath);
        ShowBattlePath();
        alerts=Option("掉线或游戏退出时显示桌面通知",253,(int)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\"+Settings,"Alerts",1)==1);
        alerts.CheckedChanged+=Save;
        info=new Surface();
        info.SetBounds(28,429,782,231);
        settingsContent.Controls.Add(info);
        Put(info,"实时诊断",20,8,210,44,13,Ink,true);
        logButton=Btn(info,"原始日志",638,10,126,delegate {
            try {Process.Start("notepad.exe","\""+Log+"\"");} catch(Exception e) {MessageBox.Show(e.Message);}
        },"");
        battleTitle=Put(info,"战网账号",20,63,120,25,9,Grey);
        gameTitle=Put(info,"暗黑 III",230,63,160,25,9,Grey);
        dialogTitle=Put(info,"重连弹窗",583,63,175,25,9,Grey);
        battle=Put(info,"",20,89,206,35,10,Ink,true);
        game=Put(info,"",230,89,349,35,10,Ink,true);
        dialog=Put(info,"",583,89,184,35,10,Ink,true);
        telemetry=Put(info,"等待游戏采样",20,137,747,36,10,Ink);
        diagnosis=Put(info,"等待新事件",20,175,750,35,10,Grey);
    }
    int Px(int value) {return (int)Math.Round(value*overview.Height/40.0);}

    void ResizeDashboard() {
        if(WindowState==FormWindowState.Minimized || ClientSize.Width<1) return;
        int height=ClientSize.Height;
        bool compact=ClientSize.Width<Px(975);
        int rail=Px(compact?65:200);
        side.Size=new Size(rail,height);
        brand.Visible=!compact;
        foreach(Label label in side.Controls.OfType<Label>().Where(l=>l!=brand))
            label.Visible=!compact && height>=Px(662);
        for(int i=0;i<navigation.Count;i++) {
            int inset=Px(compact?10:14);
            int y=i<navigation.Count-2 ? Px(94+45*i) : height-Px(i==navigation.Count-2 ? 108 : 63);
            navigation[i].SetBounds(inset,y,rail-2*inset,overview.Height);
        }
        side.Invalidate();
        dashboard.SetBounds(rail,0,ClientSize.Width-rail,height);
        options.Bounds=dashboard.Bounds;
        int margin=Px(compact?14:28);
        int width=dashboard.Width-2*margin;
        mark.Left=dashboard.Width-margin-mark.Width;
        today.Left=mark.Left-today.Width;
        today.Visible=today.Left>=status.Right;
        int gap=Px(12);
        bool shortWindow=height<Px(565);
        for(int i=0;i<cards.Length;i++) {
            int left=(width+gap)*i/3;
            int right=(width+gap)*(i+1)/3-gap;
            cards[i].SetBounds(margin+left,Px(97),right-left,Px(shortWindow?106:129));
        }
        int top=cards[0].Bottom+Px(shortWindow?10:20);
        panelEvents.SetBounds(margin,top,width,height-top-Px(shortWindow?7:24));
        ResizeEvents(width);
        ResizeSettings();
    }

    void ResizeEvents(int width) {
        eventTitle.Visible=width>=Px(745);
        int start=width>=Px(745)?Px(150):Px(8);
        int stride=Math.Min(Px(88),(width-start-Px(8))/filters.Length);
        for(int i=0;i<filters.Length;i++) {
            filters[i].Left=start+i*stride;
            filters[i].Width=stride-Px(2);
        }
        heading.Width=width;
        bool narrow=width<Px(660);
        cells[0]=Px(18);
        cells[1]=Px(119);
        cells[3]=width-Px(219);
        cells[2]=narrow?cells[3]:Px(272);
        cells[4]=width-Px(103);
        cells[5]=width-Px(15);
        for(int i=0;i<5;i++) {
            Control column=heading.Controls[i];
            column.Visible=cells[i+1]>cells[i];
            column.SetBounds(cells[i]-Px(2),0,cells[i+1]-cells[i],heading.Height);
        }
        detailText.Top=panelEvents.Height-Px(55);
        detailHeading.Top=detailText.Top;
        detailText.Width=width-detailText.Left-Px(18);
        if(events.ItemHeight!=Px(43)) events.ItemHeight=Px(43);
        events.SetBounds(0,heading.Bottom,width,Math.Max(1,detailText.Top-heading.Bottom));
        empty.Bounds=events.Bounds;
        events.Invalidate();
    }

    void ResizeSettings() {
        int scroll=options.Height<Px(686)?SystemInformation.VerticalScrollBarWidth:0;
        int width=Math.Min(Px(1100),options.Width-scroll);
        settingsContent.Size=new Size(width,Px(686));
        settingsContent.Left=(options.Width-scroll-width)/2;
        preferences.Width=info.Width=width-Px(56);
        pause.Left=preferences.Right-pause.Width;
        foreach(Toggle toggle in preferences.Controls.OfType<Toggle>()) toggle.Width=preferences.Width-Px(49);
        browsePath.Left=preferences.Width-browsePath.Width-Px(26);
        pathLabel.Width=browsePath.Left-pathLabel.Left-Px(12);
        restart.Left=preferences.Width-Px(83);
        restart.Width=Px(57);
        minutes.Left=preferences.Width-Px(220);
        restartLabel.Width=minutes.Left-restartLabel.Left-Px(4);
        minuteLabel.Left=minutes.Right+Px(5);
        logButton.Left=info.Width-Px(144);
        game.Left=gameTitle.Left=info.Width*29/100;
        dialog.Left=dialogTitle.Left=info.Width*72/100;
        battle.Width=battleTitle.Width=game.Left-battle.Left;
        game.Width=gameTitle.Width=dialog.Left-game.Left;
        dialog.Width=dialogTitle.Width=info.Width-dialog.Left-Px(10);
        telemetry.Width=diagnosis.Width=info.Width-Px(40);
    }
    void Choose(int index) {
        category=index;dirty=true;RefreshFaults();
        if(events.Items.Count>0) {events.SelectedIndex=0;events.TopIndex=0;}
    }
    void RefreshFaults() {
        if(!dirty) return;
        dirty=false;
        today.Text=day.ToString("yyyy 年 M 月 d 日");
        for(int i=0;i<3;i++) {
            var group=faults.Where(f=>f.Kind==categories[i+1]).OrderByDescending(f=>f.Time).ToArray();
            cards[i].UpdateValues(group.Select(f=>f.Time).ToArray());
            var hours=group.GroupBy(f=>f.Time.Hour).OrderBy(h=>h.Key).Select(h=>h.Key.ToString("00")+" 时    "+h.Count()+" 次");
            tip.SetToolTip(cards[i],group.Length==0?"今天暂无记录":string.Join(Environment.NewLine,hours));
        }
        for(int i=0;i<filters.Length;i++) {
            filters[i].Selected=i==category;
            filters[i].Invalidate();
        }
        var old=events.SelectedItem;
        bool follow=events.SelectedIndex<=0 && events.TopIndex<=0;
        int top=events.TopIndex;
        events.BeginUpdate();
        events.Items.Clear();
        foreach(var item in faults.Where(f=>category==0?f.Kind!="线索" && f.Kind!="标记":f.Kind==categories[category]).OrderByDescending(f=>f.Time)) events.Items.Add(item);
        empty.Visible=events.Items.Count==0;
        empty.Text=category==0?"今天暂无断线或退出记录":"今天暂无此类事件";
        if(events.Items.Count>0) {
            events.SelectedIndex=follow || old==null?0:Math.Max(0,events.Items.IndexOf(old));
            if(!follow && top>=0) events.TopIndex=Math.Min(top,events.Items.Count-1);
        }
        events.EndUpdate();ShowEvidence();
    }
    void ShowEvidence() {
        var item=events.SelectedItem as Fault;
        detailHeading.Visible=item!=null;
        detailText.Text=item==null?"":item.Source.Replace(Environment.NewLine,"  ·  ")+(item.End.HasValue?"    /    "+item.Recovery:"");
        tip.SetToolTip(detailText,detailText.Text);
    }
    readonly int[] cells={22,146,344,548,679,762};
    void PaintEventRow(object sender,DrawItemEventArgs e) {
        if(e.Index<0 || e.Index>=events.Items.Count) return;
        var item=(Fault)events.Items[e.Index];
        bool selected=(e.State&DrawItemState.Selected)!=0;
        var r=e.Bounds;
        float z=events.ItemHeight/43f;
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var brush=new SolidBrush(selected?Theme.Hex("F0EFFF"):Color.White)) g.FillRectangle(brush,r);
        if(selected) using(var brush=new SolidBrush(Theme.Accent)) g.FillRectangle(brush,0,r.Y,4*z,r.Height);
        using(var pen=new Pen(Theme.Hex("E9EDF4"))) g.DrawLine(pen,18*z,r.Bottom-1,r.Width,r.Bottom-1);
        int k=Array.IndexOf(categories,item.Kind);
        Color accent=k>0 && k<=3?colors[k-1]:Orange;
        string[] values={item.Time.ToString("HH:mm:ss"),item.Title,item.Evidence,item.End.HasValue?item.End.Value.ToString("HH:mm:ss"):k>4?"—":"未确认",item.Duration};
        for(int i=0;i<values.Length;i++) {
            if(cells[i+1]<=cells[i]) continue;
            var cell=new Rectangle(cells[i],r.Y,cells[i+1]-cells[i]-Px(5),r.Height);
            if(i==1) {
                var badge=new RectangleF(cell.Left,r.Y+8*z,123*z,27*z);
                Theme.Fill(g,badge,7*z,Color.FromArgb(21,accent));
                Theme.Draw(g,values[i],strongFont,accent,Rectangle.Round(badge),true);
            } else {
                Color color=i==3 && item.End.HasValue?Theme.Green:i==2?Grey:Ink;
                Theme.Draw(g,values[i],i==0 || (i==3 && item.End.HasValue)?numberFont:Font,color,cell);
            }
        }
        if((e.State&DrawItemState.Focus)!=0) e.DrawFocusRectangle();
    }
}

internal class SummaryTile : Command {
    public Color Tint;
    int count;
    string last;
    readonly int[] hours=new int[24];
    public void UpdateValues(DateTime[] times) {
        count=times.Length;
        last=count==0?"今天暂无记录":"最近  "+times[0].ToString("HH:mm:ss");
        AccessibleName=Text+" "+count+" 次  "+last;
        Array.Clear(hours,0,24);
        foreach(var t in times) hours[t.Hour]++;
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.Clear(Theme.Paper);
        float z=Height/129f;
        Theme.Fill(g,ClientRectangle,14*z,Hover?Theme.Hex("ECEBFF"):Color.White);
        Theme.Fill(g,new RectangleF(17*z,14*z,32*z,32*z),9*z,Color.FromArgb(21,Tint));
        Theme.IconText(g,Symbol,Rectangle.Round(new RectangleF(17*z,14*z,32*z,32*z)),Tint,18*z);
        using(var label=new Font(Font.FontFamily,14*z,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var big=new Font("Segoe UI",35*z,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var small=new Font(Font.FontFamily,13*z,GraphicsUnit.Pixel)) {
            Theme.Draw(g,Text,label,Theme.Ink,Rectangle.Round(new RectangleF(59*z,12*z,180*z,36*z)));
            Theme.Draw(g,count.ToString(),big,Theme.Ink,Rectangle.Round(new RectangleF(17*z,45*z,96*z,49*z)));
            Theme.Draw(g,last??"",small,Theme.Grey,Rectangle.Round(new RectangleF(18*z,91*z,170*z,28*z)));
        }
        if(Width<248*z) return;
        float step=(Width-148*z)/24f;
        using(var axis=new Font("Segoe UI",11*z,GraphicsUnit.Pixel)) {
            Theme.Draw(g,"0h",axis,Theme.Grey,Rectangle.Round(new RectangleF(130*z,92*z,30*z,22*z)));
            Theme.Draw(g,"12h",axis,Theme.Grey,Rectangle.Round(new RectangleF(130*z+10*step,92*z,30*z,22*z)));
            Theme.Draw(g,"24h",axis,Theme.Grey,Rectangle.Round(new RectangleF(Width-34*z,92*z,28*z,22*z)));
        }
        int peak=Math.Max(1,hours.Max());
        for(int i=0;i<24;i++) {
            float height=(hours[i]==0?3:6+36*hours[i]/peak)*z;
            Theme.Fill(g,new RectangleF(130*z+i*step,88*z-height,step*.72f,height),1.6f*z,hours[i]==0?Theme.Line:Tint);
        }
        if(Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-6,-6));
    }
}
