using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using MessagesVS.Runtime;
using VisualScript.Editor;
using VisualScript.Runtime;

namespace MessagesVS.Editor
{
    /// <summary>
    /// The Messages window. Its Overview lists the Messages of the project with the nodes that
    /// broadcast each and the nodes that listen for it. Its Monitor lists every Message that
    /// is broadcast in Play Mode while the window is open.
    /// </summary>
    public class MessageMonitorWindow : EditorWindow
    {
        public const int LIMIT = 500;

        private const string MENU_ITEM = "Window/Visual Script/Messages";
        private const string TITLE = "Messages";

        public const string NAME_TAB_OVERVIEW = "Messages-Tab-Overview";
        public const string NAME_TAB_MONITOR = "Messages-Tab-Monitor";

        private const int TAB_UNSET = -1;
        private const int TAB_OVERVIEW = 0;
        private const int TAB_MONITOR = 1;

        private const string TEXT_MONITOR = "Monitor";

        private const string TEXT_EMPTY_PLAY = "No Message has been broadcast yet";
        private const string TEXT_EMPTY_EDIT = "Enter Play Mode to see the Messages that are broadcast";

        private const string TEXT_BLOCKED =
            "Not delivered: too many broadcasts were under way inside each other. " +
            "The receivers are probably answering each other in a circle";

        private const float WIDTH_FRAME = 60f;
        private const float WIDTH_MESSAGE = 150f;
        private const float WIDTH_SENDER = 150f;
        private const float WIDTH_RECEIVERS = 200f;

        // MEMBERS: -------------------------------------------------------------------------------

        [SerializeField] private int m_Tab = TAB_UNSET;

        [NonSerialized] private readonly List<MessageRecord> m_Records = new List<MessageRecord>();
        [NonSerialized] private readonly List<MessageRecord> m_Shown = new List<MessageRecord>();

        [NonSerialized] private ListView m_List;
        [NonSerialized] private Label m_Empty;
        [NonSerialized] private VisualElement m_Details;
        [NonSerialized] private string m_Filter = string.Empty;

        [NonSerialized] private MessageOverviewElement m_Overview;
        [NonSerialized] private VisualElement m_Monitor;
        [NonSerialized] private ToolbarToggle m_TabOverview;
        [NonSerialized] private ToolbarToggle m_TabMonitor;
        [NonSerialized] private VisualElement m_ToolsOverview;
        [NonSerialized] private VisualElement m_ToolsMonitor;

        // PROPERTIES: ----------------------------------------------------------------------------

        public IReadOnlyList<MessageRecord> Records => this.m_Records;

        public IReadOnlyList<MessageRecord> Shown => this.m_Shown;

        /// <summary>The Overview tab, once the window has built its content</summary>
        public MessageOverviewElement Overview => this.m_Overview;

        public bool IsMonitorShown => this.m_Tab == TAB_MONITOR;

        // INITIALIZERS: --------------------------------------------------------------------------

        [MenuItem(MENU_ITEM)]
        public static MessageMonitorWindow Open()
        {
            MessageMonitorWindow window = GetWindow<MessageMonitorWindow>();
            window.titleContent = new GUIContent(TITLE);
            window.minSize = new Vector2(480f, 200f);

            return window;
        }

        private void OnEnable()
        {
            MessageHub.EventBroadcast -= this.OnBroadcast;
            MessageHub.EventBroadcast += this.OnBroadcast;

            EditorApplication.playModeStateChanged -= this.OnPlayModeChange;
            EditorApplication.playModeStateChanged += this.OnPlayModeChange;
        }

        private void OnDisable()
        {
            MessageHub.EventBroadcast -= this.OnBroadcast;
            EditorApplication.playModeStateChanged -= this.OnPlayModeChange;
        }

