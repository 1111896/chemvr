Shader "ChemVR/Glass"
{
    Properties
    {
        _Color ("Color", Color) = (0.8, 0.9, 1, 0.12)
        _Rim ("Rim", Range(0, 4)) = 2.2
        _Cube ("Env", Cube) = "" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 200
        Cull Off
        ZWrite Off

        CGPROGRAM
        #pragma surface surf Standard alpha:blend
        #pragma target 3.0

        fixed4 _Color;
        half _Rim;
        samplerCUBE _Cube;

        struct Input
        {
            float3 viewDir;
            float3 worldNormal;
            float3 worldRefl;
            INTERNAL_DATA
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            o.Albedo = _Color.rgb;
            o.Smoothness = 0.9;
            o.Metallic = 0.0;

            half fresnel = pow(1 - saturate(dot(normalize(IN.viewDir), o.Normal)), 2);
            o.Alpha = saturate(_Color.a + fresnel * 0.25);
            o.Emission = _Color.rgb * fresnel * _Rim * 0.15;

            #ifdef UNITY_PASS_FORWARDBASE
            half3 env = texCUBE(_Cube, WorldReflectionVector(IN, o.Normal)).rgb;
            o.Emission += env * fresnel * 0.08;
            #endif
        }
        ENDCG
    }
    FallBack "Diffuse"
}
