# Unity 网络联机模板（Netcode for GameObjects）

> **适用版本：** Unity 2022.3 LTS+ / 6000.x LTS
> **官方包：** `com.unity.netcode.gameobjects`（Package Manager 安装）
> **难度：** ⭐⭐⭐（中级，需要理解客户端-服务器模型）

---

## 目录

- [前置准备](#前置准备)
- [核心概念 5 分钟理解](#核心概念-5-分钟理解)
- [模板 1：网络管理器（启动 Host/Client）](#模板-1网络管理器启动-hostclient)
- [模板 2：网络同步玩家位置](#模板-2网络同步玩家位置)
- [模板 3：网络变量同步血量](#模板-3网络变量同步血量)
- [模板 4：RPC 远程过程调用](#模板-4rpc-远程过程调用)
- [常见问题](#常见问题)

---

## 前置准备

1. **安装 Netcode 包**
   - 打开 `Window > Package Manager`
   - 搜索 `Netcode for GameObjects`
   - 点击 `Install`

2. **创建场景网络配置**
   - `Edit > Project Settings > Netcode for GameObjects`
   - 默认设置即可（生产环境可调整 Tick Rate）

3. **理解两个重要组件**
   - `NetworkManager`：场景里只能有 1 个，管理整个网络会话
   - `NetworkObject`：所有需要联网的预制体必须挂这个组件

---

## 核心概念 5 分钟理解

| 概念 | 作用 | 类比 |
|------|------|------|
| **Host** | 一个玩家既当服务器又当客户端 | 房主 |
| **Server** | 纯服务器，不显示画面 | 直播平台 |
| **Client** | 普通玩家 | 观众 |
| **NetworkObject** | 联网对象标识 | 联网设备的「MAC 地址」 |
| **NetworkVariable** | 自动同步的变量 | 共享文档 |
| **RPC** | 一端调用，另一端执行 | 群发消息 |
| **Spawn** | 在网络上生成对象 | 邀请玩家进房间 |

> 联机时**只允许服务器 Spawn 对象**，客户端会收到通知自动创建副本。

---

## 模板 1：网络管理器（启动 Host/Client）

> **作用：** 游戏开始时让玩家选择当 Host（开房）还是 Client（加入），并通过 UI 输入房间 IP。

```csharp
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class NetworkBootstrap : MonoBehaviour
{
    [Header("UI 引用")]
    [SerializeField] private GameObject menuPanel;
    [SerializeField] private TMP_InputField ipInput;
    [SerializeField] private Button hostButton;
    [SerializeField] private Button clientButton;
    [SerializeField] private TextMeshProUGUI statusText;

    [Header("玩家预制体（必须含 NetworkObject）")]
    [SerializeField] private GameObject playerPrefab;

    private void Awake()
    {
        // 绑定按钮事件
        hostButton.onClick.AddListener(StartHost);
        clientButton.onClick.AddListener(StartClient);
        ipInput.text = "127.0.0.1"; // 默认本机 IP
    }

    private void Start()
    {
        // 注册玩家预制体到 NetworkManager
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.NetworkConfig.PlayerPrefab = playerPrefab;
            // 监听连接状态变化
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
        }
    }

    private void StartHost()
    {
        if (NetworkManager.Singleton.StartHost())
        {
            statusText.text = "已作为 Host 启动，等待玩家加入...";
            menuPanel.SetActive(false);
            Debug.Log("[Network] Host 启动成功");
        }
        else
        {
            statusText.text = "Host 启动失败";
        }
    }

    private void StartClient()
    {
        // 设置连接地址（从输入框读取）
        NetworkManager.Singleton.NetworkConfig.ConnectionData = System.Text.Encoding.UTF8.GetBytes(ipInput.text);
        if (NetworkManager.Singleton.StartClient())
        {
            statusText.text = $"正在连接到 {ipInput.text}...";
        }
        else
        {
            statusText.text = "连接失败，请检查 IP";
        }
    }

    private void OnClientConnected(ulong clientId)
    {
        Debug.Log($"[Network] 客户端 {clientId} 已连接");
        if (NetworkManager.Singleton.IsHost)
        {
            statusText.text = $"玩家 {clientId} 已加入";
        }
    }

    private void OnClientDisconnected(ulong clientId)
    {
        Debug.LogWarning($"[Network] 客户端 {clientId} 断开连接");
        statusText.text = "连接断开";
    }

    private void OnDestroy()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        }
    }
}
```

**挂载步骤：**
1. 创建一个空 GameObject "NetworkManager"，挂上 `NetworkManager` 组件 + `UnityTransport` 组件 + 本脚本
2. 创建玩家预制体，挂 `NetworkObject` 组件，拖到 `playerPrefab` 槽
3. **重要**：把玩家预制体拖到 NetworkManager 的 `Player Prefab` 字段
4. 创建菜单 UI（开始/加入按钮 + IP 输入框），关联到脚本

**测试方法：**
1. 打包 Windows 版本（或用 ParrelSync 克隆多份编辑器）
2. 一份点 Host，一份输入 `127.0.0.1` 点 Client
3. 应该能看到两个玩家在同一场景

---

## 模板 2：网络同步玩家位置

> **作用：** 每个客户端控制自己的角色，位置自动同步给其他玩家。

```csharp
using Unity.Netcode;
using UnityEngine;

// 必须挂在含 NetworkObject 的玩家预制体上
public class NetworkPlayer : NetworkBehaviour
{
    [Header("移动参数")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("网络同步设置")]
    [SerializeField] private float syncInterval = 0.05f; // 20 次/秒

    // NetworkVariable：服务器写入，所有客户端自动收到新值
    private NetworkVariable<Vector3> netPosition = new NetworkVariable<Vector3>(
        default,                                    // 初始值
        NetworkVariableReadPermission.Everyone,     // 谁能读
        NetworkVariableWritePermission.Server);     // 谁能写

    // 只在本地玩家的客户端执行 Update（其他玩家的角色不接收本地输入）
    public override void OnNetworkSpawn()
    {
        if (IsOwner) // 当前玩家控制自己
        {
            Debug.Log($"[Player] 我是 Owner，ID = {OwnerClientId}");
        }
    }

    private void Update()
    {
        if (!IsOwner) return; // 非 Owner 不处理输入

        // 本地移动
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");
        Vector3 move = new Vector3(h, v, 0).normalized * moveSpeed * Time.deltaTime;
        transform.position += move;

        // 把新位置同步给服务器（其他客户端会收到 netPosition 变化的通知）
        if (IsOwner)
        {
            UpdatePositionServerRpc(transform.position);
        }
    }

    // ServerRpc：在客户端调用，在服务器执行
    [ServerRpc]
    private void UpdatePositionServerRpc(Vector3 newPos)
    {
        netPosition.Value = newPos; // 服务器更新 NetworkVariable
    }

    // 监听网络变量变化（所有客户端都会触发）
    private void LateUpdate()
    {
        if (!IsOwner) // 非 Owner 玩家：跟随网络变量更新位置
        {
            transform.position = Vector3.Lerp(transform.position, netPosition.Value, Time.deltaTime * 10f);
        }
    }
}
```

**关键点：**
- `IsOwner` = 当前对象归本客户端控制（只能有 1 个）
- `IsServer` = 当前是服务器
- `IsClient` = 当前是客户端
- `ServerRpc` 末尾必须带 `ServerRpc` 后缀
- `NetworkVariable` 是自动同步的「共享变量」

---

## 模板 3：网络变量同步血量

```csharp
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

// 玩家血量网络同步组件
public class NetworkHealth : NetworkBehaviour
{
    // 只在服务器可写，所有客户端可读
    public NetworkVariable<int> currentHealth = new NetworkVariable<int>(
        100,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> isDead = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    [Header("事件")]
    public UnityEvent<int> onHealthChanged;
    public UnityEvent onDeath;

    public override void OnNetworkSpawn()
    {
        // 订阅变量变化（当服务器修改时自动调用）
        currentHealth.OnValueChanged += OnHealthValueChanged;
        isDead.OnValueChanged += OnDeadValueChanged;
    }

    public override void OnNetworkDespawn()
    {
        currentHealth.OnValueChanged -= OnHealthValueChanged;
        isDead.OnValueChanged -= OnDeadValueChanged;
    }

    // 客户端调用：受到伤害时
    public void TakeDamage(int damage)
    {
        if (!IsServer)
        {
            // 客户端通过 RPC 通知服务器
            TakeDamageServerRpc(damage);
        }
        else
        {
            ApplyDamage(damage);
        }
    }

    [ServerRpc]
    private void TakeDamageServerRpc(int damage)
    {
        ApplyDamage(damage);
    }

    private void ApplyDamage(int damage)
    {
        if (isDead.Value) return;
        currentHealth.Value = Mathf.Max(0, currentHealth.Value - damage);
        if (currentHealth.Value == 0) isDead.Value = true;
    }

    private void OnHealthValueChanged(int oldVal, int newVal)
    {
        onHealthChanged?.Invoke(newVal);
    }

    private void OnDeadValueChanged(bool oldVal, bool newVal)
    {
        if (newVal) onDeath?.Invoke();
    }
}
```

---

## 模板 4：RPC 远程过程调用

> **作用：** 让一端执行的方法在另一端也执行。用于「开火」「发聊天消息」等一次性事件。

```csharp
using Unity.Netcode;
using UnityEngine;

public class NetworkChat : NetworkBehaviour
{
    // ClientRpc：从服务器调用，在所有客户端执行
    [ClientRpc]
    private void BroadcastMessageClientRpc(string message, ulong senderId)
    {
        Debug.Log($"[聊天] 玩家 {senderId}: {message}");
        // 显示到 UI...
    }

    // ServerRpc：客户端调用，在服务器执行
    [ServerRpc(RequireOwnership = false)] // 任何人都能调用
    private void SendMessageServerRpc(string message, ServerRpcParams rpcParams = default)
    {
        ulong senderId = rpcParams.Receive.SenderClientId;
        // 服务器再广播给所有客户端
        BroadcastMessageClientRpc(message, senderId);
    }

    private void Update()
    {
        if (!IsOwner) return;

        if (Input.GetKeyDown(KeyCode.Return))
        {
            SendMessageServerRpc($"玩家 {OwnerClientId} 说话了");
        }
    }
}
```

**RPC 三种类型对比：**

| 类型 | 调用方 | 执行方 | 用途 |
|------|--------|--------|------|
| `ServerRpc` | 客户端 | 服务器 | 玩家操作反馈给服务器 |
| `ClientRpc` | 服务器 | 所有客户端 | 服务器通知客户端事件 |
| `ClientRpcParams` 定向 | 服务器 | 指定客户端 | 只发给某个玩家 |

---

## 常见问题

### Q1：打包后第二份 Client 连不上 Host
**A：** Unity 默认 Transport 用本地 IP。打包后局域网联机需要：
- 改用 `UnityTransport` 组件，设置 `Connection Data > Address = 0.0.0.0` 监听所有 IP
- 客户端输入 Host 机器的局域网 IP（如 `192.168.1.100`）
- 两台机器必须在同一局域网/网段

### Q2：玩家预制体没自动生成
**A：** 检查 3 件事：
1. 预制体有 `NetworkObject` 组件
2. NetworkManager 的 `Player Prefab` 字段已设置
3. 预制体在 `Assets/Resources/` 或已注册到 `NetworkPrefabsList`

### Q3：报错「Only the server can spawn NetworkObjects」
**A：** Spawn 只能在服务器调用。客户端要生成对象时必须通过 `ServerRpc` 通知服务器：
```csharp
[ServerRpc]
private void SpawnBulletServerRpc() {
    var bullet = Instantiate(bulletPrefab);
    bullet.GetComponent<NetworkObject>().Spawn();
}
```

### Q4：延迟高 / 卡顿
**A：**
- 减小同步频率：调整 `NetworkManager > NetworkConfig > Tick Rate`（默认 30，可降至 20）
- 用 `NetworkTransform` 而非手动同步（内置插值和压缩）
- 避免在 RPC 里传大数组

### Q5：怎么退出联机回到单机？
**A：**
```csharp
if (NetworkManager.Singleton.IsHost || NetworkManager.Singleton.IsClient)
{
    NetworkManager.Singleton.Shutdown();
    SceneManager.LoadScene("MainMenu");
}
```

---

## 下一步学习路径

1. **官方示例项目**：在 Package Manager 安装 Netcode 时勾选「Import Samples」，有完整示例
2. **Mirror 备选方案**：更老牌、易上手，但 Netcode 是 Unity 官方未来方向
3. **联机大厅（Relay / Lobby）**：Netcode 配套的 `com.unity.services.relay` 让玩家无需知道 IP 即可联机
4. **专用服务器（DGS）**：商业项目推荐用 Unity Dedicated Server 打包 Linux 服务器
