using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using MessageAsset = MessagesVS.Runtime.Message;
using VisualScript.Editor;
using VisualScript.Runtime;

namespace MessagesVS.Editor
{
    /// <summary>
    /// What the overview points out about a Message. A hint, not an error: scripts that
    /// broadcast or subscribe are not seen.
    /// </summary>
    public enum MessageIssue
    {
        None,

        /// <summary>No node broadcasts it and none listens for it</summary>
        NotUsed,

        /// <summary>It is broadcast, but no node listens for it</summary>
        NoReceiver,

        /// <summary>Nodes listen for it, but none broadcasts it</summary>
        NoSender
    }

    /// <summary>
    /// Lists the Messages of the project with the nodes that broadcast each and the nodes that
    /// listen for it, without entering Play Mode.
    /// </summary>
    public class MessageOverviewElement : VisualElement
    {
        public const string NAME_LIST = "Messages-Overview-List";
        public const string NAME_STATUS = "Messages-Overview-Status";
        public const string NAME_DETAILS = "Messages-Overview-Details";

        private const string TEXT_EMPTY =
            "This project has no Message yet.\nCreate one with Assets > Create > Visual Script > Message";

        private const string TEXT_NO_MATCH = "No Message matches";

        private const string TIP_ISSUE =
            "Counts the Broadcast Message, On Receive Message and Wait for Message nodes in scenes, " +
            "prefabs and assets. Scripts that broadcast or subscribe are not seen";

        private const float WIDTH_COUNT = 90f;
        private const long DELAY_MILLISECONDS = 300;

        public sealed class Row
        {
            public MessageAsset Message { get; }

            public List<MessageUsage> Senders { get; } = new List<MessageUsage>();
            public List<MessageUsage> Receivers { get; } = new List<MessageUsage>();

            public MessageIssue Issue
            {
                get
                {
                    if (this.Senders.Count != 0) return this.Receivers.Count != 0 ? MessageIssue.None : MessageIssue.NoReceiver;
                    return this.Receivers.Count != 0 ? MessageIssue.NoSender : MessageIssue.NotUsed;
                }
            }

            public Row(MessageAsset message)
            {
                this.Message = message;
            }
        }

        // MEMBERS: -------------------------------------------------------------------------------

        private readonly List<Row> m_Rows = new List<Row>();

        private readonly ListView m_List;
        private readonly Label m_Empty;
        private readonly Label m_Status;
        private readonly VisualElement m_Details;

        private string m_Filter = string.Empty;
        private bool m_IssuesOnly;

        private bool m_IsActive = true;
        private bool m_IsAttached;
        private bool m_NeedsProject = true;
        private bool m_NeedsLoaded;
        private IVisualElementScheduledItem m_Scheduled;

        // PROPERTIES: ----------------------------------------------------------------------------

        public IReadOnlyList<Row> Rows => this.m_Rows;

        /// <summary>Shows only the Messages whose name contains this text</summary>
        public string Filter
        {
            get => this.m_Filter;
            set
            {
                this.m_Filter = value ?? string.Empty;
                this.Rebuild();
            }
        }

        /// <summary>Shows only the Messages the overview points something out about</summary>
        public bool IssuesOnly
        {
            get => this.m_IssuesOnly;
            set
            {
                this.m_IssuesOnly = value;
                this.Rebuild();
            }
        }

        // INITIALIZERS: --------------------------------------------------------------------------

        public MessageOverviewElement()
        {
            this.style.flexGrow = 1;

            this.Add(MakeHeader());

            this.m_List = new ListView
            {
                name = NAME_LIST,
                itemsSource = this.m_Rows,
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
                    if (item is Row row && row.Message != null) EditorGUIUtility.PingObject(row.Message);
                }
            };

            this.Add(this.m_List);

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

            this.Add(this.m_Empty);

