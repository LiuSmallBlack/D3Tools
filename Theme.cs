using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal static class Theme {
    public static Color Hex(string code) { return ColorTranslator.FromHtml("#"+code); }
    public static readonly Color Ink=Hex("18223A"), Grey=Hex("586780"), Paper=Hex("F3F5FA"),
        Side=Hex("151D34"), Accent=Hex("5546CC"), Green=Hex("08735C"), Line=Hex("DFE4EF");
    public static GraphicsPath Round(RectangleF r,float radius) {
        var p=new GraphicsPath();
        float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));
        p.AddArc(r.Left,r.Top,d,d,180,90);
        p.AddArc(r.Right-d,r.Top,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
        p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
        p.CloseFigure();
        return p;
    }
    public static void Fill(Graphics g,RectangleF r,float radius,Color color) {
        using(var path=Round(r,radius)) using(var brush=new SolidBrush(color)) g.FillPath(brush,path);
    }
    public static void Draw(Graphics g,string text,Font font,Color color,Rectangle rect,bool center=false) {
        var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding;
        TextRenderer.DrawText(g,text,font,rect,color,center?flags|TextFormatFlags.HorizontalCenter:flags);
    }
    public static void IconText(Graphics g,string symbol,Rectangle box,Color color,float size) {
        using(var icons=new Font("Segoe MDL2 Assets",size,FontStyle.Regular,GraphicsUnit.Pixel)) Draw(g,symbol,icons,color,box,true);
    }
    public static void Pulse(Graphics g,float x,float y,float size) {
        g.SmoothingMode=SmoothingMode.AntiAlias;
        Fill(g,new RectangleF(x,y,size,size),size*.28f,Hex("7164F4"));
        using(var pen=new Pen(Color.White,size*.071f)) {
            pen.StartCap=pen.EndCap=LineCap.Round;
            pen.LineJoin=LineJoin.Round;
            g.DrawLines(pen,new[]{new PointF(x+.14f*size,y+.52f*size),new PointF(x+.31f*size,y+.52f*size),
                new PointF(x+.43f*size,y+.26f*size),new PointF(x+.57f*size,y+.75f*size),
                new PointF(x+.69f*size,y+.47f*size),new PointF(x+.86f*size,y+.47f*size)});
        }
    }
}

internal class Surface : Panel {
    public Surface() { DoubleBuffered=true;BackColor=Color.White; }
    protected override void OnSizeChanged(EventArgs e) {
        base.OnSizeChanged(e);
        if(Width<2 || Height<2) return;
        var old=Region;
        using(var path=Theme.Round(ClientRectangle,14*DeviceScale)) Region=new Region(path);
        if(old!=null) old.Dispose();
    }
    float DeviceScale {get {return Font.Height/19f;}}
}

internal class Command : Button {
    public string Symbol="";
    public bool Selected {get;set;}
    public bool Navigation {get;set;}
    public bool Primary {get;set;}
    protected bool Hover;
    public Command() {
        ResizeRedraw=true;
        FlatStyle=FlatStyle.Flat;
        FlatAppearance.BorderSize=0;
        Cursor=Cursors.Hand;
        DoubleBuffered=true;
    }
    protected override void OnMouseEnter(EventArgs e) {base.OnMouseEnter(e);Hover=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e) {base.OnMouseLeave(e);Hover=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g=e.Graphics;
        g.Clear(Parent.BackColor);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        float z=Height/40f;
        Color fill=BackColor, ink=ForeColor;
        if(Navigation) {
            fill=Selected?Theme.Hex("383566"):Hover?Theme.Hex("242E49"):Theme.Side;
            ink=Selected?Color.White:Theme.Hex("CFD7EC");
        } else if(Primary) {
            fill=Hover?Theme.Hex("4434B2"):Theme.Accent;ink=Color.White;
        } else if(Selected) {fill=Theme.Hex("E9E7FF");ink=Theme.Hex("4634BA");}
        else if(Hover) fill=Theme.Hex("E5EAF5");
        if(!Enabled) ink=Theme.Grey;
        Theme.Fill(g,ClientRectangle,9*z,fill);
        int left=0;
        bool iconOnly=Navigation && Width<=Height*1.5f;
        if(iconOnly) Theme.IconText(g,Symbol,ClientRectangle,ink,18*z);
        else if(Symbol.Length>0) {
            left=(int)(44*z);
            Theme.IconText(g,Symbol,new Rectangle((int)(4*z),0,left-(int)(4*z),Height),ink,17*z);
        }
        if(!iconOnly) Theme.Draw(g,Text,Font,ink,new Rectangle(left,0,Width-left,Height),left==0);
        if(Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-4),ink,fill);
    }
}

internal class Toggle : CheckBox {
    public Toggle() {ResizeRedraw=true;AutoSize=false;Cursor=Cursors.Hand;DoubleBuffered=true;}
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;
        g.Clear(Parent.BackColor);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        float z=Height/46f;
        Color color=Enabled?(Checked?Theme.Accent:Theme.Hex("718099")):Theme.Hex("A2ACC0");
        Theme.Draw(g,Text,Font,Enabled?Theme.Ink:Theme.Grey,new Rectangle(0,0,Width-(int)(60*z),Height));
        float x=Width-46*z;
        Theme.Fill(g,new RectangleF(x,11*z,44*z,24*z),12*z,color);
        g.FillEllipse(Brushes.White,x+(Checked?23:3)*z,14*z,18*z,18*z);
        if(Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-1,-1));
    }
}
