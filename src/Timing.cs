using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace Quiver
{
    // Use the reliable setup channel after both games reach their first update.
    // Frame traffic has a separate channel, so it cannot overtake the final start message here.
    internal static class Timing
    {
        public const int Min = 2, Max = 6;
        const int Count = 11;
        internal static int Choose(double highRttMs)
        {
            // Half RTT is an estimate. Keep a little headroom for polling and jitter.
            return Math.Max(Min, Math.Min(Max, (int)Math.Ceiling((highRttMs * 0.5 + 6) * 60 / 1000)));
        }
        static byte[] Message(int sequence, int value)
        { return new byte[] {81,86,2,(byte)sequence,(byte)value}; }

        internal static int Calibrate(bool host, Action<byte[]> send, Func<byte[]> poll)
        {
            var clock = Stopwatch.StartNew();
            Func<int,int> read = delegate(int sequence)
            {
                byte[] b;
                while ((b = poll()) == null)
                {
                    if (clock.ElapsedMilliseconds > 60000) throw new TimeoutException("Timed out waiting for both games to load.");
                    Lobby.CheckCancel();
                    FrameTimer.Pause(0.75);
                }
                if (b.Length!=5 || b[0]!=81 || b[1]!=86 || b[2]!=2 || b[3]!=sequence)
                    throw new InvalidDataException("Unexpected timing reply.");
                return b[4];
            };
            var rtt = new double[Count];
            for (int i=0; i<=Count; i++)
            {
                var message = Message(i,0);
                double start = clock.Elapsed.TotalMilliseconds;
                if (host) send(message);
                if (read(i)!=0) throw new InvalidDataException("Invalid timing probe.");
                if (!host) send(message);
                // Probe zero includes the slower game's startup time.
                if (host && i>0) rtt[i-1] = clock.Elapsed.TotalMilliseconds - start;
            }
            int delay;
            if (host)
            {
                Array.Sort(rtt);
                delay = Choose(rtt[Count-2]);
                Program.Log(String.Format("Steam round trips: median {0:F1} ms, p90 {1:F1} ms.",rtt[Count/2],rtt[Count-2]));
                send(Message(20,delay));
                if (read(21)!=delay) throw new InvalidDataException("Input delay disagreement.");
                send(Message(22,delay));
                // Let the start signal travel to the guest. No shared wall clock needed.
                FrameTimer.Pause(Math.Min(150, rtt[Count/2] * 0.5));
            }
            else
            {
                delay = read(20);
                if (delay<Min || delay>Max) throw new InvalidDataException("Invalid input delay.");
                send(Message(21,delay));
                if (read(22)!=delay) throw new InvalidDataException("Input delay disagreement.");
            }
            return delay;
        }
    }
}
