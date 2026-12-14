Shader "ChemVR/CelShaded"
{
    Properties
    {
        _Color ("Base Color", Color) = (1, 1, 1, 1)
        _AmbientOcclusion ("Ambient Occlusion", Range(0, 1)) = 0.35
        _EmissionColor ("Emission Color", Color) = (0, 0, 0, 0)
        _OutlineColor ("Outline Color", Color) = (0.02, 0.03, 0.06, 1)
        _OutlineWidth ("Outline Width", Range(0, 0.04)) = 0.012
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 180

        CGPROGRAM
        #pragma surface surf ChemVRCel fullforwardshadows
        #pragma target 3.0

        fixed4 _Color;
        half _AmbientOcclusion;
        fixed4 _EmissionColor;

        struct Input
        {
            float3 worldNormal;
        };

        inline half4 LightingChemVRCel(SurfaceOutput s, half3 lightDir, half atten)
        {
            half diffuse = saturate(dot(s.Normal, lightDir));
            half band = diffuse > 0.72h ? 1.0h : (diffuse > 0.42h ? 0.72h : 0.42h);
            half ambient = lerp(1.0h, 0.72h, _AmbientOcclusion);
            half3 color = s.Albedo * (_LightColor0.rgb * band * atten + ambient * 0.24h);
            return half4(color, s.Alpha);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            o.Albedo = _Color.rgb;
            o.Emission = _EmissionColor.rgb;
            o.Alpha = _Color.a;
        }
        ENDCG

        Pass
        {
            Name "OUTLINE"
            Cull Front
            ZWrite On
            Blend Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
            };

            fixed4 _OutlineColor;
            float _OutlineWidth;

            v2f vert(appdata input)
            {
                v2f output;
                float3 normal = normalize(input.normal);
                output.position = UnityObjectToClipPos(input.vertex + float4(normal * _OutlineWidth, 0));
                return output;
            }

            fixed4 frag(v2f input) : SV_Target
            {
                return _OutlineColor;
            }
            ENDCG
        }
    }

    FallBack "Standard"
}
