# Unity 视觉特效与 Shader 入门

> **适用版本：** Unity 2022.3 LTS+ / 6000.x LTS
> **推荐渲染管线：** URP（通用渲染管线）— Built-in 也兼容
> **难度：** ⭐⭐⭐（Shader 部分偏中高级）

---

## 目录

- [Shader 基础概念 5 分钟理解](#shader-基础概念-5-分钟理解)
- [模板 1：URP Unlit Shader（自定义颜色 + 闪烁）](#模板-1urp-unlit-shader自定义颜色--闪烁)
- [模板 2：Shader Graph 入门（颜色渐变）](#模板-2shader-graph-入门颜色渐变)
- [模板 3：后处理 Bloom 辉光效果](#模板-3后处理-bloom-辉光效果)
- [模板 4：Dissolve 溶解效果](#模板-4dissolve-溶解效果)
- [常见问题](#常见问题)

---

## Shader 基础概念 5 分钟理解

| 概念 | 作用 | 类比 |
|------|------|------|
| **Shader** | 告诉 GPU 怎么画这个物体 | 物体的「绘画说明书」 |
| **Vertex Shader** | 处理每个顶点的位置 | 决定形状怎么变形 |
| **Fragment (Pixel) Shader** | 处理每个像素的颜色 | 决定每个点涂什么颜色 |
| **HLSL / ShaderLab** | Unity 的 Shader 语言 | 编程语言 |
| **Shader Graph** | 节点式可视化 Shader 编辑器 | 积木式编程 |
| **Material** | Shader 的参数实例（Inspector 中调） | 菜谱 + 食材配比 |
| **Properties** | 在 Inspector 暴露的参数 | 菜谱里的「盐少许」 |

**URP vs Built-in 重要区别：**
- URP 用 `LightMode = UniversalForward` / `UniversalForwardOnly`
- Built-in 用 `LightMode = ForwardBase` / `Always`
- 本模板的 Shader 都基于 URP（推荐），Built-in 用户需替换 LightMode 标签

---

## 模板 1：URP Unlit Shader（自定义颜色 + 闪烁）

> **作用：** 不受光照影响的自发光物体，常用于 UI 元素、特效、警示灯。

```hlsl
// 文件保存为 Assets/Shaders/FlashUnlit.shader
Shader "Custom/FlashUnlit"
{
    Properties
    {
        _BaseColor ("基础颜色", Color) = (1,1,1,1)
        _FlashColor ("闪烁颜色", Color) = (1,0,0,1)
        _FlashSpeed ("闪烁速度", Range(0, 20)) = 5
        _FlashStrength ("闪烁强度", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        LOD 100

        Pass
        {
            Name "Unlit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 worldPos : TEXCOORD0;
            };

            float4 _BaseColor;
            float4 _FlashColor;
            float _FlashSpeed;
            float _FlashStrength;

            Varyings vert (Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.worldPos = TransformObjectToWorld(IN.positionOS.xyz);
                return OUT;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                // 用 sin 函数制造周期性闪烁
                float flash = sin(_Time.y * _FlashSpeed) * 0.5 + 0.5;
                float t = flash * _FlashStrength;
                half3 finalColor = lerp(_BaseColor.rgb, _FlashColor.rgb, t);
                return half4(finalColor, 1);
            }
            ENDHLSL
        }
    }
}
```

**使用方法：**
1. Project 窗口右键 → `Create > Shader > Unlit Shader`
2. 把上面的代码粘贴进去，命名为 `FlashUnlit`
3. 创建 Material → 选 `Shader > Custom > Flash Unlit`
4. 调 Inspector 中的颜色/速度/强度
5. 把 Material 拖到任意物体上即可看到闪烁效果

---

## 模板 2：Shader Graph 入门（颜色渐变）

> **作用：** 不写代码，用节点编辑器做出复杂着色器。**强烈推荐新手用 Shader Graph 而不是手写 HLSL。**

### 步骤

1. **创建 Shader Graph 资产**
   - Project 右键 → `Create > Shader Graph > URP > Lit Shader Graph`（受光照）或 `Unlit Shader Graph`（不受光照）
   - 命名为 `RainbowGradient`

2. **节点连线（5 个节点搞定）**
   ```
   Time ────┐
            ├──► Multiply ──► Lerp A
   Float(1)──┘                │
   Vector3(红色)──────────────┤
                              ├──► Lerp ──► Base Color
   Time ────┐                │
            ├──► Multiply ──► Lerp B
   Float(1)──┘                │
   Vector3(蓝色)──────────────┘
   ```

3. **详细步骤：**
   - 拖入 `Time` 节点（取 `Time > Sine Time` 输出，范围 -1 到 1）
   - 拖入 `Multiply` 节点，将 Time × 2
   - 拖入 `Lerp` 节点，连接 A = Multiply 输出，B = 1
   - 拖入 `Color` 节点（红色）连接到 Lerp 的 A
   - 再拖入一个 `Lerp` 节点，第二个 Color = 蓝色
   - 把第一个 Lerp 输出连到第二个 Lerp 的 T
   - 第二个 Lerp 输出连到 `Fragment > Base Color`

4. **保存 + 创建 Material**
   - 保存 Graph → 创建 Material → 选 `Shader > Custom > Rainbow Gradient`
   - 拖到物体上

---

## 模板 3：后处理 Bloom 辉光效果

> **作用：** 让画面中的亮色部分发光，营造科幻、梦幻氛围。**用 URP Volume 组件实现，零代码。**

### 步骤

1. **确认 URP 已启用**
   - `Project Settings > Graphics > Scriptable Render Pipeline Settings` 选 URP 资产

2. **场景中加 Volume**
   - Hierarchy 右键 → `Volume > Global Volume`（全局生效）
   - 选中 Volume → Inspector → `Add Override > Post-processing > Bloom`

3. **配置 Bloom 参数**

   | 参数 | 推荐值 | 效果 |
   |------|--------|------|
   | **Threshold** | 0.9 | 高于此亮度的像素会发光 |
   | **Intensity** | 1.0 | 发光强度 |
   | **Scatter** | 0.7 | 光晕扩散范围 |
   | **Tint** | 白色 | 发光颜色（可改为黄色营造温暖感） |

4. **让物体发光**
   - 选中物体 → 材质使用 `Unlit` shader 或自发光材质
   - 颜色亮度调到超过 Threshold 的值（>1.0 即可）
   - 或使用 **Emission** 颜色

**示例 C#（动态控制辉光强度）：**
```csharp
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class BloomController : MonoBehaviour
{
    [SerializeField] private Volume globalVolume;
    [SerializeField] private float pulseSpeed = 2f;

    private Bloom bloom;

    private void Start()
    {
        if (globalVolume != null && globalVolume.profile.TryGet<Bloom>(out bloom))
        {
            Debug.Log("Bloom 组件已就绪");
        }
    }

    private void Update()
    {
        if (bloom == null) return;
        // 让辉光强度周期性脉动
        bloom.intensity.value = 1f + Mathf.Sin(Time.time * pulseSpeed) * 0.5f;
    }
}
```

---

## 模板 4：Dissolve 溶解效果

> **作用：** 物体从有到无逐渐消失，常用于死亡特效、传送门。

**Shader（URP）：**
```hlsl
Shader "Custom/Dissolve"
{
    Properties
    {
        _BaseMap ("主纹理", 2D) = "white" {}
        _BaseColor ("基础颜色", Color) = (1,1,1,1)
        _DissolveMap ("溶解噪声纹理", 2D) = "white" {}
        _DissolveAmount ("溶解程度", Range(0,1)) = 0
        _EdgeWidth ("边缘宽度", Range(0, 0.3)) = 0.05
        _EdgeColor ("边缘颜色", Color) = (1,0.5,0,1)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DissolveMap); SAMPLER(sampler_DissolveMap);

            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float _DissolveAmount;
            float _EdgeWidth;
            float4 _EdgeColor;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                half4 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                half dissolveValue = SAMPLE_TEXTURE2D(_DissolveMap, sampler_DissolveMap, IN.uv).r;

                // 丢弃完全溶解部分
                clip(dissolveValue - _DissolveAmount);

                // 边缘高亮
                float edge = smoothstep(_DissolveAmount, _DissolveAmount + _EdgeWidth, dissolveValue);
                half3 finalColor = lerp(_EdgeColor.rgb, baseColor.rgb, edge);
                return half4(finalColor, 1);
            }
            ENDHLSL
        }
    }
}
```

**C# 控制器（动态调节溶解度）：**
```csharp
using UnityEngine;

public class DissolveController : MonoBehaviour
{
    [SerializeField] private Renderer targetRenderer;
    [SerializeField] private float dissolveSpeed = 0.5f;
    private MaterialPropertyBlock mpb;
    private float currentAmount;
    private bool dissolving;

    private void Awake()
    {
        mpb = new MaterialPropertyBlock();
    }

    private void Update()
    {
        if (!dissolving) return;
        currentAmount += dissolveSpeed * Time.deltaTime;
        if (currentAmount >= 1f)
        {
            currentAmount = 1f;
            dissolving = false;
            gameObject.SetActive(false);
        }
        mpb.SetFloat("_DissolveAmount", currentAmount);
        targetRenderer.SetPropertyBlock(mpb);
    }

    public void StartDissolve() => dissolving = true;
}
```

**使用方法：**
1. 准备一张噪声纹理（Project 右键 → `Create > Noise Texture` 或网上下载）
2. 用上面的 Shader 创建 Material，把噪声纹理拖到 `_DissolveMap`
3. 把 Material 给目标物体
4. 挂上 C# 脚本，调用 `StartDissolve()` 触发效果

---

## 常见问题

### Q1：Shader 报错「undeclared identifier 'TransformObjectToHClip'」
**A：** 缺少 URP 头文件 include。检查是否有这一行：
```hlsl
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
```

### Q2：Material 显示为粉红色（missing shader）
**A：** 原因和解决：
- **URP 项目用了 Built-in Shader**：在 Project 中搜这个 Shader，修改 LightMode 为 `UniversalForward`
- **Shader 代码语法错误**：看 Console 报错，修复后 Shader 才会重新编译

### Q3：Shader Graph 修改了但 Game 视图没变化
**A：** 排查顺序：
1. 确认保存了 Shader Graph（Ctrl+S）
2. Shader Graph 窗口右上角确认状态是「Saved」而非「Modified」
3. 检查 Material 是不是还在引用这个 Graph

### Q4：后处理 Bloom 没效果
**A：**
- Volume 组件的 `Mode` 要设为 `Global` 或 `Local`
- `Profile` 字段不能为空
- 物体亮度要超过 Threshold
- 场景需要至少一个有 URP Camera 标签的相机

### Q5：怎么做出「水/玻璃/金属」效果？
**A：** 在 URP Lit Shader 的 Material 面板里调：
- **金属（Metal）**：Metallic = 1，Base Color 调浅灰
- **玻璃（Glass）**：Surface Type = Transparent，Metallic = 0，Base Color 调浅蓝半透明
- **水（Water）**：用 URP 的 `Lit` + Shader Graph 自己做波动

---

## 下一步学习路径

1. **Shader Graph 官方教程**：https://learn.unity.com/tutorial/shader-graph-overview
2. **URP 文档**：https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@latest
3. **VFX Graph**：粒子特效的节点化编辑器，适合做大量粒子（火焰/烟雾）
4. **HLSL 进阶**：写自定义 Render Feature 做出独特效果
5. **后处理扩展**：除了 Bloom 还有 Depth of Field（景深）、Motion Blur（运动模糊）、Color Adjustments（调色）
