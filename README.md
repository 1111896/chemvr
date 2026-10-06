# ChemVR — AI+VR 高危化学实验虚拟仿真平台

> 基于团结引擎（Unity）VR 虚拟现实 + Java Spring Boot 后端 + Python FastAPI AI 服务的高危化学实验虚拟仿真教学平台。通过 VR 沉浸式操作、AI 实时危险识别与智能答疑，让学生在零安全风险环境下掌握浓硫酸、氢气爆炸等高危实验操作。

## 项目架构

```
┌─────────────────────────────────────────────────────────────┐
│                        VR 客户端 (团结引擎)                    │
│  3实验站分桌布局 · 动漫女导师交互引导 · 女声TTS · 固定机位演示  │
└──────────────┬──────────────────────────┬───────────────────┘
               │ HTTP /api/v1/vr          │ WebSocket (实时事件)
               ▼                          ▼
┌─────────────────────────────────────────────────────────────┐
│              Java Spring Boot 后端 (端口 8080)               │
│  JWT鉴权 · BCrypt · RefreshToken · 统一响应体 · API版本化     │
│  Resilience4j熔断限流 · Redis缓存 · WebSocket实时推送         │
│  PostgreSQL+Flyway · Actuator · Prometheus · Swagger         │
│  操作审计 · CSV导出 · 安全响应头 · 请求耗时日志 · 定时清理      │
└──────────────┬──────────────────────────┬───────────────────┘
               │ HTTP (AI识别/问答/TTS)    │ 静态页面
               ▼                          ▼
┌──────────────────────────┐   ┌──────────────────────────┐
│  Python FastAPI (8090)   │   │  教师端 Web (HTML/JS)     │
│  Vosk语音识别 · 视觉识别  │   │  数据总览 · 实验管理       │
│  LLM智能答疑 · Edge-TTS   │   │  成绩查询 · 危险监控       │
│  Prometheus metrics       │   │  审计日志 · 数字大屏       │
└──────────────────────────┘   │  系统监控 · 修改密码        │
                                └──────────────────────────┘
```

## 技术栈

| 层级 | 技术 |
|------|------|
| VR 客户端 | 团结引擎（Unity 兼容）、C#、XR Interaction Toolkit、OpenXR |
| 后端框架 | Spring Boot 3.2、Java 17、Maven |
| 数据库 | H2（dev）/ PostgreSQL 16 + Flyway（prod） |
| 缓存 | Redis 7（prod）/ Caffeine（dev 本地降级） |
| 安全 | JWT (HS256) + Refresh Token、BCrypt、TeacherAuthFilter、安全响应头、CORS 白名单 |
| 弹性 | Resilience4j（熔断/限流/重试） |
| 实时 | WebSocket + 25s 心跳、SSE 降级、事件总线 |
| AI 服务 | Python FastAPI、Vosk 语音识别、OpenCV 视觉、LLM 智能答疑、Edge-TTS 女声合成 |
| 可观测 | Spring Boot Actuator、Prometheus、Grafana（12 面板）、SkyWalking 链路追踪、结构化日志（JSON+文件滚动）、请求耗时日志 |
| API 文档 | Swagger/OpenAPI 3（springdoc） |
| 容器化 | Docker 多阶段构建（alpine）、docker-compose 全栈编排 |
| CI/CD | GitHub Actions（Java 测试 + Python 测试 + Docker 构建） |
| 前端 | 原生 HTML/CSS/JS、Tailwind CSS、Lucide 图标、ECharts |

## 快速启动

### 开发模式（H2 + 本地缓存）

```bash
# 1. 启动 Java 后端
cd chemvr-springboot
mvn spring-boot:run
# 后端运行在 http://localhost:8080

# 2. 启动 Python AI 服务
cd backend
.venv\Scripts\activate
uvicorn main:app --host 0.0.0.0 --port 8090
# AI 服务运行在 http://localhost:8090
```

### 生产模式（Docker Compose 全栈）

```bash
# 安装 Docker Desktop 后执行
docker compose up -d
# 服务列表：
#   Java 后端:      http://localhost:8080
#   Python AI:      http://localhost:8090
#   PostgreSQL:     localhost:5432
#   Redis:          localhost:6379
#   Prometheus:     http://localhost:9090
#   Grafana:        http://localhost:3000 (admin/chemvr@2026)
#   SkyWalking UI:  http://localhost:8081 (--profile observability)
```

## 访问入口

| 入口 | URL | 说明 |
|------|-----|------|
| 教师端登录 | http://localhost:8080/login.html | 默认账号 admin / chemvr@2026 |
| 教师端管理 | http://localhost:8080/index.html | 数据总览/实验/学生/成绩/日志/审计 |
| 数字大屏 | http://localhost:8080/bigscreen.html | 实时监控大屏（WebSocket） |
| 系统监控 | http://localhost:8080/monitor.html | Actuator 指标可视化面板 |
| API 文档 | http://localhost:8080/swagger-ui.html | Swagger/OpenAPI 3 接口文档 |
| 健康检查 | http://localhost:8080/actuator/health | 含 pythonAi 自定义健康指标 |
| Prometheus | http://localhost:8080/actuator/prometheus | Prometheus 指标端点 |

## API 概览

所有接口统一前缀 `/api/v1`，统一响应体 `{code, message, data}`。

### VR 端接口（/api/v1/vr）
- `GET /experiments/list` — 获取实验列表
- `POST /experiments/{id}/start` — 开始实验
- `POST /operations/log` — 上报操作日志
- `POST /danger/report` — 上报危险操作
- `POST /scores/submit` — 提交成绩
- `POST /qa/ask` — AI 智能答疑
- `POST /voice/recognize` — 语音识别（音频上传）
- `POST /vision/recognize` — 图像识别（图片上传）

