Shader "Tetrabeasts/UI/Title Sunset"
{
    Properties
    {
        [PerRendererData] _MainTex ("Logo", 2D) = "white" {}
        _SpriteRect ("Sprite rectangle (pixels)", Vector) = (64,168,888,240)
        _Period ("Loop seconds", Range(4,12)) = 6
        _WaveHeight ("Sunset wave (source pixels)", Range(0,36)) = 24
        _Shine ("Shimmer", Range(0,1)) = 0.22
        _Glints ("Glints", Range(0,1)) = 1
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
            float4 _MainTex_TexelSize, _SpriteRect, _ClipRect;
            float _Period, _WaveHeight, _Shine, _Glints;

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
                o.local = (o.uv * _MainTex_TexelSize.zw - _SpriteRect.xy) / _SpriteRect.zw;
                o.world = v.vertex.xy;
                return o;
            }

            float glint(float2 p, float2 center, float t, float peak)
            {
                float pulse = saturate(1 - abs(t - peak) / .33);
                float2 d = abs(p - center);
                float reach = max(d.x, d.y) + 3 * min(d.x, d.y);
                return pulse * step(reach, floor(pulse * 6));
            }

            float3 sunset(float2 p, float t)
            {
                // The first T's stem is an uninterrupted sample of the painted palette.
                // Slide its colors through the faces in three-pixel steps, leaving the geometry fixed.
                float phase = 6.2831853 * (p.x / 296 - t / 6);
                float wave = .78 * sin(phase) + .22 * sin(phase * 2 + t * 1.04719755);
                float checker = frac((p.x + p.y) * .5) * 2 - .5;
                float row = (80 - p.y) * 3 + _WaveHeight * wave + checker * 4;
                float sampleRow = clamp(floor((row - 92) * .375) * 3 + 92, 35, 169);
                float2 pixel = _SpriteRect.xy + float2(55.5, _SpriteRect.w - sampleRow - .5);
                return tex2D(_MainTex, pixel * _MainTex_TexelSize.xy).rgb;
            }

            // Signed distances in the uploaded sprite's 888 x 240 pixel coordinates.
            // Cutouts share the same contour as the exterior, including their corners.
            float boxDist(float x, float y, float l, float top, float r, float bottom)
            {
                return max(max(l-x, x-r), max(top-y, y-bottom));
            }

            float letterDist(float x, float y)
            {
                float d, cut;
                if (x < 102) // Tall T
                {
                    d = boxDist(x,y,10,10,99,196);
                    cut = max(38-x,x-74);
                    return max(d, min(max(y-56,min(y-46,min(x-23,86-x))),cut));
                }
                if (x < 177 || (x >= 481 && x < 556)) // E
                {
                    if (x >= 481) x -= 380;
                    d = boxDist(x,y,104,38,174,160);
                    d = max(d, (16-x+104+max(38-y,y-160))*.7071);
                    cut = min(boxDist(x,y,131,65,180,85), boxDist(x,y,131,114,180,133));
                    return max(d,max(-cut,min(x-159,min(y-65,133-y))));
                }
                if (x < 254 || (x >= 708 && x < 786)) // T
                {
                    if (x >= 708) x -= 531;
                    d = boxDist(x,y,180,38,252,160);
                    return max(d, min(y-65,max(202-x,x-230)));
                }
                if (x < 330) // R
                {
                    d = boxDist(x,y,257,38,327,180);
                    d = max(d, (16+x-327+max(38-y,-abs(y-104)))*.7071);
                    d = max(d, -boxDist(x,y,285,65,300,89));
                    d = max(d, min(y-116, min(x-285,300-x)));
                    return max(d, min(y-160,(y-x+147)*.7071));
                }
                if (x < 405 || (x >= 556 && x < 632)) // A
                {
                    if (x >= 556) x -= 226;
                    d = boxDist(x,y,333,38,402,160);
                    d = max(d, (16+max(333-x,x-402)+38-y)*.7071);
                    d = max(d,-boxDist(x,y,360,65,375,90));
                    return max(d, min(y-116,min(x-360,375-x)));
                }
                if (x < 481) // B
                {
                    d = boxDist(x,y,408,38,478,160);
                    d = max(d,(16+x-478+max(max(38-y,y-160),-abs(y-99)))*.7071);
                    cut = min(boxDist(x,y,435,64,451,86),boxDist(x,y,435,112,451,134));
                    return max(d,-cut);
                }
                // Both S faces share a stepped spine and chamfered ends.
                if (x >= 786)
                {
                    d = boxDist(x,y,790,10,878,196);
                    d = max(d,(24+max(790-x+10-y,x-878+y-196))*.7071);
                    d = max(d,(18+790-x+y-196)*.7071);
                    d = max(d,-boxDist(x,y,825,46,849,85));
                    d = max(d,-boxDist(x,y,822,122,844,160));
                    d = max(d,min(y-85,(x-878+85-y+16)*.7071));
                    d = max(d,min(122-y,(790-x+y-122+16)*.7071));
                    d = max(d,min(x-825,min(y-60,85-y)));
                    return max(d,min(844-x,min(y-122,143-y)));
                }
                d = boxDist(x,y,635,38,705,160);
                d = max(d,(16+max(635-x+38-y,x-705+y-160))*.7071);
                d = max(d,-boxDist(x,y,662,65,712,85));
                d = max(d,-boxDist(x,y,628,114,678,133));
                d = max(d,min(y-85,(x-705+85-y+15)*.7071));
                d = max(d,min(114-y,(635-x+y-114+15)*.7071));
                return d;
            }

            float silhouetteEdge(float2 uv)
            {
                float2 dx = float2(3 * _MainTex_TexelSize.x, 0);
                float2 dy = float2(0, 3 * _MainTex_TexelSize.y);
                float horizontal = min(tex2D(_MainTex,uv-dx).a, tex2D(_MainTex,uv+dx).a);
                float vertical = min(tex2D(_MainTex,uv-dy).a, tex2D(_MainTex,uv+dy).a);
                return 1-step(.5,min(horizontal,vertical));
            }

            float4 illuminate(float4 logo, float2 uv, float2 textureUV, float t)
            {
                float2 p = floor(uv * float2(296, 80));
                float dist = letterDist(uv.x*888, (1-uv.y)*240);
                float face = step(dist,-2.4);
                float rim = (1-face)*step(dist,0);
                // Cover the old bevel with ink so its highlights never leak into the animation.
                float ink = max(step(dist,6),step(.13,logo.r));
                logo.rgb = lerp(logo.rgb, float3(.008,.004,.035), ink);
                logo.rgb = lerp(logo.rgb, float3(.54,.215,.15), silhouetteEdge(textureUV));
                logo.rgb = lerp(logo.rgb, float3(.84,.43,.245), rim);
                logo.rgb = lerp(logo.rgb, sunset(p,t), face);
                logo.a = max(step(.5,logo.a),face+rim);
                float sweep = (t - .35) * 165 - 35;
                float d = p.x - floor(p.y * .5) - sweep;
                float band = .26 * step(abs(d), 13) + .74 * step(abs(d), 4)
                           + .36 * step(abs(d + 20), 1.5);
                // Keep the dark extrusion intact. Lift violet into lilac and orange into gold.
                float3 shine = lerp(float3(.82,.47,1), float3(1,.94,.54), saturate(logo.r * 1.6 - .4));
                logo.rgb = lerp(logo.rgb, max(logo.rgb, shine), face * band * _Shine);
                float star = glint(p, float2(32,72), t, .54)
                           + glint(p, float2(165,36), t, 1.52)
                           + glint(p, float2(264,69), t, 1.96)
                           + glint(p, float2(230,67), t, 3.64)
                           + glint(p, float2(72,36), t, 4.85);
                star *= _Glints * face;
                logo.rgb = lerp(logo.rgb, float3(1,.96,.67), star);
                logo.a = max(logo.a, star);
                return logo;
            }

            float4 frag(Interpolators i) : SV_Target
            {
                float t = frac(_Time.y / _Period) * 6;
                float4 col = illuminate(tex2D(_MainTex, i.uv), i.local, i.uv, t) * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
