using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using MessagesVS.Editor;
using MessagesVS.Runtime;
using VisualScript.Runtime;

namespace MessagesVS.Tests
{
    /// <summary>
    /// Runs once around all Edit Mode tests of this package and leaves the editor as the tests
    /// found it: the window places in the editor's preferences, which belong to the user, not
    /// to the project, the Message Monitors the user has open, and what the Overview knows.
    /// </summary>
    [SetUpFixture]
    public sealed class MessageTestRunFixture
    {
        // Unity notes where the last window of each type stood: five entries under the name of
        // the type, x, y, w and h as floats and z as an int. The tests show a window type of
        // their own, and a floating window also moves the entries of its container, a
        // SplitView. So the SplitView's entries are noted before the first test and put back
        // after the last, each with the type it had, and the entries of the tests' own window
        // types are removed. The note is kept in the session state, which outlives a reload of
        // the scripts.
        //
        // An entry is read with the getter of its own type: on macOS, GetInt reads a float as
        // missing.

        private const string NOTE_KEY = "MessagesVS.Tests.WindowPlaces";

        private static readonly string[] SUFFIXES = { "x", "y", "w", "h", "z" };

        private static readonly string[] OWNERS =
        {
            "UnityEditor.SplitView"
        };

        private const int KIND_MISSING = 0;
        private const int KIND_FLOAT = 1;
        private const int KIND_INT = 2;
        private const int KIND_OTHER = 3;

        // Every Message Monitor that is open lists every broadcast, the tests' too, and keeps
        // the newest 500. So the Monitors the user has open stop listening before the first
        // test and listen again after the last: they keep what they listed and miss only the
        // tests' broadcasts. The tests use a Monitor of their own.

        private static readonly MethodInfo ON_BROADCAST = typeof(MessageMonitorWindow).GetMethod(
            "OnBroadcast",
            BindingFlags.Instance | BindingFlags.NonPublic
        );

        [Serializable]
        private sealed class WindowPlaces
        {
            public List<string> Keys = new List<string>();
            public List<int> Kinds = new List<int>();
            public List<float> Floats = new List<float>();
            public List<int> Ints = new List<int>();
        }

        // MEMBERS: -------------------------------------------------------------------------------

        private readonly List<MessageMonitorWindow> m_PausedMonitors = new List<MessageMonitorWindow>();

        // SET UP AND TEAR DOWN: ------------------------------------------------------------------

        [OneTimeSetUp]
        public void Begin()
        {
            NoteWindowPlaces();
            this.PauseOpenMonitors();
        }

        [OneTimeTearDown]
        public void End()
        {
            this.ResumeMonitors();
            RestoreWindowPlaces();

            // The Overview of a window the user has open reads the project again, without the
            // assets of the tests. With no window, nothing is kept.
            if (Resources.FindObjectsOfTypeAll<MessageMonitorWindow>().Length != 0) MessageUsageIndex.Refresh();
            else MessageUsageIndex.Clear();
        }

        // MONITORS: ------------------------------------------------------------------------------

        private void PauseOpenMonitors()
        {
            Assert.IsNotNull(ON_BROADCAST, "MessageMonitorWindow.OnBroadcast was not found");

            // A run that reloads the scripts in the middle begins a second time, and the
            // Monitors have listened again since the reload.
            this.m_PausedMonitors.Clear();

            foreach (MessageMonitorWindow monitor in Resources.FindObjectsOfTypeAll<MessageMonitorWindow>())
            {
                MessageHub.EventBroadcast -= Listener(monitor);
                this.m_PausedMonitors.Add(monitor);
            }
        }

        private void ResumeMonitors()
        {
            foreach (MessageMonitorWindow monitor in this.m_PausedMonitors)
            {
                if (monitor == null) continue;

                MessageHub.EventBroadcast -= Listener(monitor);
                MessageHub.EventBroadcast += Listener(monitor);
            }

            this.m_PausedMonitors.Clear();
        }

        private static Action<MessageRecord> Listener(MessageMonitorWindow monitor)
        {
            return (Action<MessageRecord>) Delegate.CreateDelegate(typeof(Action<MessageRecord>), monitor, ON_BROADCAST);
        }

        // WINDOW PLACES: -------------------------------------------------------------------------

        private static void NoteWindowPlaces()
        {
            // A run that reloads the scripts in the middle begins a second time.
            if (!string.IsNullOrEmpty(SessionState.GetString(NOTE_KEY, string.Empty))) return;

            WindowPlaces places = new WindowPlaces();
            foreach (string owner in OWNERS)
            {
                foreach (string suffix in SUFFIXES)
                {
                    NotePlace(places, owner + suffix, suffix == "z");
                }
            }

            SessionState.SetString(NOTE_KEY, JsonUtility.ToJson(places));
        }

        private static void RestoreWindowPlaces()
        {
            string stored = SessionState.GetString(NOTE_KEY, string.Empty);
            SessionState.EraseString(NOTE_KEY);

            if (!string.IsNullOrEmpty(stored))
            {
                WindowPlaces places = JsonUtility.FromJson<WindowPlaces>(stored);
                for (int i = 0; i < places.Keys.Count; ++i)
                {
                    string key = places.Keys[i];
                    switch (places.Kinds[i])
                    {
                        case KIND_MISSING:
                            EditorPrefs.DeleteKey(key);
                            break;

                        case KIND_FLOAT:
                            EditorPrefs.SetFloat(key, places.Floats[i]);
                            break;

                        case KIND_INT:
                            EditorPrefs.SetInt(key, places.Ints[i]);
                            break;

                        // An entry of a type no getter reads is left alone.
                    }
                }
            }

            foreach (Type type in typeof(MessageTestRunFixture).Assembly.GetTypes())
            {
                if (!typeof(EditorWindow).IsAssignableFrom(type)) continue;

                foreach (string suffix in SUFFIXES)
                {
                    EditorPrefs.DeleteKey(type.FullName + suffix);
                }
            }
        }

        private static void NotePlace(WindowPlaces places, string key, bool unityWritesInt)
        {
            float asFloat = EditorPrefs.GetFloat(key, float.NaN);
            int asInt = EditorPrefs.GetInt(key, int.MinValue);
            bool isFloat = !float.IsNaN(asFloat);
            bool isInt = asInt != int.MinValue;

            // An entry that reads both ways is taken as Unity writes it.
            int kind;
            if (!EditorPrefs.HasKey(key)) kind = KIND_MISSING;
            else if (isInt && (unityWritesInt || !isFloat)) kind = KIND_INT;
            else if (isFloat) kind = KIND_FLOAT;
            else kind = KIND_OTHER;

            places.Keys.Add(key);
            places.Kinds.Add(kind);
            places.Floats.Add(isFloat ? asFloat : 0f);
            places.Ints.Add(isInt ? asInt : 0);
        }
    }
}
