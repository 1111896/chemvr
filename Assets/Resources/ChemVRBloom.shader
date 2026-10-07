Shader "Hidden/ChemVRBloom"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    float _Threshold;
    float _Intensity;

    struct appdata
    {
        float4 vertex : POSITION;
        float2 uv : TEXCOORD0;
    };

    struct v2f
    {
        float2 uv : TEXCOORD0;
        float4 vertex : SV_POSITION;
    };

    v2f vert(appdata v)
    {
        v2f o;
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
                fixed4 col = tex2D(_MainTex, i.uv);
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
                float2 uv = i.uv;
                float2 offset = _MainTex_TexelSize.xy * float2(1.0, 0.0);
                fixed4 col = tex2D(_MainTex, uv) * 0.227027;
                col += tex2D(_MainTex, uv + offset * 1.384615) * 0.316216;
                col += tex2D(_MainTex, uv - offset * 1.384615) * 0.316216;
                col += tex2D(_MainTex, uv + offset * 3.230769) * 0.070270;
                col += tex2D(_MainTex, uv - offset * 3.230769) * 0.070270;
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
                float2 uv = i.uv;
                float2 offset = _MainTex_TexelSize.xy * float2(0.0, 1.0);
                fixed4 col = tex2D(_MainTex, uv) * 0.227027;
                col += tex2D(_MainTex, uv + offset * 1.384615) * 0.316216;
                col += tex2D(_MainTex, uv - offset * 1.384615) * 0.316216;
                col += tex2D(_MainTex, uv + offset * 3.230769) * 0.070270;
                col += tex2D(_MainTex, uv - offset * 3.230769) * 0.070270;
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
                return tex2D(_MainTex, i.uv);
            }
            ENDCG
        }
    }
}