        public void CreateGUI()
        {
            VisualElement root = this.rootVisualElement;
            root.Clear();

            // A window opened while the game runs is there to watch it
            if (this.m_Tab == TAB_UNSET) this.m_Tab = EditorApplication.isPlaying ? TAB_MONITOR : TAB_OVERVIEW;

            Toolbar toolbar = new Toolbar();

            this.m_TabOverview = new ToolbarToggle
            {
                name = NAME_TAB_OVERVIEW,
                text = "Overview",
                tooltip = "Where each Message is broadcast and received in scenes, prefabs and assets"
            };

            this.m_TabMonitor = new ToolbarToggle
            {
                name = NAME_TAB_MONITOR,
                text = TEXT_MONITOR,
                tooltip = "The Messages that are broadcast in Play Mode"
            };

            this.m_TabOverview.RegisterValueChangedCallback(_ => this.ShowTab(TAB_OVERVIEW));
            this.m_TabMonitor.RegisterValueChangedCallback(_ => this.ShowTab(TAB_MONITOR));

            toolbar.Add(this.m_TabOverview);
            toolbar.Add(this.m_TabMonitor);
            toolbar.Add(new ToolbarSpacer { style = { flexGrow = 1 } });

            this.m_ToolsOverview = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            this.m_ToolsMonitor = new VisualElement { style = { flexDirection = FlexDirection.Row } };

            ToolbarToggle issues = new ToolbarToggle
            {
                text = "Hints only",
                tooltip = "Show only the Messages that are not used, not received or not broadcast"
            };

            issues.RegisterValueChangedCallback(change => this.m_Overview.IssuesOnly = change.newValue);

            this.m_ToolsOverview.Add(issues);
            this.m_ToolsOverview.Add(new ToolbarButton(() => this.m_Overview.Refresh())
            {
                text = "Refresh",
                tooltip = "Read the Messages, the open scenes and the changed files again"
            });

            this.m_ToolsMonitor.Add(new ToolbarButton(this.ClearRecords) { text = "Clear" });

            toolbar.Add(this.m_ToolsOverview);
            toolbar.Add(this.m_ToolsMonitor);

            ToolbarSearchField search = new ToolbarSearchField { tooltip = "Show only Messages whose name contains this text" };
            search.RegisterValueChangedCallback(change =>
            {
                this.m_Filter = change.newValue ?? string.Empty;

                this.m_Overview.Filter = this.m_Filter;
                this.RefreshShown();
            });

            toolbar.Add(search);
            root.Add(toolbar);

            this.m_Overview = new MessageOverviewElement();
            root.Add(this.m_Overview);

            this.m_Monitor = new VisualElement { style = { flexGrow = 1 } };
            root.Add(this.m_Monitor);

            this.m_Monitor.Add(MakeHeader());

            this.m_List = new ListView
            {
                itemsSource = this.m_Shown,
                fixedItemHeight = 20f,
                selectionType = SelectionType.Single,
                showAlternatingRowBackgrounds = AlternatingRowBackground.ContentOnly,
                makeItem = MakeRow,
                bindItem = this.BindRow,
                style = { flexGrow = 1 }
            };

            this.m_List.selectionChanged += _ => this.RefreshDetails();
            this.m_List.itemsChosen += items =>
            {
                foreach (object item in items)
                {
                    if (item is MessageRecord record && record.Sender != null)
                    {
                        Selection.activeGameObject = record.Sender;
                    }
                }
            };

            this.m_Monitor.Add(this.m_List);

            this.m_Empty = new Label
            {
                style =
                {
                    position = Position.Absolute,
                    left = 0, right = 0, top = 50,
                    unityTextAlign = TextAnchor.MiddleCenter,
                    opacity = 0.6f
                },
                pickingMode = PickingMode.Ignore
            };

            this.m_Monitor.Add(this.m_Empty);

            this.m_Details = new VisualElement
            {
                style =
                {
                    flexShrink = 0,
                    paddingLeft = 6, paddingRight = 6, paddingTop = 4, paddingBottom = 6,
                    borderTopWidth = 1,
                    borderTopColor = new Color(0f, 0f, 0f, 0.3f)
                }
            };

            this.m_Monitor.Add(this.m_Details);

            this.ShowTab(this.m_Tab);
            this.RefreshShown();
        }

        /// <summary>
        /// Shows the Overview, or the Monitor.
        /// </summary>
        public void ShowMonitor(bool isMonitor)
        {
            this.ShowTab(isMonitor ? TAB_MONITOR : TAB_OVERVIEW);
        }

