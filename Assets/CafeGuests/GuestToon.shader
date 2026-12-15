Shader "SudalCafe/Heyseong/Guest Toon"
{
    Properties
    {
        _MainTex("Albedo", 2D) = "white" {}
        _NormalTex("Detail Normal", 2D) = "gray" {}
        _AO("Occlusion", 2D) = "white" {}
        _Mask("Shading and Outline Mask", 2D) = "white" {}
        _Shade("Form Normal", 2D) = "gray" {}
        _Closed("Closed Eyelids", 2D) = "white" {}
        _Sweep("Blink Sweep", 2D) = "black" {}
        _Line("Blink Line", 2D) = "black" {}
        _Tint("Surface Tint", Vector) = (1, 1, 1, 1)
        [Enum(SuitCat, 1, PoloCat, 2, Panda, 3, Rabbit, 4)] _Kind("Guest", Float) = 1
        [ToggleUI] _Head("Head Shading", Float) = 0
        [ToggleUI] _Body("Body Shading", Float) = 0
        [ToggleUI] _Flat("Flat Shading", Float) = 0
        [ToggleUI] _Baked("Use Form Normal Map", Float) = 0
        _Ink("Outline Width", Float) = 1
        _Blink("Blink", Range(0, 1)) = 1
        _Key("Key Light Direction (World)", Vector) = (.76, .588, .277, 0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"

        CGINCLUDE
        #include "UnityCG.cginc"

        static const float SUIT_CAT = 1;
        static const float POLO_CAT = 2;
        static const float PANDA = 3;
        static const float RABBIT = 4;

        sampler2D _MainTex, _NormalTex, _AO, _Mask, _Shade, _Closed, _Sweep, _Line;
        float3 _Tint, _Key;
        float _Kind, _Head, _Body, _Flat, _Baked, _Ink, _Blink;

        struct Input
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float4 tangent : TANGENT;
            float2 uv : TEXCOORD0;
            float2 eyeUV : TEXCOORD1;
            float3 wideNormal : TEXCOORD2;
            float3 inkNormal : TEXCOORD3;
            float3 bindPos : TEXCOORD4;
            float3 bindNormal : TEXCOORD5;
            float3 bindTangent : TEXCOORD6;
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
            return lerp(LuminanceValue(color).xxx, color, amount);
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
            };

            Output vert(Input v)
            {
                Output o;
                float width = (_Kind == PANDA ? .0032 : .0035) * _Ink * tex2Dlod(_Mask, float4(v.uv, 0, 0)).b;
                float3 direction = mul((float3x3)unity_WorldToObject, FrameNormal(v, v.inkNormal));
                float scale = length(unity_ObjectToWorld._m00_m10_m20);
                o.pos = UnityObjectToClipPos(v.vertex.xyz + direction * width * scale);
                o.uv = v.uv;

                return o;
            }

            float4 frag(Output i) : SV_Target
            {
                clip(_Ink - .5);
                float3 color = tex2D(_MainTex, i.uv).rgb * _Tint;

                if (_Kind == RABBIT && _Flat < .5) clip(LuminanceValue(color) - .028);

                float3 ink = _Kind == RABBIT ? float3(.04, .012, .005) : float3(.03, .008, .016);

                if (_Kind == PANDA) ink = float3(.034, .011, .014);

                return float4(lerp(ink, color, .08), 1);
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
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "AutoLight.cginc"

            struct Output
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;
                float3 bindPos : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float3 wideNormal : TEXCOORD3;
                float3 sphereNormal : TEXCOORD4;
                float3 axisX : TEXCOORD5;
                float3 axisY : TEXCOORD6;
                float3 axisZ : TEXCOORD7;
                float3 world : TEXCOORD8;
                SHADOW_COORDS(9)
            };

            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = float4(v.uv, v.eyeUV);
                o.bindPos = v.bindPos;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.wideNormal = FrameNormal(v, v.wideNormal);
                o.sphereNormal = FrameNormal(v, v.sphereNormal);

                float3 bitangent = cross(v.bindNormal, v.bindTangent);
                o.axisX = FrameNormal(v, float3(v.bindTangent.x, bitangent.x, v.bindNormal.x));
                o.axisY = FrameNormal(v, float3(v.bindTangent.y, bitangent.y, v.bindNormal.y));
                o.axisZ = FrameNormal(v, float3(v.bindTangent.z, bitangent.z, v.bindNormal.z));
                TRANSFER_SHADOW(o)

                return o;
            }

            float BlinkAmount()
            {
                float phase = frac((_Time.y + _Kind * .72) / 14.8) * 14.8;
                float start = phase >= 11.7 ? 11.7 : phase >= 7.3 ? 7.3 : phase >= 3 ? 3 : 0;
                float elapsed = phase - start;

                if (phase > 7.74 && phase < 8.2) elapsed -= .44;

                return _Blink * smoothstep(0, .108, elapsed) * (1 - smoothstep(.151, .375, elapsed));
            }

            float2 CatBlink(float3 pos, float blink, inout float3 color)
            {
                bool suit = _Kind == SUIT_CAT;
                float2 offset = float2(abs(pos.x), pos.y) - (suit ? float2(.148, 1.245) : float2(.137, 1.089));
                float x = offset.x / (suit ? .078 : .062);
                float y = offset.y + (suit ? .013 : .008) * x * x + .002 * x;
                float radius = length(float2(x, y / (suit ? .069 : .053)));
                float socket = suit ? (1 - smoothstep(1.055, 1.17, radius)) * smoothstep(.15, .18, pos.z)
                                    : (1 - smoothstep(1.045, 1.18, radius)) * smoothstep(.14, .17, pos.z);

                float arch = sqrt(max(0, 1 - x * x));
                float seam = suit ? -.025 + .024 * x * x : -.020 + .019 * x * x;
                float height = suit ? .070 : .054;
                float upper = lerp(height * arch, seam, blink);
                float lower = lerp(-height * arch, seam, smoothstep(.07, 1, blink));
                float distanceToLid = y - upper;
                float minWidth = suit ? .0005 : .00045;
                float aa = max(minWidth, .55 * fwidth(distanceToLid));
                float lowerAA = max(minWidth, .55 * fwidth(lower - y));
                float cover = max(smoothstep(-aa, aa, distanceToLid), smoothstep(-lowerAA, lowerAA, lower - y));
                float lid = socket * smoothstep(0, .14, blink) * lerp(cover, 1, smoothstep(.94, 1, blink));

                float3 fur;

                if (suit)
                {
                    float edge = 1.177 + (offset.x < 0 ? 14.4 : 3.36) * offset.x * offset.x;
                    float feather = max(.001, .6 * fwidth(pos.y - edge));
                    float dark = smoothstep(-feather, feather, pos.y - edge);
                    float2 cheek = float2((offset.x - .091) / .044, (pos.y - 1.154) / .034);
                    float blush = exp(-.5 * dot(cheek, cheek));
                    float3 cream = float3(.986, .913, .806) - blush * float3(0, .33, .32);
                    fur = lerp(cream, float3(.067, .043, .047), dark);
                }

                else
                {
                    float2 cheek = offset + float2(-.056, .086);
                    cheek.y -= .305 * cheek.x;
                    cheek /= float2(.0495, .0536);
                    float blush = exp(-.5 * dot(cheek, cheek));
                    float3 cream = float3(.952, .860, .716) - blush * float3(.043, .257, .246);
                    fur = pos.x < 0 ? cream : float3(.628, .330, .174);
                }

                float width = (suit ? .0026 + .0022 * blink : .0021 + .0014 * blink) * arch;
                float lash = socket * (1 - smoothstep(suit ? .89 : .90, 1, abs(x))) * smoothstep(.04, .48, blink)
                             * (1 - smoothstep(width - aa, width + aa, abs(distanceToLid)));
                float3 ink = suit ? float3(.009, .003, .002) : float3(.056, .016, .008);
                color = lerp(lerp(color, fur, lid), ink, lash);

                return float2(lid, lash);
            }

            float2 PandaBlink(float3 pos, float blink, inout float3 color)
            {
                float px = abs(pos.x);
                float x = (px - .1385) / .0675;
                float y = pos.y - 1.284 + .010 * x;
                float arch = sqrt(max(0, 1 - x * x));
                float seam = -.022 + .018 * x * x;
                float upper = lerp(.079 * arch, seam, blink);
                float lower = lerp(-.076 * arch, seam, smoothstep(.1, 1, blink));
                float aa = max(.0005, .56 * fwidth(y - upper));
                float lowerAA = max(.0005, .56 * fwidth(lower - y));
                float cover = max(smoothstep(-aa, aa, y - upper), smoothstep(-lowerAA, lowerAA, lower - y));

                float radius = length(float2(x, y / .078));
                float corner = (1 - smoothstep(.11, .16, px)) * (1 - smoothstep(1.23, 1.27, pos.y));
                float socket = smoothstep(.19, .22, pos.z)
                               * (1 - smoothstep(1.05 + .15 * corner, 1.165 + .25 * corner, radius));
                float lid = socket * smoothstep(0, .13, blink) * lerp(cover, 1, smoothstep(.93, 1, blink));

                float inner = .072 + 3.8 * (pos.y - 1.292) * (pos.y - 1.292);
                float bottom = 1.174 + 3.65 * (px - .212) * (px - .212);
                float sideDist = px - inner;
                float lowerDist = pos.y - bottom - corner * (.006 + .35 * (pos.z - .276));
                float roundness = max(0, .018 - abs(sideDist - lowerDist));
                float patchDist = min(sideDist, lowerDist) - roundness * roundness / (4 * .018);
                float feather = max(.001 + .002 * corner, .62 * fwidth(patchDist));
                float brown = smoothstep(-feather, feather, patchDist);
                float3 fur = lerp(float3(.985, .87, .734), float3(.095, .0365, .033), brown);

                float width = (.0029 + .0028 * blink) * arch;
                float lash = socket * (1 - smoothstep(.87, 1, abs(x))) * smoothstep(.05, .35, blink)
                             * (1 - smoothstep(width - aa, width + aa, abs(y - upper)));
                color = lerp(lerp(color, fur, lid), float3(.006, .002, .003), lash);

                return float2(lid, lash);
            }

            float2 RabbitBlink(float2 uv, float blink, inout float3 color)
            {
                float3 sweep = tex2D(_Sweep, uv).rgb;
                float2 edge = sweep.xy * 2.15 - .25;
                float weight = saturate(blink * 400);
                float cover = saturate((blink + .025 - min(edge.x, edge.y)) * 42);
                float lid = max(cover, saturate((blink - .91) * 11.12)) * sweep.z * weight;
                float lash = saturate(8.833 - abs(edge.x - blink) * 83.333) * tex2D(_Line, uv).r * weight;
                color = lerp(color, tex2D(_Closed, uv).rgb, lid);
                color = lerp(color, float3(.15328, .04767, .01047), lash);

                return float2(lid, lash);
            }

            float3 FurColor(float3 color, float3 pos, float mask)
            {
                bool panda = _Kind == PANDA;

                if (_Kind == RABBIT)
                {
                    color = AdjustSaturation(color, .86) * 1.02;

                    if (_Flat < .5)
                    {
                        float weight = .5 * mask * (1 - smoothstep(.02, .08, LuminanceValue(color)));
                        color = lerp(color, float3(.085, .06, .052), weight);
                    }

                    return color;
                }

                color = panda ? AdjustSaturation(color, .97) * .95 * float3(.98, .995, 1.02)
                              : AdjustSaturation(color, .98) * 1.04 * float3(.96, 1, .94);

                if (_Flat < .5 && _Head < .5 && (!panda || (abs(pos.x) <= .42 && pos.y >= .17)))
                {
                    float3 tint = panda ? float3(.08, .105, .18) : float3(.14, .15, .17);
                    float weight = (panda ? .2 : .62) * (1 - smoothstep(.02, .08, LuminanceValue(color)));
                    color = lerp(color, tint, weight);
                }

                return color;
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
                float3 map = tex2D(_Shade, i.uv.xy).rgb * 2 - 1;
                float weight = _Flat > .5 ? (_Kind == RABBIT ? 1 : .6) : .8;
                float3 form = _Baked > .5 ? normalize(-map.x * i.axisX + map.y * i.axisY + map.z * i.axisZ)
                                          : normalize(lerp(normal, normalize(i.wideNormal), weight));

                if (_Head > .5)
                {
                    float blend = _Kind == PANDA ? .86 : .55;
                    form = normalize(lerp(form, normalize(i.sphereNormal), blend));
                }

                return form;
            }

            float GuestShadow(float3 pos, float attenuation)
            {
                bool panda = _Kind == PANDA;
                float shadow = lerp(1, attenuation, panda ? .93 : 1);

                if (_Head > .5 && (_Kind == SUIT_CAT || panda))
                {
                    float jaw = pos.y + (panda ? .105 : .14) * length(pos.xz);
                    float height = panda ? .963 : .976;
                    float chin = 1 - (panda ? .8742 : .48) * (1 - smoothstep(.917, height, jaw));
                    shadow = min(lerp(1, shadow, smoothstep(height, height + .065, pos.y)), chin);
                }

                if (_Body > .5 && _Kind == SUIT_CAT)
                {
                    shadow = min(shadow, 1 - .46 * smoothstep(.852, .915, pos.y - 1.7 * pos.x * pos.x));
                }

                if (_Body > .5 && panda)
                {
                    float distanceToHead = length((pos - float3(0, 1.235, .005)) / float3(.4, .419, .39));
                    shadow = min(shadow, .07 + .93 * smoothstep(.95, 1.06, distanceToHead));
                }

                return shadow;
            }

            float3 ShadeColor(float3 color, float3 pos)
            {
                if (_Kind == RABBIT) return AdjustSaturation(color * float3(.77, .61, .66), 1.12);

                if (_Kind != PANDA) return AdjustSaturation(color * float3(.54, .4, .54), 1.22);

                float3 tint = float3(.625, .49, .56);
                float3 shade = AdjustSaturation(color * tint, 1.1);
                float neck = _Head > .5 ? 1 - smoothstep(.917, 1.028, pos.y)
                                       : smoothstep(.649, .869, pos.y) * (1 - smoothstep(.175, .4, length(pos.xz)));
                float weight = .84 * neck * smoothstep(.35, .73, LuminanceValue(color));

                return lerp(shade, tint * float3(1, .86, .745), weight);
            }

            float4 frag(Output i) : SV_Target
            {
                float3 base = tex2D(_MainTex, i.uv.xy).rgb * _Tint;
                float3 mask = tex2D(_Mask, i.uv.xy).rgb;
                bool rabbit = _Kind == RABBIT;
                bool panda = _Kind == PANDA;
                float2 eyelids = 0;

                if (_Head > .5)
                {
                    float blink = BlinkAmount();

                    if (_Kind == SUIT_CAT || _Kind == POLO_CAT)
                    {
                        if (blink > 0) eyelids = CatBlink(i.bindPos, blink, base);
                    }

                    else if (panda)
                    {
                        if (blink > 0) eyelids = PandaBlink(i.bindPos, blink, base);
                    }

                    else
                    {
                        eyelids = RabbitBlink(i.uv.zw, blink, base);
                    }
                }

                base = FurColor(base, i.bindPos, mask.r);
                float3 normal = DetailNormal(i);
                float3 form = ShadingNormal(i, normal);
                float light = dot(form, normalize(_Key));
                float threshold = _Head > .5 ? (rabbit ? -.5 : panda ? -.32 : -.2) : (panda ? .125 : .14);
                float softness = _Head > .5 ? (panda || rabbit ? .05 : .03) : (panda ? .043 : .012);
                float shadow = GuestShadow(i.bindPos, SHADOW_ATTENUATION(i));
                float lit = min(shadow, smoothstep(threshold - softness, threshold + softness, light));

                float ao = lerp(1, tex2D(_AO, i.uv.xy).r, panda ? 1 - eyelids.x : 1);
                lit = min(lit, panda ? smoothstep(.648, .732, ao) : smoothstep(.63, .67, ao));
                lit = lerp(1, lit, lerp(mask.r, 1, eyelids.x * (1 - eyelids.y)));

                float3 ambient = lerp(float3(.8, .7, .6), float3(.86, .89, .96), form.y * .5 + .5);
                float3 lighting = lerp(lerp(1, ambient, .12), float3(1, .98, .95), lit);
                float3 color = lerp(ShadeColor(base, i.bindPos), base, lit) * lighting;
                float3 view = normalize(UnityWorldSpaceViewDir(i.world));
                float rim = (1 - smoothstep(.025, .21, abs(dot(normal, view)))) * smoothstep(.08, .65, light);
                float3 rimColor = panda ? float3(1, .91, .81) : float3(1, .97, .94);
                rim *= mask.g * (1 - _Flat);
                color += rim * (rabbit ? .35 : panda ? .43 : 1) * lerp(1, base * 2, .35) * rimColor;

                return float4(max(color, base * .3), 1);
            }
            ENDCG
        }
    }
}
