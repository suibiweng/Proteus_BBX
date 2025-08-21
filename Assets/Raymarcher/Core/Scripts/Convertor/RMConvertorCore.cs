using System.IO;

using Raymarcher.RendererData;

namespace Raymarcher.Convertor
{
    using static RMConvertorCommon;

    public static class RMConvertorCore
    {
#if UNITY_EDITOR

        private const string EXTENSION_SHADER = ".shader";
        private const string EXTENSION_INCLUDE = ".cginc";
        private const string EXTENSION_META = ".meta";

        private const string baseRaymarcherShaderPatternHead = "RaymarcherRenderer_" + baseRaymarcherShaderHead;
        private const string basePatternCGSTART = "CGPROGRAM";
        private const string basePatternCGEND = "ENDCG";
        private const string basePatternHLSLSTART = "HLSLPROGRAM";
        private const string basePatternHLSLEND = "ENDHLSL";
        private const string basePatternIncludeMacro = "#include";
        private const string basePatternDefPipelineType = "#define RAYMARCHER_PIPELINE";
        private const string basePatternDefRenderType = "#define RAYMARCHER_TYPE";
        private const string basePatternDefLightCount = "#define RAYMARCHER_LIGHT_COUNT #N#";

        public static bool CreateNewRaymarcherInstance(RMRenderMaster renderMaster, string rmSessionName, out string exception)
        {
            string basePath = GetMonoAssetPath(renderMaster, true);
            exception = "";

            try
            {
                // Generated Code
                if(!Directory.Exists(basePath + generatedCodeMainPath))
                    Directory.CreateDirectory(basePath + generatedCodeMainPath);
                // Render Masters
                if (!Directory.Exists(basePath + generatedCodeRenderMastersDirPath))
                    Directory.CreateDirectory(basePath + generatedCodeRenderMastersDirPath);
                // Sdf Object Buffers
                if (!Directory.Exists(basePath + generatedCodeSdfBufferDirPath))
                    Directory.CreateDirectory(basePath + generatedCodeSdfBufferDirPath);
                // Material Buffers
                if (!Directory.Exists(basePath + generatedCodeMaterialsDirPath))
                    Directory.CreateDirectory(basePath + generatedCodeMaterialsDirPath);

                // Shader Master
                string path = basePath + generatedCodeRenderMastersDirPath + baseRaymarcherShaderPatternHead.Replace(baseRaymarcherShaderHead, rmSessionName) + EXTENSION_SHADER;
                if (!File.Exists(path))
                    File.Create(path).Dispose();

                RefreshExistingRaymarcherInstance(renderMaster, rmSessionName);

                // Sdf Buffer
                path = basePath + generatedCodeSdfBufferPath + rmSessionName + EXTENSION_INCLUDE;
                if (!File.Exists(path))
                    File.Create(path).Dispose();

                // Materials
                path = basePath + generatedCodeMaterialsPath + rmSessionName + EXTENSION_INCLUDE;
                if (!File.Exists(path))
                    File.Create(path).Dispose();

                return true;
            }
            catch (IOException e)
            {
                exception = e.Message;
                return false;
            }
        }

        public static void RemoveExistingRaymarcherInstance(RMRenderMaster renderMaster, string rmSessionName)
        {
            string fullCorePath = GetMonoAssetPath(renderMaster, true);

            try
            {
                // Shader Master
                DeleteFile(fullCorePath + generatedCodeRenderMastersDirPath + baseRaymarcherShaderPatternHead.Replace(baseRaymarcherShaderHead, rmSessionName), false);
                // Sdf Buffer
                DeleteFile(fullCorePath + generatedCodeSdfBufferPath + rmSessionName, true);
                // Materials
                DeleteFile(fullCorePath + generatedCodeMaterialsPath + rmSessionName, true);

                static void DeleteFile(string pathWithoutExtension, bool isInclude)
                {
                    string mainExtension = isInclude ? EXTENSION_INCLUDE : EXTENSION_SHADER;
                    string p = pathWithoutExtension + mainExtension;
                    if (File.Exists(p))
                        File.Delete(p);
                    p += EXTENSION_META;
                    if (File.Exists(p))
                        File.Delete(p);
                }
            }
            catch (IOException e)
            {
                RMDebug.Debug(typeof(RMConvertorCore), "Couldn't remove the current raymarcher instance. Exception: " + e.Message);
                return;
            }
        }

