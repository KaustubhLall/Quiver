using System.Reflection;
using System.Runtime.Loader;
using FortRise;
using HarmonyLib;
using Microsoft.Extensions.Logging;

namespace QuiverCoop;

// FortRise enumerates all module types before resolving dependencies. Keep this
// entry point independent, and bind the integration to the active TF.EX instance.
public sealed class QuiverModule : Mod
{
    public QuiverModule(IModContent content, IModuleContext context, ILogger logger) : base(content, context, logger)
    {
        var harmony = new Harmony("KaustubhLall.QuiverCoop");
        var bridge = new Bridge();
        Action<Mod,Harmony> unload = null;
        OnInitialize = _ =>
        {
            using var bytes = typeof(QuiverModule).Assembly.GetManifestResourceStream("QuiverCoop.Integration.dll");
            var entry = bridge.LoadFromStream(bytes).GetType("QuiverCoop.Campaign", true);
            unload = entry.GetMethod("Unload").CreateDelegate<Action<Mod,Harmony>>();
            entry.GetMethod("Install").CreateDelegate<Action<Mod,Harmony>>()(this,harmony);
        };
        OnUnload = _ =>
        {
            unload?.Invoke(this,harmony);
            unload = null;
            bridge.Unload();
        };
    }

    sealed class Bridge() : AssemblyLoadContext("QuiverCoop.Integration",isCollectible:true)
    {
        protected override Assembly Load(AssemblyName name)
        {
            if (name.Name is not ("TF.EX.Domain" or "TF.EX.API" or "TF.EX.Patchs" or "TF.EX.Core" or "TF.EX.Common"))
                return null;
            var ex = AssemblyLoadContext.All.Single(c=>c.Name=="TF.EX");
            return ex.LoadFromAssemblyName(name);
        }
    }
}
