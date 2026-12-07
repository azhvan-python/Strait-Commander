using System;
using System.Collections.Generic;

namespace StraitCommander.Bus
{
    /// <summary>Simple typed event bus. Systems talk through events, never directly. (Written in old-C# style on purpose.)</summary>
    public static class EventBus
    {
        static readonly Dictionary<Type, Delegate> map = new Dictionary<Type, Delegate>();

        public static void Subscribe<T>(Action<T> handler)
        {
            Type t = typeof(T);
            Delegate d;
            map.TryGetValue(t, out d);
            map[t] = Delegate.Combine(d, handler);
        }

        public static void Unsubscribe<T>(Action<T> handler)
        {
            Type t = typeof(T);
            Delegate d;
            if (!map.TryGetValue(t, out d)) return;
            Delegate r = Delegate.Remove(d, handler);
            if (r == null) map.Remove(t); else map[t] = r;
        }

        public static void Publish<T>(T evt)
        {
            Delegate d;
            if (map.TryGetValue(typeof(T), out d))
            {
                Action<T> a = d as Action<T>;
                if (a != null) a(evt);
            }
        }

        public static void Clear() { map.Clear(); }
    }
}
