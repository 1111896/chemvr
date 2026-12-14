Shader "ChemVR/Panoramic"
{
    Properties
    {
        _Tex ("Panorama", 2D) = "black" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Exposure ("Exposure", Range(0, 2)) = 1
        _Rotation ("Rotation", Range(0, 360)) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
        }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _Tex;
            fixed4 _Tint;
            half _Exposure;
            half _Rotation;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            v2f vert(appdata input)
            {
                v2f output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.direction = normalize(mul((float3x3)unity_ObjectToWorld, input.vertex.xyz));
                return output;
            }

            fixed4 frag(v2f input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float angle = radians(_Rotation);
                float sine = sin(angle);
                float cosine = cos(angle);
                float3 rotated = float3(
                    cosine * direction.x - sine * direction.z,
                    direction.y,
                    sine * direction.x + cosine * direction.z);

                float2 uv;
                uv.x = atan2(rotated.z, rotated.x) / (2.0 * UNITY_PI) + 0.5;
                uv.y = 0.5 - asin(clamp(rotated.y, -1.0, 1.0)) / UNITY_PI;

                fixed4 color = tex2D(_Tex, uv);
                color.rgb *= _Tint.rgb * _Exposure;
                return color;
            }
            ENDCG
        }
    }
}
