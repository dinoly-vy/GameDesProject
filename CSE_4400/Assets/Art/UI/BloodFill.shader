// UI fill that looks like blood in a vessel: the sprite's shape is filled from the bottom up to _Fill with a surface
// that sloshes, a darker wave behind it, and slow streaks drifting through the liquid.
// The Image's Color is the blood colour. The sprite must cover the whole texture (Mesh Type: Full Rect, not in an atlas),
// because the level is measured across the texture from bottom (0) to top (1).
Shader "UI/BloodFill"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        // How full, 0-1 (PlayerHUD sets this)
        _Fill ("Fill", Range(0, 1)) = 0

        // Surface: wave height (fraction of the icon's height), waves across the icon, speed
        _WaveHeight ("Wave Height", Range(0, 0.1)) = 0.03
        _WaveCount ("Waves Across", Float) = 1.3
        _WaveSpeed ("Wave Speed", Float) = 2.4

        // Whole surface tipping left and right (fraction of the icon's height at the edges)
        _Sway ("Sway", Range(0, 0.1)) = 0.025
        _SwaySpeed ("Sway Speed", Float) = 1.3

        // Streaks moving through the liquid: strength and speed
        _Flow ("Flow Streaks", Range(0, 1)) = 0.5
        _FlowSpeed ("Flow Speed", Float) = 0.7

        // Brighter line along the surface, darker toward the bottom, and how dark the wave behind is
        _Surface ("Surface Highlight", Range(0, 1)) = 0.55
        _Depth ("Darker Toward Bottom", Range(0, 1)) = 0.4
        _BackWave ("Back Wave Brightness", Range(0, 1)) = 0.55

        // Standard UI masking properties
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float _Fill, _WaveHeight, _WaveCount, _WaveSpeed, _Sway, _SwaySpeed, _Flow, _FlowSpeed, _Surface, _Depth, _BackWave;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;
                float t = _Time.y;
                fixed shape = (tex2D(_MainTex, uv) + _TextureSampleAdd).a;

                // The surface only moves while partly full, so empty and full look exact
                float moving = saturate(_Fill * 10.0) * saturate((1.0 - _Fill) * 10.0);
                float k = uv.x * 6.2832 * _WaveCount;
                float tip = (uv.x - 0.5) * 2.0 * _Sway * sin(t * _SwaySpeed);

                // Front surface: two waves running opposite ways plus the tip; the back one is offset and a bit higher
                float front = _Fill + moving * (tip + _WaveHeight * (0.65 * sin(k + t * _WaveSpeed) + 0.35 * sin(k * 2.3 - t * _WaveSpeed * 1.6 + 1.3)));
                float back = _Fill + moving * (-tip * 0.6 + _WaveHeight * (0.9 + 0.8 * sin(k * 0.8 - t * _WaveSpeed * 0.7 + 2.1)));

                // Soft one-pixel edge on both surfaces
                float aa = max(fwidth(uv.y), 0.0005) * 1.2;
                float inFront = 1.0 - smoothstep(front - aa, front + aa, uv.y);
                float inBack = 1.0 - smoothstep(back - aa, back + aa, uv.y);

                // Streaks: two bent sine fields sliding past each other
                float2 p = uv * float2(3.0, 4.0);
                float f = t * _FlowSpeed;
                float streaks = sin(p.x * 2.1 + f + 1.5 * sin(p.y * 1.7 - f * 1.3)) * sin(p.y * 1.3 + f * 0.7 + 1.2 * sin(p.x * 1.9 + f));

                // Blood colour: streaks, darker with depth, a lighter line just under the surface
                float depth = saturate(uv.y / max(front, 0.001));
                float rim = smoothstep(front - 0.07, front, uv.y);
                fixed3 blood = IN.color.rgb * (1.0 + 0.45 * _Flow * streaks) * lerp(1.0 - _Depth, 1.0, depth) * (1.0 + 1.2 * _Surface * rim);
                fixed3 behind = IN.color.rgb * _BackWave;

                fixed4 color;
                color.rgb = lerp(behind, blood, inFront);
                color.a = max(inFront, inBack) * shape * IN.color.a;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }
}
