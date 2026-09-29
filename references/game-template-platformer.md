# 2D 平台跳跃收集游戏（Platformer Collector）

> ⚠️ 完整游戏模板 — 用户描述"做个2D跳跃收集游戏"时，一次性输出本模板的全部内容。

## 游戏简介

一个经典的 2D 横版平台跳跃游戏：角色左右移动 + 跳跃，收集场景中的金币，躲避巡逻的敌人，到达终点门触发胜利。适合 Unity 新手在 30 分钟内完成。

**核心玩法：** A/D 移动 ←→ | 空格跳跃 | 收集金币加分 | 碰到敌人扣血 | 到达终点获胜

---

## 全部脚本（6 个文件）

### 脚本 1：`PlayerController2D.cs`

保存路径：`Assets/Scripts/Player/PlayerController2D.cs`

```csharp
using UnityEngine;

public class PlayerController2D : MonoBehaviour
{
    [Header("移动")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpForce = 10f;

    [Header("地面检测")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float checkRadius = 0.2f;
    [SerializeField] private LayerMask groundLayer;

    [Header("生命")]
    [SerializeField] private int maxHealth = 3;
    private int currentHealth;

    private Rigidbody2D rb;
    private bool isGrounded;
    private float moveInput;
    private bool facingRight = true;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            Debug.LogError("[PlayerController2D] 缺少 Rigidbody2D！", this);
            enabled = false;
            return;
        }
        currentHealth = maxHealth;
    }

    private void Update()
    {
        moveInput = Input.GetAxisRaw("Horizontal");

        if (moveInput > 0 && !facingRight) Flip();
        else if (moveInput < 0 && facingRight) Flip();

        if (Input.GetButtonDown("Jump") && isGrounded)
            rb.velocity = new Vector2(rb.velocity.x, jumpForce);
    }

    private void FixedUpdate()
    {
        isGrounded = Physics2D.OverlapCircle(groundCheck.position, checkRadius, groundLayer);
        rb.velocity = new Vector2(moveInput * moveSpeed, rb.velocity.y);
    }

    private void Flip()
    {
        facingRight = !facingRight;
        Vector3 scale = transform.localScale;
        scale.x *= -1;
        transform.localScale = scale;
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

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Enemy"))
            TakeDamage(1);
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(groundCheck.position, checkRadius);
        }
    }
}
```

---

### 脚本 2：`CameraFollow.cs`

保存路径：`Assets/Scripts/Camera/CameraFollow.cs`

```csharp
using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("跟随目标")]
    [SerializeField] private Transform target;

    [Header("平滑参数")]
    [SerializeField] private float smoothSpeed = 5f;

    [Header("偏移")]
    [SerializeField] private Vector3 offset = new Vector3(0, 1, -10);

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

### 脚本 3：`Coin.cs`

保存路径：`Assets/Scripts/Collectibles/Coin.cs`

```csharp
using UnityEngine;

public class Coin : MonoBehaviour
{
    [Header("分值")]
    [SerializeField] private int scoreValue = 10;

    [Header("旋转动画")]
    [SerializeField] private float rotateSpeed = 100f;

    [Header("浮动动画")]
    [SerializeField] private float floatAmplitude = 0.3f;
    [SerializeField] private float floatSpeed = 2f;

    private Vector3 startPos;

    private void Start()
    {
        startPos = transform.position;
    }

    private void Update()
    {
        transform.Rotate(0, rotateSpeed * Time.deltaTime, 0);
        transform.position = startPos + Vector3.up * Mathf.Sin(Time.time * floatSpeed) * floatAmplitude;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        GameManager.Instance?.AddScore(scoreValue);
        Destroy(gameObject);
    }
}
```

---

### 脚本 4：`EnemyPatrol.cs`

保存路径：`Assets/Scripts/Enemy/EnemyPatrol.cs`

```csharp
using UnityEngine;

