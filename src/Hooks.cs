using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Steamworks;

namespace Quiver
{
    public static class Hooks
    {
        internal static Frames Sync;
        internal static Progress Profile;
        public static void LoadOptions(object options) { if (Profile!=null) Profile.LoadOptions(options); }
        public static void LoadProgress(object instance) { if (Profile!=null) Profile.Attach(instance); }
        public static void SaveProgress() { if (Profile!=null) Profile.Save(); }
        internal static Bindings KeysLocal;
        static BindingMenu bindingMenu;
        public static void DrawBindings(object item) { bindingMenu.Render(item); }
        internal static Func<Frames> Prepare;
        internal static Func<string> RouteStats = null;
        static readonly FrameStats Stats = new FrameStats();
        internal static bool Dlc;
        internal static Random RandomSource;
        internal static readonly GamePadState[] Pads = { new Pad().State(), new Pad().State() };
        static FieldInfo random, joined, characters;
        static PropertyInfo scene;
        static Random saved, cosmetic = new Random(6129);
        static string lastScene = "";
        static readonly Stopwatch Clock = new Stopwatch();
        static double nextTick;
        static int rngCount;
        const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        internal static void Init(Assembly a, int seed)
        {
            RandomSource = new Random(seed);
            KeysLocal = new Bindings(Program.KeysPath);
            bindingMenu = new BindingMenu(a, KeysLocal);
            var tf = a.GetType("TowerFall.TFGame", true);
            scene = a.GetType("Monocle.Engine", true).GetProperty("Scene", All);
            random = a.GetType("Monocle.Calc", true).GetField("Random", All);
            joined = tf.GetField("Players", All);
            characters = tf.GetField("Characters", All);
            a.GetType("Monocle.MInput", true).GetField("AllowDirectInput", All).SetValue(null, false);
            a.GetType("TowerFall.Saver", true).GetField("SavingDisabled", All).SetValue(null, true);
            // XNA resolves compiled assets relative to the launcher by default.
            typeof(Vector2).Assembly.GetType("Microsoft.Xna.Framework.TitleLocation", true)
                .GetField("_titleLocation", All).SetValue(null, Program.Root);
        }
        public static GamePadState GetPad(PlayerIndex index)
        { return ((uint)index < 2) ? Pads[(int)index] : default(GamePadState); }
        public static KeyboardState NoKeyboard() { return default(KeyboardState); }
        public static bool Enabled(Game game) { return true; }
        public static bool Disabled() { return false; }
        public static FileStream OpenContent(string file, FileMode mode)
        {
            if (mode != FileMode.Open) throw new IOException("Unexpected content write request.");
            return new FileStream(file, mode, FileAccess.Read, FileShare.Read);
        }
        public static bool SharedDlc(AppId_t app)
        { return Dlc && app.m_AppId == 337840 && SteamApps.BIsDlcInstalled(app); }
        public static void EndGame() { /* Program owns shutdown after leaving the lobby. */ }
        public static Random NewRandom() { rngCount++; return new Random(RandomSource.Next()); }
        public static Task LoadNow(TaskFactory factory, Action action)
        { action(); return Task.FromResult(0); }
        public static IEnumerator LoadLevel(IEnumerator steps)
        {
            int count = 0;
            while (steps.MoveNext()) if (++count % 32 == 0) yield return 0;
        }
        public static void BeginRender()
        {
            if (Clock.IsRunning) Stats.Draw(Clock.Elapsed.TotalMilliseconds);
            saved = (Random)random.GetValue(null);
            random.SetValue(null, cosmetic);
        }
        public static void EndRender()
        {
            cosmetic = (Random)random.GetValue(null);
            random.SetValue(null, saved);
        }

        static object Property(object obj, string name)
        {
            var info = obj.GetType().GetProperty(name, All);
            return info == null ? null : info.GetValue(obj, null);
        }
        static int Mix(int h, int v) { return unchecked((h ^ v) * 16777619); }
        // Compact divergence alarm. This is intentionally a sample, not a full snapshot.
        static int Signature(Game game, out string phase)
        {
            var s = scene.GetValue(game, null);
            phase = s == null ? "Boot" : s.GetType().Name;
            if (phase == "MainMenu") phase += "/" + Property(s,"State");
            int h = Mix(17, rngCount);
            foreach (char c in phase) h = Mix(h,c);
            var players = (bool[])joined.GetValue(null);
            var choices = (int[])characters.GetValue(null);
            for (int n=0; n<2; n++) h = Mix(h,players[n] ? choices[n]+1 : 0);
            if (s != null) h = Mix(h, Convert.ToSingle(Property(s,"FrameCounter")).GetHashCode());
            if (phase == "Level")
            {
                h = Mix(h, (bool)Property(s,"Paused") ? 1 : 0);
                foreach (var player in (IEnumerable)Property(s,"Players"))
                {
                    var pos = (Vector2)player.GetType().GetField("Position",All).GetValue(player);
                    h = Mix(h, pos.X.GetHashCode());
                    h = Mix(h, pos.Y.GetHashCode());
                    h = Mix(h, Convert.ToInt32(Property(player,"PlayerIndex")));
                    h = Mix(h, Convert.ToInt32(Property(player,"State")));
                }
            }
            return h;
        }
        public static GameTime Before(Game game)
        {
            if (Sync == null)
            {
                Sync = Prepare();
                Program.Log(String.Format("Agreed input delay: {0} frames ({1:F1} ms at 60 Hz).", Sync.Delay, Sync.Delay*1000.0/60));
                Clock.Start();
            }
            int frame = Sync.Number;
            if (frame%30==0) SaveProgress();
            FrameTimer.Pace(Clock,ref nextTick);
            string phase;
            int hash = Signature(game, out phase);
            if (phase != lastScene || frame % 300 == 0)
            {
                Program.Log(String.Format("frame {0}  {1}  {2:X8}  seats {3}/{4}",frame,phase,hash,
                    ((bool[])joined.GetValue(null))[0], ((bool[])joined.GetValue(null))[1]));
                lastScene = phase;
            }
            double captured = Clock.Elapsed.TotalMilliseconds;
#if PROBE
            Pad local = Probe.Sample(game, phase, frame, hash);
#else
            if (game.IsActive && Keyboard.GetState().IsKeyDown(Keys.F12)) game.Exit();
            Pad local;
            if (phase=="MainMenu/KeyboardConfig")
                local = KeysLocal.Edit(game.IsActive ? Keyboard.GetState() : default(KeyboardState),
                    game.IsActive ? GamePad.GetState(PlayerIndex.One) : default(GamePadState),game.IsActive);
            else
            {
                KeysLocal.Close();
                local = game.IsActive ? Pad.Read(KeysLocal) : new Pad();
            }
#endif
            Sync.Step(local, hash, Pads);
            Stats.Record(Sync,captured,Clock.Elapsed.TotalMilliseconds,RouteStats);
            return new GameTime(TimeSpan.FromTicks((long)frame * 10000000L / 60), TimeSpan.FromTicks(166667));
        }
    }
}
