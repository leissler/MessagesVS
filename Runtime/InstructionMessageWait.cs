using System;
using UnityEngine;
using VisualScript.Icons;
using VisualScript.Runtime;

namespace MessagesVS.Runtime
{
    [Title("Wait for Message")]
    [Category("Messages/Wait for Message")]

    [Description(
        "Waits until the Message is broadcast, then runs its Instructions the way an Event " +
        "started by the Message would"
    )]
    [Image(typeof(IconMessage), ColorTheme.Type.Yellow, typeof(BadgeHourglass))]

    [Parameter("Message", "The Message to wait for")]
    [Parameter(
        "From",
        "Only a broadcast sent by this game object ends the wait. It is read when the wait begins"
    )]
    [Parameter(
        "Timeout",
        "Stops waiting after this many seconds. The Instructions are then skipped and the " +
        "instruction fails, which an Else after it reacts to"
    )]
    [Parameter("Time", "Whether the Timeout uses Game Time, Real Time or a Local Time scale")]
    [Parameter(
        "Instructions",
        "Run when the Message arrives. In them, Target is the sender and Message Parameter reads " +
        "the values that were sent along. Everything else of the run is still there"
    )]

    [Keywords("Event", "Signal", "Observer", "Listen", "Receive", "Until", "Hold", "Pause")]
    [Keywords("Answer", "Reply", "Response", "Yield")]

    [NestOuterList(nameof(m_Instructions))]

    [Note("A broadcast made before the wait begins is not received")]
    [Note("The Instructions start in the frame after the broadcast")]

    [Serializable]
    public class InstructionMessageWait : Instruction, IMessageReceiver
    {
        // EXPOSED MEMBERS: -----------------------------------------------------------------------

        [SerializeField] private Message m_Message;
        [SerializeField] private GetMessageSender m_From = new GetMessageSender();

        [SerializeField] private EnablerSignalGetNumber m_Timeout = new EnablerSignalGetNumber(false, 5f);
        [SerializeField] private TimeScale m_TimeScale = new TimeScale();

        [SerializeField] private Instructions m_Instructions = new Instructions();

        // MEMBERS: -------------------------------------------------------------------------------

        [NonSerialized] private Message m_ListeningTo;
        [NonSerialized] private GameObject m_Self;

        [NonSerialized] private bool m_HasFrom;
        [NonSerialized] private GameObject m_FromObject;

        [NonSerialized] private bool m_HasReceived;
        [NonSerialized] private GameObject m_Sender;
        [NonSerialized] private Args m_Values;

        // PROPERTIES: ----------------------------------------------------------------------------

        public Message Message => this.m_Message;

        public bool IsListening => this.m_ListeningTo != null && !(this.ParentCancelToken?.Get ?? false);

        UnityEngine.Object IMessageReceiver.Owner => this.m_Self;

        private bool IsWaiting => !this.m_HasReceived && !this.ParentCancelToken.Get;

        protected override string GetTitle(GameObject source)
        {
            string from = this.m_From.IsAnyone ? string.Empty : $" from {this.m_From}";
            return $"Wait for {TextUtils.Name(this.m_Message)}{from}";
        }

        // RUN METHOD: ----------------------------------------------------------------------------

        protected override async Awaitable Run(Args args)
        {
            // A run that never came back, such as one a destroyed object was in the middle of
            this.Release();

            if (this.m_Message == null)
            {
                // Nothing can arrive
                this.CurrentResult = InstructionResult.Failure;
                return;
            }

            this.m_Self = args.Source;

            this.m_HasFrom = !this.m_From.IsAnyone;
            this.m_FromObject = this.m_HasFrom ? this.m_From.Get(args) : null;

            this.m_ListeningTo = this.m_Message;
            MessageHub.Add(this.m_ListeningTo, this);

            try
            {
                if (this.m_Timeout.IsEnabled)
                {
                    ITimeScale timeScale = this.m_TimeScale.GetTimeScale(args);
                    double endTime = TimeManager.GetTimeDouble(timeScale) + this.m_Timeout.Get(args);

                    while (this.IsWaiting && TimeManager.GetTimeDouble(timeScale) < endTime)
                    {
                        await this.NextFrame();
                    }
                }
                else
                {
                    while (this.IsWaiting)
                    {
                        await this.NextFrame();
                    }
                }
            }
            finally
            {
                this.StopListening();
            }

            if (!this.m_HasReceived)
            {
                this.Release();
                this.CurrentResult = InstructionResult.Failure;
                return;
            }

            try
            {
                if (this.ParentCancelToken.Get) return;

                // The run goes on as it was, with the sender as its Target and the values of
                // the Message on top
                using Args received = Args.Get(args);

                received.SetTarget(this.m_Sender);
                MessageValue.CopyValues(this.m_Message, this.m_Values, received);

                this.Release();

                await this.m_Instructions.Run(received, this.ParentCancelToken);
            }
            finally
            {
                this.Release();
            }
        }

        public override void OnCancel()
        {
            base.OnCancel();
            this.m_Instructions.Cancel();
        }

        // RECEIVER: ------------------------------------------------------------------------------

        MessageResult IMessageReceiver.Receive(GameObject sender, Args data)
        {
            if (this.m_HasFrom && (this.m_FromObject == null || this.m_FromObject != sender))
            {
                return MessageResult.FilteredByFrom;
            }

            // The values are recycled when the broadcast is over, so the wait keeps a copy
            this.m_Values?.Dispose();
            this.m_Values = Args.Get(data);

            this.m_Sender = sender;
            this.m_HasReceived = true;

            // Only the first broadcast ends the wait
            this.StopListening();

            return MessageResult.Resumed;
        }

        // PRIVATE METHODS: -----------------------------------------------------------------------

        private void StopListening()
        {
            if (this.m_ListeningTo == null) return;

            MessageHub.Remove(this.m_ListeningTo, this);
            this.m_ListeningTo = null;
        }

        private void Release()
        {
            this.StopListening();

            this.m_Values?.Dispose();
            this.m_Values = null;

            this.m_Sender = null;
            this.m_HasReceived = false;
        }
    }
}
