#if UNITY_EDITOR

using System.Collections.Generic;
using UnityEngine;
using VisualScript.Runtime;

namespace MessagesVS.Runtime
{
    /// <summary>
    /// One broadcast as the Message monitor shows it. Editor only.
    /// </summary>
    public class MessageRecord
    {
        public readonly struct Value
        {
            public string Name { get; }
            public string Text { get; }

            public Value(string name, string text)
            {
                this.Name = name;
                this.Text = text;
            }
        }

        public readonly struct Receiver
        {
            /// <summary>
            /// The Event of a trigger, or the game object that ran a waiting instruction.
            /// </summary>
            public Object Owner { get; }

            public MessageResult Result { get; }

            public GameObject GameObject => this.Owner switch
            {
                Component component when component != null => component.gameObject,
                GameObject gameObject => gameObject,
                _ => null
            };

            public Receiver(Object owner, MessageResult result)
            {
                this.Owner = owner;
                this.Result = result;
            }
        }

        public int Frame { get; }
        public Message Message { get; }
        public GameObject Sender { get; }

        /// <summary>
        /// True when the broadcast was not delivered because too many were under way inside
        /// each other.
        /// </summary>
        public bool IsBlocked { get; internal set; }

        public List<Value> Values { get; } = new List<Value>();
        public List<Receiver> Receivers { get; } = new List<Receiver>();

        public int ScriptListeners { get; internal set; }

        internal MessageRecord(Message message, GameObject sender, Args data)
        {
            this.Frame = Time.frameCount;
            this.Message = message;
            this.Sender = sender;

            for (int i = 0; i < message.ParameterCount; ++i)
            {
                MessageParameter parameter = message.GetParameter(i);
                if (parameter == null) continue;

                string text = data != null && data.TryConvertParameter(parameter.Key, out string value)
                    ? value
                    : string.Empty;

                this.Values.Add(new Value(parameter.Name, text));
            }
        }

        internal void Add(Object owner, MessageResult result)
        {
            this.Receivers.Add(new Receiver(owner, result));
        }

        public int Count(MessageResult result)
        {
            int count = 0;
            foreach (Receiver receiver in this.Receivers)
            {
                if (receiver.Result == result) count += 1;
            }

            return count;
        }
    }
}

#endif
