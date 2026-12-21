Shader "Studio/SA Stage Floor"
{
    Properties
    {
        _Deck("Floor", Color) = (.115, .16, .22, 1)
        _Line("Grid", Color) = (.245, .33, .41, 1)
        _Inlay("Inlay", Color) = (.32, .80, .84, 1)
        _Radius("Stage radius", Float) = 1.14
        _Spacing("Line spacing", Float) = 1.55
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "Stage"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deck, _Line, _Inlay;
                float _Radius, _Spacing;
            CBUFFER_END

            struct Pixel
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            Pixel Vertex(float4 position : POSITION)
            {
                Pixel o;
                o.world = TransformObjectToWorld(position.xyz);
                o.position = TransformWorldToHClip(o.world);
                return o;
            }

            half4 Fragment(Pixel i) : SV_Target
            {
                float2 p = i.world.xz;
                float d = length(p);
                float2 grid = p / _Spacing;
                float2 delta = max(fwidth(grid), .00001);
                float2 lines = saturate(1 - abs(frac(grid + .5) - .5) / delta);
                float gridLine = max(lines.x, lines.y) * saturate(1 - max(delta.x, delta.y) * 4);
                float edge = max(.0001, fwidth(d));
                float stripe = 1 - smoothstep(.006, .008 + edge, abs(d - _Radius));
                float inside = 1 - smoothstep(_Radius - edge, _Radius, d);
                half3 color = lerp(_Deck.rgb, _Line.rgb, .48 * gridLine * (1 - inside));
                color *= .75 + .65 / (1 + d * .12);
                color += inside * _Line.rgb * .62;
                color += stripe * _Inlay.rgb * .85;
                float4 shadow = TransformWorldToShadowCoord(i.world);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    shadow = ComputeScreenPos(TransformWorldToHClip(i.world));
                #endif
                color *= lerp(.3, 1, MainLightRealtimeShadow(shadow));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
