using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using HIDMaestro;

namespace ControllerFusion.Engine;

// Only fixed size controller frames cross the elevation boundary. The helper owns
// the device until EOF, including when the desktop process unexpectedly exits.
internal sealed class MaestroOutput(string mode) : IAsyncDisposable
{
    // The control pipe belongs to this desktop process. Each device gets fresh
    // input and feedback pipes, so late rumble cannot reach a later session.
    static readonly SemaphoreSlim gate=new(1,1);
    static NamedPipeServerStream? control;
    static Process? child;
    NamedPipeServerStream? pipe, feedback;
    PipeFrameWriter? frameWriter;
    bool ownsGate, ready;

    static NamedPipeServerStream Server(string id,PipeDirection direction) =>
        new(id,direction,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
    static NamedPipeClientStream Client(string id,PipeDirection direction) =>
        new(".",id,direction,PipeOptions.None,TokenImpersonationLevel.Identification);

    internal static bool Installed()
    {
        using var context=new HMContext(HMBackend.Umdf2);
        return context.IsDriverInstalled;
    }

    public async Task Start(CancellationToken token,bool installApproved)
    {
        if(!await gate.WaitAsync(0,token))throw new IOException("Virtual output already in use");
        ownsGate=true;
        if(installApproved || child==null || child.HasExited)
        {
            await StopHelper();
            await Launch(token,installApproved);
        }
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(20000);
        var id=Guid.NewGuid();
        var prefix="ControllerHub-"+id.ToString("N");
        pipe=Server(prefix,PipeDirection.Out);
        feedback=Server(prefix+"-feedback",PipeDirection.In);
        await control!.WriteAsync(new byte[]{(byte)Array.IndexOf(Modes,mode)},limit.Token);
        await control.WriteAsync(id.ToByteArray(),limit.Token);
        await Task.WhenAll(pipe.WaitForConnectionAsync(limit.Token),feedback.WaitForConnectionAsync(limit.Token));
        await Expect(1,limit.Token);
        ready=true;
        frameWriter=new PipeFrameWriter(pipe.SafePipeHandle,packet.Length);
    }

    static async Task Expect(byte expected,CancellationToken token)
    {
        var status=new byte[1];
        await control!.ReadExactlyAsync(status,token);
        if(status[0]!=expected)throw new IOException("HIDMaestro operation failed. Check the installed HIDMaestro driver.");
    }

    static async Task Launch(CancellationToken token,bool installApproved)
    {
        var name="ControllerHub-"+Guid.NewGuid().ToString("N");
        control=Server(name,PipeDirection.InOut);
        var host = Environment.ProcessPath!;
        var dotnet = Path.GetFileNameWithoutExtension(host).Equals("dotnet",StringComparison.OrdinalIgnoreCase);
        var app = typeof(MaestroOutput).Assembly.Location;
        // An elevated apphost may not inherit DOTNET_ROOT_X64. Reuse the
        // actual shared runtime's host, never a PATH lookup or a guessed SDK.
        if(!dotnet && !File.Exists(Path.Combine(AppContext.BaseDirectory,"coreclr.dll")))
        {
            var runtime=new DirectoryInfo(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory());
            var root=runtime.Parent?.Parent?.Parent;
            if(root!=null && runtime.Parent?.Name=="Microsoft.NETCore.App" && runtime.Parent.Parent?.Name=="shared")
            {
                string sharedHost=Path.Combine(root.FullName,"dotnet.exe");
                if(File.Exists(sharedHost)){host=sharedHost;dotnet=true;}
            }
        }
        var start = new ProcessStartInfo(dotnet ? host : Path.ChangeExtension(app,".exe"))
            { UseShellExecute=true, Verb="runas", WindowStyle=ProcessWindowStyle.Hidden };
        if(dotnet) start.ArgumentList.Add(app);
        start.ArgumentList.Add(installApproved?"--maestro-first-use":"--maestro-output");
        start.ArgumentList.Add(name);
        token.ThrowIfCancellationRequested();
        try { child = Process.Start(start) ?? throw new IOException("HIDMaestro failed to start"); }
        catch(System.ComponentModel.Win32Exception ex) when(ex.NativeErrorCode==1223)
        { throw new IOException("已取消管理員授權。可改用僅測試實體輸入。",ex); }
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(20000);
        var connect=control.WaitForConnectionAsync(limit.Token);
        if(await Task.WhenAny(connect,child.WaitForExitAsync(limit.Token))!=connect)
            throw new IOException("HIDMaestro helper exited before connecting");
        await connect;
        if(installApproved)
        {
            token.ThrowIfCancellationRequested();
            await control.WriteAsync(new byte[]{4},limit.Token);
            // Once Windows starts driver deployment, let it finish even if the user disconnects.
            using var setup=new CancellationTokenSource(TimeSpan.FromMinutes(2));
            var reply=new byte[1];
            await control.ReadExactlyAsync(reply,setup.Token);
            if(reply[0]!=3)throw new IOException("HIDMaestro 安裝未完成。請檢查 Windows 驅動政策，或至診斷與設定查看。");
            token.ThrowIfCancellationRequested();
        }
        else await Expect(3,limit.Token);
    }
    // The sender awaits each write, so one timestamped packet is sufficient.
    readonly byte[] packet=new byte[PadPackets.PacketLength(mode)+8];
    static readonly string[] Modes=["Xbox","PS5","Pro1","Steam / Pro2"];
    static readonly string[] Profiles=["xbox-360-wired","dualsense","switch-pro-usb","switch2-pro-controller"];
    public Task Write(byte[] frame,CancellationToken token)
    {
        frame.CopyTo(packet,0);
        BinaryPrimitives.WriteInt64LittleEndian(packet.AsSpan(frame.Length),Stopwatch.GetTimestamp());
        return frameWriter!.Send(packet,token);
    }
    public async Task Read(Action<byte[]> receive,CancellationToken token)
    {
        var motors=new byte[FeedbackSize(mode)];
        while(!token.IsCancellationRequested)
        {
            await feedback!.ReadExactlyAsync(motors,token);
            receive(motors);
        }
    }
    public async ValueTask DisposeAsync()
    {
        if(!ownsGate)return;
        ownsGate=false;
        try
        {
            frameWriter?.Dispose();
            pipe?.Dispose();
            feedback?.Dispose();
            if(!ready)
            {
                await StopHelper();
                return;
            }
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(15));
            try {await Expect(2,timeout.Token);}
            catch {await StopHelper();throw;}
        }
        finally {gate.Release();}
    }