        public static void RefreshExistingRaymarcherInstance(RMRenderMaster renderMaster, string rmSessionName)
        {
            string basePath = GetMonoAssetPath(renderMaster, true);
            string generatedShadersPath = basePath + generatedCodeRenderMastersDirPath;
            string basePatternShaderFile = generatedShadersPath + baseRaymarcherShaderPatternHead.Replace(baseRaymarcherShaderHead, rmSessionName) + EXTENSION_SHADER;

            string[] basePatternContentLines = File.ReadAllLines(basePath + renderMasterTemplateSource);

            FileStream fstream = new FileStream(basePatternShaderFile, FileMode.Create);
            StreamWriter fwriter = new StreamWriter(fstream);

            for (int i = 0; i < basePatternContentLines.Length; i++)
            {
                string currentLine = basePatternContentLines[i];

                if (i == 0)
                {
                    fwriter.WriteLine(currentLine.Replace(baseRaymarcherShaderHead, rmSessionName));
                    continue;
                }

                currentLine = SyncGenericRaymarcherInstanceLine(currentLine, renderMaster);

                if (currentLine.Contains(basePatternIncludeMacro))
                    currentLine = currentLine.Replace("\\", sep).Replace("/", sep);

                if (currentLine.Contains(basePatternSdfObjectBufferInclude))
                    currentLine = currentLine.Replace(baseRaymarcherShaderHead, rmSessionName);
                if (currentLine.Contains(basePatternMaterialBufferInclude))
                    currentLine = currentLine.Replace(baseRaymarcherShaderHead, rmSessionName);

                if (currentLine.Contains(basePatternDefLightCount))
                {
                    if (renderMaster.MasterLights.UseAdditionalLights && renderMaster.MasterLights.AdditionalLightsCollection.Count > 0)
                        currentLine = currentLine.Replace("#N#", (renderMaster.MasterLights.AdditionalLightsCollection.Count * 3).ToString());
                    else
                        currentLine = "// No additional lights detected. RAYMARCHER_LIGHT_COUNT has been removed";
                }

                fwriter.WriteLine(currentLine);
            }

            fwriter.Dispose();
            fstream.Dispose();
        }

        public static string SyncGenericRaymarcherInstanceLine(string currentLine, RMRenderMaster renderMaster)
        {
            string currentLineTrim = currentLine.TrimStart().TrimEnd();

            switch(currentLineTrim)
            {
                case basePatternCGSTART:
                    if(renderMaster.CompiledTargetPipeline != RMRenderMaster.TargetPipeline.BuiltIn)
                        currentLine = currentLine.Replace(basePatternCGSTART, basePatternHLSLSTART);
                    break;

                case basePatternCGEND:
                    if (renderMaster.CompiledTargetPipeline != RMRenderMaster.TargetPipeline.BuiltIn)
                        currentLine = currentLine.Replace(basePatternCGEND, basePatternHLSLEND);
                    break;

                case basePatternDefRenderType:
                    switch (renderMaster.RenderingData.CompiledRenderType)
                    {
                        case RMCoreRenderMasterRenderingData.RenderTypeOptions.Quality:
                            currentLine += "_QUALITY";
                            break;

                        case RMCoreRenderMasterRenderingData.RenderTypeOptions.Standard:
                            currentLine += "_STANDARD";
                            break;

                        case RMCoreRenderMasterRenderingData.RenderTypeOptions.Performant:
                            currentLine += "_PERFORMANT";
                            break;
                    }
                    break;

                case basePatternDefPipelineType:
                    switch (renderMaster.CompiledTargetPipeline)
                    {
                        case RMRenderMaster.TargetPipeline.BuiltIn:
                            currentLine += "_BUILTIN";
                            break;

                        case RMRenderMaster.TargetPipeline.URP:
                            currentLine += "_URP";
                            break;

                        case RMRenderMaster.TargetPipeline.HDRP:
                            currentLine += "_HDRP";
                            break;
                    }
                    break;
            }

            return currentLine;
        }

        public static void SelectExistingRaymarcherInstanceShaderInProject(RMRenderMaster renderMaster, string rmSessionName)
        {
            string basePath = GetMonoAssetPath(renderMaster, true, true);
            string path = basePath + generatedCodeRenderMastersDirPath 
                + baseRaymarcherShaderPatternHead.Replace(baseRaymarcherShaderHead, rmSessionName) + EXTENSION_SHADER;

            if (File.Exists(path))
            {
                var obj = UnityEditor.AssetDatabase.LoadMainAssetAtPath(path);
                if (obj != null)
                    UnityEditor.EditorGUIUtility.PingObject(obj);
            }
        }
#endif
    }
}