# ChemVR APK 构建与真机部署指引（Quest/PICO）

> 当前状态：**本机未安装 Android Build Support**（`D:\tuanjie\2022.3.62t15\Editor\Data\PlaybackEngines\AndroidPlayer` 不存在），因此 APK 尚未构建。按本文完成前置安装后，即可一键构建。

## 1. 前置：安装 Android Build Support（唯一硬门槛）

用**团结引擎 Hub**（或 Tuanjie Hub）操作：

1. 打开团结引擎 Hub → 「安装」→ 找到已安装的 2022.3.62t15 编辑器 → 「模块/修改」。
2. 勾选 **Android Build Support**，并确认同时安装：
   - Android SDK & NDK Tools
   - OpenJDK
   - Android SDK Platform-Tools
3. 等待下载安装完成（约 2–4 GB，需较长时间，建议挂机）。
4. 安装完成后重新打开团结引擎，确认 `D:\tuanjie\2022.3.62t15\Editor\Data\PlaybackEngines\AndroidPlayer` 目录存在。

> 若 Tuanjie Hub 无法安装模块，可在团结引擎官网下载 Android Build Support 离线包并解压到
> `D:\tuanjie\2022.3.62t15\Editor\Data\PlaybackEngines\AndroidPlayer`。

## 2. 构建 APK

```powershell
cd "C:\Users\臣臣\Desktop\My project (1)"
powershell -ExecutionPolicy Bypass -File scripts\build-apk.ps1
```

- 输出：`Builds\Android\ChemVR.apk`
- 构建参数（IL2CPP / ARM64 / OpenXR）已由项目场景与构建脚本内置，无需手动改 Player Settings。
- 若构建脚本尚不存在或需核对参数，检查 `ProjectSettings\ProjectSettings.asset` 中
  `AndroidTargetArchitectures`（应为 ARM64）与 XR 插件（OpenXR + Oculus/XR Plugin）均已勾选。

## 3. 安装到设备（二选一）

**方式 A：adb（推荐，可同时看日志）**

```powershell
# 设备开启开发者模式 + USB 调试，授权后：
adb install -r "C:\Users\臣臣\Desktop\My project (1)\Builds\Android\ChemVR.apk"
adb logcat -s Unity | Select-String -Pattern "ChemVR|danger|error"
```

**方式 B：SideQuest / 设备文件管理**

- 用 SideQuest 拖拽安装；或复制 APK 到头显文件管理器安装。

## 4. 部署清单（接《真机验收操作指引》）

1. 后端 jar 打包并在电脑上启动（监听 0.0.0.0:8080）。
2. 头显与电脑连接同一 Wi-Fi；当前电脑 WLAN 地址为 `172.24.44.108`。在头显浏览器打开 `http://172.24.44.108:8080/api/v1/vr/system/status`，应返回系统状态 JSON。
3. `Assets/Resources/AppConfig.asset` 已分别配置 PC 的 `serverUrl=http://localhost:8080` 和 Quest 的 `androidServerUrl=http://172.24.44.108:8080`。Python AI/TTS 辅助服务分别使用 `aiServerUrl=http://localhost:8090` 与 `androidAiServerUrl=http://172.24.44.108:8090`。IP 变化后更新 Android 地址并重新构建 APK。
4. 按 21 项验收表逐项执行并回填证据。

## 5. 验证通过标准

- [ ] Android Build Support 已安装（PlaybackEngines\AndroidPlayer 存在）
- [ ] `Builds\Android\ChemVR.apk` 生成，大小正常（几十 MB 级）
- [ ] 头显安装成功并可启动主场景
- [ ] 21 项验收表全部结论 ≠ 待验证
