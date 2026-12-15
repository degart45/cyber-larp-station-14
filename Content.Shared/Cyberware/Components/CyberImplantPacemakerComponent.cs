using Robust.Shared.Audio;
using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Emergency pacemaker: a military circulatory implant that shocks its owner out of critical
/// condition and gives a short adrenaline surge afterwards.
/// </summary>
[RegisterComponent]
public sealed partial class CyberImplantPacemakerComponent : Component
{
    /// <summary>Delay between falling into critical condition and the shock.</summary>
    [DataField]
    public float CriticalDelay = 4f;

    /// <summary>Airloss removed by the shock.</summary>
    [DataField]
    public float AirlossHeal = 25f;

    /// <summary>Physical damage removed by the shock.</summary>
    [DataField]
    public float BruteHeal = 10f;

    [DataField]
    public float PoorCooldown = 480f;

    [DataField]
    public float StandardCooldown = 360f;

    [DataField]
    public float HighCooldown = 240f;

    [DataField]
    public float PoorAdrenaline = 3f;

    [DataField]
    public float StandardAdrenaline = 5f;

    [DataField]
    public float HighAdrenaline = 8f;

    /// <summary>Sprint speed multiplier during the adrenaline surge.</summary>
    [DataField]
    public float AdrenalineSpeedMultiplier = 1.2f;

    [DataField]
    public SoundSpecifier ZapSound = new SoundPathSpecifier("/Audio/Items/Defib/defib_zap.ogg");

    /// <summary>Next time the pacemaker may fire. Server side only.</summary>
    public TimeSpan NextReady;
}