            this.m_Status = new Label
            {
                name = NAME_STATUS,
                style =
                {
                    flexShrink = 0,
                    paddingLeft = 6, paddingTop = 2, paddingBottom = 2,
                    opacity = 0.7f
                }
            };

            this.Add(this.m_Status);

            this.m_Details = new VisualElement
            {
                name = NAME_DETAILS,
                style =
                {
                    flexShrink = 0,
                    paddingLeft = 6, paddingRight = 6, paddingTop = 4, paddingBottom = 6,
                    borderTopWidth = 1,
                    borderTopColor = new Color(0f, 0f, 0f, 0.3f)
                }
            };

            this.Add(this.m_Details);

            this.RegisterCallback<AttachToPanelEvent>(_ => this.OnAttach());
            this.RegisterCallback<DetachFromPanelEvent>(_ => this.OnDetach());

            this.Rebuild();
        }

        // PUBLIC METHODS: ------------------------------------------------------------------------

        /// <summary>
        /// While it is not active, the overview is hidden and reads nothing. It catches up when
        /// it becomes active again.
        /// </summary>
        public void SetActive(bool isActive)
        {
            this.m_IsActive = isActive;
            this.style.display = isActive ? DisplayStyle.Flex : DisplayStyle.None;

            if (isActive) this.Schedule(0);
        }

        /// <summary>
        /// Reads the Messages, the open scenes and the files that changed again.
        /// </summary>
        public void Refresh()
        {
            this.m_NeedsProject = false;
            this.m_NeedsLoaded = false;

            MessageUsageIndex.Refresh();
        }

