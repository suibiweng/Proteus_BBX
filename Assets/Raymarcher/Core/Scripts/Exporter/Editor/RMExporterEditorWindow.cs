using System.IO;
using System.Collections.Generic;

using UnityEngine;
using UnityEditor;

using Raymarcher.Convertor;
using Raymarcher.Constants;

namespace Raymarcher.Exporter
{
    using static RMConstants.CommonRendererFeatures;
    using static RMConstants.CommonRendererProperties;

    public sealed class RMExporterEditorWindow : EditorWindow
    {
        private RMRenderMaster renderMaster;
        private RMExporterResourceContainer resourceContainer;
        private string shaderName;
        private string shaderPath;
        private bool shaderPathDefault = true;

        private const string VERSION = "ALPHA 1.0.0";

        [MenuItem("Window/Raymarcher/Shader Exporter")]
        private static void InitWindow()
        {
            RMExporterEditorWindow win = GetWindow<RMExporterEditorWindow>();
            win.minSize = new Vector2(300, 200);
            win.maxSize = new Vector2(301, 201);
            win.titleContent.text = "RM Shader Exporter";

            win.resourceContainer = Resources.Load<RMExporterResourceContainer>(RMExporterResourceContainer.RESOURCE_NAME);
            win.renderMaster = FindObjectOfType<RMRenderMaster>();
            if (win.renderMaster != null)
                win.shaderName = win.renderMaster.RegisteredSessionName;
            win.shaderPath = "Matej Vanco/RaymarcherExports/MyWonderfulShader";

            win.Show();
        }

        private void OnGUI()
        {
            if(resourceContainer == null)
            {
                EditorGUILayout.HelpBox($"Resource container '{RMExporterResourceContainer.RESOURCE_NAME}' could not be loaded from the Resources folder!", MessageType.Error);
                return;
            }
            if(renderMaster == null)
            {
                EditorGUILayout.HelpBox($"There is no Raymarcher session in the scene", MessageType.Error);
                return;
            }
            if(renderMaster.RenderingData.CompiledRenderType != RendererData.RMCoreRenderMasterRenderingData.RenderTypeOptions.Performant
                || renderMaster.UnpackDataContainer == false)
            {
                EditorGUILayout.HelpBox($"Current Raymarcher shader exporter supports Performant Render Type only and unpacked data containers (Mobile/MobileVR/WebGL target platforms only)", MessageType.Warning);
                return;
            }

            EditorGUILayout.HelpBox("Raymarcher Unity Shader Exporter version " + VERSION, MessageType.None);
            EditorGUILayout.HelpBox("Please note: the Raymarcher renderer and all related tools and toolsets remain licensed under Unity Asset Store terms.The Raymarcher renderer is not open-source, and unauthorized distribution or use outside the terms of its license may result in legal action and financial penalties.", MessageType.None);

            shaderName = EditorGUILayout.TextField("Shader Name", shaderName);
            shaderPathDefault = EditorGUILayout.Toggle("Default Shader Path", shaderPathDefault);
            if(shaderPathDefault == false)
                shaderPath = EditorGUILayout.TextField("Shader Path", shaderPath);

            if (GUILayout.Button("Export To Unity Shader File") && EditorUtility.DisplayDialog("Double Check", "Are you sure to export the current Raymarcher session to a single shader file? Please make sure you have read terms of use and the copyright claim.", "Yes", "No"))
            {
                if (string.IsNullOrEmpty(shaderName) || shaderName.Length < 3)
                {
                    EditorUtility.DisplayDialog("Error", "Shader name cannot be empty or shorter than 3 characters", "OK");
                    return;
                }
                if (shaderPathDefault == false && string.IsNullOrEmpty(shaderPath))
                {
                    EditorUtility.DisplayDialog("Error", "Shader path cannot be empty!", "OK");
                    return;
                }

                string directory = EditorUtility.SaveFolderPanel("Select a folder to export the shader", Application.dataPath, "");
                if (string.IsNullOrEmpty(directory) == false)
                {
                    Export(directory);
                    this.Close();
                }
            }
        }

        private const string SHADER_TEMPLATE_PATH = "Matej Vanco/RaymarcherExports/RMShaderExport_SESSION_NAME";
        private const string SHADER_TEMPLATE_SESSION = "SESSION_NAME";
        private const string SHADER_TEMPLATE_EXPORTER_VERSION = "// RMExporter version";
        private const string SHADER_TEMPLATE_SHADER_START = "// Shader starts here";
        private const string SHADER_TEMPLATE_BASE_PROPS_MACRO = "#define RAYMARCHER_TYPE";
        private const string SHADER_TEMPLATE_GENERIC_INLINE_START = "// ----- GENERIC INLINE CODE START -----";
        private const string SHADER_TEMPLATE_GENERIC_INLINE_END = "// ----- GENERIC INLINE CODE END -----";
        private const string SHADER_TEMPLATE_INLINE__RM_INPUT = "// RM INPUT LIB";
        private const string SHADER_TEMPLATE_INLINE__RM_COMMON = "// RM COMMON UTILS LIB";
        private const string SHADER_TEMPLATE_INLINE__RM_OBJ_BUFFER = "// RM TARGET OBJECT BUFFER CONSTRAINED";
        private const string SHADER_TEMPLATE_INLINE__RM_RAY_HIT_LOOP = "// RM RAY-HIT LOOP";
        private const string SHADER_TEMPLATE_INLINE__RM_MAT_BUFFER = "// RM TARGET MATERIAL BUFFER CONSTRAINED";
        private const string SHADER_TEMPLATE_INLINE__RM_RENDER_BASE = "// RM RENDER BASE";

