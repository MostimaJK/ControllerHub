using DS4Windows;
using Windows.Gaming.Input;
using System.Diagnostics;
using System.IO;
using ControllerFusion.Input;
namespace ControllerFusion.Engine;

public static class PadCatalog
{
    public const string DS4="PS4 DualShock 4", Pro="Switch Pro", Edge="DualSense Edge",
        Xbox="Xbox", Eight="8BitDo", Generic="Windows Gamepad";
    public static readonly string[] Models=["Switch 2 Pro","PS5 DualSense",Edge,DS4,Pro,Xbox,Eight,Generic];
    public static bool WindowsPad(string name)=>name is Xbox or Eight or Generic;
    public static string Model(int vid,int pid)=> (vid,pid) switch
    {
        (0x054c,0x05c4 or 0x09cc or 0x0ba0)=>DS4,
        (0x054c,0x0ce6)=>"PS5 DualSense",
        (0x054c,0x0df2)=>Edge,
        (0x057e,0x2009)=>Pro,
        (0x057e,0x2069)=>"Switch 2 Pro",
        (0x045e,_)=>Xbox,(0x2dc8,_)=>Eight,_=>Generic
    };
    public static string Driver(string model)=>model switch
    {
        "Switch 2 Pro"=>"Switch2Pro",DS4=>"DS4",Pro=>"SwitchPro",Edge=>"DualSenseEdge",_=>"DualSense"
    };
    internal sealed record Source(string Model,string Transport,Gamepad? Pad);
    internal static List<Source> Scan()
    {
        var result=new List<Source>();
        foreach(var pad in Gamepad.Gamepads)
        {
            var raw=RawGameController.FromGameController(pad);
            if(raw==null || raw.DisplayName.Contains("Virtual",StringComparison.OrdinalIgnoreCase))continue;
            var model=Model(raw.HardwareVendorId,raw.HardwareProductId);
            if(!WindowsPad(model))continue;
            result.Add(new(model,raw.IsWireless?"藍牙":"USB 有線",pad));
        }
        {
            foreach(var h in HidDevices.Enumerate(new[]{0x054c,0x057e},0x05c4,0x09cc,0x0ba0,0x0ce6,0x0df2,0x2009,0x2069))
            {
                try
                {
                    int vid=h.Attributes.VendorId,pid=h.Attributes.ProductId;
                    var path=h.DevicePath;
                    if((!path.Contains("vid_",StringComparison.OrdinalIgnoreCase) && !path.Contains("vid&",StringComparison.OrdinalIgnoreCase)) || FusionInput.IsUsbipDevice(path))continue;
                    var transport=path.Contains("vid&",StringComparison.OrdinalIgnoreCase) || path.Contains("00001124",StringComparison.OrdinalIgnoreCase) ||
                        h.Capabilities.InputReportByteLength is 78 or 362 ? "藍牙":"USB 有線";
                    if(!result.Any(x=>x.Model==Model(vid,pid) && x.Transport==transport))result.Add(new(Model(vid,pid),transport,null));
                }
                finally {h.CloseDevice();}
            }
        }
        return result;
    }
    internal static DS4State Convert(GamepadReading r)
    {
        bool Has(GamepadButtons b)=>(r.Buttons&b)!=0;
        static byte Axis(double n)=>(byte)Math.Clamp(Math.Round(128+n*(n<0?128:127)),0,255);
        return new DS4State {
            Cross=Has(GamepadButtons.A), Circle=Has(GamepadButtons.B), Square=Has(GamepadButtons.X),Triangle=Has(GamepadButtons.Y),
            DpadUp=Has(GamepadButtons.DPadUp),DpadDown=Has(GamepadButtons.DPadDown),DpadLeft=Has(GamepadButtons.DPadLeft),DpadRight=Has(GamepadButtons.DPadRight),
            L1=Has(GamepadButtons.LeftShoulder),R1=Has(GamepadButtons.RightShoulder),
            L3=Has(GamepadButtons.LeftThumbstick),R3=Has(GamepadButtons.RightThumbstick),
            Share=Has(GamepadButtons.View),Options=Has(GamepadButtons.Menu),
            LX=Axis(r.LeftThumbstickX),LY=Axis(-r.LeftThumbstickY),RX=Axis(r.RightThumbstickX),RY=Axis(-r.RightThumbstickY),
            L2=(byte)Math.Round(r.LeftTrigger*255),R2=(byte)Math.Round(r.RightTrigger*255),
            L2Btn=r.LeftTrigger>.5,R2Btn=r.RightTrigger>.5
        };
    }
}
