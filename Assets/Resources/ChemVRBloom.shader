Shader "Hidden/ChemVRBloom"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    UNITY_DECLARE_SCREENSPACE_TEXTURE(_MainTex);
    float4 _MainTex_TexelSize;
    float _Threshold;
    float _Intensity;

    struct appdata
    {
        float4 vertex : POSITION;
        float2 uv : TEXCOORD0;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    struct v2f
    {
        float2 uv : TEXCOORD0;
        float4 vertex : SV_POSITION;
        UNITY_VERTEX_OUTPUT_STEREO
    };

    v2f vert(appdata v)
    {
        v2f o;
        UNITY_SETUP_INSTANCE_ID(v);
        UNITY_INITIALIZE_OUTPUT(v2f, o);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.vertex = UnityObjectToClipPos(v.vertex);
        o.uv = v.uv;
        return o;
    }
    ENDCG

    SubShader
    {
        // Pass 0: 亮部提取
        Pass
        {
            ZTest Always Cull Off ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                fixed4 col = UNITY_SAMPLE_SCREENSPACE_TEXTURE(_MainTex, i.uv);
                float brightness = dot(col.rgb, float3(0.299, 0.587, 0.114));
                float contribution = max(0, brightness - _Threshold);
                return col * contribution * _Intensity;
            }
            ENDCG
        }

        // Pass 1: 水平模糊
        Pass
        {
            ZTest Always Cull Off ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.uv;
                float2 offset = _MainTex_TexelSize.xy * float2(1.0, 0.0);
                fixed4 col = UNITY_SAMPLE_SCREENSPACE_TEXTURE(_MainTex, uv) * 0.227027;
                col += UNITY_SAMPLE_SCREENSPACE_TEXTURE(
                    _MainTex, uv + offset * 1.384615) * 0.316216;
                col += UNITY_SAMPLE_SCREENSPACE_TEXTURE(
                    _MainTex, uv - offset * 1.384615) * 0.316216;
                col += UNITY_SAMPLE_SCREENSPACE_TEXTURE(
                    _MainTex, uv + offset * 3.230769) * 0.070270;
                col += UNITY_SAMPLE_SCREENSPACE_TEXTURE(
                    _MainTex, uv - offset * 3.230769) * 0.070270;
                return col;
            }
            ENDCG
        }

        // Pass 2: 垂直模糊
        Pass
        {
            ZTest Always Cull Off ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.uv;
                float2 offset = _MainTex_TexelSize.xy * float2(0.0, 1.0);
                fixed4 col = UNITY_SAMPLE_SCREENSPACE_TEXTURE(_MainTex, uv) * 0.227027;
                col += UNITY_SAMPLE_SCREENSPACE_TEXTURE(
                    _MainTex, uv + offset * 1.384615) * 0.316216;
                col += UNITY_SAMPLE_SCREENSPACE_TEXTURE(
                    _MainTex, uv - offset * 1.384615) * 0.316216;
                col += UNITY_SAMPLE_SCREENSPACE_TEXTURE(
                    _MainTex, uv + offset * 3.230769) * 0.070270;
                col += UNITY_SAMPLE_SCREENSPACE_TEXTURE(
                    _MainTex, uv - offset * 3.230769) * 0.070270;
                return col;
            }
            ENDCG
        }

        // Pass 3: 叠加（Additive）
        Pass
        {
            ZTest Always Cull Off ZWrite Off
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return UNITY_SAMPLE_SCREENSPACE_TEXTURE(_MainTex, i.uv);
            }
            ENDCG
        }

        // Pass 4: ACES 近似与中性调色
        Pass
        {
            ZTest Always Cull Off ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 color = max(
                    UNITY_SAMPLE_SCREENSPACE_TEXTURE(_MainTex, i.uv).rgb, 0.0);
                float3 mapped = (color * (2.51 * color + 0.03)) /
                    (color * (2.43 * color + 0.59) + 0.14);
                mapped = saturate(mapped);
                mapped = pow(mapped, 1.0 / 2.2);
                return fixed4(mapped, 1.0);
            }
            ENDCG
        }
    }
}
