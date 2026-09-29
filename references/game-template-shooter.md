# 2D 俯视角射击生存游戏（Top-Down Shooter Survival）

> ⚠️ 完整游戏模板 — 用户描述"做个2D打僵尸/射击游戏"时，一次性输出本模板的全部内容。

## 游戏简介

一个快节奏的 2D 俯视角射击生存游戏：WASD 移动、鼠标瞄准射击，消灭不断涌来的敌人，坚持越久分数越高。适合 Unity 新手在 30 分钟内完成。

**核心玩法：** WASD 移动 ↑↓←→ | 鼠标瞄准旋转 | 左键射击 | 击杀敌人得分 | 被敌人碰到扣血 | 活下来就是胜利

---

## 全部脚本（7 个文件）

### 脚本 1：`PlayerShooter.cs`

保存路径：`Assets/Scripts/Player/PlayerShooter.cs`

```csharp
using UnityEngine;

public class PlayerShooter : MonoBehaviour
{
    [Header("移动")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("射击")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private float fireRate = 0.2f;
    [SerializeField] private float bulletSpeed = 15f;

    [Header("生命")]
    [SerializeField] private int maxHealth = 5;

    private Rigidbody2D rb;
    private Vector2 moveInput;
    private Vector2 mousePos;
    private float nextFireTime;
    private int currentHealth;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            Debug.LogError("[PlayerShooter] 缺少 Rigidbody2D！", this);
            enabled = false;
            return;
        }
        currentHealth = maxHealth;
    }

    private void Update()
    {
        moveInput.x = Input.GetAxisRaw("Horizontal");
        moveInput.y = Input.GetAxisRaw("Vertical");
        moveInput = moveInput.normalized;

        mousePos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        Vector2 lookDir = mousePos - rb.position;
        float angle = Mathf.Atan2(lookDir.y, lookDir.x) * Mathf.Rad2Deg - 90f;
        transform.rotation = Quaternion.Euler(0, 0, angle);

        if (Input.GetMouseButton(0) && Time.time >= nextFireTime)
        {
            Shoot();
            nextFireTime = Time.time + fireRate;
        }
    }

    private void FixedUpdate()
    {
        rb.velocity = moveInput * moveSpeed;
    }

    private void Shoot()
    {
        if (bulletPrefab == null || firePoint == null) return;

        GameObject bullet = Instantiate(bulletPrefab, firePoint.position, firePoint.rotation);
        Rigidbody2D bulletRb = bullet.GetComponent<Rigidbody2D>();
        if (bulletRb != null)
            bulletRb.velocity = firePoint.up * bulletSpeed;
    }

    public void TakeDamage(int damage)
    {
        currentHealth -= damage;
        if (currentHealth <= 0)
        {
            Debug.Log("玩家死亡！");
            gameObject.SetActive(false);
        }
    }

    public int GetHealth() => currentHealth;
    public int GetMaxHealth() => maxHealth;

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Enemy"))
            TakeDamage(1);
    }
}
```

---

### 脚本 2：`Bullet.cs`

保存路径：`Assets/Scripts/Combat/Bullet.cs`

```csharp
using UnityEngine;

public class Bullet : MonoBehaviour
{
    [Header("属性")]
    [SerializeField] private int damage = 1;
    [SerializeField] private float lifetime = 3f;

    private void Start()
    {
        Destroy(gameObject, lifetime);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Enemy")) return;

        Destroy(gameObject);
    }
}
```

---

### 脚本 3：`EnemyChase.cs`

保存路径：`Assets/Scripts/Enemy/EnemyChase.cs`

