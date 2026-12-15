Shader "BaseOn/TilemapWaterShadow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _ShadowColor ("Shadow Color", Color) = (0.02, 0.04, 0.07, 0.65)
        _ExpandX ("Side Expand (px)", Range(0, 4)) = 1.5
        _DropY ("Bottom Drop (px)", Range(0, 6)) = 2.5
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
            "RenderPipeline"="UniversalPipeline"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _ShadowColor;
                float4 _MainTex_TexelSize;
                float _ExpandX;
                float _DropY;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS);
                OUT.uv = IN.uv;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            half SampleAlpha(float2 uv, float2 pxOffset)
            {
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + pxOffset * _MainTex_TexelSize.xy).a;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half a = SampleAlpha(IN.uv, float2(0, 0));

                // Mở rộng bóng sang 2 bên và đổ xuống dưới từ hình dáng sprite gốc
                a = max(a, SampleAlpha(IN.uv, float2(-_ExpandX, 0)));
                a = max(a, SampleAlpha(IN.uv, float2(_ExpandX, 0)));
                a = max(a, SampleAlpha(IN.uv, float2(0, _DropY * 0.5)));
                a = max(a, SampleAlpha(IN.uv, float2(0, _DropY)));
                a = max(a, SampleAlpha(IN.uv, float2(-_ExpandX, _DropY * 0.65)));
                a = max(a, SampleAlpha(IN.uv, float2(_ExpandX, _DropY * 0.65)));

                // Độ mềm nhẹ ở rìa ngoài
                half alpha = smoothstep(0.15, 0.7, a) * _ShadowColor.a * IN.color.a;
                return half4(_ShadowColor.rgb, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _ShadowColor;
                float4 _MainTex_TexelSize;
                float _ExpandX;
                float _DropY;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS);
                OUT.uv = IN.uv;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            half SampleAlpha(float2 uv, float2 pxOffset)
            {
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + pxOffset * _MainTex_TexelSize.xy).a;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half a = SampleAlpha(IN.uv, float2(0, 0));
                a = max(a, SampleAlpha(IN.uv, float2(-_ExpandX, 0)));
                a = max(a, SampleAlpha(IN.uv, float2(_ExpandX, 0)));
                a = max(a, SampleAlpha(IN.uv, float2(0, _DropY * 0.5)));
                a = max(a, SampleAlpha(IN.uv, float2(0, _DropY)));
                a = max(a, SampleAlpha(IN.uv, float2(-_ExpandX, _DropY * 0.65)));
                a = max(a, SampleAlpha(IN.uv, float2(_ExpandX, _DropY * 0.65)));

                half alpha = smoothstep(0.15, 0.7, a) * _ShadowColor.a * IN.color.a;
                return half4(_ShadowColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
