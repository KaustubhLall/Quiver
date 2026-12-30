using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Diagnostics;

namespace Quiver
{
    // A fixed data schema. Never accept a file name, type, field name or game
    // object from another computer. Each copy is specific to two Steam accounts.
    internal sealed class Progress
    {
        const int Magic = 0x31505651, Capacity = 32;
        static readonly string[] Options = ("MusicVolume SFXVolume Fullscreen GamepadVibration HoldToPause ShowTips " +
            "ReplayMode CanSkipReplays ShowInputDuringReplays RemoveSlowMotionWaveEffect RemoveScrollEffects " +
            "RemoveScreenFlashEffects VerticalSync GamepadDiscovery").Split(' ');
        static readonly string[] Unlocks = ("Moonstone SunkenCity TowerForge Ascension WhiteArcherRevealed YellowArcherRevealed " +
            "PurpleArcherRevealed WhiteArcherIntro YellowArcherIntro CyanArcherIntro PurpleArcherIntro AscensionBoxOpen GunnStyle").Split(' ');
        static readonly string[] Quest = "Revealed CompletedNormal CompletedHardcore CompletedNoDeaths Best1PTime Best2PTime TotalDeaths TotalAttempts".Split(' ');
        static readonly string[] Dark = ("Revealed CompletedNormal CompletedHardcore CompletedLegendary EarnedEye EarnedGoldEye " +
            "Best1PTime Best2PTime Best3PTime Best4PTime Most1PCurses Most2PCurses Most3PCurses Most4PCurses Deaths Attempts").Split(' ');
        static readonly string[] Fields = Options.Concat(Unlocks)
            .Concat(Enumerable.Repeat(Quest,Capacity).SelectMany(a=>a))
            .Concat(Enumerable.Repeat(Dark,Capacity).SelectMany(a=>a)).ToArray();
        static readonly int Length = 8+Fields.Length*8+32;
        readonly long[] values = new long[Fields.Length];
        int settingsRevision;
        byte[] saved;
        string path;
        object game;
        bool applied, warned;

        static byte[] Digest(byte[] bytes,int length)
        { using (var hash=SHA256.Create()) return hash.ComputeHash(bytes,0,length); }
        internal static string PairId(ulong first, ulong second)
        {
            var pair = BitConverter.GetBytes(Math.Min(first,second)).Concat(BitConverter.GetBytes(Math.Max(first,second))).ToArray();
            return BitConverter.ToString(Digest(pair,pair.Length)).Replace("-","");
        }
        static long Limit(string field)
        {
            if (field.EndsWith("Volume")) return 1000;
            if (field=="ReplayMode") return 2;
            if (field.StartsWith("Best")) return TimeSpan.TicksPerDay*30L;
            if (field.StartsWith("Most")) return 1000;
            if ((field.EndsWith("Deaths") && field!="CompletedNoDeaths") || field.EndsWith("Attempts")) return 1000000000L;
            return 1;
        }
        internal byte[] Encode()
        {
            var bytes = new byte[Length];
            using (var writer = new BinaryWriter(new MemoryStream(bytes)))
            {
                writer.Write(Magic);
                writer.Write(settingsRevision);
                foreach (long v in values) writer.Write(v);
                writer.Write(Digest(bytes,Length-32));
            }
            return bytes;
        }
        internal static Progress Decode(byte[] bytes)
        {
            if (bytes==null || bytes.Length!=Length || BitConverter.ToInt32(bytes,0)!=Magic ||
                !Digest(bytes,Length-32).SequenceEqual(bytes.Skip(Length-32)))
                throw new InvalidDataException("Invalid Quiver profile format or checksum.");
            var result = new Progress();
            result.settingsRevision = BitConverter.ToInt32(bytes,4);
            if (result.settingsRevision<0 || result.settingsRevision>100000000)
                throw new InvalidDataException("Invalid settings version.");
            for (int i=0;i<Fields.Length;i++)
            {
                long v=BitConverter.ToInt64(bytes,8+i*8);
                if (v<0 || v>Limit(Fields[i])) throw new InvalidDataException("Invalid profile field " + Fields[i]);
                result.values[i]=v;
            }
            return result;
        }
        internal static Progress Merge(Progress host,Progress guest)
        {
            var merged = new Progress();
            var settings = guest.settingsRevision>host.settingsRevision ? guest : host;
            merged.settingsRevision=settings.settingsRevision;
            for (int i=0;i<Fields.Length;i++)
            {
                long a=host.values[i], b=guest.values[i];
                if (i<Options.Length) merged.values[i]=settings.values[i];
                else if (Fields[i].StartsWith("Best") && a>0 && b>0) merged.values[i]=Math.Min(a,b);
                else merged.values[i]=Math.Max(a,b);
            }
            return merged;
        }
        static Progress Read(string file)
        {
            if (new FileInfo(file).Length!=Length) throw new InvalidDataException("Unexpected profile size.");
            return Decode(File.ReadAllBytes(file));
        }
        internal static Progress Open(string file)
        {
            if (!File.Exists(file)) return File.Exists(file+".bak") ? Read(file+".bak") : new Progress();
            try { return Read(file); }
            catch (InvalidDataException)
            {
                if (!File.Exists(file+".bak")) throw;
                var recovered=Read(file+".bak");
                File.Move(file,file+"."+Guid.NewGuid().ToString("N")+".bad");
                Program.Log("Restored previous Quiver profile from backup.");
                return recovered;
            }
        }
        internal static Progress Connect(string file, bool host, Action<byte[]> send, Func<byte[]> poll)
        {
            var local=Open(file);
            var clock=Stopwatch.StartNew();
            Func<byte[]> read=delegate {
                byte[] b;
                while ((b=poll())==null)
                {
                    if (clock.ElapsedMilliseconds>30000) throw new TimeoutException("No shared progress reply.");
                    Lobby.CheckCancel(); FrameTimer.Pause(2);
                }
                return b;
            };
            send(local.Encode());
            var other=Decode(read());
            var profile=host ? Merge(local,other) : Merge(other,local);
            var data=profile.Encode();
            var check=Digest(data,data.Length);
            send(check);
            if (!read().SequenceEqual(check)) throw new InvalidDataException("Progress disagreement. Reconnect both players.");
            profile.path=file;
            Program.Log("Paired progress agreed. " + (profile.settingsRevision==0 ? "New adventure." : "Restoring shared settings and unlocks."));
            return profile;
        }