```csharp
using UnityEngine;

public class EnemyChase : MonoBehaviour
{
    [Header("属性")]
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private int damage = 1;

    private Transform player;
    private Rigidbody2D rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            Debug.LogError("[EnemyChase] 缺少 Rigidbody2D！", this);
            enabled = false;
            return;
        }
    }

    private void Start()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
            player = playerObj.transform;
    }

    private void FixedUpdate()
    {
        if (player == null) return;

        Vector2 direction = ((Vector2)player.position - rb.position).normalized;
        rb.velocity = direction * moveSpeed;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        transform.rotation = Quaternion.Euler(0, 0, angle);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            PlayerShooter playerScript = collision.gameObject.GetComponent<PlayerShooter>();
            if (playerScript != null)
                playerScript.TakeDamage(damage);
        }

        if (collision.gameObject.CompareTag("Bullet"))
        {
            GameManager.Instance?.AddScore(10);
            Destroy(gameObject);
        }
    }
}
```

---

### 脚本 4：`EnemySpawner.cs`

保存路径：`Assets/Scripts/Enemy/EnemySpawner.cs`

```csharp
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [Header("敌人")]
    [SerializeField] private GameObject enemyPrefab;

    [Header("生成")]
    [SerializeField] private float spawnInterval = 2f;
    [SerializeField] private float spawnRadius = 8f;
    [SerializeField] private int maxEnemies = 20;

    [Header("难度递增")]
    [SerializeField] private float difficultyRampTime = 30f;
    [SerializeField] private float minInterval = 0.5f;

    private float nextSpawnTime;
    private float elapsedTime;

    private void Update()
    {
        elapsedTime += Time.deltaTime;

        if (Time.time < nextSpawnTime) return;

        int currentEnemyCount = GameObject.FindGameObjectsWithTag("Enemy").Length;
        if (currentEnemyCount >= maxEnemies) return;

        SpawnEnemy();

        float currentInterval = Mathf.Lerp(spawnInterval, minInterval, elapsedTime / difficultyRampTime);
        nextSpawnTime = Time.time + currentInterval;
    }

    private void SpawnEnemy()
    {
        Vector2 randomDir = Random.insideUnitCircle.normalized * spawnRadius;
        Vector2 spawnPos = (Vector2)transform.position + randomDir;

        Instantiate(enemyPrefab, spawnPos, Quaternion.identity);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1, 0, 0, 0.3f);
        Gizmos.DrawWireSphere(transform.position, spawnRadius);
    }
}
```

---

### 脚本 5：`GameManager.cs`

保存路径：`Assets/Scripts/Managers/GameManager.cs`

```csharp
using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    [Header("UI 引用")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private Slider healthSlider;
    [SerializeField] private TextMeshProUGUI gameOverText;

    [Header("玩家引用")]
    [SerializeField] private PlayerShooter player;

    private int currentScore = 0;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        UpdateUI();
        if (gameOverText != null) gameOverText.gameObject.SetActive(false);
    }

    private void Update()
    {
        UpdateUI();
        CheckGameOver();
    }

    public void AddScore(int amount)
    {
        currentScore += amount;
    }

    private void UpdateUI()
    {
        if (scoreText != null) scoreText.text = $"击杀: {currentScore}";
        if (healthSlider != null && player != null)
            healthSlider.value = (float)player.GetHealth() / player.GetMaxHealth();
    }

    private void CheckGameOver()
    {
        if (player == null || player.gameObject.activeSelf) return;
        if (gameOverText != null) gameOverText.gameObject.SetActive(true);
    }
}
```

---

### 脚本 6：`CameraFollowTopDown.cs`

保存路径：`Assets/Scripts/Camera/CameraFollowTopDown.cs`

```csharp
using UnityEngine;

public class CameraFollowTopDown : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float smoothSpeed = 5f;
    [SerializeField] private Vector3 offset = new Vector3(0, 0, -10);

    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 desiredPos = target.position + offset;
        Vector3 smoothedPos = Vector3.Lerp(transform.position, desiredPos, smoothSpeed * Time.deltaTime);
        transform.position = smoothedPos;
    }
}
```

---

### 脚本 7：`DestroyOnBoundary.cs`

保存路径：`Assets/Scripts/Utility/DestroyOnBoundary.cs`

