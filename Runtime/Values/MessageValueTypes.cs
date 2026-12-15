using System;
using UnityEngine;
using UnityEngine.Audio;
using VisualScript.Runtime;

namespace MessagesVS.Runtime
{
    // One class per type a parameter can have. Each holds the value a Broadcast Message
    // instruction sends for one parameter.

    [Serializable]
    public class MessageValueNumber : TMessageValue<double>
    {
        [SerializeField] private GetNumber m_Value = new GetNumber();

        protected override double Read(Args args) => this.m_Value.Get(args);

        public override void SetConstant(VariableValueBase value)
        {
            this.m_Value = new GetNumber(value.TryConvert<double>());
        }

        public override string ToString() => this.m_Value.ToString();
    }

    [Serializable]
    public class MessageValueString : TMessageValue<string>
    {
        [SerializeField] private GetString m_Value = new GetString();

        protected override string Read(Args args) => this.m_Value.Get(args);

        public override void SetConstant(VariableValueBase value)
        {
            this.m_Value = new GetString(value.TryConvert<string>());
        }

        public override string ToString() => this.m_Value.ToString();
    }

    [Serializable]
    public class MessageValueBool : TMessageValue<bool>
    {
        [SerializeField] private GetBool m_Value = new GetBool();

        protected override bool Read(Args args) => this.m_Value.Get(args);

        public override void SetConstant(VariableValueBase value)
        {
            this.m_Value = new GetBool(value.TryConvert<bool>());
        }

        public override string ToString() => this.m_Value.ToString();
    }

    [Serializable]
    public class MessageValueColor : TMessageValue<Color>
    {
        [SerializeField] private GetColor m_Value = new GetColor();

        protected override Color Read(Args args) => this.m_Value.Get(args);

        public override void SetConstant(VariableValueBase value)
        {
            this.m_Value = new GetColor(value.TryConvert<Color>());
        }

        public override string ToString() => this.m_Value.ToString();
    }

    [Serializable]
    public class MessageValueVector2 : TMessageValue<Vector2>
    {
        [SerializeField] private GetVector2 m_Value = new GetVector2();

        protected override Vector2 Read(Args args) => this.m_Value.Get(args);

        public override void SetConstant(VariableValueBase value)
        {
            this.m_Value = new GetVector2(value.TryConvert<Vector2>());
        }

        public override string ToString() => this.m_Value.ToString();
    }

    [Serializable]
    public class MessageValueVector3 : TMessageValue<Vector3>
    {
        [SerializeField] private GetVector3 m_Value = new GetVector3();

        protected override Vector3 Read(Args args) => this.m_Value.Get(args);

        public override void SetConstant(VariableValueBase value)
        {
            this.m_Value = new GetVector3(value.TryConvert<Vector3>());
        }

        public override string ToString() => this.m_Value.ToString();
    }

    [Serializable]
    public class MessageValueQuaternion : TMessageValue<Quaternion>
    {
        [SerializeField] private GetQuaternion m_Value = new GetQuaternion();

        protected override Quaternion Read(Args args) => this.m_Value.Get(args);

        public override void SetConstant(VariableValueBase value)
        {
            this.m_Value = new GetQuaternion(value.TryConvert<Quaternion>());
        }

        public override string ToString() => this.m_Value.ToString();
    }

    [Serializable]
    public class MessageValueGameObject : TMessageValue<GameObject>
    {
        [SerializeField] private GetGameObject m_Value = new GetGameObject();

        protected override GameObject Read(Args args) => this.m_Value.Get(args);

        public override void SetConstant(VariableValueBase value)
        {
            this.m_Value = new GetGameObject(value.TryConvert<GameObject>());
        }

        public override string ToString() => this.m_Value.ToString();
    }

    [Serializable]
    public class MessageValueSprite : TMessageValue<Sprite>
    {
        [SerializeField] private GetSprite m_Value = new GetSprite();

        protected override Sprite Read(Args args) => this.m_Value.Get(args);

        public override void SetConstant(VariableValueBase value)
        {
            this.m_Value = new GetSprite(value.TryConvert<Sprite>());
        }

        public override string ToString() => this.m_Value.ToString();
    }

    [Serializable]
    public class MessageValueTexture : TMessageValue<Texture>
    {
        [SerializeField] private GetTexture m_Value = new GetTexture();

        protected override Texture Read(Args args) => this.m_Value.Get(args);

        public override void SetConstant(VariableValueBase value)
        {
            this.m_Value = new GetTexture(value.TryConvert<Texture>());
        }

        public override string ToString() => this.m_Value.ToString();
    }

    [Serializable]
    public class MessageValueMaterial : TMessageValue<Material>
    {
        [SerializeField] private GetMaterial m_Value = new GetMaterial();

        protected override Material Read(Args args) => this.m_Value.Get(args);

        public override void SetConstant(VariableValueBase value)
        {
            this.m_Value = new GetMaterial(value.TryConvert<Material>());
        }

        public override string ToString() => this.m_Value.ToString();
    }

    [Serializable]
    public class MessageValueAnimationClip : TMessageValue<AnimationClip>
    {
        [SerializeField] private GetAnimationClip m_Value = new GetAnimationClip();

        protected override AnimationClip Read(Args args) => this.m_Value.Get(args);

        public override void SetConstant(VariableValueBase value)
        {
            this.m_Value = new GetAnimationClip(value.TryConvert<AnimationClip>());
        }

        public override string ToString() => this.m_Value.ToString();
    }

    [Serializable]
    public class MessageValueAudioResource : TMessageValue<AudioResource>
    {
        [SerializeField] private GetAudioResource m_Value = new GetAudioResource();

        protected override AudioResource Read(Args args) => this.m_Value.Get(args);

        public override void SetConstant(VariableValueBase value)
        {
            this.m_Value = new GetAudioResource(value.TryConvert<AudioResource>() as AudioClip);
        }

        public override string ToString() => this.m_Value.ToString();
    }

    [Serializable]
    public class MessageValueScriptableObject : TMessageValue<ScriptableObject>
    {
        [SerializeField] private GetScriptableObject m_Value = new GetScriptableObject();

        protected override ScriptableObject Read(Args args) => this.m_Value.Get(args);

        public override void SetConstant(VariableValueBase value)
        {
            this.m_Value = new GetScriptableObject(value.TryConvert<ScriptableObject>());
        }

        public override string ToString() => this.m_Value.ToString();
    }
}