public class EnemyPatrol : MonoBehaviour
{
    [Header("巡逻")]
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private Transform pointA;
    [SerializeField] private Transform pointB;

    [Header("伤害")]
    [SerializeField] private int damage = 1;

    private Transform currentTarget;
    private Rigidbody2D rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            Debug.LogError("[EnemyPatrol] 缺少 Rigidbody2D！", this);
            enabled = false;
            return;
        }
        currentTarget = pointB;
    }

    private void FixedUpdate()
    {
        if (pointA == null || pointB == null) return;

        Vector2 direction = (currentTarget.position - transform.position).normalized;
        rb.velocity = new Vector2(direction.x * moveSpeed, rb.velocity.y);

        if (Vector2.Distance(transform.position, currentTarget.position) < 0.3f)
            currentTarget = (currentTarget == pointA) ? pointB : pointA;

        Vector3 scale = transform.localScale;
        scale.x = (direction.x > 0) ? 1 : -1;
        transform.localScale = scale;
    }

    private void OnDrawGizmosSelected()
    {
        if (pointA == null || pointB == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawLine(pointA.position, pointB.position);
        Gizmos.DrawWireSphere(pointA.position, 0.3f);
        Gizmos.DrawWireSphere(pointB.position, 0.3f);
    }
}
```

---

### 脚本 5：`GameManager.cs`

保存路径：`Assets/Scripts/Managers/GameManager.cs`

```csharp
using UnityEngine;
using TMPro;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    [Header("UI 引用")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI winText;
    [SerializeField] private TextMeshProUGUI loseText;

    [Header("胜利分数")]
    [SerializeField] private int winScore = 50;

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
        UpdateScoreUI();
        if (winText != null) winText.gameObject.SetActive(false);
        if (loseText != null) loseText.gameObject.SetActive(false);
    }

    public void AddScore(int amount)
    {
        currentScore += amount;
        UpdateScoreUI();

        if (currentScore >= winScore)
        {
            if (winText != null) winText.gameObject.SetActive(true);
            Debug.Log("🎉 你赢了！");
        }
    }

    public void ShowLose()
    {
        if (loseText != null) loseText.gameObject.SetActive(true);
    }

    private void UpdateScoreUI()
    {
        if (scoreText != null)
            scoreText.text = $"分数: {currentScore} / {winScore}";
    }
}
```

---

### 脚本 6：`GoalTrigger.cs`

保存路径：`Assets/Scripts/Goal/GoalTrigger.cs`

```csharp
using UnityEngine;

public class GoalTrigger : MonoBehaviour
{
    [Header("目标分数")]
    [SerializeField] private int requiredScore = 50;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        Debug.Log("🎉 你到达了终点！");
        GameManager.Instance?.ShowLose(); // 此模板用分数判定胜利
    }
}
```

---

## 完整搭建清单（22 步）

> 每步末尾都有验证方法，确保你不会走偏。

### 阶段一：创建项目与场景（步骤 1-3）

**步骤 1：创建 Unity 项目**
1. 打开 Unity Hub → 点击「New Project」
2. 模板选择 **2D Core**，项目名称填写 `PlatformerCollector`
3. 点击「Create」，等待编辑器打开

**验证：** Unity 编辑器打开后，Hierarchy 中有一个 `Main Camera`，Project 面板有 `Assets` 和 `Scenes` 文件夹。

---

**步骤 2：保存场景**
1. 菜单栏 `File → Save As`
2. 保存到 `Assets/Scenes/`，命名为 `GameScene`

**验证：** Project 面板的 `Scenes` 文件夹中出现 `GameScene`。

---

**步骤 3：创建项目文件夹结构**
在 Project 面板的 `Assets` 下右键，依次创建以下文件夹：
```
Scripts/
  ├── Player/
  ├── Camera/
  ├── Collectibles/
  ├── Enemy/
  ├── Managers/
  └── Goal/
