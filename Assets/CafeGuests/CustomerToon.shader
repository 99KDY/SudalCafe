Shader "SudalCafe/Heyseong/Customer Toon"
{
    Properties
    {
        [KeywordEnum(Tiger, Raccoon, Seal, Bear, Pigeon, Fox, Wolf, Samoyed)] _Style("Style", Float) = 0
        _MainTex("Albedo", 2D) = "white" {}
        _DetailTex("Surface Detail", 2D) = "black" {}
        _Shade("Shadow Tint", Vector) = (.67, .55, .51, 1)
        _Key("Light Direction", Vector) = (.66, .53, .52, 0)
        _InkColor("Outline Tint", Vector) = (.06, .021, .016, 1)
        _Ink("Outline Width", Range(0, 6)) = 3.6
        _Rim("Rim Light", Range(0, 1)) = .32
        _Step("Shadow Threshold", Range(-1, 1)) = .13
        _FaceStep("Face Threshold", Range(-1, 1)) = -.22
        [HideInInspector] _InkClass("Ink Class", Float) = 8
        [HideInInspector] [Toggle(_GUEST_CUP)] _Cup("Cup", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"

        CGINCLUDE
            #include "UnityCG.cginc"

            sampler2D _MainTex, _DetailTex;
            half3 _Shade, _Key, _InkColor;
            half _Ink, _Rim, _Step, _FaceStep, _Cup;

            struct Input
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                float4 mask : TEXCOORD1;
                half4 tint : COLOR;
            };

            half4 OutputColor(half3 value)
            {
                #ifdef UNITY_COLORSPACE_GAMMA
                    value = LinearToGammaSpace(value);
                #endif

                return half4(value, 1);
            }
        ENDCG

        Pass
        {
            Name "Ink"
            Cull Front

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma shader_feature_local _STYLE_TIGER _STYLE_RACCOON _STYLE_SEAL _STYLE_BEAR \
                _STYLE_PIGEON _STYLE_FOX _STYLE_WOLF _STYLE_SAMOYED

            #if defined(_STYLE_PIGEON)
                static const float INK_HEIGHT = 870;
                static const float INK_BIAS = .041;
            #elif defined(_STYLE_FOX)
                static const float INK_HEIGHT = 948;
                static const float INK_BIAS = .014;
            #elif defined(_STYLE_WOLF) || defined(_STYLE_SAMOYED)
                static const float INK_HEIGHT = 1100;
                static const float INK_BIAS = .021;
            #else
                static const float INK_HEIGHT = 1350;
                static const float INK_BIAS = .021;
            #endif

            struct Output
            {
                float4 position : SV_POSITION;
                half opacity : TEXCOORD0;
            };

            Output vert(Input v)
            {
                Output o;
                float3 view = UnityObjectToViewPos(v.vertex);
                float4 clipPos = mul(UNITY_MATRIX_P, float4(view, 1));
                float3 normal = UnityObjectToWorldNormal(v.normal);
                float2 axis = mul((float3x3)UNITY_MATRIX_V, normal).xy;
                float2 direction = normalize(axis + .00001);
                direction.y *= _ProjectionParams.x;
                float height = min(_ScreenParams.x, _ScreenParams.y);
                float scale = clamp(4.2 / max(clipPos.w, .01), .33, 1);
                float width = _Ink * v.tint.a * scale * clamp(height / INK_HEIGHT, .34, 1.35);
                clipPos.xy += direction * width * 2 * clipPos.w / _ScreenParams.xy;
                float bias = lerp(INK_BIAS, .004, _Cup);
                float4 offset = mul(UNITY_MATRIX_P, float4(view.xy, view.z - bias, 1));
                clipPos.z = offset.z * clipPos.w / offset.w;
                o.position = clipPos;
                o.opacity = v.tint.a;

                return o;
            }

            half4 frag(Output i) : SV_Target
            {
                #if !defined(_STYLE_BEAR) && !defined(_STYLE_PIGEON)
                    clip(i.opacity - .01);
                #endif

                return OutputColor(_InkColor);
            }
            ENDCG
        }

        Pass
        {
            Name "Surface"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma shader_feature_local _STYLE_TIGER _STYLE_RACCOON _STYLE_SEAL _STYLE_BEAR \
                _STYLE_PIGEON _STYLE_FOX _STYLE_WOLF _STYLE_SAMOYED
            #pragma shader_feature_local _GUEST_CUP

            struct Output
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 view : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half3 form : TEXCOORD3;
                half4 mask : TEXCOORD4;

                #if defined(_GUEST_CUP) || defined(_STYLE_FOX) || defined(_STYLE_WOLF)
                    half3 tint : TEXCOORD5;
                #elif defined(_STYLE_SAMOYED)
                    half ambient : TEXCOORD5;
                #endif
            };

            Output vert(Input v)
            {
                Output o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.view = ObjSpaceViewDir(v.vertex);
                o.normal = v.normal;
                o.uv = v.uv;
                o.mask = v.mask;
                o.form = v.tangent.xyz;

                #if defined(_STYLE_FOX)
                    half2 right = -normalize(UNITY_MATRIX_MV[0].xz + half2(.0001, 0));
                    o.form.xz = half2(dot(v.tangent.xz, right), dot(v.tangent.xz, half2(-right.y, right.x)));
                #endif

                #if defined(_GUEST_CUP) || defined(_STYLE_FOX)
                    o.tint = GammaToLinearSpace(v.tint.rgb);
                #elif defined(_STYLE_WOLF)
                    o.tint = v.tint.rgb;
                #elif defined(_STYLE_SAMOYED)
                    o.ambient = v.tint.r;
                #endif

                return o;
            }

            half LightBand(half light, half threshold)
            {
                half softness = clamp(.55 * fwidth(light), .021, .07);

                return smoothstep(threshold - softness, threshold + softness, light);
            }

            half RimLight(half facing, half light, half lit)
            {
                half edge = 1 - smoothstep(.02, clamp(fwidth(facing) * 2.6, .07, .22), facing);

                return edge * smoothstep(-.035, .39, light) * _Rim * lerp(.15, 1, lit);
            }

            half3 Albedo(float2 uv)
            {
                half3 color = tex2D(_MainTex, uv).rgb;

                #ifdef UNITY_COLORSPACE_GAMMA
                    color = GammaToLinearSpace(color);
                #endif

                return color;
            }

            #if defined(_GUEST_CUP)
            half4 frag(Output i) : SV_Target
            {
                half light = dot(normalize(i.form), normalize(_Key));
                half lit = LightBand(light, _Step);

                #if defined(_STYLE_FOX)
                    half3 glaze = lerp(half3(.88, .71, .66), half3(1.19, 1.15, 1.12), lit);
                #else
                    half3 glaze = lerp(half3(.52, .56, .62), half3(1.025, 1.26, 1.36), lit);
                #endif

                return OutputColor(i.tint * glaze);
            }
            #elif defined(_STYLE_WOLF) || defined(_STYLE_SAMOYED)
            half4 frag(Output i) : SV_Target
            {
                half3 baseColor = Albedo(i.uv);
                half face = i.mask.r;
                half fur = i.mask.g;
                half occlusion = i.mask.b;

                #if defined(_STYLE_WOLF)
                    half ambient = i.tint.r;
                    half eye = i.tint.g;
                    half metal = i.tint.b;
                #else
                    half2 surface = tex2D(_DetailTex, i.uv).gb;
                    half ambient = i.ambient;
                    half eye = face * (1 - smoothstep(.49, .68, surface.x));
                    half metal = smoothstep(.055, .39, surface.y);
                #endif

                half3 normal = normalize(i.normal);
                half3 view = normalize(i.view);
                half3 form = normalize(i.form);
                half3 key = normalize(_Key);
                half light = dot(normalize(lerp(form, normal, metal * .82)), key);
                half lit = LightBand(light, lerp(_Step, _FaceStep, face));
                lit = min(lit, min(ambient, 1 - .4 * occlusion));
                lit = lerp(lit, 1, .85 * eye);
                lit = lerp(lit, 1, .55 * metal);

                half cloth = (1 - fur) * (1 - i.mask.a) * (1 - metal);
                cloth *= smoothstep(.067, .162, baseColor.r - baseColor.g);
                half3 shadow = 1 - occlusion * half3(.09, .125, .134);

                #if defined(_STYLE_WOLF)
                    half ivory = fur * smoothstep(.73, .96, baseColor.r);
                    half tailTip = i.mask.a * smoothstep(.75, .968, baseColor.r);
                    half3 shade = _Shade * (1 + fur * half3(.067, .163, .146));
                    shade *= 1 + ivory * half3(.095, .025, -.018);
                    shade *= 1 + cloth * half3(-.047, -.035, .062);
                    shade *= 1 + (1 - fur) * (1 - cloth) * half3(.024, .121, .175);
                    half3 albedo = baseColor * half3(1.004, 1.001, 1.013) * shadow;
                    half3 color = albedo * lerp(shade, half3(1.012, .99, .979), lit);
                    half3 reflection = half3(.14, .135, .15);
                #else
                    half linen = i.mask.a;
                    baseColor *= shadow;
                    baseColor *= 1 + linen * half3(-.01, .012, .04);
                    baseColor *= 1 + cloth * half3(.033, -.245, -.186);
                    half snow = fur * smoothstep(.37, .81, dot(baseColor, half3(.213, .715, .072)));
                    half3 shade = _Shade * (1 + snow * half3(.158, .218, .155));
                    shade *= 1 + linen * half3(.124, .192, .089);
                    shade *= 1 + cloth * half3(-.082, -.098, .105);
                    shade *= 1 + (1 - fur) * (1 - linen) * (1 - cloth) * half3(.065, .097, .141);
                    half3 color = baseColor * lerp(shade, half3(1.023, .997, .963), lit);
                    half3 reflection = half3(.42, .32, .124);
                #endif

                half rim = RimLight(abs(dot(view, normal)), light, lit);
                half highlight = dot(normal, normalize(key + view));
                color += rim * half3(1, .9, .69) * (.25 + .75 * baseColor);
                color += smoothstep(.91, .981, highlight) * metal * reflection;
                color += smoothstep(.945, .995, highlight) * eye * .046;

                #if defined(_STYLE_WOLF)
                    color = lerp(color, baseColor, tailTip);
                #endif

                return OutputColor(color);
            }
            #else
            #if defined(_STYLE_BEAR)
            float LensReflection(float2 uv, float2 view)
            {
                float2 pixel = float2(uv.x, 1 - uv.y) * float2(4096, 2048);
                float side = sign(pixel.x - 3592);
                float2 lens = float2((pixel.x - 3592 - side * 252) / 223, (200 - pixel.y) / 160);
                float x = lens.x - .17;
                float arc = lens.y - .537 - .43 * x * x - .055 * lens.x;
                float width = max(.019, fwidth(arc));
                float original = smoothstep(-width, width, arc);
                x -= .35 * side * view.x;
                float moved = lens.y - .55 - .43 * x * x - .055 * lens.x + .2 * view.y;
                float band = smoothstep(-width, width, moved);
                float fade = smoothstep(-.56, -.15, lens.x) * (1 - smoothstep(.68, .91, lens.x));

                return (band * 1.18 - original) * fade;
            }
            #endif

            half4 frag(Output i) : SV_Target
            {
                half3 normal = normalize(i.normal);
                half3 view = normalize(i.view);
                half3 form = normalize(i.form);
                half3 key = normalize(_Key);
                half3 baseColor = Albedo(i.uv);
                half3 shade = _Shade;
                half face = i.mask.r;
                half light = dot(form, key);
                half threshold = lerp(_Step, _FaceStep, face);

                #if defined(_STYLE_FOX)
                    light = lerp(light, max(light, .08), i.mask.b);
                    baseColor *= i.tint;
                #elif defined(_STYLE_PIGEON)
                    threshold += .175 * i.mask.a;
                #endif

                half lit = LightBand(light, threshold);

                #if defined(_STYLE_FOX)
                    half pearl = smoothstep(.4, .82, baseColor.r);
                    lit = max(lit, i.mask.g);
                    shade *= half3(.93, .84, .94);
                    shade = lerp(shade, half3(.696, .509, .48), pearl);
                    half softLight = smoothstep(.654, .752, .72 * light + .4 * form.y);
                    baseColor *= lerp(1, .957 + .26 * softLight, face);
                    baseColor *= lerp(half3(.962, .905, .963), half3(1, .948, .947), pearl);
                #elif defined(_STYLE_BEAR)
                    half3 detail = tex2D(_DetailTex, i.uv).rgb;
                    half shine = .18 * smoothstep(.03, .21, detail.b) + .24 * smoothstep(.22, .27, detail.b);
                    float reflection = LensReflection(i.uv, view.xy);
                    baseColor = max(0, baseColor + detail.r * half3(.058, .067, .083) * reflection);
                    baseColor *= half3(.969, .942, .962) + half3(.005, .128, .047) * smoothstep(.08, .28, detail.b);
                #elif defined(_STYLE_PIGEON)
                    half2 detail = tex2D(_DetailTex, i.uv).rg;
                    half knit = (1 - face) * i.mask.b;
                    half warm = max(face * i.mask.b, smoothstep(.15, .35, baseColor.r - baseColor.b));
                    shade *= 1 + knit * half3(.41, .255, .04) + warm * half3(.32, -.04, -.10);
                    half shield = i.mask.g;
                    half cavity = 1 - smoothstep(.57, .83, lerp(detail.r, detail.g, .24));
                    half crease = (1 - smoothstep(.36, .83, detail.g)) * (1 - shield);
                    lit = max(shield, min(lit, 1 - .68 * cavity));
                    baseColor *= 1 - crease * half3(.35, .375, .29);
                    half mint = smoothstep(.035, .11, baseColor.g - baseColor.r);
                    half3 sheen = lerp(half3(.072, .019, .093), half3(.024, .105, .082), mint);
                    half edgeTint = smoothstep(.05, .85, 1 - abs(dot(form, view)));
                    baseColor += i.mask.a * sheen * (.4 + .68 * edgeTint) * detail.g;
                    baseColor *= half3(1.018, 1.007, 1.054) * (1 - (1 - face) * half3(.042, .061, .081));
                    baseColor *= 1 - knit * half3(.047, .06, .056);
                    half shine = shield * .06;
                #else
                    half occlusion = smoothstep(.165, .46, i.mask.b);
                    half gloss = 1 - smoothstep(.53, .68, tex2D(_DetailTex, i.uv).g);
                    half eye = gloss * face;
                    lit = min(lit, 1 - max(.47 * occlusion, .84 * i.mask.a));
                    lit = lerp(lit, 1, .91 * eye);
                    baseColor *= 1 - smoothstep(.035, .51, i.mask.b) * half3(.17, .205, .23);
                    half cloth = 1 - i.mask.g;
                    half shine = gloss * lerp(.11 * cloth, .043, face);

                    #if defined(_STYLE_SEAL)
                        half knit = cloth * smoothstep(.15, .36, baseColor.r - baseColor.g);
                        knit *= smoothstep(.086, .22, baseColor.b);
                        shade *= lerp(half3(1.12, 1.12, 1.12), half3(.935, .804, .978), knit);
                        baseColor *= lerp(half3(1.004, .968, .948), half3(1.023, .955, .931), knit);
                    #elif defined(_STYLE_RACCOON)
                        half denim = cloth * smoothstep(.002, .065, baseColor.b - baseColor.r);
                        shade *= lerp(half3(1.074, 1.094, 1.13), half3(.82, .95, 1.31), denim);
                        baseColor *= lerp(half3(.978, .969, .973), half3(.926, .972, 1.062), denim);
                    #else
                        half suit = cloth * smoothstep(.002, .048, baseColor.b - baseColor.r);
                        shade *= lerp(half3(1.10, 1.026, .928), half3(.872, 1.015, 1.146), suit);
                        baseColor *= lerp(half3(.999, .975, .971), half3(.984, .992, 1.065), suit);
                    #endif
                #endif

                half3 color = baseColor * lerp(shade, half3(1, .986, .973), lit);
                half rim = RimLight(abs(dot(view, normal)), light, lit);
                color += rim * half3(1, .94, .83) * (.25 + .75 * baseColor);

                #if !defined(_STYLE_FOX)
                    half highlight = smoothstep(.945, .995, dot(normal, normalize(key + view)));
                    color += highlight * shine * half3(1, .95, .85);
                #endif

                half3 inverse = 1 - saturate(color);
                color *= 1.043 - .079 * inverse * inverse;

                return OutputColor(color);
            }
            #endif
            ENDCG
        }
    }
}
