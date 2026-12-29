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
            byte[] hello = null;
            int hostSeed = Program.Handshake(true,true, b1 => hello = b1, () => new byte[] {81,86,1,1,0,0,0,0});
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
            var a = new Queue<byte[]>();
            var b = new Queue<byte[]>();
            var host = new Frames(true,a.Enqueue,b.Dequeue);
            var guest = new Frames(false,b.Enqueue,a.Dequeue);
            var x = new GamePadState[2];
            var y = new GamePadState[2];
            for (int i=0;i<10000;i++)
            {
                host.Step(new Pad { KeysDown = i%2==0 ? Buttons.A : Buttons.X, X=(short)i }, i, x);
                guest.Step(new Pad { KeysDown = Buttons.DPadUp, RT=255 }, i, y);
                Check(x[0]==y[0] && x[1]==y[1]);
                if (i>=Frames.Delay)
                {
                    Check(x[0].IsButtonDown((i-Frames.Delay)%2==0 ? Buttons.A : Buttons.X));
                    Check(x[1].DPad.Up==ButtonState.Pressed && x[1].Triggers.Right==1);
                }
            }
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
            Program.Log("PASS: 10000 paired input frames, order/delay, malformed packet and drift rejection, virtual pads, isolated render RNG.");
        }
    }
}
