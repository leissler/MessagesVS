using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using MessageAsset = MessagesVS.Runtime.Message;
using VisualScript.Editor;
using VisualScript.Runtime;

namespace MessagesVS.Editor
{
    /// <summary>
    /// Knows every Message of the project and where each is broadcast and listened for.
    /// </summary>
    /// <remarks>
    /// Open scenes are read from memory, so what is not saved yet is included. The other
    /// scenes, the prefabs and the assets are read a few milliseconds at a time, and only
    /// those Unity lists as depending on a Message. Nothing is read before Refresh is called
    /// for the first time, and nothing is kept on disk.
    /// </remarks>
    public static class MessageUsageIndex
    {
        private const string FILTER_MESSAGES = "t:Message";
        private const string FILTER_FILES = "t:Prefab t:Scene t:ScriptableObject";

        private const string EXTENSION_SCENE = ".unity";
        private const double BUDGET_MILLISECONDS = 6d;

        private static readonly string[] FOLDERS = { "Assets" };

        private class FileEntry
        {
            public Hash128 hash;
            public bool isUnread;
            public readonly List<MessageUsage> usages = new List<MessageUsage>();
        }

        // MEMBERS: -------------------------------------------------------------------------------

        private static readonly List<MessageAsset> AllMessages = new List<MessageAsset>();
        private static readonly HashSet<string> MessagePaths = new HashSet<string>();

        private static readonly Dictionary<(string guid, long localId), MessageAsset> ByIdentity =
            new Dictionary<(string guid, long localId), MessageAsset>();

        private static readonly List<MessageUsage> Loaded = new List<MessageUsage>();
        private static readonly Dictionary<string, FileEntry> Files = new Dictionary<string, FileEntry>();
        private static readonly Queue<string> Pending = new Queue<string>();

        private static bool IsStepping;

        // PROPERTIES: ----------------------------------------------------------------------------

        /// <summary>Raised when the Messages or their usages may have changed</summary>
        public static event Action EventChange;

        /// <summary>The Messages of the project, sorted by name</summary>
        public static IReadOnlyList<MessageAsset> Messages => AllMessages;

        /// <summary>How many files are still waiting to be read</summary>
        public static int Remaining => Pending.Count;

        /// <summary>
        /// How many scenes depend on a Message but could not be read, because they are not saved
        /// as text.
        /// </summary>
        public static int Unread
        {
            get
            {
                int count = 0;
                foreach (FileEntry entry in Files.Values)
                {
                    if (entry.isUnread) count += 1;
                }

                return count;
            }
        }

        // PUBLIC METHODS: ------------------------------------------------------------------------

        /// <summary>
        /// Reads the Messages and the open scenes at once, and begins to read the files that
        /// changed since they were last read. EventChange tells when more is known.
        /// </summary>
        public static void Refresh()
        {
            CollectMessages();
            ReadLoaded();

            HashSet<string> open = OpenScenePaths();
            HashSet<string> present = new HashSet<string>();

            Pending.Clear();

            foreach (string guid in AssetDatabase.FindAssets(FILTER_FILES, FOLDERS))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);

                if (string.IsNullOrEmpty(path) || !present.Add(path)) continue;
                if (MessagePaths.Contains(path)) continue;

                // An open scene is read from memory
                if (open.Contains(path))
                {
                    Files.Remove(path);
                    continue;
                }

                Pending.Enqueue(path);
            }

            List<string> gone = new List<string>();
            foreach (string path in Files.Keys)
            {
                if (!present.Contains(path) || open.Contains(path)) gone.Add(path);
            }

            foreach (string path in gone) Files.Remove(path);

            if (Pending.Count != 0 && !IsStepping)
            {
                IsStepping = true;
                EditorApplication.update += Step;
            }

