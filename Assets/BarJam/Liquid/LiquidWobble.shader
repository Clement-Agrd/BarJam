Shader "BarJam/LiquidWobble"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,1,1,0.7)
        _Smoothness ("Smoothness", Range(0,1)) = 0.95
        _YMin ("Liquid Y Min (object space)", Float) = 0
        _YMax ("Liquid Y Max (object space)", Float) = 1
        _Wobble ("Wobble slope (world x,z)", Vector) = (0,0,0,0)
        _IdleWave ("Idle wave amplitude", Float) = 0.15
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Smoothness;
                float _YMin;
                float _YMax;
                float4 _Wobble;
                float _IdleWave;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 pivotWS = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float heightWS = length(float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21)) * (_YMax - _YMin);
                float t = saturate((IN.positionOS.y - _YMin) / max(_YMax - _YMin, 1e-5));
                float top = smoothstep(0.55, 1.0, t);

                float2 slope = _Wobble.xz;
                // idle ripple so the liquid is never perfectly still
                float2 rel = posWS.xz - pivotWS.xz;
                float ang = atan2(rel.y, rel.x);
                float idle = sin(_Time.y * 2.3 + ang * 2.0) * _IdleWave;
                slope += float2(sin(_Time.y * 1.7), cos(_Time.y * 1.3)) * _IdleWave * 0.5;

                posWS.xz += slope * heightWS * 0.08 * t * t;          // body leans
                posWS.y += dot(slope, rel) * top;                      // surface tilts
                posWS.y += idle * heightWS * 0.05 * top;              // surface ripples

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(IN.positionWS));
                if (dot(n, v) < 0) n = -n;
                Light l = GetMainLight();
                half ndl = saturate(dot(n, l.direction)) * 0.7h + 0.3h;
                half3 diffuse = _BaseColor.rgb * l.color * ndl;
                half3 gi = SampleSH(n) * _BaseColor.rgb;
                half rough = 1.0h - _Smoothness;
                half3 refl = GlossyEnvironmentReflection(reflect(-v, n), rough, 1.0h);
                half fres = pow(1.0h - saturate(dot(n, v)), 4.0h);
                half3 h = normalize(l.direction + v);
                half spec = pow(saturate(dot(n, h)), 120.0h) * _Smoothness;
                half3 col = diffuse + gi * 0.5h + refl * (0.04h + fres * 0.6h) + l.color * spec;
                half alpha = saturate(_BaseColor.a + fres * 0.3h);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
