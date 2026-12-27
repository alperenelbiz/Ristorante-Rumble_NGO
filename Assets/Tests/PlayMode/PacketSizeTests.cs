#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    /// <summary>
    /// A way to the host that loses every big packet, like some VPNs do. A join has only one or two of them, but NGO
    /// sends them again and again in the same size.
    /// </summary>
    public class PacketSizeTests
    {
        // What is left of the smallest packet every network has to carry (1280), after the headers of IP and UDP
        private const int FITS = 1252;
        private const int BIG_MESSAGE = 5000;

        private NetworkManager host;
        private NetworkManager client;
        private Socket front;
        private Socket back;
        private EndPoint clientAddress;
        private int biggest;
        private int lost;
        private readonly byte[] buffer = new byte[2048];

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return RemoveNetworkObjects();
            biggest = lost = 0;
            clientAddress = null;
            front = Open();
            back = Open();
            host = CreateManager("Host");
            client = CreateManager("Client");
            client.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", (ushort)((IPEndPoint)front.LocalEndPoint).Port);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            UnityTransport.s_DriverConstructor = null;
            foreach (var manager in new[] { client, host }.Where(m => m != null))
            {
                manager.Shutdown();
                yield return WaitUntil(() => !manager.ShutdownInProgress, "shutdown");
                Object.Destroy(manager.gameObject);
            }
            front.Dispose();
            back.Dispose();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Client_JoinsAndGetsABigMessage_WhereBigPacketsAreLost()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LobbySettingsSO>("Assets/Data/Settings/LobbySettings.asset");
            UnityTransport.s_DriverConstructor = new PacketSizeLimit(settings.maxPacketSize);
            Assert.That(host.StartHost());
            Assert.That(client.StartClient());
            yield return WaitUntil(() => Carry() && client.IsConnectedClient, "the client");

            int received = 0;
            client.CustomMessagingManager.RegisterNamedMessageHandler("Big", (_, message) => received = message.Length);
            using (var message = new FastBufferWriter(BIG_MESSAGE, Allocator.Temp))
            {
                message.WriteBytesSafe(new byte[BIG_MESSAGE]);
                host.CustomMessagingManager.SendNamedMessage("Big", client.LocalClientId, message, NetworkDelivery.ReliableFragmentedSequenced);
            }
            yield return WaitUntil(() => Carry() && received > 0, "the big message");

            Assert.That(received, Is.GreaterThanOrEqualTo(BIG_MESSAGE));
            Assert.That(biggest, Is.GreaterThan(1000), "nothing big was sent, so this proves nothing");
            Assert.That(lost, Is.Zero);
        }

        private static Socket Open()
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
            socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            return socket;
        }

        // Once a frame. Always true, to be used next to a condition.
        private bool Carry()
        {
            while (front.Available > 0)
            {
                clientAddress = new IPEndPoint(IPAddress.Any, 0);
                Pass(front.ReceiveFrom(buffer, ref clientAddress), back, new IPEndPoint(IPAddress.Loopback, host.GetComponent<UnityTransport>().ConnectionData.Port));
            }
            while (back.Available > 0)
            {
                EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                Pass(back.ReceiveFrom(buffer, ref from), front, clientAddress);
            }
            return true;
        }

        private void Pass(int size, Socket through, EndPoint to)
        {
            biggest = Mathf.Max(biggest, size);
            if (size > FITS) lost++;
            else through.SendTo(buffer, size, SocketFlags.None, to);
        }
    }
}
#endif
