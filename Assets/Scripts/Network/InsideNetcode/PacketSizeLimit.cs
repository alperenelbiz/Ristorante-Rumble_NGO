using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport;

namespace RistoranteRumble
{
    /// <summary>
    /// The connection NGO makes by default, with smaller packets. A packet that is too big for a part of the way, often
    /// a VPN, is cut in pieces, and some networks drop those. Sending it again does not help, so the join never ends.
    /// Compiled into NGO's own assembly, because the stage for the Multiplayer Tools is internal before NGO 2.10.
    /// </summary>
    public class PacketSizeLimit : INetworkStreamDriverConstructor
    {
        private readonly int maxPacketSize;

        public PacketSizeLimit(int maxPacketSize)
        {
            this.maxPacketSize = maxPacketSize;
        }

        // The same steps as UnityTransport.CreateDriver
        public void CreateDriver(
            UnityTransport transport,
            out NetworkDriver driver,
            out NetworkPipeline unreliableFragmentedPipeline,
            out NetworkPipeline unreliableSequencedFragmentedPipeline,
            out NetworkPipeline reliableSequencedPipeline)
        {
            NetworkSettings settings = transport.GetDefaultNetworkSettings();
            NetworkConfigParameter config = settings.GetNetworkConfigParameters();
            config.maxMessageSize = maxPacketSize;
            settings.AddRawParameterStruct(ref config);
            driver = NetworkDriver.Create(new UDPNetworkInterface(), settings);

#if MULTIPLAYER_TOOLS_1_0_0_PRE_7
            driver.RegisterPipelineStage(new NetworkMetricsPipelineStage());
#endif
            transport.GetDefaultPipelineConfigurations(
                out var unreliableFragmented,
                out var unreliableSequencedFragmented,
                out var reliableSequenced);
            unreliableFragmentedPipeline = driver.CreatePipeline(unreliableFragmented);
            unreliableSequencedFragmentedPipeline = driver.CreatePipeline(unreliableSequencedFragmented);
            reliableSequencedPipeline = driver.CreatePipeline(reliableSequenced);
        }
    }
}