            EventChange?.Invoke();
        }

        /// <summary>
        /// Reads the open scenes again. It is quick, and enough after a change in a scene.
        /// </summary>
        public static void RefreshLoaded()
        {
            ReadLoaded();
            EventChange?.Invoke();
        }

        /// <summary>
        /// Reads every file that is still waiting, without spreading the work over time.
        /// </summary>
        public static void Complete()
        {
            bool isChanged = false;
            while (Pending.Count != 0) isChanged |= ReadFile(Pending.Dequeue());

            if (isChanged) EventChange?.Invoke();
        }

        /// <summary>
        /// Adds the nodes that broadcast the Message to senders and those that listen for it
        /// to receivers.
        /// </summary>
        public static void GetUsages(MessageAsset message, List<MessageUsage> senders, List<MessageUsage> receivers)
        {
            if (message == null) return;

            foreach (MessageUsage usage in Loaded) Take(usage, message, senders, receivers);

            foreach (FileEntry entry in Files.Values)
            {
                foreach (MessageUsage usage in entry.usages) Take(usage, message, senders, receivers);
            }
        }

        /// <summary>
        /// Reads one prefab, asset or closed scene now, whatever was known about it.
        /// </summary>
        public static void ReadFileNow(string path)
        {
            Files.Remove(path);
            if (ReadFile(path)) EventChange?.Invoke();
        }

        /// <summary>
        /// Forgets everything and stops reading.
        /// </summary>
        public static void Clear()
        {
            AllMessages.Clear();
            MessagePaths.Clear();
            ByIdentity.Clear();
            Loaded.Clear();
            Files.Clear();
            Pending.Clear();

            if (IsStepping)
            {
                IsStepping = false;
                EditorApplication.update -= Step;
            }

            EventChange?.Invoke();
        }

        // PRIVATE METHODS: -----------------------------------------------------------------------

        private static void Take(
            MessageUsage usage,
            MessageAsset message,
            List<MessageUsage> senders,
            List<MessageUsage> receivers)
        {
            if (usage.Message != message) return;

            if (usage.IsSender) senders?.Add(usage);
            else receivers?.Add(usage);
        }

        private static void CollectMessages()
        {
            AllMessages.Clear();
            MessagePaths.Clear();
            ByIdentity.Clear();

            foreach (string guid in AssetDatabase.FindAssets(FILTER_MESSAGES))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path) || !MessagePaths.Add(path)) continue;

                bool hasMessage = false;

                foreach (UnityEngine.Object item in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (item is not MessageAsset message) continue;
                    if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(message, out string itemGuid, out long localId)) continue;

                    hasMessage = true;
                    AllMessages.Add(message);
                    ByIdentity[(itemGuid, localId)] = message;
                }

                if (!hasMessage) MessagePaths.Remove(path);
            }

            AllMessages.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
        }

        private static void ReadLoaded()
        {
            Loaded.Clear();
            MessageUsageScanner.ScanLoadedScenes(Loaded);
        }

        private static HashSet<string> OpenScenePaths()
        {
            HashSet<string> paths = new HashSet<string>();

            for (int i = 0; i < SceneManager.sceneCount; ++i)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.IsValid() && scene.isLoaded && !string.IsNullOrEmpty(scene.path)) paths.Add(scene.path);
            }

            return paths;
        }

        private static void Step()
        {
            Stopwatch watch = Stopwatch.StartNew();
            bool isChanged = false;

            while (Pending.Count != 0 && watch.Elapsed.TotalMilliseconds < BUDGET_MILLISECONDS)
            {
                isChanged |= ReadFile(Pending.Dequeue());
            }

            if (Pending.Count == 0)
            {
                IsStepping = false;
                EditorApplication.update -= Step;

                // Also tells that the reading is over
                isChanged = true;
            }

            if (isChanged) EventChange?.Invoke();
        }

        /// <summary>
        /// Returns true if what is known about the file changed.
        /// </summary>
        private static bool ReadFile(string path)
        {
            Hash128 hash = AssetDatabase.GetAssetDependencyHash(path);

            if (Files.TryGetValue(path, out FileEntry known) && known.hash == hash) return false;

            FileEntry entry = new FileEntry { hash = hash };

            if (DependsOnMessage(path))
            {
                try
                {
                    if (path.EndsWith(EXTENSION_SCENE, StringComparison.OrdinalIgnoreCase))
                    {
                        entry.isUnread = !MessageUsageScanner.ScanSceneText(
                            path,
                            File.ReadLines(path),
                            Resolve,
                            entry.usages
                        );
                    }
                    else
                    {
                        MessageUsageScanner.ScanAssetFile(path, entry.usages);
                    }
                }
                catch (IOException)
                {
                    // Being written right now: it is read when it changes again
                    entry.hash = default;
                }
            }

            bool isChanged = entry.usages.Count != 0 || entry.isUnread ||
                             (known != null && (known.usages.Count != 0 || known.isUnread));

            Files[path] = entry;
            return isChanged;
        }

        private static bool DependsOnMessage(string path)
        {
            foreach (string dependency in AssetDatabase.GetDependencies(path, false))
            {
                if (MessagePaths.Contains(dependency)) return true;
            }

            return false;
        }

        private static MessageAsset Resolve(string guid, long localId)
        {
            return ByIdentity.TryGetValue((guid, localId), out MessageAsset message) ? message : null;
        }
    }
}
