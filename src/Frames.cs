using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Quiver
{
    // A pad sample holds buttons, analog aim and trigger pressures. Decode both
    // players through the same path so that quantization is identical.
    internal struct Pad
    {
        public Buttons KeysDown;
        public short X, Y;
        public byte LT, RT;
        static readonly Buttons[] Used = { Buttons.A, Buttons.B, Buttons.X, Buttons.Y, Buttons.Start,
            Buttons.Back, Buttons.LeftShoulder, Buttons.RightShoulder, Buttons.DPadUp, Buttons.DPadDown,
            Buttons.DPadLeft, Buttons.DPadRight };
        public static Pad Read()
        {
            GamePadState state = GamePad.GetState(PlayerIndex.One);
            KeyboardState kb = Keyboard.GetState();
            Pad pad = new Pad();
            foreach (var b in Used) if (state.IsButtonDown(b)) pad.KeysDown |= b;
            if (kb.IsKeyDown(Keys.Left)) pad.KeysDown |= Buttons.DPadLeft;
            if (kb.IsKeyDown(Keys.Right)) pad.KeysDown |= Buttons.DPadRight;
            if (kb.IsKeyDown(Keys.Up)) pad.KeysDown |= Buttons.DPadUp;
            if (kb.IsKeyDown(Keys.Down)) pad.KeysDown |= Buttons.DPadDown;
            if (kb.IsKeyDown(Keys.Z) || kb.IsKeyDown(Keys.Space)) pad.KeysDown |= Buttons.A;
            if (kb.IsKeyDown(Keys.X)) pad.KeysDown |= Buttons.X;
            if (kb.IsKeyDown(Keys.C) || kb.IsKeyDown(Keys.Escape)) pad.KeysDown |= Buttons.B;
            if (kb.IsKeyDown(Keys.V) || kb.IsKeyDown(Keys.LeftShift)) pad.KeysDown |= Buttons.RightShoulder;
            if (kb.IsKeyDown(Keys.A)) pad.KeysDown |= Buttons.LeftShoulder;
            if (kb.IsKeyDown(Keys.S)) pad.KeysDown |= Buttons.Y;
            if (kb.IsKeyDown(Keys.Enter)) pad.KeysDown |= Buttons.Start;
            pad.X = (short)(state.ThumbSticks.Left.X * 32767);
            pad.Y = (short)(state.ThumbSticks.Left.Y * 32767);
            pad.LT = (byte)(state.Triggers.Left * 255);
            pad.RT = (byte)(state.Triggers.Right * 255);
            return pad;
        }
        public GamePadState State()
        {
            return new GamePadState(new Vector2(X / 32767f, Y / 32767f), Vector2.Zero,
                LT / 255f, RT / 255f, KeysDown);
        }
        public byte[] Pack(int number, int signature)
        {
            using (var stream = new MemoryStream(22))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(0x51560101); writer.Write(number); writer.Write(signature);
                writer.Write((int)KeysDown); writer.Write(X); writer.Write(Y); writer.Write(LT); writer.Write(RT);
                return stream.ToArray();
            }
        }
        public static Pad Unpack(byte[] b, int number, int signature)
        {
            if (b == null || b.Length != 22 || BitConverter.ToInt32(b, 0) != 0x51560101 ||
                BitConverter.ToInt32(b, 4) != number)
                throw new InvalidDataException("Out of sequence or incompatible packet at frame " + number);
            if (BitConverter.ToInt32(b, 8) != signature)
                throw new InvalidDataException("Game states diverged at frame " + number +
                    ". Both players should restart Quiver. See Quiver.log.");
            var pad = new Pad { KeysDown = (Buttons)BitConverter.ToInt32(b, 12), X = BitConverter.ToInt16(b, 16),
                Y = BitConverter.ToInt16(b, 18), LT = b[20], RT = b[21] };
            Buttons mask = 0;
            foreach (var key in Used) mask |= key;
            if ((pad.KeysDown & ~mask) != 0 || pad.X == short.MinValue || pad.Y == short.MinValue)
                throw new InvalidDataException("Invalid controller sample.");
            return pad;
        }
    }

    internal sealed class Frames
    {
        public const int Delay = 5;
        readonly Action<byte[]> send;
        readonly Func<byte[]> poll;
        readonly bool host;
        readonly Queue<byte[]> mine = new Queue<byte[]>();
        public int Number { get; private set; }
        public Frames(bool isHost, Action<byte[]> tx, Func<byte[]> rx)
        { host = isHost; send = tx; poll = rx; }
        public void Step(Pad sample, int signature, GamePadState[] pads)
        {
            var message = sample.Pack(Number, signature);
            send(message);
            mine.Enqueue(message);
            if (Number >= Delay)
            {
                var sent = mine.Dequeue();
                int turn = Number - Delay;
                int hash = BitConverter.ToInt32(sent, 8);
                var timer = Stopwatch.StartNew();
                byte[] packet;
                while ((packet = poll()) == null)
                {
                    if (timer.ElapsedMilliseconds > (turn == 0 ? 60000 : 12000))
                        throw new TimeoutException("Peer stopped responding at frame " + turn + ". Restart both launchers.");
                    if (Keyboard.GetState().IsKeyDown(Keys.F12)) throw new OperationCanceledException("Stopped with F12.");
                    Thread.Sleep(1);
                }
                pads[host ? 1 : 0] = Pad.Unpack(packet, turn, hash).State();
                pads[host ? 0 : 1] = Pad.Unpack(sent, turn, hash).State();
            }
            Number++;
        }
    }
}