        private enum ExportStage { ShaderPath, RMBaseProperties, RMBaseDefinitions, RMBaseFeatureKeywords, RMInsertions, Finisher };

        private void Export(string directory)
        {
            List<string> templateContent = new List<string>(resourceContainer.ShaderTemplate.text.Split(System.Environment.NewLine));
            List<string> shaderContent = new List<string>();
            ExportStage exportStage = ExportStage.ShaderPath;

            for (int i = 0; i < templateContent.Count; i++)
            {
                string line = templateContent[i];
                
                switch(exportStage)
                {
                    case ExportStage.ShaderPath:
                        {
                            if(line.Contains(SHADER_TEMPLATE_PATH))
                            {
                                line = shaderPathDefault
                                    ? line.Replace(SHADER_TEMPLATE_SESSION, renderMaster.RegisteredSessionName)
                                    : line.Replace(SHADER_TEMPLATE_PATH, shaderPath);

                                exportStage = ExportStage.RMBaseProperties;
                            }
                        }
                        break;


                    case ExportStage.RMBaseProperties:
                        {
                            string lineTrim = line.TrimStart();
                            string lineProp = lineTrim.Contains("(") ? lineTrim[..lineTrim.IndexOf('(')] : "";

                            var rData = renderMaster.RenderingData;
                            var lData = renderMaster.MasterLights;

                            if (line.Contains(SHADER_TEMPLATE_EXPORTER_VERSION))
                                line += " " + VERSION;

                            switch(lineProp)
                            {
                                case GlobalHueSpectrumOffset:
                                    line += rData.rendererGlobalHueSpectrumOffset.FloatToShaderString();
                                    break;
                                case GlobalHueSaturation:
                                    line += rData.rendererGlobalHueSaturation.FloatToShaderString();
                                    break;
                                case RendererColorTint:
                                    line += rData.rendererColorTint.ToString().Replace("RGBA", "");
                                    break;
                                case RendererExposure:
                                    line += rData.rendererExposure.FloatToShaderString();
                                    break;
                                case MaxRenderDistance:
                                    line += rData.maximumRenderDistance.FloatToShaderString();
                                    break;
                                case RenderStepMultiplier:
                                    line += rData.renderStepMultiplier.FloatToShaderString();
                                    break;
                                case RenderPrecision:
                                    line += rData.renderPrecision.FloatToShaderString();
                                    break;
                                case SceneDepthSmoothness:
                                    line += rData.sceneDepthSmoothness.FloatToShaderString();
                                    break;
                                case GlobalSdfObjectSmoothness:
                                    line += rData.globalSdfObjectSmoothness.FloatToShaderString();
                                    break;
                                case SceneGeometrySmoothness:
                                    line += rData.sceneGeometrySmoothness.FloatToShaderString();
                                    break;
                                case DirectionalLightDirection:
                                    if (lData.UseMainDirectionalLight && lData.mainDirectionalLight != null)
                                    {
                                        Vector4 dir = lData.mainDirectionalLight.transform.forward;
                                        line += dir.ToString();
                                    }
                                    else
                                        line = "(0, 0, 0, 0)";
                                    break;
                                case DirectionalLightColor:
                                    if (lData.UseMainDirectionalLight && lData.mainDirectionalLight != null)
                                    {
                                        Color mainLightCol = lData.mainDirectionalLight.color;
                                        mainLightCol.a = lData.mainDirectionalLight.intensity * lData.mainDirectionalLightDamping;
                                        line += mainLightCol.ToString().Replace("RGBA", "");
                                    }
                                    else
                                        line = "(0, 0, 0, 0)";
                                    break;
                            }

                            if (line.Contains(SHADER_TEMPLATE_SHADER_START))
                                exportStage = ExportStage.RMBaseDefinitions;
                        }
                        break;


                    case ExportStage.RMBaseDefinitions:
                        {
                            if (line.Contains(SHADER_TEMPLATE_BASE_PROPS_MACRO))
                                exportStage = ExportStage.RMBaseFeatureKeywords;
                            line = RMConvertorCore.SyncGenericRaymarcherInstanceLine(line, renderMaster);
                        }
                        break;



                    case ExportStage.RMBaseFeatureKeywords:
                        {
                            if (line.Contains(SHADER_TEMPLATE_GENERIC_INLINE_START))
                                exportStage = ExportStage.RMInsertions;

                            string lineTri = line.TrimStart().TrimEnd();
                            string lineTriNoDef = lineTri.Replace("#define ", "");
                            var rData = renderMaster.RenderingData;
                            var lData = renderMaster.MasterLights;

                            switch (lineTriNoDef)
                            {
                                case RAYMARCHER_ITERATIONS:
                                    line = line.TrimEnd() + rData.RenderIterations.ToString();
                                    break;
                                case RAYMARCHER_MAIN_LIGHT:
                                    line = lData.UseMainDirectionalLight && lData.mainDirectionalLight != null ? line : string.Empty;
                                    break;
                                case RAYMARCHER_SCENE_DEPTH:
                                    line = rData.UseSceneDepth ? line : string.Empty;
                                    break;
                                case RAYMARCHER_SMOOTH_BLEND:
                                    line = rData.UseSdfSmoothBlend ? line : string.Empty;
                                    break;
                                case RAYMARCHER_REACT_GEOMETRY:
                                    line = rData.ReactWithSceneGeometry ? line : string.Empty;
                                    break;
                                case RAYMARCHER_DISTANCE_FOG:
                                    line = rData.UseDistanceFog ? line : string.Empty;
                                    break;
                                case RAYMARCHER_PIXELATION:
                                    line = rData.UsePixelation ? line : string.Empty;
                                    break;
                                case RAYMARCHER_COLOR_SPACE_GAMMA:
                                    line = rData.CurrentRenderColorSpace == RendererData.RMCoreRenderMasterRenderingData.RenderColorSpace.Gamma ? line : string.Empty;
                                    break;
                            }
                        }
                        break;



                    case ExportStage.RMInsertions:
                        {
                            if (line.Contains(SHADER_TEMPLATE_GENERIC_INLINE_END))
                                exportStage = ExportStage.Finisher;

                            string lineTri = line.TrimStart().TrimEnd();
                            switch(lineTri)
                            {
                                case SHADER_TEMPLATE_INLINE__RM_INPUT:
                                    shaderContent.Add(line);
                                    shaderContent.AddRange(resourceContainer.ReadTextAsset(resourceContainer.RMLib_Input).Split(System.Environment.NewLine));
                                    line = "";
                                    break;
                                case SHADER_TEMPLATE_INLINE__RM_COMMON:
                                    shaderContent.Add(line);
                                    shaderContent.AddRange(resourceContainer.ReadTextAsset(resourceContainer.RMLib_Common).Split(System.Environment.NewLine));
                                    line = "";
                                    break;
                                case SHADER_TEMPLATE_INLINE__RM_OBJ_BUFFER:
                                    shaderContent.Add(line);
                                    var result = RMConvertorSdfObjectBuffer.ConvertInstanceSdfObjectBuffer(renderMaster.MappingMaster, RMConvertorCommon.CONVENTOR_MODE.EXPORT_CONSTANT);
                                    if(result == null || result.Length == 0)
                                        throw new System.NullReferenceException("Export terminated");
                                    shaderContent.AddRange(result.ToString().Split(System.Environment.NewLine));
                                    line = "";
                                    break;
                                case SHADER_TEMPLATE_INLINE__RM_RAY_HIT_LOOP:
                                    shaderContent.Add(line);
                                    shaderContent.AddRange(resourceContainer.ReadTextAsset(resourceContainer.RMLib_RayHit).Split(System.Environment.NewLine));
                                    line = "";
                                    break;
                                case SHADER_TEMPLATE_INLINE__RM_MAT_BUFFER:
                                    result = RMConvertorMaterialBuffer.ConvertInstanceMaterialBuffer(renderMaster, RMConvertorCommon.CONVENTOR_MODE.EXPORT_CONSTANT);
                                    if (result == null || result.Length == 0)
                                        throw new System.NullReferenceException("Export terminated");
                                    shaderContent.AddRange(result.ToString().Split(System.Environment.NewLine));
                                    line = "";
                                    break;
                                case SHADER_TEMPLATE_INLINE__RM_RENDER_BASE:
                                    shaderContent.Add(line);
                                    shaderContent.AddRange(resourceContainer.ReadTextAsset(resourceContainer.RMLib_RenderBase).Split(System.Environment.NewLine));
                                    line = "";
                                    break;
                            }
                        }
                        break;

                    case ExportStage.Finisher:
                        line = RMConvertorCore.SyncGenericRaymarcherInstanceLine(line, renderMaster);
                        break;
                }

                shaderContent.Add(line);
            }

            try
            {
                string shaderFile = "/" + shaderName + ".shader";
                File.WriteAllLines(directory + shaderFile, shaderContent);
                AssetDatabase.Refresh();
            }
            catch
            {
                EditorUtility.DisplayDialog("Error", "An error occured while exporting a shader", "OK");
            }
        }
    }
}