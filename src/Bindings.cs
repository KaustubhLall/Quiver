using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework.Input;

namespace Quiver
{
    // Remapping is local. While this screen is open the only network action
    // it can generate is a normal Back press to leave the shared menu.
    internal sealed class Bindings
    {
        internal static readonly string[] Names = { "JUMP", "SHOOT", "ALT SHOT", "DODGE", "LEFT SHOULDER",
            "SHOW ARROWS", "PAUSE", "LEFT", "RIGHT", "UP", "DOWN" };
        static readonly Buttons[] Actions = { Buttons.A, Buttons.X, Buttons.B, Buttons.RightShoulder,
            Buttons.LeftShoulder, Buttons.Y, Buttons.Start, Buttons.DPadLeft, Buttons.DPadRight, Buttons.DPadUp, Buttons.DPadDown };
        static readonly Keys[] Defaults = { Keys.Z, Keys.X, Keys.C, Keys.V, Keys.A, Keys.S, Keys.Enter,
            Keys.Left, Keys.Right, Keys.Up, Keys.Down };
        Keys[] keys = (Keys[])Defaults.Clone();
        readonly string path;
        KeyboardState last;
        GamePadState pad;
        bool open, focused;
        internal int Row { get; private set; }
        internal bool Listening { get; private set; }
        internal string Status { get; private set; }

        internal Bindings(string file)
        {
            path = file;
            if (path == null || !File.Exists(file)) return;
            try
            {
                if (new FileInfo(file).Length > 1024) throw new InvalidDataException();
                var loaded = File.ReadAllLines(file).Select(s=>(Keys)Enum.Parse(typeof(Keys),s)).ToArray();
                if (loaded.Length!=keys.Length || loaded.Distinct().Count()!=keys.Length || !loaded.All(Allowed))
                    throw new InvalidDataException();
                keys = loaded;
            }
            catch (Exception) { Program.Log("Could not load Quiver.keys. Using default controls."); }
        }
        static bool Allowed(Keys key)
        {
            return key!=Keys.None && key!=Keys.Escape && key!=Keys.F12 && key!=Keys.LeftWindows &&
                key!=Keys.RightWindows && Enum.IsDefined(typeof(Keys),key);
        }
        internal string Label(int index)
        {
            string label = keys[index].ToString().ToUpperInvariant();
            if (index==0 && Extra(index,Keys.Space)) label+="  SPACE";
            if (index==3 && Extra(index,Keys.LeftShift)) label+="  LSHIFT";
            return label;
        }
        bool Extra(int row, Keys other)
        { return keys[row]==Defaults[row] && Array.IndexOf(keys,other)<0; }
        internal Buttons Translate(KeyboardState state)
        {
            Buttons result = 0;
            for (int i=0; i<keys.Length; i++) if (state.IsKeyDown(keys[i])) result |= Actions[i];
            if (state.IsKeyDown(Keys.Escape)) result |= Buttons.B;
            if (state.IsKeyDown(Keys.Space) && Extra(0,Keys.Space)) result |= Buttons.A;
            if (state.IsKeyDown(Keys.LeftShift) && Extra(3,Keys.LeftShift)) result |= Buttons.RightShoulder;
            return result;
        }
        void Save()
        {
            Status = "SAVED ON THIS PC";
            if (path==null) return;
            try
            {
                File.WriteAllLines(path+".new",keys.Select(k=>k.ToString()).ToArray());
                if (File.Exists(path)) File.Replace(path+".new",path,null);
                else File.Move(path+".new",path);
            }
            catch (Exception) { Status="CHANGED FOR THIS SESSION ONLY"; }
        }
        internal void Close()
        {
            open = focused = Listening = false;
            Status = null;
        }
        internal Pad Edit(KeyboardState kb, GamePadState controller, bool active)
        {
            var result = new Pad();
            if (!open) Row = 0;
            if (active && open && focused)
            {
                Func<Keys,bool> press = k=>kb.IsKeyDown(k) && last.IsKeyUp(k);
                Func<Buttons,bool> click = b=>controller.IsButtonDown(b) && pad.IsButtonUp(b);
                if (press(Keys.Escape) || click(Buttons.B))
                {
                    if (Listening) { Listening=false; Status="CANCELED"; }
                    else result.KeysDown = Buttons.B;
                }
                else if (Listening)
                {
                    foreach (Keys k in kb.GetPressedKeys())
                    {
                        if (!press(k) || !Allowed(k)) continue;
                        int previous = Array.IndexOf(keys,k);
                        if (previous>=0) keys[previous] = keys[Row];
                        keys[Row]=k;
                        Listening=false;
                        Save();
                        break;
                    }
                }
                else if (press(Keys.Up) || click(Buttons.DPadUp)) Row=(Row+keys.Length-1)%keys.Length;
                else if (press(Keys.Down) || click(Buttons.DPadDown)) Row=(Row+1)%keys.Length;
                else if (press(Keys.Enter) || click(Buttons.A)) { Listening=true; Status=null; }
                else if (press(Keys.Back)) { keys=(Keys[])Defaults.Clone(); Save(); }
            }
            open=true; focused=active; last=kb; pad=controller;
            return result;
        }
    }
}