        private void ShowTab(int tab)
        {
            this.m_Tab = tab == TAB_MONITOR ? TAB_MONITOR : TAB_OVERVIEW;
            if (this.m_Overview == null) return;

            bool isMonitor = this.m_Tab == TAB_MONITOR;

            this.m_TabOverview.SetValueWithoutNotify(!isMonitor);
            this.m_TabMonitor.SetValueWithoutNotify(isMonitor);

            this.m_ToolsOverview.style.display = isMonitor ? DisplayStyle.None : DisplayStyle.Flex;
            this.m_ToolsMonitor.style.display = isMonitor ? DisplayStyle.Flex : DisplayStyle.None;

            this.m_Monitor.style.display = isMonitor ? DisplayStyle.Flex : DisplayStyle.None;
            this.m_Overview.SetActive(!isMonitor);
        }

        // CALLBACKS: -----------------------------------------------------------------------------

        private void OnBroadcast(MessageRecord record)
        {
            this.m_Records.Insert(0, record);
            if (this.m_Records.Count > LIMIT) this.m_Records.RemoveAt(this.m_Records.Count - 1);

            this.RefreshShown();
        }

        private void OnPlayModeChange(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode) this.ClearRecords();
            else this.RefreshShown();
        }

        // PUBLIC METHODS: ------------------------------------------------------------------------

        public void ClearRecords()
        {
            this.m_Records.Clear();
            this.RefreshShown();
        }

        // PRIVATE METHODS: -----------------------------------------------------------------------

        private void RefreshShown()
        {
            this.m_Shown.Clear();

            foreach (MessageRecord record in this.m_Records)
            {
                if (this.m_Filter.Length != 0)
                {
                    string messageName = record.Message != null ? record.Message.name : string.Empty;
                    if (messageName.IndexOf(this.m_Filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                }

                this.m_Shown.Add(record);
            }

            if (this.m_List == null) return;

            this.m_List.RefreshItems();
            this.m_List.ClearSelection();

            this.m_Empty.text = EditorApplication.isPlaying ? TEXT_EMPTY_PLAY : TEXT_EMPTY_EDIT;
            this.m_Empty.style.display = this.m_Records.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;

            // Tells that something happens while the Overview is in front
            this.m_TabMonitor.text = this.m_Records.Count != 0
                ? $"{TEXT_MONITOR} ({this.m_Records.Count})"
                : TEXT_MONITOR;

            this.RefreshDetails();
        }

        private void RefreshDetails()
        {
            this.m_Details.Clear();

            if (this.m_List.selectedItem is not MessageRecord record)
            {
                this.m_Details.style.display = DisplayStyle.None;
                return;
            }

            this.m_Details.style.display = DisplayStyle.Flex;

            string title = "Receivers";

            if (record.IsBlocked) title = TEXT_BLOCKED;
            else if (record.Receivers.Count == 0 && record.ScriptListeners == 0) title = "Nobody was listening";

            this.m_Details.Add(new Label(title) { style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 2 } });

            foreach (MessageRecord.Receiver receiver in record.Receivers)
            {
                UnityEngine.Object owner = receiver.Owner;
                GameObject ownerObject = receiver.GameObject;
                string ownerName = "(no game object)";

                if (ownerObject != null) ownerName = ownerObject.name;
                else if (!ReferenceEquals(owner, null)) ownerName = "(destroyed)";

                Button button = new Button(() =>
                {
                    if (owner != null) EditorGUIUtility.PingObject(owner);
                })
                {
                    text = $"{Describe(receiver.Result)}  —  {ownerName}",
                    style = { unityTextAlign = TextAnchor.MiddleLeft }
                };

                this.m_Details.Add(button);
            }

            if (record.ScriptListeners != 0)
            {
                string scripts = record.ScriptListeners == 1 ? "1 script listener" : $"{record.ScriptListeners} script listeners";
                this.m_Details.Add(new Label(scripts));
            }
        }

        private static VisualElement MakeHeader()
        {
            VisualElement header = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    flexShrink = 0,
                    paddingTop = 2, paddingBottom = 2,
                    borderBottomWidth = 1,
                    borderBottomColor = new Color(0f, 0f, 0f, 0.3f)
                }
            };

