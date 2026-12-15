using System;
using UnityEngine;
using VisualScript.Icons;
using VisualScript.Runtime;

namespace MessagesVS.Runtime
{
    [Title("Broadcast Message")]
    [Category("Messages/Broadcast Message")]

    [Description(
        "Sends a Message to every On Receive Message trigger and Wait for Message instruction " +
        "that listens for it"
    )]
    [Image(typeof(IconMessage), ColorTheme.Type.Yellow, typeof(BadgeArrowUp))]

    [Parameter("Message", "The Message to send")]
    [Parameter("Sender", "The game object the Message comes from. Receivers get it as their Target")]
    [Parameter("Values", "One value for each parameter of the Message. A parameter that is not set uses its default")]

    [Keywords("Event", "Signal", "Bus", "Observer", "Raise", "Dispatch", "Notify")]
    [Keywords("Send", "Emit", "Publish", "Global")]

    [Note("The receivers start right away and this instruction does not wait for them to finish")]

    [Serializable]
    public class InstructionMessageBroadcast : Instruction
    {
        // EXPOSED MEMBERS: -----------------------------------------------------------------------

        [SerializeField] private Message m_Message;

        [SerializeField]
        private GetGameObject m_Sender = new GetGameObject(new TypeGameObjectSource());

        [SerializeField] private MessageValues m_Values = new MessageValues();

        // PROPERTIES: ----------------------------------------------------------------------------

        public Message Message => this.m_Message;

        protected override string GetTitle(GameObject source) => $"Broadcast {TextUtils.Name(this.m_Message)}";

        // RUN METHOD: ----------------------------------------------------------------------------

        protected override Awaitable Run(Args args)
        {
            if (this.m_Message == null) return Done;

            GameObject sender = this.m_Sender.Get(args);

            using Args data = Args.Get();
            this.m_Values.Write(this.m_Message, data, args);

            MessageHub.Broadcast(this.m_Message, sender, data);
            return Done;
        }
    }
}
