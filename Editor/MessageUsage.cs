using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using MessagesVS.Runtime;
using MessageAsset = MessagesVS.Runtime.Message;
using VisualScript.Editor;
using VisualScript.Runtime;

namespace MessagesVS.Editor
{
    public enum MessageUsageKind
    {
        /// <summary>A Broadcast Message instruction</summary>
        Broadcast,

        /// <summary>An On Receive Message trigger</summary>
        Receive,

        /// <summary>A Wait for Message instruction</summary>
        Wait
    }

    /// <summary>
    /// One node that sends a Message or listens for it, and where it is saved.
    /// </summary>
    public readonly struct MessageUsage
    {
        public const string TEXT_UNSAVED = "Unsaved scene";

        public MessageAsset Message { get; }

        public MessageUsageKind Kind { get; }

        /// <summary>The game object or asset the node is on</summary>
        public string ObjectName { get; }

        /// <summary>The file the node is saved in. Empty for a scene that was never saved</summary>
        public string AssetPath { get; }

        /// <summary>The object the node is on if it is loaded, or null</summary>
        public UnityEngine.Object Object { get; }

        public bool IsSender => this.Kind == MessageUsageKind.Broadcast;

        /// <summary>The name of the scene, prefab or asset the node is saved in</summary>
        public string Location => string.IsNullOrEmpty(this.AssetPath)
            ? TEXT_UNSAVED
            : Path.GetFileName(this.AssetPath);

        public MessageUsage(
            MessageAsset message,
            MessageUsageKind kind,
            string objectName,
            string assetPath,
            UnityEngine.Object holder)
        {
            this.Message = message;
            this.Kind = kind;
            this.ObjectName = objectName ?? string.Empty;
            this.AssetPath = assetPath ?? string.Empty;
            this.Object = holder;
        }
    }

    /// <summary>
    /// Finds the Message nodes of loaded objects, of prefabs and assets, and of scene files
    /// that are not open.
    /// </summary>
    public static class MessageUsageScanner
    {
        private const string NAMESPACE = "MessagesVS.Runtime";

        private const string SCENE_HEADER = "%YAML";
        private const string DOCUMENT = "--- !u!";
        private const string GAME_OBJECT_NAME = "  m_Name: ";
        private const string GAME_OBJECT_OF = "  m_GameObject: {fileID: ";
        private const string REFERENCES = "  references:";
        private const string ENTRY = "    - rid: ";

        private const int CLASS_GAME_OBJECT = 1;

        private static readonly Regex RX_DOCUMENT = new Regex(
            @"^--- !u!(\d+) &(-?\d+)",
            RegexOptions.CultureInvariant
        );

        // Unity 6000.6 writes each of these on one line. Should a version break a long line
        // after one of its commas, the class and the namespace of a node, and the file id and
        // the GUID of its Message, still come first, so nothing after them is asked for.
        private static readonly Regex RX_TYPE = new Regex(
            @"^      type: \{class: ([\w`]+), ns: ([\w.]*)",
            RegexOptions.CultureInvariant
        );

        private static readonly Regex RX_MESSAGE = new Regex(
            @"^        m_Message: \{fileID: (-?\d+), guid: ([0-9a-f]{32})",
            RegexOptions.CultureInvariant
        );

        private struct Found
        {
            public MessageUsageKind kind;
            public string guid;
            public long localId;
            public long gameObjectId;
        }

        // LOADED OBJECTS: ------------------------------------------------------------------------

