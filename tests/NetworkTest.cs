using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Xna.Framework.Input;

namespace Quiver
{
    // Deterministic virtual time in thirds of a millisecond. All peers use
    // production frame assembly, history validation and input application.
    internal static class NetworkTest
    {
        const int Turns = 3600;
        static int now;
        static void Assert(bool ok)
        { if (!ok) throw new Exception("Network simulation failed at " + now); }

        static Pad Sample(bool host, int n)
        {
            return new Pad { KeysDown = n%13==0 ? Buttons.A : (n%3==0 ? Buttons.X : 0),
                X=(short)(host ? n : -n), Y=(short)(n*2), LT=(byte)(n*17) };
        }
        sealed class Peer
        {
            public Peer Other;
            public readonly Frames Sync;
            readonly bool host, impaired;
            readonly int travel;
            readonly Dictionary<int,List<byte[]>> wire = new Dictionary<int,List<byte[]>>();
            readonly GamePadState[] pads = new GamePadState[2];
            readonly int[] captured = new int[Turns+Timing.Max];
            readonly int[] ages = new int[Turns], waits = new int[Turns];
            int due, retry, previous = -1, longestGap;
            bool pending;
            public Peer(bool side, int oneWay, bool faults, int delay, int offset)
            {
                host = side; travel = oneWay; impaired = faults; due = offset;
                Sync = new Frames(side,Send,null,delay);
            }
            void Send(byte[] message)
            {
                int n = BitConverter.ToInt32(message,4);
                int arrival = now + travel;
                if (impaired)
                {
                    // Forced blackout in both directions while both clocks run.
                    if (now>=9000 && now<9600) return;
                    if (n%97==7 && now==captured[n]) return;
                    arrival += (n*(host ? 13 : 7))%25 - 12;
                    if (n%127==66) arrival += 150;
                }
                List<byte[]> batch;
                if (!Other.wire.TryGetValue(arrival,out batch))
                    Other.wire.Add(arrival,batch = new List<byte[]>());
                batch.Add(message);
                if (impaired && n%61==18) batch.Add(message);
            }
            public void Tick()
            {
                if (Sync.Number>=Turns+Sync.Delay || now<due) return;
                int n = Sync.Number;
                if (!pending)
                {
                    if (now>due+120) due=now;
                    captured[n]=now;
                    Sync.Begin(Sample(host,n),17*n);
                    pending=true;
                    retry=now+51;
                }
                for (int time=previous+1; time<=now; time++)
                {
                    List<byte[]> batch;
                    if (!wire.TryGetValue(time,out batch)) continue;
                    foreach (var b in batch) Sync.Receive(b);
                    wire.Remove(time);
                }
                previous=now;
                if (!Sync.Finish(pads))
                {
                    if (now>=retry) { Sync.Retry(); retry=now+51; }
                    return;
                }
                pending=false;
                due+=50;
                int turn = n-Sync.Delay;
                if (turn<0) return;
                Assert(pads[0].Equals(Sample(true,turn).State()) && pads[1].Equals(Sample(false,turn).State()));
                ages[turn]=now-captured[turn];
                waits[turn]=now-captured[n];
                longestGap=Math.Max(longestGap,waits[turn]);
            }
            public void Report(string label)
            {
                Assert(Sync.Number==Turns+Sync.Delay);
                Array.Sort(ages);
                if (impaired) Assert(Sync.Retries>0 && Sync.Recovered>0);
                else Assert(ages[Turns-1]==50*Sync.Delay && longestGap==0);
                Program.Log(String.Format("{0} {1}: {2} inputs, d={3}, age ms p50/p95/p99/max {4:F1}/{5:F1}/{6:F1}/{7:F1}, max wait {8:F1} ms, recovered {9}, retries {10}",
                    label,host?"host":"guest",Turns,Sync.Delay,ages[Turns/2-1]/3.0,ages[Turns*95/100-1]/3.0,
                    ages[Turns*99/100-1]/3.0,ages[Turns-1]/3.0,longestGap/3.0,Sync.Recovered,Sync.Retries));
            }
        }

