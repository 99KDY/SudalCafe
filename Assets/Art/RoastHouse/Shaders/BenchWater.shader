// ScottieFox/caustic-volume (MIT) - Assets/Art/HeyseongCafe/caustic-volume-LICENSE.txt
Shader "SudalCafe/RoastHouse/Bench Water"
{
    Properties
    {
        [KeywordEnum(Surface, Side)] _Face ("Tank Face", Float) = 0
        _DeepColor ("Underwater Scatter", Color) = (.25,.71,.86,1)
        _Clarity ("Light After 1 m", Color) = (.62,.89,.96,1)
        _FloorColor ("Tank Floor", Color) = (.85,.83,.77,1)
        _CausticColor ("Caustic Light", Color) = (1,1,1,1)
        _Bright ("Brightness", Float) = 1
        _Murk ("Murkiness", Float) = 1
        _CausticGain ("Caustic Strength", Float) = 1
        _Scatter ("Light Shafts In Water", Float) = .2
        _WaterHalf ("Tank Half Size", Vector) = (1.475,.823,1.475,0)
        _InkClass ("Outline Class", Float) = 3
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry-1" }

        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile __ SUDAL_CREMA_WAVE SUDAL_CUP_WAKE
            #pragma shader_feature_local _FACE_SURFACE _FACE_SIDE
            #include "UnityCG.cginc"
            #include "RoomLight.cginc"

            #define WAVE_COUNT 24

            #if defined(SUDAL_CREMA_WAVE)
            #include "../../HeyseongOtter/Fever/CremaSurface.cginc"
            #elif defined(SUDAL_CUP_WAKE)
            sampler2D _CremaField;
            #endif

            static const float RIM_WIDTH = .03;
            static const float RIM_WAVE_SCALE = 2.5;

            float4 _DeepColor;
            float4 _Clarity;
            float4 _FloorColor;
            float4 _CausticColor;
            float _Bright;
            float _Murk;
            float _CausticGain;
            float _Scatter;
            float4 _WaterHalf;

            float4 _Waves[WAVE_COUNT];
            float _WaveAmp;
            float _WaterTime;
            sampler2D _Caustics;
            float4 _CausticShift;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 faceNormal : TEXCOORD2;
                float4 waterLight : TEXCOORD3;
            #if defined(_FACE_SIDE)
                float rimDepth : TEXCOORD4;
            #endif
            };

            float2 WaveSlope(float2 p)
            {
            #if defined(SUDAL_CREMA_WAVE)
                p.y = -p.y;
            #endif

                float2 g = 0;

                for (int k = 0; k < WAVE_COUNT; k++)
                {
                    float4 w = _Waves[k];
                    g += w.xy * (w.w * cos(dot(w.xy, p) + w.z));
                }

            #if defined(SUDAL_CREMA_WAVE)
                g.y = -g.y;
            #endif

                return g * _WaveAmp;
            }

            float WaveHeight(float2 p)
            {
                float h = 0;

                for (int k = 0; k < WAVE_COUNT; k++)
                {
                    float4 w = _Waves[k];
                    h += w.w * sin(dot(w.xy, p) + w.z);
                }

                return h * _WaveAmp;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);

                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);

                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                            lerp(Hash21(i + float2(0, 1)), Hash21(i + 1), f.x), f.y);
            }

            float3 ToWorld(float3 p)
            {
                return mul(unity_ObjectToWorld, float4(p, 1)).xyz;
            }

            float3 IndirectAt(float3 local, float3 n)
            {
                return RoomIndirect(ToPaintSpace(ToWorld(local)), n);
            }

            float3 LocalToWorldDir(float3 d)
            {
                return normalize(mul((float3x3)unity_ObjectToWorld, d));
            }

            float SunVisibility(float3 world)
            {
                if (_RoomSunDepthReady < .5) return 1;

                float3 c = mul(_RoomSunMatrix, float4(world, 1)).xyz;

                if (c.x < 0 || c.y < 0 || c.x > 1 || c.y > 1 || c.z > 1) return 1;

                float s = 0;
                float2 texel = 2.0 / _RoomSunDepthSize;

                for (int i = -1; i <= 1; i++)
                {
                    for (int j = -1; j <= 1; j++)
                    {
                        s += step(c.z - .0015, tex2Dlod(_RoomSunDepth, float4(c.xy + float2(i, j) * texel, 0, 0)).r);
                    }
                }

                return s / 9;
            }

            float3 CausticAt(float2 xz)
            {
                float2 uv = xz / _WaterHalf.xz * .5 + .5;

                return float3(tex2D(_Caustics, uv + _CausticShift.xy).r, tex2D(_Caustics, uv).r,
                              tex2D(_Caustics, uv - _CausticShift.xy).r);
            }

            float BoxHit(float3 o, float3 rd, out float3 nrm, out float kind)
            {
                float t = 1e4;
                kind = 0;
                nrm = float3(0, 1, 0);

            #if defined(_FACE_SIDE)
                if (rd.y < 0)
                {
                    float tf = (-_WaterHalf.y - o.y) / rd.y;

                    if (tf < t)
                    {
                        t = tf;
                        kind = 0;
                        nrm = float3(0, 1, 0);
                    }
                }

                if (rd.y > 0)
                {
                    float tu = -o.y / rd.y;

                    if (tu < t)
                    {
                        t = tu;
                        kind = 2;
                        nrm = float3(0, -1, 0);
                    }
                }
            #else
                t = (-_WaterHalf.y - o.y) / rd.y;
            #endif

                if (abs(rd.x) > 1e-4)
                {
                    float tx = (sign(rd.x) * _WaterHalf.x - o.x) / rd.x;

                    if (tx > 1e-4 && tx < t)
                    {
                        t = tx;
                        kind = 1;
                        nrm = float3(-sign(rd.x), 0, 0);
                    }
                }

                if (abs(rd.z) > 1e-4)
                {
                    float tz = (sign(rd.z) * _WaterHalf.z - o.z) / rd.z;

                    if (tz > 1e-4 && tz < t)
                    {
                        t = tz;
                        kind = 1;
                        nrm = float3(0, 0, -sign(rd.z));
                    }
                }

                return t;
            }

            float3 Absorption()
            {
                return -log(max(_Clarity.rgb, .02)) * _Murk;
            }

            float3 SunInWater(float3 sunLocal)
            {
                float3 s = refract(-sunLocal, float3(0, 1, 0), 1 / 1.33);

                return s.y < -.05 ? s : normalize(float3(s.x, -.05, s.z));
            }

            float3 LightAt(float3 hit, float3 nrm, float causticAmount, float3 sunLocal)
            {
                float3 sunIn = SunInWater(sunLocal);
                float3 surface = hit - sunIn * (hit.y / sunIn.y);
                float vis = SunVisibility(ToWorld(float3(surface.x, 0, surface.z)));
            #if defined(SUDAL_CREMA_WAVE)
                vis *= LightTransmission(surface.xz, sunLocal);
            #endif
                float3 trans = exp(-Absorption() * length(hit - surface));
                float ndl = max(dot(nrm, -sunIn), 0);
                float3 caustic = max(lerp(1, CausticAt(hit.xz), causticAmount * _CausticGain), 0);
                float3 sun = _RoomSunColor.rgb * vis * ndl * trans * caustic * _CausticColor.rgb * 1.05;
                float3 ambient = IndirectAt(float3(hit.x, 0, hit.z), float3(0, 1, 0)) *
                                 exp(-Absorption() * -hit.y * .6);

                float3 moon = caustic * float3(.085, .303, .47) * trans * max(ndl, .2);

                return sun + ambient * .42 + moon * _RoomEvening;
            }

            float3 ShadeEnd(float3 hit, float3 nrm, float kind, float3 rd, float3 sunLocal)
            {
                float3 color = 0;

                if (kind < .5)
                {
                    float wallDistance = min(_WaterHalf.x - abs(hit.x), _WaterHalf.z - abs(hit.z));
                    float grain = .93 + .14 * ValueNoise(hit.xz * 23) + .05 * ValueNoise(hit.xz * 3.1);
                    color = _FloorColor.rgb * grain * LightAt(hit, nrm, 1, sunLocal) *
                            lerp(.8, 1, smoothstep(0, .3, wallDistance));
                }

                else
                {
                    float along = abs(nrm.x) > .5 ? hit.z : hit.x;
                    bool wood = hit.y >= -.17 || hit.y <= -_WaterHalf.y + .03 || abs(along) >= _WaterHalf.x - .01;

                    UNITY_BRANCH
                    if (wood)
                    {
                        color = float3(.11, .055, .035) * (RoomLuma(IndirectAt(hit, nrm)) * .8 + .2);
                    }

                    else
                    {
                        float3 ro = refract(rd, nrm, 1.33);

                        if (dot(ro, ro) < .1) ro = reflect(rd, nrm);

                        color = IndirectAt(hit, LocalToWorldDir(ro)) * .75;
                    }
                }

                return color;
            }

            float SunAverage()
            {
                float v = 0;

                for (int i = 0; i < 5; i++)
                {
                    float2 s = i == 0 ? float2(0, 0)
                                      : float2(i == 1 ? .6 : i == 2 ? -.6 : 0, i == 3 ? .6 : i == 4 ? -.6 : 0) *
                                        _WaterHalf.x;
                    v += SunVisibility(ToWorld(float3(s.x, 0, s.y))) / 5;
                }

                return .4 + .6 * v;
            }

            float3 UnderColor(float3 o, float3 rd, float3 sunLocal, float2 pixel, float4 waterLight)
            {
                float3 nrm;
                float kind;
                float t0 = BoxHit(o, rd, nrm, kind);
                float3 hit = o + rd * t0;
                float3 k = Absorption();
                float3 sunIn = SunInWater(sunLocal);
                float vis = waterLight.w;
                float3 ambient = waterLight.xyz;
                float g = .55;
                float mu = dot(rd, sunIn);
                float phaseBase = 1 + g * g - 2 * g * mu;
                float phase = (1 - g * g) * rsqrt(phaseBase) / phaseBase;
            #if defined(SHADER_API_MOBILE)
                const int steps = 6;
            #else
                const int steps = 12;
            #endif

                float dt = t0 / steps;
                float jitter = frac(52.9829189 * frac(dot(pixel, float2(.06711056, .00583715))));
            #if defined(SUDAL_CREMA_WAVE)
                float shade = LightTransmission(o.xz - sunIn.xz * (_WaterHalf.y / -sunIn.y), sunLocal);
                vis *= lerp(0.19, 0.91, shade);
            #endif
                float3 extinction = k + .8 * _Scatter;
                float3 stepTransmit = exp(-extinction * dt);
                float3 transmit = exp(-extinction * t0);
                float3 absorption = k / -sunIn.y;
                float3 sunStep = exp((absorption * rd.y - extinction) * dt);
                float3 sunlight = _RoomSunColor.rgb * _CausticColor.rgb * vis * phase * .4;
                sunlight *= exp(absorption * (o.y + rd.y * dt * jitter));
                float3 scatter = 0;
                float2 slope = sunIn.xz / sunIn.y;
                float2 start = o.xz - slope * (_WaterHalf.y + o.y);
                float2 stepUV = (rd.xz - slope * rd.y) * dt;
                float2 scale = .5 / _WaterHalf.xz;
                float2 firstUV = (start + stepUV * jitter) * scale + .5;
                stepUV *= scale;

                for (int i = 0; i < steps; i++)
                {
                    float d = max(-(o.y + rd.y * dt * (i + jitter)), 0);
                    float2 uv = firstUV + stepUV * i;
                    float inside = all(abs(uv - .5) <= .5) ? 1 : 0;
                    float c = lerp(1, tex2Dbias(_Caustics, float4(uv, 0, .3)).r, inside);
                    float beam = lerp(1, c * c * .55, smoothstep(0, _WaterHalf.y, d) * .95);
                    scatter += sunlight * beam;
                    sunlight *= sunStep;
                }

                float3 acc = _DeepColor.rgb * (scatter * (1 - stepTransmit) + ambient * (1 - transmit));
                float3 col = 0;

                if (kind > 1.5)
                {
                    float2 gw = WaveSlope(hit.xz);
                    float3 nDown = -normalize(float3(-gw.x, 1, -gw.y));
                    float3 tr = refract(rd, nDown, 1.33);
                    float f = 1;
                    float3 above = 0;

                    if (dot(tr, tr) > .01)
                    {
                        f = .02 + .98 * pow(1 - max(dot(tr, -nDown), 0), 5);
                        above = min(RoomEnv(LocalToWorldDir(tr), ToPaintSpace(ToWorld(hit))), 2.2) * .9;
                    }

                    float3 rr = reflect(rd, nDown);
                    rr = normalize(float3(rr.x, min(rr.y, -.01), rr.z));
                    float3 n2;
                    float k2;
                    float t1 = BoxHit(hit + rr * .002, rr, n2, k2);

                    if (k2 > 1.5) k2 = 1;

                    float3 t1Transmit = exp(-extinction * t1);
                    float3 mirror = ShadeEnd(hit + rr * t1, n2, k2, rr, sunLocal) * t1Transmit +
                                    _DeepColor.rgb * (_RoomSunColor.rgb * _CausticColor.rgb * vis * .3 + ambient) *
                                    (1 - t1Transmit);
                    col = lerp(above, mirror, f);
                }

                else
                {
                    col = ShadeEnd(hit, nrm, kind, rd, sunLocal);
                }

                return acc + transmit * col;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.local = v.vertex.xyz;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.faceNormal = normalize(v.normal);
                o.waterLight = float4(IndirectAt(float3(0, 0, 0), float3(0, 1, 0)) * .4, SunAverage());

            #if defined(_FACE_SIDE)
                float amplitude = 0;

                for (int k = 0; k < WAVE_COUNT; k++)
                {
                    amplitude += _Waves[k].w;
                }

                o.rimDepth = amplitude * abs(_WaveAmp) * RIM_WAVE_SCALE + RIM_WIDTH;
            #endif

                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 p = i.local;
                float3 cameraLocal = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz;
                float3 v = normalize(cameraLocal - p);
                float3 sunLocal = normalize(mul((float3x3)unity_WorldToObject, _RoomSunDir.xyz));
                float3 paint = ToPaintSpace(i.world);

            #if defined(_FACE_SIDE)
                float3 faceN = i.faceNormal;
                float d = -p.y;

                UNITY_BRANCH
                if (d < i.rimDepth)
                {
                    d += WaveHeight(p.xz) * RIM_WAVE_SCALE;
                    clip(d);
                }

                float3 rd = refract(-v, faceN, 1 / 1.33);

                if (dot(rd, rd) < .1) rd = -v;

                float3 col = UnderColor(p, rd, sunLocal, i.pos.xy, i.waterLight);
                float f = .04 + .96 * pow(1 - max(dot(faceN, v), 0), 5);
                float3 reflected = LocalToWorldDir(reflect(-v, faceN));
                col = lerp(col, min(RoomEnv(reflected, paint), 2.2) * .7, f * .7);

                float along = abs(faceN.x) > .5 ? p.z : p.x;

                UNITY_BRANCH
                if (d < .008)
                {
                    float3 rim = _CausticColor.rgb * RoomLuma(RoomIndirect(paint, float3(0, 1, 0))) * 1.6;
                    col = lerp(col, rim, (1 - smoothstep(0, .008, d)) * .85);
                }

                col *= lerp(.8, 1, smoothstep(.008, RIM_WIDTH, d));
                float edge = min(_WaterHalf.x - abs(along), _WaterHalf.y + p.y);

                UNITY_BRANCH
                if (edge < .03)
                {
                    col += _DeepColor.rgb * RoomLuma(RoomIndirect(paint, LocalToWorldDir(faceN))) *
                           (1 - smoothstep(0, .03, edge)) * .7;
                }

                return float4(col * _Bright, 1);
            #else
                float t = _WaterTime;
                float2 g = WaveSlope(p.xz);

            #if defined(SUDAL_CREMA_WAVE) || defined(SUDAL_CUP_WAKE)
                float2 uv = p.xz / (2.0 * _WaterHalf.xz) * float2(1, -1) + 0.5;
                float4 swell = tex2D(_CremaField, uv);
            #if defined(SUDAL_CUP_WAKE)
                g += clamp(swell.xy, -0.23, 0.23) * float2(1, -1);
            #else
                g += swell.xy * float2(1, -1);
            #endif
            #endif

                float3 n = normalize(float3(-g.x, 1, -g.y));
                float3 rd = refract(-v, n, 1 / 1.33);
                float3 under = UnderColor(p, rd, sunLocal, i.pos.xy, i.waterLight);
                float cosv = max(dot(n, v), 0);
                float f = .02 + .98 * pow(1 - cosv, 5);
                float3 r = reflect(-v, n);
                float3 env = min(RoomEnv(LocalToWorldDir(r), paint), 2.2) * .75;
                float3 col = lerp(under, env, f);

                UNITY_BRANCH
                if (_RoomEvening > 0)
                {
                    float3 reflected = LocalToWorldDir(r);
                #if defined(SHADER_API_MOBILE)
                    float glow = RoomLampReflection(paint, reflected);
                    float lamps = glow * (.35 + 1.18 * glow);
                #else
                    float lamps = 0;

                    for (int k = 0; k < ROOM_MAX_LAMPS; k++)
                    {
                        if (k >= (int)_RoomLampCount) break;

                        float3 delta = _RoomLamps[k].xyz - paint;
                        float alignment = saturate(dot(normalize(delta), reflected));
                        float edge = (alignment - 1) * 133;
                        lamps += .31 * exp2(edge) + 2.2 * exp2(edge * 6.8);
                    }

                #endif
                    col += float3(1, .61, .21) * lamps * _RoomEvening * (f + .17);
                }

                float rs = dot(r, sunLocal);
                const float minGlintAlignment = .65;

                UNITY_BRANCH
                if (rs > minGlintAlignment)
                {
                    float2 gs;
                    gs.x = ValueNoise(p.xz * 90 + t * 1.7) - ValueNoise(p.xz * 90 + float2(.13, 0) + t * 1.7);
                    gs.y = ValueNoise(p.xz * 90 - t * 1.5 + 7) - ValueNoise(p.xz * 90 + float2(0, .13) - t * 1.5 + 7);
                    float3 n2 = normalize(float3(-g.x - gs.x * .25, 1, -g.y - gs.y * .25));
                    float highlight = pow(rs, 2500) * 1.6 + pow(rs, 250) * .08;
                    float2 cell = floor(p.xz * 80);
                    float twinkle = step(.6, Hash21(cell + floor(t * 7 + Hash21(cell) * 7)));
                    float spark = smoothstep(.993, .999, dot(reflect(-v, n2), sunLocal)) * twinkle * 5;

                    UNITY_BRANCH
                    if (highlight + spark > 0)
                    {
                        float vis = SunVisibility(i.world);
                        col += _RoomSunColor.rgb * vis * (highlight + spark) * (f * 3 + .3);
                    }
                }

            #if defined(SUDAL_CREMA_WAVE)
                col = CremaSurface(col, p.xz, g, r, swell.zw);
            #elif defined(SUDAL_CUP_WAKE)
                half3 tint = swell.z * half3(.303, .942, .807) + swell.w * half3(.199, .819, .947);
                half sheen = smoothstep(.018, .094, length(swell.xy));
                half edge = 1 - exp(-(swell.z + swell.w) * 1.17);
                col = lerp(col, col * half3(.41, .61, .55) + .055 * env, .43 * sheen);
                col *= 1 - .23 * edge;
                col += tint * (.357 + .078 * i.waterLight.w) + .038 * sheen * lerp(_RoomEnvLow, _RoomEnvHigh, .35).rgb;
            #endif

                float e = min(_WaterHalf.x - abs(p.x), _WaterHalf.z - abs(p.z));
                col = lerp(col, col * 1.35 + _CausticColor.rgb * .08, 1 - smoothstep(.006, .02, e));

                return float4(col * _Bright, 1);
            #endif
            }
            ENDCG
        }
    }
}
