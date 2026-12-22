// The mist of tools/lookdev/mist.py as a full-screen URP pass (FullScreenPassRendererFeature, depth required).
// Same maths: three layers (air, sea, drift) of density * exp(-height / depth), integrated exactly per step over
// 36 steps even in log distance, the last two broken by slow 3D value noise; the cloud-gap map lights the mist
// so shafts agree with the pools on the ground; torn cloud over the sky; then exposure and the shoulder.
// Heights are metres above the street (world y, the slice origin is the street). Python is z-up, this is y-up.
Shader "Tekton/Mist"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off
        Pass
        {
            Name "Mist"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "TektonSky.hlsl"

            float3 _TekMistCol, _TekGlow, _TekGlowP;   // glow power, amount, base
            float3 _TekSea, _TekDrift;                  // density at height 0, depth, size of the breaks
            float _TekAir, _TekClear, _TekMistOn, _TekClouds, _TekExposure, _TekKnee;
            float3 _TekHaze;
            #define TEK_FAR 14000.0
            #define TEK_STEPS 36

            float H3(int3 i, uint seed)
            {
                uint k = (uint)(i.x * 73856093) ^ (uint)(i.y * 19349663) ^ (uint)(i.z * 83492791) ^ seed;
                k = (k ^ (k >> 13)) * 1274126177u; return float((k ^ (k >> 16)) & 0xFFFFu) / 65535.0;
            }
            float Noise(float3 p, uint seed)
            {
                float3 fl = floor(p); int3 i = (int3)fl; float3 f = p - fl; f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(H3(i, seed), H3(i + int3(1, 0, 0), seed), f.x), lerp(H3(i + int3(0, 1, 0), seed), H3(i + int3(1, 1, 0), seed), f.x), f.y),
                            lerp(lerp(H3(i + int3(0, 0, 1), seed), H3(i + int3(1, 0, 1), seed), f.x), lerp(H3(i + int3(0, 1, 1), seed), H3(i + int3(1, 1, 1), seed), f.x), f.y), f.z);
            }
            float Breaks(float3 p, float size, uint seed, float lo, float hi)
            {
                float3 q = float3(p.x, p.z, p.y);   // python order: east, north, up
                float n = 0.65 * Noise(q / float3(size, size, size * 0.35), seed) + 0.35 * Noise(q / float3(size * 0.31, size * 0.31, size * 0.12) + 7.3, seed + 1u);
                float t = saturate((n - lo) / (hi - lo)); return t * t * (3 - 2 * t);
            }
            // Mean of exp(-z / depth) over a segment from height za to zb, and where along it most of it lies.
            void Layer(float za, float zb, float depth, out float m, out float f)
            {
                za = clamp(za, -12, 4000); zb = clamp(zb, -12, 4000);
                float ea = exp(-za / depth), eb = exp(-zb / depth), dz = (zb - za) / depth;
                if (abs(dz) < 1e-3) { m = (ea + eb) * 0.5; f = 0.5; }
                else { m = (ea - eb) / dz; f = saturate((log(max(2 / (ea + eb), 1e-9)) * depth - za) / (dz * depth)); }
            }
            float Fbm(float3 q, uint seed)
            {
                return 0.5 * Noise(q * 0.9, seed) + 0.26 * Noise(q * 2.1 + 3.1, seed + 1u) + 0.14 * Noise(q * 4.7 + 9.7, seed + 2u)
                     + 0.07 * Noise(q * 10.3 + 5.5, seed + 3u) + 0.03 * Noise(q * 23.0 + 2.2, seed + 4u);
            }
            // Torn cloud over the plain sky: dark bellies, edges lit towards the sun.
            float3 HeavySky(float3 rgb, float3 d, float3 toSun)
            {
                float up = max(d.y, 0.02); float3 q = float3(d.x / (up + 0.10), d.z / (up + 0.10), 0);
                q.x += 0.6 * Noise(q * 1.3 + 4, 14u);
                float n = Fbm(q, 5u); float3 toward = float3(toSun.x, toSun.z, 0);
                float lit = saturate((n - Fbm(q + toward * 0.10, 5u)) * 7 + 0.35);
                float c = saturate((n - 0.36) / 0.26); c = c * c * (3 - 2 * c) * saturate(d.y * 9);
                float s = saturate(dot(d, toSun)), s3 = s * s * s;
                float3 belly = float3(0.115, 0.155, 0.18), edge = float3(0.62, 0.60, 0.55) * (1 - s3) + float3(1.5, 1.0, 0.58) * s3;
                float3 sky = rgb + float3(1.0, 0.62, 0.32) * (0.55 * pow(s, 10) + 0.9 * pow(s, 90));
                return sky * (1 - c * 0.93) + (belly + (edge - belly) * pow(lit, 1.6) * (0.35 + 0.65 * s)) * c * 0.93;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float3 col = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
                float raw = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                bool sky = raw < 1e-7; float dd = sky ? 0.5 : raw;
                #else
                bool sky = raw > 0.9999999; float dd = lerp(UNITY_NEAR_CLIP_VALUE, 1, sky ? 0.5 : raw);
                #endif
                float3 eye = _WorldSpaceCameraPos;
                float3 wp = ComputeWorldSpacePosition(uv, dd, UNITY_MATRIX_I_VP);
                float3 d = normalize(wp - eye); float dist = sky ? TEK_FAR : min(length(wp - eye), TEK_FAR);
                float3 toSun = normalize(_MainLightPosition.xyz);
                float3 base = col;
                if (sky) { base = TekSky(d); if (_TekClouds > 0.5) base = HeavySky(base, d, toSun); }
                float3 outc;
                if (_TekMistOn > 0.5)
                {
                    float t0 = _TekClear, span = log(max(dist, t0 * 1.001) / t0), T = 1, lit = 0, full = 0, a = t0;
                    for (int k = 0; k < TEK_STEPS; k++)
                    {
                        float b = t0 * exp(span * (k + 1) / TEK_STEPS), za = eye.y + d.y * a, zb = eye.y + d.y * b, lw, f;
                        Layer(za, zb, 900.0, lw, f); float od = _TekAir * lw * (b - a);
                        float3 mid = eye + d * ((a + b) * 0.5);
                        Layer(za, zb, _TekSea.y, lw, f); float t = a + (b - a) * f;
                        od += _TekSea.x * lw * (0.3 + 1.1 * Breaks(eye + d * t, _TekSea.z, 11u, 0.25, 0.75)) * saturate((t - 18) / 110) * (b - a);
                        Layer(za, zb, _TekDrift.y, lw, f);
                        if (lw > 1e-3 && a < 900)
                        {
                            t = a + (b - a) * f;
                            od += _TekDrift.x * lw * Breaks(eye + d * t, _TekDrift.z, 23u, 0.36, 0.72) * saturate((t - 5) / 14) * (b - a);
                        }
                        float e = exp(-od), st = T * (1 - e); T *= e; full += st; lit += st * TekSun(mid, toSun); a = b;
                    }
                    float s = pow(saturate(dot(d, toSun)), _TekGlowP.x) * _TekGlowP.y + _TekGlowP.z;
                    float3 air = _TekMistCol * (full - lit * min(s, 1)) + _TekGlow * s * lit;
                    outc = base * T + air;
                }
                else
                {
                    // clear weather: aerial haze, clear for 30 m (docs/LIGHTING.md)
                    float T = sky ? 1 : exp(-max(dist - 30, 0) / 4200.0);
                    outc = base * T + _TekHaze * (1 - T);
                }
                float3 x = max(outc * _TekExposure, 0); float kn = _TekKnee;
                x = x <= kn ? x : kn + (1 - kn) * (1 - exp(-(x - kn) / (1 - kn)));
                return half4(x, 1);
            }
            ENDHLSL
        }
    }
}
