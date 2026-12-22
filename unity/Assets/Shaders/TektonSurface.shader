// One surface shader for the generated world. World-metre triplanar texturing (no UV stretch, no seams between
// chunks), two scans blended by a vertex weight, a tint by another weight, sun + sky light in display-linear
// units (docs/LIGHTING.md). Vertex colour = the generator's weights (MeshBuilder W).
Shader "Tekton/Surface"
{
    Properties
    {
        _TexA("Scan A", 2D) = "white" {}
        _TexB("Scan B", 2D) = "white" {}
        _ColA("Anchor A", Color) = (0.6, 0.55, 0.5, 1)
        _ColB("Anchor B", Color) = (0.5, 0.45, 0.4, 1)
        _Tint("Tint", Color) = (0.4, 0.35, 0.3, 1)
        _ScaleA("Metres per tile A", Float) = 2
        _ScaleB("Metres per tile B", Float) = 2
        _BlendMask("Weight that brings in B", Vector) = (0, 0, 0, 0)
        _TintMask("Weight that brings in the tint", Vector) = (0, 0, 0, 0)
        _ValueMask("Weight that varies value", Vector) = (0, 0, 0, 0)
        _Wrap("Light wrap (foliage)", Float) = 0
        _Sea("Sea", Float) = 0
        _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _ColA, _ColB, _Tint, _BlendMask, _TintMask, _ValueMask;
        float _ScaleA, _ScaleB, _Wrap, _Sea, _Cull;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "TektonSky.hlsl"
            TEXTURE2D(_TexA); SAMPLER(sampler_TexA);
            TEXTURE2D(_TexB); SAMPLER(sampler_TexB);

            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float3 w : TEXCOORD2; };

            V vert(A i)
            {
                V o; o.wp = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.wp);
                o.n = TransformObjectToWorldNormal(i.n); o.w = i.col.rgb; return o;
            }
            float hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash2(i), hash2(i + float2(1, 0)), f.x), lerp(hash2(i + float2(0, 1)), hash2(i + float2(1, 1)), f.x), f.y);
            }
            // Triplanar sample, divided by the scan's own mean (its smallest mip) so the anchor sets the colour.
            float3 TriOne(TEXTURE2D_PARAM(t, s), float3 p, float3 bw)
            {
                return SAMPLE_TEXTURE2D(t, s, p.zy).rgb * bw.x + SAMPLE_TEXTURE2D(t, s, p.xz).rgb * bw.y + SAMPLE_TEXTURE2D(t, s, p.xy).rgb * bw.z;
            }
            // No scan is seen on one grid: two samples at different scales, mixed by slow noise, and from far off the scan
            // fades to its mean so no tiling can show.
            float3 Tri(TEXTURE2D_PARAM(t, s), float3 p, float3 bw, float mixn, float far)
            {
                float3 c = lerp(TriOne(TEXTURE2D_ARGS(t, s), p, bw), TriOne(TEXTURE2D_ARGS(t, s), p * 0.43 + 0.31, bw), mixn);
                float3 mean = SAMPLE_TEXTURE2D_LOD(t, s, float2(0.5, 0.5), 12).rgb;
                c = pow(max(c / max(mean, 0.02), 1e-4), 1.2);
                return lerp(c, 1, far);
            }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.n); if (!front) n = -n;
                float3 p = i.wp; float3 view = normalize(_WorldSpaceCameraPos - p);
                Light L = GetMainLight(TransformWorldToShadowCoord(p));
                float through = TekSun(p, L.direction);
                float3 skyUp = (_TekSkyHor + _TekSkyZen) * 0.5;
                if (_Sea > 0.5)
                {
                    // water body + the sky mirrored by Fresnel (IOR 1.33), held to 0.45; two scales of wave relief
                    float2 q = p.xz; float e = 0.6;
                    float hx = vnoise((q + float2(e, 0)) * 0.18) - vnoise((q - float2(e, 0)) * 0.18) + 0.35 * (vnoise((q + float2(e, 0)) * 1.4) - vnoise((q - float2(e, 0)) * 1.4));
                    float hz = vnoise((q + float2(0, e)) * 0.18) - vnoise((q - float2(0, e)) * 0.18) + 0.35 * (vnoise((q + float2(0, e)) * 1.4) - vnoise((q - float2(0, e)) * 1.4));
                    float fade = saturate(40 / max(distance(_WorldSpaceCameraPos, p), 1));
                    float3 wn = normalize(float3(-hx * 0.5 * fade, 1, -hz * 0.5 * fade));
                    float fr = 0.02 + 0.98 * pow(1 - saturate(dot(wn, view)), 5);
                    float3 body = float3(0.028, 0.125, 0.300) * (L.color * saturate(dot(wn, L.direction)) * L.shadowAttenuation * through + skyUp * _TekAmbTint);
                    float3 r = reflect(-view, wn); r.y = abs(r.y);
                    return half4(lerp(body, TekSky(r), saturate(fr) * 0.45), 1);
                }
                float3 bw = pow(abs(n), 4); bw /= (bw.x + bw.y + bw.z);
                float macro = vnoise(p.xz * 0.09 + p.y * 0.05), fine = vnoise(p.xz * 2.3 + p.y * 1.7);
                float mixn = smoothstep(0.3, 0.7, vnoise(p.xz * 0.21 + p.y * 0.17)), far = saturate((distance(_WorldSpaceCameraPos, p) - 50) / 250) * 0.85;
                float3 a = Tri(TEXTURE2D_ARGS(_TexA, sampler_TexA), p / _ScaleA, bw, mixn, far) * _ColA.rgb;
                float3 b = Tri(TEXTURE2D_ARGS(_TexB, sampler_TexB), p / _ScaleB + 0.37, bw, mixn, far) * _ColB.rgb;
                float k = dot(i.w, _BlendMask.xyz);
                float3 col = lerp(a, b, smoothstep(0.4, 0.8, k + (fine - 0.5) * 0.35 * step(0.001, k)));
                col = lerp(col, _Tint.rgb, saturate(dot(i.w, _TintMask.xyz) * _Tint.a * (0.7 + 0.6 * fine)));
                col *= 1 + (dot(i.w, _ValueMask.xyz) - 0.5 * dot(_ValueMask.xyz, 1)) * 0.5;
                col *= 0.92 + 0.16 * macro;
                float ndl = saturate((dot(n, L.direction) + _Wrap) / (1 + _Wrap));
                float3 sun = L.color * (L.shadowAttenuation * ndl * through);
                // no occlusion or bounce yet: the sky light is held to 0.5 to stand in for what walls and eaves hide
                float3 amb = lerp(_TekSkyGround * 0.5, skyUp, n.y * 0.5 + 0.5) * _TekAmbTint * 0.5
                           + L.color * (0.06 * (1 - 0.6 * n.y));   // warm light thrown back by the sunlit ground
                return half4(col * (sun + amb), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull [_Cull] ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert(float4 pos : POSITION, float3 n : NORMAL) : SV_POSITION
            {
                float3 wp = TransformObjectToWorld(pos.xyz); float3 wn = TransformObjectToWorldNormal(n);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(wp, wn, _LightDirection));
                #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return cs;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull [_Cull] ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            half4 frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
}
