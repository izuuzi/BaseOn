Shader "BaseOn/SpriteWaterClip"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        _WaterClipEnabled ("Water Clip Enabled", Float) = 0
        _WaterPlaneY ("Water Plane World Y", Float) = 0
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
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

        struct Attributes
        {
            COMMON_2D_INPUTS
            half4 color : COLOR;
            UNITY_SKINNED_VERTEX_INPUTS
        };

        struct Varyings
        {
            COMMON_2D_OUTPUTS
            half4 color  : COLOR;
            float worldY : TEXCOORD4;
        };

        #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _WaterClipEnabled;
            float _WaterPlaneY;
        CBUFFER_END

        Varyings vert(Attributes IN)
        {
            UNITY_SETUP_INSTANCE_ID(IN);
            UNITY_SKINNED_VERTEX_COMPUTE(IN);
            SetUpSpriteInstanceProperties();
            IN.positionOS = UnityFlipSprite(IN.positionOS, unity_SpriteProps.xy);

            Varyings OUT = CommonUnlitVertex(IN);
            #if defined(DEBUG_DISPLAY)
                OUT.worldY = OUT.positionWS.y;
            #else
                OUT.worldY = TransformObjectToWorld(IN.positionOS).y;
            #endif
            // URP SpriteRenderer passes its color in unity_SpriteColor (and vertex color when batched)
            OUT.color = IN.color * _Color * unity_SpriteColor;
            return OUT;
        }

        half4 frag(Varyings IN) : SV_Target
        {
            if (_WaterClipEnabled > 0.5 && IN.worldY < _WaterPlaneY)
            {
                discard;
            }

            return CommonUnlitFragment(IN, IN.color);
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE
            ENDHLSL
        }
    }
}
