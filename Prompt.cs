using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Collections.Generic;
public static class Prompt {
    delegate bool Callback(IntPtr h, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback cb, IntPtr data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out Rectangle r);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, int key, int pt);
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    public static IntPtr[] Windows(int[] ids) {
        var list = new List<IntPtr>();
        EnumWindows(delegate(IntPtr h, IntPtr unused) {
            int pid;
            GetWindowThreadProcessId(h, out pid);
            if (Array.IndexOf(ids,pid)>=0 && IsWindowVisible(h)) list.Add(h);
            return true;
        }, IntPtr.Zero);
        return list.ToArray();
    }
    public static Bitmap Grab(IntPtr h) {
        Rectangle r;
        if(!GetClientRect(h,out r) || r.Width<300 || r.Width>1200 || Math.Abs(r.Width*194.0/400-r.Height)>5) return null;
        Bitmap b=new Bitmap(r.Width,r.Height);
        using(var g=Graphics.FromImage(b)) {
            IntPtr dc=g.GetHdc();
            bool ok;
            try { ok=PrintWindow(h,dc,3); }
            finally { g.ReleaseHdc(dc); }
            if(ok) return b;
        }
        b.Dispose();
        return null;
    }
    public static bool Match(Bitmap b, Bitmap reference) {
        if(b.Width<300 || b.Width>1200 || Math.Abs(b.Width*194.0/400-b.Height)>5) return false;
        using(var scaled=new Bitmap(b,400,194)) {
            Color blue=scaled.GetPixel(36,105), gray=scaled.GetPixel(138,105);
            if(blue.B<150 || blue.G<70 || blue.B-blue.R<90 || Math.Abs(gray.R-gray.B)>20) return false;
            return Similar(scaled,reference,new Rectangle(43,97,62,17)) &&
                   Similar(scaled,reference,new Rectangle(94,155,148,18));
        }
    }
    static bool Similar(Bitmap b,Bitmap reference,Rectangle region) {
        for(int dx=-2;dx<=2;dx++) for(int dy=-2;dy<=2;dy++) {
            int both=0, either=0;
            for(int x=region.Left;x<region.Right;x++) for(int y=region.Top;y<region.Bottom;y++) {
                Color a=reference.GetPixel(x+439,y+176), c=b.GetPixel(x+dx,y+dy);
                bool first=region.Top<120 ? a.R>145 : a.B>135;
                bool second=region.Top<120 ? c.R>145 : c.B>135;
                if(first && second) both++;
                if(first || second) either++;
            }
            if(both>75 && both*100>=either*40) return true;
        }
        return false;
    }
    public static bool Click(IntPtr h, Bitmap b) {
        int pos=(74*b.Width/400) | ((105*b.Height/194)<<16);
        return PostMessage(h,512,0,pos) && PostMessage(h,513,1,pos) && PostMessage(h,514,0,pos);
    }
}
