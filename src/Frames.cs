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
        public static Pad Read(Bindings bindings)
        {
            GamePadState state = GamePad.GetState(PlayerIndex.One);
            Pad pad = new Pad { KeysDown = bindings.Translate(Keyboard.GetState()) };
            foreach (var b in Used) if (state.IsButtonDown(b)) pad.KeysDown |= b;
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

    // Lockstep bounds the skew. While I wait for n-d, the other game could
    // already have sent n+d+1, but cannot go further until I send n+1.
    // Its latest 2d+2 samples therefore always include the one I need.
    internal sealed class Frames
    {
        const int Size = 22;
        readonly Action<byte[]> send;
        readonly Func<byte[]> poll;
        readonly bool host;
        readonly int window;
        byte[] local = new byte[0], remote = new byte[0];
        int latest = -1;
        public int Number { get; private set; }
        public readonly int Delay;
        public int Recovered { get; private set; }
        public int Retries { get; private set; }
        public double LastWaitMs { get; private set; }

        public Frames(bool isHost, Action<byte[]> tx, Func<byte[]> rx, int delay)
        {
            if (delay < Timing.Min || delay > Timing.Max) throw new ArgumentOutOfRangeException("delay");
            host = isHost; send = tx; poll = rx; Delay = delay;
            window = 2 * delay + 2;
        }
        static byte[] At(byte[] history, int offset)
        {
            var record = new byte[Size];
            Buffer.BlockCopy(history, offset * Size, record, 0, Size);
            return record;
        }
        internal void Begin(Pad sample, int signature)
        {
            var packet = new byte[Math.Min(window, Number + 1) * Size];
            Buffer.BlockCopy(local, 0, packet, Size, packet.Length - Size);
            Buffer.BlockCopy(sample.Pack(Number,signature), 0, packet, 0, Size);
            local = packet;
            send(packet);
        }
        internal void Retry()
        {
            send(local);
            Retries++;
        }
        internal void Receive(byte[] packet)
        {
            if (packet.Length < Size) throw new InvalidDataException("Short input history.");
            int n = BitConverter.ToInt32(packet,4);
            if (n < 0 || n > Number + Delay + 1 || packet.Length != Math.Min(n+1,window) * Size)
                throw new InvalidDataException("Invalid input history range.");
            if (n <= latest) return; // Stale, duplicated or reordered.
            for (int i=0; i<packet.Length/Size; i++)
                if (BitConverter.ToInt32(packet,i*Size)!=0x51560101 || BitConverter.ToInt32(packet,i*Size+4)!=n-i)
                    throw new InvalidDataException("Invalid input history sequence.");
            int overlap = Math.Min(remote.Length, packet.Length - (n-latest)*Size);
            for (int i=0; i<overlap; i++)
                if (remote[i]!=packet[(n-latest)*Size+i])
                    throw new InvalidDataException("Conflicting copies of a controller sample.");
            Recovered += n - latest - 1;
            latest = n;
            remote = packet;
        }
        internal bool Finish(GamePadState[] pads)
        {
            int turn = Number - Delay;
            if (turn >= 0)
            {
                if (latest < turn) return false;
                var sent = At(local,Delay);
                int hash = BitConverter.ToInt32(sent,8);
                pads[host ? 1 : 0] = Pad.Unpack(At(remote,latest-turn),turn,hash).State();
                pads[host ? 0 : 1] = Pad.Unpack(sent,turn,hash).State();
            }
            Number++;
            return true;
        }
        public void Step(Pad sample, int signature, GamePadState[] pads)
        {
            Begin(sample,signature);
            long start = Stopwatch.GetTimestamp();
            double retryAt = 17;
            for (;;)
            {
                // Bound each drain so cancellation and timeout still work under load.
                for (int i=0; i<16; i++)
                {
                    byte[] packet = poll();
                    if (packet == null) break;
                    Receive(packet);
                }
                LastWaitMs = (Stopwatch.GetTimestamp()-start) * 1000.0 / Stopwatch.Frequency;
                if (Finish(pads)) return;
                if (LastWaitMs > (Number == Delay ? 60000 : 12000))
                    throw new TimeoutException("Peer stopped responding at frame " + (Number-Delay) + ". Restart both launchers.");
                if (Keyboard.GetState().IsKeyDown(Keys.F12)) throw new OperationCanceledException("Stopped with F12.");
                // Both peers may be blocked. Re-send the full window even if no new sample is due.
                if (LastWaitMs >= retryAt) { Retry(); retryAt = LastWaitMs + 17; }
                FrameTimer.Pause(0.75);
            }
        }
    }
}
