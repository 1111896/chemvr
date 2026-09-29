# Unity AR/VR 入门模板

> **适用版本：** Unity 2022.3 LTS+ / 6000.x LTS
> **官方包：**
> - AR：`com.unity.xr.arfoundation`
> - VR：`com.unity.xr.interaction.toolkit`
> **难度：** ⭐⭐⭐⭐（高级，需要 XR 设备或模拟器测试）

---

## 目录

- [AR vs VR 5 分钟理解](#ar-vs-vr-5-分钟理解)
- [前置准备](#前置准备)
- [AR 模板 1：平面检测 + 放置虚拟物体](#ar-模板-1平面检测--放置虚拟物体)
- [AR 模板 2：图像追踪（在特定海报上叠加 3D 物体）](#ar-模板-2图像追踪在特定海报上叠加-3d-物体)
- [VR 模板 1：手柄抓取物体](#vr-模板-1手柄抓取物体)
- [VR 模板 2：UI 交互（VR 菜单）](#vr-模板-2ui-交互vr-菜单)
- [常见问题](#常见问题)

---

## AR vs VR 5 分钟理解

| 类型 | 设备 | 用户体验 | 典型应用 |
|------|------|----------|----------|
| **AR**（增强现实） | 手机/平板/AR 眼镜 | 现实画面 + 虚拟物体叠加 | 试穿、导航、教育 |
| **VR**（虚拟现实） | Quest/Vision Pro/PCVR | 100% 虚拟世界 | 游戏、模拟训练 |
| **MR**（混合现实） | Quest 3/Vision Pro | 现实 + 虚拟深度融合 | 工业、协作 |

**Unity XR 插件架构（XRI 2.x）：**
```
Application
    ↓
XR Interaction Toolkit（交互层）
    ↓
AR Foundation / OpenXR（平台层）
    ↓
iOS ARKit / Android ARCore / Quest 系统
```

---

## 前置准备

### AR 项目配置

1. **安装包**
   - `Window > Package Manager` 安装：
     - `AR Foundation`
     - `ARKit XR Plugin`（iOS）
     - `ARCore XR Plugin`（Android）

2. **平台切换**
   - `Edit > Project Settings > XR Plug-in Management`
   - 勾选 `Apple ARKit`（iOS）或 `Google ARCore`（Android）

3. **Android 额外配置**
   - `Player Settings > Android > Minimum API Level = 24`
   - 勾选 `ARCore Supported`
   - 设置 `Graphics APIs for Android` 移除 `Vulkan`（ARCore 不支持）

4. **iOS 额外配置**
   - `Player Settings > iOS > Camera Usage Description = "用于 AR 体验"`
   - 勾选 `ARKit Supported`

### VR 项目配置

1. **安装包**
   - `XR Interaction Toolkit`
   - `OpenXR Plugin`
   - `XR Plugin Management`

2. **平台切换**
   - `Edit > Project Settings > XR Plug-in Management` 勾选 `OpenXR`
   - 选 `Quest` / `Windows Mixed Reality` 等目标设备

3. **推荐场景结构**
   ```
   ├── XR Origin（玩家）
   │   ├── Camera Offset
   │   │   └── Main Camera
   │   ├── LeftHand Controller
   │   │   └── LeftHand Model
   │   └── RightHand Controller
   │       └── RightHand Model
   └── Floor（地面）
   ```

---

## AR 模板 1：平面检测 + 放置虚拟物体

> **作用：** 用户用手机扫描真实地面，识别平面后点击屏幕在平面上放置虚拟物体。

```csharp
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using System.Collections.Generic;

[RequireComponent(typeof(ARRaycastManager))]
[RequireComponent(typeof(ARPlaneManager))]
public class ARPlaceObject : MonoBehaviour
{
    [Header("要放置的预制体")]
    [SerializeField] private GameObject placeablePrefab;

    [Header("UI")]
    [SerializeField] private GameObject placementHint; // "请移动手机扫描地面"

    private ARRaycastManager raycastManager;
    private ARPlaneManager planeManager;
    private List<GameObject> placedObjects = new List<GameObject>();

    private void Awake()
    {
        raycastManager = GetComponent<ARRaycastManager>();
        planeManager = GetComponent<ARPlaneManager>();

        // 监听平面识别事件
        planeManager.planesChanged += OnPlanesChanged;
    }

    private void OnDestroy()
    {
        planeManager.planesChanged -= OnPlanesChanged;
    }

    private void Update()
    {
        // 触摸检测（移动端）
        if (Input.touchCount == 0) return;

        Touch touch = Input.GetTouch(0);
        if (touch.phase != TouchPhase.Began) return;

        // 从屏幕中心发射射线
        Vector2 screenCenter = new Vector2(Screen.width / 2, Screen.height / 2);
        List<ARRaycastHit> hits = new List<ARRaycastHit>();

        if (raycastManager.Raycast(screenCenter, hits, TrackableType.PlaneWithinPolygon))
        {
            // 命中平面
            Pose hitPose = hits[0].pose;
            PlaceObject(hitPose.position, hitPose.rotation);

            // 隐藏提示 UI
            if (placementHint != null) placementHint.SetActive(false);
        }
    }

    private void PlaceObject(Vector3 position, Quaternion rotation)
    {
        // 在命中位置实例化预制体
        GameObject obj = Instantiate(placeablePrefab, position, rotation);
        placedObjects.Add(obj);
    }

    private void OnPlanesChanged(ARPlanesChangedEventArgs args)
    {
        // 第一次识别到平面时显示提示
        if (placementHint != null && args.added.Count > 0 && placedObjects.Count == 0)
        {
            placementHint.SetActive(true);
        }
    }
}
```

**完整场景搭建步骤：**

1. **创建 AR Session**
   - Hierarchy 右键 → `XR > AR Session`

2. **创建 XR Origin**
   - Hierarchy 右键 → `XR > XR Origin`（旧版叫 `AR Session Origin`）

3. **添加组件到 XR Origin**
   - `AR Plane Manager`：识别真实地面
   - `AR Raycast Manager`：屏幕点击检测
   - `AR Place Object`（本脚本）

4. **创建可视化预制体**
   - 简单 Cube/Sphere 都行
   - 拖到 `placeablePrefab` 槽

5. **可视化平面（调试用）**
   - 创建材质 → 选 `Shader > AR Foundation > Plane Visualization`
   - 在 AR Plane Manager 的 `Plane Prefab` 字段设置一个带此材质的 Quad

6. **测试方法**
   - Android：打包 APK 到真机测试
   - iOS：打包到真机测试（模拟器不支持 AR）
   - 或在 Editor 用 `AR Foundation Remote` 插件

---

## AR 模板 2：图像追踪（在特定海报上叠加 3D 物体）

> **作用：** 扫描预先制作好的图片（如海报、卡片），在图片位置叠加 3D 物体。

```csharp
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using System.Collections.Generic;

[RequireComponent(typeof(ARTrackedImageManager))]
public class ARImageTracker : MonoBehaviour
{
    [Header("图片数据库")]
    [SerializeField] private GameObject[] prefabsToSpawn; // 按图片名匹配

    private ARTrackedImageManager trackedImageManager;
    private Dictionary<string, GameObject> spawnedPrefabs = new Dictionary<string, GameObject>();

    private void Awake()
    {
        trackedImageManager = GetComponent<ARTrackedImageManager>();
    }

    private void OnEnable()
    {
        trackedImageManager.trackedImagesChanged += OnTrackedImagesChanged;
    }

    private void OnDisable()
    {
        trackedImageManager.trackedImagesChanged -= OnTrackedImagesChanged;
    }

    private void OnTrackedImagesChanged(ARTrackedImagesChangedEventArgs args)
    {
        // 新识别到图片
        foreach (var trackedImage in args.added)
        {
            SpawnOrUpdate(trackedImage);
        }

        // 图片位置/旋转更新
        foreach (var trackedImage in args.updated)
        {
            UpdateObject(trackedImage);
        }

        // 图片丢失
        foreach (var trackedImage in args.removed)
        {
            RemoveObject(trackedImage);
        }
    }

    private void SpawnOrUpdate(ARTrackedImage trackedImage)
    {
        string name = trackedImage.referenceImage.name;

        // 根据图片名找预制体
        GameObject prefab = FindPrefabByName(name);
        if (prefab == null) return;

        // 避免重复创建
        if (spawnedPrefabs.ContainsKey(name)) return;

        GameObject obj = Instantiate(prefab, trackedImage.transform);
        obj.transform.localPosition = Vector3.zero;
        obj.transform.localRotation = Quaternion.identity;
        spawnedPrefabs[name] = obj;
    }

    private void UpdateObject(ARTrackedImage trackedImage)
    {
        if (spawnedPrefabs.TryGetValue(trackedImage.referenceImage.name, out var obj))
        {
            // 跟随图片移动
            obj.transform.position = trackedImage.transform.position;
            obj.transform.rotation = trackedImage.transform.rotation;
        }
    }

    private void RemoveObject(ARTrackedImage trackedImage)
    {
        if (spawnedPrefabs.TryGetValue(trackedImage.referenceImage.name, out var obj))
        {
            Destroy(obj);
            spawnedPrefabs.Remove(trackedImage.referenceImage.name);
        }
    }

    private GameObject FindPrefabByName(string name)
    {
        foreach (var p in prefabsToSpawn)
        {
            if (p.name == name) return p;
        }
        return null;
    }
}
```

**步骤：**

1. **创建图片参考库**
   - Project 右键 → `Create > XR > Reference Image Library`
   - 添加识别图片（必须用真实拍摄或正方形 PNG/JPG）

2. **设置 AR Tracked Image Manager**
   - 在 XR Origin 上添加 `AR Tracked Image Manager`
   - 拖入 Reference Image Library

3. **添加本脚本到 XR Origin**

4. **创建对应的 3D 预制体**
   - 预制体名字必须和参考图片名字一致

---

## VR 模板 1：手柄抓取物体

> **作用：** 用 Quest 控制器或手柄抓取、移动、释放 3D 物体。

```csharp
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

[RequireComponent(typeof(XRGrabInteractable))]
public class VRGrabbable : XRGrabInteractable
{
    private Vector3 initialPosition;
    private Quaternion initialRotation;

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        // 抓取时的逻辑：播放音效、显示高亮等
        Debug.Log($"[VR] 物体被 {args.interactorObject.transform.name} 抓取");

        // 记录初始位置
        initialPosition = transform.position;
        initialRotation = transform.rotation;
    }

    protected override void OnSelectExited(SelectExitEventArgs args)
    {
        base.OnSelectExited(args);
        Debug.Log("[VR] 物体被释放");
    }
}
```

**步骤：**

1. **场景已有 XR Origin + Left/Right Hand Controller**（按前置准备创建）

2. **给可抓取物体添加组件**
   - `Rigidbody`（必须）
   - `XR Grab Interactable`（XRI 2.x 自动包含；旧版用此脚本）
   - `VR Grabbable`（可选，本脚本提供事件回调）

3. **配置 Controller**
   - Left/Right Hand Controller 上应有 `XR Ray Interactor`（远距离抓取）
   - 或 `XR Direct Interactor`（近距离抓取，需要加 `Sphere Collider` 触发器）

4. **测试方法**
   - Quest：用 USB-C 连电脑，开启 Quest Link
   - 或直接在 Quest 上运行 Build 后的 APK

---

## VR 模板 2：UI 交互（VR 菜单）

> **作用：** 在 VR 中显示 3D 浮空菜单，用射线点击按钮。

**步骤：**

1. **创建 World Space Canvas**
   - Hierarchy 右键 → `UI > Canvas`
   - Canvas 组件的 `Render Mode` = `World Space`
   - 调整 Rect Transform 大小和位置

2. **添加 Tracked Device Graphic Raycaster**
   - 选中 Canvas → Add Component → `Tracked Device Graphic Raycaster`（XR 专用）
   - 这样 Controller 射线才能命中 UI

3. **加 EventSystem**
   - 确保场景中有 `EventSystem` GameObject
   - 添加 `XR UI Input Module` 组件（替换 Standalone Input Module）

4. **配置 Controller 射线**
   - XR Ray Interactor 组件里 `Raycast Mask` 包含 `UI`

5. **写按钮响应脚本（普通 UnityEvent 即可）**
   - 选中按钮 → Inspector → Button 组件 → OnClick 拖方法

---

## 常见问题

### Q1：Android AR 应用一打开就闪退
**A：**
- 检查 `Player Settings > Android > Minimum API Level >= 24`
- 勾选 `Player Settings > Android > ARCore Supported`
- 在 Gradle 中强制 `targetSdkVersion >= 30`
- 真机必须支持 ARCore（https://developers.google.com/ar/devices）

### Q2：iOS 提示「Camera not allowed」
**A：** 必须在 `Info.plist` 添加 `NSCameraUsageDescription`（Unity 在 Player Settings > iOS > Camera Usage Description 设置）

### Q3：VR 应用在 Quest 中画面卡顿
**A：**
- Quest 性能有限，必须开启 `Oculus > Tools > OVR Performance > Use GPU Profiler`
- 用 URP 而不是 Built-in（URP 对移动端 XR 优化更好）
- 关闭 MSAA（URP 的 `Anti Aliasing (Post Processing)` 设 None）
- 帧率锁定 72Hz 或 90Hz：`OVRManager > Target Frame Rate`

### Q4：XR Origin 编辑器中看不到相机
**A：** 在 Project Settings > XR Plug-in Management 中添加「Mock Runtime」（编辑器用模拟器）

### Q5：AR 平面识别慢/不识别
**A：**
- 真实环境光线要充足，避免过暗/过曝
- 平面要有明显纹理（纯白墙不容易识别）
- 缓慢移动手机，给算法时间
- 启用 `ARPlaneManager > Detection Mode = Everything`

---

## 下一步学习路径

1. **官方示例项目**
   - Package Manager 安装时勾选「Import Samples」
   - AR Foundation Samples：完整示例集合
   - XR Interaction Toolkit Samples：VR 交互模板

2. **Quest 开发专题**
   - Meta Quest Developer Hub：https://developer.oculus.com/
   - 推荐用 OpenXR（跨设备兼容）

3. **进阶话题**
   - 空间锚点（AR 物体固定在真实位置，下次进入还在）
   - 多人 AR 协作（AR Collaboration）
   - 手势识别（Hand Tracking）
   - 眼动追踪（Eye Tracking）
   - Passthrough 透视（Quest 3 混合现实）

4. **性能优化**
   - Foveated Rendering（注视点渲染，Quest Pro 支持）
   - 固定注视点渲染（Fixed Foveated Rendering）
   - 单通道立体渲染（Single Pass Instanced）
