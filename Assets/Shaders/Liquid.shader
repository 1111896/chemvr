Shader "ChemVR/Liquid"
{
    Properties
    {
        _Color ("Color", Color) = (0.18, 0.55, 1, 0.72)
        _Wave ("Wave", Range(0, 0.05)) = 0.005
        _Heat ("Heat", Range(0, 1)) = 0
        _HeatColor ("Heat Color", Color) = (1, 0.32, 0.08, 1)
        _DepthColor ("Depth Color", Color) = (0.03, 0.16, 0.5, 1)
        _MeniscusColor ("Meniscus Color", Color) = (0.65, 0.9, 1, 1)
        _MeniscusWidth ("Meniscus Width", Range(0.01, 1)) = 0.22
        _RippleStrength ("Ripple Strength", Range(0, 1)) = 0.25
        _Density ("Absorption Density", Range(0.1, 8)) = 2
        _SurfaceLevel ("Surface Level", Float) = 0
        _RefractionStrength ("Refraction Strength", Range(0, 0.08)) = 0.012
        _CubeStrength ("Custom Cubemap Strength", Range(0, 1)) = 0
        _Cube ("Reflection Cubemap", Cube) = "" {}
        _BumpMap ("Surface Normal", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2)) = 0.2
        [HideInInspector] _MixFrom ("Previous Liquid Color", Color) = (1,1,1,0)
        [HideInInspector] _MixProgress ("Mix Progress", Float) = 1
        [HideInInspector] _ReactionField ("Reaction Center and Radius", Vector) = (0,0,1,1)
        [HideInInspector] _ReactionDepth ("Reaction Depth", Float) = 1
        [HideInInspector] _SurfacePulse ("Surface Pulse Phase and Strength", Vector) = (1,0,0,0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+1"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }
        LOD 280
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        CGPROGRAM
        #pragma surface surf Standard alpha:fade vertex:vert
        #pragma target 3.0
        #pragma multi_compile_instancing

        fixed4 _Color;
        half _Wave;
        half _Heat;
        fixed4 _HeatColor;
        fixed4 _DepthColor;
        fixed4 _MeniscusColor;
        half _MeniscusWidth;
        half _RippleStrength;
        half _Density;
        half _SurfaceLevel;
        half _RefractionStrength;
        half _CubeStrength;
        samplerCUBE _Cube;
        sampler2D _BumpMap;
        half _BumpScale;
        fixed4 _MixFrom;
        half _MixProgress;
        float4 _ReactionField;
        float _ReactionDepth;
        half4 _SurfacePulse;

        struct Input
        {
            float2 uv_BumpMap;
            float3 viewDir;
            float3 worldRefl;
            float3 worldNormal;
            float3 worldPos;
            INTERNAL_DATA
        };

        void vert(inout appdata_full v)
        {
            float waveA = sin(v.vertex.x * 14.0 + _Time.y * 1.8);
            float waveB = sin(v.vertex.z * 17.0 - _Time.y * 1.35);
            v.vertex.y += (waveA + waveB) * 0.5 * _Wave *
                (0.55 + _RippleStrength);
        }

        half3 SampleEnvironment(half3 direction)
        {
            half4 probeSample = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, direction, 0);
            half3 probe = DecodeHDR(probeSample, unity_SpecCube0_HDR);
            half3 custom = texCUBE(_Cube, direction).rgb;
            return lerp(probe, custom, saturate(_CubeStrength));
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 bump = tex2D(_BumpMap, IN.uv_BumpMap);
            o.Normal = UnpackNormal(bump);
            o.Normal.xy *= _BumpScale;

            float2 plane = (IN.worldPos.xz - _ReactionField.xy) / max(_ReactionField.zw, 0.012);
            float depth = saturate((_SurfaceLevel - IN.worldPos.y) / max(_ReactionDepth, 0.02));
            half pulseRidge = 0;
            if (_SurfacePulse.y > 0.001h)
            {
                float radius = length(plane + float2(0.21, -0.16));
                half band = radius - lerp(-0.15h, 1.48h, _SurfacePulse.x);
                half wake = (1.0h - smoothstep(0.05h, 0.26h, abs(band))) * (1.0h - depth);
                pulseRidge = sin(band * 35.0h) * wake * _SurfacePulse.y;
                o.Normal.xy += normalize(plane + float2(0.211, -0.159)) * pulseRidge * 0.36h;
                o.Normal = normalize(o.Normal);
            }
            half3 normalWS = normalize(WorldNormalVector(IN, o.Normal));
            half3 viewDir = normalize(IN.viewDir);
            half facing = saturate(dot(normalWS, viewDir));
            half fresnel = pow(1.0h - facing, 4.0h);

            half depthFactor = saturate(
                (_SurfaceLevel - IN.worldPos.y) * max(_Density, 0.1h));
            fixed4 localTint = _Color;
            if (_MixProgress < 0.999h)
            {
                float2 flow = plane - float2(0.32, -0.22) +
                    0.15 * sin(plane.yx * float2(4.9, 5.6) + depth * 8.0);
                half travel = length(float3(flow * 0.53, depth * 0.73));
                half advance = lerp(-0.14h, 1.38h, _MixProgress);
                half mixed = smoothstep(-0.12h, 0.18h, advance - travel);
                localTint = lerp(_MixFrom, _Color, mixed);
            }
            half3 volumeColor = lerp(localTint.rgb,
                lerp(localTint.rgb * half3(0.42h, 0.42h, 0.58h), _DepthColor.rgb, _MixProgress), depthFactor);

            half wallFactor = saturate(1.0h - abs(normalWS.y));
            half surfaceBand = 1.0h - smoothstep(
                0.0h, max(_MeniscusWidth * 0.06h, 0.004h),
                abs(IN.worldPos.y - _SurfaceLevel));
            half meniscus = wallFactor * surfaceBand;
            volumeColor = lerp(volumeColor, _MeniscusColor.rgb, meniscus * 0.72h);

            half3 reflectionDir = normalize(WorldReflectionVector(IN, o.Normal));
            half3 reflection = SampleEnvironment(reflectionDir);
            half3 refractionDir = normalize(
                refract(-viewDir, normalWS, 0.98h) +
                normalWS * _RefractionStrength);
            half3 transmission = SampleEnvironment(refractionDir);

            o.Albedo = lerp(transmission, volumeColor, 0.76h);
            o.Albedo = lerp(o.Albedo, reflection, fresnel * 0.42h);
            o.Metallic = 0;
            o.Smoothness = saturate(0.88h - abs(pulseRidge) * 0.18h);
            o.Emission = _HeatColor.rgb * _Heat * 0.035h +
                half3(0.54h, 0.75h, 0.81h) * abs(pulseRidge) * 0.38h;
            o.Alpha = saturate(localTint.a + depthFactor * 0.12h + meniscus * 0.08h);
        }
        ENDCG
    }

    FallBack "Transparent/Diffuse"
}
