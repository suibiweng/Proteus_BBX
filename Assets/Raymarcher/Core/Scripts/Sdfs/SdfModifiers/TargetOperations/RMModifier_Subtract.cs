using UnityEngine;

using Raymarcher.Constants;

namespace Raymarcher.Objects.Modifiers
{
    [System.Serializable]
    [AddComponentMenu(RMConstants.RM_EDITOR_OBJECT_MODIFIERS_PATH + "RM Subtract")]
    public sealed class RMModifier_Subtract : RMObjectModifierBase, IRMExportableSdfObject
    {
        [SerializeField] private RMSdfObjectBase targetSdf;
        [SerializeField, HideInInspector] private RMSdfObjectBase cachedTargetSdf;
        public float subtractSmoothness = 0.25f;
        public bool includeMaterial = true;

        public override string SdfMethodBody =>
@"
#ifdef RAYMARCHER_TYPE_QUALITY
    float sdfB = targetSdf[0].x;
    half3 colorB = targetSdf[0].gba;
    half materialTypeB = targetSdf[1].x;
    half materialInstanceB = targetSdf[1].y;
#elif defined(RAYMARCHER_TYPE_STANDARD)
    float sdfB = targetSdf.x;
    half3 colorB = targetSdf.y;
    half materialTypeB = targetSdf.z;
    half materialInstanceB = targetSdf.w;
#else
    float sdfB = targetSdf.x;
    half3 colorB = targetSdf.y;
#endif
    subtractSmoothness = abs(subtractSmoothness);
// Credits for the original formula: Inigo Quilez
// https://iquilezles.org/articles/distfunctions/
    float h = saturate(0.5 - 0.5 * (sdfB + sdf) / max(EPSILON, subtractSmoothness));
    sdf = lerp(sdfB, -sdf, h ) + subtractSmoothness * h * (1.0 - h);
    color = lerp(colorB, color, h * includeMaterial);
#ifndef RAYMARCHER_TYPE_PERFORMANT
    materialType = lerp(materialTypeB, materialType, h);
    materialInstance = lerp(materialInstanceB, materialInstance, h * includeMaterial);
#endif
";

        public override string SdfMethodName => "SubtractionModifier";

        public override ISDFEntity.SDFUniformField[] SdfUniformFields => new ISDFEntity.SDFUniformField[3]
        {
            new ISDFEntity.SDFUniformField(targetSdf == null ? "1" : targetSdf.GetMyIdentifierFromMappingMaster(), ISDFEntity.SDFUniformType.DefineByRenderType, true, nameof(targetSdf), true),
            new ISDFEntity.SDFUniformField(nameof(subtractSmoothness), ISDFEntity.SDFUniformType.Float),
            new ISDFEntity.SDFUniformField(nameof(includeMaterial), ISDFEntity.SDFUniformType.Float)
        };

        public override InlineMode ModifierInlineMode() => InlineMode.PostSdfBuffer;

        public override void PushSdfEntityToShader(in Material raymarcherSceneMaterial, in string iterationIndex)
        {
            raymarcherSceneMaterial.SetFloat(nameof(subtractSmoothness) + iterationIndex, subtractSmoothness);
            raymarcherSceneMaterial.SetFloat(nameof(includeMaterial) + iterationIndex, includeMaterial ? 1 : 0);
        }

        public string ExportableGetUniformValue(in string uniformFieldName)
        {
            switch (uniformFieldName)
            {
                case nameof(subtractSmoothness):
                    return subtractSmoothness.FloatToShaderString();
                case nameof(includeMaterial):
                    return (includeMaterial ? 1 : 0).ToString();
            }
            return "";
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            if (cachedTargetSdf != targetSdf)
                SdfTarget.RenderMaster.SetRecompilationRequired(true);
            if(targetSdf != null && targetSdf.gameObject == this.gameObject)
            {
                UnityEditor.EditorUtility.DisplayDialog("Warning", "You cannot assign the same SDF object as a target operand!", "OK");
                targetSdf = null;
            }
        }

        public override void SdfBufferRecompiled()
        {
            base.SdfBufferRecompiled();
            cachedTargetSdf = targetSdf;
        }
#endif
    }
}