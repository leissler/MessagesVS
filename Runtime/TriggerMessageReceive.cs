using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using VisualScript.Icons;
using VisualScript.Runtime;
using Event = VisualScript.Runtime.Event;

namespace MessagesVS.Runtime
{
    [Title("On Receive Message")]
    [Category("Messages/On Receive Message")]

    [Description("Executes when the Message is broadcast")]
    [Image(typeof(IconMessage), ColorTheme.Type.Yellow, typeof(BadgeArrowDown))]

    [Parameter("Message", "The Message to listen for")]
    [Parameter("From", "Only broadcasts sent by this game object start the trigger")]
    [Parameter(
        "If Running",
        "What happens to a broadcast that arrives while the Event is running. Ignore does not take " +
        "it, Queue handles it when the Event finishes, Restart stops the Event and starts it again"
    )]

    [Keywords("Event", "Signal", "Bus", "Observer", "Listen", "Subscribe", "Notify")]
    [Keywords("Broadcast", "Raise", "Dispatch", "Global")]

    [Note("Target is the sender. Message Parameter reads the values that were sent along")]
    [Note("With If Running set to Ignore, a broadcast that arrives while the Event is running is lost")]

    [Serializable]
    public class TriggerMessageReceive : Trigger, IMessageReceiver
    {
        public const int QUEUE_LIMIT = 32;

        /// <summary>
        /// How often the Event may start from its queue in one frame. More means that its own
        /// broadcasts keep starting it again without ever waiting.
        /// </summary>
        public const int MAX_STARTS_PER_FRAME = 100;

        private readonly struct Pending
        {
            public readonly GameObject sender;
            public readonly Args data;

            public Pending(GameObject sender, Args data)
            {
                this.sender = sender;
                this.data = data;
            }
        }

        // EXPOSED MEMBERS: -----------------------------------------------------------------------

        [SerializeField] private Message m_Message;
        [SerializeField] private GetMessageSender m_From = new GetMessageSender();

        // Was a Queue tick box up to 0.1.0: off reads as Ignore and on as Queue
        [FormerlySerializedAs("m_Queue")]
        [SerializeField] private MessageIfRunning m_IfRunning = MessageIfRunning.Ignore;

        // MEMBERS: -------------------------------------------------------------------------------

        [NonSerialized] private Message m_ListeningTo;
        [NonSerialized] private Event m_Event;

        [NonSerialized] private Queue<Pending> m_Pending;
        [NonSerialized] private bool m_IsDelivering;
        [NonSerialized] private bool m_HasWarned;
        [NonSerialized] private bool m_HasWarnedStarts;

        [NonSerialized] private int m_StartsFrame = -1;
        [NonSerialized] private int m_Starts;

        // PROPERTIES: ----------------------------------------------------------------------------

        public Message Message => this.m_Message;

        public MessageIfRunning IfRunning => this.m_IfRunning;

        /// <summary>
        /// How many broadcasts wait for the Event to finish.
        /// </summary>
        public int QueueCount => this.m_Pending?.Count ?? 0;

        public bool IsListening => this.m_ListeningTo != null;

        UnityEngine.Object IMessageReceiver.Owner => this.Component;

        protected override string GetTitle(GameObject source)
        {
            string from = this.m_From.IsAnyone ? string.Empty : $" from {this.m_From}";
            return $"Message {TextUtils.Name(this.m_Message)}{from}";
        }

        // OVERRIDE METHODS: ----------------------------------------------------------------------

        public override void OnEnable()
        {
            base.OnEnable();
            if (this.IsListening || this.m_Message == null) return;

            this.m_ListeningTo = this.m_Message;
            MessageHub.Add(this.m_ListeningTo, this);

            this.m_Event = this.Component as Event;
            if (this.m_Event != null) this.m_Event.EventInstructionEndRunning += this.OnEventEnd;
        }

