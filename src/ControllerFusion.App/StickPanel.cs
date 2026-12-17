using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ControllerFusion.Engine;

namespace ControllerFusion;
public sealed partial class MainWindow
{
    TextBlock? stickStats,stickValues;
    Canvas[]? stickPads;
    double[]? stickCoordinates;
    Canvas StickPad()
    {
        var pad=new Canvas {Width=120,Height=120};
        var ring=new Ellipse {Width=112,Height=112,Stroke=Brush(Line),Fill=Brush(Canvas)};
        System.Windows.Controls.Canvas.SetLeft(ring,4);System.Windows.Controls.Canvas.SetTop(ring,4);
        pad.Children.Add(ring);
        pad.Children.Add(new Line {X1=4,X2=116,Y1=60,Y2=60,Stroke=Brush(Line)});
        pad.Children.Add(new Line {Y1=4,Y2=116,X1=60,X2=60,Stroke=Brush(Line)});
        pad.Children.Add(new Ellipse {Width=12,Height=12,Fill=Brush(Accent)});
        return pad;
    }
    void UpdateSticks()
    {
        if(stickStats==null || stickPads==null || stickValues==null)return;
        var frame=engine.LastFrame;
        var live=engine.HasInput && frame!=null;
        var v=live?StickCenter.Read(frame!).Correct(preferences):default;
        stickCoordinates=[v.LX,v.LY,v.RX,v.RY];
        for(int i=0;i<2;i++)
        {
            var dot=stickPads[i].Children[3];
            System.Windows.Controls.Canvas.SetLeft(dot,54+50*stickCoordinates[i*2]);
            System.Windows.Controls.Canvas.SetTop(dot,54+50*stickCoordinates[i*2+1]);
        }
        stickValues.Text=live?$"L   X {v.LX*100:F1}%   Y {v.LY*100:F1}%       R   X {v.RX*100:F1}%   Y {v.RY*100:F1}%":"L   —       R   —";
        stickStats.Text=live?$"{engine.Hertz:0} Hz   ·   "+(engine.QueueMs is double ms?$"{ms:F2} ms":"— ms"):"— Hz   ·   — ms";
    }
    Border StickCard()
    {
        var box=Column(Text("搖桿與輸入監控",18,true),Text("校正後的位置 · 接收頻率 · 收到輸入至輸出佇列取出的時間",12,muted:true));
        stickPads=[StickPad(),StickPad()];
        var row=Row(stickPads);row.Tag="sticks";row.HorizontalAlignment=HorizontalAlignment.Center;
        box.Children.Add(row);
        stickValues=Text("",13,true);stickStats=Text("",13,muted:true);
        box.Children.Add(stickValues);box.Children.Add(stickStats);
        var label=Text("",14,true);
        var slider=new Slider {Minimum=0,Maximum=30,TickFrequency=1,IsSnapToTickEnabled=true,Value=preferences.DeadZone};
        void Level()=>label.Text=UiText.Get("徑向死區")+$"   {slider.Value:0}%";
        Level();slider.ValueChanged+=(_,_)=>{preferences.DeadZone=slider.Value;Level();engine.Update(preferences);UpdateSticks();};
        label.Margin=new Thickness(0,12,0,4);box.Children.Add(label);box.Children.Add(slider);
        var hint=Text("放開兩支搖桿後再校正。",12,muted:true);
        void SetCenter(StickCenter value)
        {
            if(preferences.Controller=="Switch 2 Pro")preferences.SwitchCenter=value;else if(preferences.Controller=="PS5 DualSense")preferences.SonyCenter=value;else preferences.ExtraCenters[preferences.Controller]=value;
            Save();UpdateSticks();
        }
        var calibrate=Button("校正中心",async ()=>{
            var current=preferences;
            var originalView=stickValues;
            var samples=new List<StickCenter>();
            long report=engine.Reports;
            for(int i=0;i<25;i++)
            {
                await Task.Delay(20);
                if(!ReferenceEquals(current,preferences) || !ReferenceEquals(stickValues,originalView))return;
                var frame=engine.LastFrame;
                if(!engine.HasInput || frame==null || engine.Reports==report)continue;
                report=engine.Reports;samples.Add(StickCenter.Read(frame));
            }
            if(samples.Count<10 || samples.Any(x=>x.Peak>.18) ||
                new Func<StickCenter,double>[] {x=>x.LX,x=>x.LY,x=>x.RX,x=>x.RY}.Any(f=>samples.Max(f)-samples.Min(f)>.04))
            {hint.Text=UiText.Get("請連接手柄並保持搖桿靜止。");return;}
            SetCenter(new(samples.Average(x=>x.LX),samples.Average(x=>x.LY),samples.Average(x=>x.RX),samples.Average(x=>x.RY)));
            hint.Text=UiText.Get("已校正中心。");
        },true,"calibrate-stick");
        var buttons=Row(calibrate,Button("儲存死區",()=>{Save();hint.Text=UiText.Get("已儲存。");}),Button("重設中心",()=>{SetCenter(default);hint.Text=UiText.Get("已儲存。");}));
        buttons.Margin=new Thickness(0,12,0,8);box.Children.Add(buttons);box.Children.Add(hint);
        UpdateSticks();
        return Card(box);
    }
}
