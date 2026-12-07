using System;
using System.Collections.Generic;
using System.Diagnostics;

// A tap is one physical Shift key pressed and released without another key.
internal sealed class ShiftGesture
{
    readonly HashSet<int> held=new HashSet<int>();
    bool used; long started; IntPtr window;
    public bool Pressed {get{return held.Count>0;}}
    public void Reset(){held.Clear();used=false;window=IntPtr.Zero;}
    public void Down(int key,bool otherModifier,IntPtr foreground,long ticks)
    {
        if(held.Contains(key))return;
        if(held.Count==0){used=otherModifier;started=ticks;window=foreground;}
        else used=true;
        held.Add(key);
    }
    public void OtherKey(){if(Pressed)used=true;}
    public bool Up(int key,IntPtr foreground,long ticks)
    {
        if(!held.Remove(key))return false;
        if(held.Count>0)return false;
        bool tap=!used && foreground==window && (ticks-started)/(double)Stopwatch.Frequency<0.5;
        used=false;window=IntPtr.Zero;return tap;
    }
}
