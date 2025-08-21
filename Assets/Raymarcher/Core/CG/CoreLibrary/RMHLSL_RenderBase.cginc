#ifndef INCLUDE_RM_RENDER_BASE
#pragma exclude_renderers gles
#define INCLUDE_RM_RENDER_BASE

half4 RM_RenderBase(inout Varyings i)
{
#ifndef RAYMARCHER_SMOOTH_BLEND
	RaymarcherGlobalSdfObjectSmoothness = 0;
#endif

	half4 pixelColor = half4(0, 0, 0, 1);

#ifdef RAYMARCHER_TYPE_QUALITY
	float2x4 sdfData = 0.0;		// [0]: x = sdf, rgb = color. [1]: x = materialType, y = materialInstance, zw = unused
#elif defined(RAYMARCHER_TYPE_STANDARD)
	float4 sdfData = 0.0;		// x = sdf, y = hue, z = materialType, w = materialInstance
#else // PERFORMANT
	half2 sdfData = 0.0;		// x = sdf, y = hue
#endif

	if (RaymarchIntersection(i.ray, sdfData))
	{
#ifdef RAYMARCHER_DEBUG_ITERCASCADES
		if (i.ray.rc < RaymarcherDebugIterCascades_l0.w)
			return half4(RaymarcherDebugIterCascades_l0.rgb, 1);
		else if (i.ray.rc < RaymarcherDebugIterCascades_l1.w)
			return half4(RaymarcherDebugIterCascades_l1.rgb, 1);
		else
			return half4(RaymarcherDebugIterCascades_l2.rgb, 1);
#endif

		static const half3 DEFCOL = half3(.5, .5, .5);
		static const half3 DEFRED = half3(1, 0, 0);

#ifdef RAYMARCHER_TYPE_QUALITY
		half4 sdfRGBA = half4(sdfData[0].gba, 1);
		int sdfMaterialType = ceil(sdfData[1].x);
		int sdfMaterialInstance = ceil(sdfData[1].y);
#elif defined(RAYMARCHER_TYPE_STANDARD)
		half4 sdfRGBA = half4(lerp(DEFCOL, ApplyHue(DEFRED, sdfData.y), RaymarcherGlobalHueSaturation), 1);
		int sdfMaterialType = ceil(sdfData.z);
		int sdfMaterialInstance = ceil(sdfData.w);
#else // PERFORMANT
		pixelColor = half4(lerp(DEFCOL, ApplyHue(DEFRED, sdfData.y), RaymarcherGlobalHueSaturation), 1);
#endif

#ifndef RAYMARCHER_TYPE_PERFORMANT
		pixelColor = RM_PerObjRenderMaterials(i.ray, sdfRGBA, sdfMaterialType, sdfMaterialInstance);
		pixelColor = RM_PerObjPostRenderMaterials(i.ray, pixelColor, sdfMaterialType, sdfMaterialInstance);
#endif
		pixelColor = RM_GlobalRenderMaterials(i.ray, pixelColor, 0, 0);
		pixelColor = RM_GlobalPostRenderMaterials(i.ray, pixelColor, 0, 0);

		pixelColor.rgb = clamp(pixelColor.rgb, 0, 256);
		pixelColor.a = saturate(pixelColor.a);
	}
	else
	{
#ifdef RAYMARCHER_DEBUG_ITERCASCADES
		return half4(1, 0, 0, 1);
#endif
		pixelColor = half4(0, 0, 0, 0);
	}

#ifdef RAYMARCHER_DISTANCE_FOG
	pixelColor.rgb = CalculateDistanceFog(pixelColor.rgb, i.ray.o, i.ray.p, RaymarcherDistanceFogDistance, RaymarcherDistanceFogSmoothness);
#endif

	return half4(pixelColor.rgb * RaymarcherRendererColorTint.rgb * RaymarcherRendererExposure, 
#if defined(RAYMARCHER_DISTANCE_FOG) && defined(RAYMARCHER_DISTANCE_FOG_BACKGROUND)
		lerp(pixelColor.a, 
		#ifdef RAYMARCHER_SCENE_DEPTH
			CalculateDepthDifference(i.ray.sceneDepth, i.ray.l)
		#else
			1
		#endif
			, RaymarcherDistanceFogColor.a));
#else
		pixelColor.a 
	#ifdef RAYMARCHER_SCENE_DEPTH
			* CalculateDepthDifference(i.ray.sceneDepth, i.ray.l)
	#endif
		* RaymarcherRendererColorTint.a);
#endif
}

#endif