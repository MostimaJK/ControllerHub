using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System.IO;
using System.Windows;

namespace ControllerFusion;

public sealed partial class MainWindow
{
    WebView2? web;
    bool pageReady;
    string? pendingHome;
    readonly TaskCompletionSource firstHomePaint = new(TaskCreationOptions.RunContinuationsAsynchronously);
    void SendDesktop(string topic, string payload)
    {
        if (web == null) Console.WriteLine(topic+" "+payload);
        else if(!pageReady && topic=="HUB")pendingHome=payload;
        else if (pageReady) web.CoreWebView2.PostWebMessageAsJson("{\"topic\":\""+topic+"\",\"data\":"+payload+"}");
    }

    void TraceStartup(string stage)
    {
        int i=Array.IndexOf(args,"--startup-check");
        if(i>=0)File.AppendAllText(args[i+1]+".log",stage+" "+System.Diagnostics.Stopwatch.GetTimestamp()+"\n");
    }

    static async Task<CoreWebView2Environment> StartWebEnvironment()
    {
        var cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ControllerFusion","WebView2");
        return await CoreWebView2Environment.CreateAsync(null,cache);
    }

    void PrepareWebView(Task<CoreWebView2Environment> environment)
    {
        TraceStartup("prepare");
        var area = SystemParameters.WorkArea;
        Width = Math.Min(1200, Math.Floor(area.Width * .9));
        Height = Math.Min(800, Math.Floor(area.Height * .9));
        MinWidth = Math.Min(860, Width);
        MinHeight = Math.Min(600, Height);
        desktopMode=true;
        var view=new WebView2();
        web=view;
        Content=view;
        Closed+=(_,_)=>view.Dispose();
        Loaded+=async (_,_)=>{
            try
            {
                TraceStartup("loaded");
                var ensure=view.EnsureCoreWebView2Async(await environment);
                if(pendingHome==null)Draw();
                await ensure;
                if(closing)return;
                // .local can trigger multicast DNS resolution before WebView2 serves mapped files.
                TraceStartup("core");
                const string address="https://controllerhub.example/index.html";
                var core=view.CoreWebView2;
                core.SetVirtualHostNameToFolderMapping("controllerhub.example",Path.Combine(AppContext.BaseDirectory,"Web"),CoreWebView2HostResourceAccessKind.DenyCors);
                core.NavigationStarting+=(_,e)=>{if(e.Uri!=address)e.Cancel=true;else pageReady=false;};
                core.NewWindowRequested+=(_,e)=>e.Handled=true;
                core.WebMessageReceived+=(_,e)=>{
                    if(e.Source!=address || closing)return;
                    string command=e.TryGetWebMessageAsString();
                    if(command=="ready"){
                        TraceStartup("ready");
                        pageReady=true;
                        if(pendingHome!=null){SendDesktop("HUB",pendingHome);pendingHome=null;}
                        else Draw();
                        TraceStartup("drawn");
                        if(args.Contains("--startup-check"))
                            _=view.ExecuteScriptAsync("requestAnimationFrame(function check(){if(!document.querySelector('.output-tabs button')||!document.querySelector('main select'))return requestAnimationFrame(check);requestAnimationFrame(()=>chrome.webview.postMessage('home-painted'));})");
                    }
                    else if(command=="home-painted")firstHomePaint.TrySetResult();
                    else if(pageReady)HandleDesktopCommand(command);
                };
                core.Navigate(address);
            }
            catch(Exception ex)
            {
                if(closing)return;
                desktopMode=false;web=null;pendingHome=null;view.Dispose();PrepareNativeContent();
                note="WebView2: "+ex.Message;Draw();
            }
        };
    }
}
