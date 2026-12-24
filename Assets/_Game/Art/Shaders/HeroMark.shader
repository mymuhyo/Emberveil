Shader "Emberveil/HeroMark"
{
    // Drawn over a hero's own mesh: a thin coloured outline, or a flat shape that shows through whatever covers the hero.
    Properties
    {
        _Color("Colour (a = strength)", Color) = (0,0,0,1)
        _Dissolve("Dissolve", Range(0,1)) = 0
        _Width("Outline Width in 1080p Pixels", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _DepthTest("Depth Test", Float) = 4
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilTest("Stencil Test", Float) = 8
        [Enum(UnityEngine.Rendering.CullMode)] _CullSide("Cull", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _From("Blend From", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _To("Blend To", Float) = 0
        _Depth("Write Depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+15" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull [_CullSide] ZTest [_DepthTest] ZWrite [_Depth] Blend [_From] [_To]
            // Heroes mark the pixels they own with 1, so the see-through shape never covers a visible hero.
            Stencil { Ref 1 Comp [_StencilTest] Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "EmberveilLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Dissolve, _DepthTest, _StencilTest, _CullSide, _From, _To, _Depth;
                float _Width;
            CBUFFER_END
            // The tangent holds a smoothed normal, so the outline stays closed at hard edges.
            struct Attributes { float4 positionOS : POSITION; float4 smoothOS : TANGENT; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                float2 side = mul((float3x3)UNITY_MATRIX_V, TransformObjectToWorldDir(v.smoothOS.xyz)).xy;
                #if UNITY_UV_STARTS_AT_TOP
                side.y *= _ProjectionParams.x < 0 ? -1 : 1;
                #endif
                side /= max(length(side), 0.25);
                o.positionCS.xy += side * float2(_ScreenParams.y / _ScreenParams.x, 1) * (_Width / 540.0) * o.positionCS.w;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                if (_Dissolve > 0.001) clip(EvNoise(i.positionWS.xz * 5.0 + i.positionWS.y * 4.0) - _Dissolve);
                return _Color;
            }
            ENDHLSL
        }
    }
}
