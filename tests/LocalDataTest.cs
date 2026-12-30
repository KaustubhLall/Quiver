using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework.Input;

namespace Quiver
{
    internal static class LocalDataTest
    {
        static void Check(bool ok) { if (!ok) throw new Exception("Profile or keyboard check failed."); }
        static void Set(object target,string field,object v)
        { target.GetType().GetField(field).SetValue(target,v); }
        static object Get(object target,string field)
        { return target.GetType().GetField(field).GetValue(target); }

        // Real option, unlock and tower types from the verified in-memory assembly.
        // Never invoke the game's file or account APIs.
        sealed class Data
        {
            public object Options, Unlocks, Quest, DarkWorld;
            public Data(Assembly a)
            {
                Options=Activator.CreateInstance(a.GetType("TowerFall.Options"));
                Unlocks=Activator.CreateInstance(a.GetType("TowerFall.UnlockData"));
                Quest=Create(a,"Quest");
                DarkWorld=Create(a,"DarkWorld");
            }
            static object Create(Assembly a,string name)
            {
                object stats=Activator.CreateInstance(a.GetType("TowerFall."+name+"Stats"));
                Type tower=a.GetType("TowerFall."+name+"TowerStats");
                var levels=Array.CreateInstance(tower,4);
                for (int i=0;i<levels.Length;i++) levels.SetValue(Activator.CreateInstance(tower),i);
                Set(stats,"Towers",levels);
                return stats;
            }
            public object Level(int n) { return ((Array)Get(Quest,"Towers")).GetValue(n); }
        }
        static Progress[] Connect(string a,string b)
        {
            var qa=new ConcurrentQueue<byte[]>();
            var qb=new ConcurrentQueue<byte[]>();
            Func<ConcurrentQueue<byte[]>,byte[]> get=q=>{byte[] d;return q.TryDequeue(out d)?d:null;};
            var guest=Task.Factory.StartNew(()=>Progress.Connect(b,false,qa.Enqueue,()=>get(qb)));
            var host=Progress.Connect(a,true,qb.Enqueue,()=>get(qa));
            Check(host.Encode().SequenceEqual(guest.Result.Encode()));
            return new[]{host,guest.Result};
        }
        static Data Restore(Assembly a,Progress profile)
        {
            var state=new Data(a);
            profile.LoadOptions(state.Options);
            profile.Attach(state);
            return state;
        }
        internal static void Run(Assembly asm)
        {
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            string a=Path.Combine(root,"a.qvp"), b=Path.Combine(root,"b.qvp");
            Check(Progress.PairId(15,29)==Progress.PairId(29,15) && Progress.PairId(15,29)!=Progress.PairId(12,29));
            var p=Connect(a,b);
            var state=Restore(asm,p[0]);
            Set(state.Level(0),"CompletedNormal",true);
            Set(state.Level(1),"Revealed",true);
            Set(state.Level(0),"Best2PTime",18000L);
            Set(state.Level(0),"TotalAttempts",2UL);
            Set(state.Unlocks,"Moonstone",true);
            Set(state.Options,"MusicVolume",0.3f);
            Set(state.Options,"HoldToPause",true);
            p[0].Save();
            // The new host has no file and the old host has the only copy.
            Check(!File.Exists(b));
            p=Connect(b,a);
            var h=Restore(asm,p[0]);
            var g=Restore(asm,p[1]);
            foreach (var d in new[]{h,g})
            {
                Check((bool)Get(d.Level(0),"CompletedNormal") && (bool)Get(d.Level(1),"Revealed"));
                Check((bool)Get(d.Unlocks,"Moonstone") && (bool)Get(d.Options,"HoldToPause"));
                Check((float)Get(d.Options,"MusicVolume")==0.3f);
            }
            Set(h.Level(1),"CompletedHardcore",true);
            Set(g.Level(2),"CompletedNormal",true);
            Set(h.Level(0),"Best2PTime",16000L);
            Set(g.Options,"MusicVolume",0.1f);
            p[0].Save(); p[1].Save();
            p=Connect(a,b);
            state=Restore(asm,p[0]);
            Check((bool)Get(state.Level(1),"CompletedHardcore") && (bool)Get(state.Level(2),"CompletedNormal"));
            Check((long)Get(state.Level(0),"Best2PTime")==16000L && (ulong)Get(state.Level(0),"TotalAttempts")==2UL);
            Check((float)Get(state.Options,"MusicVolume")==0.1f);
            byte[] backup=File.ReadAllBytes(a+".bak");
            File.WriteAllBytes(a,new byte[]{7});
            Check(Progress.Open(a).Encode().SequenceEqual(backup));
            byte[] corrupt=p[0].Encode(); corrupt[32]^=1;
            bool rejected=false;
            try { Progress.Decode(corrupt); } catch (InvalidDataException) { rejected=true; }
            Check(rejected);
            Program.Log("PASS: real game data types, missing copy, host swap, clears, unlocks, times, counters, settings, backup recovery, damaged profiles.");

            foreach (string method in new[]{"Update","Render"})
                RuntimeHelpers.PrepareMethod(asm.GetType("TowerFall.KeyboardConfigMenu").GetMethod(method).MethodHandle);
            string keys=Path.Combine(root,"Quiver.keys");
            var map=new Bindings(keys);
            Func<Keys,Pad> tap=k=>{
                map.Edit(new KeyboardState(),default(GamePadState),true);
                return map.Edit(new KeyboardState(k),default(GamePadState),true);
            };
            Check(tap(Keys.Enter).KeysDown==0 && map.Listening);
            Check(tap(Keys.Escape).KeysDown==0 && !map.Listening);
            Check(tap(Keys.Enter).KeysDown==0 && tap(Keys.J).KeysDown==0 && !map.Listening);
            Check(new Bindings(keys).Translate(new KeyboardState(Keys.J))==Buttons.A);
            Check(map.Translate(new KeyboardState(Keys.Z))==0);
            tap(Keys.Down); tap(Keys.Enter); tap(Keys.J);
            Check(map.Translate(new KeyboardState(Keys.J))==Buttons.X && map.Translate(new KeyboardState(Keys.X))==Buttons.A);
            Check(tap(Keys.Escape).KeysDown==Buttons.B);
            tap(Keys.Back);
            Check(new Bindings(keys).Translate(new KeyboardState(Keys.Z))==Buttons.A);
            Program.Log("PASS: keyboard menu JIT, capture, local persistence, conflict swap, cancel, shared exit, defaults.");
        }
    }
}