            header.Add(MessageEditorUtils.MakeCell("Frame", WIDTH_FRAME, true));
            header.Add(MessageEditorUtils.MakeCell("Message", WIDTH_MESSAGE, true));
            header.Add(MessageEditorUtils.MakeCell("Sender", WIDTH_SENDER, true));
            header.Add(MessageEditorUtils.MakeCell("Values", 0f, true));
            header.Add(MessageEditorUtils.MakeCell("Receivers", WIDTH_RECEIVERS, true));

            return header;
        }

        private static VisualElement MakeRow()
        {
            VisualElement row = new VisualElement
            {
                style = { flexDirection = FlexDirection.Row, alignItems = Align.Center }
            };

            row.Add(MessageEditorUtils.MakeCell(string.Empty, WIDTH_FRAME, false));
            row.Add(MessageEditorUtils.MakeCell(string.Empty, WIDTH_MESSAGE, false));
            row.Add(MessageEditorUtils.MakeCell(string.Empty, WIDTH_SENDER, false));
            row.Add(MessageEditorUtils.MakeCell(string.Empty, 0f, false));
            row.Add(MessageEditorUtils.MakeCell(string.Empty, WIDTH_RECEIVERS, false));

            return row;
        }

        private void BindRow(VisualElement row, int index)
        {
            if (index < 0 || index >= this.m_Shown.Count) return;
            MessageRecord record = this.m_Shown[index];

            ((Label) row[0]).text = record.Frame.ToString();
            ((Label) row[1]).text = record.Message != null ? record.Message.name : "(deleted)";
            ((Label) row[2]).text = record.Sender != null ? record.Sender.name : "(none)";
            ((Label) row[3]).text = DescribeValues(record);
            row[3].tooltip = ((Label) row[3]).text;
            ((Label) row[4]).text = DescribeReceivers(record);
            row[4].tooltip = ((Label) row[4]).text;
        }

        // TEXT: ----------------------------------------------------------------------------------

        public static string DescribeValues(MessageRecord record)
        {
            StringBuilder builder = new StringBuilder();

            foreach (MessageRecord.Value value in record.Values)
            {
                if (builder.Length != 0) builder.Append(", ");

                string valueName = string.IsNullOrEmpty(value.Name) ? MessageEditorUtils.TEXT_UNNAMED : value.Name;
                builder.Append(valueName).Append(" = ").Append(value.Text);
            }

            return builder.ToString();
        }

        public static string DescribeReceivers(MessageRecord record)
        {
            if (record.IsBlocked) return "not delivered";

            int started = record.Count(MessageResult.Started);
            int queued = record.Count(MessageResult.Queued);
            int restarted = record.Count(MessageResult.Restarted);
            int resumed = record.Count(MessageResult.Resumed);
            int ignored = record.Count(MessageResult.IgnoredRunning);
            int filtered = record.Count(MessageResult.FilteredByFrom);

            StringBuilder builder = new StringBuilder();
            builder.Append(started).Append(" started");

            if (queued != 0) builder.Append(", ").Append(queued).Append(" queued");
            if (restarted != 0) builder.Append(", ").Append(restarted).Append(" restarted");
            if (resumed != 0) builder.Append(", ").Append(resumed).Append(" went on");
            if (ignored != 0) builder.Append(", ").Append(ignored).Append(" ignored");
            if (filtered != 0) builder.Append(", ").Append(filtered).Append(" filtered");

            return builder.ToString();
        }

        public static string Describe(MessageResult result)
        {
            return result switch
            {
                MessageResult.Started => "Started",
                MessageResult.Queued => "Queued",
                MessageResult.Restarted => "Restarted",
                MessageResult.Resumed => "Went on after waiting",
                MessageResult.IgnoredRunning => "Ignored, was running",
                MessageResult.FilteredByFrom => "Filtered out by From",
                _ => result.ToString()
            };
        }
    }
}
