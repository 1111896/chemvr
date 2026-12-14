# ChemVR APK 构建与真机部署指引（Quest/PICO）

> 更新日期：2026-10-30。Android ARM64/OpenXR APK 已生成并通过本机工程验证。Quest/PICO 实体头显尚未授权接入，真机安装和交互验收仍待完成。

## 1. 前置：确认 Android Build Support

使用的 Tuanjie Editor 需包含 Android Build Support。默认选择可用的安装；也可通过 `-UnityPath` 明确指定 Editor：

`D:\tuanjie\<版本>\Editor\Data\PlaybackEngines\AndroidPlayer`

正式构建时，该目录应包含 SDK、NDK、OpenJDK 和 Platform-Tools。缺失时再通过团结引擎 Hub 补装 Android Build Support。仅做 Quest 配置校验时无需安装该模块。

## 2. 构建 APK

```powershell
pwsh -ExecutionPolicy Bypass -File .\scripts\build-apk.ps1
```

如需指定 Editor：

```powershell
pwsh -ExecutionPolicy Bypass -File .\scripts\build-apk.ps1 -UnityPath 'D:\tuanjie\2022.3.62t17\Editor\Tuanjie.exe'
```

- 正式输出路径：`Builds\ChemVR.apk`
- 正式包名：`com.chemistrylab.vrlab`
- 当前 APK：ARM64、minSdk 29、targetSdk 34，OpenXR 已启用；详细 SHA256 和构建时间见 `Builds\ChemVR.apk.build-info.txt`。
- 构建前仅校验 Quest 配置：`pwsh -ExecutionPolicy Bypass -File .\scripts\build-apk.ps1 -UnityPath 'D:\tuanjie\2022.3.62t17\Editor\Tuanjie.exe' -ValidateOnly`
- 构建参数（IL2CPP / ARM64 / OpenXR）已由项目场景与构建脚本内置，无需手动改 Player Settings。
- 若构建脚本尚不存在或需核对参数，检查 `ProjectSettings\ProjectSettings.asset` 中
  `AndroidTargetArchitectures`（应为 ARM64）与 XR 插件（OpenXR + Oculus/XR Plugin）均已勾选。

## 3. 安装到设备（二选一）

**方式 A：adb（推荐，可同时看日志）**

```powershell
# 设备开启开发者模式 + USB 调试，授权后：
pwsh -ExecutionPolicy Bypass -File .\scripts\accept-vr.ps1
```

**方式 B：SideQuest / 设备文件管理**

- 仅用于手动安装。最终验收仍需连接 ADB 设备，并由 `accept-vr.ps1` 采集安装、启动和日志证据。
- 验收脚本会确认设备厂商/型号匹配 Meta/Oculus Quest 或 PICO。无授权设备或发现普通 Android 设备时会阻断，不会记录为真机通过。
- 无头显时可运行 `pwsh -ExecutionPolicy Bypass -File .\scripts\accept-vr.ps1 -SelfTest` 验证设备身份门禁，不会连接或安装设备。

## 4. 部署清单（接《真机验收操作指引》）

1. 运行 `pwsh -ExecutionPolicy Bypass -File .\scripts\prepare-lan.ps1 -Build -Start -ConfigureAppConfig`，自动选择当前 WLAN 地址并启动后端。
2. 头显与电脑连接同一 Wi-Fi；在头显浏览器打开脚本输出的 `/api/v1/vr/system/status` 地址，应返回系统状态 JSON。
3. `serverUrl` 保持 `http://localhost:8080`，Android 地址由 `prepare-lan.ps1 -ConfigureAppConfig` 写入；IP 变化后重新执行该命令并重建 APK。
4. 按 `docs\真机验收操作指引.md` 完成第 4–21 项头显录屏并回填验收表。当前正式范围为第 1–21 项：3 项机器已验证、18 项待真机验收。

## 5. 验证通过标准

- [ ] （仅需重建时）Android Build Support 已安装（PlaybackEngines\AndroidPlayer 存在）
- [x] `Builds\ChemVR.apk` 已生成，包名为 `com.chemistrylab.vrlab`，大小及 SHA256 与构建收据一致
- [ ] `adb devices -l` 显示已授权的 Quest/PICO 实体头显，且型号门禁通过
- [ ] 正式包安装成功并启动，保存设备信息与 `logcat`
- [ ] 第 4–21 项录屏/截图证据已归档，验收表结论已依据证据回填
- [ ] 第 1–21 项均已结论闭合；机器验证不得替代头显真机通过
