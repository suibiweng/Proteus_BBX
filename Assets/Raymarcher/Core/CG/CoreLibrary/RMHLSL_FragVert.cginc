#ifndef INCLUDE_RM_FRAGMENT_VERTEX
#define INCLUDE_RM_FRAGMENT_VERTEX

Varyings RMVertex(Attributes v)
{
	Varyings o = (Varyings)0;
	o.vertexOS = v.vertexOS;

	Ray r = (Ray)0;
	r.o = _WorldSpaceCameraPos;

#ifdef RAYMARCHER_PIPELINE_HDRP
	r.d = GetAbsolutePositionWS(TransformObjectToWorld(v.vertexOS).xyz) - r.o;
#else
	r.d = mul(unity_ObjectToWorld, float4(v.vertexOS, 1)).xyz - r.o;
#endif
	r.d /= abs(v.vertexOS.z);

#ifdef RAYMARCHER_PIPELINE_BUILTIN
	o.vertexCS = UnityObjectToClipPos(float4(v.vertexOS, 1));
	float4 suv = ComputeScreenPos(o.vertexCS);
#elif defined(RAYMARCHER_PIPELINE_URP)
	o.vertexCS = TransformObjectToHClip(v.vertexOS);
	float4 suv = ComputeScreenPos(o.vertexCS);
#else // RAYMARCHER HDRP
	o.vertexCS = TransformObjectToHClip(v.vertexOS);
	float4 suv = ComputeScreenPos4(o.vertexCS);
#endif

	r.uv = suv.xy / suv.w;
	#ifdef RAYMARCHER_PIPELINE_HDRP
		#ifdef UNITY_UV_STARTS_AT_TOP
			r.uv.y = 1 - r.uv.y;
		#endif
	#endif
	r.rc = 0;

	o.ray = r;

	return o;
}

#ifdef RAYMARCHER_EXPOSE_FRAME_RESOURCES
	FrameResources
#else
	half4 
#endif
	RMFragment(Varyings i)
#ifndef RAYMARCHER_EXPOSE_FRAME_RESOURCES
	: SV_Target
#endif
{
	i.ray.nd = normalize(i.ray.d);
	i.ray.sceneDepth = CalculateSceneDepth(i);
#ifndef RAYMARCHER_EXPOSE_FRAME_RESOURCES
	return RM_RenderBase(i);
#else
	half4 render = RM_RenderBase(i);
	FrameResources fr;
	fr.frameColor = render;
	fr.frameDepth = float4(i.ray.l, CalculateLinearDepth01(i.ray.l), 0, 1);
	return fr;
#endif
}


#endif