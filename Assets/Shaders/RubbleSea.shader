// Rubble Rush: stylised sea. Gentle vertex waves, shallow colour and foam around the island,
// sparkles, fades into the horizon colour with distance.
Shader "Rubble/Sea"
{
    Properties
    {
        _Deep ("Deep", Color) = (0.1,0.55,0.85,1)
        _Shallow ("Shallow", Color) = (0.3,0.9,0.85,1)
        _Foam ("Foam", Color) = (1,1,1,1)
        _Horizon ("Horizon", Color) = (1,0.9,0.82,1)
        _IslandR ("Island Radius", Float) = 4.8
        _Splash ("Splash rings xyz=pos w=start time", Vector) = (0,0,0,-100)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep; half4 _Shallow; half4 _Foam; half4 _Horizon; float _IslandR; float4 _Splash;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float h : TEXCOORD1; };
            float Wave(float2 p, float t)
            {
                return sin(p.x * 0.55 + t * 1.3) * 0.12 + sin(p.y * 0.7 - t * 1.1 + p.x * 0.3) * 0.1 + sin((p.x + p.y) * 1.7 + t * 2.2) * 0.035;
            }
            V vert (A i)
            {
                V o;
                float3 wp = TransformObjectToWorld(i.pos.xyz);
                float t = _Time.y;
                float h = Wave(wp.xz, t);
                wp.y += h;
                o.wp = wp; o.h = h;
                o.pos = TransformWorldToHClip(wp);
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                float t = _Time.y;
                float r = length(i.wp.xz);
                float shore = saturate(1 - (r - _IslandR) / 5.0);
                half3 c = lerp(_Deep.rgb, _Shallow.rgb, shore * shore);
                c += (i.h * 0.9) * half3(0.5, 0.6, 0.6);
                // foam ring hugging the island, breathing in and out
                float fr = r - _IslandR - 0.35 - sin(t * 1.6 + atan2(i.wp.z, i.wp.x) * 5) * 0.12;
                float foam = saturate(1 - abs(fr) * 3.0);
                foam += saturate(1 - abs(r - _IslandR - 1.4 - sin(t * 1.2) * 0.25) * 6.0) * 0.45;
                // drifting foam streaks
                float s = sin(i.wp.x * 1.3 + sin(i.wp.z * 0.8 + t) * 1.5 + t * 0.6) * sin(i.wp.z * 1.1 - t * 0.5);
                foam += smoothstep(0.88, 0.97, s) * 0.5;
                // splash ring
                float age = t - _Splash.w;
                if (age > 0 && age < 1.2)
                {
                    float sd = length(i.wp.xz - _Splash.xz);
                    foam += saturate(1 - abs(sd - age * 3.0) * 4.0) * (1 - age / 1.2);
                }
                c = lerp(c, _Foam.rgb, saturate(foam));
                // fade into the horizon
                float dist = length(i.wp - GetCameraPositionWS());
                c = lerp(c, _Horizon.rgb, saturate((dist - 25.0) / 45.0));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
