Shader "ChemVR/Liquid"
{
    Properties
    {
        _Color ("Color", Color) = (0.4, 0.65, 1, 0.5)
        _Wave ("Wave", Range(0, 0.02)) = 0.005
        _Heat ("Heat", Range(0, 1)) = 0.0
        _HeatColor ("Heat Color", Color) = (1, 0.45, 0.15, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 200
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        CGPROGRAM
        #pragma surface surf Standard alpha:blend vertex:vert
        #pragma target 3.0

        fixed4 _Color;
        half _Wave;
        half _Heat;
        fixed4 _HeatColor;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
        };

        void vert(inout appdata_full v)
        {
            // 顶点微波：sin 波扰动顶点高度（液面由 mesh 缩放表达，此波只做视觉微动）
            float wave = sin(v.vertex.x * 12.0 + _Time.y * 2.0) * 0.5
                       + sin(v.vertex.z * 16.0 - _Time.y * 1.6) * 0.5;
            v.vertex.y += wave * _Wave;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            o.Albedo = _Color.rgb;
            o.Alpha = _Color.a;
            o.Smoothness = 0.35;
            o.Metallic = 0.0;

            // 放热反应：_Heat 驱动自发光暖色与扰动增强
            o.Emission = _HeatColor.rgb * _Heat * 0.6;
            o.Albedo = lerp(o.Albedo, _HeatColor.rgb * 0.7, _Heat * 0.35);
            o.Alpha = saturate(o.Alpha + _Heat * 0.08);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
