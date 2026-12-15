using System;
using System.Collections.Generic;
using System.Text;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Pool;
using VisualScript.Runtime;

namespace MessagesVS.Runtime
{
    /// <summary>
    /// Knows who listens for each Message and delivers broadcasts to them.
    /// </summary>
    public partial class MessageHub
    {
        /// <summary>
        /// How many broadcasts can be under way at once, each made by a receiver of the one
        /// before. One more is taken for receivers answering each other in a circle and is not
        /// delivered.
        /// </summary>
        public const int MAX_NESTED = 32;

        private class Channel
        {
            public readonly List<IMessageReceiver> receivers = new List<IMessageReceiver>();
            public readonly Dictionary<Guid, Action<MessageReceived>> listeners =
                new Dictionary<Guid, Action<MessageReceived>>();
        }

        [AutoStaticsCleanup]
        private static readonly Dictionary<Message, Channel> Channels = new Dictionary<Message, Channel>();

        /// <summary>The broadcasts under way, the outermost first</summary>
        [AutoStaticsCleanup]
        private static readonly List<Message> Nested = new List<Message>();

        [AutoStaticsCleanup]
        private static readonly HashSet<Message> ReportedCircles = new HashSet<Message>();

        // EVENTS: --------------------------------------------------------------------------------

        #if UNITY_EDITOR

        /// <summary>
        /// Raised in the editor after every broadcast, for the Message monitor. Subscribers remove
        /// themselves, so it is kept when entering Play Mode. Records are only
        /// built while something is subscribed.
        /// </summary>
        [NoAutoStaticsCleanup] public static event Action<MessageRecord> EventBroadcast;

        #endif

        private MessageHub()
        { }

        // PUBLIC METHODS: ------------------------------------------------------------------------

        /// <summary>
        /// How many enabled On Receive Message triggers listen for the message.
        /// </summary>
        public static int CountTriggers(Message message)
        {
            if (message == null || !Channels.TryGetValue(message, out Channel channel)) return 0;

            int count = 0;
            foreach (IMessageReceiver receiver in channel.receivers)
            {
                if (receiver is TriggerMessageReceive) count += 1;
            }

            return count;
        }

        /// <summary>
        /// How many triggers and waiting instructions listen for the message right now.
        /// </summary>
        public static int CountReceivers(Message message)
        {
            return message != null && Channels.TryGetValue(message, out Channel channel)
                ? channel.receivers.Count
                : 0;
        }

        // INTERNAL METHODS: ----------------------------------------------------------------------

        internal static void Add(Message message, IMessageReceiver receiver)
        {
            if (message == null) return;
            Require(message).receivers.Add(receiver);
        }

        internal static void Remove(Message message, IMessageReceiver receiver)
        {
            if (message == null) return;
            if (Channels.TryGetValue(message, out Channel channel)) channel.receivers.Remove(receiver);
        }

        internal static Guid Subscribe(Message message, Action<MessageReceived> callback)
        {
            if (message == null || callback == null) return Guid.Empty;

            Guid id = Guid.NewGuid();
            Require(message).listeners[id] = callback;

            return id;
        }

        internal static void Unsubscribe(Message message, Guid subscriptionId)
        {
            if (message == null) return;
            if (Channels.TryGetValue(message, out Channel channel)) channel.listeners.Remove(subscriptionId);
        }

        /// <summary>
        /// Offers the broadcast to every trigger and waiting instruction that listened when it
        /// began, in the order they began to listen, then to the script listeners. The data holds
        /// the parameter values.
        /// </summary>
        internal static int Broadcast(Message message, GameObject sender, Args data)
        {
            if (message == null) return 0;

            int delivered = 0;

            #if UNITY_EDITOR
            MessageRecord record = EventBroadcast != null ? new MessageRecord(message, sender, data) : null;
            #endif

            if (Nested.Count >= MAX_NESTED)
            {
                ReportCircle(message);

                #if UNITY_EDITOR
                if (record != null) record.IsBlocked = true;
                #endif
            }
            else if (Channels.TryGetValue(message, out Channel channel))
            {
                Nested.Add(message);

                try
                {
                    if (channel.receivers.Count != 0)
                    {
                        using PooledObject<List<IMessageReceiver>> pooled =
                            ListPool<IMessageReceiver>.Get(out List<IMessageReceiver> receivers);

                        receivers.AddRange(channel.receivers);

                        foreach (IMessageReceiver receiver in receivers)
                        {
                            // An earlier receiver may have disabled this one
                            if (!receiver.IsListening) continue;

                            MessageResult result;

                            try
                            {
                                result = receiver.Receive(sender, data);
                            }
                            catch (Exception exception)
                            {
                                // One receiver failing does not keep the others from it
                                Debug.LogException(exception, receiver.Owner);
                                continue;
                            }

                            if (IsDelivered(result)) delivered += 1;

                            #if UNITY_EDITOR
                            record?.Add(receiver.Owner, result);
                            #endif
                        }
                    }

                    if (channel.listeners.Count != 0)
                    {
                        using PooledObject<List<Action<MessageReceived>>> pooled =
                            ListPool<Action<MessageReceived>>.Get(out List<Action<MessageReceived>> listeners);

                        listeners.AddRange(channel.listeners.Values);
                        MessageReceived received = new MessageReceived(message, sender, data);

                        foreach (Action<MessageReceived> listener in listeners)
                        {
                            try
                            {
                                listener.Invoke(received);
                            }
                            catch (Exception exception)
                            {
                                Debug.LogException(exception, message);
                            }
                        }

                        #if UNITY_EDITOR
                        if (record != null) record.ScriptListeners = listeners.Count;
                        #endif
                    }
                }
                finally
                {
                    Nested.RemoveAt(Nested.Count - 1);
                }
            }

            #if UNITY_EDITOR
            if (record != null) EventBroadcast?.Invoke(record);
            #endif

            return delivered;
        }

        // PRIVATE METHODS: -----------------------------------------------------------------------

        private static bool IsDelivered(MessageResult result)
        {
            return result != MessageResult.IgnoredRunning && result != MessageResult.FilteredByFrom;
        }

        private static Channel Require(Message message)
        {
            if (!Channels.TryGetValue(message, out Channel channel))
            {
                channel = new Channel();
                Channels[message] = channel;
            }

            return channel;
        }

        private static void ReportCircle(Message message)
        {
            if (!ReportedCircles.Add(message)) return;

            StringBuilder chain = new StringBuilder();

            for (int i = Math.Max(0, Nested.Count - 5); i < Nested.Count; ++i)
            {
                chain.Append(TextUtils.Name(Nested[i])).Append(" > ");
            }

            chain.Append(TextUtils.Name(message));

            Debug.LogWarning(
                $"The Message '{message.name}' was not broadcast: {MAX_NESTED} broadcasts were already " +
                $"under way, each made by a receiver of the one before (... > {chain}). The receivers " +
                "are probably answering each other in a circle. Wait a frame before answering",
                message
            );
        }
    }
}