```csharp
using UnityEngine;

public class DestroyOnBoundary : MonoBehaviour
{
    [SerializeField] private float boundary = 12f;

    private void Update()
    {
        if (Mathf.Abs(transform.position.x) > boundary ||
            Mathf.Abs(transform.position.y) > boundary)
        {
            Destroy(gameObject);
        }
    }
}
```

---

## 完整搭建清单（18 步）

> 每步末尾都有验证方法，确保你不会走偏。

### 阶段一：创建项目与场景（步骤 1-3）

**步骤 1：创建 Unity 项目**
1. 打开 Unity Hub → 点击「New Project」
2. 模板选择 **2D Core**，项目名称填写 `TopDownShooter`
3. 点击「Create」，等待编辑器打开

**验证：** Hierarchy 中有一个 `Main Camera`，Project 面板有默认文件夹。

---

**步骤 2：保存场景并创建文件夹**
1. `File → Save As`，保存到 `Assets/Scenes/` 命名为 `GameScene`
2. 在 `Assets` 下创建文件夹：
```
Scripts/
  ├── Player/
  ├── Combat/
  ├── Enemy/
  ├── Managers/
  ├── Camera/
  └── Utility/
Prefabs/
```

**验证：** 文件夹结构完整。

---

**步骤 3：设置相机**
1. 选中 `Main Camera`
2. Inspector 中：`Projection → Orthographic`，`Size → 7`
3. `Background` 颜色改为深色（如 #1a1a2e）

**验证：** Game 视图显示为深色背景，视野范围合适。

---

### 阶段二：创建玩家（步骤 4-7）

**步骤 4：创建 Player 物体**
1. Hierarchy 右键 → `2D Object → Sprites → Square`
2. 重命名为 `Player`
3. Position = `(0, 0, 0)`
4. Sprite Renderer → Color 改为**青色**（#00FFFF）
5. Scale = `(0.8, 0.8, 1)`

**验证：** Scene 中央出现青色方块。

---

**步骤 5：添加玩家组件**
1. 选中 `Player` → Add Component → `Rigidbody 2D`
2. Gravity Scale = `0`（⚠️ 俯视角不需要重力！）
3. Constraints → 勾选 `Freeze Rotation Z`
4. Add Component → `Box Collider 2D`
5. Tag → `Add Tag...` → 输入 `Player` → Tag 选 `Player`

**验证：** Inspector 中显示 Rigidbody 2D（Gravity Scale=0）和 Box Collider 2D。

---

**步骤 6：创建 FirePoint**
1. 在 Hierarchy 中右键 `Player` → `Create Empty`
2. 重命名为 `FirePoint`
3. 拖到 Player 的上方（Position 的 y ≈ 0.6）

**验证：** FirePoint 是 Player 的子物体，在 Scene 中位于角色上方。

---

**步骤 7：创建并挂载 PlayerShooter 脚本**
1. Project 面板 → 右键 `Assets/Scripts/Player/` → `Create → C# Script` → 命名 `PlayerShooter`
2. 粘贴上方「脚本 1」的完整代码，保存
3. 脚本拖到 `Player` 上
4. ⚠️ 先跳过 bulletPrefab 和 firePoint 引用（后面步骤补上）

**验证：** Play 后，WASD 移动角色，鼠标移动时角色面朝鼠标方向（显示效果随 sprite 而定，方块的旋转角度会变）。

---

### 阶段三：创建子弹（步骤 8-9）

**步骤 8：创建子弹**
1. Hierarchy 右键 → `2D Object → Sprites → Square`
2. 重命名为 `Bullet`
3. Scale = `(0.2, 0.5, 1)`（细长条）
4. Sprite Renderer → Color 改为**黄色**（#FFFF00）
5. Add Component → `Rigidbody 2D` → Gravity Scale = `0`
6. Add Component → `Box Collider 2D` → 勾选 `Is Trigger`
7. Tag → `Add Tag...` → 输入 `Bullet` → Tag 选 `Bullet`

**验证：** Scene 中出现黄色细长条。

---

