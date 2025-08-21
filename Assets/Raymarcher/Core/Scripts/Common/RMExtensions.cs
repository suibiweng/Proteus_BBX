using UnityEngine;

namespace Raymarcher
{
    public static class RMExtensions
    {
        public static string Vec4ToShaderString(this Vector4 val, bool lowPrecision = true)
            => (lowPrecision ? "half4" : "float4") + val.ToString();
        public static string Vec3ToShaderString(this Vector3 val, bool lowPrecision = true)
            => (lowPrecision ? "half3" : "float3") + val.ToString();
        public static string Vec2ToShaderString(this Vector2 val, bool lowPrecision = true)
            => (lowPrecision ? "half2" : "float2") + val.ToString();
        public static string ColorToShaderString(this Color val, bool lowPrecision = true)
            => (lowPrecision ? "half4" : "float4") + val.ToString().Replace("RGBA", "");
        public static string FloatToShaderString(this float val)
            => val.ToString().Replace(",", ".");
    }
}