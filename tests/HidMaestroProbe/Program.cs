using ControllerFusion.Engine;
using DS4Windows;
using HIDMaestro;
using HIDMaestro.Internal;

if(args is ["--profiles"] && await Modes.Run()!=0)return 1;
if(args is ["--profiles"] or ["--bridge"] or ["--baseline"] or ["--cycles"])
{
    bool stress=args[0]=="--cycles";
    using var timeout=new CancellationTokenSource(stress?360000:60000);
    for(int cycle=0;cycle<(stress?100:args[0]=="--bridge"?3:1);cycle++)
    {
        Console.WriteLine($"Cycle {cycle+1}");
        uint index;
        await using(var output=new VirtualOutput())
        {
            var rumble=new TaskCompletionSource<(byte,byte)>(TaskCreationOptions.RunContinuationsAsynchronously);
            output.Rumble+=(l,r)=>{if(l!=0||r!=0)rumble.TrySetResult((l,r));};
            output.Fault+=Console.WriteLine;
            await output.Start("Xbox",timeout.Token,useMaestro:args[0]!="--baseline");
            var pressed=new DS4State{Cross=true,DpadUp=true,DpadRight=true,LX=220,LY=35,RX=12,RY=221,L2=100,R2=200};
            var packet=PadPackets.Encode(pressed,"Xbox");
            XboxObservation? seen=null;
            index=4;
            for(int i=0;i<200;i++)
            {
                output.Submit(packet);
                await Task.Delay(10);
                var added=XInputEndpoint.Connected().Except(output.PriorXbox).ToArray();
                if(added.Length!=1)continue;
                index=added[0];seen=XInputEndpoint.Read(index);
                if(seen?.Buttons==0x1009)break;
            }
            Console.WriteLine($"Observed {seen}");
            if(seen is not {Buttons:0x1009,LX:>20000,LY:>20000,RX:<-20000,RY:<-20000,LT:100,RT:200})return 1;
            output.Submit(PadPackets.Encode(new DS4State(),"Xbox"));
            for(int i=0;i<100;i++)
            {
                await Task.Delay(10);
                if(XInputEndpoint.Read(index) is { Buttons:0,LT:0,RT:0 })break;
                output.Submit(PadPackets.Encode(new DS4State(),"Xbox"));
            }
            Console.WriteLine($"Released {XInputEndpoint.Read(index)}");
            if(XInputEndpoint.Read(index) is not {Buttons:0,LT:0,RT:0})return 1;
            if(!stress) {
                var neutral=PadPackets.Encode(new DS4State(),"Xbox");
                var times=new List<double>();
                for(int j=0;j<110;j++)
                {
                    bool down=(j&1)==0;
                    var start=System.Diagnostics.Stopwatch.GetTimestamp();
                    if(!output.Submit(down?packet:neutral))return 1;
                    while(true)
                    {
                        var state=XInputEndpoint.Read(index);
                        if(state.HasValue && ((state.Value.Buttons & 4096)!=0)==down)break;
                        if(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalSeconds>2)return 1;
                        if(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds>10)
                        {
                            Thread.Sleep(2);
                            if(!output.Submit(down?packet:neutral))return 1;
                        }
                        else Thread.SpinWait(64);
                    }
                    if(j>=10)times.Add(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                    Thread.Sleep(4);
                }
                times.Sort();
                Console.WriteLine($"{args[0]} 100 edges ms: P50={times[49]:F4} P95={times[94]:F4} P99={times[98]:F4}");
            }
            XInputEndpoint.Rumble(index,51400,25700);
            try {if(await rumble.Task.WaitAsync(TimeSpan.FromSeconds(3))!=(200,100))return 1;}
            finally {XInputEndpoint.Rumble(index,0,0);}
        }
        for(int i=0;i<100 && XInputEndpoint.Read(index)!=null;i++)await Task.Delay(10);
        if(XInputEndpoint.Read(index)!=null)throw new Exception("Xbox slot still active after disposal");
        Console.WriteLine($"Released slot {index} in cycle {cycle+1}");
    }
    Console.WriteLine($"PASS production Xbox {args[0]}");
    return 0;
}
if (args is ["--live", var log]) return await LiveProbe.Run(log);

// Offline only. The low-level report builder is version-specific.
// No HMContext, driver installation, virtual device or physical input.
var profiles = ProfileDatabase.LoadEmbedded().All;
Console.WriteLine($"Embedded profiles: {profiles.Count}");
foreach (var id in new[] {"xbox-360-wired", "dualsense", "dualsense-composite",
                          "switch2-pro-controller", "switch2-pro-controller-composite"})
{
    var p = profiles.Single(item => item.Id == id);
    Console.WriteLine($"{id}: requires USB/IP = {p.RequiresUsbipBackend}");
    if (id is not ("xbox-360-wired" or "dualsense")) continue;
    var builder = HidReportBuilder.Parse(Convert.FromHexString(p.Descriptor), p.AxisMap);
    if (p.ButtonMap != null) builder.ButtonMap = p.ButtonMap;
    var axes = builder.StandardAxes(0,0,0,0,0,0);
    byte[] Report(DS4State raw)
    {
        var s = PadPackets.Map(raw, new() { GL = "B" });
        HMButton buttons = (s.Cross ? HMButton.A : 0) | (s.Circle ? HMButton.B : 0)
                         | (s.Square ? HMButton.X : 0) | (s.Triangle ? HMButton.Y : 0);
        return builder.BuildReport(axes, 0, (uint)buttons);
    }
    var neutral = Report(new());
    var a = Report(new() { Cross = true });
    var frames = new[] {neutral, a, Report(new(){Circle=true}), Report(new(){Square=true}),
                        Report(new(){Triangle=true})};
    if (frames.Select(f => Convert.ToHexString(f)).Distinct().Count() != 5 ||
        !a.SequenceEqual(Report(new(){BLP=true})) || !neutral.SequenceEqual(Report(new())))
        throw new InvalidOperationException($"Button mapping failed for {id}");
    Console.WriteLine($"PASS {id}: distinct face buttons, GL -> south, release ({a.Length} bytes)");
}


return 0;
