using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using MessagesVS.Editor;
using VisualScript.Runtime;
using MessagesVS.Runtime;
using Event = VisualScript.Runtime.Event;

namespace MessagesVS.Tests
{
    public sealed class MessageEditorTests
    {
        private const BindingFlags FLAGS =
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;

        private const string INSTRUCTIONS = "m_Instructions.m_Instructions";
        private const string TRIGGERS = "m_Triggers.m_Triggers";

        private readonly List<UnityEngine.Object> m_Objects = new List<UnityEngine.Object>();

        private Message m_Message;
        private MessageParameter m_Amount;
        private MessageParameter m_Label;

        private string m_Folder;

        [SetUp]
        public void SetUp()
        {
            this.m_Amount = new MessageParameter("amount", new VariableValueNumber(3));
            this.m_Label = new MessageParameter("label", new VariableValueString("none"));
            this.m_Message = this.NewMessage("Damaged", this.m_Amount, this.m_Label);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (EditorWindow window in Resources.FindObjectsOfTypeAll<TestHostWindow>()) window.Close();

            foreach (UnityEngine.Object item in this.m_Objects)
            {
                if (item != null) UnityEngine.Object.DestroyImmediate(item);
            }

            this.m_Objects.Clear();

            if (this.m_Folder != null)
            {
                AssetDatabase.DeleteAsset(this.m_Folder);
                this.m_Folder = null;
            }
        }

        // HELPERS: -------------------------------------------------------------------------------

        private class TestHostWindow : EditorWindow
        { }

        // NOTHING LEFT BEHIND: -------------------------------------------------------------------

        [Test]
        public void TestTypes_DoNotShowInVisualScriptDropdowns()
        {
            foreach (Type listed in new[] { typeof(Instruction), typeof(Condition), typeof(Trigger), typeof(TypeGameObject) })
            {
                string[] leaked = VisualScript.Editor.TypeUtils.GetTypesDerivedFrom(listed)
                    .Where(type => type.Assembly.GetName().Name.StartsWith("MessagesVS.Tests"))
                    .Select(type => type.FullName)
                    .ToArray();

                Assert.IsEmpty(leaked, $"test types in the {listed.Name} dropdown");
            }
        }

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

        private SerializedObject NewEvent(Trigger trigger, Instruction instruction)
        {
            GameObject gameObject = new GameObject("Test Event");
            this.m_Objects.Add(gameObject);

            SerializedObject serialized = new SerializedObject(gameObject.AddComponent<Event>());
            if (trigger != null) SetFirst(serialized, TRIGGERS, trigger);
            if (instruction != null) SetFirst(serialized, INSTRUCTIONS, instruction);

            return serialized;
        }

        private static void SetFirst(SerializedObject serialized, string path, object value)
        {
            SetList(serialized, path, value);
        }