**步骤 9：挂载子弹脚本**
1. Project 面板 → 右键 `Assets/Scripts/Combat/` → `Create → C# Script` → 命名 `Bullet`
2. 粘贴上方「脚本 2」，保存
3. 脚本拖到 `Bullet` 上
4. 将 Bullet 拖入 `Assets/Prefabs/`，变成蓝色预制体
5. ⚠️ 创建预制体后，从 Hierarchy 中删除场景里的 Bullet
6. 回到 Player → Inspector → 将 Bullet 预制体拖入 `Bullet Prefab` 字段
7. 将 Player 下的 FirePoint 拖入 `Fire Point` 字段

**验证：** Play 后，鼠标左键射击——黄色子弹从角色上方飞出！子弹 3 秒后自动销毁。

---

### 阶段四：创建敌人（步骤 10-12）

**步骤 10：创建敌人物体**
1. Hierarchy 右键 → `2D Object → Sprites → Square`
2. 重命名为 `Enemy`
3. Scale = `(0.6, 0.6, 1)`
4. Sprite Renderer → Color 改为**红色**（#FF0000）
5. Add Component → `Rigidbody 2D` → Gravity Scale = `0`，Constraints → 勾选 `Freeze Rotation Z`
6. Add Component → `Box Collider 2D`
7. Tag → `Add Tag...` → 输入 `Enemy` → Tag 选 `Enemy`

**验证：** Scene 中出现红色方块。

---

**步骤 11：挂载敌人脚本**
1. Project 面板 → 右键 `Assets/Scripts/Enemy/` → `Create → C# Script` → 命名 `EnemyChase`
2. 粘贴上方「脚本 3」，保存
3. 脚本拖到 `Enemy` 上
4. 将 Enemy 拖入 `Assets/Prefabs/`，变成蓝色预制体
5. 删除 Hierarchy 中的 Enemy

**验证：** （暂不测试，等 EnemySpawner 配置好再一起测。）

---

**步骤 12：创建边界脚本（防止子弹飞出太远）**
1. Project 面板 → 右键 `Assets/Scripts/Utility/` → `Create → C# Script` → 命名 `DestroyOnBoundary`
2. 粘贴上方「脚本 7」，保存
3. 双击 `Bullet` 预制体 → 将 `DestroyOnBoundary` 脚本拖上 → Boundary = `12`
4. 同样拖到 `Enemy` 预制体上

**验证：** 子弹飞出屏幕外约 12 单位后自动销毁。

---

### 阶段五：创建 UI（步骤 13-14）

**步骤 13：创建 Canvas 和 UI**
1. Hierarchy 右键 → `UI → Canvas`
2. Canvas → Canvas Scaler → UI Scale Mode = `Scale With Screen Size`，参考分辨率 `1920 × 1080`
3. Canvas 右键 → `UI → Text - TextMeshPro`
   - 弹出 TMP Importer → 点「Import TMP Essentials」
   - 重命名为 `ScoreText`，字体大小 36，颜色白色
   - Rect Transform 锚点设为左上角（点击左上角方块图标 → Alt + 点击左上）
4. Canvas 右键 → `UI → Slider`
   - 重命名为 `HealthSlider`
   - 锚点设为右上角（同上操作，Alt + 点击右上角）
   - 宽度设为 200
   - Slider 组件的 Max Value = 1，Value = 1
   - Fill Area → Fill → Image → Color 改为绿色

**验证：** 左上角显示分数，右上角显示绿色血条。

---

**步骤 14：添加 GameOver 文字**
1. Canvas 右键 → `UI → Text - TextMeshPro`
2. 重命名为 `GameOverText`，文字"💀 GAME OVER"，字体大小 72，颜色红色
3. 锚点居中（Alt + 点击中心方块）
4. 默认不勾选启用（或 Inspector 右上角取消勾选）

**验证：** Game 视图中央有隐藏的红色 Game Over 文字。

---

### 阶段六：配置系统（步骤 15-16）

