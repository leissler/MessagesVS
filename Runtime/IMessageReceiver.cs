using UnityEngine;
using VisualScript.Runtime;

namespace MessagesVS.Runtime
{
    /// <summary>
    /// Something a broadcast is offered to: an On Receive Message trigger or a Wait for Message
    /// instruction.
    /// </summary>
    internal interface IMessageReceiver
    {
        bool IsListening { get; }

        /// <summary>
        /// What the Messages window points at: the Event of a trigger, or the game object that
        /// runs a waiting instruction.
        /// </summary>
        Object Owner { get; }

        MessageResult Receive(GameObject sender, Args data);
    }
}