    public static async Task Shutdown()
    {
        await gate.WaitAsync();
        try {await StopHelper();}
        finally {gate.Release();}
    }

    static async Task StopHelper()
    {
        control?.Dispose();
        control=null;
        using var process=child;
        child=null;
        if(process==null)return;
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
        if(process.ExitCode==2)throw new IOException("HIDMaestro cleanup failed");
    }

    internal static bool EnsureDriver(bool approved,Func<bool> installed,Action install)
    {
        if(installed())return true;
        if(!approved)return false;
        install();
        return installed();
    }

    public static int Serve(string name,bool firstUse=false)
    {
        if(!name.StartsWith("ControllerHub-",StringComparison.Ordinal) ||
            !Guid.TryParseExact(name[14..],"N",out _))return 1;
        using var commands=Client(name,PipeDirection.InOut);
        try
        {
            commands.Connect(5000);
            using var context=new HMContext(HMBackend.Umdf2);
            if(firstUse && commands.ReadByte()!=4)return 1;
            try
            {
                if(!EnsureDriver(firstUse,()=>context.IsDriverInstalled,()=>context.InstallDriver()))
                {commands.WriteByte(0);return 1;}
            }
            catch(Exception) when(firstUse){commands.WriteByte(0);return 1;}
            context.LoadDefaultProfiles();
            commands.WriteByte(3);
            var id=new byte[16];
            while(true)
            {
                int code=commands.ReadByte();
                if(code<0)return 0;
                if(code>=Modes.Length)return 1;
                try {commands.ReadExactly(id);}
                catch(EndOfStreamException){return 0;}
                var prefix="ControllerHub-"+new Guid(id).ToString("N");
                using var input=Client(prefix,PipeDirection.In);
                using var motors=Client(prefix+"-feedback",PipeDirection.Out);
                input.Connect(5000);
                motors.Connect(5000);
                RunDevice(context,commands,input,motors,code);
                commands.WriteByte(2); // Dispose completed before acknowledging.
            }
        }
        catch(Exception ex) {return ex is IOException ? 1 : 2;}
    }

