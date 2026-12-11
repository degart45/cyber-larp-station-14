using System;
using Content.Shared.Corvax.MainMenu;
using Robust.Shared.Network;

namespace Content.Client.Corvax.MainMenu;

/// <summary>
///     Forwards <c>/status</c> probes to the connected server, because the sandboxed content client
///     cannot open HTTP connections of its own.
/// </summary>
public sealed partial class MainMenuStatusSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;

    /// <summary>Raised from the network thread when a probe result arrives.</summary>
    public event Action<MainMenuStatusResponseEvent>? StatusReceived;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<MainMenuStatusResponseEvent>(OnStatusResponse);
    }

    public bool TryRequest(string address)
    {
        if (!_net.IsConnected)
            return false;

        RaiseNetworkEvent(new MainMenuStatusRequestEvent(address));
        return true;
    }

    private void OnStatusResponse(MainMenuStatusResponseEvent message)
    {
        StatusReceived?.Invoke(message);
    }
}
