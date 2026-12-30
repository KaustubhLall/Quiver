// The runner never loads the game, XNA, Windows timers or Steam. These adapters
// supply in-memory controller values and portable waits to the production code.
using System.Diagnostics;

namespace Microsoft.Xna.Framework
{
    internal enum PlayerIndex { One }
    internal readonly record struct Vector2(float X, float Y)
    {
        public static Vector2 Zero => default;
    }
}

namespace Microsoft.Xna.Framework.Input
{
    [Flags]
    internal enum Buttons
    {
        DPadUp = 1, DPadDown = 2, DPadLeft = 4, DPadRight = 8, Start = 16, Back = 32,
        LeftShoulder = 256, RightShoulder = 512, A = 4096, B = 8192, X = 16384, Y = 32768
    }
    internal enum Keys
    {
        None, Left, Right, Up, Down, Z, X, C, V, A, S, J, Enter, Back,
        Escape, LeftShift, Space, F12, LeftWindows, RightWindows
    }
    internal readonly record struct KeyboardState(params Keys[] Pressed)
    {
        public Keys[] GetPressedKeys() => Pressed ?? [];
        public bool IsKeyDown(Keys key) => GetPressedKeys().Contains(key);
        public bool IsKeyUp(Keys key) => !IsKeyDown(key);
    }
    internal readonly record struct GamePadState(Vector2 Left, Vector2 Right, float LT, float RT, Buttons Down)
    {
        public (Vector2 Left, Vector2 Right) ThumbSticks => (Left, Right);
        public (float Left, float Right) Triggers => (LT, RT);
        public bool IsButtonDown(Buttons b) => (Down & b) != 0;
        public bool IsButtonUp(Buttons b) => !IsButtonDown(b);
    }
    internal static class GamePad { public static GamePadState GetState(PlayerIndex index) => default; }
    internal static class Keyboard { public static KeyboardState GetState() => default; }
}

namespace Quiver
{
    internal static class Lobby { public static void CheckCancel() { } }
    internal static class FrameTimer
    {
        public static void Pause(double ms) => Thread.Sleep((int)Math.Ceiling(ms));
        public static void Pace(Stopwatch clock, ref double next)
        {
            double now = clock.Elapsed.TotalMilliseconds;
            if (next > now) Pause(next - now);
            next = Math.Max(now, next) + 1000.0 / 60;
        }
    }
}
