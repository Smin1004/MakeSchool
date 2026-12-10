// 24단계 창 안쪽 가짜 실내(interior mapping, 추정(임시)). 실내가 로드되지 않은 건물의 창 유리에 쓴다.
// 유리면 뒤에 폭 _RoomW·깊이 _RoomD·높이 _FloorH(그 건물 층고)의 방 격자가 있다고 보고, 시선이 닿는 벽·천장·바닥을 그린다.
// 방마다 고정 난수로 벽 밝기, 천장 조명 켜짐, 블라인드 내린 정도가 다르다. 반사는 하늘·반사 프로브(프레넬)로 섞는다.
Shader "MakeSchool/WindowInterior"
{
    Properties
    {
        _BaseColor ("Glass Color", Color) = (0.25, 0.4, 0.42, 1)
        _FloorBase ("Floor Base Y (world)", Float) = 0
        _FloorH ("Floor Height", Float) = 3.6
        _RoomW ("Room Width", Float) = 3.6
        _RoomD ("Room Depth", Float) = 5
        _Seed ("Seed", Float) = 0
        _Dim ("Interior Brightness", Float) = 0.45
        _LightOn ("Lit Room Ratio", Float) = 0.7
        _Blind ("Max Blind Fraction", Float) = 0.7
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor; float _FloorBase, _FloorH, _RoomW, _RoomD, _Seed, _Dim, _LightOn, _Blind;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float fog : TEXCOORD2; };
            V vert(A i)
            {
                V o; VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS; o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.fog = ComputeFogFactor(p.positionCS.z); return o;
            }
            float H21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            half4 frag(V i) : SV_Target
            {
                float3 N = normalize(i.normalWS); float3 Vd = normalize(i.positionWS - _WorldSpaceCameraPos);
                half3 env = GlossyEnvironmentReflection(reflect(Vd, N), 0.05h, 1.0h);
                float fres = 0.04 + 0.96 * pow(1 - saturate(dot(-Vd, N)), 5);
                half3 inside = 0;
                if (abs(N.y) < 0.5)
                {
                    float3 T = normalize(cross(float3(0, 1, 0), N));
                    float u = dot(i.positionWS, T), v = i.positionWS.y - _FloorBase;
                    float cu = floor(u / _RoomW), cv = floor(v / _FloorH), fu = u - cu * _RoomW, fv = v - cv * _FloorH;
                    float du = dot(Vd, T), dv = Vd.y, dw = max(-dot(Vd, N), 1e-3);
                    float tw = _RoomD / dw;
                    float tu = du > 0 ? (_RoomW - fu) / max(du, 1e-4) : fu / max(-du, 1e-4);
                    float tv = dv > 0 ? (_FloorH - fv) / max(dv, 1e-4) : fv / max(-dv, 1e-4);
                    float t = min(tw, min(tu, tv));
                    float hu = fu + du * t, hw = dw * t;
                    float h = H21(float2(cu, cv) + _Seed), h2 = H21(float2(cv, cu) * 1.7 + _Seed + 3.1);
                    half3 wall = half3(0.78, 0.76, 0.71) * (0.85 + 0.25 * h);
                    bool lit = h2 < _LightOn;
                    half3 c;
                    if (t == tw) c = wall * 0.9;
                    else if (t == tu) c = wall;
                    else if (dv > 0)
                    {
                        // 천장: 깊이 방향 2.4 m 간격의 조명 띠(추정)
                        float band = step(abs(frac(hw / 2.4) - 0.5), 0.07) * step(abs(hu - _RoomW * 0.5), _RoomW * 0.3);
                        c = half3(0.86, 0.86, 0.84) + (lit ? band * 3.0 : 0);
                    }
                    else c = half3(0.42, 0.39, 0.35) * (0.8 + 0.3 * h);
                    c *= (lit ? 1.0 : 0.5) * lerp(1.0, 0.5, saturate(hw / _RoomD));
                    // 블라인드: 유리면 바로 뒤, 위에서부터 방마다 다른 만큼(0~_Blind) 내림
                    float fvn = fv / _FloorH;
                    if (fvn > 1.0 - h * _Blind) c = half3(0.80, 0.80, 0.77) * (0.88 + 0.12 * step(0.5, frac(fv / 0.06))) * 1.2;
                    inside = c * _Dim;
                }
                half refl = lerp(0.08, 0.9, fres);
                half3 tint = saturate(_BaseColor.rgb * 2.2);
                half3 col = inside * tint * (1 - refl) + env * refl * lerp(1, tint, 0.3) + SampleSH(N) * _BaseColor.rgb * 0.15;
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor; float _FloorBase, _FloorH, _RoomW, _RoomD, _Seed, _Dim, _LightOn, _Blind;
            CBUFFER_END
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
