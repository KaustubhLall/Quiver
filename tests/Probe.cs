using System;
using System.IO;
using System.IO.Pipes;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using System.Windows.Forms;
using Keys=Microsoft.Xna.Framework.Input.Keys;

namespace Quiver
{
    internal static class Probe
    {
        static string mode;
        static bool host;
        static int limit, phaseStart;
        static string prev = "";
        static int levelFrames;
        static int twoPlayers;
        static bool edited, leftEditor;
        static string logic;
        static BinaryReader reader;
        static BinaryWriter writer;
        static PipeStream stream;
        static readonly Queue<Tuple<double,byte[]>> messages = new Queue<Tuple<double,byte[]>>();
        static readonly Stopwatch clock = Stopwatch.StartNew();
        static volatile bool ended;
        static Exception failure;
        static int received;
        public static void Run(string[] args, bool dlc)
        {
            if (args.Length!=4) throw new ArgumentException("host|guest, unique pipe, mode, frame count");
            host = args[0]=="host";
            mode = args[2];
            limit = int.Parse(args[3]);
            if (host)
            {
                var server = new NamedPipeServerStream(args[1], PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous);
                stream = server;
                var wait = server.BeginWaitForConnection(null,null);
                if (!wait.AsyncWaitHandle.WaitOne(30000)) throw new TimeoutException("Missing second process");
                server.EndWaitForConnection(wait);
            }
            else
            {
                var client = new NamedPipeClientStream(".",args[1], PipeDirection.InOut, PipeOptions.Asynchronous);
                client.Connect(30000);
                stream = client;
            }
            using (stream)
            {
                reader = new BinaryReader(stream);
                writer = new BinaryWriter(stream);
                var t = new Thread(ReadLoop);
                t.IsBackground = true;
                t.Start();
                // Isolate each probe from real account data. Run the setup
                // protocol over the same ordered pipe before timing control.
                string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "fixture-"+Guid.NewGuid().ToString("N"));
                Program.KeysPath=file+".keys";
                Hooks.Profile=Progress.Connect(file+".qvp",host,Send,Poll);
                Program.Play(delegate {
                    int delay = Timing.Calibrate(host, Send, Poll);
                    return new Frames(host, Send, Poll, delay);
                }, dlc, 170371);
                // The leading process may exit a few frames before its peer.
                // Keep the pipe open until the trailing process has sent its last input.
                var deadline = Stopwatch.StartNew();
                while (Volatile.Read(ref received) < limit + 1)
                {
                    if (ended || deadline.ElapsedMilliseconds > 5000) throw new IOException("Missing final peer samples.");
                    Thread.Sleep(1);
                }
                if (mode=="controls")
                {
                    if (!edited || !leftEditor) throw new Exception("Failed to rebind or back out of keyboard settings.");
                    Program.Log("PROBE controls completed. Rebound, canceled a second change, exited to control options.");
                    return;
                }
                if (twoPlayers < 15) throw new Exception("Fewer than 15 updates with two live player entities.");
                Program.Log("PROBE " + mode + " completed. Level frames=" + levelFrames + ", simultaneous players=" + twoPlayers + ", logic=" + logic);
            }
        }
        static void ReadLoop()
        {
            try
            {
                for (;;)
                {
                    int size = reader.ReadUInt16();
                    if (size==0 || size>8192) throw new InvalidDataException("Bad probe record.");
                    var p = reader.ReadBytes(size);
                    if (p.Length!=size) throw new EndOfStreamException();
                    int n = size>=22 && size%22==0 && BitConverter.ToInt32(p,0)==0x51560101 ? BitConverter.ToInt32(p,4) : -1;
                    if (n>=0 && n>=received)
                    {
                        Interlocked.Exchange(ref received,n+1);
                        if (!host && n>0 && n%240==0) Thread.Sleep(130);
                        if (n%89==40 && n<limit) continue;
                    }
                    lock(messages) messages.Enqueue(Tuple.Create(clock.Elapsed.TotalMilliseconds+35,p));
                }
            }
            catch (Exception ex) {failure = ex; ended = true;}
        }
        static byte[] Poll()
        {
            lock(messages)
            {
                if (messages.Count!=0)
                    return messages.Peek().Item1<=clock.Elapsed.TotalMilliseconds ? messages.Dequeue().Item2 : null;
                if (ended && received<limit+1) throw new IOException("Test peer closed.",failure);
                return null;
            }
        }
        static void Send(byte[] data) { writer.Write((ushort)data.Length); writer.Write(data); writer.Flush(); }
        internal static Pad Sample(Game game, string phase, int frame, int hash)
        {
            if (frame == 0)
            {
                var form = Control.FromHandle(game.Window.Handle).FindForm();
                form.ShowInTaskbar = false;
                form.Location = new System.Drawing.Point(-3200,10);
            }
            if (phase!=prev) {phaseStart=frame; prev=phase;}
            int f = frame-phaseStart;
            if (frame>=limit) game.Exit();
            Buttons button = 0;
            if (mode=="controls" && phase!="MainMenu/PressStart")
            {
                if (phase=="MainMenu/Main" && f==50)
                {
                    var menu=game.GetType().GetProperty("Scene").GetValue(game,null);
                    var state=menu.GetType().GetProperty("State");
                    state.SetValue(menu,Enum.Parse(state.PropertyType,"KeyboardConfig"),null);
                }
                if (phase=="MainMenu/KeyboardConfig")
                {
                    Keys bind=host?Keys.J:Keys.K;
                    Keys k=f==35 || f==50 ? Keys.Enter : f==40 ? bind : f==55 || (f==75 && !host) ? Keys.Escape : Keys.None;
                    var input=Hooks.KeysLocal.Edit(k==Keys.None ? new KeyboardState() : new KeyboardState(k),default(GamePadState),true);
                    if (f==60) edited=!Hooks.KeysLocal.Listening && new Bindings(Program.KeysPath).Translate(new KeyboardState(bind))==Buttons.A;
                    return input;
                }
                if (phase=="MainMenu/ControlOptions" && edited) leftEditor=true;
                return new Pad();
            }
            if (phase=="Level")
            {
                levelFrames++;
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var level = game.GetType().GetProperty("Scene",flags).GetValue(game,null);
                var session = level.GetType().GetProperty("Session",flags).GetValue(level,null);
                var round = session.GetType().GetProperty("RoundLogic",flags).GetValue(session,null);
                logic = round.GetType().Name;
                if (f == 0) Program.Log("In level with " + logic);
                if (mode=="quest" ? logic!="QuestRoundLogic" : mode=="dark" ? logic!="DarkWorldRoundLogic" :
                    !(logic=="LastManStandingRoundLogic" || logic=="HeadhuntersRoundLogic" || logic=="TeamDeathmatchRoundLogic"))
                    throw new Exception("Unexpected mode: " + logic);
                var playerList = (System.Collections.ICollection)level.GetType().GetProperty("Players",flags).GetValue(level,null);
                if (playerList.Count == 2) twoPlayers++;
                if (f%90<30) button |= host ? Buttons.DPadRight : Buttons.DPadLeft;
                if (f%45==0) button |= Buttons.A;
                if (f%61==0) button |= Buttons.X;
                if (f%100==0) button |= Buttons.RightShoulder;
            }
            else if (phase=="MainMenu/Rollcall")
            {
                if (f==78 || f==128) button = Buttons.A;
                if (host && f>=175 && f%60==0) button = Buttons.Start;
            }
            else if (host)
            {
                if (phase=="MainMenu/PressStart" && f%60==45) button = Buttons.Start;
                if (phase=="MainMenu/Main")
                {
                    if (mode!="versus" && f==65) button = Buttons.DPadRight;
                    if (f>=95 && (f-95)%90==0) button = Buttons.A;
                }
                if (phase=="MainMenu/CoOp")
                {
                    if (mode=="dark" && f==65) button = Buttons.DPadRight;
                    if (f>=95 && (f-95)%90==0) button = Buttons.A;
                }
                if ((phase=="MainMenu/VersusOptions" || phase=="MapScene") && f%75==60) button = Buttons.A;
            }
            return new Pad {KeysDown = button};
        }
    }
}
