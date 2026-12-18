using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ControllerFusion.Engine;

// One overlapped write at a time. A tagged event suppresses completion-port
// dispatch for this operation only. The OS owns both buffers until completion.
internal sealed class PipeFrameWriter : IDisposable
{
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool WriteFile(SafePipeHandle pipe,IntPtr bytes,int length,IntPtr written,IntPtr operation);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetOverlappedResult(SafePipeHandle pipe,IntPtr operation,out int written,bool wait);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool CancelIoEx(SafePipeHandle pipe,IntPtr operation);

    readonly EventWaitHandle signal=new(false,EventResetMode.ManualReset);
    readonly SafePipeHandle pipe;
    readonly IntPtr operation;
    readonly IntPtr data;
    readonly int size;
    public PipeFrameWriter(SafePipeHandle pipe,int length)
    {
        this.pipe=pipe;
        size=length;
        int header=Marshal.SizeOf<NativeOverlapped>();
        operation=Marshal.AllocHGlobal(header+size);
        data=operation+header;
    }
    public Task Send(byte[] frame,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if(frame.Length!=size)throw new ArgumentException(nameof(frame));
        Marshal.Copy(frame,0,data,size);
        // OVERLAPPED contains two pointer-sized status words, the offset and hEvent.
        Marshal.WriteIntPtr(operation,0,IntPtr.Zero);
        Marshal.WriteIntPtr(operation,IntPtr.Size,IntPtr.Zero);
        Marshal.WriteInt64(operation,2*IntPtr.Size,0);
        Marshal.WriteIntPtr(operation,2*IntPtr.Size+8,signal.SafeWaitHandle.DangerousGetHandle() | 1);
        if(WriteFile(pipe,data,size,IntPtr.Zero,operation))
        {
            Verify(false,token);
            return Task.CompletedTask;
        }
        int error=Marshal.GetLastWin32Error();
        if(error!=997)throw new IOException("Pipe write failed",new Win32Exception(error));
        return Task.Run(()=>{
            using var cancel=token.Register(()=>CancelIoEx(pipe,operation));
            Verify(true,token);
        });
    }
    void Verify(bool wait,CancellationToken token)
    {
        if(!GetOverlappedResult(pipe,operation,out int written,wait))
        {
            int error=Marshal.GetLastWin32Error();
            token.ThrowIfCancellationRequested();
            throw new IOException("Pipe completion failed",new Win32Exception(error));
        }
        if(written!=size)throw new IOException("Incomplete controller frame");
    }
    public void Dispose()
    {
        Marshal.FreeHGlobal(operation);
        signal.Dispose();
    }
}