    static void RunDevice(HMContext context,Stream commands,Stream input,Stream motors,int code)
    {
        using var device=context.CreateController(context.GetProfile(Profiles[code])!);
        var axes=HMGamepadStateHelpers.StandardAxes(device.Profile);
        commands.WriteByte(1);
        device.OutputReceived+=(_,packet)=>{
            var result=Feedback(code,packet);
            if(result==null)return;
            try {motors.Write(result);} catch(IOException){} catch(ObjectDisposedException){}
        };
        var pro1=new byte[48];
        var frame=new byte[PadPackets.PacketLength(Modes[code])+8];
        try
        {
            // A dedicated blocking reader avoids scheduling a thread-pool
            // continuation for each input. Rumble uses a separate handle.
            while(true)
            {
                input.ReadExactly(frame);
                var sent=BinaryPrimitives.ReadInt64LittleEndian(frame.AsSpan(frame.Length-8));
                if(Stopwatch.GetElapsedTime(sent).TotalMilliseconds>RealtimeFrameBuffer.MaximumAgeMilliseconds)
                    device.SubmitState(new HMGamepadState());
                else if(code==2)
                {
                    EncodePro1(frame,pro1);
                    device.SubmitRawReport(pro1);
                }
                else device.SubmitState(code==0?Decode(frame,axes):DecodeHid(code,frame,axes));
            }
        }
        catch(EndOfStreamException) { }
        finally {device.SubmitState(new HMGamepadState());}
    }

    static int FeedbackSize(string mode)=>mode switch {"Xbox"=>2,"PS5"=>388,"Pro1"=>10,_=>34};
    static byte[]? Feedback(int code,HMOutputPacket packet)
    {
        var data=packet.Data.Span;
        if(code==0)return packet.Source==HMOutputSource.XInput && data.Length>=4 ? data.Slice(2,2).ToArray():null;
        if(packet.Source!=HMOutputSource.HidOutput)return null;
        var wire=new byte[FeedbackSize(Modes[code])];
        if(code==1 && packet.ReportId==2 && data.Length>=4)
        {
            int n=Math.Min(62,data.Length);
            wire[0]=1;wire[1]=(byte)(n+1);wire[4]=2;data[..n].CopyTo(wire.AsSpan(5));
        }
        else if(code==2 && packet.ReportId is 1 or 0x10 && data.Length>=9)
        {
            data.Slice(1,8).CopyTo(wire);wire[8]=1;
        }
        else if(code==3 && packet.ReportId==0x10 && data.Length>=33)
        {
            data.Slice(1,32).CopyTo(wire);wire[32]=1;
        }
        else return null;
        return wire;
    }

    // HIDMaestro 2.4.2 switch-pro-usb state block. The profile owns the
    // stream clock and command handshake. All three IMU samples carry the
    // latest measurement; do not invent intermediate motion.
    static void EncodePro1(byte[] b,Span<byte> block)
    {
        uint keys=BinaryPrimitives.ReadUInt32LittleEndian(b);
        block[2]=(byte)(((keys>>2)&3)|((keys&3)<<2)|((keys&48)<<2));
        block[3]=(byte)(((keys>>14)&1)|((keys>>5)&6)|((keys>>12)&8)|((keys>>12)&48));
        block[4]=(byte)(((keys>>8)&1)|((keys>>10)&2)|((keys>>7)&4)|((keys>>7)&8)|((keys>>6)&192));
        for(int i=0;i<2;i++)
        {
            int x=512+(I(b,4+i*4)*3072+2047)/4095;
            int y=512+(I(b,6+i*4)*3072+2047)/4095;
            block[5+i*3]=(byte)x;
            block[6+i*3]=(byte)((x>>8)|(y<<4));
            block[7+i*3]=(byte)(y>>4);
        }
        b.AsSpan(12,6).CopyTo(block[12..]);
        for(int i=18;i<24;i+=2)
            BinaryPrimitives.WriteInt16LittleEndian(block[i..],(short)Math.Round(I(b,i)/16.384*(13371d/936)));
        block.Slice(12,12).CopyTo(block[24..]);
        block.Slice(12,12).CopyTo(block[36..]);
    }

