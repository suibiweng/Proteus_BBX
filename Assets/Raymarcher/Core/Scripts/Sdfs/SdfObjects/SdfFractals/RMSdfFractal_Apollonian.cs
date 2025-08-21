using UnityEngine;

namespace Raymarcher.Objects.Fractals
{
    public sealed class RMSdfFractal_Apollonian : RMSdfObjectBase, IRMExportableSdfObject
    {
        [Range(2f, 0.01f)] public float fractalScale = 0.5f;
        [Range(0.001f, 3)] public float fractalProgression = 1.5f;
        [Range(0, 5)] public float fractalSpread = 1.2f;
        [Range(0, 1)] public float fractalColorPhase = 1f;
        [Space]
        [Range(0.1f, 1f)] public float fractalStepPrecision = 0.25f;
        [SerializeField, Range(2, 12)] private int fractalIterations = 8;

        private const string fractalParams = "fractalParams";
        private const string precision = "fractalStepPrecision";

        [SerializeField, HideInInspector] private int cachedFractalIterations;

#if UNITY_EDITOR

        [UnityEditor.MenuItem(Constants.RMConstants.RM_EDITOR_OBJECT_FRACTALS_PATH + "Apollonian")]
        private static void CreateSdfObjectInEditor() => CreateSDFObject<RMSdfFractal_Apollonian>();

        protected override void OnValidate()
        {
            base.OnValidate();
            if (MappingMaster != null && cachedFractalIterations != fractalIterations)
                MappingMaster.RenderMaster.SetRecompilationRequired(true);
        }

        public override void SdfBufferRecompiled()
        {
            base.SdfBufferRecompiled();
            cachedFractalIterations = fractalIterations;
        }

#endif

        public override string SdfMethodBody =>
            $"float sc = 1.0;\n" +
            $"half colorProgression = 0.0;\n" +
            $"{VARCONST_POSITION} *= {fractalParams}.w;\n" +
            $"for (int i = 0; i < {fractalIterations}; i++)\n" +
            "{\n" +
            $"    {VARCONST_POSITION} = -1.0 + 2.0 * frac(0.5 * {VARCONST_POSITION} + 0.5);\n" +
            $"    float r2 = dot({VARCONST_POSITION}, {VARCONST_POSITION});\n" +
            $"    colorProgression += lerp(1.0f - colorProgression, cos(i * 0.5) * r2, {fractalParams}.z);\n" +
            $"    float k = {fractalParams}.x / r2;\n" +
            $"    {VARCONST_POSITION} *= k;\n" +
            $"    {VARCONST_POSITION}.x *= {fractalParams}.y;\n" +
            $"    sc *= k;\n" +
            "}\n" + 
            $"{VARCONST_COLOR}" + 
            (RenderMaster.RenderingData.CompiledRenderType == RendererData.RMCoreRenderMasterRenderingData.RenderTypeOptions.Quality ? " +=" : " *=")
            + " colorProgression;\n" +
            $"{VARCONST_RESULT} = ({precision} * abs({VARCONST_POSITION}.y) / sc) / {fractalParams}.w;";

        public override string SdfMethodName => "GetApollonianFractalSdfIter" + fractalIterations.ToString();

        public override ISDFEntity.SDFUniformField[] SdfUniformFields => 
            new ISDFEntity.SDFUniformField[2]
            {
                new ISDFEntity.SDFUniformField(fractalParams, ISDFEntity.SDFUniformType.Float4),
                new ISDFEntity.SDFUniformField(precision, ISDFEntity.SDFUniformType.Float)
            };

        private Vector4 PackedData0 => new Vector4(fractalProgression, fractalSpread, fractalColorPhase, fractalScale);

        public override void PushSdfEntityToShader(in Material raymarcherSceneMaterial, in string iterationIndex)
        {
            raymarcherSceneMaterial.SetVector(fractalParams + iterationIndex, PackedData0);
            raymarcherSceneMaterial.SetFloat(precision + iterationIndex, fractalStepPrecision);
        }

        public string ExportableGetUniformValue(in string uniformFieldName)
        {
            switch(uniformFieldName)
            {
                case fractalParams:
                    return PackedData0.Vec4ToShaderString();
                case precision:
                    return fractalStepPrecision.FloatToShaderString();
            }
            return "";
        }
    }
}
