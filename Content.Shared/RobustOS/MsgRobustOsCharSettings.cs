using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared.RobustOS;

[Serializable, NetSerializable]
public enum RobustOsCharSettingsAction : byte
{
    Get,
    SetNickname,
    SetPin
}

/// <summary>
/// Client asks the server for / sets the desired Robust#OS nickname and PIN for a character.
/// Used by the lobby character editor.
/// </summary>
public sealed class MsgRobustOsCharSettings : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    public RobustOsCharSettingsAction Action;
    public string CharacterName = string.Empty;
    public string Value = string.Empty;

    // Response fields (filled by the server).
    public bool Success;
    public string Error = string.Empty;
    public string Nickname = string.Empty;
    public bool PinSet;

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        Action = (RobustOsCharSettingsAction) buffer.ReadByte();
        CharacterName = buffer.ReadString();
        Value = buffer.ReadString();
        Success = buffer.ReadBoolean();
        Error = buffer.ReadString();
        Nickname = buffer.ReadString();
        PinSet = buffer.ReadBoolean();
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write((byte) Action);
        buffer.Write(CharacterName);
        buffer.Write(Value);
        buffer.Write(Success);
        buffer.Write(Error);
        buffer.Write(Nickname);
        buffer.Write(PinSet);
    }
}
