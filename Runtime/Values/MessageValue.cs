using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Audio;
using VisualScript.Runtime;

namespace MessagesVS.Runtime
{
    /// <summary>
    /// The value a Broadcast Message instruction sends for one parameter.
    /// </summary>
    [Serializable]
    public abstract class MessageValue
    {
        private delegate bool Writer(Args data, PropertyName key, object value);
        private delegate void Copier(Args from, Args to, PropertyName key);

        [NoAutoStaticsCleanup]
        private static readonly Dictionary<Type, Func<MessageValue>> FACTORIES =
            new Dictionary<Type, Func<MessageValue>>
            {
                { typeof(double), () => new MessageValueNumber() },
                { typeof(string), () => new MessageValueString() },
                { typeof(bool), () => new MessageValueBool() },
                { typeof(Color), () => new MessageValueColor() },
                { typeof(Vector2), () => new MessageValueVector2() },
                { typeof(Vector3), () => new MessageValueVector3() },
                { typeof(Quaternion), () => new MessageValueQuaternion() },
                { typeof(GameObject), () => new MessageValueGameObject() },
                { typeof(Sprite), () => new MessageValueSprite() },
                { typeof(Texture), () => new MessageValueTexture() },
                { typeof(Material), () => new MessageValueMaterial() },
                { typeof(AnimationClip), () => new MessageValueAnimationClip() },
                { typeof(AudioResource), () => new MessageValueAudioResource() },
                { typeof(ScriptableObject), () => new MessageValueScriptableObject() },
            };

        [NoAutoStaticsCleanup]
        private static readonly Dictionary<Type, Writer> WRITERS = new Dictionary<Type, Writer>
        {
            { typeof(double), WriteNumber },
            { typeof(string), Write<string> },
            { typeof(bool), Write<bool> },
            { typeof(Color), Write<Color> },
            { typeof(Vector2), Write<Vector2> },
            { typeof(Vector3), Write<Vector3> },
            { typeof(Quaternion), Write<Quaternion> },
            { typeof(GameObject), WriteGameObject },
            { typeof(Sprite), Write<Sprite> },
            { typeof(Texture), Write<Texture> },
            { typeof(Material), Write<Material> },
            { typeof(AnimationClip), Write<AnimationClip> },
            { typeof(AudioResource), Write<AudioResource> },
            { typeof(ScriptableObject), Write<ScriptableObject> },
        };

        [NoAutoStaticsCleanup]
        private static readonly Dictionary<Type, Copier> COPIERS = new Dictionary<Type, Copier>
        {
            { typeof(double), Copy<double> },
            { typeof(string), Copy<string> },
            { typeof(bool), Copy<bool> },
            { typeof(Color), Copy<Color> },
            { typeof(Vector2), Copy<Vector2> },
            { typeof(Vector3), Copy<Vector3> },
            { typeof(Quaternion), Copy<Quaternion> },
            { typeof(GameObject), Copy<GameObject> },
            { typeof(Sprite), Copy<Sprite> },
            { typeof(Texture), Copy<Texture> },
            { typeof(Material), Copy<Material> },
            { typeof(AnimationClip), Copy<AnimationClip> },
            { typeof(AudioResource), Copy<AudioResource> },
            { typeof(ScriptableObject), Copy<ScriptableObject> },
        };

        // EXPOSED MEMBERS: -----------------------------------------------------------------------

        [SerializeField] private string m_Id;

        // PROPERTIES: ----------------------------------------------------------------------------

        /// <summary>
        /// The id of the parameter this value belongs to.
        /// </summary>
        public string Id => this.m_Id;

        public abstract Type ValueType { get; }

        // PUBLIC METHODS: ------------------------------------------------------------------------

        public abstract void Write(Args data, PropertyName key, Args args);

        /// <summary>
        /// Makes this a constant with the given value, usually the parameter's default.
        /// </summary>
        public abstract void SetConstant(VariableValueBase value);

        // STATIC METHODS: ------------------------------------------------------------------------

        public static bool Supports(Type valueType)
        {
            return valueType != null && FACTORIES.ContainsKey(valueType);
        }

        /// <summary>
        /// Creates the value for a parameter, set to the parameter's default.
        /// </summary>
        public static MessageValue Create(MessageParameter parameter)
        {
            Type valueType = parameter?.ValueType;
            if (valueType == null) return null;
            if (!FACTORIES.TryGetValue(valueType, out Func<MessageValue> factory)) return null;

            MessageValue value = factory.Invoke();
            value.m_Id = parameter.Id;
            value.SetConstant(parameter.Default);

            return value;
        }

        internal static bool TryWriteObject(Args data, MessageParameter parameter, object value)
        {
            Type valueType = parameter.ValueType;
            if (valueType == null) return false;

            return WRITERS.TryGetValue(valueType, out Writer writer) &&
                   writer.Invoke(data, parameter.Key, value);
        }

        /// <summary>
        /// Copies the values of the message's parameters from one run's data into another's,
        /// and leaves everything else there as it is.
        /// </summary>
        internal static void CopyValues(Message message, Args from, Args to)
        {
            if (message == null || from == null || to == null) return;

            for (int i = 0; i < message.ParameterCount; ++i)
            {
                MessageParameter parameter = message.GetParameter(i);
                Type valueType = parameter?.ValueType;

                if (valueType == null) continue;
                if (COPIERS.TryGetValue(valueType, out Copier copier)) copier.Invoke(from, to, parameter.Key);
            }
        }

        // PRIVATE METHODS: -----------------------------------------------------------------------

        private static void Copy<T>(Args from, Args to, PropertyName key)
        {
            if (from.TryGetParameter(key, out T value)) to.SetParameter(key, value);
        }

        private static bool Write<T>(Args data, PropertyName key, object value)
        {
            if (value is T typed)
            {
                data.SetParameter(key, typed);
                return true;
            }

            if (value != null || typeof(T).IsValueType) return false;

            data.SetParameter(key, default(T));
            return true;
        }

        private static bool WriteNumber(Args data, PropertyName key, object value)
        {
            switch (value)
            {
                case double number: data.SetParameter(key, number); return true;
                case float number: data.SetParameter(key, (double) number); return true;
                case int number: data.SetParameter(key, (double) number); return true;
                case long number: data.SetParameter(key, (double) number); return true;
                default: return false;
            }
        }

        private static bool WriteGameObject(Args data, PropertyName key, object value)
        {
            if (value is Component component)
            {
                data.SetParameter(key, component != null ? component.gameObject : null);
                return true;
            }

            return Write<GameObject>(data, key, value);
        }
    }

    [Serializable]
    public abstract class TMessageValue<T> : MessageValue
    {
        public sealed override Type ValueType => typeof(T);

        protected abstract T Read(Args args);

        public sealed override void Write(Args data, PropertyName key, Args args)
        {
            data.SetParameter(key, this.Read(args));
        }
    }
}