```

**验证：** `Assets` 下出现 Scripts 及其所有子文件夹。

---

### 阶段二：搭建地面和平台（步骤 4-5）

**步骤 4：创建地面**
1. Hierarchy 右键 → `2D Object → Sprites → Square`
2. 重命名为 `Ground`
3. Inspector 中 Transform 设置：`Position = (0, -4, 0)`，`Scale = (30, 1, 1)`
4. Add Component → `Box Collider 2D`
5. Inspector → Layer 下拉 → `Add Layer...` → User Layer 8 输入 `Ground` → 回到 Layer 下拉选 `Ground`

**验证：** Scene 视图中，一条长横线出现在画面下方。Ground 物体周围有绿色边框（碰撞体）。

---

**步骤 5：创建平台**
1. Hierarchy 右键 → `2D Object → Sprites → Square`
2. 重命名为 `Platform1`，设置 Position = `(3, -1, 0)`，Scale = `(5, 0.3, 1)`
3. Add Component → `Box Collider 2D`
4. Layer 设为 `Ground`
5. 复制一个：右键 Platform1 → `Duplicate` → 重命名 `Platform2`，拖到另一个位置

**验证：** Scene 中有两块悬浮平台，都有绿色碰撞边框。

---

### 阶段三：创建玩家（步骤 6-9）

**步骤 6：创建 Player 物体**
1. Hierarchy 右键 → `2D Object → Sprites → Square`
2. 重命名为 `Player`
3. Position 设为 `(-6, -2, 0)`（一开始站在地面上）

**验证：** Scene 视图中出现一个方块在左下角。

---

**步骤 7：添加物理和碰撞**
1. 选中 `Player` → Add Component → `Rigidbody 2D`
2. 设置 `Gravity Scale = 3`
3. 展开 `Constraints` → 勾选 `Freeze Rotation Z`
4. Add Component → `Box Collider 2D`
5. 设置 Tag：Tag 下拉 → `Add Tag...` → 输入 `Player` → 回到 Tag 下拉选 `Player`

**验证：** Inspector 中显示 Rigidbody 2D 和 Box Collider 2D。Tag 显示为 `Player`。

---

**步骤 8：创建 GroundCheck**
1. 在 Hierarchy 中右键 `Player` → `Create Empty`
2. 重命名为 `GroundCheck`
3. 在 Scene 视图中，拖到 Player 正下方（y 约 = -0.6）

**验证：** GroundCheck 是 Player 的子物体，在 Scene 中位于角色脚下。

---

**步骤 9：创建并挂载 PlayerController2D 脚本**
1. Project 面板 → 右键 `Assets/Scripts/Player/` → `Create → C# Script` → 命名 `PlayerController2D`
2. 双击脚本，用编辑器打开（如 VS Code）
3. 将上方「脚本 1」的完整代码粘贴进去，保存
4. 将 `PlayerController2D.cs` 从 Project 面板拖到 Hierarchy 中的 `Player` 上
5. Inspector 中，将 `GroundCheck` 子物体拖入 `Ground Check` 字段
6. `Ground Layer` 下拉选择 `Ground`
7. 测试：点击 Play ▶️，按 A/D 移动，空格跳跃

**验证：** 角色能左右移动和跳跃，Gizmos 模式下能看到黄色的圆形检测范围。

---

### 阶段四：设置相机（步骤 10）

**步骤 10：设置相机跟随**
1. Project 面板 → 右键 `Assets/Scripts/Camera/` → `Create → C# Script` → 命名 `CameraFollow`
2. 粘贴上方「脚本 2」，保存
3. 将脚本拖到 Hierarchy 中的 `Main Camera` 上
4. Inspector 中，将 `Player` 拖入 `Target` 字段
5. Offset 设为 `(0, 1, -10)`

**验证：** Play 模式下，相机跟随玩家移动。

---

