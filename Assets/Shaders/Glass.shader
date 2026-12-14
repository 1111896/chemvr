Shader "ChemVR/Glass"
{
    Properties
    {
        _Color ("Color", Color) = (0.82, 0.94, 1, 0.16)
        _Rim ("Rim", Range(0, 4)) = 1.4
        _Cube ("Reflection / Refraction Cubemap", Cube) = "" {}
        _IOR ("IOR", Range(1.01, 2.2)) = 1.45
        _Thickness ("Thickness", Range(0, 1)) = 0.22
        _RefractionStrength ("Refraction Strength", Range(0, 0.08)) = 0.018
        _Dispersion ("Dispersion", Range(0, 0.02)) = 0.002
        _CubeStrength ("Custom Cubemap Strength", Range(0, 1)) = 0
        _FresnelPower ("Fresnel Power", Range(1, 8)) = 5
        _BumpMap ("Surface Normal", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2)) = 0.12
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+2"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }
        LOD 300
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        CGPROGRAM
        #pragma surface surf Standard alpha:fade vertex:vert
        #pragma target 3.0
        #pragma multi_compile_instancing

        fixed4 _Color;
        half _Rim;
        half _IOR;
        half _Thickness;
        half _RefractionStrength;
        half _Dispersion;
        half _CubeStrength;
        half _FresnelPower;
        samplerCUBE _Cube;
        sampler2D _BumpMap;
        half _BumpScale;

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
            v.tangent.xyz = normalize(v.tangent.xyz);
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
            o.Albedo = _Color.rgb;
            o.Metallic = 0;
            o.Smoothness = 0.95;

            half3 normalWS = normalize(WorldNormalVector(IN, o.Normal));
            half3 viewDir = normalize(IN.viewDir);
            half facing = saturate(dot(normalWS, viewDir));
            half fresnel = pow(1.0h - facing, max(_FresnelPower, 1.0h));

            half3 reflectionDir = normalize(WorldReflectionVector(IN, o.Normal));
            half3 reflection = SampleEnvironment(reflectionDir);
            half3 refractionDir = normalize(
                refract(-viewDir, normalWS, rcp(max(_IOR, 1.01h))) +
                normalWS * _RefractionStrength);
            half3 transmission = SampleEnvironment(refractionDir);
            half3 dispersed = SampleEnvironment(
                normalize(refractionDir + half3(_Dispersion, 0, 0)));
            transmission = lerp(transmission, dispersed, saturate(_Dispersion * 18.0h));

            half3 surfaceColor = lerp(transmission, reflection, fresnel * 0.78h);
            surfaceColor = lerp(surfaceColor, _Color.rgb, _Thickness * 0.32h);
            o.Albedo = surfaceColor;
            o.Emission = reflection * fresnel * _Rim * 0.08h;
            o.Alpha = saturate(_Color.a + fresnel * 0.24h + _Thickness * 0.06h);
        }
        ENDCG
    }

    FallBack "Transparent/Diffuse"
}
