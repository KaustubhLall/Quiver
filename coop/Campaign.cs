using FortRise;
using HarmonyLib;
using MonoMod.ModInterop;
using Room = TF.EX.Domain.Models.WebSocket;
using TF.EX.API;
using TF.EX.Domain;
using TF.EX.Domain.Extensions;
using TF.EX.Domain.Interop;
using TF.EX.Domain.Models;
using TF.EX.Domain.Services;
using TowerFall;
using Input = TF.EX.Domain.Models.Input;

namespace QuiverCoop;

[ModImportName("TF.State.API")]
public static class StateHooks
{
#pragma warning disable CS0649
    public static Action RegisterRng;
    public static Action UnregisterRng;
#pragma warning restore CS0649
}

public static class Campaign
{
    const string Name = "Quest Preview";
    static string modeId;
    static readonly string Probe = Environment.GetEnvironmentVariable("QUIVER_PROBE");
    static readonly bool IsProbe = Probe is "host" or "guest";
    static readonly int Target = int.TryParse(Environment.GetEnvironmentVariable("QUIVER_PROBE_TICKS"), out int n) ? Math.Clamp(n,300,16000) : 1200;
    static readonly string LogFile = Path.Combine(AppContext.BaseDirectory, "QuiverCoop.log");
    static int waits, samples, ticks, playersSeen, ghostSeen, controlsSeen;
    static bool local, stopping;
    static string lastScene;
    static readonly object logLock = new();
    internal static bool Active {get; private set;}
    internal static void Log(string message)
    {
        lock (logLock) File.AppendAllText(LogFile, $"{DateTime.UtcNow:O} {message}\n");
    }
    internal static void Stop(string reason)
    {
        if (stopping) return;
        stopping = true;
        Log("STOP "+reason);
        TFGame.Instance.Exit();
    }

    static HarmonyMethod H(string name) => new(typeof(Campaign),name);
    public static void Install(Mod mod, Harmony harmony)
    {
        File.WriteAllText(LogFile, "");
        Log("Initializing QuiverCoop on " + RiseCore.FortRiseVersion);
        typeof(StateHooks).ModInterop();
        if(StateHooks.RegisterRng == null || StateHooks.UnregisterRng==null)
            throw new InvalidOperationException("Missing TF.State RNG hooks.");
        modeId = ModExports.RegisterGameMode(mod,Name,false,2,QuestSession.Create,QuestSession.Spawn);
        if (string.IsNullOrWhiteSpace(modeId)) throw new InvalidOperationException("Unable to register preview mode");
        harmony.Patch(AccessTools.Method(typeof(MapScene),"StartSession"), prefix: H(nameof(BeforeStart)));
        harmony.Patch(AccessTools.Method(typeof(NetplayGameModes),"Selected"),prefix:H(nameof(SelectLocal)));
        harmony.Patch(AccessTools.Method(typeof(NetplayManager),"OnSessionEstablished"),postfix:H(nameof(Established)));
        harmony.Patch(AccessTools.Method(typeof(TFGame),"Update"),postfix:H(nameof(AfterGame)));
        harmony.Patch(AccessTools.Method(typeof(Level),"Update"),prefix:H(nameof(BeforeLevel)),postfix:H(nameof(AfterLevel)),finalizer:H(nameof(AfterRandom)));
        // TF.EX suppresses local focus-loss pauses for lobbies. The two-process
        // probe uses no matchmaking room, so apply that same rule to it.
        if(IsProbe) harmony.Patch(AccessTools.Method(typeof(Level),"HandlePausing"),prefix:H(nameof(ProbePause)));
        QuestSession.Install(harmony);
        ConfirmedInputs.Install(harmony);
        Log("Registered " + modeId);
    }

    public static void Unload(Mod mod, Harmony harmony)
    {
        ModExports.UnregisterGameMode(mod,Name);
        harmony.UnpatchAll(harmony.Id);
    }

