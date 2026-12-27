using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace RRPlay
{
    /// <summary>Reads private members, and members of systems that this branch may not have.</summary>
    public static class R
    {
        private const BindingFlags ALL = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Assembly game = typeof(RistoranteRumble.GameManager).Assembly;
        private static readonly Dictionary<(Type, string), MemberInfo> cache = new();

        public static Type Type(string name) => game.GetType("RistoranteRumble." + name);

        private static MemberInfo Member(Type type, string name)
        {
            if (cache.TryGetValue((type, name), out var m)) return m;
            for (var t = type; t != null && m == null; t = t.BaseType)
                m = (MemberInfo)t.GetField(name, ALL) ?? t.GetProperty(name, ALL);
            return cache[(type, name)] = m;
        }

        /// <summary>Value of a field or property; NetworkVariables are unwrapped. Null when it does not exist.</summary>
        public static object Get(object from, string name)
        {
            if (from == null || from is UnityEngine.Object o && o == null) return null;
            return Unwrap(Read(Member(from.GetType(), name), from));
        }

        private static object Read(MemberInfo m, object from) =>
            m is FieldInfo f ? f.GetValue(from) : m is PropertyInfo p ? p.GetValue(from) : null;

        private static object Unwrap(object v)
        {
            if (v == null || !v.GetType().Name.StartsWith("NetworkVariable`")) return v;
            return v.GetType().GetProperty("Value").GetValue(v);
        }

        public static object Single(string type)
        {
            var t = Type(type);
            var v = t == null ? null : Read(Member(t, "Instance"), null);
            return v is UnityEngine.Object o && o == null ? null : v;
        }

        public static object Call(object on, string method, params object[] args)
        {
            if (on == null) return null;
            var m = on.GetType().GetMethods(ALL).FirstOrDefault(x => x.Name == method && x.GetParameters().Length == args.Length);
            if (m == null) return null;
            var p = m.GetParameters();
            for (int i = 0; i < args.Length; i++)
                if (p[i].ParameterType.IsEnum && args[i] is int n) args[i] = Enum.ToObject(p[i].ParameterType, n);
            return m.Invoke(on, args);
        }

        public static UnityEngine.Object[] FindAll(string type)
        {
            var t = Type(type);
            return t == null ? Array.Empty<UnityEngine.Object>() : UnityEngine.Object.FindObjectsByType(t, FindObjectsInactive.Exclude);
        }

        public static int Int(object v, int none = -999) => v == null ? none : Convert.ToInt32(v);
        public static bool Bool(object v) => v is bool b && b;
    }
}