    static short I(byte[] b,int i)=>BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(i));
    static HMGamepadState DecodeHid(int code,byte[] b,Dictionary<HMAxis,float> axes)
    {
        // Translate the existing mapped packet, including GL/GR/C and motion.
        var s=new HMGamepadState{Axes=axes};
        uint bits=BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(code==1?4:0));
        void Add(uint mask,HMButton key){if((bits&mask)!=0)s.Buttons|=key;}
        if(code==1)
        {
            axes[HMAxis.X]=(128+(sbyte)b[0])/255f; axes[HMAxis.Y]=(128+(sbyte)b[1])/255f;
            axes[HMAxis.Z]=(128+(sbyte)b[2])/255f; axes[HMAxis.Rz]=(128+(sbyte)b[3])/255f;
            axes[HMAxis.Rx]=b[9]/255f; axes[HMAxis.Ry]=b[10]/255f;
            Add(16,HMButton.X);Add(32,HMButton.A);Add(64,HMButton.B);Add(128,HMButton.Y);
            Add(256,HMButton.LeftBumper);Add(512,HMButton.RightBumper);
            Add(4096,HMButton.Back);Add(8192,HMButton.Start);Add(16384,HMButton.LeftStick);Add(32768,HMButton.RightStick);
            Add(65536,HMButton.Guide);Add(131072,HMButton.Touchpad);Add(262144,HMButton.Misc1);
            s.Hat=Hat(b[8]);
            s.TouchpadFinger0X=(ushort)I(b,11);s.TouchpadFinger0Y=(ushort)I(b,13);s.TouchpadFinger0Active=b[15]!=0;
            s.TouchpadFinger1X=(ushort)I(b,16);s.TouchpadFinger1Y=(ushort)I(b,18);s.TouchpadFinger1Active=b[20]!=0;s.TouchpadFinger1Id=1;
            s.GyroPitch=I(b,21);s.GyroYaw=I(b,23);s.GyroRoll=I(b,25);
            s.AccelX=I(b,27);s.AccelY=I(b,29);s.AccelZ=I(b,31);
            s.SensorTimestamp=unchecked((uint)(long)(Stopwatch.GetTimestamp()*(3000000d/Stopwatch.Frequency)));
            return s;
        }
        axes[HMAxis.X]=I(b,4)/4095f; axes[HMAxis.Y]=1-I(b,6)/4095f;
        axes[HMAxis.Rx]=I(b,8)/4095f;axes[HMAxis.Rz]=1-I(b,10)/4095f;
        s.Hat=Hat((int)(((bits>>11)&1)|((bits>>7)&2)|((bits>>8)&4)|((bits>>6)&8)));
        Add(1,HMButton.B);Add(2,HMButton.A);Add(4,HMButton.Y);Add(8,HMButton.X);
        Add(16,HMButton.RightBumper);Add(64,HMButton.Start);Add(128,HMButton.RightStick);
        Add(4096,HMButton.LeftBumper);Add(16384,HMButton.Back);Add(32768,HMButton.LeftStick);
        Add(65536,HMButton.Guide);Add(131072,HMButton.Share);Add(262144,HMButton.RightPaddle);
        Add(524288,HMButton.LeftPaddle);Add(1048576,HMButton.Misc1);
        axes[HMAxis.Z]=(bits&8192)!=0?1:0;axes[HMAxis.Ry]=(bits&32)!=0?1:0;
        return s;
    }

    static HMHat Hat(int bits)=>bits switch {1=>HMHat.North,9=>HMHat.NorthEast,8=>HMHat.East,
        10=>HMHat.SouthEast,2=>HMHat.South,6=>HMHat.SouthWest,4=>HMHat.West,5=>HMHat.NorthWest,_=>HMHat.None};

    internal static HMGamepadState Decode(ReadOnlySpan<byte> frame,Dictionary<HMAxis,float> axes)
    {
        int bits=BinaryPrimitives.ReadUInt16LittleEndian(frame);
        HMButton buttons=0;
        void Add(int mask,HMButton button){if((bits&mask)!=0)buttons|=button;}
        Add(16,HMButton.Start); Add(32,HMButton.Back); Add(64,HMButton.LeftStick);
        Add(128,HMButton.RightStick); Add(256,HMButton.LeftBumper); Add(512,HMButton.RightBumper);
        Add(1024,HMButton.Guide); Add(4096,HMButton.A); Add(8192,HMButton.B);
        Add(16384,HMButton.X); Add(32768,HMButton.Y);
        var hat=(bits&15) switch {1=>HMHat.North,9=>HMHat.NorthEast,8=>HMHat.East,
            10=>HMHat.SouthEast,2=>HMHat.South,6=>HMHat.SouthWest,4=>HMHat.West,
            5=>HMHat.NorthWest,_=>HMHat.None};
        static float Axis(ReadOnlySpan<byte> data)=>(BinaryPrimitives.ReadInt16LittleEndian(data)+32768)/65535f;
        axes[HMAxis.X]=Axis(frame[6..]); axes[HMAxis.Y]=1-Axis(frame[8..]);
        axes[HMAxis.Rx]=Axis(frame[10..]); axes[HMAxis.Ry]=1-Axis(frame[12..]);
        axes[HMAxis.Vx]=frame[4]/255f; axes[HMAxis.Vy]=frame[5]/255f;
        return new HMGamepadState{Buttons=buttons,Hat=hat,Axes=axes};
    }
}
