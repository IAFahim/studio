Shader "Studio/SA Distant Actors"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Place
            #pragma fragment Show
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            StructuredBuffer<float4> _Placement;
            TEXTURE2D(_Poses);
            SAMPLER(sampler_Poses);
            float4 _Sheet;
            float4 _View;
            float4 _NearTint;
            float4 _FarTint;
            float4 _Trim;
            uint _Interpolate;
            struct Pixel
            {
                float4 position : SV_POSITION;
                float4 uv : TEXCOORD0;
                half3 color : TEXCOORD1;
                float mip : TEXCOORD2;
                float3 next : TEXCOORD3;
            };

            Pixel Place(float2 uv : TEXCOORD0, uint id : SV_InstanceID)
            {
                float4 data = _Placement[id];
                float2 tile = float2((uint)data.w % (uint)_Sheet.x, (uint)data.w / (uint)_Sheet.x);
                float2 offset = (uv - .5) / _View.z;
                float3 center = data.xyz + float3(0, _View.w, 0);
                Pixel o;
                o.position = TransformWorldToHClip(center + float3(-offset.x, offset.y * _View.xy));
                float pixels = _ScreenParams.y * UNITY_MATRIX_P._m11 * .5 / (_View.z * max(.001, o.position.w));
                o.mip = clamp(log2(64.0 / max(1, pixels)) - .35, 0.0, 4.0);
                o.uv = float4(uv, tile);
                uint next = (uint)data.w + 1;
                o.next = float3(next % (uint)_Sheet.x, next / (uint)_Sheet.x, frac(data.w));
                float tint = frac(dot(data.xz, float2(.147, .238)));
                o.color = lerp(_NearTint.rgb, _FarTint.rgb, tint);
                return o;
            }

            half4 Show(Pixel i) : SV_Target
            {
                float inset = exp2(ceil(i.mip)) / 128.0;
                float2 local = clamp(i.uv.xy, inset, 1 - inset);
                float2 uv = (i.uv.zw + local) * _Sheet.zw;
                half4 pose = SAMPLE_TEXTURE2D_LOD(_Poses, sampler_Poses, uv, i.mip);
                if (_Interpolate != 0)
                    pose = lerp(pose, SAMPLE_TEXTURE2D_LOD(_Poses, sampler_Poses, (i.next.xy + local) * _Sheet.zw, i.mip), i.next.z);
                return half4(i.color * pose.r + _Trim.rgb * pose.g, pose.a);
            }
            ENDHLSL
        }
    }
}