        private static void SetList(SerializedObject serialized, string path, params object[] values)
        {
            SerializedProperty list = serialized.FindProperty(path);
            list.arraySize = values.Length;

            for (int i = 0; i < values.Length; ++i)
            {
                list.GetArrayElementAtIndex(i).managedReferenceValue = values[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            serialized.Update();
        }

        /// <summary>
        /// A folder for the assets of one test. It is deleted when the test is over.
        /// </summary>
        private string Folder()
        {
            if (this.m_Folder != null) return this.m_Folder;

            string name = $"MessagesTests-{Guid.NewGuid().ToString("N")[..8]}";
            AssetDatabase.CreateFolder("Assets", name);

            this.m_Folder = $"Assets/{name}";
            return this.m_Folder;
        }

        private Message NewSavedMessage(string name)
        {
            Message message = ScriptableObject.CreateInstance<Message>();
            AssetDatabase.CreateAsset(message, $"{this.Folder()}/{name}.asset");

            return message;
        }

        /// <summary>
        /// Saves an Event with the given trigger and instructions as a prefab.
        /// </summary>
        private string NewPrefab(string name, Trigger trigger, params Instruction[] instructions)
        {
            GameObject root = new GameObject(name);

            SerializedObject serialized = new SerializedObject(root.AddComponent<Event>());
            if (trigger != null) SetList(serialized, TRIGGERS, trigger);
            if (instructions.Length != 0) SetList(serialized, INSTRUCTIONS, instructions);

            string path = $"{this.Folder()}/{name}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);

            // Only the prefab is left, not the object it was made from
            UnityEngine.Object.DestroyImmediate(root);

            return path;
        }

        private static InstructionMessageWait Wait(Message message, params Instruction[] instructions)
        {
            InstructionMessageWait wait = With(new InstructionMessageWait(), "m_Message", message);
            return With(wait, "m_Instructions", new Instructions(instructions));
        }

        private static string Describe(List<MessageUsage> usages)
        {
            return string.Join(";", usages.Select(usage => $"{usage.Kind}|{usage.Message.name}|{usage.ObjectName}|{usage.Location}"));
        }

        private static void Show(VisualElement element)
        {
            TestHostWindow window = ScriptableObject.CreateInstance<TestHostWindow>();
            window.ShowUtility();
            window.rootVisualElement.Add(element);
        }

        private InstructionMessageBroadcast Broadcast()
        {
            return With(new InstructionMessageBroadcast(), "m_Message", this.m_Message);
        }

        private static string Parameters(Args data, Message message)
        {
            List<string> texts = new List<string>();
            for (int i = 0; i < message.ParameterCount; ++i)
            {
                MessageParameter parameter = message.GetParameter(i);
                PropertyName key = (PropertyName) typeof(MessageParameter)
                    .GetProperty("Key", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(parameter);

                texts.Add(data.TryConvertParameter(key, out string text) ? $"{parameter.Name}={text}" : $"{parameter.Name}=?");
            }

            return string.Join(",", texts);
        }

        // ASSET: ---------------------------------------------------------------------------------

        [Test]
        public void Parameters_HaveTheirOwnIds_AlsoAfterACopy()
        {
            Assert.AreNotEqual(this.m_Amount.Id, this.m_Label.Id);
            Assert.AreEqual(32, this.m_Amount.Id.Length);

            MessageParameter copy = new MessageParameter("copy", new VariableValueBool(true));
            With(copy, "m_Id", this.m_Amount.Id);

            this.m_Message.SetParameters(this.m_Amount, this.m_Label, copy);

            Assert.AreNotEqual(this.m_Amount.Id, copy.Id, "the later copy gets a new id");
            Assert.AreSame(copy, this.m_Message.FindParameter(copy.Id));
            Assert.AreSame(this.m_Amount, this.m_Message.FindParameterByName("amount"));
            Assert.AreEqual(typeof(double), this.m_Amount.ValueType);
            Assert.AreEqual(typeof(bool), copy.ValueType);
        }

        [Test]
        public void EveryVariableType_CanBeSent()
        {
            Type[] variableTypes = TypeCache.GetTypesDerivedFrom<VariableValueBase>()
                .Where(type => !type.IsAbstract && !type.IsGenericType)
                .ToArray();

            Assert.GreaterOrEqual(variableTypes.Length, 14);

            foreach (Type variableType in variableTypes)
            {
                VariableValueBase defaultValue = (VariableValueBase) Activator.CreateInstance(variableType);
                MessageParameter parameter = new MessageParameter("value", defaultValue);

                Assert.IsTrue(MessageValue.Supports(parameter.ValueType), variableType.Name);

                MessageValue value = MessageValue.Create(parameter);
                Assert.NotNull(value, variableType.Name);
                Assert.AreEqual(parameter.ValueType, value.ValueType, variableType.Name);
                Assert.AreEqual(parameter.Id, value.Id);

                using Args data = Args.Get();
                using Args args = Args.Get();
                value.Write(data, MessageParameter.GetKey(parameter.Id), args);

                Type reader = typeof(MessageParameterSelector).Assembly.GetTypes().FirstOrDefault(type =>
                    type.Name.EndsWith("MessageParameter") &&
                    MessageParameterSelectorDrawer.GetValueType(type) == parameter.ValueType);

                Assert.NotNull(reader, $"no value source reads a {parameter.ValueType.Name}");
            }
        }

        [Test]
        public void Values_SendOwnValuesAndDefaults()
        {
            MessageValue amount = MessageValue.Create(this.m_Amount);
            amount.SetConstant(new VariableValueNumber(12));

            MessageValue orphan = MessageValue.Create(new MessageParameter("gone", new VariableValueBool(true)));

            MessageValues values = new MessageValues();
            values.Set(amount, orphan);

            using Args args = Args.Get();
            using (Args data = Args.Get())
            {
                values.Write(this.m_Message, data, args);
                Assert.AreEqual("amount=12,label=none", Parameters(data, this.m_Message));
            }

            // The parameter becomes a text: the number no longer fits and the default is sent
            With(this.m_Amount, "m_Value", new VariableValueString("seven"));

            using (Args data = Args.Get())
            {
                values.Write(this.m_Message, data, args);
                Assert.AreEqual("amount=seven,label=none", Parameters(data, this.m_Message));
            }
        }

        [Test]
        public void Selector_ReadsEmptyValues_WhenTheRunCarriesNoMessage()
        {
            MessageParameterSelector selector = new MessageParameterSelector(this.m_Message, this.m_Amount);

            using Args args = Args.Get();
            Assert.AreEqual(0d, selector.Get<double>(args));
            Assert.AreEqual(0d, selector.Get<double>(null));
            Assert.AreEqual(string.Empty, new TypeStringMessageParameter().Get(args));
            Assert.AreEqual("Damaged amount", selector.ToString());
            Assert.AreEqual("Message Parameter", new MessageParameterSelector().ToString());
        }

        [Test]
        public void Titles_NameTheMessageAndTheSender()
        {
            Assert.AreEqual("Broadcast Damaged", ((ITitle) this.Broadcast()).GetTitle(null, 0));

            TriggerMessageReceive trigger = With(new TriggerMessageReceive(), "m_Message", this.m_Message);
            Assert.AreEqual("On Message Damaged", ((ITitle) trigger).GetTitle(null, 0));

            GameObject enemy = new GameObject("Enemy");
            this.m_Objects.Add(enemy);

            With(trigger, "m_From", new GetMessageSender(enemy));
            StringAssert.StartsWith("On Message Damaged from ", ((ITitle) trigger).GetTitle(null, 0));
            StringAssert.Contains("Enemy", ((ITitle) trigger).GetTitle(null, 0));

            InstructionMessageWait wait = Wait(this.m_Message);
            Assert.AreEqual("Wait for Damaged", ((ITitle) wait).GetTitle(null, 0));

            With(wait, "m_From", new GetMessageSender(enemy));
            StringAssert.StartsWith("Wait for Damaged from ", ((ITitle) wait).GetTitle(null, 0));
            StringAssert.Contains("Enemy", ((ITitle) wait).GetTitle(null, 0));
        }

        // INSPECTOR: -----------------------------------------------------------------------------

        [Test]
        public void MessageInspector_ShowsTheParameterList()
        {
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(this.m_Message);
            this.m_Objects.Add(editor);

            VisualElement root = editor.CreateInspectorGUI();
            Show(root);

            Assert.NotNull(root.Q<MessageParameterListField>());
        }

        [Test]
        public void ValueRows_FollowTheMessage_AndTickingARowCreatesItsValue()
        {
            SerializedObject serialized = this.NewEvent(null, this.Broadcast());
            SerializedProperty values = serialized.FindProperty($"{INSTRUCTIONS}.Array.data[0].m_Values");
            SerializedProperty list = values.FindPropertyRelative("m_Values");

            MessageValuesElement element = new MessageValuesElement(values);
            Show(element);

            List<Toggle> toggles = element.Query<Toggle>(MessageValuesElement.NAME_TOGGLE).ToList();
            Assert.AreEqual(2, toggles.Count, "one row for each parameter");
            Assert.IsFalse(toggles[0].value, "nothing is set at first");
            Assert.AreEqual("Default: 3", element.Query<TextField>().First().value);
            Assert.AreEqual(0, list.arraySize);

            toggles[0].value = true;
            serialized.Update();

            Assert.AreEqual(1, list.arraySize);
            MessageValue created = (MessageValue) list.GetArrayElementAtIndex(0).managedReferenceValue;
            Assert.AreEqual(this.m_Amount.Id, created.Id);
            Assert.IsInstanceOf<MessageValueNumber>(created);

            toggles = element.Query<Toggle>(MessageValuesElement.NAME_TOGGLE).ToList();
            Assert.IsTrue(toggles[0].value);
            Assert.IsNull(element.Q(MessageValuesElement.NAME_STALE));

            // The parameter changes its type: the number is stale and can be removed
            With(this.m_Amount, "m_Value", new VariableValueBool(false));
            element.schedule.Execute(() => { }).ExecuteLater(0);
            typeof(MessageValuesElement).GetMethod("Refresh", FLAGS).Invoke(element, null);

            Assert.NotNull(element.Q(MessageValuesElement.NAME_STALE), "a warning offers to remove it");
            Assert.IsFalse(element.Query<Toggle>(MessageValuesElement.NAME_TOGGLE).First().value);

            typeof(MessageValuesElement).GetMethod("RemoveStale", FLAGS).Invoke(element, null);
            serialized.Update();

            Assert.AreEqual(0, list.arraySize);
            Assert.IsNull(element.Q(MessageValuesElement.NAME_STALE));

            // Unticking removes the value again
            toggles = element.Query<Toggle>(MessageValuesElement.NAME_TOGGLE).ToList();
            toggles[1].value = true;
            serialized.Update();
            Assert.AreEqual(1, list.arraySize);

            element.Query<Toggle>(MessageValuesElement.NAME_TOGGLE).ToList()[1].value = false;
            serialized.Update();
            Assert.AreEqual(0, list.arraySize);
        }

        [Test]
        public void ParameterPicker_OffersWhatTheEventListensFor_ByType()
        {
            TriggerMessageReceive trigger = With(new TriggerMessageReceive(), "m_Message", this.m_Message);
            InstructionCoreDebugLogText log = new InstructionCoreDebugLogText();
            With(log, "m_Text", new GetString(new TypeStringMessageParameter()));

            SerializedObject serialized = this.NewEvent(trigger, log);
            SerializedProperty selector = serialized.FindProperty(
                $"{INSTRUCTIONS}.Array.data[0].m_Text.m_Value.m_Parameter"
            );

            Assert.NotNull(selector);
            Assert.AreEqual(typeof(string), MessageParameterSelectorDrawer.GetValueType(typeof(TypeStringMessageParameter)));
            Assert.AreEqual(typeof(double), MessageParameterSelectorDrawer.GetValueType(typeof(TypeNumberMessageParameter)));

            MessageParameterSelectorElement element = new MessageParameterSelectorElement(selector, typeof(string));
            Show(element);

            DropdownField dropdown = element.Q<DropdownField>(MessageParameterSelectorElement.NAME_PARAMETER);
            CollectionAssert.AreEqual(new[] { "(none)", "label" }, dropdown.choices, "only the text parameter fits");
            Assert.AreEqual("(none)", dropdown.value);

            dropdown.value = "label";
            serialized.Update();

            Assert.AreEqual(this.m_Label.Id, selector.FindPropertyRelative("m_Id").stringValue);
            Assert.AreSame(this.m_Message, selector.FindPropertyRelative("m_Message").objectReferenceValue);
        }

        [Test]
        public void Anyone_IsOnlyOfferedInTheFromField()
        {
            TriggerMessageReceive trigger = With(new TriggerMessageReceive(), "m_Message", this.m_Message);
            SerializedObject serialized = this.NewEvent(trigger, this.Broadcast());

            ScopeByMessageFromAttribute scope = new ScopeByMessageFromAttribute();

            Assert.IsTrue(scope.Check(serialized.FindProperty($"{TRIGGERS}.Array.data[0].m_From.m_Value")));
            Assert.IsFalse(scope.Check(serialized.FindProperty($"{INSTRUCTIONS}.Array.data[0].m_Sender.m_Value")));
            Assert.IsTrue(new GetMessageSender().IsAnyone);
            Assert.IsFalse(new GetMessageSender((GameObject) null).IsAnyone);

            SerializedObject waiting = this.NewEvent(null, Wait(this.m_Message));
            Assert.IsTrue(scope.Check(waiting.FindProperty($"{INSTRUCTIONS}.Array.data[0].m_From.m_Value")));
        }

        [Test]
        public void ParameterPicker_AlsoOffersWhatTheObjectWaitsFor()
        {
            InstructionCoreDebugLogText log = new InstructionCoreDebugLogText();
            With(log, "m_Text", new GetString(new TypeStringMessageParameter()));

            // No trigger: the Event only waits for the Message, with the reader in the wait's own list
            SerializedObject serialized = this.NewEvent(null, Wait(this.m_Message, log));

            SerializedProperty selector = serialized.FindProperty(
                $"{INSTRUCTIONS}.Array.data[0].m_Instructions.m_Instructions.Array.data[0].m_Text.m_Value.m_Parameter"
            );

            Assert.NotNull(selector);

            MessageParameterSelectorElement element = new MessageParameterSelectorElement(selector, typeof(string));
            Show(element);

            DropdownField dropdown = element.Q<DropdownField>(MessageParameterSelectorElement.NAME_PARAMETER);
            CollectionAssert.AreEqual(new[] { "(none)", "label" }, dropdown.choices);
        }

        // IF RUNNING: ----------------------------------------------------------------------------

        [Test]
        public void QueueTickBoxOfEarlierVersions_IsReadAsIfRunning()
        {
            Assert.AreEqual(MessageIfRunning.Ignore, new TriggerMessageReceive().IfRunning, "as a new trigger behaved before");

            Message message = this.NewSavedMessage("Saved");
            string path = this.NewPrefab("Old Receiver", With(new TriggerMessageReceive(), "m_Message", message));

            // What 0.1.0 wrote for a ticked Queue
            string text = File.ReadAllText(path);
            StringAssert.Contains("m_IfRunning: 0", text);

            File.WriteAllText(path, text.Replace("m_IfRunning: 0", "m_Queue: 1"));
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            SerializedObject serialized = new SerializedObject(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<Event>());
            object trigger = serialized.FindProperty($"{TRIGGERS}.Array.data[0]").managedReferenceValue;

            Assert.IsInstanceOf<TriggerMessageReceive>(trigger);
            Assert.AreEqual(MessageIfRunning.Queue, ((TriggerMessageReceive) trigger).IfRunning);
            Assert.AreSame(message, ((TriggerMessageReceive) trigger).Message);
        }

        // OVERVIEW: ------------------------------------------------------------------------------

        [Test]
        public void Scanner_FindsTheNodesOfAnObject_AlsoInsideOtherInstructions()
        {
            Message answer = this.NewMessage("Answer");

            TriggerMessageReceive trigger = With(new TriggerMessageReceive(), "m_Message", this.m_Message);
            InstructionMessageBroadcast reply = With(new InstructionMessageBroadcast(), "m_Message", answer);

            SerializedObject serialized = this.NewEvent(trigger, Wait(answer, reply, new InstructionMessageBroadcast()));
            GameObject gameObject = ((Component) serialized.targetObject).gameObject;

            List<MessageUsage> usages = new List<MessageUsage>();
            MessageUsageScanner.ScanGameObject(gameObject, "Assets/Some.unity", usages);

            CollectionAssert.AreEquivalent(
                new[]
                {
                    "Receive|Damaged|Test Event|Some.unity",
                    "Wait|Answer|Test Event|Some.unity",
                    "Broadcast|Answer|Test Event|Some.unity"
                },
                Describe(usages).Split(';'),
                "a node without a Message is not listed"
            );

            Assert.AreSame(serialized.targetObject, usages[0].Object);
            Assert.AreEqual(MessageUsage.TEXT_UNSAVED, new MessageUsage(answer, MessageUsageKind.Wait, "x", null, null).Location);
        }

        [Test]
        public void Scanner_ReadsASceneFile_WithoutOpeningIt()
        {
            const string GUID = "0123456789abcdef0123456789abcdef";
            const long LONG_ID = -1234567890123456789;

            Message answer = this.NewMessage("Answer");

            // As Unity writes it: a line that grows past 80 columns goes on in the next
            string[] lines =
            {
                "%YAML 1.1",
                "%TAG !u! tag:unity3d.com,2011:",
                "--- !u!1 &100",
                "GameObject:",
                "  m_ObjectHideFlags: 0",
                "  m_Name: 'Door: North'",
                "  m_IsActive: 1",
                "--- !u!114 &200",
                "MonoBehaviour:",
                "  m_GameObject: {fileID: 100}",
                "  m_Name: ",
                "  m_Triggers:",
                "    m_Triggers:",
                "    - rid: 1",
                "  references:",
                "    version: 2",
                "    RefIds:",
                "    - rid: 1",
                "      type: {class: TriggerMessageReceive, ns: MessagesVS.Runtime, asm: MessagesVS.Runtime}",
                "      data:",
                $"        m_Message: {{fileID: 11400000, guid: {GUID}, type: 2}}",
                "        m_From:",
                "          m_Value:",
                "            rid: 2",
                "    - rid: 2",
                "      type: {class: TypeGameObjectMessageAnyone, ns: MessagesVS.Runtime,",
                "        asm: MessagesVS.Runtime}",
                "      data: ",
                "    - rid: 3",
                "      type: {class: InstructionMessageBroadcast, ns: MessagesVS.Runtime,",
                "        asm: MessagesVS.Runtime}",
                "      data:",
                "        m_Breakpoint: 0",
                $"        m_Message: {{fileID: {LONG_ID}, guid: {GUID},",
                "          type: 2}",
                "    - rid: 4",
                "      type: {class: InstructionMessageWait, ns: MessagesVS.Runtime, asm: MessagesVS.Runtime}",
                "      data:",
                "        m_Message: {fileID: 0}",
                "    - rid: 5",
                "      type: {class: InstructionCoreDebugLogText, ns: VisualScript.Runtime, asm: VisualScript.Runtime}",
                "      data:",
                $"        m_Message: {{fileID: 11400000, guid: {GUID}, type: 2}}",
                "--- !u!114 &300 stripped",
                "MonoBehaviour:",
                "  m_GameObject: {fileID: 999}",
                "  references:",
                "    version: 2",
                "    RefIds:",
                "    - rid: 7",
                "      type: {class: InstructionMessageWait, ns: MessagesVS.Runtime, asm: MessagesVS.Runtime}",
                "      data:",
                $"        m_Message: {{fileID: 11400000, guid: {GUID}, type: 2}}",
                $"        m_Message: {{fileID: {LONG_ID}, guid: {GUID}, type: 2}}",
            };

            Message Resolve(string guid, long localId)
            {
                if (guid != GUID) return null;
                return localId == LONG_ID ? answer : this.m_Message;
            }

            List<MessageUsage> usages = new List<MessageUsage>();
            Assert.IsTrue(MessageUsageScanner.ScanSceneText("Assets/Scenes/Level.unity", lines, Resolve, usages));

            Assert.AreEqual(
                "Receive|Damaged|Door: North|Level.unity;" +
                "Broadcast|Answer|Door: North|Level.unity;" +
                "Wait|Damaged|Level|Level.unity",
                Describe(usages),
                "nodes of other kinds and nodes without a Message are left out; an object that is not in the file gets the file's name"
            );

            usages.Clear();
            Assert.IsFalse(
                MessageUsageScanner.ScanSceneText("Assets/Binary.unity", new[] { "\0\0\0binary" }, Resolve, usages),
                "a scene that is not saved as text cannot be read"
            );

            Assert.IsFalse(MessageUsageScanner.ScanSceneText("Assets/Empty.unity", new string[0], Resolve, usages));
            Assert.AreEqual(0, usages.Count);
        }

        [Test]
        public void Index_ListsPrefabsAndClosedScenes_AndPointsOutWhatIsMissing()
        {
            Assume.That(EditorSettings.serializationMode, Is.EqualTo(SerializationMode.ForceText));

            Message used = this.NewSavedMessage("Used Test Message");
            Message unheard = this.NewSavedMessage("Unheard Test Message");
            Message silent = this.NewSavedMessage("Silent Test Message");
            Message unused = this.NewSavedMessage("Unused Test Message");

            string prefab = this.NewPrefab(
                "Test Sender", null,
                With(new InstructionMessageBroadcast(), "m_Message", used),
                With(new InstructionMessageBroadcast(), "m_Message", unheard)
            );

            // A copy of the open scene with a receiver in it stands for a scene that is not open
            SerializedObject receiver = this.NewEvent(
                With(new TriggerMessageReceive(), "m_Message", used),
                Wait(silent)
            );

            GameObject receiverObject = ((Component) receiver.targetObject).gameObject;
            receiverObject.name = "Test Receiver";

            string scene = $"{this.Folder()}/Closed Test Scene.unity";
            Assume.That(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), scene, true), "the scene could not be copied");

            UnityEngine.Object.DestroyImmediate(receiverObject);
            AssetDatabase.Refresh();

            MessageUsageIndex.Refresh();
            MessageUsageIndex.ReadFileNow(prefab);
            MessageUsageIndex.ReadFileNow(scene);

            CollectionAssert.IsSubsetOf(new[] { used, unheard, silent, unused }, MessageUsageIndex.Messages.ToArray());

            List<MessageUsage> senders = new List<MessageUsage>();
            List<MessageUsage> receivers = new List<MessageUsage>();
            MessageUsageIndex.GetUsages(used, senders, receivers);

            Assert.AreEqual("Broadcast|Used Test Message|Test Sender|Test Sender.prefab", Describe(senders));
            Assert.AreEqual("Receive|Used Test Message|Test Receiver|Closed Test Scene.unity", Describe(receivers));
            Assert.AreEqual(scene, receivers[0].AssetPath);

            // The prefab file has the same form as a scene file: Unity's own writing is read
            List<MessageUsage> asText = new List<MessageUsage>();

            Message Resolve(string guid, long localId)
            {
                foreach (Message message in new[] { used, unheard })
                {
                    if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(message, out string itsGuid, out long itsId) &&
                        itsGuid == guid && itsId == localId) return message;
                }

                return null;
            }

            Assert.IsTrue(MessageUsageScanner.ScanSceneText(prefab, File.ReadLines(prefab), Resolve, asText));
            Assert.AreEqual(
                "Broadcast|Used Test Message|Test Sender|Test Sender.prefab;" +
                "Broadcast|Unheard Test Message|Test Sender|Test Sender.prefab",
                Describe(asText)
            );

            // The hints
            List<MessageOverviewElement.Row> rows = new List<MessageOverviewElement.Row>();
            MessageOverviewElement.Collect("Test Message", false, rows);

            Assert.AreEqual(
                "Silent Test Message=NoSender;Unheard Test Message=NoReceiver;Unused Test Message=NotUsed;Used Test Message=None",
                string.Join(";", rows.Select(row => $"{row.Message.name}={row.Issue}")),
                "sorted by name"
            );

            MessageOverviewElement.Collect("Test Message", true, rows);
            Assert.AreEqual(3, rows.Count, "only those with a hint");

            MessageOverviewElement.Collect("Unheard Test", false, rows);
            Assert.AreEqual(1, rows.Count);
            Assert.AreEqual("Broadcast, but nothing receives it", MessageOverviewElement.Describe(rows[0].Issue));
            Assert.AreEqual("Test Sender  —  Test Sender.prefab", MessageOverviewElement.Describe(rows[0].Senders[0]));

            MessageOverviewElement.Collect("Silent Test", false, rows);
            Assert.AreEqual("Test Receiver  —  Closed Test Scene.unity  (Wait)", MessageOverviewElement.Describe(rows[0].Receivers[0]));

            // An open scene is read as it is in memory, saved or not
            SerializedObject open = this.NewEvent(With(new TriggerMessageReceive(), "m_Message", unheard), null);
            ((Component) open.targetObject).gameObject.name = "Open Receiver";

            MessageUsageIndex.RefreshLoaded();

            receivers.Clear();
            MessageUsageIndex.GetUsages(unheard, null, receivers);

            Assert.AreEqual(1, receivers.Count);
            Assert.AreEqual("Open Receiver", receivers[0].ObjectName);
            Assert.AreSame(open.targetObject, receivers[0].Object);
        }

