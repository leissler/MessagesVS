using UnityEditor;
using UnityEngine.UIElements;
using VisualScript.Runtime;
using MessagesVS.Runtime;
using VisualScript.Editor;

namespace MessagesVS.Editor
{
    /// <summary>
    /// The parameters of a Message, shown with the list that Variables use.
    /// </summary>
    public class MessageParameterListElement : VisualElement
    {
        private const string USS_PATH = PathUtils.Core + "Editor/StyleSheets/Variable.uss";

        public MessageParameterListElement(SerializedProperty parameters)
        {
            this.LoadStyleSheet(USS_PATH);
            this.Add(new MessageParameterListField(parameters));
        }
    }

    public class MessageParameterListField : BaseContentListFieldPropertyAdd
    {
        public override bool HasContextMenu => true;
        public override bool AllowCopy => true;
        public override bool AllowPaste => true;
        public override bool AllowDuplicate => true;
        public override bool AllowInsert => true;
        public override bool AllowBreakpoint => false;
        public override bool AllowDisable => false;
        public override bool AllowExpand => true;
        public override bool AllowHelp => false;

        public MessageParameterListField(SerializedProperty propertyList)
            : base(propertyList, typeof(MessageParameter), false)
        { }

        protected override BaseContentListItemProperty MakeListItem()
        {
            // Reads the name from m_Tag and the default from m_Value, which a parameter also has
            return new VariableListItemProperty(this);
        }

        public override void CreateEntry(int index, VisualElement activator)
        {
            this.InsertArrayItem(index, typeof(MessageParameter));
        }
    }

    [CustomPropertyDrawer(typeof(MessageParameter))]
    public class MessageParameterDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            VisualElement content = new VisualElement();

            SerializedProperty propertyTag = property.FindPropertyRelative("m_Tag");
            SerializedProperty propertyValue = property.FindPropertyRelative("m_Value");

            IdStringElement name = new IdStringElement(
                "Name",
                propertyTag,
                new IdStringConfig
                {
                    prefix = IdStringConfig.Prefix.PrefixLabel,
                    edition = IdStringConfig.Edition.EditField,
                    marginTop = false,
                    inspectorMargins = false,
                    requireUniqueId = false
                }
            );

            ValueField<VariableValueBase> value = ValueField<VariableValueBase>.Create(
                "Default",
                propertyValue,
                new ValueConfig
                {
                    showContextMenu = true,
                    canCopyPaste = true,
                    canToggleContent = false,
                    startContentOpen = true,
                    hasHelp = false,
                    isLarge = false,
                    indentContent = false,
                    filterItems = type => MessageValue.Supports(MessageParameter.GetValueType(type)),
                    content = null,
                    type = ValueType.None,
                }
            );

            content.Add(name);
            content.Add(value);

            return content;
        }
    }
}