        /// <summary>
        /// Adds the Message nodes of one object: an Event or any other object that holds
        /// Visual Script nodes.
        /// </summary>
        public static void ScanObject(
            UnityEngine.Object holder,
            string objectName,
            string assetPath,
            List<MessageUsage> usages)
        {
            if (holder == null) return;

            long[] ids = ManagedReferenceUtility.GetManagedReferenceIds(holder);

            foreach (long id in ids)
            {
                object node = ManagedReferenceUtility.GetManagedReference(holder, id);

                MessageAsset message;
                MessageUsageKind kind;

                switch (node)
                {
                    case InstructionMessageBroadcast broadcast:
                        message = broadcast.Message;
                        kind = MessageUsageKind.Broadcast;
                        break;

                    case TriggerMessageReceive receive:
                        message = receive.Message;
                        kind = MessageUsageKind.Receive;
                        break;

                    case InstructionMessageWait wait:
                        message = wait.Message;
                        kind = MessageUsageKind.Wait;
                        break;

                    default: continue;
                }

                if (message == null) continue;
                usages.Add(new MessageUsage(message, kind, objectName, assetPath, holder));
            }
        }

        /// <summary>
        /// Adds the Message nodes on a game object and the ones below it. What a prefab instance
        /// takes over from its prefab unchanged is left out: it is listed with the prefab.
        /// </summary>
        public static void ScanGameObject(GameObject root, string assetPath, List<MessageUsage> usages)
        {
            if (root == null) return;

            List<MonoBehaviour> behaviours = ListPool<MonoBehaviour>.Get();
            List<MessageUsage> own = ListPool<MessageUsage>.Get();
            List<MessageUsage> inherited = ListPool<MessageUsage>.Get();

            try
            {
                root.GetComponentsInChildren(true, behaviours);

                foreach (MonoBehaviour behaviour in behaviours)
                {
                    // A script that is missing
                    if (behaviour == null) continue;

                    if (!PrefabUtility.IsPartOfPrefabInstance(behaviour) ||
                        PrefabUtility.IsAddedComponentOverride(behaviour))
                    {
                        ScanObject(behaviour, behaviour.gameObject.name, assetPath, usages);
                        continue;
                    }

                    own.Clear();
                    ScanObject(behaviour, behaviour.gameObject.name, assetPath, own);
                    if (own.Count == 0) continue;

                    inherited.Clear();
                    ScanObject(PrefabUtility.GetCorrespondingObjectFromSource(behaviour), string.Empty, string.Empty, inherited);

                    if (!IsSame(own, inherited)) usages.AddRange(own);
                }
            }
            finally
            {
                ListPool<MonoBehaviour>.Release(behaviours);
                ListPool<MessageUsage>.Release(own);
                ListPool<MessageUsage>.Release(inherited);
            }
        }

        private static bool IsSame(List<MessageUsage> a, List<MessageUsage> b)
        {
            if (a.Count != b.Count) return false;

            for (int i = 0; i < a.Count; ++i)
            {
                if (a[i].Kind != b[i].Kind || a[i].Message != b[i].Message) return false;
            }

            return true;
        }

