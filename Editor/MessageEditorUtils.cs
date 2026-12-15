using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.Serialization;
using UnityEngine.UIElements;
using VisualScript.Runtime;
using MessagesVS.Runtime;
using MessageAsset = MessagesVS.Runtime.Message;
using VisualScript.Editor;

namespace MessagesVS.Editor
{
    internal static class MessageEditorUtils
    {
        public const string TEXT_UNNAMED = "(unnamed)";

        public static string DisplayName(MessageParameter parameter)
        {
            return string.IsNullOrEmpty(parameter?.Name) ? TEXT_UNNAMED : parameter.Name;
        }

        /// <summary>
        /// The property next to the given one, in the same object or class.
        /// </summary>
        public static SerializedProperty Sibling(SerializedProperty property, string siblingName)
        {
            string path = property.propertyPath;
            int cut = path.LastIndexOf('.');
            string siblingPath = cut >= 0 ? $"{path[..cut]}.{siblingName}" : siblingName;

            return property.serializedObject.FindProperty(siblingPath);
        }

        /// <summary>
        /// The messages that the inspected object listens for: those of its On Receive Message
        /// triggers first, then those of its Wait for Message instructions.
        /// </summary>
        public static List<MessageAsset> ListenedMessages(SerializedObject serializedObject)
        {
            List<MessageAsset> messages = new List<MessageAsset>();
            if (!IsAlive(serializedObject)) return messages;

            SerializedProperty triggers = serializedObject.FindProperty("m_Triggers.m_Triggers");

            if (triggers != null && triggers.isArray)
            {
                for (int i = 0; i < triggers.arraySize; ++i)
                {
                    SerializedProperty trigger = triggers.GetArrayElementAtIndex(i);
                    if (trigger.propertyType != SerializedPropertyType.ManagedReference) continue;
                    if (trigger.managedReferenceValue is not TriggerMessageReceive receive) continue;

                    MessageAsset message = receive.Message;
                    if (message != null && !messages.Contains(message)) messages.Add(message);
                }
            }

            // A wait can be anywhere, also inside the list of another instruction
            UnityEngine.Object target = serializedObject.targetObject;

            foreach (long id in ManagedReferenceUtility.GetManagedReferenceIds(target))
            {
                if (ManagedReferenceUtility.GetManagedReference(target, id) is not InstructionMessageWait wait) continue;

                MessageAsset message = wait.Message;
                if (message != null && !messages.Contains(message)) messages.Add(message);
            }

            return messages;
        }

        /// <summary>
        /// A cell of the tables in the Messages window. Without a width it takes the room that
        /// is left.
        /// </summary>
        public static Label MakeCell(string text, float width, bool isHeader)
        {
            Label cell = new Label(text)
            {
                style =
                {
                    paddingLeft = 6,
                    overflow = Overflow.Hidden,
                    textOverflow = TextOverflow.Ellipsis,
                    whiteSpace = WhiteSpace.NoWrap,
                    flexShrink = 0
                }
            };

            if (width > 0f) cell.style.width = width;
            else
            {
                cell.style.flexGrow = 1;
                cell.style.flexShrink = 1;
                cell.style.flexBasis = 0;
            }

            if (isHeader) cell.style.unityFontStyleAndWeight = UnityEngine.FontStyle.Bold;
            return cell;
        }

        /// <summary>
        /// Text that changes whenever the parameters of the message change in a way that matters
        /// to the fields that show them.
        /// </summary>
        public static string Signature(MessageAsset message)
        {
            if (message == null) return "none";

            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            builder.Append(message.GetEntityId().ToString()).Append(':').Append(message.name);

            for (int i = 0; i < message.ParameterCount; ++i)
            {
                MessageParameter parameter = message.GetParameter(i);
                if (parameter == null) continue;

                builder.Append('|').Append(parameter.Id)
                    .Append(':').Append(parameter.Name)
                    .Append(':').Append(parameter.ValueType?.Name)
                    .Append(':').Append(parameter.Default);
            }

            return builder.ToString();
        }

        /// <summary>
        /// Calls refresh when the inspected object changes and, a few times a second, in case the
        /// Message asset changed in another window.
        /// </summary>
        public static void RefreshOnChange(VisualElement element, SerializedObject serializedObject, Action refresh)
        {
            element.TrackSerializedObjectValue(serializedObject, _ => refresh.Invoke());
            element.schedule.Execute(refresh).Every(300);
        }

        public static bool IsAlive(SerializedObject serializedObject)
        {
            try
            {
                return serializedObject != null && serializedObject.targetObject != null;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
