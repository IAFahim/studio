Shader "Studio/SA Stage Crowd"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        StructuredBuffer<uint2> _Surface;
        StructuredBuffer<float4> _Placement;
        uint _Stride;
        uint _Interpolate;
        float4 _NearTint;
        float4 _FarTint;
        float4 _Trim;
        float4 _Sheet;
        float4 _View;

        struct Input
        {
            float4 color : COLOR;
            uint vertex : SV_VertexID;
            uint actor : SV_InstanceID;
        };

        struct Pixel
        {
            float4 position : SV_POSITION;
            half3 color : TEXCOORD0;
        };

        float4 VertexLight(uint pose, uint id)
        {
            uint2 bits = _Surface[pose * _Stride + id];
            return f16tof32(uint4(bits.x & 65535, bits.x >> 16, bits.y & 65535, bits.y >> 16));
        }

        float4 Surface(float phase, uint id)
        {
            uint start = (uint)phase;
            float4 sample = VertexLight(start, id);
            if (_Interpolate != 0)
                sample = lerp(sample, VertexLight(start + 1, id), frac(phase));
            return sample;
        }

        Pixel Forward(Input v)
        {
            float4 data = _Placement[v.actor];
            float4 skin = Surface(data.w, v.vertex);
            Pixel o;
            o.position = TransformWorldToHClip(skin.xyz + data.xyz);
            float tint = frac(dot(data.xz, float2(.147, .238)));
            o.color = lerp(lerp(_NearTint.rgb, _FarTint.rgb, tint), _Trim.rgb, v.color.r) * skin.w;
            return o;
        }

        float4 Shadow(Input v) : SV_POSITION
        {
            float4 data = _Placement[v.actor];
            float3 skin = Surface(data.w, v.vertex).xyz;
            return TransformWorldToHClip(skin + data.xyz);
        }

        Pixel Sheet(Input v)
        {
            float4 skin = VertexLight(v.actor, v.vertex);
            float2 offset = float2(-skin.x, dot(skin.yz - float2(_View.w, 0), _View.xy)) * _View.z;
            float2 tile = float2(v.actor % (uint)_Sheet.x, v.actor / (uint)_Sheet.x);
            float2 uv = (tile + .5 + offset) * _Sheet.zw;
            float z = dot(skin.yz - float2(_View.w, 0), float2(-_View.y, _View.x)) * .25;
            #if !UNITY_REVERSED_Z
                z *= -1;
            #endif
            Pixel o;
            o.position = float4(uv * 2 - 1, .5 + z, 1);
            #if UNITY_UV_STARTS_AT_TOP
                o.position.y *= -1;
            #endif
            o.color = half3(skin.w * (1 - v.color.r), skin.w * v.color.r, 0);
            return o;
        }

        half4 Show(Pixel i) : SV_Target { return half4(i.color, 1); }
        half4 Depth() : SV_Target { return 0; }
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Forward
            #pragma fragment Show
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Shadow
            #pragma fragment Depth
            ENDHLSL
        }
        Pass
        {
            Name "Sheet"
            Tags { "LightMode" = "StudioAtlas" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Sheet
            #pragma fragment Show
            ENDHLSL
        }
    }
}