### 教师端鉴权（/api/v1/teacher）
- `POST /login` — 登录（返回 accessToken + refreshToken）
- `POST /auth/refresh` — Refresh Token 续期
- `POST /auth/change-password` — 修改密码
- `GET /auth/status` — 鉴权状态探测

### 教师端管理（/api/v1/teacher）
- `GET /experiments` / `POST /experiments` — 实验 CRUD
- `GET /students` / `POST /students` — 学生 CRUD
- `GET /scores` — 成绩查询
- `GET /logs` — 操作日志
- `GET /dangerStats` — 危险操作统计
- `GET /qa/logs` — 问答日志
- `GET /audit/logs` — 审计日志（分页）
- `GET /export/{type}` — CSV 导出（scores/logs/qa）
- `GET /statistics/*` — 统计分析
- `GET /stream` — SSE 实时推送

## 项目结构

```
.
├── Assets/                          # 团结引擎 VR 项目
│   ├── Scripts/
│   │   ├── Core/                   # 核心配置（AppConfig、ChemVRApi 解包）
│   │   ├── AI/                     # AI 交互（语音/视觉/答疑/监控）
│   │   └── ...
│   └── Scenes/                     # VR 场景
├── chemvr-springboot/              # Java 后端
│   ├── src/main/java/com/example/chemvr/
│   │   ├── controller/             # 控制器（VR端/教师端鉴权/教师端管理）
│   │   ├── service/                # 业务服务
│   │   ├── repository/             # 数据访问
│   │   ├── model/                  # 实体模型
│   │   ├── security/               # 安全（JWT/BCrypt/Filter/安全头/访问日志）
│   │   ├── common/                 # 通用（统一响应体/API版本化/审计注解）
│   │   ├── aspect/                 # AOP 切面（审计日志）
│   │   ├── config/                 # 配置（WebSocket/健康指标）
│   │   ├── websocket/              # WebSocket
│   │   └── exception/              # 全局异常处理
│   ├── src/main/resources/
│   │   ├── static/                 # 前端静态页面
│   │   ├── db/migration/           # Flyway 迁移脚本
│   │   └── application.properties  # 主配置
│   ├── Dockerfile                  # Java Docker 多阶段构建
│   └── pom.xml
├── backend/                         # Python AI 服务
│   ├── main.py                      # FastAPI 入口
│   ├── services/                    # AI 服务（语音/视觉/答疑/TTS）
│   ├── tests/                       # pytest 测试
│   ├── Dockerfile                   # Python Docker 多阶段构建
│   └── requirements.txt
├── deploy/
│   └── grafana/dashboards/         # Grafana 看板 JSON
├── .github/workflows/ci.yml        # GitHub Actions CI/CD
├── docker-compose.yml               # 全栈编排
└── README.md
```

## 安全特性

- **JWT 双 Token**：accessToken（12h）+ refreshToken（7d），前端自动续期
- **BCrypt 密码加密**：配置支持明文自动哈希或 `$2a$` 直接使用
- **教师端鉴权 Filter**：所有 `/teacher/*` 接口需 Bearer Token（登录/refresh 除外）
- **WebSocket 握手鉴权**：连接建立时校验 Token
- **接口限流**：VR 端 20次/秒、教师端 10次/秒（Resilience4j）
- **熔断降级**：AI 问答服务失败率 50% 触发熔断，10s 后半开，2 次重试
- **操作审计**：AOP 自动记录操作人/动作/详情/IP/时间，支持分页查询
- **安全响应头**：X-Frame-Options、CSP、X-Content-Type-Options、Referrer-Policy、Permissions-Policy
- **文件上传白名单**：音频/图片 MIME 类型白名单 + 20MB 大小限制
- **CORS 白名单**：可配置允许的源，不再全开
- **异常脱敏**：生产环境异常信息不暴露堆栈

## 可观测性

- **Actuator**：健康检查（含 pythonAi 自定义指标）、指标、liveness/readiness 探针
- **Prometheus**：Java + Python 双端点指标采集
- **Grafana**：12 面板预配置看板（请求量/延迟/错误率/JVM/GC/连接池等）
- **SkyWalking**：分布式链路追踪（可选，`--profile observability`）
- **结构化日志**：prod JSON 格式 + 文件滚动（按天/100MB/保留30天/总上限3GB）
- **请求耗时日志**：每个 API 请求记录方法/路径/状态码/耗时/IP，慢请求 WARN
- **定时清理**：每天 3 点自动清理过期 progress（>24h）和旧审计日志（>30天）

## 国赛答辩亮点

1. **AI+VR 融合**：VR 沉浸式操作 + AI 实时危险识别 + 智能答疑 + 女声引导
2. **零安全风险**：高危实验（浓硫酸、氢气爆炸）在虚拟环境中安全操作
3. **生产级后端**：JWT 鉴权、PostgreSQL、Redis、Docker、CI/CD、可观测性全栈
4. **实时监控**：WebSocket 实时事件推送 + 数字大屏 + Grafana 监控
5. **教学闭环**：实验操作 → 危险识别 → 成绩评估 → 数据分析 → 自主学习
6. **弹性架构**：熔断/限流/重试/缓存，AI 服务故障不影响核心实验功能
7. **安全合规**：BCrypt、审计日志、安全响应头、文件上传白名单

## 默认凭据

| 服务 | 账号 | 密码 |
|------|------|------|
| 教师端 | admin | chemvr@2026 |
| PostgreSQL | chemvr | chemvr123 |
| Grafana | admin | chemvr@2026 |

> 生产环境请通过环境变量覆盖所有默认密码和 JWT secret。

## 许可证

本项目仅供学习和教学使用。
