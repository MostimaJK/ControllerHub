using ControllerFusion.Engine;
using ControllerFusion.Input;
using System.Diagnostics;
using System.IO;
using System.Windows;
using DS4Windows;

internal static class ConnectionBench
{
    // Standalone WPF dispatcher for the input service. No pairing, hiding or profile writes.
    [STAThread]
    public static void Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        _ = Task.Run(async () =>
        {
            try { await Measure(args[0], args.Length > 1 ? int.Parse(args[1]) : 5); }
            catch (Exception ex) { Console.Error.WriteLine(ex); Environment.ExitCode = 1; }
            finally { _ = app.Dispatcher.BeginInvoke(new Action(app.Shutdown)); }
        });
        app.Run();
    }
    static async Task Measure(string directory, int count)
    {
        await using var engine = new ControllerEngine();
        var clock = new Stopwatch();
        var log = Path.Combine(directory, "physical.log");
        Directory.CreateDirectory(directory);
        using (File.Open(log, FileMode.CreateNew, FileAccess.Write)) { }
        engine.Log += s => { lock (log) File.AppendAllText(log, $"{clock.Elapsed.TotalMilliseconds:F2} {s}\n"); };
        Console.WriteLine("Cycle,InputReadyMs,GameReadyMs,Reports,ReleaseMs");
        for (int i = 1; i <= count; i++)
        {
            using var cancel = new CancellationTokenSource(45000);
            var options = new ControllerFusion.Preferences { Controller = "Switch 2 Pro", Transport = "USB 有線", Output = "Xbox", OutputEngine = "HIDMaestro", HidePhysical = false, AutoTransport = false, AutoProfiles = false, AutoReconnect = false, AudioHaptics = false };
            var ready = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
            double inputMs = 0;
            void Observe(EngineStatus status)
            {
                if (status.InputReady && inputMs == 0) inputMs = clock.Elapsed.TotalMilliseconds;
                if (status.OutputReady && engine.XboxState != null) ready.TrySetResult(clock.Elapsed.TotalMilliseconds);
            }
            engine.Changed += Observe;
            clock.Restart();
            var run = engine.Run(options, cancel.Token);
            var release = new Stopwatch();
            double ms;
            try
            {
                if (await Task.WhenAny(ready.Task, run) != ready.Task) throw new IOException(engine.Status.ToString());
                ms = await ready.Task;
                await Task.Delay(350);
                if (!engine.HasInput || engine.XboxState == null) throw new IOException("lost controller");
            }
            finally
            {
                release.Start(); cancel.Cancel(); await run; release.Stop(); engine.Changed -= Observe;
            }
            if (!engine.CleanupSucceeded) throw new IOException("Cleanup failed");
            Console.WriteLine(FormattableString.Invariant($"{i},{inputMs:F2},{ms:F2},{engine.Reports},{release.Elapsed.TotalMilliseconds:F2}"));
            await Task.Delay(500);
        }
    }
}
