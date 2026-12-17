using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ControllerFusion;

// Two symmetric cubic arcs per corner. Collinear controls at the straight
// edges give zero curvature there. Reflection preserves curvature at the join.
public sealed class SmoothBorder : Border
{
    Geometry? path;
    (Size,double,double) key;
    protected override void OnRender(DrawingContext dc)
    {
        double stroke=BorderThickness.Left, inset=stroke/2;
        double w=ActualWidth-stroke,h=ActualHeight-stroke;
        if(w<=0 || h<=0)return;
        var r=Math.Min(CornerRadius.TopLeft*1.45,Math.Min(w,h)/2);
        var next=(RenderSize,r,stroke);
        if(path==null || next!=key)
        {
            key=next;
            var shape=new StreamGeometry();
            using(var g=shape.Open())
            {
                void Corner(double x,double y,double ax,double ay,double bx,double by)
                {
                    Point P(double u,double v)=>new(inset+x+r*(ax*u+bx*v),inset+y+r*(ay*u+by*v));
                    g.LineTo(P(0,0),true,false);
                    g.BezierTo(P(.35,0),P(.64,0),P(.82,.18),true,false);
                    g.BezierTo(P(1,.36),P(1,.65),P(1,1),true,false);
                }
                g.BeginFigure(new Point(inset+r,inset),true,true);
                Corner(w-r,0,1,0,0,1);Corner(w,h-r,0,1,-1,0);
                Corner(r,h,-1,0,0,-1);Corner(0,r,0,-1,1,0);
            }
            shape.Freeze();path=shape;
        }
        dc.DrawGeometry(Background,stroke>0?new Pen(BorderBrush,stroke):null,path);
    }
}

public sealed class ChoiceSymbol : Decorator
{
    public static readonly DependencyProperty ValueProperty=DependencyProperty.Register(nameof(Value),typeof(string),typeof(ChoiceSymbol),
        new PropertyMetadata("",(o,e)=>{
            var name=(e.NewValue as string) switch
            {
                "Bluetooth" or "藍牙" or "蓝牙"=>"bluetooth",
                "VIIPER" or "HIDMaestro"=>"memory",
                string s when s.Contains("USB")=>"usb",
                string s when s.Contains("中文") || s=="English"=>"translate",
                string s when s.Contains("識別") || s.Contains("识别") || s=="Auto detect"=>"search",
                string s when s.Contains("Audio") || s.Contains("Realtek")=>"volume_up",
                _=>"sports_esports"
            };
            ((ChoiceSymbol)o).Child=MainWindow.MaterialIcon(name,new SolidColorBrush(Color.FromRgb(83,102,128)),19);
        }));
    public string Value {get=>(string)GetValue(ValueProperty);set=>SetValue(ValueProperty,value);}
}