        [Test]
        public void Window_HasAnOverviewAndAMonitor()
        {
            MessageMonitorWindow window = ScriptableObject.CreateInstance<MessageMonitorWindow>();
            this.m_Objects.Add(window);

            window.CreateGUI();

            Assert.NotNull(window.Overview);
            Assert.IsFalse(window.IsMonitorShown, "outside Play Mode it opens with the Overview");
            Assert.AreEqual(DisplayStyle.Flex, window.Overview.style.display.value);
            Assert.NotNull(window.Overview.Q<ListView>(MessageOverviewElement.NAME_LIST));

            window.ShowMonitor(true);

            Assert.IsTrue(window.IsMonitorShown);
            Assert.AreEqual(DisplayStyle.None, window.Overview.style.display.value);
            Assert.IsTrue(window.rootVisualElement.Q<Toggle>(MessageMonitorWindow.NAME_TAB_MONITOR).value);
            Assert.IsFalse(window.rootVisualElement.Q<Toggle>(MessageMonitorWindow.NAME_TAB_OVERVIEW).value);

            // The Monitor tab tells how much it has listed while the Overview is in front
            window.ShowMonitor(false);
            this.m_Message.Broadcast(null);

            Assert.AreEqual("Monitor (1)", window.rootVisualElement.Q<Toggle>(MessageMonitorWindow.NAME_TAB_MONITOR).text);
        }

