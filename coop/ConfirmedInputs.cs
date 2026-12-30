using HarmonyLib;
using TF.EX.Domain.Models;
using TF.EX.Domain.Ports;
using TF.EX.Domain.Ports.TF;
using TF.EX.Domain.Services;
using TF.EX.Patchs.Engine;
using Input = TF.EX.Domain.Models.Input;

namespace QuiverCoop;

// GGRS can replay a network frame. Quest can only commit each paired sample once.
// The preview reserves the upper bits of TF.EX's integer arrow button for the
// sender's sequence number. A predicted repeat cannot introduce a new number.
internal static class ConfirmedInputs
{
    const int Window = 256;
    static readonly Dictionary<int,Input>[] pending = [new(),new()];
    static int sent, committed, cursor, rewinds, duplicates, stalls, catchup;
    static Microsoft.Xna.Framework.GameTime currentTime;
    static readonly long[] sampledAt = new long[Window+1];
    static readonly int[] queueMs = new int[1001];
    static int measured;
    static Input? submission;
    static Input[] deliver;
    static IInputService destination;
    internal static int Committed => committed;
    static int Percentile(double fraction)
    {
        int sum=0;
        for (int i=0;i<queueMs.Length;i++)
            if ((sum+=queueMs[i])>=measured*fraction) return i;
        return 1000;
    }
    static void Record(int sequence)
    {
        // Exclude the initial load. Measures local submission to paired game input only.
        if(sequence<=240) return;
        var elapsed=System.Diagnostics.Stopwatch.GetElapsedTime(sampledAt[sequence % sampledAt.Length]).TotalMilliseconds;
        queueMs[Math.Clamp((int)Math.Round(elapsed),0,1000)]++;
        measured++;
    }
    internal static string Stats => $"sent={sent} committed={committed} rewinds={rewinds} repeats={duplicates} stalls={stalls} catchup={catchup} queue_ms_p50={Percentile(.5)} queue_ms_p95={Percentile(.95)} n={measured}";

    internal static void Install(Harmony harmony)
    {
        harmony.Patch(AccessTools.Method(typeof(TowerFall.TFGame),"Update"),
            prefix:new HarmonyMethod(typeof(ConfirmedInputs),nameof(Clock)){priority=Priority.First});
        harmony.Patch(AccessTools.Method(typeof(TFGamePatch),"NetplayLogic"),
            prefix:new HarmonyMethod(typeof(ConfirmedInputs),nameof(Drive)));
        harmony.Patch(AccessTools.Method(typeof(NetplayManager),"AdvanceGameState"),
            prefix:new HarmonyMethod(typeof(ConfirmedInputs),nameof(Deliver)));
    }

    internal static void Reset()
    {
        measured=0;
        Array.Clear(queueMs);
        pending[0].Clear();
        pending[1].Clear();
        sent=committed=cursor=rewinds=duplicates=stalls=catchup=0;
        submission=null;
        deliver=null;
        destination=null;
    }

    static void Clock(Microsoft.Xna.Framework.GameTime __0) => currentTime=__0;

    // The TF.EX caller consumes its terminal request and advances the game.
    // We already read the native inputs while draining the transport requests.
    static bool Deliver()
    {
        if(deliver==null) return true;
        destination.UpdateCurrent(deliver);
        deliver=null;
        destination=null;
        return false;
    }

