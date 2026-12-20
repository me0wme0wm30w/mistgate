using Mistgate.Updater.Live.Models;
using Mistgate.Updater.Protocol.Models;

namespace Mistgate.Updater.Protocol;

/// <summary>Decides whether a new client version speaks the protocol the server was built with.</summary>
public interface IProtocolVerifier
{
    ProtocolVerdict Verify(ClientVersion liveVersion);
}
