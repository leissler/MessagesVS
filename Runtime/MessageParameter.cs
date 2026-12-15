using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using VisualScript.Icons;
using VisualScript.Runtime;

namespace MessagesVS.Runtime
{
    /// <summary>
    /// One named, typed value that a Message carries. Instructions and value sources refer to it
    /// by its id, so it can be renamed without breaking them.
    /// </summary>
    [Title("Parameter")]
    [Image(typeof(IconVariable), ColorTheme.Type.TextLight)]

    [Serializable]
    public class MessageParameter
    {
        private const string KEY_PREFIX = "vs:message:";

        [NoAutoStaticsCleanup]
        private static readonly Dictionary<Type, Type> VALUE_TYPES = new Dictionary<Type, Type>();

        // EXPOSED MEMBERS: -----------------------------------------------------------------------

        [SerializeField] private string m_Id = NewId();
        [SerializeField] private IdString m_Tag = IdString.Empty;

        [SerializeReference] private VariableValueBase m_Value = new VariableValueNumber();

        // MEMBERS: -------------------------------------------------------------------------------

        [NonSerialized] private PropertyName m_Key;
        [NonSerialized] private string m_KeyId;

        // PROPERTIES: ----------------------------------------------------------------------------

        public string Id => this.m_Id;

        public string Name => this.m_Tag.String;

        public VariableValueBase Default => this.m_Value;

        /// <summary>
        /// The type of the values this parameter carries, such as double or GameObject.
        /// </summary>
        public Type ValueType => GetValueType(this.m_Value);

        internal PropertyName Key
        {
            get
            {
                if (this.m_KeyId != this.m_Id)
                {
                    this.m_KeyId = this.m_Id;
                    this.m_Key = GetKey(this.m_Id);
                }

                return this.m_Key;
            }
        }

        // CONSTRUCTORS: --------------------------------------------------------------------------

        public MessageParameter()
        { }

        public MessageParameter(string name, VariableValueBase defaultValue)
        {
            this.m_Tag = new IdString(name);
            this.m_Value = defaultValue;
        }

        // INTERNAL METHODS: ----------------------------------------------------------------------

        internal void RenewId()
        {
            this.m_Id = NewId();
        }

        internal static PropertyName GetKey(string id)
        {
            return new PropertyName(KEY_PREFIX + id);
        }

        internal static Type GetValueType(VariableValueBase value)
        {
            return value != null ? GetValueType(value.GetType()) : null;
        }

        /// <summary>
        /// The type of the values that a kind of variable value holds, such as double for
        /// VariableValueNumber.
        /// </summary>
        public static Type GetValueType(Type variableValueType)
        {
            if (variableValueType == null) return null;
            if (VALUE_TYPES.TryGetValue(variableValueType, out Type valueType)) return valueType;

            for (Type candidate = variableValueType; candidate != null; candidate = candidate.BaseType)
            {
                if (!candidate.IsGenericType) continue;
                if (candidate.GetGenericTypeDefinition() != typeof(TVariableValue<>)) continue;

                valueType = candidate.GetGenericArguments()[0];
                break;
            }

            VALUE_TYPES[variableValueType] = valueType;
            return valueType;
        }

        private static string NewId()
        {
            return Guid.NewGuid().ToString("N");
        }
    }
}