        // MONITOR: -------------------------------------------------------------------------------

        [Test]
        public void MonitorWindow_ListsBroadcasts_NewestFirst()
        {
            // A Monitor of the test's own, never shown: one the user has open is left alone
            // (see MessageTestRunFixture). It lists broadcasts from the moment it exists.
            MessageMonitorWindow window = ScriptableObject.CreateInstance<MessageMonitorWindow>();
            this.m_Objects.Add(window);

            GameObject enemy = new GameObject("Enemy");
            this.m_Objects.Add(enemy);

            this.m_Message.Broadcast(enemy, ("amount", 5));
            this.m_Message.Broadcast(enemy, ("amount", 6), ("label", "fire"));

            Assert.AreEqual(2, window.Records.Count);
            Assert.AreEqual("amount = 6, label = fire", MessageMonitorWindow.DescribeValues(window.Records[0]));
            Assert.AreEqual("0 started", MessageMonitorWindow.DescribeReceivers(window.Records[0]));
            Assert.AreSame(enemy, window.Records[0].Sender);

            window.ClearRecords();
            Assert.AreEqual(0, window.Shown.Count);
        }

        [Test]
        public void Monitor_TellsWhatEachReceiverDid()
        {
            GameObject receiver = new GameObject("Receiver");
            this.m_Objects.Add(receiver);

            using Args data = Args.Get();
            MessageRecord record = new MessageRecord(this.m_Message, null, data);

            record.Add(receiver, MessageResult.Started);
            record.Add(receiver, MessageResult.Restarted);
            record.Add(receiver, MessageResult.Resumed);
            record.Add(receiver, MessageResult.Resumed);
            record.Add(null, MessageResult.IgnoredRunning);

            Assert.AreEqual("1 started, 1 restarted, 2 went on, 1 ignored", MessageMonitorWindow.DescribeReceivers(record));
            Assert.AreSame(receiver, record.Receivers[2].GameObject);
            Assert.IsNull(record.Receivers[4].GameObject);

            Assert.AreEqual("Restarted", MessageMonitorWindow.Describe(MessageResult.Restarted));
            Assert.AreEqual("Went on after waiting", MessageMonitorWindow.Describe(MessageResult.Resumed));

            record.IsBlocked = true;
            Assert.AreEqual("not delivered", MessageMonitorWindow.DescribeReceivers(record));
        }
    }
}
