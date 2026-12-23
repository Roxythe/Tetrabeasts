Shader "Tetrabeasts/UI/Currency Foil"
{
    Properties
    {
        [PerRendererData] _MainTex ("Coin", 2D) = "white" {}
        _BoundsUV ("Sprite UV bounds", Vector) = (0,0,1,1)
        _Shine ("Sweep and glint", Vector) = (0,0,0,0)
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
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
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            float4 _BoundsUV, _Shine, _ClipRect;

            struct Interpolators
            {
                float4 position : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
                float2 world : TEXCOORD2;
            };

            Interpolators vert(appdata_full v)
            {
                Interpolators o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.texcoord.xy;
                o.local = (o.uv - _BoundsUV.xy) / (_BoundsUV.zw - _BoundsUV.xy);
                o.world = v.vertex.xy;
                return o;
            }

            float4 frag(Interpolators i) : SV_Target
            {
                float4 coin = tex2D(_MainTex, i.uv);
                if (_Shine.x > 0 || _Shine.y > 0)
                {
                    // Two slanted reflections, stepped to match the coin's pixel edges.
                    float2 p = (floor(i.local * 48) + .5) / 48;
                    float d = p.x - .42 * p.y - lerp(-.65, 1.23, _Shine.x);
                    float sweep = .38 * (1 - smoothstep(.015, .105, abs(d)))
                                + .22 * (1 - smoothstep(.006, .026, abs(d + .135)));
                    float metal = smoothstep(.04, .85, coin.r);
                    coin.rgb += float3(1,.91,.64) * sweep * metal;

                    // A four-point glint on the crown jewel for earned gold.
                    float2 r = abs(p - float2(.5,.735));
                    float star = 1 - smoothstep(.012, .032, min(r.x,r.y) + .13 * max(r.x,r.y));
                    float halo = saturate(1 - dot(r,r) * 28);
                    coin.rgb += float3(1,.94,.75) * _Shine.y * (.14 * metal + .42 * halo + .94 * star);
                }
                coin *= i.color;
                #ifdef UNITY_UI_CLIP_RECT
                coin.a *= UnityGet2DClipping(i.world, _ClipRect);
                #endif
                return coin;
            }
            ENDCG
        }
    }
}
