using System.Diagnostics;
using System.IO;
namespace ControllerFusion.Engine;

public sealed class VirtualOutput : IAsyncDisposable
{
    CancellationTokenSource? lifetime;
    Task? reader,writer;
    readonly RealtimeFrameBuffer frames=new();
    long maximumWriteTicks,writeTimeouts;
    internal long WaitingWakeups;
    public object PipelineStatistics=>new {Buffer=frames.Snapshot(),SubmissionMilliseconds=Submission.Read(),Written=Interlocked.Read(ref Written),WriteTimeouts=Interlocked.Read(ref writeTimeouts),WaitingWakeups=Interlocked.Read(ref WaitingWakeups),MaximumWriteMilliseconds=Interlocked.Read(ref maximumWriteTicks)*1000d/Stopwatch.Frequency};
    public event Action<byte,byte>? Rumble;
    public Func<byte[],bool>? AdvancedFeedback { get; set; }
    public event Action<string>? Fault;
    public long Written;
    int disposed,failed,ready;
    public bool Ready { get=>Volatile.Read(ref ready)!=0;private set=>Volatile.Write(ref ready,value?1:0); }
    public VirtualOutput() { }
    internal VirtualOutput(bool undrainedDiagnostic,bool directWake=false) {Ready=undrainedDiagnostic;if(directWake)frames.EnableDirectWake();}
    void FailOnce(string message)
    {
        if(Interlocked.Exchange(ref failed,1)!=0)return;
        Ready=false;frames.Complete();
        _=Task.Run(()=> {try {Fault?.Invoke(message);}finally {try {lifetime?.Cancel();}catch(ObjectDisposedException){}}});
    }
    public string Mode { get; private set; }="Xbox";
    public uint[] PriorXbox { get; private set; }=Array.Empty<uint>();

