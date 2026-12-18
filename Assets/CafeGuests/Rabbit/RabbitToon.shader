Shader "SudalCafe/Heyseong/Rabbit Toon"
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
        [HideInInspector] _InkClass("Ink Class", Float) = 8
        [ToggleUI] _Head("Head Shading", Float) = 0
        [ToggleUI] _Flat("Flat Shading", Float) = 0
        [ToggleUI] _Baked("Use Form Normal Map", Float) = 0
        _Ink("Outline Width", Float) = 1
        _Blink("Automatic Blink", Range(0, 1)) = 1
        _EyeClose("Eye Closure", Range(0, 1)) = 0
        _Key("Key Light Direction (Local)", Vector) = (.5868, .6428, .4924, 0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"

        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _MainTex, _NormalTex, _AO, _Mask, _Shade, _Closed, _Sweep, _Line;
        float3 _Tint, _Key;
        float _Head, _Flat, _Baked, _Ink, _Blink, _EyeClose;

        struct Input
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float4 tangent : TANGENT;
            float2 uv : TEXCOORD0;
            float2 eyeUV : TEXCOORD1;
            float3 wideNormal : TEXCOORD2;
            float3 inkNormal : TEXCOORD3;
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
                float width = .0035 * _Ink * tex2Dlod(_Mask, float4(v.uv, 0, 0)).b;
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

                if (_Flat < .5) clip(LuminanceValue(color) - .028);

                float3 ink = float3(.04, .012, .005);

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

            struct Output
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;
                float3 key : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float3 wideNormal : TEXCOORD3;
                float3 sphereNormal : TEXCOORD4;
                float3 axisX : TEXCOORD5;
                float3 axisY : TEXCOORD6;
                float3 axisZ : TEXCOORD7;
                float3 world : TEXCOORD8;
            };

            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = float4(v.uv, v.eyeUV);
                o.key = UnityObjectToWorldDir(_Key);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.wideNormal = FrameNormal(v, v.wideNormal);
                o.sphereNormal = FrameNormal(v, v.sphereNormal);

                float3 bitangent = cross(v.bindNormal, v.bindTangent);
                o.axisX = FrameNormal(v, float3(v.bindTangent.x, bitangent.x, v.bindNormal.x));
                o.axisY = FrameNormal(v, float3(v.bindTangent.y, bitangent.y, v.bindNormal.y));
                o.axisZ = FrameNormal(v, float3(v.bindTangent.z, bitangent.z, v.bindNormal.z));

                return o;
            }

            float BlinkAmount()
            {
                float phase = frac((_Time.y + 2.88) / 14.8) * 14.8;
                float start = phase >= 11.7 ? 11.7 : phase >= 7.3 ? 7.3 : phase >= 3 ? 3 : 0;
                float elapsed = phase - start;

                if (phase > 7.74 && phase < 8.2) elapsed -= .44;

                float blink = _Blink * smoothstep(0, .108, elapsed) * (1 - smoothstep(.151, .375, elapsed));

                return max(saturate(_EyeClose), blink);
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

            float3 FurColor(float3 color, float mask)
            {
                color = AdjustSaturation(color, .86) * 1.02;

                if (_Flat < .5)
                {
                    float weight = .5 * mask * (1 - smoothstep(.02, .08, LuminanceValue(color)));
                    color = lerp(color, float3(.085, .06, .052), weight);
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
                float weight = _Flat > .5 ? 1 : .8;
                float3 form = _Baked > .5 ? normalize(-map.x * i.axisX + map.y * i.axisY + map.z * i.axisZ)
                                          : normalize(lerp(normal, normalize(i.wideNormal), weight));

                if (_Head > .5)
                {
                    form = normalize(lerp(form, normalize(i.sphereNormal), .55));
                }

                return form;
            }

            float4 frag(Output i) : SV_Target
            {
                float3 base = tex2D(_MainTex, i.uv.xy).rgb * _Tint;
                float3 mask = tex2D(_Mask, i.uv.xy).rgb;
                float2 eyelids = 0;

                if (_Head > .5) eyelids = RabbitBlink(i.uv.zw, BlinkAmount(), base);

                base = FurColor(base, mask.r);
                float3 normal = DetailNormal(i);
                float3 form = ShadingNormal(i, normal);
                float light = dot(form, i.key);
                float threshold = _Head > .5 ? -.5 : .14;
                float softness = _Head > .5 ? .05 : .012;
                float lit = smoothstep(threshold - softness, threshold + softness, light);
                float ao = lerp(1, tex2D(_AO, i.uv.xy).r, 1 - eyelids.x);
                lit = min(lit, smoothstep(.63, .67, ao));
                lit = lerp(1, lit, lerp(mask.r, 1, eyelids.x * (1 - eyelids.y)));

                float3 ambient = lerp(float3(.8, .7, .6), float3(.86, .89, .96), form.y * .5 + .5);
                float3 lighting = lerp(lerp(1, ambient, .12), float3(1, .98, .95), lit);
                float3 shade = AdjustSaturation(base * float3(.77, .61, .66), 1.12);
                float3 color = lerp(shade, base, lit) * lighting;
                float3 view = normalize(UnityWorldSpaceViewDir(i.world));
                float rim = (1 - smoothstep(.025, .21, abs(dot(normal, view)))) * smoothstep(.08, .65, light);
                float3 rimColor = float3(1, .97, .94);
                rim *= mask.g * (1 - _Flat);
                color += rim * .35 * lerp(1, base * 2, .35) * rimColor;

                return float4(max(color, base * .3), 1);
            }
            ENDCG
        }
    }
}
