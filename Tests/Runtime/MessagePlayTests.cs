using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VisualScript.Runtime;
using MessagesVS.Runtime;
using Event = VisualScript.Runtime.Event;

namespace MessagesVS.Tests
{
    // The test assemblies are compiled into the project the package is in. The empty
    // AddComponentMenu keeps these instructions out of Visual Script's dropdowns there.

    /// <summary>
    /// Writes what a receiver sees: itself, the sender and the two parameters of the test message.
    /// </summary>
    [AddComponentMenu("")]
    [Serializable]
    public class RecordMessageTest : Instruction
    {
        public static readonly List<string> Log = new List<string>();

        public MessageParameterSelector amount = new MessageParameterSelector();
        public MessageParameterSelector label = new MessageParameterSelector();

        public int waitFrames;

        protected override async Awaitable Run(Args args)
        {
            for (int i = 0; i < this.waitFrames; ++i) await this.NextFrame();
            if (this.ParentCancelToken.Get) return;

            string source = args.Source != null ? args.Source.name : "null";
            string target = args.Target != null ? args.Target.name : "null";

            Log.Add($"{source}|{target}|{this.amount.Get<double>(args)}|{this.label.Get<string>(args)}");
        }
    }

    [AddComponentMenu("")]
    [Serializable]
    public class CallbackTest : Instruction
    {
        public Action action;

        protected override Awaitable Run(Args args)
        {
            this.action?.Invoke();
            return Done;
        }
    }

    /// <summary>
    /// Writes whether the instruction before it succeeded.
    /// </summary>
    [AddComponentMenu("")]
    [Serializable]
    public class ResultTest : Instruction
    {
        public static readonly List<string> Log = new List<string>();

        protected override Awaitable Run(Args args)
        {
            Log.Add(this.PreviousResult.IsSuccess ? "success" : "failure");
            return Done;
        }
    }

    /// <summary>
    /// A game object that cannot be read.
    /// </summary>
    [AddComponentMenu("")]
    [Serializable]
    public class FailingObjectTest : TypeGameObject
    {
        public override GameObject Get(Args args) => throw new InvalidOperationException("broken on purpose");

        public override string ToString() => "Failing";
    }

    public sealed class MessagePlayTests
    {
        private const BindingFlags FLAGS =
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;

        private readonly List<UnityEngine.Object> m_Objects = new List<UnityEngine.Object>();

        private Message m_Message;
        private MessageParameter m_Amount;
        private MessageParameter m_Label;

        [SetUp]
        public void SetUp()
        {
            RecordMessageTest.Log.Clear();
            ResultTest.Log.Clear();

            this.m_Amount = new MessageParameter("amount", new VariableValueNumber(1));
            this.m_Label = new MessageParameter("label", new VariableValueString("none"));
            this.m_Message = this.NewMessage("Damaged", this.m_Amount, this.m_Label);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (UnityEngine.Object item in this.m_Objects)
            {
                if (item != null) UnityEngine.Object.Destroy(item);
            }

            this.m_Objects.Clear();
            yield return null;
        }

        // HELPERS: -------------------------------------------------------------------------------

        private static T With<T>(T target, string field, object value)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo info = type.GetField(field, FLAGS);
                if (info == null) continue;

                info.SetValue(target, value);
                return target;
            }

