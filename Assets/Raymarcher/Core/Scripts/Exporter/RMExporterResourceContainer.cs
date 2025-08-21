using System.IO;

using UnityEngine;

using Raymarcher.Constants;

namespace Raymarcher.Exporter
{
    //[CreateAssetMenu(fileName = "Raymarcher Exporter Resource", menuName = RMConstants.RM_EDITOR_ROOT_PATH + "Exporter Resource Object")]
    public sealed class RMExporterResourceContainer : ScriptableObject
    {
        public const string RESOURCE_NAME = "RMExporterResourceObject";

        [field: SerializeField] public TextAsset ShaderTemplate { get; private set; }
        [field: SerializeField] public TextAsset RMLib_Common { get; private set; }
        [field: SerializeField] public TextAsset RMLib_Input { get; private set; }
        [field: SerializeField] public TextAsset RMLib_RayHit { get; private set; }
        [field: SerializeField] public TextAsset RMLib_RenderBase { get; private set; }

#if UNITY_EDITOR
        public string ReadTextAsset(TextAsset textAsset)
        {
            const string ASSETS = "Assets";
            if (textAsset == null)
                return string.Empty;
            string assetPath = UnityEditor.AssetDatabase.GetAssetPath(textAsset);
            string dataPath = Application.dataPath;
            string path = dataPath + assetPath[ASSETS.Length..];
            if (File.Exists(path))
                return File.ReadAllText(path);
            else
                return string.Empty;
        }
#endif
    }
}