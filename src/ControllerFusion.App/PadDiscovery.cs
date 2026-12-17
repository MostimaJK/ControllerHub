using ControllerFusion.Engine;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;

namespace ControllerFusion;
public sealed partial class MainWindow
{
    readonly System.Windows.Threading.DispatcherTimer detectTimer=new(){Interval=TimeSpan.FromMilliseconds(350)};
    bool scanning,scanPending;
    void WatchPads()
    {
        detectTimer.Tick+=async (_,_)=>{detectTimer.Stop();await DetectPads();};
        SourceInitialized+=(_,_)=>{
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(DeviceChange);
            detectTimer.Start();
        };
        Closed+=(_,_)=>detectTimer.Stop();
    }
    IntPtr DeviceChange(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled)
    {
        if(msg==0x219 && connection==null && preferences.DetectPad && !closing)
        {detectTimer.Stop();detectTimer.Start();}
        return IntPtr.Zero;
    }
    async Task DetectPads()
    {
        if(scanning){scanPending=true;return;}
        if(closing || connection!=null || !preferences.DetectPad || engine.CanRetryCleanup)return;
        scanning=true;
        try
        {
            var list=await Task.Run(PadCatalog.Scan);
            if(closing || scanPending || connection!=null || !preferences.DetectPad)return;
            if(list.Count>1){note="偵測到多支手柄，請手動選擇。";Draw();return;}
            if(list.Count!=1)return;
            var found=list[0];
            if(preferences.Controller==found.Model && preferences.Transport==found.Transport)return;
            preferences.Controller=found.Model;preferences.Transport=found.Transport;
            Save();note="已自動識別手柄。";Draw();
        }
        catch(Exception ex){Log(ex.Message);}
        finally
        {
            scanning=false;
            if(scanPending && !closing){scanPending=false;detectTimer.Start();}
        }
    }

    UIElement StandardMapping()
    {
        var source=preferences.Controller;
        string[] labels=source switch {
            PadCatalog.DS4 or PadCatalog.Edge or "PS5 DualSense"=>["×","○","□","△","L1","R1","L3","R3"],
            PadCatalog.Pro or "Switch 2 Pro"=>["B","A","Y","X","L","R","LS","RS"],
            _=>["A","B","X","Y","LB","RB","LS","RS"]};
        var box=Column(Text(source,20,true),new ControllerDrawing(source){Height=155},Text("實體按鍵 → 虛擬位置",15,true));
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        for(int i=0;i<labels.Length;i++)
        {
            var slot=i;
            var key=source+"/"+i;
            var options=new[]{"↓","→","←","↑","L1 / LB","R1 / RB","L3 / LS","R3 / RS","—"};
            var combo=Combo(options,options[preferences.ButtonMap.GetValueOrDefault(key,i)],v=>{
                var index=Array.IndexOf(options,v);
                if(index==slot)preferences.ButtonMap.Remove(key);else preferences.ButtonMap[key]=index;
                Save();
            });
            combo.Width=145;combo.Height=34;
            var title=Text(labels[i],15,true);title.Width=54;
            var row=Row(title,combo);row.Margin=new Thickness(0,5,8,5);grid.Children.Add(row);
        }
        box.Children.Add(grid);
        box.Children.Add(Text("箭頭表示右側四個按鍵的位置，— 表示停用。",12,muted:true));
        box.Children.Add(Button("還原按鍵",()=>{for(int i=0;i<8;i++)preferences.ButtonMap.Remove(source+"/"+i); Save();Draw();}));
        return Card(box);
    }
}

internal static class PadArtwork
{
    static readonly Dictionary<string,BitmapSource> cache=new();
    internal static string Asset(string model,bool rear)
    {
        string id=model switch {
            "Switch 2 Pro"=>rear?"Pro2Rear":"Pro2","PS5 DualSense"=>"DualSense",
            PadCatalog.Xbox=>"Xbox",PadCatalog.Pro=>"Pro1",PadCatalog.DS4=>"DS4",
            PadCatalog.Edge=>"Edge",PadCatalog.Eight=>"Eight",_=>"Generic"};
        string photo="photos/"+id;
        if(File.Exists(Path.Combine(AppContext.BaseDirectory,"Web",photo+".png")))return photo;
        return id switch {
            "Pro2"=>"pro-front","Pro2Rear"=>"pro-rear","DualSense" or "Edge"=>"DualSense",
            "Eight"=>"Pads/Generic",_=>"Pads/"+id};
    }
    internal static BitmapSource Image(string asset)
    {
        if(cache.TryGetValue(asset,out var cached))return cached;
        var image=new BitmapImage();
        image.BeginInit();
        image.UriSource=new Uri(Path.Combine(AppContext.BaseDirectory,"Web",asset+".png"));
        image.CacheOption=BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return cache[asset]=image;
    }
}
