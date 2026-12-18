using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace ControllerFusion;

public sealed partial class MainWindow
{
    TextBlock? homeDelay,performanceSummary;
    object? timingPacket;
    long lastTrendRefresh;
    string probeResult="";
    int probeSession=-1;
    void RefreshTiming()
    {
        if(probeSession!=engine.TimingSession){probeResult="";probeSession=engine.TimingSession;}
        lastTrendRefresh=Environment.TickCount64;
        bool live=engine.HasInput;
        var gap=live?engine.Intervals.Read():null;
        var delay=live && engine.HasOutput?engine.Submission?.Read():null;
        timingPacket=new {sampleTime=live?lastTrendRefresh:0,session=engine.TimingSession,live,gap,delay,ble=live?engine.BluetoothLink:null,hz=live?engine.Hertz:0};
        if(homeDelay!=null)homeDelay.Text=delay==null?"— ms":$"{delay.P50:F2} ms";
        if(performanceSummary!=null)
            performanceSummary.Text=(gap==null?"— Hz":$"{engine.Hertz:F0} Hz   ·   σ {gap.Jitter:F2} ms")+
                (delay==null?"":$"    P50 {delay.P50:F2} ms    P95 {delay.P95:F2} ms    P99 {delay.P99:F2} ms");
    }
    UIElement PerformancePage()
    {
        RefreshTiming();
        performanceSummary=Text("— Hz",16,true);
        var reset=Button("重設統計",()=>{engine.ResetTiming();probeResult="";RefreshTiming();Draw();});
        reset.IsEnabled=!gameHapticsTesting;
        var actions=Row(reset,
            Button("匯出報告",()=>{
                var dialog=new Microsoft.Win32.SaveFileDialog{FileName="ControllerHub-performance.json",Filter="JSON|*.json"};
                if(dialog.ShowDialog()!=true)return;
                try{
                    RefreshTiming();
                    File.WriteAllText(dialog.FileName,JsonSerializer.Serialize(new {utc=DateTime.UtcNow,preferences.Controller,engine.ActiveTransport,preferences.Output,
                        timingPacket,sessionCounters=engine.OutputStatistics,probeResult,
                        note="Latest 2048 samples per series, ms. Submission ends at pipe/socket write. Gap jitter is population standard deviation. Excludes game and display."},new JsonSerializerOptions{WriteIndented=true}));
                }catch(Exception ex){note=ex.Message;Draw();}
            }));
        var test=Button("Xbox 扳機讀回測試（30 秒）",async ()=>{
            if(gameHapticsTesting || engine.XboxState==null)return;
            gameHapticsTesting=true;
            int session=engine.TimingSession;
            probeResult=UiText.Get("反覆按下和放開左右扳機，每次停留半秒。");Draw();
            try{
                var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ControllerHub");
                Directory.CreateDirectory(folder);
                probeResult=await Engine.TriggerLatencyProbe.Run(engine,Path.Combine(folder,"last"));
            }catch(Exception ex){probeResult=ex.Message;}
            finally{if(session!=engine.TimingSession)probeResult="";gameHapticsTesting=false;if(page=="性能監測")Draw();}
        },true);
        test.IsEnabled=engine.HasOutput && engine.XboxState!=null && !gameHapticsTesting;
        actions.Children.Add(test);
        return Column(performanceSummary,actions,Text(probeResult,13),Text("最近 2048 筆樣本。軟體延遲截至輸出寫入完成，不含遊戲與顯示延遲。Xbox 測試需先連接 Xbox 輸出。",12,muted:true));
    }
}