### 阶段五：创建金币（步骤 11-13）

**步骤 11：创建金币素材**
1. Hierarchy 右键 → `2D Object → Sprites → Circle`
2. 重命名为 `Coin`
3. Transform：Scale = `(0.5, 0.5, 1)`
4. Sprite Renderer → Color 改为**黄色**（#FFD700）

**验证：** Scene 中出现一个金黄色小圆。

---

**步骤 12：添加金币脚本和碰撞**
1. 选中 `Coin` → Add Component → `Circle Collider 2D`
2. 勾选 `Is Trigger`（⚠️ 一定要勾！）
3. Project 面板 → 右键 `Assets/Scripts/Collectibles/` → `Create → C# Script` → 命名 `Coin`
4. 粘贴上方「脚本 3」，保存
5. 将 `Coin.cs` 拖到 `Coin` 物体上
6. 将 Coin 拖入 Project 面板的 `Assets/Prefabs/` 文件夹（没有就新建），变成蓝色预制体
7. 在场景中多放几个 Coin（Ctrl+D 复制，拖到不同位置）

**验证：** Play 模式下，金币旋转并上下浮动。角色碰到金币时，金币消失。

---

**步骤 13：设置金币 Tag**
1. Tag 下拉 → `Add Tag...` → 输入 `Coin` → 保存
2. 在 Project 面板双击 Coin 预制体，Tag 设为 `Coin`

**验证：** 所有场景中 Coin 的 Tag 都是 Coin。

---

### 阶段六：创建敌人（步骤 14-16）

**步骤 14：创建敌人物体**
1. Hierarchy 右键 → `2D Object → Sprites → Square`
2. 重命名为 `Enemy`
3. Position = `(0, -2, 0)`（放在地面上）
4. Sprite Renderer → Color 改为**红色**
5. Tag → `Add Tag...` → 输入 `Enemy` → Tag 选 `Enemy`

**验证：** Scene 中出现红色方块。

---

**步骤 15：添加敌人组件**
1. 选中 `Enemy` → Add Component → `Rigidbody 2D`
2. Gravity Scale = `3`，Constraints → 勾选 `Freeze Rotation Z`
3. Add Component → `Box Collider 2D`
4. Add Component → `Box Collider 2D`（再加一个，作为触发检测）→ 勾选 `Is Trigger`

**验证：** Inspector 中有 2 个 Box Collider 2D（一个实体、一个触发器）。

---

**步骤 16：创建巡逻点和脚本**
1. 在 Enemy 下创建两个子空对象：`PointA`（左侧）和 `PointB`（右侧）
   - Hierarchy 右键 Enemy → Create Empty → 命名 `PointA`
   - 拖到敌人左侧约 3 个单位处
   - 同样创建 `PointB`，拖到右侧
2. Project 面板 → 右键 `Assets/Scripts/Enemy/` → `Create → C# Script` → 命名 `EnemyPatrol`
3. 粘贴上方「脚本 4」，保存
4. 脚本拖到 `Enemy` 上
5. Inspector 中将 `PointA` 和 `PointB` 分别拖入对应字段
6. 创建预制体：将 Enemy 拖入 `Assets/Prefabs/`

**验证：** Play 模式下，敌人在 PointA 和 PointB 之间来回巡逻。

---

### 阶段七：添加 UI（步骤 17-18）

**步骤 17：创建 Canvas**
1. Hierarchy 右键 → `UI → Canvas`
2. Canvas → Inspector → `Canvas Scaler` → UI Scale Mode 选 `Scale With Screen Size`
3. 参考分辨率设为 `1920 x 1080`

**验证：** Hierarchy 中出现 Canvas 和 EventSystem。

---

**步骤 18：添加分数和提示文字**
1. Canvas 右键 → `UI → Text - TextMeshPro`
   - 首次使用会弹出 TMP Importer 窗口，点击「Import TMP Essentials」
   - 重命名为 `ScoreText`
   - Inspector 中设置：字体大小 36，颜色白色，锚点左上角（点击 Rect Transform 左上角的方块图标 → 按住 Alt + 点击左上角）