        /// <summary>
        /// Fills rows with the Messages the index knows and where each is used.
        /// </summary>
        public static void Collect(string filter, bool issuesOnly, List<Row> rows)
        {
            rows.Clear();

            foreach (MessageAsset message in MessageUsageIndex.Messages)
            {
                if (message == null) continue;

                if (!string.IsNullOrEmpty(filter) &&
                    message.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;

                Row row = new Row(message);
                MessageUsageIndex.GetUsages(message, row.Senders, row.Receivers);

                if (issuesOnly && row.Issue == MessageIssue.None) continue;

                row.Senders.Sort(Compare);
                row.Receivers.Sort(Compare);

                rows.Add(row);
            }
        }

        public static string Describe(MessageIssue issue)
        {
            return issue switch
            {
                MessageIssue.NotUsed => "Not used",
                MessageIssue.NoReceiver => "Broadcast, but nothing receives it",
                MessageIssue.NoSender => "Received, but nothing broadcasts it",
                _ => string.Empty
            };
        }

        public static string Describe(MessageUsage usage)
        {
            string where = $"{usage.ObjectName}  —  {usage.Location}";

            // Senders are all of one kind
            return usage.Kind switch
            {
                MessageUsageKind.Receive => $"{where}  (On Receive)",
                MessageUsageKind.Wait => $"{where}  (Wait)",
                _ => where
            };
        }

        // CALLBACKS: -----------------------------------------------------------------------------

        private void OnAttach()
        {
            if (this.m_IsAttached) return;
            this.m_IsAttached = true;

            MessageUsageIndex.EventChange += this.Rebuild;

            EditorApplication.projectChanged += this.OnProjectChange;
            EditorApplication.hierarchyChanged += this.OnLoadedChange;
            Undo.undoRedoPerformed += this.OnLoadedChange;
            ObjectChangeEvents.changesPublished += this.OnObjectsChange;

            EditorSceneManager.sceneOpened += this.OnSceneOpen;
            EditorSceneManager.sceneClosed += this.OnSceneClose;
            EditorSceneManager.sceneSaved += this.OnSceneSave;

            this.m_NeedsProject = true;
            this.Schedule(0);
        }

        private void OnDetach()
        {
            if (!this.m_IsAttached) return;
            this.m_IsAttached = false;

            MessageUsageIndex.EventChange -= this.Rebuild;

            EditorApplication.projectChanged -= this.OnProjectChange;
            EditorApplication.hierarchyChanged -= this.OnLoadedChange;
            Undo.undoRedoPerformed -= this.OnLoadedChange;
            ObjectChangeEvents.changesPublished -= this.OnObjectsChange;

            EditorSceneManager.sceneOpened -= this.OnSceneOpen;
            EditorSceneManager.sceneClosed -= this.OnSceneClose;
            EditorSceneManager.sceneSaved -= this.OnSceneSave;
        }

        private void OnProjectChange()
        {
            this.m_NeedsProject = true;
            this.Schedule(DELAY_MILLISECONDS);
        }

        private void OnLoadedChange()
        {
            // A running game changes its scenes all the time. Refresh reads them again.
            if (EditorApplication.isPlaying) return;

            this.m_NeedsLoaded = true;
            this.Schedule(DELAY_MILLISECONDS);
        }

        private void OnObjectsChange(ref ObjectChangeEventStream stream) => this.OnLoadedChange();

        private void OnSceneOpen(Scene scene, OpenSceneMode mode) => this.OnProjectChange();
        private void OnSceneClose(Scene scene) => this.OnProjectChange();
        private void OnSceneSave(Scene scene) => this.OnProjectChange();

        // PRIVATE METHODS: -----------------------------------------------------------------------

        private void Schedule(long delay)
        {
            if (!this.m_IsAttached || !this.m_IsActive) return;

            this.m_Scheduled?.Pause();
            this.m_Scheduled = this.schedule.Execute(this.CatchUp);
            this.m_Scheduled.ExecuteLater(delay);
        }

        private void CatchUp()
        {
            if (!this.m_IsAttached || !this.m_IsActive) return;

            if (this.m_NeedsProject)
            {
                this.Refresh();
            }
            else if (this.m_NeedsLoaded)
            {
                this.m_NeedsLoaded = false;
                MessageUsageIndex.RefreshLoaded();
            }
        }

        private void Rebuild()
        {
            MessageAsset selected = (this.m_List.selectedItem as Row)?.Message;

            Collect(this.m_Filter, this.m_IssuesOnly, this.m_Rows);
            this.m_List.RefreshItems();

            int index = selected != null ? this.m_Rows.FindIndex(row => row.Message == selected) : -1;

            if (index >= 0) this.m_List.SetSelectionWithoutNotify(new[] { index });
            else this.m_List.ClearSelection();

            bool hasMessages = MessageUsageIndex.Messages.Count != 0;

            this.m_Empty.text = hasMessages ? TEXT_NO_MATCH : TEXT_EMPTY;
            this.m_Empty.style.display = this.m_Rows.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;

            this.RefreshStatus();
            this.RefreshDetails();
        }

        private void RefreshStatus()
        {
            int remaining = MessageUsageIndex.Remaining;
            int unread = MessageUsageIndex.Unread;

            string text = string.Empty;

            if (remaining != 0)
            {
                text = "Reading the project's files...";
            }
            else if (unread != 0)
            {
                text = unread == 1
                    ? "1 scene that uses Messages is not saved as text and was not read. Open it to see its nodes"
                    : $"{unread} scenes that use Messages are not saved as text and were not read. Open them to see their nodes";
            }

            this.m_Status.text = text;
            this.m_Status.style.display = text.Length != 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void RefreshDetails()
        {
            this.m_Details.Clear();

            if (this.m_List.selectedItem is not Row row || row.Message == null)
            {
                this.m_Details.style.display = DisplayStyle.None;
                return;
            }

            this.m_Details.style.display = DisplayStyle.Flex;

            VisualElement columns = new VisualElement { style = { flexDirection = FlexDirection.Row } };

            columns.Add(MakeUsages("Broadcast by", "No Broadcast Message node", row.Senders));
            columns.Add(MakeUsages("Received by", "No On Receive Message or Wait for Message node", row.Receivers));

            this.m_Details.Add(columns);
        }

        private static VisualElement MakeUsages(string title, string none, List<MessageUsage> usages)
        {
            VisualElement column = new VisualElement
            {
                style = { flexGrow = 1, flexShrink = 1, flexBasis = 0, marginRight = 4 }
            };

            column.Add(new Label(title) { style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 2 } });

            if (usages.Count == 0)
            {
                column.Add(new Label(none) { style = { opacity = 0.6f } });
                return column;
            }

            ScrollView scroll = new ScrollView(ScrollViewMode.Vertical) { style = { maxHeight = 150 } };

            foreach (MessageUsage usage in usages)
            {
                MessageUsage current = usage;

                scroll.Add(new Button(() => Show(current))
                {
                    text = Describe(current),
                    tooltip = string.IsNullOrEmpty(current.AssetPath) ? MessageUsage.TEXT_UNSAVED : current.AssetPath,
                    style = { unityTextAlign = TextAnchor.MiddleLeft }
                });
            }

            column.Add(scroll);
            return column;
        }

        /// <summary>
        /// Selects the object of a usage if its scene is open, and points at its file otherwise.
        /// </summary>
        private static void Show(MessageUsage usage)
        {
            UnityEngine.Object holder = usage.Object;

            if (holder != null && !EditorUtility.IsPersistent(holder))
            {
                UnityEngine.Object target = holder is Component component ? component.gameObject : holder;

                Selection.activeObject = target;
                EditorGUIUtility.PingObject(target);
                return;
            }

            if (holder is ScriptableObject)
            {
                EditorGUIUtility.PingObject(holder);
                return;
            }

            if (string.IsNullOrEmpty(usage.AssetPath)) return;

            UnityEngine.Object file = AssetDatabase.LoadMainAssetAtPath(usage.AssetPath);
            if (file != null) EditorGUIUtility.PingObject(file);
        }

        private static int Compare(MessageUsage a, MessageUsage b)
        {
            int byFile = string.Compare(a.Location, b.Location, StringComparison.OrdinalIgnoreCase);
            return byFile != 0 ? byFile : string.Compare(a.ObjectName, b.ObjectName, StringComparison.OrdinalIgnoreCase);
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

            header.Add(MessageEditorUtils.MakeCell("Message", 0f, true));
            header.Add(MessageEditorUtils.MakeCell("Broadcast by", WIDTH_COUNT, true));
            header.Add(MessageEditorUtils.MakeCell("Received by", WIDTH_COUNT, true));

            Label hint = MessageEditorUtils.MakeCell("Hint", 0f, true);
            hint.tooltip = TIP_ISSUE;
            header.Add(hint);

            return header;
        }

        private static VisualElement MakeRow()
        {
            VisualElement row = new VisualElement
            {
                style = { flexDirection = FlexDirection.Row, alignItems = Align.Center }
            };

            row.Add(MessageEditorUtils.MakeCell(string.Empty, 0f, false));
            row.Add(MessageEditorUtils.MakeCell(string.Empty, WIDTH_COUNT, false));
            row.Add(MessageEditorUtils.MakeCell(string.Empty, WIDTH_COUNT, false));
            row.Add(MessageEditorUtils.MakeCell(string.Empty, 0f, false));

            return row;
        }

        private void BindRow(VisualElement element, int index)
        {
            if (index < 0 || index >= this.m_Rows.Count) return;
            Row row = this.m_Rows[index];

            ((Label) element[0]).text = row.Message != null ? row.Message.name : "(deleted)";
            ((Label) element[1]).text = row.Senders.Count.ToString();
            ((Label) element[2]).text = row.Receivers.Count.ToString();

            Label hint = (Label) element[3];
            hint.text = Describe(row.Issue);
            hint.tooltip = row.Issue != MessageIssue.None ? TIP_ISSUE : string.Empty;
            hint.style.opacity = 0.75f;
        }
    }
}
