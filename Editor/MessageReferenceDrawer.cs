using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using MessageAsset = MessagesVS.Runtime.Message;
using VisualScript.Editor;
using VisualScript.Runtime;

namespace MessagesVS.Editor
{
    /// <summary>
    /// A Message field with a button that creates a new Message while the field is empty.
    /// </summary>
    [CustomPropertyDrawer(typeof(MessageAsset), true)]
    public class MessageReferenceDrawer : PropertyDrawer
    {
        private const string TEXT_NEW = "New";
        private const string TIP_NEW = "Create a new Message and use it here";

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            VisualElement row = new VisualElement
            {
                style = { flexDirection = FlexDirection.Row }
            };

            ObjectField field = new ObjectField(this.preferredLabel)
            {
                objectType = typeof(MessageAsset),
                allowSceneObjects = false,
                style = { flexGrow = 1, flexShrink = 1 }
            };

            field.AddToClassList(BaseField<Object>.alignedFieldUssClassName);
            field.BindProperty(property);

            Button create = new Button { text = TEXT_NEW, tooltip = TIP_NEW };
            SerializedObject serializedObject = property.serializedObject;
            string path = property.propertyPath;

            create.clicked += () =>
            {
                MessageAsset message = CreateMessage();
                if (message == null) return;

                serializedObject.Update();
                SerializedProperty target = serializedObject.FindProperty(path);
                if (target == null) return;

                target.objectReferenceValue = message;
                serializedObject.ApplyModifiedProperties();
            };

            void Refresh(Object value)
            {
                create.style.display = value == null ? DisplayStyle.Flex : DisplayStyle.None;
            }

            field.RegisterValueChangedCallback(change => Refresh(change.newValue));
            Refresh(property.hasMultipleDifferentValues ? this.DummyValue() : property.objectReferenceValue);

            row.Add(field);
            row.Add(create);

            return row;
        }

        private Object DummyValue()
        {
            // Several objects with different messages are selected: no button
            return EditorGUIUtility.whiteTexture;
        }

        private static MessageAsset CreateMessage()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "New Message",
                "New Message",
                "asset",
                "Choose a name and a folder for the new Message"
            );

            if (string.IsNullOrEmpty(path)) return null;

            MessageAsset message = ScriptableObject.CreateInstance<MessageAsset>();
            AssetDatabase.CreateAsset(message, path);
            AssetDatabase.SaveAssets();

            return message;
        }
    }

    [CustomPropertyDrawer(typeof(MessagesVS.Runtime.GetMessageSender))]
    public class GetMessageSenderDrawer : SignalDrawerGet<VisualScript.Runtime.TypeGameObject>
    { }
}
