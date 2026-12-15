using System;
using UnityEngine;
using VisualScript.Runtime;

namespace MessagesVS.Runtime
{
    /// <summary>
    /// Picks one parameter of a Message and reads its value from a run.
    /// </summary>
    [Serializable]
    public class MessageParameterSelector
    {
        // EXPOSED MEMBERS: -----------------------------------------------------------------------

        [SerializeField] private Message m_Message;
        [SerializeField] private string m_Id = string.Empty;

        // MEMBERS: -------------------------------------------------------------------------------

        [NonSerialized] private PropertyName m_Key;
        [NonSerialized] private string m_KeyId;

        // PROPERTIES: ----------------------------------------------------------------------------

        public Message Message => this.m_Message;

        public string Id => this.m_Id;

        // CONSTRUCTORS: --------------------------------------------------------------------------

        public MessageParameterSelector()
        { }

        public MessageParameterSelector(Message message, MessageParameter parameter)
        {
            this.m_Message = message;
            this.m_Id = parameter?.Id ?? string.Empty;
        }

        // PUBLIC METHODS: ------------------------------------------------------------------------

        /// <summary>
        /// The value the run carries for the parameter, or the type's empty value when the run
        /// was not started by the message.
        /// </summary>
        public T Get<T>(Args args)
        {
            if (args == null || string.IsNullOrEmpty(this.m_Id)) return default;

            if (this.m_KeyId != this.m_Id)
            {
                this.m_KeyId = this.m_Id;
                this.m_Key = MessageParameter.GetKey(this.m_Id);
            }

            return args.TryConvertParameter(this.m_Key, out T value) ? value : default;
        }

        public override string ToString()
        {
            MessageParameter parameter = this.m_Message != null
                ? this.m_Message.FindParameter(this.m_Id)
                : null;

            if (parameter == null) return "Message Parameter";

            string parameterName = string.IsNullOrEmpty(parameter.Name) ? "(unnamed)" : parameter.Name;
            return $"{this.m_Message.name} {parameterName}";
        }
    }
}
