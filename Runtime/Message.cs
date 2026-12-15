using System;
using System.Collections.Generic;
using UnityEngine;
using VisualScript.Runtime;

namespace MessagesVS.Runtime
{
    /// <summary>
    /// Defines one kind of announcement and the parameters it carries. A Broadcast Message
    /// instruction sends it, On Receive Message triggers start for it and Wait for Message
    /// instructions go on when it arrives.
    /// </summary>
    [CreateAssetMenu(
        menuName = "Visual Script/Message",
        fileName = "New Message"
    )]

    [Serializable]
    public class Message : ScriptableObject
    {
        // EXPOSED MEMBERS: -----------------------------------------------------------------------

        [SerializeField] private Note m_Note = new Note();

        [SerializeReference]
        private MessageParameter[] m_Parameters = Array.Empty<MessageParameter>();

        // PROPERTIES: ----------------------------------------------------------------------------

        public Note Note => this.m_Note;

        public int ParameterCount => this.m_Parameters?.Length ?? 0;

        // PUBLIC METHODS: ------------------------------------------------------------------------

        public MessageParameter GetParameter(int index)
        {
            return index >= 0 && index < this.ParameterCount ? this.m_Parameters[index] : null;
        }

        public MessageParameter FindParameter(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;

            for (int i = 0; i < this.ParameterCount; ++i)
            {
                MessageParameter parameter = this.m_Parameters[i];
                if (parameter != null && parameter.Id == id) return parameter;
            }

            return null;
        }

        public MessageParameter FindParameterByName(string parameterName)
        {
            if (string.IsNullOrEmpty(parameterName)) return null;

            for (int i = 0; i < this.ParameterCount; ++i)
            {
                MessageParameter parameter = this.m_Parameters[i];
                if (parameter != null && parameter.Name == parameterName) return parameter;
            }

            return null;
        }

        // SCRIPT API: ----------------------------------------------------------------------------

        /// <summary>
        /// Sends this message to every On Receive Message trigger, Wait for Message instruction
        /// and script listener. Parameters that are not named use their default. Returns how many
        /// triggers and waiting instructions took it.
        /// </summary>
        public int Broadcast(GameObject sender, params (string name, object value)[] values)
        {
            using Args data = Args.Get();

            for (int i = 0; i < this.ParameterCount; ++i)
            {
                MessageParameter parameter = this.m_Parameters[i];
                if (parameter?.Default == null) continue;

                data.SetParameter(parameter.Key, parameter.Default);
            }

            if (values != null)
            {
                foreach ((string name, object value) in values)
                {
                    MessageParameter parameter = this.FindParameterByName(name);
                    if (parameter?.Default == null)
                    {
                        Debug.LogError($"Message '{this.name}' has no parameter '{name}'", this);
                        continue;
                    }

                    if (!MessageValue.TryWriteObject(data, parameter, value))
                    {
                        Debug.LogError(
                            $"Parameter '{name}' of Message '{this.name}' is a " +
                            $"{parameter.ValueType?.Name} and cannot take the value '{value}'",
                            this
                        );
                    }
                }
            }

            return MessageHub.Broadcast(this, sender, data);
        }

        /// <summary>
        /// Calls the callback for every broadcast of this message, from instructions and scripts.
        /// The values it is given are valid only while the callback runs.
        /// </summary>
        public Guid Subscribe(Action<MessageReceived> callback)
        {
            return MessageHub.Subscribe(this, callback);
        }

        public void Unsubscribe(Guid subscriptionId)
        {
            MessageHub.Unsubscribe(this, subscriptionId);
        }

        // EDITOR: --------------------------------------------------------------------------------

        #if UNITY_EDITOR

        private void OnValidate()
        {
            this.RequireUniqueIds();
        }

        #endif

        /// <summary>
        /// Duplicating or pasting a parameter copies its id. The later copy gets a new one.
        /// </summary>
        internal bool RequireUniqueIds()
        {
            if (this.m_Parameters == null) return false;

            HashSet<string> ids = new HashSet<string>();
            bool changed = false;

            foreach (MessageParameter parameter in this.m_Parameters)
            {
                if (parameter == null) continue;
                if (!string.IsNullOrEmpty(parameter.Id) && ids.Add(parameter.Id)) continue;

                parameter.RenewId();
                ids.Add(parameter.Id);
                changed = true;
            }

            return changed;
        }

        internal void SetParameters(params MessageParameter[] parameters)
        {
            this.m_Parameters = parameters ?? Array.Empty<MessageParameter>();
            this.RequireUniqueIds();
        }
    }
}