        /// <summary>
        /// Adds the Message nodes of every scene that is loaded, as they are in memory.
        /// </summary>
        public static void ScanLoadedScenes(List<MessageUsage> usages)
        {
            for (int i = 0; i < SceneManager.sceneCount; ++i)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded) continue;

                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    ScanGameObject(root, scene.path, usages);
                }
            }
        }

        // FILES: ---------------------------------------------------------------------------------

        /// <summary>
        /// Adds the Message nodes saved in a prefab or in an asset such as a Function.
        /// </summary>
        public static void ScanAssetFile(string path, List<MessageUsage> usages)
        {
            if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                ScanGameObject(AssetDatabase.LoadAssetAtPath<GameObject>(path), path, usages);
                return;
            }

            foreach (UnityEngine.Object item in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (item is ScriptableObject) ScanObject(item, item.name, path, usages);
            }
        }

        /// <summary>
        /// Adds the Message nodes saved in a scene file without opening the scene. Returns false
        /// if the file is not saved as text, which is how it has to be read.
        /// </summary>
        /// <param name="path">The path of the scene, as its usages name it</param>
        /// <param name="lines">The lines of the file</param>
        /// <param name="resolve">Gives the Message that a GUID and a file id stand for</param>
        /// <param name="usages">Where the usages are added</param>
        public static bool ScanSceneText(
            string path,
            IEnumerable<string> lines,
            Func<string, long, MessageAsset> resolve,
            List<MessageUsage> usages)
        {
            Dictionary<long, string> names = new Dictionary<long, string>();
            List<Found> found = new List<Found>();

            bool isFirst = true;
            int documentClass = 0;
            long documentId = 0;
            long gameObjectId = 0;

            bool inReferences = false;
            bool inEntry = false;
            bool isRead = false;
            MessageUsageKind kind = default;

            foreach (string line in lines)
            {
                if (isFirst)
                {
                    isFirst = false;
                    if (!line.StartsWith(SCENE_HEADER, StringComparison.Ordinal)) return false;
                }

                if (line.StartsWith(DOCUMENT, StringComparison.Ordinal))
                {
                    Match document = RX_DOCUMENT.Match(line);

                    documentClass = document.Success ? int.Parse(document.Groups[1].Value) : 0;
                    documentId = document.Success ? long.Parse(document.Groups[2].Value) : 0;
                    gameObjectId = 0;

                    inReferences = false;
                    inEntry = false;
                    continue;
                }

                if (documentClass == CLASS_GAME_OBJECT)
                {
                    if (line.StartsWith(GAME_OBJECT_NAME, StringComparison.Ordinal))
                    {
                        names[documentId] = Unquote(line[GAME_OBJECT_NAME.Length..]);
                    }

                    continue;
                }

                if (!inReferences)
                {
                    if (line.StartsWith(GAME_OBJECT_OF, StringComparison.Ordinal))
                    {
                        string id = line[GAME_OBJECT_OF.Length..].TrimEnd('}', ' ');
                        long.TryParse(id, out gameObjectId);
                    }
                    else if (line.StartsWith(REFERENCES, StringComparison.Ordinal))
                    {
                        inReferences = true;
                    }

                    continue;
                }

                if (line.StartsWith(ENTRY, StringComparison.Ordinal))
                {
                    inEntry = false;
                    isRead = false;
                    continue;
                }

                if (!inEntry)
                {
                    Match type = RX_TYPE.Match(line);
                    if (!type.Success || type.Groups[2].Value != NAMESPACE) continue;

                    switch (type.Groups[1].Value)
                    {
                        case nameof(InstructionMessageBroadcast): kind = MessageUsageKind.Broadcast; break;
                        case nameof(TriggerMessageReceive): kind = MessageUsageKind.Receive; break;
                        case nameof(InstructionMessageWait): kind = MessageUsageKind.Wait; break;
                        default: continue;
                    }

                    inEntry = true;
                    continue;
                }

                if (isRead) continue;

                Match message = RX_MESSAGE.Match(line);
                if (!message.Success) continue;

                isRead = true;

                found.Add(new Found
                {
                    kind = kind,
                    localId = long.Parse(message.Groups[1].Value),
                    guid = message.Groups[2].Value,
                    gameObjectId = gameObjectId
                });
            }

            if (isFirst) return false;

            foreach (Found item in found)
            {
                MessageAsset asset = resolve?.Invoke(item.guid, item.localId);
                if (asset == null) continue;

                string objectName = names.TryGetValue(item.gameObjectId, out string name)
                    ? name
                    : Path.GetFileNameWithoutExtension(path);

                usages.Add(new MessageUsage(asset, item.kind, objectName, path, null));
            }

            return true;
        }

        private static string Unquote(string text)
        {
            text = text.Trim();
            if (text.Length < 2) return text;

            char first = text[0];
            if ((first != '\'' && first != '"') || text[^1] != first) return text;

            text = text[1..^1];
            return first == '\'' ? text.Replace("''", "'") : text.Replace("\\\"", "\"");
        }
    }
}
