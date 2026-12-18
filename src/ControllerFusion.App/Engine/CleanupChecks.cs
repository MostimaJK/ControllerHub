using System.IO;
namespace ControllerFusion.Engine;
internal static class CleanupChecks
{
    internal static async Task Run(Action<bool,string> check)
    {
        var reads=0;
        await using(var delayed=new VirtualOutput{CheckPresence=()=>++reads<3})
        {
            await delayed.VerifyMaestroRelease();
            check(reads==3,"HIDMaestro waits for Windows endpoint disappearance");
            delayed.CheckPresence=()=>true;
            try {await delayed.VerifyMaestroRelease();check(false,"busy endpoint incorrectly released");}
            catch(IOException){check(true,"HIDMaestro rejects a lingering device");}
        }
        await using(var engine=new ControllerEngine())
        {
            typeof(ControllerEngine).GetProperty(nameof(ControllerEngine.CleanupSucceeded))!.SetValue(engine,false);
            await engine.Run(new Preferences(),CancellationToken.None);
            check(engine.Status.Phase=="釋放未完成" && !engine.HasOutput && !engine.HasInput,"failed cleanup blocks a new connection before hardware access");
        }
        await using var retained=new VirtualOutput{CheckPresence=()=>true};
        try {await retained.RetryDetach();check(false,"busy endpoint");}catch(IOException){}
        check(retained.CanRetryDetach,"retry stays available while the endpoint is busy");
        retained.CheckPresence=()=>false;
        await retained.RetryDetach();
        check(!retained.CanRetryDetach,"manual retry verifies endpoint removal");
    }
}
