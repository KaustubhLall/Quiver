using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Quiver
{
    // Only the verified input assembly is transformed, in memory. No game
    // assembly or replacement executable is written or distributed.
    internal static class Patch
    {
        static void Hook(ModuleDefinition mod, Instruction i, string name)
        {
            i.OpCode = OpCodes.Call;
            i.Operand = mod.ImportReference(typeof(Hooks).GetMethod(name));
        }

        public static Assembly Load(string path)
        {
            var changes = new Dictionary<string,int>();
            using (var game = AssemblyDefinition.ReadAssembly(path))
            using (var buffer = new MemoryStream())
            {
                var mod = game.MainModule;
                foreach (var type in mod.GetTypes())
                foreach (var method in type.Methods.Where(m => m.HasBody))
                {
                    var code = method.Body.Instructions;
                    string owner = type.FullName;
                    foreach (var i in code)
                    {
                        var target = i.Operand as MethodReference;
                        if (target == null) continue;
                        string key = target.DeclaringType.FullName + "." + target.Name;
                        string replace = null;
                        switch (key)
                        {
                            case "Microsoft.Xna.Framework.Input.GamePad.GetState": replace = "GetPad"; break;
                            case "Microsoft.Xna.Framework.Input.Keyboard.GetState": replace = "NoKeyboard"; break;
                            case "Microsoft.Xna.Framework.Game.get_IsActive":
                            case "Microsoft.Xna.Framework.Game.get_IsFixedTimeStep": replace = "Enabled"; break;
                            case "System.IO.FileStream..ctor":
                                if (target.Parameters.Count == 2 && target.Parameters[0].ParameterType.FullName=="System.String"
                                    && target.Parameters[1].ParameterType.FullName=="System.IO.FileMode" &&
                                    owner.StartsWith("Monocle.")) replace="OpenContent";
                                break;
                            case "System.Random..ctor":
                                if (target.Parameters.Count == 0 && i.OpCode == OpCodes.Newobj) replace = "NewRandom";
                                break;
                            case "System.Threading.Tasks.TaskFactory.StartNew":
                                if (owner == "TowerFall.TFGame" && method.Name == "Load") replace = "LoadNow";
                                break;
                            case "Monocle.Coroutine.DoNoFrameSkip":
                                if (owner == "TowerFall.LevelLoaderXML") replace = "LoadLevel";
                                break;
                            case "Steamworks.SteamAPI.IsSteamRunning":
                                // Live stats and achievements must not change in an isolated match.
                                if (owner == "TowerFall.GameStats" || owner == "TowerFall.UnlockData" ||
                                    owner == "TowerFall.SaveData" || owner == "TowerFall.ArchivesGlobalStatsPage")
                                    replace = "Disabled";
                                break;
                            case "Steamworks.SteamApps.BIsDlcInstalled": replace = "SharedDlc"; break;
                            case "Steamworks.SteamAPI.Shutdown": replace = "EndGame"; break;
                        }
                        if (replace == null) continue;
                        Hook(mod, i, replace);
                        changes[replace] = changes.ContainsKey(replace) ? changes[replace] + 1 : 1;
                    }
                    if (owner=="TowerFall.KeyboardConfigMenu" && (method.Name=="Update" || method.Name=="Render"))
                    {
                        // Preserve the menu item's normal update and tween machinery.
                        // The stock raw-key wizard can never complete on virtual gamepads.
                        var il = method.Body.GetILProcessor();
                        if (method.Name=="Update")
                        {
                            var update = code.First(i=>i.OpCode==OpCodes.Call && ((MethodReference)i.Operand).Name=="Update");
                            il.InsertAfter(update,il.Create(OpCodes.Ret));
                        }
                        else
                        {
                            var start = code[0];
                            il.InsertBefore(start,il.Create(OpCodes.Ldarg_0));
                            il.InsertBefore(start,il.Create(OpCodes.Call,mod.ImportReference(typeof(Hooks).GetMethod("DrawBindings"))));
                            il.InsertBefore(start,il.Create(OpCodes.Ret));
                        }
                        changes["Keyboard"+method.Name]=1;
                    }
                    if (owner == "TowerFall.TFGame" && method.Name == "Update")
                    {
                        var il = method.Body.GetILProcessor();
                        var first = code[0];
                        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                        il.InsertBefore(first, il.Create(OpCodes.Call, mod.ImportReference(typeof(Hooks).GetMethod("Before"))));
                        il.InsertBefore(first, il.Create(OpCodes.Starg_S, method.Parameters[0]));
                        changes["Update"] = 1;
                    }
                    if (owner=="TowerFall.Options" && method.Name=="AfterLoad")
                    {
                        var il=method.Body.GetILProcessor();
                        var first=code[0];
                        il.InsertBefore(first,il.Create(OpCodes.Ldarg_0));
                        il.InsertBefore(first,il.Create(OpCodes.Call,mod.ImportReference(typeof(Hooks).GetMethod("LoadOptions"))));
                        changes["LoadOptions"]=1;
                    }
                    if (owner=="TowerFall.SaveData" && method.Name=="Verify")
                    {
                        var il=method.Body.GetILProcessor();
                        foreach (var ret in code.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
                        {
                            ret.OpCode=OpCodes.Ldarg_0;
                            var load=il.Create(OpCodes.Call,mod.ImportReference(typeof(Hooks).GetMethod("LoadProgress")));
                            il.InsertAfter(ret,load);
                            il.InsertAfter(load,il.Create(OpCodes.Ret));
                        }
                        changes["LoadProgress"]=1;
                    }
                    if (owner=="TowerFall.Saver" && method.Name==".ctor")
                    {
                        var il=method.Body.GetILProcessor();
                        foreach (var ret in code.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
                        {
                            Hook(mod,ret,"SaveProgress");
                            il.InsertAfter(ret,il.Create(OpCodes.Ret));
                        }
                        changes["SaveProgress"]=1;
                    }
                    if (owner == "TowerFall.Options" && method.Name == ".ctor")
                    {
                        for (int n = 1; n < code.Count; n++)
                        {
                            var field = code[n].Operand as FieldReference;
#if PROBE
                            if (field != null && (field.Name=="MusicVolume" || field.Name=="SFXVolume") &&
                                code[n-1].OpCode==OpCodes.Ldc_R4) code[n-1].Operand=0f;
#endif
                            if (field != null && (field.Name == "Fullscreen" || field.Name == "GamepadVibration" ||
                                field.Name == "AllowDirectInput" || field.Name == "GamepadDiscovery") &&
                                code[n-1].OpCode == OpCodes.Ldc_I4_1)
                                code[n-1].OpCode = OpCodes.Ldc_I4_0;
                        }
                    }
                    if (owner == "Monocle.Engine" && method.Name == "Draw")
                    {
                        var il = method.Body.GetILProcessor();
                        il.InsertBefore(code[0], il.Create(OpCodes.Call, mod.ImportReference(typeof(Hooks).GetMethod("BeginRender"))));
                        foreach (var ret in code.Where(i => i.OpCode == OpCodes.Ret).ToArray())
                        {
                            Hook(mod, ret, "EndRender");
                            il.InsertAfter(ret, il.Create(OpCodes.Ret));
                        }
                        changes["Draw"] = 1;
                    }
                }
                foreach (string k in new[] {"Update","Draw","GetPad","NoKeyboard","Enabled","NewRandom",
                    "LoadNow","LoadLevel","Disabled","SharedDlc","EndGame","KeyboardUpdate","KeyboardRender",
                    "LoadOptions","LoadProgress","SaveProgress"})
                    if (!changes.ContainsKey(k)) throw new InvalidDataException("Missing game hook " + k);
                if (changes["GetPad"] != 3 || changes["Enabled"] != 4) throw new InvalidDataException("Input layout changed.");
                Program.Log("Verified hooks: " + String.Join(", ", changes.Select(p => p.Key + "=" + p.Value)));
                game.Write(buffer);
                return Assembly.Load(buffer.ToArray());
            }
        }
    }
}
