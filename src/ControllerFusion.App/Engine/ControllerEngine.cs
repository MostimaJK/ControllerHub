using System.Diagnostics;
using System.IO;
using System.Threading.Channels;
using ControllerFusion.Input;
using DS4Windows;

namespace ControllerFusion.Engine;

public sealed record EngineStatus(string Phase,string Detail,bool InputReady=false,bool OutputReady=false);

public sealed class ControllerEngine : IAsyncDisposable
{
    readonly FusionInput input=new();
    readonly InputStatistics statistics=new();
    internal sealed record BleLink(double? IntervalMs,bool ThroughputAccepted);
    internal volatile BleLink? BluetoothLink;
    internal readonly TimingWindow Intervals=new();
    internal TimingWindow? Submission=>output?.Submission;
    int timingSession;
    internal int TimingSession=>Volatile.Read(ref timingSession);
    internal void ResetTiming(){Intervals.Clear();Submission?.Clear();Interlocked.Increment(ref timingSession);}
    readonly object mappingGate=new();
    readonly InputPacketMapper packetMapper=new();
    readonly InputReadiness readiness=new();
    public object InputStatistics => statistics.Snapshot();
    readonly SemaphoreSlim lifecycle=new(1,1);
    Task? startup;
    CancellationTokenSource? session;
    VirtualOutput? output;
    object? lastOutputStatistics;
    public object? OutputStatistics=>output?.PipelineStatistics ?? lastOutputStatistics;
    FusionFeedback? feedback;
    VirtualOutput? pendingDetach;
    bool pendingInput, requiresRestart;
    public bool CanRetryCleanup => !CleanupSucceeded && !requiresRestart && (pendingInput || pendingDetach!=null);
    public async Task RetryCleanup()
    {
        if(!await lifecycle.WaitAsync(0)) return;
        try
        {
            if(!CanRetryCleanup || session!=null) return;
            Set("正在中斷","正在停止震動並釋放虛擬手柄。");
            if(pendingInput)
            {
                await Task.Run(input.Stop);
                pendingInput=false;
            }
            if(pendingDetach!=null)
            {
                await pendingDetach.RetryDetach();
                pendingDetach=null;
            }
            CleanupSucceeded=true;
            Set("已停止","手柄已斷開，資源已釋放。");
        }
        catch(Exception ex)
        {
            Log?.Invoke(ex.ToString());
            Set("釋放未完成",ex.Message);
        }
        finally { lifecycle.Release(); }
    }
    public bool CleanupSucceeded { get; private set; }=true;
    public bool NativeHdAvailable => feedback?.NativeHdAvailable==true;
    public string ActiveTransport { get; private set; }="";
    public string HidingStatus {get;private set;}="尚未套用 HidHide";
    public object? HapticsStatistics=>feedback?.Statistics;
    public string HapticsStatus => feedback?.Status ?? "尚未連接進階回饋";
    Windows.Gaming.Input.Gamepad? windowsPad;
    int selectedSlot=-1;
    uint? xboxIndex;
    long lastReport,reportCount,windowStart=Stopwatch.GetTimestamp(),windowReports;
    long feedbackCount;
    int generation;
    string? lastFeedbackError; long lastFeedbackErrorAt;
    Preferences settings=new();
    public EngineStatus Status { get; private set; }=new("尚未連接","選擇手柄與連接方式。");
    public event Action<EngineStatus>? Changed;
    public event Action<string>? Log;
    public event Action<DS4State>? FrameReceived;
    string? fault;
    CancellationTokenSource? runCancellation;
    bool retryable,transportChanged;
    public DS4State? LastFrame { get; private set; }
    internal long LatestInputTimestamp=>Interlocked.Read(ref lastReport);
    public long Reports => Interlocked.Read(ref reportCount);
    public long FeedbackReports => Interlocked.Read(ref feedbackCount);
    public double? QueueMs=>output is {Ready:true,QueueMs:>=0} o?o.QueueMs:null;
    public double Hertz { get; private set; }
    public int Battery { get; private set; }=-1;
    public bool Charging { get; private set; }
    public XboxObservation? XboxState => xboxIndex.HasValue ? XInputEndpoint.Read(xboxIndex.Value) : null;
    public bool HasInput => selectedSlot>=0 && Stopwatch.GetElapsedTime(Interlocked.Read(ref lastReport)).TotalSeconds < 2;
    public bool HasOutput => output?.Ready==true && Status.OutputReady;
    public string BluetoothStatus => input.BluetoothStatus;
    public PairCandidate[] Candidates => startup?.IsCompletedSuccessfully==true ? input.Candidates().Where(c=>c.Model.Contains("Pro")).ToArray() : Array.Empty<PairCandidate>();
    public ControllerEngine()
    {
        input.Log+=s=>Log?.Invoke(s);
        input.TimedFrame+=OnFrame;
    }
    public void Update(Preferences p)
    {
        var previous=Volatile.Read(ref settings);Volatile.Write(ref settings,ProfileStore.Copy(p));
        if(previous.HdHaptics!=p.HdHaptics || previous.AdaptiveTriggers!=p.AdaptiveTriggers)
            _=Task.Run(()=>{var current=Volatile.Read(ref settings);feedback?.SetPolicy(current.HdHaptics,current.AdaptiveTriggers);});
    }
    void Set(string phase,string detail,bool hasInput=false,bool hasOutput=false)
    { Status=new(phase,detail,hasInput,hasOutput); Log?.Invoke(phase+"："+detail); Changed?.Invoke(Status); }
    internal Func<CancellationToken,Task<bool>>? ConfirmDriverSetup {get;set;}
    internal bool RememberedOnly {get;init;}
    public Task Run(Preferences p,CancellationToken external,bool inputOnly=false)=>Task.Run(()=>RunCore(p,external,inputOnly),external);
    async Task RunCore(Preferences p,CancellationToken external,bool inputOnly)
    {
        if(!CleanupSucceeded){Set("釋放未完成","上次連接資源尚未完整釋放，請重新啟動程式，讓復原流程完成後再連接。");return;}
        using var run=CancellationTokenSource.CreateLinkedTokenSource(external);
        runCancellation=run;
        Update(p);
        try
        {
            int switches=0;
            for(int attempt=0;;attempt++)
            {
                run.Token.ThrowIfCancellationRequested();
                p=ProfileStore.Copy(Volatile.Read(ref settings));
                if(p.AutoTransport && p.Controller is ("Switch 2 Pro" or "PS5 DualSense")) p.Transport=await Task.Run(()=>FusionInput.HasUsbDevice(p.Controller),run.Token)?"USB 有線":"藍牙";
                await RunOnce(p,run.Token,inputOnly);
                if(!retryable || run.IsCancellationRequested) break;
                var live=Volatile.Read(ref settings);
                if(transportChanged && live.AutoTransport && ++switches<=4) { attempt--; continue; }
                if(!live.AutoReconnect || attempt>=3) break;
                Set("等待重新連接",$"輸入中斷；準備第 {attempt+1}/3 次重試。可隨時取消。");
                await Task.Delay(TimeSpan.FromSeconds(Math.Min(8,(p.Transport=="藍牙"?1:2)<<attempt)),run.Token);
            }
        }
        catch(OperationCanceledException) {Set("已停止","自動連接已取消。");}
        finally { if(ReferenceEquals(runCancellation,run))runCancellation=null; }
    }
    async Task RunOnce(Preferences p,CancellationToken external,bool inputOnly)
    {
        await lifecycle.WaitAsync(external);
        if(!CleanupSucceeded)
        {
            lifecycle.Release();
            Set("釋放未完成","上次連接資源尚未完整釋放，請重新啟動程式，讓復原流程完成後再連接。");
            return;
        }
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(external);
        bool windows=PadCatalog.WindowsPad(p.Controller);
        Task? poll=null;
        Task<bool>? driverCheck=null;
        try
        {
            var connectClock=Stopwatch.StartNew();
            if(!inputOnly)
                driverCheck=Task.Run(MaestroOutput.Installed);
            session=linked;CleanupSucceeded=true;lastOutputStatistics=null;
            var token=linked.Token;
            Update(p); ActiveTransport=p.Transport; selectedSlot=-1; fault=null; retryable=false; transportChanged=false;
            Interlocked.Increment(ref generation);
            Interlocked.Exchange(ref reportCount,0); Interlocked.Exchange(ref feedbackCount,0);
            ResetTiming();statistics.Reset();readiness.Reset();
            windowReports=0; windowStart=Stopwatch.GetTimestamp(); Hertz=0; LastFrame=null; Battery=-1; Charging=false;
            Set("準備連接","啟動隔離的手柄輸入引擎。");
            if(windows)
            {
                Set("搜尋裝置",p.Controller);
                var matches=PadCatalog.Scan().Where(x=>x.Model==p.Controller && x.Pad!=null).ToArray();
                if(matches.Length!=1)
                {
                    retryable=matches.Length==0;
                    throw new IOException("請在 Windows 連接一支所選類型的手柄。");
                }
                var pad=windowsPad=matches[0].Pad!;
                ActiveTransport=matches[0].Transport;
                selectedSlot=100;
                poll=Task.Run(async ()=>{
                    try
                    {
                        using var tick=new PeriodicTimer(TimeSpan.FromMilliseconds(4));
                        do
                        {
                            var reading=pad.GetCurrentReading();
                            OnFrame(100,PadCatalog.Convert(reading),Stopwatch.GetTimestamp());
                        }while(await tick.WaitForNextTickAsync(token));
                    }
                    catch(OperationCanceledException) when(token.IsCancellationRequested){}
                    catch(Exception ex){Log?.Invoke(ex.Message);}
                });
                using var waitInput=CancellationTokenSource.CreateLinkedTokenSource(token);
                waitInput.CancelAfter(5000);
                while(!readiness.IsReady(Stopwatch.GetTimestamp()))
                {
                    if(poll.IsCompleted)throw new IOException("手柄已離線。");
                    await readiness.WaitForStream(waitInput.Token);
                }
            }
            else
            {
            input.Select(p.Controller,p.Transport);
            startup = Task.Run(()=>input.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ControllerFusion","Input")));
            await startup.WaitAsync(token);
            Log?.Invoke($"Input start: {connectClock.Elapsed.TotalMilliseconds:F1} ms");
            if(p.Controller=="Switch 2 Pro" && p.Transport=="藍牙") await Task.Run(input.PrepareBluetooth,token);
            Set("搜尋裝置",p.Transport=="藍牙" ? (p.Controller=="Switch 2 Pro"?"已關聯請短按 Home；只有首次配對才長按 SYNC。":"請先在 Windows 完成配對，已配對請按 PS 喚醒。") : p.Controller=="Switch 2 Pro"?"用 USB 資料線連接後，短按 Home 喚醒；不要按 SYNC。":"用 USB 資料線連接後，短按 PS 喚醒。");
            var wait=Stopwatch.StartNew();
            var lastScan=TimeSpan.FromSeconds(-3);
            bool paired=false;
            bool awaitingReconnect=false;
            var searchLimit=TimeSpan.FromSeconds(35);
            using var searchDeadline=CancellationTokenSource.CreateLinkedTokenSource(token);
            searchDeadline.CancelAfter(TimeSpan.FromSeconds(35));
            var searchToken=searchDeadline.Token;
            using var timeoutNotice=searchToken.Register(()=>
            {
                if(!token.IsCancellationRequested) Set("正在清理連線",awaitingReconnect?"等待重新廣播已逾時，正在釋放藍牙資源。":"搜尋期限已到，正在等待 Windows 釋放連線資源。");
            });
            try
            {
            while(true)
            {
                searchToken.ThrowIfCancellationRequested();

                var model=PadCatalog.Driver(p.Controller);
                var matches=input.Devices().Where(d=>d.Model==model && (d.Transport==p.Transport || p.AutoTransport && p.Controller is not ("Switch 2 Pro" or "PS5 DualSense"))).ToArray();
                if(matches.Length==0 && wait.Elapsed-lastScan>TimeSpan.FromSeconds(2))
                {
                    await Task.Run(input.Rescan,searchToken);lastScan=wait.Elapsed;
                    continue;
                }
                if(matches.Length>1) throw new IOException("找到多個同型號手柄，請暫時只保留一個，再連接。");
                if(matches.Length==1) { if(selectedSlot!=matches[0].Slot) { readiness.Reset(); Set("已找到手柄","正在等待有效輸入。"); }Volatile.Write(ref selectedSlot,matches[0].Slot); ActiveTransport=matches[0].Transport; Battery=matches[0].Battery; if(HasInput && readiness.IsReady(Stopwatch.GetTimestamp())) break; }
                if(matches.Length==0 && p.Controller=="Switch 2 Pro" && p.Transport=="藍牙" && !paired)
                {
                    var candidates=Candidates;
                    if(candidates.Length==1)
                    {
                        if(RememberedOnly && !candidates[0].Remembered)throw new IOException("No remembered controller");
                        paired=true;
                        Set(candidates[0].Remembered?"重新連線":"藍牙配對",candidates[0].Remembered?"正在連接已記住的 Switch 2 Pro。":"正在配對找到的 Switch 2 Pro。");
                        await input.Associate(candidates[0].Id,searchToken);
                        awaitingReconnect=true;
                        searchLimit=TimeSpan.FromMinutes(2);
                        wait.Restart(); lastScan=TimeSpan.FromSeconds(-3);
                        searchDeadline.CancelAfter(searchLimit);
                        Set("等待手柄重連","關聯指令已完成，等待有效輸入；若手柄已休眠，請按一下 Home 喚醒。");
                    }
                    else if(candidates.Length>1) throw new IOException("找到多個 Switch 2 Pro 配對候選，請只讓目標手柄進入同步模式。");
                }
                if(wait.Elapsed>searchLimit) throw new TimeoutException(awaitingReconnect?"關聯已完成，但未收到手柄重新廣播；請短按 Home 喚醒後重試。":"35 秒內未收到目標手柄的有效輸入。請確認連接方式、資料線或配對狀態，再重試。");
                if(matches.Length==1)await readiness.WaitForStream(searchToken);
                else await Task.Delay(75,searchToken);
            }
            }
            catch(OperationCanceledException) when(!token.IsCancellationRequested) { throw new TimeoutException(awaitingReconnect?"關聯已完成，但兩分鐘內未收到有效輸入；請按 Home 喚醒後重試。":"搜尋或配對超過 35 秒。請確認手柄已喚醒／進入配對模式。藍牙掃描："+BluetoothStatus); }
            searchDeadline.CancelAfter(Timeout.InfiniteTimeSpan);
            }
            Log?.Invoke($"Input ready: {connectClock.Elapsed.TotalMilliseconds:F1} ms");
            Set("輸入已就緒","已收到實體手柄報告；正在建立虛擬輸出。",true);
            if(!windows)
            {
            feedback=input.OpenFeedback(selectedSlot,p.Output);
            feedback.SetPolicy(p.HdHaptics,p.AdaptiveTriggers);
            try {feedback.ConfigureAudio(p.AudioHaptics,p.AudioGain,p.AudioReplace,p.AudioEndpointId);}catch(Exception e){Log?.Invoke(e.Message);}
            }
            if(!inputOnly)
            {
            var activeOutput=new VirtualOutput(); output=activeOutput;
            var activeFeedback=feedback;
            output.AdvancedFeedback=frame=> {
                if(!ReferenceEquals(output,activeOutput)) return true;
                var current=Volatile.Read(ref settings);
                try { bool handled=activeFeedback!=null && activeFeedback.Route(frame,(int)current.Rumble,current.AdaptiveTriggers,current.HdHaptics); if(handled) Interlocked.Increment(ref feedbackCount); return handled; }
                catch(Exception ex) { var now=Stopwatch.GetTimestamp(); if(lastFeedbackError!=ex.Message || Stopwatch.GetElapsedTime(lastFeedbackErrorAt,now).TotalSeconds>5) {lastFeedbackError=ex.Message;lastFeedbackErrorAt=now;Log?.Invoke("進階回饋："+ex.Message);} return true; }
            };
            output.Fault+=s=>{if(!ReferenceEquals(output,activeOutput))return;fault=s;Log?.Invoke(s);try {linked.Cancel();}catch(ObjectDisposedException){}};
            output.Rumble+=(large,small)=> { if(!ReferenceEquals(output,activeOutput)) return; Interlocked.Increment(ref feedbackCount); SendRumble(large,small); };
            bool firstUse=!await driverCheck!;
            if(firstUse)
            {
                token.ThrowIfCancellationRequested();
                var confirm=ConfirmDriverSetup;
                if(confirm==null)throw new IOException("未安裝 HIDMaestro，請到診斷與設定查看驅動。");
                if(!await confirm(token))throw new IOException("已取消安裝。可改用僅測試實體輸入。");
                token.ThrowIfCancellationRequested();
                Set("輸入已就緒","正在安裝 HIDMaestro 驅動，完成後會自動連接。",true);
            }
            Log?.Invoke(p.Output+" / HIDMaestro");
            await output.Start(p.Output,token,firstUse);
            var priorXbox=output.PriorXbox;
            if(p.Output=="Xbox")
            {
                for(int i=0;i<44;i++)
                {
                    var added=XInputEndpoint.Connected().Except(priorXbox).ToArray();
                    if(added.Length==1) {xboxIndex=added[0];output.ConfirmedXbox=xboxIndex;break;}
                    if(added.Length>1) throw new IOException("多個 Xbox 裝置同時到達，無法確認本次輸出；請重試。");
                    await Task.Delay(i<5?20:100,token);
                }
                if(xboxIndex==null) throw new IOException("虛擬 USB 已建立，但 XInput 沒有可用控制器槽位；請檢查其他 Xbox 手柄與驅動。");
            }
            if(p.Output!="Xbox")
            {
                var endpoint=await VirtualHidEndpoint.Wait(p.Output,token,output.MaestroPath);
                endpoint.CloseDevice();
            }
            if(!windows && p.HidePhysical) HidingStatus=input.ConfigureHiding(selectedSlot,true);
            Log?.Invoke($"Game ready: {connectClock.Elapsed.TotalMilliseconds:F1} ms");
            Set("遊戲輸出已就緒",$"{p.Controller} → {p.Output} · HIDMaestro",true,true);
            }
            else Set("輸入測試中","僅讀取實體手柄；可到震動頁測試普通震動。",true);
            long linkProbe=0;
            long transportProbe=Stopwatch.GetTimestamp();
            while(true)
            {
                await Task.Delay(250,token);
                if(!HasInput) {retryable=true;throw new IOException("實體輸入超過 2 秒沒有更新，已停止虛擬輸出。");}
                if(windows)
                {
                    if(!Windows.Gaming.Input.Gamepad.Gamepads.Contains(windowsPad!))
                    {retryable=true;throw new IOException("手柄已離線。");}
                    continue;
                }
                if(p.Controller=="Switch 2 Pro" && p.Transport=="藍牙" &&
                    (linkProbe==0 || Stopwatch.GetElapsedTime(linkProbe).TotalSeconds>=2))
                {
                    linkProbe=Stopwatch.GetTimestamp();
                    var interval=await Task.Run(input.ReadBleInterval,token);
                    BluetoothLink=new BleLink(interval,input.ThroughputAccepted);
                }
                if(p.Controller is ("Switch 2 Pro" or "PS5 DualSense") && p.Transport=="藍牙" && Volatile.Read(ref settings).AutoTransport && Stopwatch.GetElapsedTime(transportProbe).TotalSeconds>=2)
                {
                    transportProbe=Stopwatch.GetTimestamp();
                    if(await Task.Run(()=>FusionInput.HasUsbDevice(p.Controller),token)) {transportChanged=retryable=true;Set("切換 USB","正在停止藍牙來源並切換至 USB。");break;}
                }
                var device=input.Devices().FirstOrDefault(d=>d.Slot==selectedSlot);
                Battery=device?.Battery ?? -1; Charging=device?.Charging ?? false;
            }
        }
        catch(OperationCanceledException) { Set(fault==null?"已停止":"連接未完成",fault??"連接已取消，正在釋放虛擬手柄。",HasInput); }
        catch(Exception e) { if(e is TimeoutException)retryable=true; Set("連接未完成",e.Message,HasInput); }
        finally
        {
            if(poll!=null){linked.Cancel();await poll;}
            if(driverCheck!=null){try {await driverCheck;}catch(Exception ex){Log?.Invoke(ex.Message);}}
            var current=output; output=null;
            try
            {
                try { SendRumble(0,0); } catch(Exception ex) {CleanupSucceeded=false;requiresRestart=true;Log?.Invoke("停止震動："+ex.Message);}
                try {if(current!=null) await current.DisposeAsync();} catch(Exception ex) {CleanupSucceeded=false;if(current?.CanRetryDetach==true)pendingDetach=current;else requiresRestart=true;Log?.Invoke("虛擬輸出清理："+ex);} finally {if(current!=null)lastOutputStatistics=current.PipelineStatistics;}
                try {feedback?.Dispose();}
                catch(AggregateException ex) when(ex.Flatten().InnerExceptions.All(e=>e is DeferredFeedbackRetirementException))
                {Log?.Invoke("進階回饋停止已交由實體輸入生命週期完成。");}
                catch(Exception ex) {CleanupSucceeded=false;requiresRestart=true;Log?.Invoke("進階回饋清理："+ex.Message);} finally {feedback=null;}
                if(startup!=null) { try {await startup;} catch { } }
                windowsPad=null;
                try { if(!windows) await Task.Run(input.Stop); } catch(Exception ex) {CleanupSucceeded=false;pendingInput=true;retryable=false;Set("釋放未完成",ex.Message);}
            }
            finally
            {
                if(!CleanupSucceeded)retryable=false;
                BluetoothLink=null;
                selectedSlot=-1; xboxIndex=null; session=null; Battery=-1; Charging=false; Hertz=0; LastFrame=null;
                lifecycle.Release();
                Status=Status with { InputReady=false,OutputReady=false };
                if(CleanupSucceeded && Status.Phase=="已停止")
                    Status=Status with {Detail="手柄已斷開，資源已釋放。"};
                else if(!CleanupSucceeded && Status.Phase!="釋放未完成")
                    Status=new("釋放未完成","部分連接資源未完整釋放，請到診斷與設定查看記錄。");
                Log?.Invoke(CleanupSucceeded?"手柄已斷開，資源已釋放。":"釋放未完成");
                Changed?.Invoke(Status);
            }
        }
    }
    void OnFrame(int slot,DS4State state,long receivedTimestamp)
    {
        if(slot!=Volatile.Read(ref selectedSlot)) return;
        var now=Stopwatch.GetTimestamp(); readiness.Observe(now);statistics.Observe(now);Intervals.Input(receivedTimestamp); Interlocked.Exchange(ref lastReport,receivedTimestamp);
        Interlocked.Increment(ref reportCount); windowReports++;
        if(Stopwatch.GetElapsedTime(windowStart,now).TotalSeconds>=1) { Hertz=windowReports/Stopwatch.GetElapsedTime(windowStart,now).TotalSeconds; windowStart=now; windowReports=0; }
        LastFrame=state;
        var p=Volatile.Read(ref settings);
        var target=output;
        if(target!=null)
        {
            lock(mappingGate)
            {
                Span<byte> packet=stackalloc byte[33];
                int length=packetMapper.Write(state,p,target.Mode,packet);
                target.Submit(packet[..length],receivedTimestamp);
            }
        }
        try { FrameReceived?.Invoke(state); } catch { /* Diagnostics cannot break input delivery. */ }
    }
    void SendRumble(byte large,byte small)
    {
        double gain=Math.Clamp(Volatile.Read(ref settings).Rumble/100,0,1);
        if(windowsPad is {} pad)
        {
            try {pad.Vibration=new Windows.Gaming.Input.GamepadVibration{LeftMotor=large*gain/255,RightMotor=small*gain/255};}
            catch(Exception ex){Log?.Invoke(ex.Message);}
            return;
        }
        input.Rumble(Volatile.Read(ref selectedSlot),(byte)(large*gain),(byte)(small*gain));
    }
    public void RefreshHiding()
    {
        if(windowsPad!=null){HidingStatus="HidHide: Windows Gamepad";return;}
        var p=Volatile.Read(ref settings);
        HidingStatus=!HasOutput && p.HidePhysical?"請先建立虛擬輸出，再套用隱藏設定。":input.ConfigureHiding(selectedSlot,p.HidePhysical);
        Log?.Invoke(HidingStatus);
    }
    public async Task<string> RunBoundedAudioProbe()
    {
        var original=ProfileStore.Copy(Volatile.Read(ref settings));
        var probe=ProfileStore.Copy(original);probe.AudioHaptics=true;probe.AutoReconnect=false;
        try
        {
            Update(probe);await Task.Run(RefreshAudio);
            await TestAudio();await Task.Delay(200);
            return HapticsStatus;
        }
        finally {Update(original);await Task.Run(RefreshAudio);}
    }
    public async Task<string> TestMotionForwarding()
    {
        var current=output;
        if(!HasInput || !HasOutput || current?.Mode!="PS5" || !Volatile.Read(ref settings).MotionEnabled)
            throw new InvalidOperationException("請先啟用體感並連接 PS5 輸出模式。");
        using var token=CancellationTokenSource.CreateLinkedTokenSource(runCancellation?.Token??CancellationToken.None);
        token.CancelAfter(4000);
        var expected=new Queue<byte[]>();var gate=new object();
        void Capture(DS4State state)
        {
            if(!ReferenceEquals(output,current) || state.Motion==null)return;
            var wire=PadPackets.Encode(PadPackets.Map(state,Volatile.Read(ref settings)),"PS5");
            lock(gate){expected.Enqueue(wire.AsSpan(21,12).ToArray());while(expected.Count>128)expected.Dequeue();}
        }
        FrameReceived+=Capture;
        try
        {
            await Task.Delay(150,token.Token);
            HidDevice? hid=null;
            try
            {
                hid=await VirtualHidEndpoint.Wait("PS5",token.Token,current.MaestroPath);
                hid.OpenDevice(false);
                var data=new byte[hid.Capabilities.InputReportByteLength];int matched=0;
                while(matched<3)
                {
                    token.Token.ThrowIfCancellationRequested();
                    if(!ReferenceEquals(output,current))throw new IOException("體感測試時連接已改變。");
                    var result=await Task.Run(()=>hid.ReadFile(data,300),token.Token);
                    if(result!=HidDevice.ReadStatus.Success || data[0]!=1)continue;
                    bool match;lock(gate)match=expected.Any(sample=>data.AsSpan(16,12).SequenceEqual(sample));
                    if(match)matched++;
                }
                return "Windows 已讀回 3 份與實體來源相符的六軸資料。";
            }
            finally {hid?.CloseDevice();}
        }
        finally {FrameReceived-=Capture;}
    }

    public async Task TestAudio()
    {
        var p=Volatile.Read(ref settings);
        if(!HasInput || !p.AudioHaptics)throw new InvalidOperationException("請先連接手柄並啟用音訊轉震動。");
        using var token=CancellationTokenSource.CreateLinkedTokenSource(runCancellation?.Token??CancellationToken.None);
        token.CancelAfter(5000);
        await Task.Run(()=>FusionAudioTests.PlaySystemTone(p.AudioEndpointId,token.Token),token.Token);
    }
    public void TestHd()
    {
        if(!HasInput || feedback?.TestHd()!=true) throw new InvalidOperationException("請先連接 Switch 2 Pro；原生 HD 測試尚未獲得輸出通道。");
    }
    public async Task TestGameTriggers(int milliseconds=3000)
    {
        var current=output;
        if(!HasInput || !HasOutput || current?.Mode!="PS5" || feedback?.AdaptiveTriggersAvailable!=true || !Volatile.Read(ref settings).AdaptiveTriggers)
            throw new InvalidOperationException("請先連接 PS5 手柄及 PS5 輸出，並啟用自適應扳機。");
        using var token=CancellationTokenSource.CreateLinkedTokenSource(runCancellation?.Token??CancellationToken.None);
        token.CancelAfter(6500);
        HidDevice? hid=null;
        try
        {
            hid=await VirtualHidEndpoint.Wait("PS5",token.Token,current.MaestroPath);
            hid.OpenDevice(false);
            byte[] Packet(bool enabled) {var data=new byte[hid.Capabilities.OutputReportByteLength];var report=Input.FusionInput.CreateTriggerTestReport(enabled);report.AsSpan(0,Math.Min(report.Length,data.Length)).CopyTo(data);return data;}
            try
            {
                if(!await Task.Run(()=>hid.WriteOutputReportViaInterrupt(Packet(true),500),token.Token))throw new IOException("虛擬扳機指令未完成。");
                await Task.Delay(Math.Clamp(milliseconds,500,5000),token.Token);
            }
            finally {if(!await Task.Run(()=>hid.WriteOutputReportViaInterrupt(Packet(false),500)))throw new IOException("虛擬扳機解除指令未完成。");}
        }
        finally {hid?.CloseDevice();}
    }

    public async Task TestTriggers(int milliseconds=1500)
    {
        var target=feedback;
        if(!HasInput || target?.AdaptiveTriggersAvailable!=true) throw new InvalidOperationException("請先連接 PS5 DualSense。");
        using var token=CancellationTokenSource.CreateLinkedTokenSource(runCancellation?.Token??CancellationToken.None);
        token.CancelAfter(4500);
        try {await Task.Run(()=>target.SetTriggerPreview(true),token.Token);await Task.Delay(Math.Clamp(milliseconds,500,3000),token.Token);}
        finally {await Task.Run(()=>target.SetTriggerPreview(false));}
    }
    public void RefreshAudio() { var p=Volatile.Read(ref settings); feedback?.ConfigureAudio(p.AudioHaptics,p.AudioGain,p.AudioReplace,p.AudioEndpointId); }
    public async Task<(double Pitch,double Yaw,double Roll)> CalibrateMotion()
    {
        if(!HasInput) throw new InvalidOperationException("請先連接手柄。");
        var epoch=Volatile.Read(ref generation);
        var samples=new List<SixAxis>(); var gate=new object();
        void Capture(DS4State s) { if(s.Motion is {} m) lock(gate) samples.Add(m); }
        FrameReceived+=Capture;
        try { await Task.Delay(1800); }
        finally { FrameReceived-=Capture; }
        if(!HasInput || epoch!=Volatile.Read(ref generation)) throw new InvalidOperationException("校準時連接已改變，未套用。");
        lock(gate) return MotionPipeline.Calibrate(samples);
    }
    public async Task TestRumble()
    {
        if(!HasInput) throw new InvalidOperationException("請先連接實體手柄。");
        var epoch=Volatile.Read(ref generation);
        try { SendRumble(150,90); await Task.Delay(500); }
        finally { if(epoch==Volatile.Read(ref generation) && HasInput) SendRumble(0,0); }
    }
    public async Task TestGameRumble()
    {
        var index=xboxIndex;
        var activeOutput=output;
        if(index==null || !HasOutput) throw new InvalidOperationException("請先連接 Xbox 輸出模式。");
        try { XInputEndpoint.Rumble(index.Value,30000,15000); await Task.Delay(500); }
        finally { if(ReferenceEquals(output,activeOutput) && HasOutput) XInputEndpoint.Rumble(index.Value,0,0); }
    }
    public void Cancel()
    {
        try { Volatile.Read(ref runCancellation)?.Cancel(); Volatile.Read(ref session)?.Cancel(); }
        catch(ObjectDisposedException) { /* Completion won the cancellation race. */ }
    }
    public async ValueTask DisposeAsync()
    {
        Cancel();
        await lifecycle.WaitAsync();
        try { if(startup!=null) { try { await startup; } catch { } } try {await Task.Run(input.Dispose);} finally {await MaestroOutput.Shutdown();} }
        catch {CleanupSucceeded=false;throw;}
        finally { lifecycle.Release(); }
    }
}
