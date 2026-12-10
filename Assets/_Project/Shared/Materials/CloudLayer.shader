// 24단계 정적 구름층(추정(임시)). 캠퍼스 위 높이 _Height의 넓은 원판에 타일 노이즈(편집기에서 생성)를 두 크기로 겹쳐 엷은 구름을 그린다.
// 하늘(Procedural Skybox) 뒤에 그려지는 반투명이고, 가장자리로 갈수록 옅어져 지평선 근처는 하늘만 남는다. 안개는 적용하지 않는다(원판이 안개 끝보다 멀다).
Shader "MakeSchool/CloudLayer"
{
    Properties
    {
        _Noise ("Noise (R)", 2D) = "gray" {}
        _Scale1 ("Scale 1 (m)", Float) = 5200
        _Scale2 ("Scale 2 (m)", Float) = 1700
        _Cover ("Coverage Threshold", Float) = 0.52
        _Soft ("Edge Softness", Float) = 0.22
        _Opacity ("Max Opacity", Float) = 0.55
        _Radius ("Disc Radius (m)", Float) = 14000
        _Bright ("Brightness", Float) = 1.0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Clouds"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Noise_ST; float _Scale1, _Scale2, _Cover, _Soft, _Opacity, _Radius, _Bright;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 centerWS : TEXCOORD1; };
            V vert(A i)
            {
                V o; o.positionWS = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS);
                o.centerWS = TransformObjectToWorld(float3(0, 0, 0)); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                float n = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / _Scale1).r * 0.65 + SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / _Scale2 + 0.37).r * 0.35;
                float a = smoothstep(_Cover, _Cover + _Soft, n) * _Opacity;
                float r = length(p - i.centerWS.xz) / _Radius;
                a *= pow(saturate(1 - r), 1.5);
                Light sun = GetMainLight();
                half3 amb = SampleSH(float3(0, -1, 0));
                half3 col = (sun.color * 0.25 + amb * 1.1) * lerp(0.8, 1.05, saturate((n - _Cover) / max(_Soft, 1e-3))) * _Bright;
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
