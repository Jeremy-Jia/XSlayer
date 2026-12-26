using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XSlayer;

public sealed class SignalView : FrameworkElement
{
    private const int Count = 140;
    private readonly double[] left = new double[Count], right = new double[Count];
    private int head;
    private double angle;
    private static readonly Brush Lime = ColorBrush(0xACF346), Muted = ColorBrush(0x8C9D87), Dark = ColorBrush(0x10150F);
    private static readonly BitmapSource Record = MakeRecord();
    public bool Scope { get; set; }
    public void Sample(double l, double r, bool moving)
    {
        if (moving)
        {
            left[head]=Math.Clamp((l+72)/72,0,1); right[head]=Math.Clamp((r+72)/72,0,1);
            head=(head+1)%Count; angle=(angle+0.9)%360;
        }
        InvalidateVisual();
    }
    public void Reset()
    {
        Array.Clear(left); Array.Clear(right); head=0; InvalidateVisual();
    }
    private static SolidColorBrush ColorBrush(int c)
    {
        var b=new SolidColorBrush(Color.FromRgb((byte)(c>>16),(byte)(c>>8),(byte)c)); b.Freeze(); return b;
    }
    private static Pen Stroke(int c,double width=1) => new(ColorBrush(c),width);
    private static BitmapSource MakeRecord()
    {
        const int size=740;
        var data=new byte[size*size*4];
        var rng=new Random(26);
        for(int y=0;y<size;y++) for(int x=0;x<size;x++)
        {
            double dx=(2d*x-size+1)/size, dy=(2d*y-size+1)/size;
            double r=Math.Sqrt(dx*dx+dy*dy); if(r>1) continue;
            double a=Math.Atan2(dy,dx), sheen=Math.Pow(Math.Abs(Math.Cos(a+.75)),8);
            double band=.5+.5*Math.Cos(r*59+1.3*Math.Sin(r*36));
            double groove=Math.Sin(r*2000+.8*Math.Sin(r*112))*(.45+.55*sheen);
            double v=14+22*sheen+14*band*sheen+6*groove+rng.NextDouble()*5;
            double green=95*Math.Pow(Math.Max(0,Math.Cos(a-2.48)),12)*(.45+.55*band);
            if(r>.982) v+=17*(1+Math.Cos(r*950));
            var i=(y*size+x)*4;
            data[i]=(byte)Math.Clamp(v*.95+green*.32,0,255);
            data[i+1]=(byte)Math.Clamp(v*1.10+green,0,255);
            data[i+2]=(byte)Math.Clamp(v+green*.58,0,255);
            data[i+3]=(byte)Math.Clamp((1-r)*size*255,0,255);
        }
        var image=BitmapSource.Create(size,size,96,96,PixelFormats.Bgra32,null,data,size*4); image.Freeze(); return image;
    }
    private void Label(DrawingContext dc,string text, double size, Brush brush, Point point,bool bold=false)
    {
        var t=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"),bold?FontStyles.Italic:FontStyles.Normal,bold?FontWeights.Black:FontWeights.Medium,FontStretches.Normal),
            size,brush,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(t,point);
    }
    protected override void OnRender(DrawingContext dc)
    {
        double w=ActualWidth,h=ActualHeight;
        if(w<1 || h<1) return;
        dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
        dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(40,52,39),Color.FromRgb(16,22,18),34),null,new Rect(0,0,w,h));
        var gridPen=Stroke(0x2D392E,.6);
        for(double x=0;x<w;x+=32) dc.DrawLine(gridPen,new(x,0),new(x,h));
        for(double y=0;y<h;y+=32) dc.DrawLine(gridPen,new(0,y),new(w,y));
        if(Scope) DrawScope(dc,w,h);
        else
        {
            var c=new Point(w*.5,h*.50); double r=Math.Min(w*.34,h*.405);
            dc.PushTransform(new RotateTransform(-26,c.X,c.Y));
            dc.DrawEllipse(null,Stroke(0x42553A),c,r*1.95,r*.64);
            dc.DrawEllipse(null,Stroke(0x354631),c,r*2.02,r*.72);
            dc.Pop();
            for(int i=0;i<96;i++)
            {
                double a=i*Math.PI/48; bool major=i%8==0; double rr=r*1.064;
                dc.DrawLine(major?Stroke(0x839578,1.3):Stroke(0x495A46,.7),
                    new(c.X+rr*Math.Cos(a),c.Y+rr*Math.Sin(a)),
                    new(c.X+(rr+(major?5:2))*Math.Cos(a),c.Y+(rr+(major?5:2))*Math.Sin(a)));
            }
            dc.DrawEllipse(ColorBrush(0x121810),null,new(c.X+3,c.Y+6),r,r);
            dc.DrawImage(Record,new Rect(c.X-r,c.Y-r,2*r,2*r));
            double s=r*.305;
            dc.PushTransform(new RotateTransform(angle,c.X,c.Y));
            dc.DrawEllipse(Lime,Stroke(0x48683A,2),c,s,s);
            dc.PushClip(new EllipseGeometry(c,s-1,s-1));
            var ink=ColorBrush(0x243125);
            for(int i=0;i<7;i++)
            {
                double off=(i-3)*s*.12; dc.DrawLine(new Pen(ink,s*.042),new(c.X-s*1.1,c.Y+s*.72+off),new(c.X+s*1.1,c.Y-s*.14+off));
            }
            Label(dc,"XSLAYER",s*.26,Dark,new(c.X-s*.62,c.Y-s*.61),true);
            dc.Pop(); dc.Pop();
            dc.DrawEllipse(Dark,new Pen(Lime,1),c,r*.023,r*.023);
            double meterW=Math.Min(88,w*.13);
            DrawSmallMeter(dc,22,h-38,meterW,left[(head+Count-1)%Count],"L");
            DrawSmallMeter(dc,22,h-23,meterW,right[(head+Count-1)%Count],"R");
        }
        dc.Pop();
    }
    private void DrawSmallMeter(DrawingContext dc,double x,double y,double width,double value,string label)
    {
        Label(dc,label,9,Muted,new(x,y-5)); int cells=18;
        for(int i=0;i<cells;i++) dc.DrawRectangle(i<value*cells?Lime:ColorBrush(0x43513F),null,new Rect(x+14+i*width/cells,y,width/cells-1.2,4));
    }
    private void DrawScope(DrawingContext dc,double w,double h)
    {
        double x0=52, span=w-x0-30, top=h*.22, bottom=h*.78;
        for(int k=0;k<=3;k++)
        {
            double y=top+(bottom-top)*k/3; Label(dc,(-24*k).ToString(),10,Muted,new(15,y-7));
            dc.DrawLine(Stroke(0x43523E),new(x0,y),new(w-22,y));
        }
        foreach(var (buffer,color) in new[]{(right,0x6BBFBE),(left,0xA4ED45)})
        {
            var g=new StreamGeometry();
            using(var path=g.Open())
                for(int i=0;i<Count;i++)
                {
                    var p=new Point(x0+span*i/(Count-1),bottom-buffer[(head+i)%Count]*(bottom-top));
                    if(i==0) path.BeginFigure(p,false,false); else path.LineTo(p,true,false);
                }
            dc.DrawGeometry(null,Stroke(color,1.8),g);
        }
        Label(dc,"dBFS",10,Muted,new(13,top-23));
        Label(dc,"L",12,Lime,new(x0,bottom+12)); Label(dc,"R",12,ColorBrush(0x6BBFBE),new(x0+18,bottom+12));
    }
}