    static bool Drive(INetplayManager netplayManager,IInputService inputService,ref bool __result)
    {
        var m=netplayManager;
        if(!Campaign.Active || m.GetNetplayMode() is not (NetplayMode.Local or NetplayMode.Server)) return true;
        __result=false;
        try
        {
            if(deliver!=null || m.HaveRequestToHandle()) throw new InvalidOperationException("Unexpected pending TF.EX request.");
            if(!submission.HasValue)
            {
                var input=Campaign.ProbeInput(inputService.GetPolledInput());
                input.arrow_pressed=checked((sent+1)*2) | (input.arrow_pressed & 1);
                sampledAt[(sent+1)%sampledAt.Length]=System.Diagnostics.Stopwatch.GetTimestamp();
                submission=input;
                inputService.ResetPolledInput();
            }
            var status=m.AdvanceFrame(submission.Value);
            if(!status.IsOk)
            {
                var info=status.Info.AsString();
                if(info=="PredictionThreshold"){ stalls++; return false; }
                throw new InvalidOperationException("TF.EX input stopped: "+info);
            }
            m.UpdateNetplayRequests();
            int before=cursor;
            while(m.HaveRequestToHandle())
            {
                bool terminal=m.CanAdvanceFrame();
                var req=terminal ? NetplayRequest.AdvanceFrame : m.ConsumeNetplayRequest();
                switch(req)
                {
                    case NetplayRequest.SaveGameState:
                        // The only reversible state here is the transport cursor.
                        // Never rewind input ownership, queued packets or committed gameplay.
                        m.SaveGameState(BitConverter.GetBytes(cursor));
                        break;
                    case NetplayRequest.LoadGameState:
                        var state=m.LoadGameState();
                        if(state?.Length!=4) throw new InvalidDataException("Invalid local transport snapshot.");
                        cursor=BitConverter.ToInt32(state);
                        rewinds++;
                        break;
                    case NetplayRequest.AdvanceFrame:
                        m.AdvanceGameState();
                        cursor++;
                        var inputs=inputService.GetCurrentInputs();
                        if(inputs.Count<2) throw new InvalidDataException("TF.EX returned fewer than two inputs.");
                        for(int i=0;i<2;i++) Accept(i,inputs[i]);
                        if(!terminal) break;
                        if (cursor>before)
                        {
                            submission=null;
                            sent++;
                        }
                        else stalls++;
                        // Drain at most two extra pairs after a startup or network stall.
                        // Only real, contiguous inputs are playable. Leave a pair for TF.EX.
                        for(int i=0;i<2 && currentTime!=null && pending[0].ContainsKey(committed+2) && pending[1].ContainsKey(committed+2);i++)
                        {
                            int n=committed+1;
                            if (!pending[0].TryGetValue(n,out var a) || !pending[1].TryGetValue(n,out var b)) break;
                            pending[0].Remove(n);
                            pending[1].Remove(n);
                            committed=n;
                            Record(n);
                            catchup++;
                            inputService.UpdateCurrent([a,b]);
                            TFGamePatch.TFGame_Update_orig((TowerFall.TFGame)TowerFall.TFGame.Instance,currentTime);
                            if (!Campaign.Active || TowerFall.TFGame.Instance.Scene is not TowerFall.Level) return false;
                        }
                        if (sent%600==0 && cursor>before)
                            Campaign.Log($"TRACE {Stats} cursor={cursor} input={inputs[0].arrow_pressed>>1},{inputs[1].arrow_pressed>>1} head={pending[0].Keys.DefaultIfEmpty(0).Min()},{pending[1].Keys.DefaultIfEmpty(0).Min()}");
                        m.SetIsRollbackFrame(false);
                        m.UpdateFramesToReSimulate(0);
                        var next=committed+1;
                        if(pending[0].TryGetValue(next,out var left) && pending[1].TryGetValue(next,out var right))
                        {
                            pending[0].Remove(next);
                            pending[1].Remove(next);
                            committed=next;
                            Record(next);
                            deliver=[left,right];
                            destination=inputService;
                            __result=true;
                            return false;
                        }
                        m.ConsumeNetplayRequest();
                        break;
                    default: throw new InvalidDataException("Unsupported GGRS request.");
                }
            }
        }
        catch(Exception e)
        {
            Campaign.Stop($"Input failure. {Stats} {e}");
        }
        return false;
    }

    static bool Valid(Vector2f a)=>float.IsFinite(a.X) && float.IsFinite(a.Y) && Math.Abs(a.X)<=1.01f && Math.Abs(a.Y)<=1.01f;
    static void Accept(int seat, Input input)
    {
        int number=input.arrow_pressed >> 1;
        if(input.disconnected!=0) throw new IOException("The other player disconnected.");
        if(number<0 || number-committed>Window || input.move_x is < -1 or > 1 || input.move_y is < -1 or > 1
            || !Valid(input.aim_axis) || !Valid(input.aim_right_axis))
            throw new InvalidDataException($"Invalid input seat={seat} sample={number} cursor={cursor} head={pending[0].Keys.DefaultIfEmpty(0).Min()},{pending[1].Keys.DefaultIfEmpty(0).Min()}.");
        if(number<=committed || pending[seat].ContainsKey(number)){duplicates++;return;}
        input.arrow_pressed &= 1;
        pending[seat].Add(number,input);
    }
}
