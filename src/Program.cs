using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Globalization;
using Microsoft.Win32;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Steamworks;

[assembly: AssemblyTitle("Quiver")]
[assembly: AssemblyProduct("Quiver")]
[assembly: AssemblyDescription("Two-player netplay launcher for TowerFall Ascension")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: AssemblyInformationalVersion("1.0.0")]

namespace Quiver
{
    internal static class Program
    {
        internal static string Root;
        internal static string KeysPath;
        internal static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Quiver");
        static readonly string Home = AppDomain.CurrentDomain.BaseDirectory;
        static string LogPath = Path.Combine(Home,"Quiver.log");
        static Assembly live;
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern bool SetDllDirectory(string path);
        internal static void Log(string text)
        {
            Console.WriteLine(text);
            File.AppendAllText(LogPath, DateTime.UtcNow.ToString("O") + " " + text + Environment.NewLine);
        }
        static void Match(string file, string expected)
        {
            using (var hash = SHA256.Create())
            using (var input = File.OpenRead(Path.Combine(Root,file)))
                if (BitConverter.ToString(hash.ComputeHash(input)).Replace("-","") != expected)
                    throw new InvalidDataException(file + " does not match the supported Windows Steam build 27632138. Check the game version.");
        }
        static string FindGame()
        {
            var standard = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),@"Steam\steamapps\common\TowerFall");
            if (File.Exists(Path.Combine(standard,"TowerFall.exe"))) return standard;
            string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
            string path = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 251470","InstallLocation",null) as string;
            var locations = new List<string>();
            if (!String.IsNullOrEmpty(path)) locations.Add(path);
            if (!String.IsNullOrEmpty(steam)) locations.Add(Path.Combine(steam,@"steamapps\common\TowerFall"));
            locations.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),@"Steam\steamapps\common\TowerFall"));
            foreach (var folder in locations)
                if (File.Exists(Path.Combine(folder,"TowerFall.exe"))) return Path.GetFullPath(folder);
            if (Console.IsInputRedirected) throw new FileNotFoundException("TowerFall installation not found.");
            Console.Write("Paste the Steam folder containing TowerFall.exe: ");
            return Path.GetFullPath(Console.ReadLine().Trim().Trim('"'));
        }
        static Assembly Resolve(object sender, ResolveEventArgs evt)
        {
            string name = new AssemblyName(evt.Name).Name;
            if (name == "TowerFall") return live;
            if (name == "Steamworks.NET" || name == "SharpDX" || name == "SharpDX.DirectInput")
                return Assembly.LoadFrom(Path.Combine(Root,name+".dll"));
            return null;
        }

        [STAThread]
        static int Main(string[] args)
        {
            try
            {
#if PROBE
                LogPath = Path.Combine(Home, "probe-" + (args.Length > 0 && args[0]=="host" ? "host" : "guest") + ".log");
#endif
                File.WriteAllText(LogPath,"");
                Log("QUIVER 1.0.0  |  two-player TowerFall  |  unofficial");
                Root = FindGame();
                Match("TowerFall.exe","C1CEC3B29B815E1CFC2755E1B471C6BBE37C915E466779E4B5D756C9B873A55D");
                Match("Steamworks.NET.dll","A472B4020C768E7C0D1F650FCF1B0BBCD6A45050B9229C36CD15761DD1C28797");
                Match("CSteamworks.dll","A434CE5C33A4AC4424F2777C80131CF752A4CDAF0459C0A9E2048EC951F9E257");
                Match("steam_api.dll","586EAA7A024EC2DE2AC1D8732E7D5824F3A6EC1467EA0165023F805C06B49925");
                if (File.Exists(Path.Combine(Home,"tf_saveData"))) throw new IOException("Extract Quiver into its own clean folder, away from game files.");
                if (!SetDllDirectory(Root)) throw new IOException("Could not select Steam game dependencies.");
                AppDomain.CurrentDomain.AssemblyResolve += Resolve;
                Directory.SetCurrentDirectory(Root);
                Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
                Thread.CurrentThread.CurrentUICulture = CultureInfo.InvariantCulture;
                live = Patch.Load(Path.Combine(Root,"TowerFall.exe"));
                if (args.Length==1 && args[0]=="--check") { Verify.Run(live); return 0; }
                Environment.SetEnvironmentVariable("SteamAppId","251470");
                Environment.SetEnvironmentVariable("SteamGameId","251470");
                Run(args);
                return 0;
            }
            catch (Exception e)
            {
                string detail = e.GetBaseException().ToString();
                try { Log("Stopped. " + detail); } catch { Console.Error.WriteLine(detail); }
                if (args.Length == 0 && !Console.IsInputRedirected)
                { Console.Write("Press Enter to close."); Console.ReadLine(); }
                return 1;
            }
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Run(string[] args)
        {
            if (!SteamAPI.Init()) throw new InvalidOperationException("Start Steam online and launch TowerFall normally once, then close it and retry.");
            try
            {
                if (!SteamUser.BLoggedOn() || SteamUtils.GetAppID().m_AppId != 251470 ||
                    !SteamApps.BIsSubscribedApp(new AppId_t(251470)))
                    throw new InvalidOperationException("Sign in to Steam with a TowerFall license.");
                bool dlc = SteamApps.BIsDlcInstalled(new AppId_t(337840));
                Log("Steam online. TowerFall license confirmed. Dark World installed: " + dlc);
                if (args.Length == 1 && args[0]=="--steam-check") return;
                if (args.Length == 1 && args[0]=="--lobby-check") { Lobby.CheckPrivateLobby(); return; }
                if (args.Length == 1 && args[0]=="--loopback-check") { Lobby.CheckLoopback(); return; }
#if PROBE
                Probe.Run(args,dlc);
#else
                if (args.Length!=0) throw new ArgumentException("Use Quiver.exe, --check, --steam-check, --lobby-check or --loopback-check.");
                Directory.CreateDirectory(DataDir);
                KeysPath = Path.Combine(DataDir,"Quiver.keys");
                using (var lobby = Lobby.Connect())
                {
                    int seed = Handshake(lobby.IsHost,lobby.BothDlc,lobby.Send,lobby.Poll);
                    Hooks.RouteStats = lobby.RouteStats;
                    Hooks.Profile = Progress.Connect(Path.Combine(DataDir,lobby.PairId+".qvp"),lobby.IsHost,lobby.Send,lobby.Poll);
                    Log("Keyboard settings are local. In Configure Keyboard, press Enter to rebind or Esc to cancel and leave.");
                    Play(delegate {
                        int delay = Timing.Calibrate(lobby.IsHost,lobby.Send,lobby.Poll);
                        return new Frames(lobby.IsHost,lobby.SendFrame,lobby.PollFrame,delay);
                    },lobby.BothDlc,seed);
                }
#endif
            }
            finally { SteamAPI.Shutdown(); }
        }
        internal static int Handshake(bool host, bool bothDlc, Action<byte[]> send, Func<byte[]> poll)
        {
            int seed = host ? new Random().Next(1,int.MaxValue) : 0;
            var hello = new byte[] { 81,86,2, (byte)(bothDlc ? 1 : 0),0,0,0,0 };
            Buffer.BlockCopy(BitConverter.GetBytes(seed),0,hello,4,4);
            send(hello);
            Stopwatch timer = Stopwatch.StartNew();
            byte[] remote;
            while ((remote = poll()) == null)
            {
                if (timer.ElapsedMilliseconds > 30000) throw new TimeoutException("No Steam P2P handshake. Check both connections and retry.");
                Lobby.CheckCancel();
                Thread.Sleep(5);
            }
            if (remote.Length!=8 || remote[0]!=81 || remote[1]!=86 || remote[2]!=hello[2] || remote[3]!=hello[3])
                throw new InvalidDataException("Incompatible session handshake.");
            int other = BitConverter.ToInt32(remote,4);
            if (host ? other!=0 : other<=0) throw new InvalidDataException("Invalid peer role.");
            return host ? seed : other;
        }
        internal static void Play(Func<Frames> prepare, bool dlc, int seed)
        {
            Hooks.Prepare = prepare;
            Hooks.Dlc = dlc;
            Hooks.Init(live,seed);
            Log("Two virtual controllers. F12 exits. Shared progress is stored separately from TowerFall.");
            using (Game game = (Game)Activator.CreateInstance(live.GetType("TowerFall.TFGame"),new object[]{true}))
            {
                game.InactiveSleepTime = TimeSpan.Zero;
                try { game.Run(); }
                finally { Hooks.SaveProgress(); }
            }
            Log("Session ended after " + (Hooks.Sync == null ? 0 : Hooks.Sync.Number) + " frames.");
        }
    }
}
