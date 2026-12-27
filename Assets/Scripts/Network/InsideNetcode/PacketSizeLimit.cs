using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport;

namespace RistoranteRumble
{
    /// <summary>
    /// The connection NGO makes by default, with smaller packets. Some connections lose every full-size packet, probably
    /// because a VPN has to cut it in pieces. Sending it again does not help, so the join never ends.
    /// Compiled into NGO's own assembly, because the stage for the Multiplayer Tools is internal in NGO 2.9.2.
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
