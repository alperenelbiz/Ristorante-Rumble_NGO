using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace RRPlay
{
    public static class J
    {
        public static string B(bool b) => b ? "true" : "false";
        public static string F(float f) => float.IsFinite(f) ? f.ToString("0.###") : "null";
        public static string Q(string s)
        {
            var b = new StringBuilder("\"");
            foreach (char c in s ?? "")
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c == '\n') b.Append("\\n");
                else if (c < ' ') b.Append(' ');
                else b.Append(c);
            return b.Append('"').ToString();
        }
    }

    /// <summary>One JSON object per line: w = wall clock, t = server time.</summary>
    public static class Log
    {
        private static StreamWriter file;
        private static readonly object gate = new();
        private static double serverTime;
        private static readonly string[] SHOWN = { "[" };

        public static double Wall => (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;

        public static void Open(string path)
        {
            file = new StreamWriter(path, false) { AutoFlush = false };
            Application.logMessageReceivedThreaded += OnLog;
        }

        public static void Tick()
        {
            var nm = Unity.Netcode.NetworkManager.Singleton;
            serverTime = nm != null && nm.IsListening ? nm.ServerTime.Time : 0;
        }

        public static void Event(string kind, string rest = "")
        {
            lock (gate)
            {
                if (file == null) return;
                file.Write("{\"k\":\"" + kind + "\",\"w\":" + Wall.ToString("0.000") + ",\"t\":" + serverTime.ToString("0.000"));
                if (rest != "") file.Write("," + rest);
                file.WriteLine("}");
                if (kind != "snap") file.Flush();
            }
        }

        private static void OnLog(string text, string stack, LogType type)
        {
            if (type == LogType.Log && !text.StartsWith("[")) return;
            text = System.Text.RegularExpressions.Regex.Replace(text, @"(?i)(code: |signed in as: )\S+", "$1***"); Event("log", "\"type\":\"" + type + "\",\"text\":" + J.Q(text) + (type == LogType.Log ? "" : ",\"stack\":" + J.Q(stack)));
        }

        public static void Close()
        {
            lock (gate)
            {
                Application.logMessageReceivedThreaded -= OnLog;
                file?.Dispose();
                file = null;
            }
        }
    }
}
