Shader "Hidden/SudalCafe/RoastHouse/Screen Finish"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "RoomLight.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _InkNormals;
    UNITY_DECLARE_DEPTH_TEXTURE(_InkDepth);
    float4x4 _InkProjInv;
    float4x4 _InkCamToWorld;
    float4 _InkCamPos;
    float4 _InkRes;
    float _InkOrtho;

    // View-space position in Unity units (camera looks down -z).
    float3 ViewPosition(float2 uv)
    {
        float raw = SAMPLE_DEPTH_TEXTURE_LOD(_InkDepth, float4(uv, 0, 0));

    #if !defined(UNITY_REVERSED_Z)
        raw = raw * 2 - 1;
    #endif

        float4 p = mul(_InkProjInv, float4(uv * 2 - 1, raw, 1));

        return p.xyz / p.w;
    }

    float3 PaintView(float2 uv)
    {
        return ViewPosition(uv) * _RoomUnit;
    }

    float Noise(float2 pixel)
    {
        return frac(52.9829189 * frac(dot(pixel, float2(.06711056, .00583715))));
    }
    ENDCG

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        // 0: contact shade
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment frag

            float _ProjScale;
            float _AOOtter;

            float4 frag(v2f_img i) : SV_Target
            {
                float4 nc = tex2D(_InkNormals, i.uv);

                if (nc.a < .5) return 1;

                float3 p = PaintView(i.uv);
                float3 n = normalize(nc.xyz);
                float r = .42;
                float rPix = _InkOrtho > .5 ? r * _ProjScale : r * _ProjScale / max(-p.z, .1);
                rPix = min(rPix, .12);
                float phi = Noise(i.pos.xy) * 6.2831;
                float occ = 0;

                for (int s = 0; s < 14; s++)
                {
                    float k = (s + .5) / 14;
                    float a = s * 2.39996 + phi;
                    float2 o = float2(cos(a), sin(a)) * sqrt(k) * rPix * float2(_InkRes.y / _InkRes.x, 1);
                    float3 v = PaintView(i.uv + o) - p;
                    float d2 = dot(v, v);
                    occ += max(0, dot(n, v) - .012 * (-p.z * .02 + 1)) / (d2 + .02) *
                           (1 - smoothstep(r * r * .6, r * r * 1.4, d2));
                }

                float ao = saturate(1 - occ / 14 * .55);

                if (abs(nc.a - 3) < .5) ao = lerp(1, ao, .3);

                if (abs(nc.a - 2) < .5) ao = lerp(1, ao, _AOOtter);

                return float4(ao, 0, 0, 1);
            }
            ENDCG
        }

        // 1: depth-aware blur
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment frag

            float4 _BlurDirection;

            float4 frag(v2f_img i) : SV_Target
            {
                float d0 = PaintView(i.uv).z;
                float4 sum = 0;
                float weights = 0;

                for (int s = -4; s <= 4; s++)
                {
                    float2 uv = i.uv + _BlurDirection.xy * s;
                    float dz = abs(PaintView(uv).z - d0) / max(abs(d0), .2);
                    float w = exp(-(s * s) / 10.0) * exp(-dz * dz * 900);
                    sum += tex2D(_MainTex, uv) * w;
                    weights += w;
                }

                return sum / weights;
            }
            ENDCG
        }

        // 2: sun shafts and room haze, marched from the camera through the room box
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment frag

            float4 _RoomMin;
            float4 _RoomMax;
            float4 _Haze;
            float _ShaftDensity;
            float _ShaftForward;
            float _ShaftBias;

            float SunLit(float3 world)
            {
                float3 c = mul(_RoomSunMatrix, float4(world, 1)).xyz;

                if (c.x < 0 || c.y < 0 || c.x > 1 || c.y > 1 || c.z > 1) return 0;

                return step(c.z - _ShaftBias, tex2Dlod(_RoomSunDepth, float4(c.xy, 0, 0)).r);
            }

            float4 frag(v2f_img i) : SV_Target
            {
                if (_RoomSunDepthReady < .5) return 0;

                float4 nc = tex2D(_InkNormals, i.uv);
                float3 pv = ViewPosition(i.uv);
                float3 pw = mul(_InkCamToWorld, float4(pv, 1)).xyz;
                float3 ro = _InkOrtho > .5 ? mul(_InkCamToWorld, float4(pv.xy, 0, 1)).xyz : _InkCamPos.xyz;
                float3 rd = pw - ro;
                float tMax = length(rd);
                rd /= tMax;

                if (nc.a < .5) tMax = 60 / _RoomUnit;

                // March only inside the room, keeping a thin gap off walls and ceiling so they do not glow.
                float gap = .08 / _RoomUnit;
                float3 inv = 1 / rd;
                float3 t0 = (_RoomMin.xyz + float3(gap, 0, gap) - ro) * inv;
                float3 t1 = (_RoomMax.xyz - gap - ro) * inv;
                float3 tn = min(t0, t1);
                float3 tf = max(t0, t1);
                float a = max(max(tn.x, tn.y), max(tn.z, 0));
                float b = min(min(tf.x, tf.y), min(tf.z, tMax));

                if (b <= a) return 0;

                float3 haze = _Haze.rgb * (b - a) * _RoomUnit;
                const int steps = 40;
                float dt = (b - a) / steps;
                float jitter = Noise(i.pos.xy);
                float acc = 0;

                for (int s = 0; s < steps; s++)
                {
                    acc += SunLit(ro + rd * (a + (s + jitter) * dt));
                }

                float mu = dot(rd, _RoomSunDir.xyz);
                float g = _ShaftForward;
                float hg = (1 - g * g) / pow(1 + g * g - 2 * g * mu, 1.5) / 12.566;
                float phase = lerp(.0796, hg, .75);
                float3 shafts = _RoomSunColor.rgb * acc * dt * _RoomUnit * _ShaftDensity * phase * 12.566;

                return float4(shafts + haze, 1);
            }
            ENDCG
        }

        // 3: bright parts for the glow
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag

            float _Threshold;

            float4 frag(v2f_img i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb;
                float l = max(c.r, max(c.g, c.b));
                float k = clamp(l - _Threshold, 0, 1.2);
                k = k * k / (4 * 1.2 + 1e-4) + max(l - _Threshold - 1.2, 0);

                return float4(c * k / max(l, 1e-4), 1);
            }
            ENDCG
        }

        // 4: glow down-sample
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag

            float4 frag(v2f_img i) : SV_Target
            {
                float2 t = _MainTex_TexelSize.xy;
                float3 c = tex2D(_MainTex, i.uv).rgb * .25;
                c += (tex2D(_MainTex, i.uv + t * float2(-1, -1)).rgb + tex2D(_MainTex, i.uv + t * float2(1, -1)).rgb +
                      tex2D(_MainTex, i.uv + t * float2(-1, 1)).rgb + tex2D(_MainTex, i.uv + t * float2(1, 1)).rgb) *
                     .125;
                c += (tex2D(_MainTex, i.uv + t * float2(-2, 0)).rgb + tex2D(_MainTex, i.uv + t * float2(2, 0)).rgb +
                      tex2D(_MainTex, i.uv + t * float2(0, -2)).rgb + tex2D(_MainTex, i.uv + t * float2(0, 2)).rgb) *
                     .0625;

                return float4(c, 1);
            }
            ENDCG
        }

        // 5: glow up-sample added onto the finer level
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag

            sampler2D _BaseTex;

            float4 frag(v2f_img i) : SV_Target
            {
                float2 t = _MainTex_TexelSize.xy;
                float3 c = tex2D(_MainTex, i.uv + t * float2(-1, -1)).rgb + tex2D(_MainTex, i.uv + t * float2(1, -1)).rgb +
                           tex2D(_MainTex, i.uv + t * float2(-1, 1)).rgb + tex2D(_MainTex, i.uv + t * float2(1, 1)).rgb;
                c += 2 * (tex2D(_MainTex, i.uv + t * float2(-1, 0)).rgb + tex2D(_MainTex, i.uv + t * float2(1, 0)).rgb +
                          tex2D(_MainTex, i.uv + t * float2(0, -1)).rgb + tex2D(_MainTex, i.uv + t * float2(0, 1)).rgb);
                c += 4 * tex2D(_MainTex, i.uv).rgb;

                return float4(tex2D(_BaseTex, i.uv).rgb + c / 16, 1);
            }
            ENDCG
        }

        // 6: ink lines, contact shade, shafts, glow, tone and colour
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment frag

            static const float GUEST_INK_CLASS = 8;

            sampler2D _ShadeTex;
            sampler2D _FogTex;
            sampler2D _GlowTex;
            float _LineWidth;
            float _Lines;
            float _AOStrength;
            float _Exposure;
            float _Glow;
            float _Saturation;
            float _Knee;
            float _Vignette;
            float _OtterClean;
            float4 _OtterTint;
            float4 _LineTone;
            float4 _ShadowTint;
            float4 _LiftTint;
            float4 _GainTint;
            float4 _AOTint;
            float4 _Backdrop;

            float3 Shoulder(float3 x)
            {
                float3 k = _Knee;

                return lerp(x, k + (1 - k) * (1 - exp(-(x - k) / (1 - k))), step(k, x));
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float3 col = tex2D(_MainTex, i.uv).rgb;
                float2 uv = i.uv;

            #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) uv.y = 1 - uv.y;
            #endif

                float4 nc = tex2D(_InkNormals, uv);
                float cls = floor(nc.a + .5);

                if (cls == GUEST_INK_CLASS) return float4(col, 1);

                float3 p0 = PaintView(uv);
                float3 n0 = normalize(nc.xyz);
                float dist = length(p0);

                if (cls > .5)
                {
                    // Ink: silhouettes against farther surfaces, folded edges, and borders between object kinds.
                    float2 px = _LineWidth / _InkRes.xy;
                    float sil = 0;
                    float crease = 0;

                    for (int s = 0; s < 8; s++)
                    {
                        float a = s * .7853982;
                        float2 o = float2(cos(a), sin(a)) * px;
                        float4 ni = tex2D(_InkNormals, uv + o);
                        float ci = floor(ni.a + .5);

                        if (ci == GUEST_INK_CLASS || (abs(ci - 2) < .5 && abs(cls - 2) > .5)) continue;

                        float3 pi = PaintView(uv + o);
                        float far = step(pi.z, p0.z - 1e-4);
                        float pd = abs(dot(pi - p0, n0)) / max(-p0.z, .3);
                        float background = step(ni.a, .5);
                        float2 threshold = cls > 6.5 ? float2(.05, .11) : float2(.006, .02);
                        sil = max(sil, max(far * smoothstep(threshold.x, threshold.y, pd), background));

                        if (abs(ci - cls) > .5 && far > .5) sil = 1;

                        if (s == 0 || s == 2)
                        {
                            float c = 1 - dot(n0, normalize(ni.xyz));
                            crease = max(crease, smoothstep(.16, .36, c) * step(.5, ni.a));
                        }
                    }

                    float creaseWeight = cls > 3.5 && cls < 4.5 ? 0 : (cls > 6.5 ? 0 : cls > 4.5 ? .35 : .78);
                    float silWeight = cls > 2.5 && cls < 3.5 ? .55 : (cls > 6.5 ? .55 : cls > 4.5 ? .5 : 1);

                    if (abs(cls - 2) < .5)
                    {
                        silWeight = 0;
                        creaseWeight = 0;
                    }

                    float fade = smoothstep(7, 22, dist);
                    float ink = max(sil * silWeight, crease * creaseWeight) * lerp(1, .5, fade) * _Lines;
                    col = lerp(col, col * _LineTone.rgb, ink);
                    float ao = tex2D(_ShadeTex, uv).r;
                    col *= lerp(_AOTint.rgb, 1, lerp(1, ao, _AOStrength));
                }
                else
                {
                    col = _Backdrop.rgb * (1 - .18 * length(uv - .5));
                }

                float otterK = abs(cls - 2) < .5 ? _OtterClean : 0;
                float3 raw = col;
                col += tex2D(_FogTex, uv).rgb;
                col += tex2D(_GlowTex, uv).rgb * _Glow;
                col *= _Exposure;
                col = Shoulder(col);
                float l = dot(col, float3(.2126, .7152, .0722));
                col = lerp(l, col, _Saturation);
                col *= lerp(_ShadowTint.rgb, 1, smoothstep(0, .45, l));
                col = col * _GainTint.rgb + _LiftTint.rgb * (1 - l);
                col = lerp(col, Shoulder(raw * _Exposure) * _OtterTint.rgb, otterK);
                col *= 1 - _Vignette * smoothstep(.35, 1.05, length((uv - .5) * float2(_InkRes.x / _InkRes.y, 1) * 1.05));
                col = saturate(col);

                float3 display = LinearToGammaSpace(col) + (Noise(i.pos.xy) - .5) / 255;

                return float4(GammaToLinearSpace(saturate(display)), 1);
            }
            ENDCG
        }
    }
}
