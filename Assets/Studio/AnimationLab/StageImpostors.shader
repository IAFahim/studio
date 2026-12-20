Shader "Studio/SA Distant Actors"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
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
            struct Pixel
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 color : TEXCOORD1;
            };

            Pixel Place(float2 uv : TEXCOORD0, uint id : SV_InstanceID)
            {
                float4 data = _Placement[id];
                float2 tile = float2((uint)data.w % (uint)_Sheet.x, (uint)data.w / (uint)_Sheet.x);
                float2 offset = (uv - .5) / _View.z;
                float3 center = data.xyz + float3(0, _View.w, 0);
                Pixel o;
                o.position = TransformWorldToHClip(center + float3(-offset.x, offset.y * _View.xy));
                o.uv = (tile + uv) * _Sheet.zw;
                float tint = frac(dot(data.xz, float2(.147, .238)));
                o.color = lerp(_NearTint.rgb, _FarTint.rgb, tint);
                return o;
            }

            half4 Show(Pixel i) : SV_Target
            {
                half4 pose = SAMPLE_TEXTURE2D(_Poses, sampler_Poses, i.uv);
                clip(pose.a - .34);
                return half4((i.color * pose.r + _Trim.rgb * pose.g) / max(.34, pose.a), 1);
            }
            ENDHLSL
        }
    }
}
