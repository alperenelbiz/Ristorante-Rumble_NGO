using System.Collections;
using System.Reflection;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>What the transport counts for each connection in its first seconds.</summary>
    public class NetProbe : MonoBehaviour
    {
        private readonly System.Collections.Generic.Dictionary<ulong, float> seen = new();
        private bool listening;
        private float next;

        private void Update()
        {
            var nm = NetworkManager.Singleton;
            bool on = nm != null && nm.IsListening && !nm.ShutdownInProgress;
            if (on != listening) { listening = on; seen.Clear(); }
            if (!on || Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + 0.5f;
            var utp = (UnityTransport)nm.NetworkConfig.NetworkTransport;
            ref var driver = ref utp.GetNetworkDriver();
            if (!driver.IsCreated) return;
            for (ulong v = 1; v < 5; v++) for (ulong i = 0; i < 4; i++)
            {
                ulong id = (v << 32) | i;
                var c = UnsafeUtility.As<ulong, NetworkConnection>(ref id);
                if (driver.GetConnectionState(c) != NetworkConnection.State.Connected) continue;
                if (!seen.TryGetValue(id, out float t)) seen[id] = t = Time.realtimeSinceStartup;
                if (Time.realtimeSinceStartup - t > 12f) continue;
                var s = driver.GetConnectionStatistics(c).Reliable;
                var d = driver.GetStatistics();
                Debug.Log($"[Net] {(nm.IsServer ? "host" : "client")} v{v}i{i} +{Time.realtimeSinceStartup - t:0.0}s sent {s.PacketsSent} acks {s.AcksReceived} resent {s.PacketsResent} got {s.PacketsReceived} acksSent {s.AcksSent} dropped {s.PacketsDropped} ooo {s.PacketsOutOfOrder} stale {s.PacketsStale} max {driver.GetMaxSupportedMessageSize(c)} | all tx {d.TxTotalPackets}/{d.TxTotalBytes} rx {d.RxTotalPackets}/{d.RxTotalBytes} | biggest tx {d.TxPacketSizes.Maximum} rx {d.RxPacketSizes.Maximum} over1023 tx {d.TxPacketSizes.LargerThan1023Bytes} rx {d.RxPacketSizes.LargerThan1023Bytes}");
            }
        }
    }
}
