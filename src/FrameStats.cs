using System;

namespace Quiver
{
    // Local aggregates only. No player IDs, addresses or controller values.
    internal sealed class FrameStats
    {
        const int Batch = 300;
        readonly double[] sampled = new double[Timing.Max+1];
        readonly double[] wait = new double[Batch], age = new double[Batch];
        int count, draws, gaps, lastRecovered, lastRetries;
        double lastDraw = -1, longest;
        public void Draw(double now)
        {
            if (lastDraw >= 0)
            {
                double gap = now - lastDraw;
                if (gap > 25) gaps++;
                longest = Math.Max(longest,gap);
            }
            draws++;
            lastDraw = now;
        }
        public void Record(Frames sync, double captured, double now, Func<string> route)
        {
            int frame = sync.Number - 1;
            sampled[frame % sampled.Length] = captured;
            if (frame < sync.Delay) return;
            age[count] = now - sampled[(frame-sync.Delay)%sampled.Length];
            wait[count++] = sync.LastWaitMs;
            if (count < Batch) return;
            Array.Sort(wait);
            Array.Sort(age);
            Program.Log(String.Format("timing {0}  sample-to-apply ms p50/p95/p99 {1:F1}/{2:F1}/{3:F1}  receive ms p95/max {4:F1}/{5:F1}  recovered {6}  retries {7}  draws {8}  gaps>25ms {9}  max gap {10:F1} ms  {11}",
                frame,age[149],age[284],age[296],wait[284],wait[299],
                sync.Recovered-lastRecovered,sync.Retries-lastRetries,draws,gaps,longest,
                route == null ? "local" : route()));
            lastRecovered = sync.Recovered;
            lastRetries = sync.Retries;
            count = draws = gaps = 0;
            longest = 0;
        }
    }
}
