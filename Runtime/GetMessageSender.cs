using System;
using UnityEngine;
using VisualScript.Icons;
using VisualScript.Runtime;

namespace MessagesVS.Runtime
{
    /// <summary>
    /// The "From" of an On Receive Message trigger or a Wait for Message instruction: anyone, or
    /// one game object.
    /// </summary>
    [Title("Get Game Object")]
    [Category("Get Game Object")]

    [Image(typeof(IconCubeOutline), ColorTheme.Type.Yellow)]
    [Color(ColorName.Yellow)]

    [Serializable]
    public class GetMessageSender : TSignalGet<TypeGameObject, GameObject>
    {
        public GetMessageSender() : this(new TypeGameObjectMessageAnyone())
        { }

        public GetMessageSender(TypeGameObject value) : base(value)
        { }

        public GetMessageSender(GameObject value) : this(new TypeGameObjectInstance(value))
        { }

        /// <summary>
        /// True when no particular sender is asked for.
        /// </summary>
        public bool IsAnyone => this.m_Value == null || this.m_Value.IsNone;
    }

    [Get]

    [ScopeByMessageFrom]

    [Title("Anyone")]
    [Category("Anyone")]

    [Description("Does not ask for a particular sender")]
    [Image(typeof(IconMessage), ColorTheme.Type.TextLight)]

    [Keywords("Any", "All", "Everyone", "None")]

    [Serializable]
    public class TypeGameObjectMessageAnyone : TypeGameObject
    {
        public override bool IsNone => true;

        public override GameObject GetPreview(GameObject source) => null;

        public override GameObject Get(Args args)
        {
            return null;
        }

        public override string ToString()
        {
            return "Anyone";
        }
    }

    /// <summary>
    /// Lists a type only in the From field of an On Receive Message trigger or a Wait for Message
    /// instruction.
    /// </summary>
    public class ScopeByMessageFromAttribute : ScopeAttribute
    {
        #if UNITY_EDITOR

        public override bool Check(UnityEditor.SerializedProperty property)
        {
            string path = property.propertyPath;
            int from = path.LastIndexOf(".m_From", StringComparison.Ordinal);
            if (from < 0) return false;

            UnityEditor.SerializedProperty owner = property.serializedObject.FindProperty(path[..from]);

            return owner != null &&
                   owner.propertyType == UnityEditor.SerializedPropertyType.ManagedReference &&
                   owner.managedReferenceValue is TriggerMessageReceive or InstructionMessageWait;
        }

        #endif
    }
}