        // Apply only to the isolated, verified in-memory instance. Runtime
        // fields outside this list (including Steam stats) never participate.
        static object Field(object target,string name)
        { return target.GetType().GetField(name).GetValue(target); }
        bool Map(object target,string[] names,int start,bool load)
        {
            bool changed=false;
            for (int n=0;n<names.Length;n++)
            {
                int i=start+n;
                var field=target.GetType().GetField(names[n]);
                Type type=field.FieldType;
                if (load)
                {
                    object v;
                    if (type==typeof(float)) v=values[i]/1000f;
                    else if (type.IsEnum) v=Enum.ToObject(type,values[i]);
                    else v=Convert.ChangeType(values[i],type);
                    field.SetValue(target,v);
                }
                else
                {
                    var raw=field.GetValue(target);
                    long v=type==typeof(float) ? (long)Math.Round((float)raw*1000) : Convert.ToInt64(raw);
                    if (v<0 || v>Limit(names[n])) throw new InvalidDataException("Unsupported value for "+names[n]);
                    if (values[i]!=v) { changed=true; values[i]=v; }
                }
            }
            return changed;
        }
        void Towers(string name,string[] fields,int start,bool load)
        {
            var list=Field(Field(game,name),"Towers") as Array;
            if (list==null) return;
            if (list.Length>Capacity) throw new InvalidDataException("Unsupported tower count.");
            for (int n=0;n<list.Length;n++) Map(list.GetValue(n),fields,start+n*fields.Length,load);
        }
        void Transfer(bool load)
        {
            int first=Options.Length;
            Map(Field(game,"Unlocks"),Unlocks,first,load);
            first+=Unlocks.Length;
            Towers("Quest",Quest,first,load);
            Towers("DarkWorld",Dark,first+Capacity*Quest.Length,load);
        }
        internal void LoadOptions(object options)
        { if (settingsRevision!=0) Map(options,Options,0,true); }
        internal void Attach(object instance)
        {
            if (applied) return;
            game=instance;
            if (settingsRevision!=0)
            {
                Transfer(true);
                var quest=Field(Field(game,"Quest"),"Towers") as Array;
                if (quest!=null && quest.Length!=0)
                {
                    var first=quest.GetValue(0);
                    first.GetType().GetField("Revealed").SetValue(first,true);
                }
            }
            applied=true;
            Save();
        }
        internal void Save()
        {
            if (!applied) return;
            try
            {
                if (Map(Field(game,"Options"),Options,0,false) || settingsRevision==0) settingsRevision++;
                Transfer(false);
                byte[] bytes=Encode();
                if (saved!=null && saved.SequenceEqual(bytes)) return;
                if (path!=null)
                {
                    File.WriteAllBytes(path+".new",bytes);
                    if (File.Exists(path)) File.Replace(path+".new",path,path+".bak");
                    else File.Move(path+".new",path);
                }
                saved=bytes;
                warned=false;
            }
            catch (Exception error)
            {
                if (!warned) Program.Log("WARNING: Quiver progress write failed. " + error.Message);
                warned=true;
            }
        }
    }
}
