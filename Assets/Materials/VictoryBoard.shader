Shader "Tetrabeasts/UI/Victory Board"
{
    Properties
    {
        [PerRendererData] _MainTex ("Artwork", 2D) = "white" {}
        _VictorySheet ("Victory animation", 2D) = "black" {}
        [HideInInspector] _Frame ("Frame", Float) = 0
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="False" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            float4 _ClipRect;
            sampler2D _VictorySheet;
            float _Frame;

            struct Interpolators
            {
                float4 position : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 world : TEXCOORD1;
            };

            Interpolators vert(appdata_full v)
            {
                Interpolators o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.texcoord.xy;
                o.world = v.vertex.xy;
                return o;
            }

            // Coordinates are measured from the top left of the original artwork.
            float4 frag(Interpolators i) : SV_Target
            {
                float4 board = tex2D(_MainTex, i.uv);
                float2 p = float2(i.uv.x, 1 - i.uv.y) * float2(1024, 576);
                float2 cell = float2(fmod(_Frame, 6), floor(_Frame / 6));
                // Register the smaller sheet artwork to the still's fixed frame.
                float2 q = (p - float2(514, 108)) * float2(633.0/655, 303.0/321) + float2(514, 111);
                float2 uv = (cell + q / float2(1024, 563)) / float2(6, 5);
                float4 moving = tex2D(_VictorySheet, float2(uv.x, 1 - uv.y));

                if (p.x > 262 && p.x < 776 && p.y > 148 && p.y < 311)
                {
                    // Allow flames to recede as well as grow. Keep dark wood
                    // and the hard silhouettes of the glyphs on the still.
                    #ifdef UNITY_COLORSPACE_GAMMA
                        float2 range = float2(.40, .64);
                    #else
                        float2 range = float2(.133, .367);
                    #endif
                    float fire = smoothstep(range.x, range.y, max(board.r, moving.r));
                    float face = smoothstep(range.x, range.y, board.r);
                    float mask = lerp(fire, face, smoothstep(222, 230, p.y));
                    board.rgb = lerp(board.rgb, moving.rgb, mask);
                }

                // The gold mounting pins stay fixed. Replace alpha below the
                // rail so the old tails don't show through the waving cloth.
                float dx = min(abs(p.x - 291), abs(p.x - 740));
                if (dx < 56 && p.y > 399 && p.y < 525)
                {
                    float cloth = 1 - smoothstep(30, 34, dx);
                    float mask = lerp(cloth, 1, smoothstep(425, 429, p.y));
                    board = lerp(board, moving, mask);
                }

                board *= i.color;
                #ifdef UNITY_UI_CLIP_RECT
                    board.a *= UnityGet2DClipping(i.world, _ClipRect);
                #endif
                return board;
            }
            ENDCG
        }
    }
}
