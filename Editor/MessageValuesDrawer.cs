using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using VisualScript.Icons;
using VisualScript.Runtime;
using MessagesVS.Runtime;
using InfoBox = VisualScript.Editor.Message;
using MessageAsset = MessagesVS.Runtime.Message;
using VisualScript.Editor;

namespace MessagesVS.Editor
{
    [CustomPropertyDrawer(typeof(MessageValues))]
    public class MessageValuesDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            return new MessageValuesElement(property);
        }
    }

    /// <summary>
    /// One row for each parameter of the Message chosen next to it. A ticked row sends its own
    /// value; an unticked row sends the parameter's default.
    /// </summary>
    public class MessageValuesElement : VisualElement
    {
        public const string NAME_ROW = "VS-Messages-Value-Row";
        public const string NAME_TOGGLE = "VS-Messages-Value-Toggle";
        public const string NAME_STALE = "VS-Messages-Value-Stale";

        private const string MESSAGE_FIELD = "m_Message";

        private const string TIP_TOGGLE = "Send a value of your own. When off, the default of the parameter is sent";
        private const string TEXT_MULTIPLE = "Select a single object to edit the values";
        private const string TEXT_UNSUPPORTED = "This type cannot be sent";

        [NoAutoStaticsCleanup]
        private static readonly IIcon ICON_WARNING = new IconAlertTriangle(ColorTheme.Type.Yellow);

        // MEMBERS: -------------------------------------------------------------------------------

        [NonSerialized] private readonly SerializedObject m_Object;
        [NonSerialized] private readonly string m_ValuesPath;
        [NonSerialized] private readonly string m_MessagePath;

        [NonSerialized] private string m_Signature;

        // CONSTRUCTOR: ---------------------------------------------------------------------------

        public MessageValuesElement(SerializedProperty property)
        {
            this.m_Object = property.serializedObject;
            this.m_ValuesPath = property.FindPropertyRelative("m_Values").propertyPath;
            this.m_MessagePath = MessageEditorUtils.Sibling(property, MESSAGE_FIELD)?.propertyPath;

            this.Refresh();
            MessageEditorUtils.RefreshOnChange(this, this.m_Object, this.Refresh);
        }

        // PRIVATE PROPERTIES: --------------------------------------------------------------------

        private SerializedProperty Values => this.m_Object.FindProperty(this.m_ValuesPath);

        private MessageAsset Message
        {
            get
            {
                if (string.IsNullOrEmpty(this.m_MessagePath)) return null;

                SerializedProperty message = this.m_Object.FindProperty(this.m_MessagePath);
                if (message == null || message.hasMultipleDifferentValues) return null;

                return message.objectReferenceValue as MessageAsset;
            }
        }

        // REFRESH: -------------------------------------------------------------------------------

        private void Refresh()
        {
            if (!MessageEditorUtils.IsAlive(this.m_Object)) return;

            SerializedProperty values = this.Values;
            if (values == null) return;

            MessageAsset message = this.Message;
            string signature = this.GetSignature(message, values);

            if (signature == this.m_Signature) return;
            this.m_Signature = signature;

            this.Clear();

            if (this.m_Object.isEditingMultipleObjects)
            {
                if (message != null && message.ParameterCount != 0)
                {
                    this.Add(new HelpBox(TEXT_MULTIPLE, HelpBoxMessageType.None));
                }

                return;
            }

            HashSet<string> used = new HashSet<string>();

            if (message != null)
            {
                for (int i = 0; i < message.ParameterCount; ++i)
                {
                    MessageParameter parameter = message.GetParameter(i);
                    if (parameter == null) continue;

                    int index = FindMatching(values, parameter);
                    if (index >= 0) used.Add(parameter.Id);

                    this.Add(this.MakeRow(values, parameter, index));
                }
            }

            int stale = 0;
            for (int i = 0; i < values.arraySize; ++i)
            {
                string id = GetId(values.GetArrayElementAtIndex(i));
                if (!used.Contains(id)) stale += 1;
            }

            if (stale == 0) return;

            string text = stale == 1
                ? "1 value belongs to a parameter that was removed or changed its type. It is not sent"
                : $"{stale} values belong to parameters that were removed or changed their type. They are not sent";

            InfoBox box = new InfoBox(text, ICON_WARNING.Texture, new InfoBox.Action("Remove", this.RemoveStale))
            {
                name = NAME_STALE
            };

            this.Add(box);
        }

        private VisualElement MakeRow(SerializedProperty values, MessageParameter parameter, int index)
        {
            VisualElement row = new VisualElement
            {
                name = NAME_ROW,
                style = { flexDirection = FlexDirection.Row, alignItems = Align.FlexStart }
            };

            VisualElement content = new VisualElement
            {
                style = { flexGrow = 1, flexShrink = 1 }
            };

            string label = MessageEditorUtils.DisplayName(parameter);
            bool supported = MessageValue.Supports(parameter.ValueType);

            if (index >= 0)
            {
                SerializedProperty value = values.GetArrayElementAtIndex(index).FindPropertyRelative("m_Value");
                PropertyField field = new PropertyField(value, label);
                field.BindProperty(value);

                content.Add(field);
            }
            else
            {
                string text = supported ? $"Default: {parameter.Default}" : TEXT_UNSUPPORTED;
                TextField field = new TextField(label) { value = text, isReadOnly = true };

                field.AddToClassList(BaseField<string>.alignedFieldUssClassName);
                field.SetEnabled(false);

                content.Add(field);
            }

            Toggle toggle = new Toggle
            {
                name = NAME_TOGGLE,
                value = index >= 0,
                tooltip = TIP_TOGGLE,
                style = { marginLeft = 4, marginTop = 2, flexShrink = 0 }
            };

            toggle.SetEnabled(supported);

            string id = parameter.Id;
            toggle.RegisterValueChangedCallback(change => this.SetOwnValue(id, change.newValue));

            row.Add(content);
            row.Add(toggle);

            return row;
        }

        // CHANGES: -------------------------------------------------------------------------------

        private void SetOwnValue(string id, bool hasOwnValue)
        {
            this.m_Object.Update();

            SerializedProperty values = this.Values;
            MessageParameter parameter = this.Message != null ? this.Message.FindParameter(id) : null;
            if (values == null || parameter == null) return;

            RemoveWithId(values, id);

            if (hasOwnValue)
            {
                MessageValue value = MessageValue.Create(parameter);
                if (value != null)
                {
                    int index = values.arraySize;
                    values.InsertArrayElementAtIndex(index);
                    values.GetArrayElementAtIndex(index).managedReferenceValue = value;
                }
            }

            this.m_Object.ApplyModifiedProperties();
            this.Refresh();
        }

        private void RemoveStale()
        {
            this.m_Object.Update();

            SerializedProperty values = this.Values;
            if (values == null) return;

            MessageAsset message = this.Message;

            for (int i = values.arraySize - 1; i >= 0; --i)
            {
                SerializedProperty value = values.GetArrayElementAtIndex(i);
                MessageParameter parameter = message != null ? message.FindParameter(GetId(value)) : null;

                bool matches = parameter != null &&
                               value.managedReferenceValue is MessageValue messageValue &&
                               messageValue.ValueType == parameter.ValueType;

                if (!matches) RemoveAt(values, i);
            }

            this.m_Object.ApplyModifiedProperties();
            this.Refresh();
        }

        // PRIVATE UTILITIES: ---------------------------------------------------------------------

        private string GetSignature(MessageAsset message, SerializedProperty values)
        {
            System.Text.StringBuilder builder = new System.Text.StringBuilder();

            builder.Append(this.m_Object.isEditingMultipleObjects ? "many" : "one");
            builder.Append('#').Append(MessageEditorUtils.Signature(message)).Append('#');

            for (int i = 0; i < values.arraySize; ++i)
            {
                SerializedProperty value = values.GetArrayElementAtIndex(i);
                builder.Append(GetId(value)).Append(':').Append(value.managedReferenceFullTypename).Append('|');
            }

            return builder.ToString();
        }

        private static string GetId(SerializedProperty value)
        {
            return value.FindPropertyRelative("m_Id")?.stringValue ?? string.Empty;
        }

        /// <summary>
        /// The index of the value that belongs to the parameter and has its type, or -1.
        /// </summary>
        private static int FindMatching(SerializedProperty values, MessageParameter parameter)
        {
            for (int i = 0; i < values.arraySize; ++i)
            {
                SerializedProperty value = values.GetArrayElementAtIndex(i);
                if (GetId(value) != parameter.Id) continue;

                if (value.managedReferenceValue is MessageValue messageValue &&
                    messageValue.ValueType == parameter.ValueType)
                {
                    return i;
                }
            }

            return -1;
        }

        private static void RemoveWithId(SerializedProperty values, string id)
        {
            for (int i = values.arraySize - 1; i >= 0; --i)
            {
                if (GetId(values.GetArrayElementAtIndex(i)) == id) RemoveAt(values, i);
            }
        }

        private static void RemoveAt(SerializedProperty values, int index)
        {
            int size = values.arraySize;
            values.DeleteArrayElementAtIndex(index);

            // Some element kinds are only emptied by the first call
            if (values.arraySize == size) values.DeleteArrayElementAtIndex(index);
        }
    }
}
