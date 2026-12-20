Shader "Arena/FireFlight"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ FIRE_MEDIUM FIRE_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings { float4 pos : SV_POSITION; float3 flame : TEXCOORD0; };
            Varyings vert(float3 pos : POSITION, float3 data : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(pos);
                o.flame = data;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // x across flight, y behind the head. Animate the wake, never the hit point.
                float x = input.flame.x;
                float y = input.flame.y;
                float t = input.flame.z + _Time.y * 9.0;
                float back = max(0.0, y);
                float width = saturate(1.0 - back * 0.275);
                float d = dot(input.flame.xy, input.flame.xy);
                float core = saturate(1.0 - d * 1.8);
                float heat = saturate(1.0 - d);
                float bend = 0.0;
                #if defined(FIRE_MEDIUM) || defined(FIRE_HIGH)
                    bend = sin(t - back * 3.2) * min(back, 1.0) * 0.19;
                    width *= 0.92 + 0.08 * sin(t * 1.4 - back * 4.0);
                #endif
                float wake = saturate(width - abs(x - bend)) * step(0.0, y);
                #if defined(FIRE_HIGH)
                    float fork = abs(x + 0.32 * sin(t * 0.71 - back * 2.1));
                    wake = max(wake, saturate(width * 0.78 - fork) * step(0.0, y));
                    core = max(core, saturate(1.0 - abs(x - bend) * 3.5 - back * 0.65) * step(0.0,y));
                #endif
                heat = max(heat, wake);
                half alpha = smoothstep(0.0, 0.18, heat);
                half3 col = lerp(half3(0.47,0.025,0.003), half3(1,0.30,0.01), saturate(heat * 1.9));
                col = lerp(col, half3(1,0.96,0.55), saturate(core + heat * 0.36));
                half4 result = half4(col * alpha, alpha);
                #if defined(FIRE_HIGH)
                    float u = frac(t * 0.125);
                    float2 spark = float2(abs(x) - (0.49 + 0.48*u), y - (0.65 + 2.65*u));
                    half a = saturate(1.0 - dot(spark,spark) * 58.0) * (4.0*u*(1.0-u));
                    result += half4(1,0.72,0.16,1) * (a * (1.0 - result.a));
                #endif
                return result;
            }
            ENDHLSL
        }
    }
}