    static bool ProbePause()=>!local || !Active;

    static bool SelectLocal(ref NetplayGameMode __result)
    {
        if (!local || !Active) return true;
        __result = NetplayGameModes.Resolve(modeId);
        return false;
    }

    static bool BeforeStart()
    {
        return PrepareRoom(ServiceCollections.ResolveMatchmakingService().GetOwnLobby());
    }

    static bool PrepareRoom(Room.Lobby lobby)
    {
        if (lobby.IsEmpty || lobby.GameData.Mode != modeId || MainMenu.CurrentMatchSettings?.Mode.IsNetplay()!=true) return true;
        if (!lobby.IsPrivate || lobby.IsSeriesLobby || lobby.SessionPlayers.Count != 2 ||
            lobby.SessionPlayers.Select(p=>p.RoomPeerId).Distinct().Count()!=2 ||
            lobby.Spectators.Count!=0 || ServiceCollections.ResolveInputService().GetLocalPlayerCount()!=1)
        {
            Stop("Use a private two-player room, one archer per PC, no spectators or series.");
            return false;
        }
        StateApi.Current.SetSeed(lobby.GameData.Seed);
        Start(MainMenu.CurrentMatchSettings);
        return true;
    }

    static void Start(MatchSettings settings)
    {
        if(!GameData.DarkWorldDLC) throw new InvalidOperationException("Dark World is required by TF.EX.");
        // Lockstep already buffers for the peer. Avoid adding the Versus delay a second time.
        ServiceCollections.ResolveNetplayManager().SetSessionInputDelay(0);
        Active = true;
        ticks = samples = playersSeen = ghostSeen = controlsSeen = 0;
        ConfirmedInputs.Reset();
        QuestSession.Prepare(settings);
        StateApi.Current.SetInstantReplay(false);
        Log($"Prepared {settings.LevelSystem.GetType().Name}, {settings.Mode}, local={local}.");
    }

    static void LaunchProbe()
    {
        local = true;
        bool first=Probe=="host";
        var manager = ServiceCollections.ResolveNetplayManager();
        int offset = int.TryParse(Environment.GetEnvironmentVariable("QUIVER_PROBE_DELAY"), out int ms) && ms>0 ? 10:0;
        manager.SetLocalMode("127.0.0.1:"+((first?39452:39451)+offset),(ushort)(first?39451:39452),
            first?PlayerDraw.Player1:PlayerDraw.Player2);

        ServiceCollections.ResolveReplayService().Initialize();
        for(int i=0; i<4;i++)
        {
            TFGame.Players[i]=i<2;
            TFGame.Characters[i]=i;
            if(i<2) TFGame.PlayerInputs[i]=new KeyboardInput();
        }
        var settings=MainMenu.VersusMatchSettings ?? MatchSettings.GetDefaultVersus();
        MainMenu.VersusMatchSettings=settings;
        if(!settings.ApplyNetplayMode()) throw new InvalidOperationException("TF.EX netplay mode not found");
        MainMenu.CurrentMatchSettings=settings;
        var room = new Room.Lobby
        {
            Kind=nameof(Room.LobbyKind.Private),
            GameData=new Room.GameData {Mode=modeId, Seed=3279, MapId=0},
            Players=[new Room.Player {Seat=0, RoomPeerId="probe1"},new Room.Player {Seat=1, RoomPeerId="probe2"}]
        };
        if (NetplayGameModes.MissingMode(room)!=null || !PrepareRoom(room) || !Active)
            throw new InvalidOperationException("TF.EX could not select the private Quest mode.");
        Log("Local fixture passed the private lobby checks.");
        var session = new Session(settings);
        Log("Starting Quest session");
        session.StartGame();
        StateApi.Current.ResetRng();
        StateApi.Current.PurgeCache();
    }

    static void Established(RoundLogic __0)
    {
        if(!Active) return;
        Log($"Session established. local={local}, seat={ServiceCollections.ResolveNetplayManager().LocalSeat}");
        if(local) QuestSession.Spawn(__0);
    }