            Assert.Fail($"{target.GetType().Name} has no field {field}");
            return target;
        }

        private Message NewMessage(string name, params MessageParameter[] parameters)
        {
            Message message = ScriptableObject.CreateInstance<Message>();
            message.name = name;
            message.SetParameters(parameters);

            this.m_Objects.Add(message);
            return message;
        }

        private GameObject NewObject(string name)
        {
            GameObject gameObject = new GameObject(name);
            this.m_Objects.Add(gameObject);
            return gameObject;
        }

        private Event NewEvent(string name, Trigger trigger, params Instruction[] instructions)
        {
            GameObject gameObject = this.NewObject(name);
            gameObject.SetActive(false);

            Event item = gameObject.AddComponent<Event>();
            With(item, "m_Triggers", trigger != null ? new Triggers(trigger) : new Triggers());
            With(item, "m_Instructions", new Instructions(instructions));

            gameObject.SetActive(true);
            return item;
        }

        private RecordMessageTest Record(int waitFrames = 0)
        {
            return new RecordMessageTest
            {
                amount = new MessageParameterSelector(this.m_Message, this.m_Amount),
                label = new MessageParameterSelector(this.m_Message, this.m_Label),
                waitFrames = waitFrames
            };
        }

        private TriggerMessageReceive Trigger(GameObject from = null, bool queue = false, bool filter = false)
        {
            TriggerMessageReceive trigger = this.Trigger(queue ? MessageIfRunning.Queue : MessageIfRunning.Ignore);
            if (filter || from != null) With(trigger, "m_From", new GetMessageSender(from));

            return trigger;
        }

        private TriggerMessageReceive Trigger(MessageIfRunning ifRunning)
        {
            TriggerMessageReceive trigger = With(new TriggerMessageReceive(), "m_Message", this.m_Message);
            return With(trigger, "m_IfRunning", ifRunning);
        }

        private InstructionMessageWait Wait(Message message, params Instruction[] instructions)
        {
            InstructionMessageWait wait = With(new InstructionMessageWait(), "m_Message", message);
            return With(wait, "m_Instructions", new Instructions(instructions));
        }

        private Event Listener(string name, GameObject from = null, bool queue = false, int waitFrames = 0)
        {
            return this.NewEvent(name, this.Trigger(from, queue), this.Record(waitFrames));
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; ++i) yield return null;
        }

        private static string Log => string.Join(";", RecordMessageTest.Log);

        // INSTRUCTION AND TRIGGER: ---------------------------------------------------------------

        [UnityTest]
        public IEnumerator Instruction_SendsItsValues_AndDefaultsForTheRest()
        {
            this.Listener("Receiver");

            MessageValue amount = MessageValue.Create(this.m_Amount);
            amount.SetConstant(new VariableValueNumber(12));

            MessageValues values = new MessageValues();
            values.Set(amount);

            InstructionMessageBroadcast broadcast = new InstructionMessageBroadcast();
            With(broadcast, "m_Message", this.m_Message);
            With(broadcast, "m_Values", values);

            this.NewEvent("Sender", null, broadcast).Run();

            Assert.AreEqual("Receiver|Sender|12|none", Log, "the sender is the Source of the broadcasting Event");
            yield break;
        }

        [UnityTest]
        public IEnumerator Instruction_WithoutMessage_DoesNothing()
        {
            this.Listener("Receiver");
            this.NewEvent("Sender", null, new InstructionMessageBroadcast()).Run();

            Assert.AreEqual(string.Empty, Log);
            yield break;
        }

        [UnityTest]
        public IEnumerator Broadcast_ReachesEveryListener_InTheOrderTheyWereEnabled()
        {
            this.Listener("A");
            this.Listener("B");
            this.Listener("C");

            Message other = this.NewMessage("Other");
            this.NewEvent("D", With(new TriggerMessageReceive(), "m_Message", other), this.Record());

            GameObject sender = this.NewObject("Enemy");
            Assert.AreEqual(3, this.m_Message.Broadcast(sender, ("amount", 5), ("label", "fire")));
            Assert.AreEqual("A|Enemy|5|fire;B|Enemy|5|fire;C|Enemy|5|fire", Log);
            Assert.AreEqual(3, MessageHub.CountTriggers(this.m_Message));
            yield break;
        }

        [UnityTest]
        public IEnumerator From_OnlyLetsItsObjectThrough_AndIsReadOnEveryBroadcast()
        {
            GameObject first = this.NewObject("First");
            GameObject second = this.NewObject("Second");

            TriggerMessageReceive trigger = this.Trigger(first);
            this.NewEvent("Watcher", trigger, this.Record());
            this.Listener("Anyone");

            this.m_Message.Broadcast(first);
            this.m_Message.Broadcast(second);
            Assert.AreEqual("Watcher|First|1|none;Anyone|First|1|none;Anyone|Second|1|none", Log);

            // The watched object changes at runtime
            RecordMessageTest.Log.Clear();
            With(trigger, "m_From", new GetMessageSender(second));

            this.m_Message.Broadcast(first);
            this.m_Message.Broadcast(second);
            Assert.AreEqual("Anyone|First|1|none;Watcher|Second|1|none;Anyone|Second|1|none", Log);

            // A From that yields no object never matches
            RecordMessageTest.Log.Clear();
            With(trigger, "m_From", new GetMessageSender((GameObject) null));

            Assert.AreEqual(1, this.m_Message.Broadcast(null));
            Assert.AreEqual("Anyone|null|1|none", Log);
            yield break;
        }

        [UnityTest]
        public IEnumerator RunningEvent_WithoutQueue_IgnoresTheBroadcast_AndKeepsItsValues()
        {
            Event listener = this.Listener("Receiver", waitFrames: 1);
            GameObject one = this.NewObject("One");
            GameObject two = this.NewObject("Two");

            Assert.AreEqual(1, this.m_Message.Broadcast(one, ("amount", 4), ("label", "deep")));
            Assert.AreEqual(0, this.m_Message.Broadcast(two, ("amount", 9)));
            Assert.AreEqual(string.Empty, Log, "the receiver is waiting");

            yield return Frames(3);

            Assert.AreEqual("Receiver|One|4|deep", Log);
            Assert.IsFalse(listener.IsRunning);
        }

        [UnityTest]
        public IEnumerator RunningEvent_WithQueue_HandlesBroadcastsInOrder()
        {
            TriggerMessageReceive trigger = this.Trigger(queue: true);
            this.NewEvent("Receiver", trigger, this.Record(1));

            GameObject one = this.NewObject("One");
            GameObject two = this.NewObject("Two");

            Assert.AreEqual(1, this.m_Message.Broadcast(one, ("amount", 1)));
            Assert.AreEqual(1, this.m_Message.Broadcast(two, ("amount", 2)));
            Assert.AreEqual(1, this.m_Message.Broadcast(one, ("amount", 3), ("label", "last")));
            Assert.AreEqual(2, trigger.QueueCount);

            yield return Frames(8);

            Assert.AreEqual("Receiver|One|1|none;Receiver|Two|2|none;Receiver|One|3|last", Log);
            Assert.AreEqual(0, trigger.QueueCount);
        }

        [UnityTest]
        public IEnumerator Queue_KeepsTheNewest32_AndWarnsOnce()
        {
            TriggerMessageReceive trigger = this.Trigger(queue: true);
            this.NewEvent("Receiver", trigger, this.Record(1));

            LogAssert.Expect(LogType.Warning, new Regex("queue of 'On Message Damaged' is full"));

            int total = TriggerMessageReceive.QUEUE_LIMIT + 6;
            for (int i = 0; i < total; ++i) this.m_Message.Broadcast(null, ("amount", i));

            Assert.AreEqual(TriggerMessageReceive.QUEUE_LIMIT, trigger.QueueCount);
            yield return Frames(TriggerMessageReceive.QUEUE_LIMIT * 2 + 8);

            Assert.AreEqual(TriggerMessageReceive.QUEUE_LIMIT + 1, RecordMessageTest.Log.Count);
            Assert.AreEqual("Receiver|null|0|none", RecordMessageTest.Log[0], "the one that was running");
            Assert.AreEqual("Receiver|null|6|none", RecordMessageTest.Log[1], "the oldest that was kept");
            Assert.AreEqual($"Receiver|null|{total - 1}|none", RecordMessageTest.Log[^1]);
        }

        [UnityTest]
        public IEnumerator Queue_IsEmptiedWhenTheTriggerIsDisabled()
        {
            TriggerMessageReceive trigger = this.Trigger(queue: true);
            Event listener = this.NewEvent("Receiver", trigger, this.Record(1));

            this.m_Message.Broadcast(null, ("amount", 1));
            this.m_Message.Broadcast(null, ("amount", 2));
            Assert.AreEqual(1, trigger.QueueCount);

            listener.gameObject.SetActive(false);
            Assert.AreEqual(0, trigger.QueueCount);
            Assert.AreEqual(0, MessageHub.CountTriggers(this.m_Message));

            listener.gameObject.SetActive(true);
            yield return Frames(4);

            Assert.AreEqual(1, this.m_Message.Broadcast(null), "it listens again");
        }

        [UnityTest]
        public IEnumerator TriggersChangedDuringABroadcast_AreSkippedOrLeftOut()
        {
            CallbackTest change = new CallbackTest();
            this.NewEvent("First", this.Trigger(), change, this.Record());
            Event second = this.Listener("Second");
            this.Listener("Third");

            Event late = this.Listener("Late");
            late.gameObject.SetActive(false);

            change.action = () =>
            {
                second.gameObject.SetActive(false);
                late.gameObject.SetActive(true);
            };

            Assert.AreEqual(2, this.m_Message.Broadcast(null));
            Assert.AreEqual("First|null|1|none;Third|null|1|none", Log);

            UnityEngine.Object.Destroy(late.gameObject);
            yield return null;

            Assert.AreEqual(2, MessageHub.CountTriggers(this.m_Message));
        }

        [UnityTest]
        public IEnumerator Receiver_CanBroadcastWhileItHandlesAMessage()
        {
            Message second = this.NewMessage("Second");
            CallbackTest forward = new CallbackTest { action = () => second.Broadcast(null) };

            this.NewEvent("Relay", this.Trigger(), this.Record(), forward);
            this.NewEvent("End", With(new TriggerMessageReceive(), "m_Message", second), this.Record());

            this.m_Message.Broadcast(null, ("amount", 7));
            Assert.AreEqual("Relay|null|7|none;End|null|0|", Log, "End was not started by Damaged");
            yield break;
        }

        [UnityTest]
        public IEnumerator Receiver_ThatFails_DoesNotKeepTheOthersFromTheBroadcast()
        {
            // One whose instruction fails, and one whose From cannot even be read
            this.NewEvent(
                "Broken", this.Trigger(),
                new CallbackTest { action = () => throw new InvalidOperationException("broken on purpose") }
            );

            TriggerMessageReceive unreadable = this.Trigger();
            With(unreadable, "m_From", new GetMessageSender(new FailingObjectTest()));
            this.NewEvent("Unreadable", unreadable, this.Record());

            this.Listener("After");

            LogAssert.ignoreFailingMessages = true;

            try
            {
                Assert.AreEqual(2, this.m_Message.Broadcast(null, ("amount", 3)), "Broken started, Unreadable did not");
                Assert.AreEqual("After|null|3|none", Log);

                yield return null;
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        // IF RUNNING: RESTART: -------------------------------------------------------------------

        [UnityTest]
        public IEnumerator RunningEvent_WithRestart_StopsAndStartsAgainForTheNewestBroadcast()
        {
            TriggerMessageReceive trigger = this.Trigger(MessageIfRunning.Restart);
            Event listener = this.NewEvent("Receiver", trigger, this.Record(3));

            GameObject one = this.NewObject("One");
            GameObject two = this.NewObject("Two");
            GameObject three = this.NewObject("Three");

            Assert.AreEqual(1, this.m_Message.Broadcast(one, ("amount", 1)));
            yield return null;

            Assert.AreEqual(1, this.m_Message.Broadcast(two, ("amount", 2)));
            Assert.AreEqual(1, this.m_Message.Broadcast(three, ("amount", 3), ("label", "last")));

            Assert.AreEqual(1, trigger.QueueCount, "only the newest is kept");
            Assert.AreEqual(string.Empty, Log);

            yield return Frames(8);

            Assert.AreEqual("Receiver|Three|3|last", Log, "the first run was stopped before it got to the end");
            Assert.AreEqual(0, trigger.QueueCount);
            Assert.IsFalse(listener.IsRunning);
        }

        // LOOP PROTECTION: -----------------------------------------------------------------------

        [UnityTest]
        public IEnumerator Event_ThatBroadcastsWhatItReceives_WithQueue_IsStoppedInTheSameFrame()
        {
            yield return this.EventThatBroadcastsWhatItReceives(MessageIfRunning.Queue);
        }

        [UnityTest]
        public IEnumerator Event_ThatBroadcastsWhatItReceives_WithRestart_IsStoppedInTheSameFrame()
        {
            yield return this.EventThatBroadcastsWhatItReceives(MessageIfRunning.Restart);
        }

        [UnityTest]
        public IEnumerator Event_ThatBroadcastsWhatItReceives_WithIgnore_RunsOnce()
        {
            CallbackTest again = new CallbackTest { action = () => this.m_Message.Broadcast(null) };
            this.NewEvent("Echo", this.Trigger(MessageIfRunning.Ignore), this.Record(), again);

            Assert.AreEqual(1, this.m_Message.Broadcast(null));
            Assert.AreEqual(1, RecordMessageTest.Log.Count);
            yield break;
        }

        private IEnumerator EventThatBroadcastsWhatItReceives(MessageIfRunning ifRunning)
        {
            TriggerMessageReceive trigger = this.Trigger(ifRunning);

            CallbackTest again = new CallbackTest { action = () => this.m_Message.Broadcast(null) };
            Event echo = this.NewEvent("Echo", trigger, this.Record(), again);

            LogAssert.Expect(LogType.Warning, new Regex("The Event 'Echo' started 100 times in one frame"));

            int warnings = 0;

            void OnLog(string text, string stackTrace, LogType type)
            {
                if (type == LogType.Warning && text.Contains("times in one frame")) warnings += 1;
            }

            Application.logMessageReceived += OnLog;

            try
            {
                this.m_Message.Broadcast(null);

            }
            catch
            {
                Application.logMessageReceived -= OnLog;
                throw;
            }

            Assert.AreEqual(
                1 + TriggerMessageReceive.MAX_STARTS_PER_FRAME,
                RecordMessageTest.Log.Count,
                "once for the broadcast and then as often as its own broadcasts may start it in a frame"
            );

            Assert.AreEqual(0, trigger.QueueCount, "what still waited was discarded");
            Assert.IsFalse(echo.IsRunning);

            // In the next frame it works as before, and does not warn again
            yield return null;
            RecordMessageTest.Log.Clear();

            try
            {
                this.m_Message.Broadcast(null);
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }

            Assert.AreEqual(1 + TriggerMessageReceive.MAX_STARTS_PER_FRAME, RecordMessageTest.Log.Count);
            Assert.AreEqual(1, warnings);
        }

        [UnityTest]
        public IEnumerator Listeners_ThatAnswerEachOtherInACircle_AreStoppedAtTheLimit()
        {
            Message answer = this.NewMessage("Answer");

            int heard = 0;

            Guid circle = this.m_Message.Subscribe(_ =>
            {
                heard += 1;
                answer.Broadcast(null);
            });

            Guid back = answer.Subscribe(_ => this.m_Message.Broadcast(null));

            #if UNITY_EDITOR
            List<MessageRecord> records = new List<MessageRecord>();
            void OnBroadcast(MessageRecord record) => records.Add(record);
            MessageHub.EventBroadcast += OnBroadcast;
            #endif

            LogAssert.Expect(LogType.Warning, new Regex("was not broadcast: 32 broadcasts were already under way"));

            try
            {
                this.m_Message.Broadcast(null);
            }
            finally
            {
                #if UNITY_EDITOR
                MessageHub.EventBroadcast -= OnBroadcast;
                #endif
            }

            Assert.AreEqual(MessageHub.MAX_NESTED / 2, heard, "every second broadcast under way is this Message");

            #if UNITY_EDITOR
            Assert.AreEqual(MessageHub.MAX_NESTED + 1, records.Count);
            Assert.AreEqual(1, records.FindAll(record => record.IsBlocked).Count, "the one too many is marked");
            Assert.IsTrue(records[0].IsBlocked, "it ends first, the outermost last");
            #endif

            this.m_Message.Unsubscribe(circle);
            answer.Unsubscribe(back);
            yield break;
        }

        // WAIT FOR MESSAGE: ----------------------------------------------------------------------

        [UnityTest]
        public IEnumerator Wait_GoesOnWhenTheMessageArrives_WithItsSenderAndValues()
        {
            List<string> steps = new List<string>();

            Event waiter = this.NewEvent(
                "Waiter", null,
                new CallbackTest { action = () => steps.Add("before") },
                this.Wait(this.m_Message, this.Record()),
                new ResultTest(),
                new CallbackTest { action = () => steps.Add("after") }
            );

            GameObject enemy = this.NewObject("Enemy");

            Assert.AreEqual(0, this.m_Message.Broadcast(enemy), "nobody waits yet, and it is not kept for later");

            waiter.Run();
            Assert.AreEqual(1, MessageHub.CountReceivers(this.m_Message));
            Assert.AreEqual(0, MessageHub.CountTriggers(this.m_Message));

            yield return Frames(2);
            Assert.AreEqual("before", string.Join(",", steps));
            Assert.IsTrue(waiter.IsRunning);

            Assert.AreEqual(1, this.m_Message.Broadcast(enemy, ("amount", 5), ("label", "now")));
            Assert.AreEqual(0, MessageHub.CountReceivers(this.m_Message), "it stops listening at once");
            Assert.AreEqual(0, this.m_Message.Broadcast(enemy, ("amount", 6)), "only the first is taken");

            Assert.AreEqual(string.Empty, Log, "its Instructions start in the frame after");

            yield return Frames(2);

            Assert.AreEqual("Waiter|Enemy|5|now", Log);
            Assert.AreEqual("before,after", string.Join(",", steps));
            Assert.AreEqual("success", string.Join(",", ResultTest.Log));
            Assert.IsFalse(waiter.IsRunning);
        }

        [UnityTest]
        public IEnumerator Wait_KeepsTheValuesOfTheRunItIsIn()
        {
            Message answer = this.NewMessage("Answer");

            // Started by Damaged, it waits for Answer and then still reads what Damaged sent
            this.NewEvent("Waiter", this.Trigger(), this.Wait(answer, this.Record()));

            GameObject enemy = this.NewObject("Enemy");
            GameObject friend = this.NewObject("Friend");

            this.m_Message.Broadcast(enemy, ("amount", 7), ("label", "outer"));
            yield return null;

            Assert.AreEqual(1, answer.Broadcast(friend));
            yield return Frames(2);

            Assert.AreEqual("Waiter|Friend|7|outer", Log, "the sender of Answer is the Target");
        }

        [UnityTest]
        public IEnumerator Wait_WithFrom_OnlyTakesItsSender()
        {
            GameObject boss = this.NewObject("Boss");
            GameObject minion = this.NewObject("Minion");

            InstructionMessageWait wait = this.Wait(this.m_Message, this.Record());
            With(wait, "m_From", new GetMessageSender(boss));

            Event waiter = this.NewEvent("Waiter", null, wait);
            waiter.Run();

            Assert.AreEqual(0, this.m_Message.Broadcast(minion, ("amount", 1)));
            Assert.AreEqual(1, MessageHub.CountReceivers(this.m_Message), "it keeps waiting");

            yield return Frames(2);
            Assert.AreEqual(string.Empty, Log);

            Assert.AreEqual(1, this.m_Message.Broadcast(boss, ("amount", 2)));
            yield return Frames(2);

            Assert.AreEqual("Waiter|Boss|2|none", Log);
        }

        [UnityTest]
        public IEnumerator Wait_ThatTimesOut_SkipsItsInstructions_AndFails()
        {
            InstructionMessageWait wait = this.Wait(this.m_Message, this.Record());
            With(wait, "m_Timeout", new EnablerSignalGetNumber(true, 0.05f));

            Event waiter = this.NewEvent("Waiter", null, wait, new ResultTest());
            waiter.Run();

            float giveUp = Time.realtimeSinceStartup + 10f;
            while (waiter.IsRunning && Time.realtimeSinceStartup < giveUp) yield return null;

            Assert.IsFalse(waiter.IsRunning, "the wait ended by itself");
            Assert.AreEqual(string.Empty, Log);
            Assert.AreEqual("failure", string.Join(",", ResultTest.Log), "what follows can react, as after a failed If");

            Assert.AreEqual(0, MessageHub.CountReceivers(this.m_Message));
            Assert.AreEqual(0, this.m_Message.Broadcast(null));
        }

        [UnityTest]
        public IEnumerator Wait_WithoutMessage_FailsAtOnce()
        {
            Event waiter = this.NewEvent("Waiter", null, this.Wait(null, this.Record()), new ResultTest());
            waiter.Run();

            Assert.IsFalse(waiter.IsRunning);
            Assert.AreEqual("failure", string.Join(",", ResultTest.Log));
            Assert.AreEqual(string.Empty, Log);
            yield break;
        }

        [UnityTest]
        public IEnumerator Wait_EndsWhenItsEventIsStopped_AlsoInsideItsInstructions()
        {
            List<string> steps = new List<string>();

            Event waiter = this.NewEvent(
                "Waiter", null,
                this.Wait(this.m_Message, this.Record(5)),
                new CallbackTest { action = () => steps.Add("after") }
            );

            // Stopped while it waits
            waiter.Run();
            yield return null;

            waiter.Stop();
            yield return Frames(2);

            Assert.IsFalse(waiter.IsRunning);
            Assert.AreEqual(0, MessageHub.CountReceivers(this.m_Message));
            Assert.AreEqual(0, this.m_Message.Broadcast(null));

            // Stopped while its Instructions run
            waiter.Run();
            yield return null;

            Assert.AreEqual(1, this.m_Message.Broadcast(null));
            yield return Frames(2);
            Assert.IsTrue(waiter.IsRunning, "its Instructions take five frames");

            waiter.Stop();
            yield return Frames(8);

            Assert.IsFalse(waiter.IsRunning);
            Assert.AreEqual(string.Empty, Log);
            Assert.AreEqual(0, steps.Count);

            // And it can be used again
            waiter.Run();
            yield return null;

            Assert.AreEqual(1, this.m_Message.Broadcast(null, ("amount", 9)));
            yield return Frames(10);

            Assert.AreEqual("Waiter|null|9|none", Log);
            Assert.AreEqual("after", string.Join(",", steps));
        }

        [UnityTest]
        public IEnumerator Wait_OfADisabledObject_NoLongerListens()
        {
            Event waiter = this.NewEvent("Waiter", null, this.Wait(this.m_Message, this.Record()));
            waiter.Run();
            yield return null;

            waiter.gameObject.SetActive(false);

            Assert.AreEqual(0, this.m_Message.Broadcast(null), "not even in the frame it was disabled in");

            yield return Frames(2);
            Assert.AreEqual(0, MessageHub.CountReceivers(this.m_Message));
            Assert.AreEqual(string.Empty, Log);
        }

        // CHANGING THE MESSAGE: ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator RenamedParameter_KeepsWorking_AndARetypedOneFallsBackToItsDefault()
        {
            this.Listener("Receiver");

            MessageValue amount = MessageValue.Create(this.m_Amount);
            amount.SetConstant(new VariableValueNumber(12));

            MessageValues values = new MessageValues();
            values.Set(amount);

            InstructionMessageBroadcast broadcast = new InstructionMessageBroadcast();
            With(broadcast, "m_Message", this.m_Message);
            With(broadcast, "m_Values", values);
            Event sender = this.NewEvent("Sender", null, broadcast);

            With(this.m_Amount, "m_Tag", new IdString("damage"));
            sender.Run();
            Assert.AreEqual("Receiver|Sender|12|none", Log);

            RecordMessageTest.Log.Clear();
            With(this.m_Amount, "m_Value", new VariableValueString("7"));
            sender.Run();

            Assert.AreEqual("Receiver|Sender|7|none", Log, "the number is no longer sent; the new default is");
            yield break;
        }

        // SCRIPTS: -------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator Script_CanBroadcastAndListen()
        {
            this.Listener("Receiver");
            GameObject sender = this.NewObject("Script");

            List<string> heard = new List<string>();
            Guid id = this.m_Message.Subscribe(received =>
            {
                heard.Add($"{received.Message.name}|{received.Sender.name}|{received.Get<double>("amount")}|{received.Get<string>("label")}");
            });

            Assert.AreNotEqual(Guid.Empty, id);

            this.m_Message.Broadcast(sender, ("amount", 2.5f), ("label", "x"));
            Assert.AreEqual("Receiver|Script|2.5|x", Log);
            Assert.AreEqual("Damaged|Script|2.5|x", string.Join(";", heard));

            this.m_Message.Unsubscribe(id);
            this.m_Message.Broadcast(sender);
            Assert.AreEqual(1, heard.Count);
            yield break;
        }

        [UnityTest]
        public IEnumerator Script_UnknownParameterOrWrongType_LogsAnError_AndSendsTheDefault()
        {
            this.Listener("Receiver");

            LogAssert.Expect(LogType.Error, new Regex("has no parameter 'speed'"));
            LogAssert.Expect(LogType.Error, new Regex("Parameter 'amount' .* cannot take the value 'a lot'"));

            this.m_Message.Broadcast(null, ("speed", 3), ("amount", "a lot"));
            Assert.AreEqual("Receiver|null|1|none", Log);
            yield break;
        }

        // MONITOR: -------------------------------------------------------------------------------

        #if UNITY_EDITOR

        [UnityTest]
        public IEnumerator Monitor_GetsOneRecordForEachBroadcast()
        {
            GameObject enemy = this.NewObject("Enemy");
            this.Listener("Started");
            this.Listener("Busy", waitFrames: 2);
            this.Listener("Queued", queue: true, waitFrames: 2);
            this.Listener("Other", from: this.NewObject("SomeoneElse"));
            this.NewEvent("Restarted", this.Trigger(MessageIfRunning.Restart), this.Record(2));

            Event waiter = this.NewEvent("Waiter", null, this.Wait(this.m_Message));
            waiter.Run();

            List<MessageRecord> records = new List<MessageRecord>();
            void OnBroadcast(MessageRecord record) => records.Add(record);

            MessageHub.EventBroadcast += OnBroadcast;

            try
            {
                this.m_Message.Broadcast(enemy, ("amount", 3));
                this.m_Message.Broadcast(enemy, ("amount", 4), ("label", "again"));
            }
            finally
            {
                MessageHub.EventBroadcast -= OnBroadcast;
            }

            Assert.AreEqual(2, records.Count);

            MessageRecord first = records[0];
            Assert.AreEqual(4, first.Count(MessageResult.Started), "all but the one that watches someone else");
            Assert.AreEqual(1, first.Count(MessageResult.Resumed));
            Assert.AreSame(waiter.gameObject, first.Receivers.Find(r => r.Result == MessageResult.Resumed).GameObject);
            Assert.IsFalse(first.IsBlocked);

            MessageRecord second = records[1];
            Assert.AreSame(this.m_Message, second.Message);
            Assert.AreSame(enemy, second.Sender);
            Assert.AreEqual("amount=4,label=again", string.Join(",", second.Values.ConvertAll(v => $"{v.Name}={v.Text}")));

            Assert.AreEqual(1, second.Count(MessageResult.Started));
            Assert.AreEqual(1, second.Count(MessageResult.IgnoredRunning));
            Assert.AreEqual(1, second.Count(MessageResult.Queued));
            Assert.AreEqual(1, second.Count(MessageResult.FilteredByFrom));
            Assert.AreEqual(1, second.Count(MessageResult.Restarted));
            Assert.AreEqual(0, second.Count(MessageResult.Resumed), "the wait was over");

            yield return Frames(8);
        }

        #endif
    }
}
