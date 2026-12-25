using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed partial class Workshop {
    static readonly Color Night=Theme.Hex("101010"), Slate=Theme.Hex("1C1C1C"), Tile=Theme.Hex("292929");
    static readonly Color Emphasis=Color.White, Ivory=Color.WhiteSmoke, Muted=Theme.Hex("CCCCCC");
    readonly Panel stage=new PortraitPanel();
    readonly Bitmap portraits=GearOverlay.LoadArt("Heroes.png"), hunter=GearOverlay.LoadArt("Hunter.png"), icons=GearOverlay.LoadArt("GearIcons.png");
    readonly ToolTip hints=new ToolTip { InitialDelay=350, ReshowDelay=100 };
    readonly Font heading=new Font("Microsoft YaHei UI",14,FontStyle.Bold,GraphicsUnit.Pixel);
    readonly Font small=new Font("Microsoft YaHei UI",12,GraphicsUnit.Pixel);
    readonly Button[] tools=new Button[4];
    readonly Button[] actions=new Button[3];
    readonly Label brand=new Label { Text="配 装 工 坊", ForeColor=Emphasis, TextAlign=ContentAlignment.MiddleLeft };
    class PortraitPanel : Panel {
        internal PortraitPanel() { DoubleBuffered=true; ResizeRedraw=true; }
    }
    protected override void Dispose(bool disposing) {
        if(disposing && !IsDisposed) {
            hints.Dispose(); portraits.Dispose(); hunter.Dispose(); icons.Dispose();
            heading.Dispose(); small.Dispose(); brand.Font.Dispose();
        }
        base.Dispose(disposing);
    }
    void DrawPortrait(Graphics g, string key, Rectangle dest, bool thumbnail) {
        int index=db.portraits[key];
        var image=index<0?hunter:portraits;
        int width=index<0?image.Width:image.Width/3;
        int height=index<0?image.Height:image.Height/2;
        int left=index<0?0:index%3*width, top=index<0?0:index/3*height;
        if(thumbnail) {
            left+=width/4;
            width/=2;
            height=width;
        } else {
            int crop=Math.Min(width,height*dest.Width/dest.Height);
            left+=(width-crop)/2;
            width=crop;
            dest.Width=Math.Min(dest.Width,dest.Height*width/height);
            dest.X=(stage.Width-dest.Width)/2;
        }
        g.DrawImage(image,dest,new Rectangle(left,top,width,height),GraphicsUnit.Pixel);
    }
    void PaintStage(object sender,PaintEventArgs e) {
        if(plan==null) return;
        var bounds=stage.ClientRectangle;
        if(bounds.Width<1 || bounds.Height<1) return;
        var g=e.Graphics;
        DrawPortrait(g,Actor,bounds,false);
        using(var shade=new LinearGradientBrush(bounds,Color.Transparent,Night,90f)) {
            shade.InterpolationColors=new ColorBlend {
                Colors=new[]{Color.FromArgb(20,Night),Color.FromArgb(14,Night),Night},
                Positions=new[]{0f,.72f,1f}
            };
            g.FillRectangle(shade,bounds);
        }
        Theme.Draw(g,db.names[Actor],heading,Emphasis,new Rectangle(0,stage.Height-43,stage.Width,30),true);
    }
    void PaintPlan(object sender,DrawItemEventArgs e) {
        if(e.Index<0 || e.Index>=plans.Items.Count) return;
        var row=plans.Items[e.Index] as Entry;
        bool active=(e.State & DrawItemState.Selected)!=0;
        if(row!=null && plans.SelectedIndex<0 && plan!=null) {
            active=string.IsNullOrEmpty(plan.id) ? row.plan.hero==plan.hero && row.plan.name==plan.name : row.plan.id==plan.id;
        }
        var box=e.Bounds;
        var g=e.Graphics;
        using(var fill=new SolidBrush(active?Theme.Hex("454545"):Slate)) g.FillRectangle(fill,box);
        if(row==null) {
            Theme.Draw(g,plans.Items[e.Index].ToString(),Font,Ivory,box);
            return;
        }
        var p=row.plan;
        DrawPortrait(g,p.hero,new Rectangle(8,box.Top+8,38,38),true);
        if(active) using(var accent=new SolidBrush(Emphasis)) g.FillRectangle(accent,0,box.Top,3,box.Height);
        Theme.Draw(g,p.name,heading,active?Emphasis:Ivory,new Rectangle(54,box.Top+5,box.Width-58,23));
        Theme.Draw(g,db.names[p.hero]+"  ·  "+db.Season(p),small,Muted,new Rectangle(54,box.Top+27,box.Width-58,21));
    }
    sealed class ForgeButton : Button {
        internal bool Selected, Primary, Tab;
        internal Bitmap Sheet;
        internal int Sprite=-1;
        internal string Quality="";
        bool hover;
        internal ForgeButton() {
            FlatStyle=FlatStyle.Flat;
            FlatAppearance.BorderSize=0;
            DoubleBuffered=true;
            ResizeRedraw=true;
            Cursor=Cursors.Hand;
            UseMnemonic=false;
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover=true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover=false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            bool hot=hover || (Focused && ShowFocusCues);
            Color fill=Primary?(hot?Ivory:Emphasis):Selected?Theme.Hex("484848"):hot?Theme.Hex("383838"):BackColor;
            Color ink=Primary?Night:Selected && Sheet==null?Emphasis:ForeColor;
            g.Clear(fill);
            var label=ClientRectangle;
            if(Sheet!=null) {
                if(Sprite>=0) {
                    int side=Math.Min(Width-54,Math.Min(48,Height-25));
                    g.DrawImage(Sheet,new Rectangle(9,(Height-20-side)/2,side,side),
                        new Rectangle(Sprite%5*60,Sprite/5*60,60,60),GraphicsUnit.Pixel);
                }
                Theme.Draw(g,Selected?"▶ "+Quality:Quality,Font,Ivory,new Rectangle(Width-48,3,45,Height-25),true);
                using(var pen=new Pen(Selected?Emphasis:hot?Ivory:Theme.Hex("787878"),Selected?3:1))
                    g.DrawRectangle(pen,1,1,Width-3,Height-3);
                label=new Rectangle(4,Height-24,Width-8,21);
            }
            if(Tab && Selected) using(var accent=new SolidBrush(Emphasis)) g.FillRectangle(accent,0,Height-3,Width,3);
            Theme.Draw(g,Tab && Selected?"▶ "+Text:Text,Font,ink,label,true);
        }
    }
    static ComboBox Dropdown() {
        var menu=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, DropDownWidth=320,
            MaxDropDownItems=16, FlatStyle=FlatStyle.Flat, DrawMode=DrawMode.OwnerDrawFixed,
            ItemHeight=26, BackColor=Tile, ForeColor=Ivory };
        menu.DrawItem+=delegate(object sender,DrawItemEventArgs e) {
            bool active=(e.State & DrawItemState.Selected)!=0 && (e.State & DrawItemState.ComboBoxEdit)==0;
            using(var brush=new SolidBrush(active?Emphasis:menu.BackColor)) e.Graphics.FillRectangle(brush,e.Bounds);
            if(e.Index>=0 && e.Index<menu.Items.Count)
                Theme.Draw(e.Graphics,menu.Items[e.Index].ToString(),menu.Font,active?Night:menu.ForeColor,Rectangle.Inflate(e.Bounds,-5,0));
        };
        return menu;
    }
    void Arrange() {
        int w=ClientSize.Width, h=ClientSize.Height;
        int left=Math.Min(270,196+(w-1200)/6);
        int stageWidth=Math.Min(550,337+(w-1200)/3);
        int right=left+stageWidth+44;
        brand.SetBounds(16,10,left,42);
        source.SetBounds(16,72,left,32);
        hero.SetBounds(16,112,left,32);
        plans.SetBounds(16,154,left,h-282);
        for(int i=0;i<4;i++) tools[i].SetBounds(16+i%2*(left/2+3),h-118+i/2*40,left/2-3,34);
        name.SetBounds(left+34,18,w-left-540,32);
        season.SetBounds(w-492,15,146,32);
        actions[0].SetBounds(w-332,13,86,36);
        actions[1].SetBounds(w-238,13,94,36);
        actions[2].SetBounds(w-136,13,120,36);
        actor.SetBounds(left+30,72,stageWidth,32);
        stage.SetBounds(left+30,114,stageWidth,h-154);
        int rail=Math.Min(122,(stageWidth-130)/2);
        int[] order={0,1,2,3,9,11,13,8,4,5,6,10,12,7};
        for(int n=0;n<order.Length;n++) {
            int row=n%7;
            int y=row*stage.Height/7;
            slots[order[n]].SetBounds(n<7?0:stageWidth-rail,y+2,rail,(row+1)*stage.Height/7-y-4);
        }
        int area=w-right-16;
        for(int i=0;i<tabs.Length;i++) tabs[i].SetBounds(right+i*area/5,70,area/5-2,35);
        editor.SetBounds(right,114,area,h-154);
        status.SetBounds(16,h-34,w-32,26);
    }
}
