Shader "Tetrabeasts/UI/Victory Smoke"
{
    Properties
    {
        [PerRendererData] _MainTex ("Artwork", 2D) = "white" {}
        _Ash ("Charcoal", Color) = (0.17,0.09,0.105,0.86)
        _Dust ("Lit haze", Color) = (0.63,0.47,0.39,0.44)
        [HideInInspector] _SmokeTime ("Seconds", Float) = 0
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

            float4 _ClipRect, _Ash, _Dust;
            float _SmokeTime;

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

            float hash(float2 p)
            {
                float3 f = frac(p.xyx * float3(.1031, .1030, .0973));
                f += dot(f, f.yzx + 33.33);
                return frac((f.x + f.y) * f.z);
            }

            float noise(float2 p)
            {
                float2 a = floor(p), b = frac(p);
                b = b*b*(3-2*b);
                return lerp(lerp(hash(a), hash(a+float2(1,0)), b.x),
                            lerp(hash(a+float2(0,1)), hash(a+1), b.x), b.y);
            }

            // Advect the broad shapes upward; smaller eddies roll across them.
            float billow(float2 p, float t)
            {
                float2 curl = float2(noise(p + float2(t,0)), noise(p.yx - float2(0,t) + 9));
                p += (curl-.5)*1.35;
                float2 q = float2(p.x-p.y, p.x+p.y)*1.53;
                return .56*noise(p) + .29*noise(q + t) + .15*noise(q*2.13 - t);
            }

            float4 frag(Interpolators i) : SV_Target
            {
                float t = _SmokeTime;
                float2 uv = i.uv;
                float y = uv.y;
                float4 result = 0;
                if (y > .58)
                {
                    // Two offset plumes begin behind the sign, broadening into the sky.
                    float h = saturate((y-.58)/.42);
                    float x = uv.x - (uv.x < .5 ? .33 : .70);
                    float2 p = float2(uv.x*15 - t*.26, y*8.4 - t*.78);
                    float drift = noise(p*.65) - .5;
                    float n = billow(p, t*.16);
                    float d = abs(x - .055*h*h - .105*drift - .06*(n-.5));
                    float density = n + .27 - d / (.082 + .11*h);
                    float body = smoothstep(.08,.59,density) * (1-smoothstep(.13,.169,abs(x)));
                    result.rgb = lerp(_Ash.rgb, _Dust.rgb, .23*(1-n) + .23*(1-h));
                    result.a = _Ash.a * body * smoothstep(.58,.73,y) * (1-.23*h);
                }
                else if (y < .43)
                {
                    // A low, warmer bank rises through the rubble from below the screen.
                    float2 p = float2(uv.x*9 - t*.19, y*9 - t*.52);
                    float n = billow(p, t*.11);
                    float bank = 1-smoothstep(.055,.39,y + .18*(.5-n));
                    float light = smoothstep(.28,.82,n);
                    result.rgb = lerp(_Ash.rgb, _Dust.rgb, light);
                    result.a = _Dust.a * bank * smoothstep(.14,.66,n);
                }
                result *= i.color;
                #ifdef UNITY_UI_CLIP_RECT
                    result.a *= UnityGet2DClipping(i.world, _ClipRect);
                #endif
                return result;
            }
            ENDCG
        }
    }
}
