using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Quiver
{
    // A thread-local, one-shot timer avoids changing system timer resolution.
    // Older Windows versions may reject the high resolution flag.
    internal sealed class FrameTimer : WaitHandle
    {
        [DllImport("kernel32.dll", EntryPoint="CreateWaitableTimerExW", ExactSpelling=true)]
        static extern SafeWaitHandle CreateTimer(IntPtr security, IntPtr name, uint flags, uint access);
        [DllImport("kernel32.dll", ExactSpelling=true)]
        static extern bool SetWaitableTimer(SafeWaitHandle timer, ref long due, int period,
            IntPtr callback, IntPtr state, bool wake);
        [ThreadStatic] static FrameTimer current;
        FrameTimer()
        {
            // CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, SYNCHRONIZE | TIMER_MODIFY_STATE
            SafeWaitHandle = CreateTimer(IntPtr.Zero,IntPtr.Zero,2,0x100002);
        }
        internal static void Pace(Stopwatch clock, ref double next)
        {
            double now = clock.Elapsed.TotalMilliseconds;
            if (now > next+40) next = now;
            while (clock.Elapsed.TotalMilliseconds < next)
                Pause(next-clock.Elapsed.TotalMilliseconds);
            next += 1000.0 / 60;
        }
        internal static void Pause(double milliseconds)
        {
            if (milliseconds <= 0) return;
            if (current == null) current = new FrameTimer();
            var handle = current.SafeWaitHandle;
            long relative = -Math.Max(1L,(long)(milliseconds * 10000));
            if (!handle.IsInvalid && SetWaitableTimer(handle,ref relative,0,IntPtr.Zero,IntPtr.Zero,false))
                current.WaitOne();
            else
                Thread.Sleep(Math.Max(1,(int)milliseconds));
        }
    }
}
