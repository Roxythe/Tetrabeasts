Shader "Tetrabeasts/UI/Panel Atmosphere"
{
    Properties
    {
        [PerRendererData] _MainTex ("Artwork", 2D) = "white" {}
        [Enum(Victory,0,Experience,1,Graveyard,2)] _Scene ("Artwork", Float) = 0
        _Speed ("Speed", Range(0,2)) = 1
        _Strength ("Strength", Range(0,1)) = 1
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
            float _Scene, _Speed, _Strength, _TetrabeastsPanelTime;
            static const float FullTurn = 6.28318530718;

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
                float3 a = frac(p.xyx * float3(.1031, .1030, .0973));
                a += dot(a, a.yzx + 33.33);
                return frac((a.x + a.y) * a.z);
            }

            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x), f.y);
            }

            // Blend two moving samples one cycle apart. Both position and velocity
            // match at the seam, without fading the painted background.
            float driftNoise(float2 p, float2 travel, float phase)
            {
                return lerp(noise(p + travel*phase), noise(p + travel*(phase-1)),
                            smoothstep(0,1,phase));
            }

            float glow(float2 delta, float radius)
            {
                return exp2(-dot(delta,delta)/(radius*radius));
            }

            // Each particle has a stable path within its lane. Fade before wrapping.
            float motes(float2 uv, float phase, float count, float size, float trips)
            {
                float lane = floor(uv.x*count);
                float seed = hash(float2(lane,17));
                float age = frac(seed*9 + phase*trips);
                float dx = frac(uv.x*count) - .5 - .27*sin(age*7 + seed*19);
                float2 d = abs(float2(dx*1280/count, (uv.y-age)*720));
                float fade = smoothstep(0,.22,age)*(1-smoothstep(.78,1,age));
                return (1-smoothstep(size,size+1,max(d.x,d.y*.68))) * fade;
            }

            float3 victory(float2 uv, float3 art, float t)
            {
                float2 p = floor(uv*float2(640,360))/float2(640,360);
                float2 flow = p*float2(38,14);
                float flicker = driftNoise(flow,float2(0,-24),t);
                float heat = smoothstep(.12,.55,art.r-art.b);
                float center = 1-smoothstep(.215,.235,abs(uv.x-.5));
                // The flames live above the top edge of the painted lettering.
                float flame = center*smoothstep(.567,.61,uv.y)*(1-smoothstep(.65,.685,uv.y));
                float smoke = smoothstep(.69,.83,uv.y) *
                    (glow(float2(uv.x-.38,0),.07)+glow(float2(uv.x-.773,0),.054));
                float2 drift = float2(flicker, driftNoise(flow+7,float2(0,-20),t))-.5;
                float2 offset = drift * (flame*float2(.015,.024) + smoke*float2(.012,.014));
                art = tex2D(_MainTex, saturate(uv+offset)).rgb;
                float pulse = .5+.5*sin(t*FullTurn*5+p.x*29);
                float cracks = heat * (.08+.19*pulse + .24*flicker);
                art += float3(1,.30,.035) * (cracks*art.r + flame*heat*flicker*.52);
                float sparks = motes(p,t,39,1.4,2) + motes(p,t,23,1.9,1);
                return art + float3(1,.44,.065)*sparks*smoothstep(.24,.6,p.y);
            }

            // Track the painted orbs by position so their white cores move with the halos.
            float3 wisp(float2 uv, float2 center, float t)
            {
                float weight = 1-smoothstep(.017,.056,length(uv-center));
                return weight * float3(.004*sin(t), .009*sin(2*t), .21+.39*sin(3*t));
            }

            float3 experience(float2 uv, float t)
            {
                float2 p = floor(uv*float2(640,360))/float2(640,360);
                float room = smoothstep(.055,.08,min(min(uv.x,1-uv.x),min(uv.y,1-uv.y)));
                float angle = t*FullTurn;
                float3 motion = wisp(uv,float2(.138,.581),angle)
                              + wisp(uv,float2(.209,.524),angle+1.6)
                              + wisp(uv,float2(.424,.575),angle+3.3)
                              + wisp(uv,float2(.871,.648),angle+5.1)
                              + wisp(uv,float2(.840,.366),angle+2.4)
                              + wisp(uv,float2(.155,.293),angle+4.3)
                              + wisp(uv,float2(.837,.204),angle+.7);
                float3 art = tex2D(_MainTex,uv + motion.xy).rgb * (1 + motion.z);
                float3 violet = float3(.56,.09,1);
                float3 blue = float3(.07,.49,1);
                float3 dust = violet*motes(p,t,17,1.6,1) + blue*motes(p,t,21,1.15,1);
                float haze = driftNoise(p*float2(7,12),float2(-1.44,0),t);
                art += room * (dust*.62 + float3(.025,.033,.08)*haze*glow(float2(0,uv.y-.48),.15));
                return art;
            }

            float3 graveyard(float2 uv, float3 art, float t)
            {
                float2 p = uv*float2(5,14);
                float nearFog = driftNoise(p-float2(0,.2),float2(-2.16,0),t);
                float farFog = driftNoise(p*1.8,float2(1.68,.8),t);
                float mist = glow(float2(0,uv.y-.59+.022*farFog),.092);
                float veil = glow(float2(0,uv.y-.38+.06*nearFog),.12);
                float2 moon = (uv-float2(.636,.92))*float2(1.78,1);
                float cloud = driftNoise(uv*float2(9,20),float2(2.08,0),t);
                art *= 1 + (.5-cloud)*.72*smoothstep(.74,.91,uv.y);
                art += float3(.18,.24,.30)*glow(moon,.135)*(1-cloud);
                float fog = mist*(nearFog*.68+farFog*.32) + veil*farFog*farFog*.56;
                return lerp(art,float3(.31,.41,.52),fog*.30);
            }

            float4 frag(Interpolators i) : SV_Target
            {
                float4 col = tex2D(_MainTex, i.uv);
                // One shared eight-second cycle at default speed.
                float t = frac(_TetrabeastsPanelTime * _Speed / 8.0);
                float3 animated;
                UNITY_BRANCH if (_Scene < .5)
                    animated = victory(i.uv,col.rgb,t);
                else if (_Scene < 1.5)
                    animated = experience(i.uv,t);
                else
                    animated = graveyard(i.uv,col.rgb,t);
                col.rgb = lerp(col.rgb,animated,_Strength);
                col *= i.color;
                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