    MaestroOutput? maestro;
    internal readonly TimingWindow Submission=new();
    internal double QueueMs=>frames.LastDelay;
    internal string? MaestroPath {get;private set;}
    public async Task Start(string mode,CancellationToken token,bool installApproved=false)
    {
        Mode=mode;
        if(mode=="Xbox")PriorXbox=XInputEndpoint.Connected();
        var before=mode=="Xbox"?null:VirtualHidEndpoint.Paths(mode);
        maestro=new MaestroOutput(mode);
        await maestro.Start(token,installApproved);
        if(before!=null)
        {
            for(int n=0;n<40;n++)
            {
                var added=VirtualHidEndpoint.Paths(mode).Except(before,StringComparer.OrdinalIgnoreCase).ToArray();
                if(added.Length==1){MaestroPath=added[0];break;}
                if(added.Length>1)throw new IOException("Ambiguous HIDMaestro endpoint");
                await Task.Delay(50,token);
            }
            if(MaestroPath==null)throw new IOException("HIDMaestro endpoint unavailable: "+mode);
        }
        lifetime=CancellationTokenSource.CreateLinkedTokenSource(token);
        var ct=lifetime.Token;
        frames.EnableDirectWake();
        writer=RunWriter(maestro.Write,ct);
        reader=Task.Run(async ()=>{
            try {await maestro.Read(frame=>{
                if(AdvancedFeedback?.Invoke(frame)!=true && DecodeFeedback(mode,frame) is {} m) Rumble?.Invoke(m.Large,m.Small);
            },ct);}
            catch(Exception ex) {if(!ct.IsCancellationRequested) FailOnce("HIDMaestro: "+ex.Message);}
        });
        Ready=Volatile.Read(ref failed)==0;
    }
    public bool Submit(ReadOnlySpan<byte> frame,long? receivedTimestamp=null)
    {
        if(!Ready) return false;
        if(frames.TryWrite(frame,Mode,receivedTimestamp)) return true;
        // Do not silently drop press/release edges under backpressure.
        FailOnce("虛擬輸出佇列壅塞，已停止本次連接，避免遺失放開按鍵的事件。");
        return false;
    }
    internal bool TryReadPendingFrame(out byte[] frame) => frames.TryRead(out frame!);
    internal async Task RunWriter(Func<byte[],CancellationToken,Task> send,CancellationToken token)
    {
        var frame=new byte[PadPackets.PacketLength(Mode)];
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        try
        {
            while(!token.IsCancellationRequested && !frames.Completed)
            {
                if(frames.TryReadInto(frame,out _) || frames.TrySafetyNeutralInto(frame,out _))
                {
                    deadline.CancelAfter(100);
                    long began=Stopwatch.GetTimestamp();
                    try {await send(frame,deadline.Token).ConfigureAwait(false);}
                    catch(OperationCanceledException) when(!token.IsCancellationRequested)
                    {Interlocked.Increment(ref writeTimeouts);throw new IOException("虛擬輸出寫入逾時，已停止連接以免重播舊按鍵。");}
                    long finished=Stopwatch.GetTimestamp();
                    deadline.CancelAfter(Timeout.Infinite);
                    if(deadline.IsCancellationRequested && !token.IsCancellationRequested)
                    {Interlocked.Increment(ref writeTimeouts);throw new IOException("虛擬輸出寫入逾時，已停止連接以免重播舊按鍵。");}
                    if(frames.DequeuedTimestamp>0)Submission.Record(Stopwatch.GetElapsedTime(frames.DequeuedTimestamp,finished).TotalMilliseconds);
                    // Only this writer updates the maximum.
                    if(finished-began>maximumWriteTicks)Interlocked.Exchange(ref maximumWriteTicks,finished-began);
                    Interlocked.Increment(ref Written);
                }
                else {await frames.WaitAsync(token).ConfigureAwait(false);Interlocked.Increment(ref WaitingWakeups);}
            }
        }
        catch(OperationCanceledException) when(token.IsCancellationRequested) { }
        catch(Exception e) { FailOnce("虛擬輸出中斷："+e.Message); }
    }
    public static (byte Large,byte Small)? DecodeFeedback(string mode,byte[] f)
    {
        if(mode=="Xbox" && f.Length==2) return (f[0],f[1]);
        if(mode=="PS5" && f.Length==388)
        {
            int len=f[1]|f[2]<<8;
            if(len>384 || len<5 || f[0]!=1 || f[4]!=2) return null; // Audio haptics is a separate capability.
            bool ordinary=(f[5]&3)!=0 || (len>39 && (f[43]&4)!=0);
            return ordinary ? (f[8],f[7]) : null;
        }
        if(mode=="Pro1" && f.Length==10 && (f[8]&1)!=0)
            return (SwitchAmplitude(f.AsSpan(0,4)),SwitchAmplitude(f.AsSpan(4,4)));
        if(mode=="Steam / Pro2" && f.Length==34 && (f[32]&1)!=0)
            return (Pro2Amplitude(f.AsSpan(0,16)),Pro2Amplitude(f.AsSpan(16,16)));
        return null;
    }
    // Ordinary motor approximation only. Native HD waveforms are not forwarded.
    static byte SwitchAmplitude(ReadOnlySpan<byte> f)
    {
        int high=f[1]>>1,low=f[3]>=64?(f[3]-64)*2+(f[2]>>7):0;
        int code=Math.Max(high,low);
        double level=code==0?0:code<16?Math.Pow(2,(code-16)/4.0)*.117:code<32?Math.Pow(2,(code-32)/16.0)*.225:Math.Pow(2,(code-32)/32.0)*.225;
        return (byte)Math.Clamp((int)Math.Round(level*255),0,255);
    }
    static byte Pro2Amplitude(ReadOnlySpan<byte> f)
    {
        if((f[0]&0xf0)!=0x50) return 0;
        ulong max=0;
        for(int j=0;j<3;j++) { ulong bits=0; for(int k=0;k<5;k++) bits|=(ulong)f[1+j*5+k]<<(8*k); max=Math.Max(max,Math.Max((bits>>10)&1023,(bits>>30)&1023)); }
        return (byte)(max*255/1023);
    }
    internal uint? ConfirmedXbox {get;set;}
    internal Func<bool>? CheckPresence;
    internal async Task VerifyMaestroRelease()
    {
        for(int attempt=0;attempt<12;attempt++)
        {
            bool present=CheckPresence?.Invoke() ?? (ConfirmedXbox is uint slot ? XInputEndpoint.Read(slot)!=null :
                MaestroPath!=null && VirtualHidEndpoint.Paths(Mode).Contains(MaestroPath,StringComparer.OrdinalIgnoreCase));
            if(!present){CanRetryDetach=false;return;}
            await Task.Delay(100).ConfigureAwait(false);
        }
        CanRetryDetach=true;
        throw new IOException("虛擬輸出尚未完成釋放。");
    }
    internal bool CanRetryDetach { get; private set; }
    internal Task RetryDetach()=>VerifyMaestroRelease();
    public async ValueTask DisposeAsync()
    {
        if(Interlocked.Exchange(ref disposed,1)!=0) return;
        Ready=false;
        frames.Complete();
        lifetime?.Cancel();
        foreach(var task in new[]{reader,writer}) if(task!=null) { try { await task; } catch { } }
        if(maestro!=null)
        {
            try
            {
                await maestro.DisposeAsync();
                CanRetryDetach=true;
                await VerifyMaestroRelease();
            }
            finally {lifetime?.Dispose();}
            return;
        }
    }
}
