using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Quiver
{
    internal static class Verify
    {
        static void Check(bool ok) { if (!ok) throw new Exception("Quiver self-check failed."); }
        static void Reject(Action f)
        {
            try { f(); } catch (InvalidDataException) { return; }
            throw new Exception("Bad packet accepted.");
        }
        internal static void Run(Assembly asm)
        {
            Hooks.Init(asm,1234);
            foreach (string name in new[]{"KeyboardConfigMenu.Update","KeyboardConfigMenu.Render","Options.AfterLoad","SaveData.Verify"})
            {
                var parts=name.Split('.');
                var method=asm.GetType("TowerFall."+parts[0],true).GetMethod(parts[1]);
                System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(method.MethodHandle);
            }
            var editor=new Bindings(null);
            var empty=default(GamePadState);
            editor.Edit(new KeyboardState(),empty,true);
            Check(editor.Edit(new KeyboardState(Keys.Enter),empty,true).KeysDown==0 && editor.Listening);
            editor.Edit(new KeyboardState(),empty,true);
            Check(editor.Edit(new KeyboardState(Keys.J),empty,true).KeysDown==0 && !editor.Listening);
            Check(editor.Translate(new KeyboardState(Keys.J))==Buttons.A);
            Check(editor.Edit(new KeyboardState(Keys.Escape),empty,true).KeysDown==Buttons.B);
            Check(Progress.PairId(2,3)==Progress.PairId(3,2));
            var profile=new Progress().Encode();
            Check(Progress.Decode(profile).Encode().Length==profile.Length);
            profile[12]^=1;
            Reject(delegate { Progress.Decode(profile); });
            Program.Log("PASS: keyboard editor, menu and save hooks, stable pairing and profile checksum.");
            byte[] hello = null;
            int hostSeed = Program.Handshake(true,true, b1 => hello = b1, () => new byte[] {81,86,2,1,0,0,0,0});
            Reject(delegate { Program.Handshake(true,true, b1 => {}, () => new byte[] {81,86,1,1,0,0,0,0}); });
            byte[] reply = null;
            int guestSeed = Program.Handshake(false,true, b1 => reply = b1, () => hello);
            Check(hostSeed > 0 && hostSeed == guestSeed && BitConverter.ToInt32(reply,4)==0);
            Reject(delegate { Program.Handshake(true,true, b1 => {}, () => hello); });
            Reject(delegate { Program.Handshake(false,true, b1 => {}, () => reply); });
            Reject(delegate { Program.Handshake(false,false, b1 => {}, () => hello); });
            Reject(delegate { Program.Handshake(false,true, b1 => {}, () => new byte[7]); });
            var tagged = Lobby.EncodePacket(234,hello);
            Check(Lobby.DecodePacket(235,tagged)==null && Lobby.DecodePacket(234,new byte[8])==null);
            Check(BitConverter.ToInt32(Lobby.DecodePacket(234,tagged),4)==hostSeed);
            Program.Log("PASS: host and guest seed agreement, role/content mismatch, truncated hello, wrong lobby rejection.");
            Check(Timing.Choose(20)==2 && Timing.Choose(60)==3 && Timing.Choose(80)==3 &&
                Timing.Choose(95)==4 && Timing.Choose(250)==6);
            Reject(delegate { Timing.Calibrate(false, b1 => {}, () => new byte[] {81,86,2,1,0}); });
            for (int delay=Timing.Min; delay<=Timing.Max; delay++)
            {
                var a = new Queue<byte[]>();
                var b = new Queue<byte[]>();
                byte[] old = null;
                var host = new Frames(true, delegate(byte[] data) {
                    int n = BitConverter.ToInt32(data,4);
                    if (n%7==1) return; // Omit one packet.
                    a.Enqueue(data);
                    if (n%11==5) { a.Enqueue(data); a.Enqueue(old); }
                    old = data;
                }, () => b.Count==0 ? null : b.Dequeue(),delay);
                var guest = new Frames(false,b.Enqueue,() => a.Count==0 ? null : a.Dequeue(),delay);
                var x = new GamePadState[2];
                var y = new GamePadState[2];
                for (int i=0;i<10000;i++)
                {
                    host.Step(new Pad { KeysDown = i%2==0 ? Buttons.A : Buttons.X, X=(short)i }, i, x);
                    guest.Step(new Pad { KeysDown = Buttons.DPadUp, RT=255 }, i, y);
                    Check(x[0]==y[0] && x[1]==y[1]);
                    if (i>=delay)
                    {
                        Check(x[0].IsButtonDown((i-delay)%2==0 ? Buttons.A : Buttons.X));
                        Check(x[1].DPad.Up==ButtonState.Pressed && x[1].Triggers.Right==1);
                    }
                }
                Check(guest.Recovered>1000);
            }
            var bad = new Frames(true,b1=>{},()=>null,3);
            Reject(delegate { bad.Receive(new byte[2]); });
            Reject(delegate { bad.Receive(new Pad().Pack(7,0)); });
            bad.Receive(new Pad().Pack(0,0));
            var invalid = new byte[44];
            Buffer.BlockCopy(new Pad().Pack(1,1),0,invalid,0,22);
            Reject(delegate { bad.Receive(invalid); });
            Buffer.BlockCopy(new Pad().Pack(0,3),0,invalid,22,22);
            Reject(delegate { bad.Receive(invalid); });
            var packet = new Pad().Pack(3,9);
            Reject(delegate { Pad.Unpack(packet,4,9); });
            Reject(delegate { Pad.Unpack(packet,3,8); });
            Reject(delegate { Pad.Unpack(new byte[2],3,9); });
            packet[15] = 255;
            Reject(delegate { Pad.Unpack(packet,3,9); });
            Check(Hooks.GetPad(PlayerIndex.One).IsConnected && Hooks.GetPad(PlayerIndex.Two).IsConnected &&
                  !Hooks.GetPad(PlayerIndex.Three).IsConnected);
            var calc = asm.GetType("Monocle.Calc");
            var field = calc.GetField("Random", BindingFlags.Static | BindingFlags.Public);
            object original = field.GetValue(null);
            Hooks.BeginRender(); Check(original!=field.GetValue(null)); Hooks.EndRender(); Check(original==field.GetValue(null));
            Program.Log("PASS: 50000 paired frames, 2-6 frame delays, loss/reordering, malformed history and drift rejection, virtual pads, isolated render RNG.");
#if SIMULATION
            LocalDataTest.Run(asm);
            NetworkTest.Run();
#endif
        }
    }
}
