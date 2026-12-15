Shader "SudalCafe/Heyseong/Suit Cat Toon"
{
    Properties
    {
        _MainTex("Albedo", 2D) = "white" {}
        _NormalTex("Detail Normal", 2D) = "gray" {}
        _AO("Occlusion", 2D) = "white" {}
        _Mask("Shading and Outline Mask", 2D) = "white" {}
        _Tint("Surface Tint", Vector) = (1, 1, 1, 1)
        [HideInInspector] _InkClass("Ink Class", Float) = 8
        [ToggleUI] _Head("Head Shading", Float) = 0
        [ToggleUI] _Body("Body Shading", Float) = 0
        [ToggleUI] _Flat("Flat Shading", Float) = 0
        [ToggleUI] _Tail("Tail", Float) = 0
        [ToggleUI] _Cup("Cup", Float) = 0
        _Ink("Outline Width (px)", Range(0, 6)) = 3.5
        _InkDepth("Outline Depth", Range(0, .06)) = .03
        _Glow("Soft Light", Range(0, 1)) = .2
        _Blink("Blink", Range(0, 1)) = 1
        _EyeClose("Eye Closure", Range(0, 1)) = 0
        _MouthOpen("Mouth Opening", Range(0, 1)) = 0
        _Purse("Lip Purse", Range(0, 1)) = 0
        _Smile("Smile", Range(0, 1)) = 0
        _Key("Key Light Direction (Local)", Vector) = (.25, .587785, .769421, 0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"

        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _MainTex, _NormalTex, _AO, _Mask;
        float3 _Tint, _Key;
        float _Head, _Body, _Flat, _Ink, _Blink;
        float _Tail, _Cup, _InkDepth, _Glow;
        float _EyeClose, _MouthOpen, _Purse, _Smile;

        struct Input
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float4 tangent : TANGENT;
            float2 uv : TEXCOORD0;
            float3 wideNormal : TEXCOORD2;
            float3 inkNormal : TEXCOORD3;
            float3 bindPos : TEXCOORD4;
            float3 sphereNormal : TEXCOORD7;
        };

        float3 FrameNormal(Input v, float3 direction)
        {
            float3 tangent = v.tangent.xyz;
            float3 bitangent = cross(v.normal, tangent);

            return UnityObjectToWorldNormal(tangent * direction.x + bitangent * direction.y + v.normal * direction.z);
        }

        float LuminanceValue(float3 color)
        {
            return dot(color, float3(.2126, .7152, .0722));
        }

        float3 AdjustSaturation(float3 color, float amount)
        {
            return max(0, lerp(LuminanceValue(color).xxx, color, amount));
        }

        float SoftLight(float3 pos)
        {
            if (_Head > .5)
            {
                float2 eye = float2(abs(pos.x) - .148, pos.y - 1.245);
                float eyes = exp2(-dot(eye, eye) * 43);
                float muzzle = 1 - smoothstep(1.125, 1.42, pos.y);
                float center = exp2(-pos.x * pos.x * 47);
                float light = .13 + .19 * eyes + .195 * muzzle + .115 * center;
                light *= 1 - .46 * _EyeClose * eyes;

                return light * smoothstep(-.03, .24, pos.z);
            }

            if (_Body > .5)
            {
                float cuff = smoothstep(.24, .46, abs(pos.x));
                float collar = smoothstep(.66, .92, pos.y);

                return .085 + .085 * collar + .055 * cuff;
            }

            return .022 * _Flat + .09 * _Cup;
        }

        float3 Grade(float3 color)
        {
            float3 value = pow(max(0, color), 1.0 / 2.2);
            value = lerp(value, value * value * (3 - 2 * value), .12);
            float luma = LuminanceValue(value);
            value += lerp(float3(-.003, 0, .009), float3(.007, .003, -.005), smoothstep(.2, .8, luma));

            return pow(max(0, lerp(luma.xxx, value, 1.02)), 2.2);
        }
        ENDCG

        Pass
        {
            Name "Ink"
            Cull Front

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float light : TEXCOORD1;
            };

            Output vert(Input v)
            {
                Output o;
                float3 view = UnityObjectToViewPos(v.vertex);
                float4 pos = mul(UNITY_MATRIX_P, float4(view, 1));
                float3 normal = _Cup > .5 ? UnityObjectToWorldNormal(v.normal) : FrameNormal(v, v.inkNormal);
                float2 axis = mul((float3x3)UNITY_MATRIX_V, normal).xy;
                float2 direction = normalize(axis + .00001);
                direction.y *= _ProjectionParams.x;
                float scale = clamp(4.8 / max(pos.w, .001), .45, 1);
                float width = _Ink * tex2Dlod(_Mask, float4(v.uv, 0, 0)).b * scale;
                pos.xy += direction * width * 2 * pos.w / _ScreenParams.xy;
                float4 offset = mul(UNITY_MATRIX_P, float4(view.xy, view.z - _InkDepth, 1));
                pos.z = offset.z / offset.w * pos.w;
                o.pos = pos;

                float light = SoftLight(v.bindPos);
                float facing = dot(normal, UnityObjectToWorldDir(_Key));
                o.light = light * smoothstep(-.75, .18, facing);
                o.uv = v.uv;

                return o;
            }

            float4 frag(Output i) : SV_Target
            {
                clip(_Ink - .001);

                float3 color = tex2D(_MainTex, i.uv).rgb * _Tint;
                float3 ink = float3(.03, .008, .016);
                float3 stroke = lerp(ink, AdjustSaturation(color, 1.35) * .3, .08);
                float edge = _Head > .5 ? .62 : .45;
                float glow = _Cup > .5 ? .28 : i.light * edge;

                return float4(Grade(stroke + _Glow * glow * float3(1, .91, .83)), 1);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 bindPos : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float3 wideNormal : TEXCOORD3;
                float3 sphereNormal : TEXCOORD4;
                float3 world : TEXCOORD5;
                float3 key : TEXCOORD6;
            };

            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.uv;
                o.bindPos = _Cup > .5 ? v.vertex.xyz : v.bindPos;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.wideNormal = _Cup > .5 ? o.normal : FrameNormal(v, v.wideNormal);
                o.sphereNormal = _Head > .5 ? FrameNormal(v, v.sphereNormal) : o.normal;
                o.key = UnityObjectToWorldDir(_Key);

                if (_Cup > .5)
                {
                    float3 right = UnityObjectToWorldDir(float3(1, 0, 0));
                    float3 forward = cross(right, float3(0, 1, 0));
                    o.key = right * _Key.x + float3(0, _Key.y, 0) + forward * _Key.z;
                }

                return o;
            }

            float BlinkAmount()
            {
                float phase = frac((_Time.y + .72) / 14.8) * 14.8;
                float start = phase >= 11.7 ? 11.7 : phase >= 7.3 ? 7.3 : phase >= 3 ? 3 : 0;
                float elapsed = phase - start;

                if (phase > 7.74 && phase < 8.2)
                {
                    elapsed -= .44;
                }

                float blink = _Blink * smoothstep(0, .108, elapsed) * (1 - smoothstep(.151, .375, elapsed));

                return max(blink, _EyeClose);
            }

            float2 CatBlink(float3 pos, float blink, inout float3 base)
            {
                float dx = abs(pos.x) - 0.148;
                float x = dx / 0.078;
                float y = pos.y - 1.245 + 0.013 * x * x + 0.002 * x;
                float r = length(float2(x, y / 0.069));
                float socket = (1.0 - smoothstep(1.055, 1.17, r)) * smoothstep(0.15, 0.18, pos.z);
                float arch = sqrt(max(0.0, 1.0 - x * x));
                float joy = smoothstep(0.0, 0.52, _EyeClose);
                float seam = lerp(-0.025 + 0.024 * x * x, 0.012 - 0.029 * x * x - 0.004 * x, joy);
                float upper = lerp(0.070 * arch, seam, blink);
                float closure = smoothstep(0.07, 1.0, blink);
                float lower = lerp(-0.070 * arch, seam, closure);
                float dist = y - upper;
                float aa = max(0.0005, 0.55 * fwidth(dist));
                float lowerAA = max(0.0005, 0.55 * fwidth(lower - y));
                float cover = max(smoothstep(-aa, aa, dist), smoothstep(-lowerAA, lowerAA, lower - y));
                float lidMix = socket * smoothstep(0.0, 0.14, blink) * lerp(cover, 1.0, smoothstep(0.94, 1.0, blink));

                float edge = 1.177 + (dx < 0.0 ? 14.4 : 3.36) * dx * dx;
                float cheekTop = lerp(-0.070, seam, closure);
                float furDist = pos.y - edge;
                furDist = lerp(furDist, min(furDist, y - cheekTop), joy);
                float feather = max(0.001, 0.6 * fwidth(furDist));
                float dark = smoothstep(-feather, feather, furDist);
                float2 cheek = float2((dx - 0.091) / 0.044, (pos.y - 1.154) / 0.034);
                float3 cream = float3(0.986, 0.913, 0.806) - exp(-0.5 * dot(cheek, cheek)) * float3(0.0, 0.33, 0.32);
                base = lerp(base, lerp(cream, float3(0.067, 0.043, 0.047), dark), lidMix);

                float width = (0.0026 + 0.0022 * blink) * arch;
                width += joy * 0.008 * arch * arch;
                float crescent = smoothstep(width - 2.0 * aa, width, dist)
                               * (1.0 - smoothstep(width + 0.009 * arch - aa, width + 0.009 * arch + aa, dist));
                base = lerp(base, cream, socket * joy * crescent * smoothstep(0.65, 1.0, blink));
                float lineMix = socket * (1.0 - smoothstep(0.89, 1.0, abs(x))) * smoothstep(0.04, 0.48, blink)
                        * (1.0 - smoothstep(width - aa, width + aa, abs(dist)));
                base = lerp(base, float3(.009, .003, .002), lineMix);

                return float2(lidMix, lineMix);
            }

            void DrawMouth(float3 pos, inout float3 base, inout float aoWeight)
            {
                float jaw = _MouthOpen;
                float grin = _Smile;
                float purse = _Purse;
                float motion = max(jaw, grin);
                float mouthAA = .52 * max(fwidth(pos.x), fwidth(pos.y));

                if (motion <= 0 || pos.z <= .21 || abs(pos.x) >= .13 || pos.y >= 1.163)
                {
                    return;
                }

                float ax = abs(pos.x);
                float y = pos.y;
                float aa = clamp(mouthAA, .00038, .0035);
                float activeMouth = smoothstep(0.0, 0.065, motion) * smoothstep(0.21, 0.255, pos.z);
                float erase = (1.0 - smoothstep(0.081, 0.096, ax)) * (1.0 - smoothstep(0.024, 0.036, abs(y - 1.121)));
                float3 fur = float3(0.986, 0.913, 0.806);
                float3 mouth = lerp(base, fur, erase);

                float w = lerp(0.074 + 0.012 * grin + 0.007 * jaw, 0.036, purse);
                float x = ax / w;
                float t = min(1.0, x);
                float corner = 1.129 + 0.011 * grin * (1.0 - purse);
                float drop = (0.015 + 0.003 * grin) * 4.0 * t * (1.0 - t) * (0.73 + 0.54 * t) * (1.0 - purse);
                float top = corner - drop;

                float h = max(0.0001, 0.127 * jaw);
                float centerDrop = 0.5 * h * purse;
                float ry = h - centerDrop;
                float2 q = float2(x, (min(0.0, y - top - drop * smoothstep(0.0, 0.245, jaw)) + centerDrop) / ry);
                float radius = max(0.0001, length(q));
                float bottomDist = (radius - 1.0) * radius / max(length(q / float2(w, ry)), 0.001);
                bottomDist = max(bottomDist, ax - w);
                float lip = max(y - top, bottomDist);

                if (ax >= w && y >= corner)
                {
                    lip = length(float2(ax - w, y - corner + centerDrop));
                }

                float stroke = 0.0022 + 0.0009 * motion;
                float3 ink = float3(0.045, 0.012, 0.009);
                float depth = clamp((corner - y) / h, 0.0, 1.0);
                float3 inside = lerp(float3(0.225, 0.044, 0.058), float3(0.48, 0.102, 0.104),
                    smoothstep(0.1, 0.68, depth));

                float tongueY = corner - h * 0.42 - 0.008 * (1.0 - jaw);
                float tongue = y - tongueY + h * 0.47 * x * x;
                float3 pink = lerp(float3(0.79, 0.207, 0.21), float3(0.96, 0.32, 0.27),
                    smoothstep(0.0, 0.55, -tongue / h));
                float tongueMask = (1 - smoothstep(-aa, aa, tongue)) * smoothstep(.08, .28, jaw);
                inside = lerp(inside, pink, tongueMask * (1 - purse));

                float size = lerp(0.55, 1.0, smoothstep(0.24, 0.78, jaw));
                float down = corner - y - 0.014;
                float tooth = abs(ax - w * 0.666 + down * 0.11) - 0.012 * size + down * 0.425;
                float2 tip = float2(ax - w * 0.666 + 0.00265 * size, down - 0.024 * size);

                if (tip.y > 0.0)
                {
                    tooth = length(tip) - .0018 * size;
                }

                float3 enamel = lerp(float3(0.83, 0.68, 0.55), float3(1.0, 0.965, 0.85),
                    smoothstep(0.004, 0.012, down));

                float3 fang = lerp(enamel, ink, smoothstep(-aa, aa, tooth + 0.00132));
                float showTeeth = smoothstep(0.035, 0.12, jaw) * (1.0 - smoothstep(0.0, 0.24, purse));
                inside = lerp(inside, fang, (1.0 - smoothstep(-aa, aa, tooth - 0.00132)) * showTeeth);
                float3 fill = lerp(inside, ink, smoothstep(-stroke - aa, -stroke + aa, lip));
                float painted = 1.0 - smoothstep(stroke - aa, stroke + aa, lip);
                mouth = lerp(mouth, fill, painted);
                base = lerp(base, mouth, activeMouth);
                aoWeight *= 1.0 - activeMouth * erase;
            }

            float3 FurColor(float3 color)
            {
                color = AdjustSaturation(color, .98) * 1.04 * float3(.96, 1, .94);

                if (_Flat < .5 && _Head < .5)
                {
                    float weight = .62 * (1 - smoothstep(.02, .08, LuminanceValue(color)));
                    color = lerp(color, float3(.14, .15, .17), weight);
                }

                float high = max(color.r, max(color.g, color.b));
                float low = min(color.r, min(color.g, color.b));
                float saturation = (high - low) / max(high, .001);
                float weight = smoothstep(.12, .35, saturation) * (1 - smoothstep(.75, .95, saturation));
                float luma = LuminanceValue(color);
                float contrast = lerp(1, luma * (3 - 2 * luma), .042 * weight);

                return AdjustSaturation(color, 1 + .12 * weight) * contrast;
            }

            float3 ShadowColor(float3 color)
            {
                float3 shade = float3(.54, .4, .54);
                float high = max(color.r, max(color.g, color.b));
                float3 tint = pow(max(0, color / max(.001, high)), .6);
                tint *= LuminanceValue(shade) / max(.001, LuminanceValue(tint));

                return AdjustSaturation(color * lerp(shade, tint, .22), 1.22);
            }

            float3 DetailNormal(Output i)
            {
                float3 normal = normalize(i.normal);
                float3 dx = ddx(i.world);
                float3 dy = ddy(i.world);
                float2 du = ddx(i.uv.xy);
                float2 dv = ddy(i.uv.xy);
                float3 a = cross(dy, normal);
                float3 b = cross(normal, dx);
                float3 tangent = a * du.x + b * dv.x;
                float3 bitangent = a * du.y + b * dv.y;
                float2 detail = tex2D(_NormalTex, i.uv.xy).xy * 2 - 1;
                float scale = rsqrt(max(1e-14, max(dot(tangent, tangent), dot(bitangent, bitangent))));

                return normalize(normal + .12 * (tangent * detail.x + bitangent * detail.y) * scale);
            }

            float3 ShadingNormal(Output i, float3 normal)
            {
                float weight = _Flat > .5 ? .6 : .8;
                float3 form = normalize(lerp(normal, normalize(i.wideNormal), weight));

                if (_Head > .5)
                {
                    form = normalize(lerp(form, normalize(i.sphereNormal), .55));
                }

                return form;
            }

            float GuestShadow(float3 pos)
            {
                if (_Head > .5)
                {
                    float jaw = pos.y + .14 * length(pos.xz);

                    return 1 - .48 * (1 - smoothstep(.917, .976, jaw));
                }

                if (_Body > .5)
                {
                    return 1 - .46 * smoothstep(.852, .915, pos.y - 1.7 * pos.x * pos.x);
                }

                return 1;
            }

            float4 frag(Output i) : SV_Target
            {
                float3 base = tex2D(_MainTex, i.uv).rgb * _Tint;
                float3 mask = tex2D(_Mask, i.uv).rgb;
                float2 eyelids = 0;
                float aoWeight = 1;

                if (_Head > .5)
                {
                    float blink = BlinkAmount();

                    if (blink > 0)
                    {
                        eyelids = CatBlink(i.bindPos, blink, base);
                    }

                    DrawMouth(i.bindPos, base, aoWeight);
                }

                base = FurColor(base);
                float3 normal = (_Flat > .5 || _Tail > .5) ? normalize(i.normal) : DetailNormal(i);
                float3 form = ShadingNormal(i, normal);
                float light = dot(form, normalize(i.key));
                float threshold = _Head > .5 ? -.2 : .14;
                float softness = _Head > .5 ? .03 : .012;
                float shadow = GuestShadow(i.bindPos);

                if (_Cup > .5)
                {
                    shadow = smoothstep(-.059, -.055, i.bindPos.y);
                }

                if (_Tail > .5 && _Key.z > .001)
                {
                    float3 local = mul(unity_WorldToObject, float4(i.world, 1)).xyz;
                    float2 plane = local.xy - local.z * _Key.xy / _Key.z;
                    float radius = length((plane - float2(0, .91)) / float2(.48, .88));
                    shadow *= smoothstep(.96, 1.03, radius);
                }

                float lit = min(shadow, smoothstep(threshold - softness, threshold + softness, light));
                float ao = lerp(1, tex2D(_AO, i.uv).r, aoWeight);
                lit = min(lit, smoothstep(.63, .67, ao));
                float receive = lerp(mask.r, 1, eyelids.x * (1 - eyelids.y));
                lit = lerp(1, lit, receive);

                float3 ambient = lerp(float3(.8, .7, .6), float3(.86, .89, .96), form.y * .5 + .5);
                float3 lighting = lerp(lerp(1, ambient, .12), float3(1, .98, .95), lit);
                float3 color = lerp(ShadowColor(base), base, lit) * lighting;
                float grad = smoothstep(threshold, threshold + .9, light);
                color *= 1 - float3(.07, .15, .15) * (.14 * (1 - grad) * lit * receive);
                color = max(color, base * .3);

                float3 view = normalize(UnityWorldSpaceViewDir(i.world));
                float edge = 1 - smoothstep(.025, .14, abs(dot(normal, view)));
                float rim = edge * smoothstep(-.03, .38, light) * lerp(.15, 1, lit);
                rim = max(rim, smoothstep(.91, .99, 1 - abs(dot(form, view))) * smoothstep(.06, .36, light));
                color += .1 * rim * mask.g * (1 - _Flat) * lerp(1, base * 2, .35) * float3(1, .95, .89);

                float bright = smoothstep(.81, .974, LuminanceValue(color));
                float glow = SoftLight(i.bindPos) * lerp(.18, 1, smoothstep(-.35, .3, light));
                float intensity = _Cup > .5 ? .16 : .96;
                color += _Glow * float3(1, .98, .87) * lerp(glow, intensity, bright);

                return float4(Grade(color), 1);
            }
            ENDCG
        }
    }
}
