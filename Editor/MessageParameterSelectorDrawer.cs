using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;
using VisualScript.Runtime;
using MessagesVS.Runtime;
using MessageAsset = MessagesVS.Runtime.Message;
using VisualScript.Editor;

namespace MessagesVS.Editor
{
    [CustomPropertyDrawer(typeof(MessageParameterSelector))]
    public class MessageParameterSelectorDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            return new MessageParameterSelectorElement(property, GetValueType(this.fieldInfo?.DeclaringType));
        }

        /// <summary>
        /// The type of value a value source returns: double for a class derived from TypeNumber.
        /// </summary>
        public static Type GetValueType(Type valueSource)
        {
            for (Type candidate = valueSource; candidate != null; candidate = candidate.BaseType)
            {
                if (!candidate.IsGenericType) continue;
                if (candidate.GetGenericTypeDefinition() != typeof(TType<>)) continue;

                return candidate.GetGenericArguments()[0];
            }

            return null;
        }
    }

    /// <summary>
    /// Picks a Message and one of its parameters. While no Message is chosen, it offers the
    /// parameters of the messages that the inspected Event listens for.
    /// </summary>
    public class MessageParameterSelectorElement : VisualElement
    {
        public const string NAME_PARAMETER = "VS-Messages-Selector-Parameter";

        private const string TEXT_NONE = "(none)";
        private const string TEXT_MISSING = "(missing parameter)";

        private readonly struct Choice
        {
            public readonly MessageAsset message;
            public readonly string id;

            public Choice(MessageAsset message, string id)
            {
                this.message = message;
                this.id = id;
            }
        }

        // MEMBERS: -------------------------------------------------------------------------------

        [NonSerialized] private readonly SerializedObject m_Object;
        [NonSerialized] private readonly string m_MessagePath;
        [NonSerialized] private readonly string m_IdPath;
        [NonSerialized] private readonly Type m_ValueType;

        [NonSerialized] private readonly DropdownField m_Dropdown;
        [NonSerialized] private readonly List<Choice> m_Choices = new List<Choice>();

        [NonSerialized] private string m_Signature;

        // CONSTRUCTOR: ---------------------------------------------------------------------------

        public MessageParameterSelectorElement(SerializedProperty property, Type valueType)
        {
            this.m_Object = property.serializedObject;
            this.m_ValueType = valueType;

            SerializedProperty message = property.FindPropertyRelative("m_Message");
            this.m_MessagePath = message.propertyPath;
            this.m_IdPath = property.FindPropertyRelative("m_Id").propertyPath;

            this.Add(new PropertyField(message, "Message"));

            this.m_Dropdown = new DropdownField("Parameter") { name = NAME_PARAMETER };
            this.m_Dropdown.AddToClassList(BaseField<string>.alignedFieldUssClassName);
            this.m_Dropdown.RegisterValueChangedCallback(this.OnChoose);
            this.Add(this.m_Dropdown);

            this.Refresh();
            MessageEditorUtils.RefreshOnChange(this, this.m_Object, this.Refresh);
        }

        // REFRESH: -------------------------------------------------------------------------------

        private void Refresh()
        {
            if (!MessageEditorUtils.IsAlive(this.m_Object)) return;

            SerializedProperty messageProperty = this.m_Object.FindProperty(this.m_MessagePath);
            SerializedProperty idProperty = this.m_Object.FindProperty(this.m_IdPath);
            if (messageProperty == null || idProperty == null) return;

            MessageAsset message = messageProperty.hasMultipleDifferentValues
                ? null
                : messageProperty.objectReferenceValue as MessageAsset;

            List<MessageAsset> sources = new List<MessageAsset>();
            if (message != null) sources.Add(message);
            else sources.AddRange(MessageEditorUtils.ListenedMessages(this.m_Object));

            string id = idProperty.stringValue;

            System.Text.StringBuilder signature = new System.Text.StringBuilder();
            signature.Append(id).Append('#').Append(message != null ? "own" : "listened");
            foreach (MessageAsset source in sources)
            {
                signature.Append('#').Append(MessageEditorUtils.Signature(source));
            }

            if (signature.ToString() == this.m_Signature) return;
            this.m_Signature = signature.ToString();

            this.m_Choices.Clear();
            List<string> labels = new List<string>();

            this.m_Choices.Add(new Choice(null, string.Empty));
            labels.Add(TEXT_NONE);

            string current = string.IsNullOrEmpty(id) ? TEXT_NONE : TEXT_MISSING;
            bool withMessageName = message == null && sources.Count > 1;

            foreach (MessageAsset source in sources)
            {
                for (int i = 0; i < source.ParameterCount; ++i)
                {
                    MessageParameter parameter = source.GetParameter(i);
                    if (parameter == null) continue;
                    if (this.m_ValueType != null && parameter.ValueType != this.m_ValueType) continue;

                    string label = MessageEditorUtils.DisplayName(parameter);
                    if (withMessageName) label = $"{source.name}/{label}";

                    // Two parameters may share a name
                    string unique = label;
                    for (int n = 2; labels.Contains(unique); ++n) unique = $"{label} ({n})";

                    this.m_Choices.Add(new Choice(source, parameter.Id));
                    labels.Add(unique);

                    if (parameter.Id == id) current = unique;
                }
            }

            this.m_Dropdown.choices = labels;
            this.m_Dropdown.SetValueWithoutNotify(current);
            this.m_Dropdown.showMixedValue = idProperty.hasMultipleDifferentValues;
        }

        private void OnChoose(ChangeEvent<string> change)
        {
            int index = this.m_Dropdown.choices.IndexOf(change.newValue);
            if (index < 0 || index >= this.m_Choices.Count) return;

            Choice choice = this.m_Choices[index];

            this.m_Object.Update();
            SerializedProperty messageProperty = this.m_Object.FindProperty(this.m_MessagePath);
            SerializedProperty idProperty = this.m_Object.FindProperty(this.m_IdPath);
            if (messageProperty == null || idProperty == null) return;

            idProperty.stringValue = choice.id;

            if (choice.message != null && messageProperty.objectReferenceValue == null)
            {
                messageProperty.objectReferenceValue = choice.message;
            }

            this.m_Object.ApplyModifiedProperties();
            this.Refresh();
        }
    }
}
