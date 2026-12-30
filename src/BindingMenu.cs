using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Quiver
{
    // Draw on the existing 320 x 240 menu surface. Selection and pending
    // keypresses exist exclusively on the local computer.
    internal sealed class BindingMenu
    {
        readonly Action<float,float,float,float,Color> rect;
        readonly Action<SpriteFont,string,Vector2,Color> text;
        readonly PropertyInfo font;
        readonly FieldInfo position;
        readonly Bindings map;
        internal BindingMenu(Assembly a, Bindings bindings)
        {
            map = bindings;
            var draw = a.GetType("Monocle.Draw",true);
            font = a.GetType("TowerFall.TFGame",true).GetProperty("Font");
            position = a.GetType("Monocle.Entity",true).GetField("Position");
            if (position==null || font==null) throw new MissingMemberException("Keyboard menu layout changed.");
            rect = (Action<float,float,float,float,Color>)Delegate.CreateDelegate(
                typeof(Action<float,float,float,float,Color>),draw.GetMethod("Rect",
                new[]{typeof(float),typeof(float),typeof(float),typeof(float),typeof(Color)}));
            text = (Action<SpriteFont,string,Vector2,Color>)Delegate.CreateDelegate(
                typeof(Action<SpriteFont,string,Vector2,Color>),draw.GetMethod("Text",
                new[]{typeof(SpriteFont),typeof(string),typeof(Vector2),typeof(Color)}));
        }
        internal void Render(object item)
        {
            var face = (SpriteFont)font.GetValue(null,null);
            var origin = (Vector2)position.GetValue(item);
            float x = origin.X - 133, y = origin.Y - 106;
            Color gold = new Color(255,212,99), mint = new Color(120,238,205);
            Action<string,float,float,Color> label = delegate(string value,float dx,float dy,Color ink) {
                text(face,value,new Vector2(x+dx,y+dy),ink);
            };
            rect(x-1,y-1,268,214,gold);
            rect(x,y,266,212,new Color(23,20,44));
            label("QUIVER    LOCAL KEYBOARD",12,8,gold);
            label(map.Status ?? "CHANGES APPLY TO THIS PC",12,21,mint);
            for (int i=0;i<Bindings.Names.Length;i++)
            {
                bool chosen = i==map.Row;
                float line = 39+i*12;
                if (chosen) rect(x+6,y+line-1,254,12,new Color(75,60,105));
                label(Bindings.Names[i],12,line,chosen?gold:Color.White);
                label(chosen && map.Listening ? "PRESS KEY" : map.Label(i),135,line,chosen?gold:mint);
            }
            label(map.Listening?"ESC TO CANCEL":"UP DOWN   ENTER TO CHANGE",12,178,Color.White);
            label(map.Listening?"ESC AGAIN TO LEAVE":"ESC TO LEAVE   BACKSPACE TO RESET",12,192,gold);
        }
    }
}
