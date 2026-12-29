using System;
using System.IO;
using System.IO.Pipes;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using System.Windows.Forms;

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
        static string logic;
        static BinaryReader reader;
        static BinaryWriter writer;
        static PipeStream stream;
        static readonly Queue<byte[]> messages = new Queue<byte[]>();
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
                Program.Play(new Frames(host, Send, Poll), dlc, 170371);
                // The leading process can exit up to five frames before its peer.
                // Keep the pipe open until the trailing process has sent its last input.
                var deadline = Stopwatch.StartNew();
                while (Volatile.Read(ref received) < limit + 1)
                {
                    if (ended || deadline.ElapsedMilliseconds > 5000) throw new IOException("Missing final peer samples.");
                    Thread.Sleep(1);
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
                    var p = reader.ReadBytes(22);
                    if (p.Length!=22) throw new EndOfStreamException();
                    if (!host && received > 0 && received % 240 == 0) Thread.Sleep(130);
                    lock(messages) messages.Enqueue(p);
                    Interlocked.Increment(ref received);
                }
            }
            catch (Exception ex) {failure = ex; ended = true;}
        }
        static byte[] Poll()
        {
            lock(messages)
            {
                if (messages.Count!=0) return messages.Dequeue();
                if (ended) throw new IOException("Test peer closed.",failure);
                return null;
            }
        }
        static void Send(byte[] data) { writer.Write(data); writer.Flush(); }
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
