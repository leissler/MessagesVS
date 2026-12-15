using UnityEngine;
using VisualScript.Runtime;

namespace MessagesVS.Runtime
{
    /// <summary>
    /// What a script listener is given for one broadcast. It is valid only while the callback runs.
    /// </summary>
    public readonly struct MessageReceived
    {
        private readonly Args m_Data;

        public Message Message { get; }

        public GameObject Sender { get; }

        internal MessageReceived(Message message, GameObject sender, Args data)
        {
            this.Message = message;
            this.Sender = sender;
            this.m_Data = data;
        }

        /// <summary>
        /// The value of the named parameter, converted to T where the types differ.
        /// </summary>
        public T Get<T>(string parameterName)
        {
            MessageParameter parameter = this.Message != null
                ? this.Message.FindParameterByName(parameterName)
                : null;

            if (parameter == null || this.m_Data == null) return default;
            return this.m_Data.TryConvertParameter(parameter.Key, out T value) ? value : default;
        }
    }

    /// <summary>
    /// What a trigger or a waiting instruction did with a broadcast.
    /// </summary>
    public enum MessageResult
    {
        /// <summary>The Event started</summary>
        Started,

        /// <summary>The Event was running and keeps the broadcast for when it finishes</summary>
        Queued,

        /// <summary>The Event was running and did not take the broadcast</summary>
        IgnoredRunning,

        /// <summary>The broadcast did not come from the game object the receiver asks for</summary>
        FilteredByFrom,

        /// <summary>The Event was running, was stopped and starts again with the broadcast</summary>
        Restarted,

        /// <summary>A Wait for Message instruction took the broadcast and goes on</summary>
        Resumed
    }

    /// <summary>
    /// What an On Receive Message trigger does with a broadcast that arrives while its Event
    /// is running.
    /// </summary>
    public enum MessageIfRunning
    {
        /// <summary>The broadcast is not taken, as with every other trigger</summary>
        Ignore = 0,

        /// <summary>The broadcast is kept and starts the Event again when it finishes</summary>
        Queue = 1,

        /// <summary>The Event is stopped and starts again with the broadcast</summary>
        Restart = 2
    }
}