        static void Trace(string label, int rtt, bool faults, int delay)
        {
            var a=new Peer(true,rtt*3/2+(faults?9:0),faults,delay,0);
            var b=new Peer(false,rtt*3/2-(faults?9:0),faults,delay,faults?12:0);
            a.Other=b; b.Other=a;
            for (now=0;now<200000;now++) { a.Tick(); b.Tick(); }
            a.Report(label); b.Report(label);
        }

        // Exercise the real setup exchange over in-memory queues with a slower guest.
        static void Calibration()
        {
            var requests=new ConcurrentQueue<byte[]>();
            var replies=new ConcurrentQueue<byte[]>();
            var guest=Task.Factory.StartNew(delegate {
                Thread.Sleep(150);
                return Timing.Calibrate(false,b=>{ FrameTimer.Pause(35); replies.Enqueue(b); },
                    delegate { byte[] b; if (!requests.TryDequeue(out b)) return null; FrameTimer.Pause(35); return b; });
            });
            int delay = Timing.Calibrate(true,requests.Enqueue,delegate {
                byte[] b; return replies.TryDequeue(out b)?b:null;
            });
            Assert(guest.Result==delay && delay>=3);
            Program.Log("PASS: both peers acknowledged the same measured delay with staggered startup.");
        }
        // Run the complete polling/waiting loop on two threads. Timing uses
        // the real Windows scheduler and stopwatch, with synthetic packet arrivals.
        static void WallClock()
        {
            var channels = new [] { new ConcurrentQueue<Tuple<double,byte[]>>(), new ConcurrentQueue<Tuple<double,byte[]>>() };
            var clock = new Stopwatch();
            var start = new Barrier(2, ignored => clock.Start());
            Func<int,string> run = delegate(int side) {
                int last = -1;
                var frames = new Frames(side==0,delegate(byte[] data) {
                    int n = BitConverter.ToInt32(data,4);
                    double sent = clock.Elapsed.TotalMilliseconds;
                    bool first = last!=n;
                    last=n;
                    if (first && (n%47==25 || (n>=170 && n<=179))) return;
                    channels[1-side].Enqueue(Tuple.Create(sent+35,data));
                },delegate {
                    Tuple<double,byte[]> item;
                    return channels[side].TryPeek(out item) && item.Item1<=clock.Elapsed.TotalMilliseconds &&
                        channels[side].TryDequeue(out item) ? item.Item2 : null;
                },3);
                double next=0;
                var pads = new GamePadState[2];
                var ages = new double[360];
                var captured = new double[ages.Length+3];
                if (!start.SignalAndWait(5000)) throw new TimeoutException();
                for (int n=0;n<captured.Length;n++)
                {
                    FrameTimer.Pace(clock,ref next);
                    captured[n]=clock.Elapsed.TotalMilliseconds;
                    frames.Step(Sample(side==0,n),n,pads);
                    if (n<3) continue;
                    ages[n-3]=clock.Elapsed.TotalMilliseconds-captured[n-3];
                    Assert(pads[0].Equals(Sample(true,n-3).State()) && pads[1].Equals(Sample(false,n-3).State()));
                }
                Array.Sort(ages);
                Assert(frames.Retries>0 && frames.Recovered>0);
                return String.Format("Real-time {0}, 35 ms each way, age ms p50/p95/p99/max {1:F1}/{2:F1}/{3:F1}/{4:F1}, recovered {5}, retries {6}",
                    side==0?"host":"guest",ages[179],ages[341],ages[356],ages[359],frames.Recovered,frames.Retries);
            };
            var guest = Task.Factory.StartNew(()=>run(1));
            Program.Log(run(0));
            Program.Log(guest.Result);
            start.Dispose();
        }
        internal static void Run()
        {
            Calibration();
            WallClock();
            foreach (int rtt in new int[]{60,70,80})
            {
                Trace("Fixed-delay control "+rtt,rtt,false,5);
                Trace("Measured-delay "+rtt,rtt,false,Timing.Choose(rtt));
                Trace("Impaired "+rtt,rtt,true,Timing.Choose(rtt));
            }
        }
    }
}
