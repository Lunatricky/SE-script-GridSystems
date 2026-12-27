#pragma warning disable 169 // fields are unused; kept as saved

using VRageMath;

namespace IngameScript
{
    struct CombatBroadcast
    {
        string senderID;
        string message;
        bool isNewMessage;
        string Id;
        string Name;
        string Command;
        string Timestamp;
        Vector3D TargetPosition;
        string SenderId;
        Vector3D SenderPosition;

    }
}
#pragma warning restore 169