        public override void OnDisable()
        {
            base.OnDisable();
            if (!this.IsListening) return;

            MessageHub.Remove(this.m_ListeningTo, this);
            this.m_ListeningTo = null;

            if (this.m_Event != null) this.m_Event.EventInstructionEndRunning -= this.OnEventEnd;
            this.m_Event = null;

            this.ClearQueue();
        }

        // RECEIVER: ------------------------------------------------------------------------------

        MessageResult IMessageReceiver.Receive(GameObject sender, Args data)
        {
            if (!this.m_From.IsAnyone)
            {
                using Args self = Args.Get(this.Component, this.Component);
                GameObject from = this.m_From.Get(self);

                if (from == null || from != sender) return MessageResult.FilteredByFrom;
            }

            if (this.m_Event != null && this.m_Event.IsRunning)
            {
                switch (this.m_IfRunning)
                {
                    case MessageIfRunning.Queue:
                        this.Enqueue(sender, data);
                        return MessageResult.Queued;

                    case MessageIfRunning.Restart:
                        // The Event ends as soon as the instruction it is at lets go, and the
                        // broadcast kept here starts it again from there
                        this.ClearQueue();
                        this.Enqueue(sender, data);
                        this.m_Event.Stop();
                        return MessageResult.Restarted;

                    default:
                        return MessageResult.IgnoredRunning;
                }
            }

            this.Start(sender, data);
            return MessageResult.Started;
        }

        // PRIVATE METHODS: -----------------------------------------------------------------------

        private void Start(GameObject sender, Args data)
        {
            using Args args = Args.Get(data);

            args.SetSource(this.Component != null ? this.Component.gameObject : null);
            args.SetTarget(sender);

            this.Run(args);
        }

        private void Enqueue(GameObject sender, Args data)
        {
            this.m_Pending ??= new Queue<Pending>();

            if (this.m_Pending.Count >= QUEUE_LIMIT)
            {
                this.m_Pending.Dequeue().data.Dispose();

                #if UNITY_EDITOR
                if (!this.m_HasWarned)
                {
                    this.m_HasWarned = true;
                    Debug.LogWarning(
                        $"The queue of 'On Message {TextUtils.Name(this.m_Message)}' is full " +
                        $"({QUEUE_LIMIT}). The oldest broadcast was discarded",
                        this.Component
                    );
                }
                #endif
            }

            this.m_Pending.Enqueue(new Pending(sender, Args.Get(data)));
        }

        private void ClearQueue()
        {
            while (this.QueueCount != 0)
            {
                this.m_Pending.Dequeue().data.Dispose();
            }
        }

        private void OnEventEnd()
        {
            // Starting a queued broadcast can end at once and call back in here
            if (this.m_IsDelivering) return;
            this.m_IsDelivering = true;

            try
            {
                while (this.IsListening && this.QueueCount != 0 && !this.m_Event.IsRunning)
                {
                    if (!this.AllowStart())
                    {
                        this.ClearQueue();
                        break;
                    }

                    Pending pending = this.m_Pending.Dequeue();

                    try
                    {
                        this.Start(pending.sender, pending.data);
                    }
                    finally
                    {
                        pending.data.Dispose();
                    }
                }
            }
            finally
            {
                this.m_IsDelivering = false;
            }
        }

        private bool AllowStart()
        {
            int frame = Time.frameCount;

            if (this.m_StartsFrame != frame)
            {
                this.m_StartsFrame = frame;
                this.m_Starts = 0;
            }

            this.m_Starts += 1;
            if (this.m_Starts <= MAX_STARTS_PER_FRAME) return true;

            if (!this.m_HasWarnedStarts)
            {
                this.m_HasWarnedStarts = true;

                string eventName = this.Component != null ? this.Component.name : string.Empty;

                Debug.LogWarning(
                    $"The Event '{eventName}' started {MAX_STARTS_PER_FRAME} times in one frame for " +
                    $"'On Message {TextUtils.Name(this.m_Message)}'. Its own broadcasts keep starting it " +
                    "again, so the ones still waiting were discarded. Wait a frame before broadcasting " +
                    "again, or set If Running to Ignore",
                    this.Component
                );
            }

            return false;
        }
    }
}
