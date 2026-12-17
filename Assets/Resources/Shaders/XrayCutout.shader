// NPC 透视窗用的「挖洞」精灵材质（设计部提示单「NPC 透视窗」方向 A 挖洞式 + 边缘虚化）。
//   照抄 URP 自带的 Sprite-Lit-Default，多做两件事（都只发生在「这张建筑图本身有像素」的地方）：
//   ① 挖洞：在最多 4 个椭圆（_Hole0 ~ _Hole3）里把图挖空——椭圆 75% 以内全透明，75% → 100% 平滑过渡回不透明；
//   ② 画窗：边框、涟漪、窗里很淡的底，也由这张图自己画，颜色就是建筑自己的颜色（12-17 用户：不用淡绿）。
//      所以窗只出现在「人和建筑重合」的那一块：只挡住脚，就只在脚那一截的建筑上看到一小段窗，空地上什么都不画（12-17 用户要求）。
//   椭圆边缘按 半径 × (1 + 0.015 × sin(6 × 角度 + 3 × 时间)) 轻轻起伏。
//   只在开窗时，NpcXrayWindow.cs 才把挡住人的建筑换成这个材质；关窗换回原来的材质。
//   _Unlit = 1：原来是「不受光」的图（发光层），挖洞后照样不受光。
Shader "SLG/XrayCutout"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}
        _MaskTex("Mask", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
        [MaterialToggle] _ZWrite("ZWrite", Float) = 0

        _Hole0("Hole 0 (中心xy, 半径zw)", Vector) = (0,0,0,0)
        _Hole1("Hole 1", Vector) = (0,0,0,0)
        _Hole2("Hole 2", Vector) = (0,0,0,0)
        _Hole3("Hole 3", Vector) = (0,0,0,0)
        _HoleAlpha("Hole Alpha (四个窗的透明度)", Vector) = (0,0,0,0)
        _HoleCount("Hole Count", Float) = 0
        _Unlit("Unlit", Float) = 0

        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha("Enable External Alpha", Float) = 0
    }

    // 三个 Pass 共用的计算
    HLSLINCLUDE
        // 一条柔光线：离线中心 x，半宽 w，越远越淡（高斯形状，没有硬边）
        float SoftLine(float x, float w)
        {
            float k = x / max(w, 0.0005);
            return exp(-k * k);
        }

        // 一个窗对这个点的影响：
        //   keep —— 建筑这里还剩多少（1 = 不挖，0 = 挖空），多个窗取最小；
        //   glow —— 窗的绿色有多浓（边框 + 涟漪 + 淡绿底），多个窗取最大。
        void HoleEffect(float2 p, float4 hole, float alpha, float t, inout float keep, inout float glow)
        {
            if (hole.z <= 0.0001 || hole.w <= 0.0001) return;               // 半径是 0：这个窗没开
            float2 d = (p - hole.xy) / hole.zw;                              // 换算成「椭圆半径 = 1」的坐标
            float ang = atan2(d.y, d.x);                                     // 这个点在椭圆的哪个角度
            float wobble = 1.0 + 0.015 * sin(6.0 * ang + 3.0 * t);           // 边缘起伏（涟漪波动）
            float dist = length(d) / wobble;                                 // 到中心的距离（1 = 正好在边上）
            float k = smoothstep(0.75, 1.0, dist);                           // 75% 以内透明，75%~100% 渐变
            keep = min(keep, k);

            // 12-17 用户：边框 / 涟漪不用淡绿，用建筑自己的颜色。
            //   建筑在洞外本来就是实心的，画在那里看不出来，所以边框和涟漪都放进洞里面：
            //   边框 = 洞边内侧一圈淡淡的建筑轮廓（0.72 处），涟漪 = 从洞中间往外扩到边框、越扩越淡。
            float r = 0.5 * (hole.z + hole.w);                               // 平均半径（把线宽从「单位」换算过来）
            float coreW = 0.015 / r;                                         // 芯：线宽 0.03 → 半宽 0.015
            float haloW = 0.04 / r;                                          // 光晕：线宽 0.08 → 半宽 0.04
            const float rim = 0.72;                                          // 边框画在哪（洞完全透明的那一圈稍里面）
            float g = 0.5 * SoftLine(dist - rim, coreW)                      // 边框芯 0.5
                    + 0.2 * SoftLine(dist - rim, haloW);                     // 边框柔边 0.2

            // 两圈涟漪：每 1.2 秒放一圈，从 0.35 扩到边框 0.72，0.3 → 0；两圈错开 0.6 秒
            for (int i = 0; i < 2; i++)
            {
                float ph = frac((t + i * 0.6) / 1.2);
                g += 0.3 * (1.0 - ph) * SoftLine(dist - lerp(0.35, rim, ph), haloW);
            }

            g += 0.07 * (1.0 - k);                                           // 窗里很淡的一层建筑（同样往边上淡出）
            glow = max(glow, saturate(g) * alpha);                           // 开 / 关动画的透明度
        }

        // 把四个窗都算一遍
        void AllHoles(float2 p, float4 h0, float4 h1, float4 h2, float4 h3, float4 a, float n, float t,
                      out float keep, out float glow)
        {
            keep = 1.0; glow = 0.0;
            if (n > 0.5) HoleEffect(p, h0, a.x, t, keep, glow);
            if (n > 1.5) HoleEffect(p, h1, a.y, t, keep, glow);
            if (n > 2.5) HoleEffect(p, h2, a.z, t, keep, glow);
            if (n > 3.5) HoleEffect(p, h3, a.w, t, keep, glow);
        }

        // 合成：颜色永远是建筑自己的颜色，只改透明度 = 挖洞后剩下的 + 边框 / 涟漪 / 底 补回来的一点
        half4 Composite(half4 building, float keep, float glow)
        {
            half texA = building.a;                     // 这里原来有没有图
            half b = texA * keep;                       // 挖洞后建筑还剩的透明度
            half ga = texA * glow;                      // 边框 / 涟漪（只在有图的地方）
            return half4(building.rgb, ga + b * (1.0 - ga));
        }
    ENDHLSL

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite [_ZWrite]

        // —— 2D 光照的主 Pass ——
        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex LitVertex
            #pragma fragment LitFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color        : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color        : COLOR;
                float2 holeWS      : TEXCOORD6;     // 世界坐标（算窗用）
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Hole0, _Hole1, _Hole2, _Hole3;
                float4 _HoleAlpha;
                float _HoleCount;
                float _Unlit;
            CBUFFER_END

            Varyings LitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                o.holeWS = TransformObjectToWorld(input.positionOS).xy;
                return o;
            }

            half4 LitFragment(Varyings input) : SV_Target
            {
                float keep, glow;
                AllHoles(input.holeWS, _Hole0, _Hole1, _Hole2, _Hole3, _HoleAlpha, _HoleCount, _Time.y, keep, glow);

                // 先按原样算出建筑这一点的颜色（受光 / 不受光）
                half4 building = (_Unlit > 0.5)
                    ? input.color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv)
                    : CommonLitFragment(input, input.color);
                return Composite(building, keep, glow);
            }
            ENDHLSL
        }

        // —— 法线 Pass（照抄，不挖洞也无所谓：只影响法线贴图光照）——
        Pass
        {
            Tags { "LightMode" = "NormalsRendering"}

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex NormalsRenderingVertex
            #pragma fragment NormalsRenderingFragment

            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_NORMALS_INPUTS
                float4 color        : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_NORMALS_OUTPUTS
                half4   color           : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Normals2DCommon.hlsl"

            CBUFFER_START( UnityPerMaterial )
                half4 _Color;
                float4 _Hole0, _Hole1, _Hole2, _Hole3;
                float4 _HoleAlpha;
                float _HoleCount;
                float _Unlit;
            CBUFFER_END

            Varyings NormalsRenderingVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonNormalsVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 NormalsRenderingFragment(Varyings input) : SV_Target
            {
                return CommonNormalsFragment(input, input.color);
            }
            ENDHLSL
        }

        // —— 没有 2D 渲染器时的备用 Pass（不受光，同样挖洞画窗）——
        Pass
        {
            Tags { "LightMode" = "UniversalForward" "Queue"="Transparent" "RenderType"="Transparent"}

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex UnlitVertex
            #pragma fragment UnlitFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
                float2 holeWS : TEXCOORD6;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Hole0, _Hole1, _Hole2, _Hole3;
                float4 _HoleAlpha;
                float _HoleCount;
                float _Unlit;
            CBUFFER_END

            Varyings UnlitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color *_Color * unity_SpriteColor;
                o.holeWS = TransformObjectToWorld(input.positionOS).xy;
                return o;
            }

            half4 UnlitFragment(Varyings input) : SV_Target
            {
                float keep, glow;
                AllHoles(input.holeWS, _Hole0, _Hole1, _Hole2, _Hole3, _HoleAlpha, _HoleCount, _Time.y, keep, glow);
                half4 building = CommonUnlitFragment(input, input.color);
                return Composite(building, keep, glow);
            }
            ENDHLSL
        }
    }
}
