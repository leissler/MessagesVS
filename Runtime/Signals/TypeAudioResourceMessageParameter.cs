using System;
using UnityEngine;
using UnityEngine.Audio;
using VisualScript.Icons;
using VisualScript.Runtime;

namespace MessagesVS.Runtime
{
    [Get]

    [Title("Message Parameter")]
    [Category("Parameters/Message Parameter")]

    [Description("A value of the message that started this Event")]
    [Image(typeof(IconMessage), ColorTheme.Type.Yellow, typeof(BadgeArrowDown))]

    [Keywords("Message", "Receive", "Broadcast", "Event", "Signal", "Observer", "Data", "Payload")]

    [Serializable]
    public class TypeAudioResourceMessageParameter : TypeAudioResource
    {
        [SerializeField] private MessageParameterSelector m_Parameter = new MessageParameterSelector();

        public override AudioResource Get(Args args)
        {
            return this.m_Parameter.Get<AudioResource>(args);
        }

        public override string ToString()
        {
            return this.m_Parameter.ToString();
        }

        protected override SubscriptionMode Subscription => SubscriptionMode.None;
    }
}
