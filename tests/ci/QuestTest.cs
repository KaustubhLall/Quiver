using System.Reflection;
using QuiverCoop;
using TF.EX.Domain.Models;
using TF.EX.Domain.Ports;
using TF.EX.Domain.Ports.TF;
using static Quiver.Program;

// Call the real Harmony prefixes with one synthetic TF.EX transport request
// per step. The test never installs hooks, loads a game or opens sockets.
internal static class QuestTest
{
    delegate bool Drive(INetplayManager manager, IInputService inputs, ref bool result);
    static T Prefix<T>(string name) where T : Delegate =>
        typeof(ConfirmedInputs).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic).CreateDelegate<T>();

    internal static void Run()
    {
        var drive = Prefix<Drive>("Drive");
        var deliver = Prefix<Func<bool>>("Deliver");
        var manager = new INetplayManager();
        var inputs = new IInputService();
        ConfirmedInputs.Reset();

        static Input Sample(int number, int button = 0) => new() { arrow_pressed = 2 * number + button };
        bool Step(Input left, Input right)
        {
            inputs.Current = [left, right];
            bool ready = false;
            Check(!drive(manager, inputs, ref ready), "Quest transport bypass");
            if (ready)
            {
                manager.ConsumeNetplayRequest();
                Check(!deliver() && deliver(), "Quest input delivered twice");
            }
            return ready;
        }

        Check(!Step(Sample(1, 1), Sample(0)), "predicted input committed");
        Check(!Step(Sample(2), Sample(2, 1)), "gap skipped");
        Check(Step(Sample(1), Sample(1)), "missing pair never committed");
        Check(inputs.Current[0].arrow_pressed == 1 && inputs.Current[1].arrow_pressed == 0,
            "duplicate overwrote input or leaked sequence bits");
        Check(Step(Sample(2), Sample(2)), "queued pair lost");
        Check(inputs.Current[0].arrow_pressed == 0 && inputs.Current[1].arrow_pressed == 1,
            "queued pair changed");
        Check(!Step(Sample(1), Sample(1)) && ConfirmedInputs.Committed == 2, "replayed committed input");
        Check(Campaign.Failure == null, "valid sequence stopped");
        Check(!Step(Sample(3), Sample(259)) && Campaign.Failure?.Contains("Invalid input") == true
            && ConfirmedInputs.Committed == 2, "out-of-window input");
        Log("PASS Quest prediction, ordering, duplicates, sequence stripping and bounds");
    }
}

// Only the API surface referenced by ConfirmedInputs is modeled here.
namespace TF.EX.Domain.Models
{
    internal record struct Vector2f(float X, float Y);
    internal record struct Input(int arrow_pressed, int move_x, int move_y, int disconnected,
        Vector2f aim_axis, Vector2f aim_right_axis);
    internal enum NetplayMode { Local, Server, Other }
    internal enum NetplayRequest { SaveGameState, LoadGameState, AdvanceFrame }
}

namespace TF.EX.Domain.Ports.TF
{
    internal sealed class IInputService
    {
        public Input[] Current;
        public Input GetPolledInput() => default;
        public void ResetPolledInput() { }
        public IReadOnlyList<Input> GetCurrentInputs() => Current;
        public void UpdateCurrent(Input[] inputs) => Current = inputs;
    }
}

namespace TF.EX.Domain.Ports
{
    internal sealed class INetplayManager
    {
        bool pending;
        public NetplayMode GetNetplayMode() => NetplayMode.Local;
        public bool HaveRequestToHandle() => pending;
        public bool CanAdvanceFrame() => pending;
        public (bool IsOk, INetplayManager Info) AdvanceFrame(Input sample) => (true, this);
        public string AsString() => throw new NotSupportedException();
        public void UpdateNetplayRequests() => pending = true;
        public void AdvanceGameState() { }
        public NetplayRequest ConsumeNetplayRequest()
        {
            if (!pending) throw new InvalidOperationException();
            pending = false;
            return NetplayRequest.AdvanceFrame;
        }
        public void SaveGameState(byte[] data) => throw new NotSupportedException();
        public byte[] LoadGameState() => throw new NotSupportedException();
        public void SetIsRollbackFrame(bool value) { }
        public void UpdateFramesToReSimulate(int value) { }
    }
}
namespace QuiverCoop
{
    internal static class Campaign
    {
        public static string Failure;
        public static bool Active => Failure == null;
        public static Input ProbeInput(Input sample) => sample;
        public static void Log(string value) => Quiver.Program.Log(value);
        public static void Stop(string error) => Failure = error;
    }
}

namespace Microsoft.Xna.Framework { internal class GameTime { } }
namespace TowerFall
{
    internal class Level { }
    internal class TFGame
    {
        public static TFGame Instance => throw new NotSupportedException();
        public object Scene => throw new NotSupportedException();
    }
}
namespace TF.EX.Domain.Services { internal class NetplayManager { } }
namespace TF.EX.Patchs.Engine
{
    internal static class TFGamePatch
    {
        public static void TFGame_Update_orig(TowerFall.TFGame game, Microsoft.Xna.Framework.GameTime time) =>
            throw new NotSupportedException();
    }
}
namespace HarmonyLib
{
    internal class Harmony
    {
        public void Patch(object method, HarmonyMethod prefix) => throw new NotSupportedException();
    }
    internal class HarmonyMethod
    {
        public int priority;
        public HarmonyMethod(Type type, string name) => throw new NotSupportedException();
    }
    internal static class Priority { public const int First = 1; }
    internal static class AccessTools
    {
        public static object Method(Type type, string name) => throw new NotSupportedException();
    }
}
