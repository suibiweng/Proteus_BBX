using UnityEngine;

using Raymarcher.Constants;

namespace Raymarcher.Objects.Modifiers
{
    [System.Serializable]
    [AddComponentMenu(RMConstants.RM_EDITOR_OBJECT_MODIFIERS_PATH + "RM Mirror Repeat")]
    public sealed class RMModifier_MirrorRepeat : RMObjectModifierBase, IRMExportableSdfObject
    {
        [Space]
        [SerializeField] private bool repeatMirrorX = true;
        [SerializeField] private bool repeatMirrorY = false;
        [SerializeField] private bool repeatMirrorZ = true;
        public float uniformSpacing = 4;

        [SerializeField, HideInInspector] private bool repeatMirrorXCached = true;
        [SerializeField, HideInInspector] private bool repeatMirrorYCached = false;
        [SerializeField, HideInInspector] private bool repeatMirrorZCached = true;

        private const string PARAM = nameof(uniformSpacing);

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            if(repeatMirrorX != repeatMirrorXCached)
                SdfTarget.MappingMaster.RenderMaster.SetRecompilationRequired(true);
            if (repeatMirrorY != repeatMirrorYCached)
                SdfTarget.MappingMaster.RenderMaster.SetRecompilationRequired(true);
            if (repeatMirrorZ != repeatMirrorZCached)
                SdfTarget.MappingMaster.RenderMaster.SetRecompilationRequired(true);
        }

        protected override void Awake()
        {
            base.Awake();
            if (TryGetComponent(out Volumes.RMSdf_VolumeBoxBase volume))
                uniformSpacing = volume.volumeSize * 2;
        }

        public override void SdfBufferRecompiled()
        {
            base.SdfBufferRecompiled();

            repeatMirrorXCached = repeatMirrorX;
            repeatMirrorYCached = repeatMirrorY;
            repeatMirrorZCached = repeatMirrorZ;
        }
#endif
        private string GetBodyFormula(string axis) => 
            $"pabs = abs({VARCONST_POSITION}.{axis} + sp);\n" +
            $"segment = floor(pabs / {PARAM});\n" +
            $"{VARCONST_POSITION}.{axis} = fmod(pabs, {PARAM}) - sp;\n" +
            $"{VARCONST_POSITION}.{axis} *= sign(1.0f - 2.0f * fmod(segment, 2.0f));\n";

        public override string SdfMethodBody =>
            $"float sp = {PARAM} * 0.5;\nfloat pabs = 0; float segment = 0;\n" +
            $"{(repeatMirrorX ? GetBodyFormula("x") : "")}" +
            $"{(repeatMirrorY ? GetBodyFormula("y") : "")}" +
            $"{(repeatMirrorZ ? GetBodyFormula("z") : "")}";

        public override string SdfMethodName => "MirrorRepeatModifier";

        public override ISDFEntity.SDFUniformField[] SdfUniformFields => new ISDFEntity.SDFUniformField[]
        {
            new ISDFEntity.SDFUniformField(PARAM, ISDFEntity.SDFUniformType.Float)
        };

        public override InlineMode ModifierInlineMode() => InlineMode.SdfInstancePosition;

        public override void PushSdfEntityToShader(in Material raymarcherSceneMaterial, in string iterationIndex)
        {
            raymarcherSceneMaterial.SetFloat(PARAM + iterationIndex, uniformSpacing);
        }

        public string ExportableGetUniformValue(in string uniformFieldName)
        {
            return uniformSpacing.FloatToShaderString();
        }
    }
}