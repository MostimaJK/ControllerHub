using System.Diagnostics;

namespace ControllerFusion.Engine;

// Connection readiness needs a live stream; one cached USB report is insufficient.
internal sealed class InputReadiness
{
    readonly object gate=new();
    long first,last,count;
    TaskCompletionSource ready=NewSignal();
    static TaskCompletionSource NewSignal()=>new(TaskCreationOptions.RunContinuationsAsynchronously);
    public void Reset(){lock(gate){first=last=count=0;ready=NewSignal();}}
    public async Task WaitForStream(CancellationToken token)
    {
        Task signal;
        lock(gate)signal=ready.Task;
        // Recheck removal or cancellation even if no further reports arrive.
        try {await signal.WaitAsync(TimeSpan.FromMilliseconds(250),token);}
        catch(TimeoutException) { }
    }
    public void Observe(long timestamp)
    {
        lock(gate)
        {
            if(count==0 || timestamp<last || Stopwatch.GetElapsedTime(last,timestamp).TotalMilliseconds>150)
            {first=timestamp;count=0;if(ready.Task.IsCompleted)ready=NewSignal();}
            last=timestamp;count++;
            if(!ready.Task.IsCompleted && count>=8 && Stopwatch.GetElapsedTime(first,last).TotalMilliseconds>=200)ready.TrySetResult();
        }
    }
    public bool IsReady(long timestamp)
    {
        lock(gate)
        {
            if(count==0 || timestamp<last || Stopwatch.GetElapsedTime(last,timestamp).TotalMilliseconds>150)
            {
                if(ready.Task.IsCompleted)ready=NewSignal();
                return false;
            }
            return ready.Task.IsCompleted;
        }
    }
}
