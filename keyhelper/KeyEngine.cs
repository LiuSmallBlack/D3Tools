using System;
using System.Collections.Generic;

namespace KeyHelper
{
    // All ticks and profile changes are serialized on the helper's UI thread.
    internal sealed class KeyEngine
    {
        private readonly HashSet<string> held = new HashSet<string>();
        private readonly long[] due = new long[6];
        private readonly Func<string, bool, bool> send;
        private Profile active;

        internal KeyEngine(Func<string, bool, bool> output) { send = output; }
        internal bool Running { get { return active != null; } }

        internal void Start(Profile profile, long now)
        {
            Stop();
            profile.Validate();
            for (int i = 0; i < due.Length; i++) due[i] = now + profile.Slots[i].Delay;
            active = profile;
        }

        internal void Tick(long now, bool focused, bool triggerDown = false)
        {
            if (!focused || !Running || (active.Trigger == StartMode.WhileHeld && !triggerDown)) {
                Stop();
                return;
            }
            bool once = active.Trigger == StartMode.Once;
            bool pending = false;
            for (int i = 0; i < due.Length; i++) {
                Binding slot = active.Slots[i];
                if (slot.Mode == Strategy.Disabled || due[i] == long.MaxValue) continue;
                if (now < due[i]) {
                    pending = true;
                    continue;
                }
                if (!send(slot.Key, true)) { Stop(); throw new InvalidOperationException("按键发送失败"); }
                held.Add(slot.Key);
                if (!once && slot.Mode == Strategy.Hold) due[i] = long.MaxValue;
                else {
                    if (!send(slot.Key, false)) { Stop(); throw new InvalidOperationException("按键释放失败"); }
                    held.Remove(slot.Key);
                    due[i] = once ? long.MaxValue : now + slot.Interval;
                }
            }
            if (once && !pending) Stop();
        }

        internal void Stop()
        {
            active = null;
            held.RemoveWhere(key => send(key, false));
            if (held.Count > 0) throw new InvalidOperationException("按键尚未释放，正在重试");
        }
    }

}
