using Robust.Shared.Serialization;

namespace Content.Shared.Corvax.MainMenu;

/// <summary>
///     Sent by the main menu to resolve a node address and read its <c>/status</c> payload.
///     Sandboxed content clients cannot make arbitrary HTTP requests, so the connected server does it.
/// </summary>
[Serializable, NetSerializable]
public sealed class MainMenuStatusRequestEvent(string address) : EntityEventArgs
{
    public string Address { get; } = address;
}

[Serializable, NetSerializable]
public sealed class MainMenuStatusResponseEvent(bool online, string payload, string endpoint) : EntityEventArgs
{
    /// <summary>Whether the node answered <c>/status</c>.</summary>
    public bool Online { get; } = online;

    /// <summary>Raw JSON body of the node's <c>/status</c> endpoint.</summary>
    public string Payload { get; } = payload;

    /// <summary>Endpoint that was actually queried, for display.</summary>
    public string Endpoint { get; } = endpoint;
}
