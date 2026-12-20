namespace Mistgate.Updater.Protocol.Enums;

/// <summary>Outcome of comparing a client's protocol with the server's.</summary>
public enum ProtocolStatus
{
    /// <summary>Every message, field and enum matches: the server can serve this client as it is.</summary>
    Unchanged,

    /// <summary>At least one definition differs: the server needs regenerated protocol code and a rebuild.</summary>
    Differs,

    /// <summary>No client of the live version to compare with (not configured, missing, or not updated yet).</summary>
    ClientUnavailable,
}
