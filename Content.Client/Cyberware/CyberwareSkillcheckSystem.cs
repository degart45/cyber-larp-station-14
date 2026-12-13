using Content.Shared.Cyberware;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Input;
using Robust.Shared.IoC;
using Robust.Shared.Player;

namespace Content.Client.Cyberware;

/// <summary>
/// Runs the ripperdoc skill check for the operator: shows the ring, plays the feedback sounds
/// and reports every miss to the server at once.
/// </summary>
public sealed partial class CyberwareSkillcheckSystem : EntitySystem
{
    private static readonly SoundSpecifier HitSound = new SoundPathSpecifier("/Audio/Effects/beep1.ogg");
    private static readonly SoundSpecifier MissSound = new SoundPathSpecifier("/Audio/Effects/sparks4.ogg");

    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    private CyberwareSkillcheckControl? _control;
    private bool _spaceDown;
    private bool _escapeDown;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<CyberwareStartSkillcheckMessage>(OnStart);
        SubscribeNetworkEvent<CyberwareCancelSkillcheckMessage>(OnCancel);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // A press, a miss or a completed series may close the ring inside Advance or TryPress.
        if (_control is not { } control)
            return;

        control.Advance(frameTime);

        // Only Space tries the ring. Left-click on the UI is not a valid way to
        // activate a check (the control ignores it on purpose).
        var space = _input.IsKeyDown(Keyboard.Key.Space);
        if (space && !_spaceDown && !control.Finished)
            control.TryPress();
        _spaceDown = space;

        var escape = _input.IsKeyDown(Keyboard.Key.Escape);
        if (escape && !_escapeDown && !control.Finished)
            control.Cancel();
        _escapeDown = escape;
    }

    private void OnStart(CyberwareStartSkillcheckMessage msg)
    {
        Clear();

        var control = new CyberwareSkillcheckControl(msg.TotalChecks, msg.AngularSpeed, msg.SuccessArc, msg.IsSelfOperation);

        control.OnHit += () => _audio.PlayGlobal(HitSound, Filter.Local(), false);

        control.OnMiss += () =>
        {
            _audio.PlayGlobal(MissSound, Filter.Local(), false);
            RaiseNetworkEvent(new CyberwareSkillcheckMissMessage(msg.Console));
        };

        control.OnCompleted += missCount =>
        {
            RaiseNetworkEvent(new CyberwareSkillcheckCompleteMessage(msg.Console, missCount));
            Clear();
        };

        control.OnCancelled += () =>
        {
            RaiseNetworkEvent(new CyberwareCancelSkillcheckMessage(msg.Console));
            Clear();
        };

        // The ring covers the screen, but it does not take keyboard focus: GrabKeyboardFocus
        // throws for a control without a focus mode. Keys are polled in Update instead.
        _ui.WindowRoot.AddChild(control);
        LayoutContainer.SetAnchorPreset(control, LayoutContainer.LayoutPreset.Wide);
        control.SetPositionLast();

        _control = control;
        _spaceDown = _input.IsKeyDown(Keyboard.Key.Space);
        _escapeDown = _input.IsKeyDown(Keyboard.Key.Escape);
    }

    private void OnCancel(CyberwareCancelSkillcheckMessage msg)
    {
        Clear();
    }

    private void Clear()
    {
        if (_control == null)
            return;

        _control.Orphan();
        _control = null;
    }
}
