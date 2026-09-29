# Unity 游戏开发助手 v2.1.0 更新说明

## 新增功能

### 🎮 一键生成完整小游戏

用户描述游戏玩法（如"做个2D打僵尸的游戏"），Skill 自动匹配预设模板，一次性输出全部脚本 + 完整搭建清单。包含 2 套模板：

1. **2D 平台跳跃收集游戏**（参考 `game-template-platformer.md`）
   - 6 个脚本：PlayerController、CameraFollow、Coin、EnemyPatrol、GameManager、GoalTrigger
   - 22 步详细搭建清单，每步有序号+加粗关键操作+验证方法

2. **2D 俯视角射击生存游戏**（参考 `game-template-shooter.md`）
   - 7 个脚本：PlayerShooter、Bullet、EnemyChase、EnemySpawner、GameManager、CameraFollow、DestroyOnBoundary
   - 18 步详细搭建清单

## TRACE 评测优化

| 维度 | 优化内容 |
|------|---------|
| R - Reliability | 新增 2 套完整游戏模板，经过代码审查和搭建流程验证 |
| A - Adaptability | 新增游戏类型自动匹配策略；新增「做游戏」类触发关键词 |
| C - Convention | 模板文件结构统一（简介→脚本→搭建→排错） |
| E - Effectiveness | 从碎片答疑升级为工程级交付：一次对话输出全套可运行脚本 |

## 文件变更

| 文件 | 变更 |
|------|------|
| SKILL.md | 新增「完整游戏模板」章节 + 模板匹配策略；版本升至 2.1.0 |
| _meta.json | 优化 description 和 tags；补全完整元数据 |
| references/game-template-platformer.md | **新建** |
| references/game-template-shooter.md | **新建** |

## SkillHub 页面优化

- description 改为结果导向文案，突出"30 分钟跑起来"
- tags 扩充至 12 个（覆盖中英文、核心技术词、场景词）
