using System.Diagnostics;

namespace ControllerFusion.Engine;

public static class Processes
{
    public static void Open(string path) => Process.Start(new ProcessStartInfo(path) { UseShellExecute=true });
}
