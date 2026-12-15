using System;
using UnityEngine;
using VisualScript.Runtime;

namespace MessagesVS.Runtime
{
    /// <summary>
    /// The values a Broadcast Message instruction sends. A parameter without a value here, or with
    /// a value of another type, is sent with its default.
    /// </summary>
    [Serializable]
    public class MessageValues
    {
        [SerializeReference] private MessageValue[] m_Values = Array.Empty<MessageValue>();

        // PROPERTIES: ----------------------------------------------------------------------------

        public int Count => this.m_Values?.Length ?? 0;

        // PUBLIC METHODS: ------------------------------------------------------------------------

        public MessageValue Find(string id)
        {
            for (int i = 0; i < this.Count; ++i)
            {
                MessageValue value = this.m_Values[i];
                if (value != null && value.Id == id) return value;
            }

            return null;
        }

        /// <summary>
        /// Reads every parameter of the message once and stores the results in data.
        /// </summary>
        public void Write(Message message, Args data, Args args)
        {
            for (int i = 0; i < message.ParameterCount; ++i)
            {
                MessageParameter parameter = message.GetParameter(i);
                if (parameter?.Default == null) continue;

                MessageValue value = this.Find(parameter.Id);
                if (value != null && value.ValueType == parameter.ValueType)
                {
                    value.Write(data, parameter.Key, args);
                    continue;
                }

                data.SetParameter(parameter.Key, parameter.Default);
            }
        }

        internal void Set(params MessageValue[] values)
        {
            this.m_Values = values ?? Array.Empty<MessageValue>();
        }
    }
}