**步骤 15：创建 GameManager**
1. Hierarchy 右键 → `Create Empty` → 重命名为 `GameManager`
2. Project 面板 → 右键 `Assets/Scripts/Managers/` → `Create → C# Script` → 命名 `GameManager`
3. 粘贴上方「脚本 5」，保存
4. 脚本拖到 `GameManager` 上
5. Inspector 中：
   - `Score Text` → 拖入 `ScoreText`
   - `Health Slider` → 拖入 `HealthSlider`
   - `Game Over Text` → 拖入 `GameOverText`
   - `Player` → 拖入 Hierarchy 中的 `Player`

**验证：** HealthSlider 的 Max Value 手动设为 1。

---

**步骤 16：创建 EnemySpawner**
1. Hierarchy 右键 → `Create Empty` → 重命名为 `EnemySpawner`
2. Position = `(0, 0, 0)`
3. Project 面板 → 右键 `Assets/Scripts/Enemy/` → `Create → C# Script` → 命名 `EnemySpawner`
4. 粘贴上方「脚本 4」，保存
5. 脚本拖到 `EnemySpawner` 上
6. `Enemy Prefab` → 拖入 `Enemy` 预制体
7. 参数设置：`Spawn Interval = 2`，`Spawn Radius = 8`，`Max Enemies = 15`

**验证：** Scene 视图中出现红色虚线圆圈（生成范围）。

---

### 阶段七：最终配置与测试（步骤 17-18）

**步骤 17：补全 Player 引用**
1. 选中 `Player`
2. PlayerShooter 组件中：`Bullet Prefab` → 拖入 Bullet 预制体；`Fire Point` → 拖入 FirePoint 子物体
3. 设置 `Camera` 脚本：
   - Project 面板 → 右键 `Assets/Scripts/Camera/` → `Create → C# Script` → 命名 `CameraFollowTopDown`
   - 粘贴上方「脚本 6」，保存
   - 拖到 `Main Camera` 上
   - `Target` → 拖入 `Player`

**验证：** Inspector 中所有引用不为 None。

---

**步骤 18：完整运行测试**
1. 点击 Play ▶️
2. WASD 移动 → 角色在场景中移动，相机跟随
3. 鼠标移动 → 角色面朝鼠标方向
4. 左键按住 → 连续射击，子弹飞出
5. 子弹碰到敌人 → 敌人消失，分数增加
6. 敌人碰到玩家 → 血条减少
7. 敌人持续生成 → 数量不会超过 15 个
8. 血量归零 → 显示 Game Over

**验证：** 以上 8 项全部通过，游戏完整可玩！

---

## 常见问题

| 问题 | 原因 | 解决 |
|------|------|------|
| 角色飘走了 | Gravity Scale 没设为 0 | Rigidbody2D → Gravity Scale = 0 |
| 枪口方向不对 | FirePoint 位置偏了 | 把 FirePoint 拖到角色上方（y≈0.6） |
| 子弹不飞 | bulletPrefab 没赋值 | Player Inspector 中拖入 Bullet 预制体 |
| 子弹不动 | bullet 的 Gravity Scale 没设 0 | Bullet 预制体 → Rigidbody2D → Gravity Scale = 0 |
| 敌人不追玩家 | Player Tag 没设 | 选中 Player → Tag 设为 Player |
| 敌人不受伤 | Enemy Tag 没设 / Bullet Tag 没设 | 两个都设为对应 Tag |
| 敌人生成位置不对 | Spawner 参数不对 | Spawn Radius 调大一点 |
| Canvas 文字不显示 | 没导入 TMP | 弹出窗口点 Import TMP Essentials |

---

## 扩展建议

- **武器升级**：不同 bulletPrefab（散弹、激光），用 ScriptableObject 配置武器属性
- **道具掉落**：击杀敌人概率掉落回血包 / 加速道具
- **波次系统**：每 10 个击杀触发一波，敌人速度加快
- **粒子特效**：击杀敌人时播放爆炸粒子（参考 `common-features.md#particle-effects`）
- **音效**：射击音、爆炸音、受伤音
- **排行榜**：PlayerPrefs 保存最高分
