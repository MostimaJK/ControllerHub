using DS4Windows;
namespace ControllerFusion.Engine;
internal sealed class InputPacketMapper
{
    readonly DS4State mapped=new();
    readonly int[] remap=new int[8];
    Preferences? snapshot;
    bool direct;

    // ControllerEngine.Update atomically replaces its immutable preferences snapshot.
    // The input thread owns this mapper and never exposes its scratch state.
    internal int Write(DS4State raw,Preferences preferences,string mode,Span<byte> destination)
    {
        if(!ReferenceEquals(snapshot,preferences))
        {
            bool identity=true;
            for(int i=0;i<8;i++)
            {
                remap[i]=preferences.ButtonMap.GetValueOrDefault(preferences.Controller+"/"+i,i);
                identity &= remap[i]==i;
            }
            direct=identity && preferences.DeadZone==0 && StickCenter.Center(preferences)==default;
            snapshot=preferences;
        }
        int length=PadPackets.PacketLength(mode);
        var bytes=destination[..length];
        if(direct && !raw.BLP && !raw.BRP && !raw.Switch2RawInputStatus.CButton)
        {
            var motion=length==20 || !preferences.MotionEnabled?null:MotionPipeline.Map(raw.Motion,preferences);
            PadPackets.EncodeCore(raw,mode,bytes,motion);
        }
        else PadPackets.EncodeInto(PadPackets.MapCore(raw,preferences,mapped,remap),mode,bytes);
        return length;
    }
}
