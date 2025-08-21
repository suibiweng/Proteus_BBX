using UnityEngine;

using Raymarcher.Constants;

namespace Raymarcher.Objects.Modifiers
{
    [System.Serializable]
    [AddComponentMenu(RMConstants.RM_EDITOR_OBJECT_MODIFIERS_PATH + "RM Noiser")]
    public sealed class RMModifier_Noiser : RMObjectModifierBase, IRMExportableSdfObject
    {
        public float noiseAmountX = 0;
        public float noiseAmountY = 0;
        public float noiseAmountZ = 0;
        public float distanceStart = 0;
        public float distanceSmoothness = 0;
        [Range(0f, 1f)] public float noiseBlend = 0.0f;

        public override string SdfMethodBody =>
@"float l = smoothstep(NoiseDataDist.x - NoiseDataDist.y, NoiseDataDist.x + NoiseDataDist.y, length(_WorldSpaceCameraPos - p));
p.x *= lerp(1, HASH1(p.x) * NoiseData.x, NoiseData.w * l);
p.y *= lerp(1, HASH1(p.y) * NoiseData.y, NoiseData.w * l);
p.z *= lerp(1, HASH1(p.z) * NoiseData.z, NoiseData.w * l);";

        public override string SdfMethodName => "NoiserModifier";

        private const string NOISE_DATA = "NoiseData";
        private const string NOISE_DATA_DIST = "NoiseDataDist";

        public override ISDFEntity.SDFUniformField[] SdfUniformFields =>
            new ISDFEntity.SDFUniformField[2]
            {
                new ISDFEntity.SDFUniformField(NOISE_DATA, ISDFEntity.SDFUniformType.Float4),
                new ISDFEntity.SDFUniformField(NOISE_DATA_DIST, ISDFEntity.SDFUniformType.Float2)
            };

        private Vector4 PackedData0 => new Vector4(noiseAmountX, noiseAmountY, noiseAmountZ, noiseBlend);
        private Vector2 PackedData1 => new Vector2(distanceStart, distanceSmoothness);

        public override void PushSdfEntityToShader(in Material raymarcherSceneMaterial, in string iterationIndex)
        {
            raymarcherSceneMaterial.SetVector(NOISE_DATA + iterationIndex, PackedData0);
            raymarcherSceneMaterial.SetVector(NOISE_DATA_DIST + iterationIndex, PackedData1);
        }

        public override InlineMode ModifierInlineMode() => InlineMode.SdfInstancePosition;

        public string ExportableGetUniformValue(in string uniformFieldName)
        {
            switch(uniformFieldName)
            {
                case NOISE_DATA:
                    return PackedData0.Vec4ToShaderString();
                case NOISE_DATA_DIST:
                    return PackedData1.Vec2ToShaderString();
            }
            return "";
        }
    }
}