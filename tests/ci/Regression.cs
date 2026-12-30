using System.Collections.Concurrent;
using Microsoft.Xna.Framework.Input;

namespace Quiver;

internal static class Program
{
    public static void Log(string value)
    {
        if (value.StartsWith("WARNING:", StringComparison.Ordinal)) throw new Exception(value);
        Console.WriteLine("[simulation] " + value);
    }

    internal static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("Regression: " + name);
    }

    static void Reject(Action action, string name)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new Exception("Accepted malformed " + name);
    }

    static void Packets()
    {
        var pad = new Pad { KeysDown = Buttons.A, X = 1024, RT = 255 };
        byte[] first = pad.Pack(0, 42), next = pad.Pack(1, 43);
        var frames = new Frames(true, _ => { }, () => null, 2);
        Reject(() => frames.Receive(first[..^1]), "short history");
        Reject(() => frames.Receive(pad.Pack(99, 42)), "future frame");
        Reject(() => frames.Receive([.. next, .. next]), "history sequence");
        frames.Receive(first);
        Reject(() => frames.Receive([.. next, .. pad.Pack(0, 13)]), "overlapping sample");
        Reject(() => Pad.Unpack(first, 0, 0), "sync signature");
        Reject(() => Pad.Unpack(new Pad { X = short.MinValue }.Pack(0, 42), 0, 42), "axis");
        Reject(() => Pad.Unpack(new Pad { KeysDown = (Buttons)(1 << 30) }.Pack(0, 42), 0, 42), "buttons");
        frames.Receive([.. next, .. first]);
        Check(frames.Recovered == 0 && frames.Number == 0, "rejected input advanced peer state");
        Log("PASS malformed frames and conflicting controller history");
    }

    // The profile mapper reflects over these synthetic fields. No real save paths are passed in.
#pragma warning disable CS0649
    sealed class Options
    {
        public float MusicVolume, SFXVolume;
        public int ReplayMode;
        public bool Fullscreen, GamepadVibration, HoldToPause, ShowTips, CanSkipReplays,
            ShowInputDuringReplays, RemoveSlowMotionWaveEffect, RemoveScrollEffects,
            RemoveScreenFlashEffects, VerticalSync, GamepadDiscovery;
    }
    sealed class Unlocks
    {
        public bool Moonstone, SunkenCity, TowerForge, Ascension, WhiteArcherRevealed,
            YellowArcherRevealed, PurpleArcherRevealed, WhiteArcherIntro, YellowArcherIntro,
            CyanArcherIntro, PurpleArcherIntro, AscensionBoxOpen, GunnStyle;
    }
    sealed class Tower
    {
        public bool Revealed, CompletedNormal, CompletedHardcore, CompletedNoDeaths;
        public long Best1PTime, Best2PTime;
        public ulong TotalDeaths, TotalAttempts;
    }
#pragma warning restore CS0649
    sealed class Levels { public Tower[] Towers = [new(), new()]; }
    sealed class Data
    {
        public Options Options = new();
        public Unlocks Unlocks = new();
        public Levels Quest = new(), DarkWorld = new() { Towers = [] };
    }

    static Progress Pair(string host, string guest)
    {
        var toHost = new ConcurrentQueue<byte[]>();
        var toGuest = new ConcurrentQueue<byte[]>();
        var join = Task.Run(() => Progress.Connect(guest, false, toHost.Enqueue,
            () => toGuest.TryDequeue(out var bytes) ? bytes : null));
        var profile = Progress.Connect(host, true, toGuest.Enqueue,
            () => toHost.TryDequeue(out var bytes) ? bytes : null);
        Check(profile.Encode().SequenceEqual(join.GetAwaiter().GetResult().Encode()), "different paired saves");
        return profile;
    }

    static void LocalData(string dir)
    {
        string a = Path.Combine(dir, "first.qvp"), b = Path.Combine(dir, "second.qvp");
        Check(Progress.PairId(15, 29) == Progress.PairId(29, 15)
            && Progress.PairId(15, 29) != Progress.PairId(15, 28), "profile isolation");
        var pair = Pair(a, b);
        var state = new Data();
        pair.Attach(state);
        state.Options.MusicVolume = 0.3f;
        state.Quest.Towers[0].CompletedNormal = state.Unlocks.Moonstone = true;
        pair.Save();
        Check(!File.Exists(b), "writing guest profile before attachment");
        var swapped = Pair(b, a);
        var restored = new Data();
        swapped.LoadOptions(restored.Options);
        swapped.Attach(restored);
        Check(restored.Options.MusicVolume == 0.3f && restored.Unlocks.Moonstone
            && restored.Quest.Towers[0].CompletedNormal, "lost progress after host swap");
        var backup = File.ReadAllBytes(a + ".bak");
        var corrupt = File.ReadAllBytes(a);
        corrupt[32] ^= 1;
        Reject(() => Progress.Decode(corrupt), "profile checksum");
        File.WriteAllBytes(a, corrupt);
        Check(Progress.Open(a).Encode().SequenceEqual(backup), "profile recovery");

        var keys = Path.Combine(dir, "Quiver.keys");
        var map = new Bindings(keys);
        Pad Tap(Keys key)
        {
            map.Edit(default, default, true);
            return map.Edit(new KeyboardState(key), default, true);
        }
        Check(Tap(Keys.Enter).KeysDown == 0 && map.Listening, "keyboard capture");
        Check(Tap(Keys.Escape).KeysDown == 0 && !map.Listening, "cancel capture");
        Tap(Keys.Enter);
        Tap(Keys.J);
        Check(new Bindings(keys).Translate(new KeyboardState(Keys.J)) == Buttons.A, "persist remap");
        Check(Tap(Keys.Escape).KeysDown == Buttons.B, "exit control menu");
        Log("PASS isolated profiles, host swap, backup recovery and keyboard remap");
    }

    public static void Main()
    {
        Packets();
        var dir = Directory.CreateTempSubdirectory("quiver-ci-");
        try { LocalData(dir.FullName); }
        finally { dir.Delete(true); }
        NetworkTest.Run();
#if QUEST
        QuestTest.Run();
#endif
    }
}