    static void AfterGame(TFGame __instance)
    {
        if(stopping) return;
        var scene=__instance.Scene;
        string type=scene?.GetType().Name;
        if(lastScene!=type)
        {
            Log("Scene "+type);
            lastScene=type;
        }
        if(IsProbe && !local && scene is MainMenu && TFGame.GameLoaded && ++waits>=35)
        {
            try{ LaunchProbe(); } catch(Exception ex){ Stop(ex.ToString()); }
        }
        if(Active && scene is MainMenu && ticks>0)
        {
            Active=false;
            ServiceCollections.ResolveNetplayManager().ClearSessionInputDelay();
            ConfirmedInputs.Reset();
            Log("Returned to menu.");
        }
    }

    internal static Input ProbeInput(Input sampled)
    {
        if (!IsProbe) return TF.EX.Domain.CustomComponent.LightPauseMenu.IsOpen ? default : sampled;
        int i=samples++;
        int cycle=i%280;
        var jump=cycle>=40 && cycle<65;
        var shoot=cycle>=135 && cycle<147;
        return new Input {
            move_x=cycle<85 ? (Probe=="host"?1:-1) : cycle<170 ? (Probe=="host"?-1:1) : 0,
            jump_pressed=cycle==40?1:0, jump_check=jump?1:0,
            shoot_pressed=cycle==135?1:0, shoot_check=shoot?1:0
        };
    }

    static void BeforeLevel(Level __instance,out bool __state)
    {
        __state=Active && !stopping && ServiceCollections.ResolveNetplayManager().IsSynchronized();
        if(__state)
        {
            MonoMod.Utils.DynamicData.For(__instance).Set("FrameCounter",(float)ConfirmedInputs.Committed);
            StateHooks.RegisterRng();
        }
    }

    static void AfterRandom(bool __state)
    {
        if(__state) StateHooks.UnregisterRng();
    }

    static void AfterLevel(Level __instance)
    {
        if(!Active || stopping || !ServiceCollections.ResolveNetplayManager().IsSynchronized()) return;
        if (ConfirmedInputs.Committed != ticks+1) { Stop($"Unexpected Quest tick {ticks+1}, {ConfirmedInputs.Stats}"); return; }
        ticks++;
        if(ticks%20!=0 && ticks!=1 && ticks!=Target) return;
        var players=__instance.Players.OfType<TowerFall.Player>().OrderBy(p=>p.PlayerIndex).ToArray();
        var enemies=__instance.GetAll<TowerFall.Ghost>().ToArray();
        var controls=__instance.Get<QuestControl>();
        if(players.Length==2)playersSeen++;
        if(enemies.Length>0)ghostSeen++;
        if(controls!=null)controlsSeen++;
        if(IsProbe || ticks%600==0)
        {
            var pos=string.Join("/",players.Select(p=>$"{p.PlayerIndex}@{p.X},{p.Y}"));
            var ghosts=string.Join("/",enemies.Select(p=>$"{p.X},{p.Y}"));
            var inputs=ServiceCollections.ResolveInputService();
            var round=(QuestRoundLogic)__instance.Session.RoundLogic;
            Log($"CHECK tick={ticks} players={pos} ghosts={ghosts} controller={controls!=null} wave={round.CurrentWave} started={round.RoundStarted} frozen={__instance.Frozen} paused={__instance.Paused} delta={Monocle.Engine.TimeMult} input={inputs.GetCurrentInput(0).move_x}/{inputs.GetCurrentInput(1).move_x}");
        }
        if(IsProbe && ticks>=Target)
        {
            Log($"END tick={ticks} players={playersSeen} ghosts={ghostSeen} control={controlsSeen} sampled={samples} {ConfirmedInputs.Stats}");
            stopping=true;
            TFGame.Instance.Exit();
        }
    }
}
