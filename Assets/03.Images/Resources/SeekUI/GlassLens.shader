Shader "SHIC/UI/GlassLens"
{
    Properties
    {
        [PerRendererData] _MainTex ("Round mask", 2D) = "white" {}
        _BackdropTex ("Menu backdrop", 2D) = "black" {}
        _WorldSource ("Sample camera", Float) = 0
        _StencilComp ("Stencil comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil operation", Float) = 0
        _StencilWriteMask ("Stencil write mask", Float) = 255
        _StencilReadMask ("Stencil read mask", Float) = 255
        _ColorMask ("Color mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use alpha clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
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
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            sampler2D _BackdropTex;
            sampler2D _CameraOpaqueTexture;
            float4 _BackdropTex_TexelSize;
            float4 _ClipRect;
            float _WorldSource;
            float _SeekGlassWorldAvailable;

            struct Attributes
            {
                float4 vertex : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 panel : TEXCOORD1;
            };

            struct Varyings
            {
                float4 vertex : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 panel : TEXCOORD1;
                float4 screen : TEXCOORD2;
                float2 localPosition : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.localPosition = input.vertex.xy;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.screen = ComputeScreenPos(output.vertex);
                output.uv = input.uv;
                output.panel = input.panel;
                output.color = input.color;
                return output;
            }

            half3 SoftSample(sampler2D source, float2 uv, float2 radius)
            {
                half3 center = tex2D(source, uv).rgb * .40h;
                half3 sides = tex2D(source, uv + float2(radius.x, radius.y)).rgb;
                sides += tex2D(source, uv + float2(radius.x, -radius.y)).rgb;
                sides += tex2D(source, uv + float2(-radius.x, radius.y)).rgb;
                sides += tex2D(source, uv - radius).rgb;
                return center + sides * .15h;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half mask = tex2D(_MainTex, input.uv).a;
                #ifdef UNITY_UI_CLIP_RECT
                mask *= UnityGet2DClipping(input.localPosition, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(mask - .001h);
                #endif

                if (_WorldSource > .5 && _SeekGlassWorldAvailable < .5)
                {
                    half alpha = mask * input.color.a;
                    return half4(input.color.rgb * alpha, alpha);
                }

                float2 uv = input.screen.xy / input.screen.w;
                float2 lens = input.panel * 2.0 - 1.0;
                float2 bevel = smoothstep(.53, 1.0, abs(lens));
                float2 aspect = float2(_ScreenParams.y / _ScreenParams.x, 1.0);
                float2 bend = sign(lens) * bevel * bevel * .022 * aspect;
                float2 blur = .0070 * aspect;
                half3 backdrop;
                if (_WorldSource > .5)
                    backdrop = SoftSample(_CameraOpaqueTexture, saturate(uv - bend), blur);
                else
                {
                    // Match the menu's aspect-fill RawImage crop.
                    float ratio = _BackdropTex_TexelSize.z / _BackdropTex_TexelSize.w * aspect.x;
                    float2 crop = min(float2(1.0 / ratio, ratio), 1.0);
                    float2 menuUV = (uv - bend - .5) * crop + .5;
                    backdrop = SoftSample(_BackdropTex, saturate(menuUV), blur * crop) * .90h;
                }

                half tint = input.color.a;
                half3 transmit = lerp(saturate(backdrop), input.color.rgb, tint);
                half edgeSheen = max(bevel.x, bevel.y) * (.04h + saturate(lens.y) * .08h);
                transmit = lerp(transmit, half3(.96h, 1.0h, .99h), edgeSheen);
                half alpha = mask * .98h; // Keep sharp scenery from reappearing over the filtered sample.
                return half4(transmit * alpha, alpha);
            }
            ENDCG
        }
    }
}
