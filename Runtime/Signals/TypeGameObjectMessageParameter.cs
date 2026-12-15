using System;
using UnityEngine;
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
    public class TypeGameObjectMessageParameter : TypeGameObject
    {
        [SerializeField] private MessageParameterSelector m_Parameter = new MessageParameterSelector();

        public override GameObject Get(Args args)
        {
            return this.m_Parameter.Get<GameObject>(args);
        }

        public override string ToString()
        {
            return this.m_Parameter.ToString();
        }

        protected override SubscriptionMode Subscription => SubscriptionMode.None;
    }
}
