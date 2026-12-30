using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using TF.EX.Domain.Extensions;
using TF.EX.Domain.Interop;
using TowerFall;

namespace QuiverCoop;

/// <summary>
/// Keeps the real Quest round logic while handing session initialization and
/// first-round timing to TF.EX.
/// </summary>
public static class QuestSession
{
    private const int SacredGroundLevel = 0;

    static Random waveSeeds;
    internal static void Install(Harmony harmony)
    {
        // These shuffles create their own random sources outside TF.State's tracked RNG.
        var group = AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(QuestControl),"SpawnGroup"));
        var hook = new HarmonyMethod(typeof(QuestSession),nameof(SeedShuffles));
        harmony.Patch(AccessTools.Method(typeof(QuestControl),"LoadSpawns"),transpiler:hook);
        harmony.Patch(group,transpiler:hook);
    }

    static IEnumerable<CodeInstruction> SeedShuffles(IEnumerable<CodeInstruction> instructions)
    {
        var ctor=AccessTools.Constructor(typeof(Random),Type.EmptyTypes);
        int replaced=0;
        foreach(var instruction in instructions)
        {
            if (instruction.opcode==OpCodes.Newobj && Equals(instruction.operand,ctor))
            {
                instruction.opcode=OpCodes.Call;
                instruction.operand=AccessTools.Method(typeof(QuestSession),nameof(ShuffleSource));
                replaced++;
            }
            yield return instruction;
        }
        if(replaced==0) throw new InvalidOperationException("Quest shuffle hook is incompatible with this build.");
    }

    static Random ShuffleSource() => Campaign.Active && waveSeeds!=null ? new Random(waveSeeds.Next()) : new Random();

    /// <summary>
    /// Selects Sacred Ground while retaining the custom TF.EX mode identity.
    /// </summary>
    internal static void Prepare(MatchSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        waveSeeds = new Random(StateApi.Current.GetSeed());
        settings.LevelSystem = GameData.QuestLevels[SacredGroundLevel].GetLevelSystem();
        settings.QuestHardcoreMode = false;
        settings.MatchLength = MatchSettings.MatchLengths.Standard;
    }

    /// <summary>
    /// Creates Quest logic without replacing TF.EX's custom netplay mode.
    /// </summary>
    public static RoundLogic Create(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return new NetplayQuestRoundLogic(session);
    }

    /// <summary>
    /// Runs native Quest initialization/spawn once the netplay session is ready.
    /// </summary>
    public static void Spawn(RoundLogic round)
    {
        if (round is NetplayQuestRoundLogic questRound)
        {
            questRound.SpawnNativeRound();
            return;
        }

        Campaign.Log($"Quest spawn ignored for {round?.GetType().FullName ?? "null round"}.");
    }

    private sealed class NetplayQuestRoundLogic : QuestRoundLogic, TF.EX.Domain.Ports.IRoundPlayerSpawner
    {
        private bool nativeRoundSpawned;

        public NetplayQuestRoundLogic(Session session)
            : base(session)
        {
        }

        public override void OnLevelLoadFinish()
        {
            nativeRoundSpawned = false;

            if (!Session.MatchSettings.Mode.IsNetplay())
            {
                SpawnNativeRound();
                return;
            }

            // Init the TF.EX session here, but defer Quest's native player/HUD
            // setup until TF.EX has established the peer seats.
            NetplayGameModes.OnLevelLoadFinish(this, () => SpawnNativeRound());
        }

        public void SpawnRoundPlayers()
        {
            SpawnNativeRound();
        }

        public void SpawnRoundPlayersOnly()
        {
            SpawnNativeRound();
        }

        internal void SpawnNativeRound()
        {
            if (nativeRoundSpawned)
            {
                return;
            }

            nativeRoundSpawned = true;
            // The first tower's tutorial waits for each PC's own menu confirmation.
            // Use the game's existing quick-start sequence to keep both peers in step.
            bool previous = RoundLogic.Restarted;
            RoundLogic.Restarted = true;
            try { base.OnLevelLoadFinish(); }
            finally { RoundLogic.Restarted = previous; }
        }
    }
}
