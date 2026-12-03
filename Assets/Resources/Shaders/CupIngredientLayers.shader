// 테스트용: 실린더의 로컬 Y 높이에 따라 재료 색을 한 층씩 표시합니다.
Shader "SudalCafe/CupIngredientLayers"
{
    Properties
    {
        _EmptyColor ("Empty Cup Color", Color) = (1,1,1,1)
        [HideInInspector] _LayerPalette ("Ingredient Palette", 2D) = "white" {}
        [HideInInspector] _PaletteWidth ("Palette Width", Float) = 1
        [HideInInspector] _LayerCount ("Layer Count", Float) = 0
        [HideInInspector] _CupBottom ("Cup Bottom", Float) = -1
        [HideInInspector] _CupInverseHeight ("Cup Inverse Height", Float) = 0.5
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }

        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow

        fixed4 _EmptyColor;
        sampler2D _LayerPalette;
        float _PaletteWidth;
        float _LayerCount;
        float _CupBottom;
        float _CupInverseHeight;

        struct Input
        {
            float localHeight;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.localHeight = v.vertex.y;
        }

        void surf(Input input, inout SurfaceOutputStandard output)
        {
            fixed3 color = _EmptyColor.rgb;

            if (_LayerCount > 0)
            {
                float height = saturate((input.localHeight - _CupBottom) * _CupInverseHeight);
                float scaledHeight = height * _LayerCount;
                float layerIndex = min(floor(scaledHeight), _LayerCount - 1.0);
                float paletteX = (layerIndex + 0.5) / _PaletteWidth;
                color = tex2D(_LayerPalette, float2(paletteX, 0.5)).rgb;

                // 같은 재료가 반복되어도 내부 경계가 보이도록 표시합니다.
                float boundary = floor(scaledHeight + 0.5);
                float internalBoundary = step(1.0, boundary) * (1.0 - step(_LayerCount, boundary));
                float seamWidth = clamp(fwidth(scaledHeight), 0.05, 0.22);
                float seam = 1.0 - smoothstep(0.0, seamWidth, abs(scaledHeight - boundary));
                color *= 1.0 - 0.28 * seam * internalBoundary;
            }

            output.Albedo = color;
            output.Smoothness = 0.25;
            output.Alpha = 1;
        }
        ENDCG
    }

    FallBack "Standard"
}
