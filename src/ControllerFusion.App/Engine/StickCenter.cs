using DS4Windows;
namespace ControllerFusion.Engine;

public readonly record struct StickCenter(double LX,double LY,double RX,double RY)
{
    public double Peak=>Math.Max(Math.Max(Math.Abs(LX),Math.Abs(LY)),Math.Max(Math.Abs(RX),Math.Abs(RY)));
    public static StickCenter Read(DS4State s)
    {
        var h=s.Switch2RawInputStatus;
        static double Axis(int a)=>a<0?a/32768d:a/32767d;
        static double Byte(int a)=>(a-128)/(a<128?128d:127d);
        return h.IsValid ? new(Axis(h.LeftStickX),Axis(h.LeftStickY),Axis(h.RightStickX),Axis(h.RightStickY))
            : new(Byte(s.LX),Byte(s.LY),Byte(s.RX),Byte(s.RY));
    }

    static (double,double) Adjust(double x,double y,double cx,double cy,double dead)
    {
        x=(x-cx)/(1-(x>=cx?cx:-cx));
        y=(y-cy)/(1-(y>=cy?cy:-cy));
        var radius=Math.Sqrt(x*x+y*y);
        if(radius<=dead)return (0,0);
        double gain=(radius-dead)/(radius*(1-dead));
        return (Math.Clamp(x*gain,-1,1),Math.Clamp(y*gain,-1,1));
    }
    internal static StickCenter Center(Preferences p)=>p.Controller switch {
        "Switch 2 Pro"=>p.SwitchCenter,"PS5 DualSense"=>p.SonyCenter,_=>p.ExtraCenters.GetValueOrDefault(p.Controller)};
    public StickCenter Correct(Preferences p)
    {
        var c=Center(p);
        var l=Adjust(LX,LY,c.LX,c.LY,p.DeadZone/100);
        var r=Adjust(RX,RY,c.RX,c.RY,p.DeadZone/100);
        return new(l.Item1,l.Item2,r.Item1,r.Item2);
    }
    public static void Apply(DS4State state,Preferences p)
    {
        if(p.DeadZone==0 && (Center(p))==default)return;
        var v=Read(state).Correct(p);
        static byte Byte(double a)=>(byte)Math.Round(128+a*(a<0?128:127));
        static short Axis(double a)=>(short)Math.Round(a*(a<0?32768:32767));
        state.LX=Byte(v.LX);state.LY=Byte(v.LY);state.RX=Byte(v.RX);state.RY=Byte(v.RY);
        ref var h=ref state.Switch2RawInputStatus;
        if(!h.IsValid)return;
        h.LeftStickX=Axis(v.LX);h.LeftStickY=Axis(v.LY);
        h.RightStickX=Axis(v.RX);h.RightStickY=Axis(v.RY);
    }
}
