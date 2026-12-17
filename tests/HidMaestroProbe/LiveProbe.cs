#nullable enable
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using ControllerFusion.Engine;
using DS4Windows;
using HIDMaestro;

static class LiveProbe
{
    public static async Task<int> Run(string path)
    {
        void Log(string value) => File.AppendAllText(path, value + Environment.NewLine);
        try
        {
            if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
                throw new UnauthorizedAccessException("Administrator required");
            using var ctx = new HMContext(HMBackend.Umdf2);
            ctx.LoadDefaultProfiles();
            var profile = ctx.GetProfile("xbox-360-wired") ?? throw new InvalidOperationException();
            Log($"Installed before: {ctx.IsDriverInstalled}");
            if (!ctx.IsDriverInstalled) ctx.InstallDriver();
            Log($"Installed after: {ctx.IsDriverInstalled} {ctx.LastDriverInstall}");
            for (int i=0; i<3; i++)
            foreach (bool hm in new[]{true,false})
            {
                var prior = XInputEndpoint.Connected();
                if(prior.Length==4) throw new IOException("All XInput slots occupied");
                Log($"{(hm ? "HM" : "VIIPER")} cycle {i+1}");
                HMController? pad=null;
                VirtualOutput? output=null;
                uint? slot=null;
                var timer=Stopwatch.StartNew();
                void Send(bool pressed)
                {
                    if(pad!=null) pad.SubmitState(new HMGamepadState {Buttons=pressed ? HMButton.A : HMButton.None});
                    else if(output!=null) output.Submit(PadPackets.Encode(new DS4State { Cross=pressed }, "Xbox"));
                }
                try
                {
                    if(hm) pad=ctx.CreateController(profile);
                    else
                    {
                        output=new VirtualOutput();
                        using var timeout=new CancellationTokenSource(30_000);
                        await output.Start("Xbox",timeout.Token);
                    }
                    Log($"created {timer.Elapsed.TotalMilliseconds:F2} ms {pad?.Backend}");
                    do
                    {
                        Send(false);
                        var added=XInputEndpoint.Connected().Except(prior).ToArray();
                        if(added.Length==1) slot=added[0];
                        else if(timer.ElapsedMilliseconds>40000) throw new TimeoutException("No unique new XInput slot");
                        else Thread.Sleep(10);
                    } while(slot==null);
                    Log($"visible {timer.Elapsed.TotalMilliseconds:F2} ms slot {slot}");
                    var samples=new List<double>();
                    for(int j=0;j<110;j++)
                    {
                        bool down=j%2==0;
                        var start=Stopwatch.GetTimestamp();
                        Send(down);
                        while(true)
                        {
                            var state=XInputEndpoint.Read(slot.Value);
                            if(state.HasValue && ((state.Value.Buttons & 4096)!=0)==down) break;
                            var ms=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                            if(ms>2000) throw new TimeoutException($"No XInput transition {j}");
                            if(ms>10){Thread.Sleep(2);Send(down);}
                            else Thread.SpinWait(64);
                        }
                        if(j>=10) samples.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                        Thread.Sleep(4);
                    }
                    samples.Sort();
                    Log($"100 edges p50={samples[49]:F4} p95={samples[94]:F4} p99={samples[98]:F4} ms");
                }
                finally
                {
                    timer.Restart();
                    try { if(slot!=null) Send(false); }
                    finally { pad?.Dispose(); if(output!=null) await output.DisposeAsync(); }
                    while(slot.HasValue && XInputEndpoint.Read(slot.Value)!=null)
                    {
                        if(timer.ElapsedMilliseconds>15000) throw new TimeoutException("Slot still present");
                        Thread.Sleep(10);
                    }
                    Log($"released {timer.Elapsed.TotalMilliseconds:F2} ms");
                }
            }
            Log("PASS");
            return 0;
        }
        catch(Exception ex){ Log(ex.ToString());return 1; }
    }
}
