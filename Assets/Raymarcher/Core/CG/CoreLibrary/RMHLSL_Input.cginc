#ifndef INCLUDE_RM_INPUT
#define INCLUDE_RM_INPUT

#pragma shader_feature_fragment RAYMARCHER_DEBUG_ITERCASCADES
#ifdef RAYMARCHER_DEBUG_ITERCASCADES
	uniform float4 RaymarcherDebugIterCascades_l0;
	uniform float4 RaymarcherDebugIterCascades_l1;
	uniform float3 RaymarcherDebugIterCascades_l2;
#endif

#pragma shader_feature_fragment RAYMARCHER_DISTANCE_FOG_BACKGROUND
#pragma shader_feature_fragment RAYMARCHER_COLOR_SPACE_GAMMA
#pragma shader_feature_fragment RAYMARCHER_DISTANCE_LOD
#pragma shader_feature_fragment RAYMARCHER_EXPOSE_FRAME_RESOURCES

#ifdef RAYMARCHER_PIPELINE_BUILTIN
	#include "UnityCG.cginc"
#elif defined(RAYMARCHER_PIPELINE_URP)
	#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
	#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
	#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
	#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
#else // RAYMARCHER HDRP
	#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
	#include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
	#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
#endif

#ifdef RAYMARCHER_PIPELINE_HDRP
	float4 ComputeScreenPos4(float4 csPosition)
	{
		float4 o = csPosition * 0.5f;
		o.xy = float2(o.x, o.y) + o.w;
		o.zw = csPosition.zw;
		return o;
	}
#endif

// Raymarcher Shared Properties

#ifndef RAYMARCHER_TYPE_QUALITY
	uniform half RaymarcherGlobalHueSpectrumOffset;
	uniform half RaymarcherGlobalHueSaturation;
#endif

#ifdef RAYMARCHER_PIPELINE_BUILTIN
	uniform sampler2D RaymarcherGrabSceneColor;
	uniform sampler2D _CameraDepthTexture;
#endif

// Raymarcher Essential Rendering Data

uniform half RaymarcherMaxRenderDistance;
uniform half RaymarcherRenderStepMulti;
uniform float RaymarcherRenderQuality;

#ifdef RAYMARCHER_DISTANCE_LOD
	uniform half RaymarcherDistanceLodStart;
	uniform half RaymarcherDistanceLodEnd;
	uniform half RaymarcherDistanceLodStep;
#endif

uniform half RaymarcherSceneDepthSmoothness;

uniform half RaymarcherGlobalSdfObjectSmoothness;
uniform half RaymarcherSceneGeometrySmoothness;

uniform half4 RaymarcherRendererColorTint;
uniform half RaymarcherRendererExposure;

uniform half RaymarcherDistanceFogDistance;
uniform half RaymarcherDistanceFogSmoothness;
uniform float4 RaymarcherDistanceFogColor;

uniform half RaymarcherPixelationSize;

#ifdef RAYMARCHER_TYPE_QUALITY
	uniform Texture2DArray RaymarcherSamplerPackTextures;
	uniform SamplerState sampler_RaymarcherSamplerPackTextures;
#endif

// Raymarcher Global Lighting Data

uniform half3 RaymarcherDirectionalLightDir;
uniform half4 RaymarcherDirectionalLightColor; // rgb = color, a = intensity
#if defined(RAYMARCHER_ADDITIONAL_LIGHTS) && defined(RAYMARCHER_LIGHT_COUNT)
	uniform half4 RaymarcherAddLightsData[RAYMARCHER_LIGHT_COUNT];
	// half4 l0 = RaymarcherAddLightsData[i];		// xyz = light position, w = light intensity
	// half4 l1 = RaymarcherAddLightsData[i + 1];	// rgb = light color, w = light range
	// half4 l2 = RaymarcherAddLightsData[i + 2];	// x = light shadow intensity, y = light shadow attenuation offset
#endif

// Raymarcher Data Containers

struct Attributes
{
	float3 vertexOS : POSITION;	// Vertex local position (Object Space)
	float2 uv : TEXCOORD0;		// Uv 0-1
};

struct Ray
{
	float3 o;			// Ray origin (World Space)
	float3 d;			// Ray direction
	half3 nd;			// Ray normalized direction
	float3 p;			// Ray hit world position / ray relative position
	float l;			// Ray length
	float sceneDepth;	// Scene depth (Geometry)
	float2 uv;			// Computed screen uv
	half rc;			// Count of ray iterations
};

struct Varyings
{
	float4 vertexCS : SV_POSITION;	// Vertex clip position (Clip Space)
	float3 vertexOS : TEXCOORD0;	// Vertex local position (Object Space)
	Ray ray : TEXCOORD1;			// Ray data container
};

#ifdef RAYMARCHER_EXPOSE_FRAME_RESOURCES
	struct FrameResources
	{
		float4 frameColor : SV_Target0;
		float4 frameDepth : SV_Target1;
	};
#endif

#endif