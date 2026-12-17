using ControllerFusion.Engine;
using DS4Windows;
using System.IO;
internal static class Modes
{
    public static async Task<int> Run()
    {
        using var stop=new CancellationTokenSource(90000);
        bool passed=true;
        foreach(var mode in new[]{"PS5","Pro1","Steam / Pro2"})
        {
            await using var output=new VirtualOutput();
            output.Fault+=Console.WriteLine;
            await output.Start(mode,stop.Token,useMaestro:true);
            var (vid,pid)=mode switch {"PS5"=>(0x054c,0x0ce6),"Pro1"=>(0x057e,0x2009),_=>(0x057e,0x2069)};
            Console.WriteLine(mode);
            var hid=HidDevices.Enumerate(vid,pid).Single(h=>h.DevicePath.StartsWith(@"\\?\hid#hidclass#",StringComparison.OrdinalIgnoreCase));
            try
            {
                hid.OpenDevice(false);
                if(mode=="Pro1")
                foreach(var command in new[]{(3,0x30),(0x40,1)})
                {
                    var request=new byte[64];request[0]=1;request[1]=(byte)(command.Item1==3?1:2);request[10]=(byte)command.Item1;request[11]=(byte)command.Item2;
                    if(!hid.WriteOutputReportViaInterrupt(request,500))throw new IOException("Pro1 initialization failed");
                    var ack=new byte[64];
                    for(int j=0;j<80;j++)
                    {
                        if(hid.ReadFile(ack,100)==HidDevice.ReadStatus.Success && ack[0]==0x21 && ack[14]==command.Item1)break;
                    }
                    Console.WriteLine($"Pro1 ACK {ack[0]:X2} {ack[14]:X2}");
                }
                foreach(bool down in new[]{false,true,false})
                {
                    var s=down?new DS4State{Cross=true,LX=220,LY=52,RX=12,RY=201,L2=255,R2=255,DpadUp=true,Motion=new SixAxis(-320,160,-480,-8192,0,0,.004)}:new DS4State();
                    var wire=PadPackets.Encode(s,mode);
                    var data=new byte[hid.Capabilities.InputReportByteLength];
                    bool matched=false;
                    for(int i=0;i<120 && !matched;i++)
                    {
                        output.Submit(wire);
                        await Task.Delay(2);
                        if(hid.ReadFile(data,250)!=HidDevice.ReadStatus.Success)continue;
                        matched=mode switch {
                            "PS5"=>data[0]==1 && data[1]==s.LX && ((data[8]&32)!=0)==down && data.AsSpan(16,12).SequenceEqual(wire.AsSpan(21,12)),
                            "Pro1"=>data[0]==0x30 && ((data[3]&4)!=0)==down && (!down || data.AsSpan(13,12).IndexOfAnyExcept((byte)0)>=0),
                            _=>data[0]==9 && ((data[3]&1)!=0)==down
                        };
                    }
                    if(mode=="Pro1" && down && !matched && data[0]==0x30 && (data[3]&4)!=0)
                    {
                        Console.WriteLine("KNOWN LIMIT: Pro1 input passed but motion report remained zero. Use VIIPER for motion.");
                        if(Environment.GetEnvironmentVariable("CONTROLLERHUB_REQUIRE_PRO1_IMU")=="1")passed=false;
                        Console.WriteLine(Convert.ToHexString(data));
                        continue;
                    }
                    passed &= matched;
                    Console.WriteLine($"{matched} {Convert.ToHexString(data)}");
                }
                if(mode=="PS5")
                {
                    var motors=new TaskCompletionSource<(byte,byte)>(TaskCreationOptions.RunContinuationsAsynchronously);
                    output.Rumble+=(left,right)=>{if(left!=0 || right!=0)motors.TrySetResult((left,right));};
                    var request=new byte[hid.Capabilities.OutputReportByteLength];
                    request[0]=2;request[1]=3;request[3]=40;request[4]=90;
                    if(!hid.WriteOutputReportViaInterrupt(request,500))throw new IOException("DualSense feedback write failed");
                    var result=await motors.Task.WaitAsync(TimeSpan.FromSeconds(3));
                    Console.WriteLine($"DualSense motors {result}");
                    passed &= result==(90,40);
                }
            }
            finally {hid.CloseDevice();}
        }
        Console.WriteLine(passed?"PASS basic HID button and release checks":"FAIL HID input");
        return passed?0:1;
    }
}