2. 同样创建两个 TextMeshPro：
   - `WinText`：文字"🎉 你赢了！"，字体大小 72，颜色绿色，居中，默认隐藏
   - `LoseText`：文字"💀 游戏结束"，字体大小 72，颜色红色，居中，默认隐藏

**验证：** Game 视图左上角显示空白分数区域。

---

### 阶段八：配置 GameManager（步骤 19-20）

**步骤 19：创建 GameManager**
1. Hierarchy 右键 → Create Empty → 命名为 `GameManager`
2. Project 面板 → 右键 `Assets/Scripts/Managers/` → `Create → C# Script` → 命名 `GameManager`
3. 粘贴上方「脚本 5」，保存
4. 拖到 `GameManager` 物体上
5. Inspector 中：
   - `Score Text` → 拖入 `ScoreText`
   - `Win Text` → 拖入 `WinText`
   - `Lose Text` → 拖入 `LoseText`
   - `Win Score` → 设为 `50`

**验证：** Play 后，分数显示为"分数: 0 / 50"。

---

**步骤 20：创建终点**
1. Hierarchy 右键 → `2D Object → Sprites → Square`
2. 重命名为 `Goal`
3. 放在画面最右侧，Scale = `(1, 3, 1)`
4. Sprite Renderer → Color 改为绿色
5. Add Component → `Box Collider 2D` → 勾选 `Is Trigger`
6. Tag → `Add Tag...` → 输入 `Goal` → Tag 选 `Goal`

**验证：** 场景右侧出现绿色方框。

---

### 阶段九：最终测试（步骤 21-22）

**步骤 21：检查所有 Inspector 引用**

逐个选中以下物体，确认引用不为 None：

| 物体 | 脚本 | 必填字段 |
|------|------|---------|
| Player | PlayerController2D | Ground Check, Ground Layer |
| Main Camera | CameraFollow | Target |
| GameManager | GameManager | Score Text, Win Text, Lose Text |
| Enemy | EnemyPatrol | Point A, Point B |

---

**步骤 22：完整运行测试**
1. 点击 Play ▶️
2. 按 A/D 移动 → 角色正常移动，相机跟随
3. 按空格 → 角色跳跃，落地后能再跳
4. 碰到金币 → 金币消失，分数增加
5. 碰到敌人 → 扣血
6. 分数达到 50 → 屏幕显示"你赢了！"

**验证：** 以上 6 项全部通过，游戏完整可玩！

---

## 常见问题

| 问题 | 原因 | 解决 |
|------|------|------|
| 角色穿过了地面 | Layer 没设对 | Ground 的 Layer 设为 Ground，Player 的 Ground Layer 字段选 Ground |
| 跳不了 | GroundCheck 位置不对 | GroundCheck 要刚好在角色脚下，进入碰撞体内部 |
| 碰金币没反应 | Is Trigger 没勾 | Coin 的 Circle Collider 2D → 勾选 Is Trigger |
| 敌人不巡逻 | PointA/PointB 没赋值 | Enemy Inspector 中拖入巡逻点 |
| 分数不更新 | GameManager 引用没设 | GameManager Inspector 中拖入 ScoreText |
| Canvas 文字不显示 | 没导入 TMP | 弹出窗口点 Import TMP Essentials |

---

## 扩展建议

- **添加音效**：给金币收集、跳跃、受伤加 AudioSource
- **增加关卡**：复制场景，修改平台布局和金币位置
- **Boss 战**：终点前放一个大敌人，血量更多
- **移动端适配**：加虚拟摇杆（参考 `common-features.md#mobile-input`）
- **粒子特效**：金币收集时播放粒子（参考 `common-features.md#particle-effects`）
