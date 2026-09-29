# ChemVR 化学虚拟实验室・后端服务

为 Unity VR 客户端提供：**离线中文语音识别（ASR）、AI 问答、危险操作 AI 提醒、**

**数据落库、教师 Web 看板**。



***

## 一、整体架构（VR / Web / 数据库怎么连）



```mermaid
flowchart LR
    subgraph 客户端
        VR["Quest VR 头显<br/>(Unity: 麦克风/手柄操作)"]
        PC["PC / 桌面演示"]
        BR["浏览器<br/>(教师看板)"]
    end
    subgraph 后端 FastAPI :8080
        R["REST 路由 /api/vr/*"]
        ASR["Vosk 离线中文 ASR"]
        LLM["大模型客户端<br/>(DeepSeek/通义/智谱/Ollama)"]
        RULE["本地安全规则引擎"]
    end
    DB[("SQLite<br/>data/chemvr.db")]

    VR -->|HTTP 局域网| R
    PC -->|HTTP| R
    BR -->|HTTP| R
    R --> ASR
    R --> LLM
    R --> RULE
    R --> DB
```



* **VR / PC** 不直接连数据库，全部通过 HTTP 调后端 `/api/vr/*`（你 Unity 里已写好）。

* **后端**是唯一连接数据库的地方，同时承载语音识别、大模型、安全规则。

* **教师看板**就是后端自带的网页，浏览器访问即可，无需另起前端工程。

> 设计上让后端成为 “唯一中枢”：VR 端只管采集和呈现，业务 / AI / 数据全在后端，
> 这样换头显、加 Web 端都不影响数据一致性。



***

## 二、如何启动（最简单）



1. 双击 `start.bat`（首次会自动建虚拟环境、装依赖，约 1–2 分钟）。

2. 看到 `Uvicorn running on http://0.0.0.0:8080` 即成功。

3. 浏览器打开：

* 教师看板：[http://localhost:8080/](http://localhost:8080/)

* 接口文档：[http://localhost:8080/docs](http://localhost:8080/docs)

* 健康检查：[http://localhost:8080/health](http://localhost:8080/health)

命令行手动启动：



```
.venv\Scripts\python.exe -m uvicorn app.main:app --host 0.0.0.0 --port 8080
```



***

## 三、Unity 端怎么配地址（重要）

配置文件：Unity 工程 `Assets/Resources/AppConfig.asset` 的 **Server URL**。



| 运行方式                       | Server URL 填什么                                          |
| -------------------------- | ------------------------------------------------------- |
| Unity 编辑器 / PC 版（服务在同一台电脑） | `http://localhost:8080`                                 |
| **Quest 真机**               | `http://<电脑局域网IP>:8080`，当前为 `http://172.24.72.226:8080` |

真机注意事项：



1. Quest 和电脑必须连**同一个 WiFi / 局域网**。

2. Quest 无法访问电脑的 `localhost`，必须用电脑局域网 IP。

3. 电脑 IP 可能随网络变化，用 PowerShell 执行 `Get-NetIPAddress -AddressFamily IPv4`

   查看 WLAN 的 IPv4（形如 172.x/ 192.168.x/ 10.x）。

4. 若真机连不上，基本是**Windows 防火墙**拦了 8080。以管理员身份运行 PowerShell：



```
New-NetFirewallRule -DisplayName "ChemVR 8080" -Direction Inbound \`

&#x20; -Protocol TCP -LocalPort 8080 -Action Allow
```



***

## 四、语音模型怎么弄



* **语音识别 ASR（说话 → 文字）**：后端用 **Vosk 中文小模型，完全离线、免费**。


  * 模型位置：`C:\voskmodels\vosk-model-small-cn-0.22`（已自动下载，约 42MB）。

  * 为什么不放工程目录：Vosk 原生库在 Windows 打不开含**中文 / 空格 / 括号**的路径

    （你的工程在 `C:\Users\臣臣\Desktop\My project (1)`），故自动改用纯英文目录。

  * 想识别更准：可换大模型 `vosk-model-cn-0.22`（约 1.3GB），解压到 `C:\voskmodels` 即可。

  * 想效果最好：可改用云端 ASR（讯飞 / 阿里 / 百度 / OpenAI Whisper），需联网和 API Key。

* **语音播报 TTS（文字 → 说话）**：**不需要后端**，Unity 端已全本地实现 ——

  Windows 用 System.Speech、Quest 用 Android 系统 TTS，离线可用。

已实测：合成语音 “浓硫酸怎么稀释” → 后端准确识别，置信度 0.9。



***

## 五、AI 怎么接入（问答 + 危险判定）



1. 复制 `.env.example` 为 `.env`。

2. 填入大模型三行配置（OpenAI 兼容接口，任选一家）：



| 厂商           | LLM\_BASE\_URL                                      | LLM\_MODEL      | 备注                  |
| ------------ | --------------------------------------------------- | --------------- | ------------------- |
| DeepSeek（推荐） | `https://api.deepseek.com`                          | `deepseek-chat` | 便宜、中文好              |
| 阿里通义千问       | `https://dashscope.aliyuncs.com/compatible-mode/v1` | `qwen-plus`     | 有免费额度               |
| 智谱 GLM       | `https://open.bigmodel.cn/api/paas/v4`              | `glm-4-flash`   | 有免费额度               |
| 本地 Ollama    | `http://localhost:11434/v1`                         | `qwen2.5:7b`    | 完全离线，Key 填 `ollama` |



1. 重启 `start.bat` 生效。

* **不配置也能用**：问答走内置本地知识库；危险判定走本地规则引擎。

* AI 提醒是**双保险**：① 本地规则引擎（离线即时）；② 大模型判断（配 Key 后启用）。



***

## 六、数据库说明



* 默认 **SQLite**，文件 `data/chemvr.db`，免安装、便于结题演示和拷贝。

* 表：`students`、`experiments`、`experiment_runs`、`operation_logs`、

  `danger_events`、`qa_records`、`scores`、`progress_records`、`vision_frames`。

* 想用 **MySQL**：把 `app/database.py` 的连接串换成 MySQL（需 `pip install pymysql`），

  表结构 SQL 可直接平移。



***

## 七、接口一览（与 Unity 端对应）



| 方法   | 路径                                            | 作用                           |
| ---- | --------------------------------------------- | ---------------------------- |
| POST | `/api/vr/speech/recognize`                    | 整句语音识别                       |
| POST | `/api/vr/speech/stream/start` `/chunk` `/end` | 流式语音识别                       |
| POST | `/api/vr/qa`                                  | AI 问答                        |
| POST | `/api/vr/uploadOperation`                     | 上报操作 + 危险判定（返回 DANGER 即触发提醒） |
| POST | `/api/vr/danger/intercept` `/report`          | 危险拦截 / 学生选择上报                |
| POST | `/api/vr/submitScore` `/progress`             | 成绩 / 进度上报                    |
| POST | `/api/vr/vision/frame` `/analyze` `/upload`   | 计算机视觉（占位，可接 YOLO/OpenCV）     |
| GET  | 上述资源同名路径                                      | 看板查询                         |

已内置安全规则：水入浓硫酸（极度危险 L4）、氯气无通风橱（L3）、钠块过大、

加热密闭容器、易燃物高温、直接闻气体、酒精灯错误操作等。



***

## 八、自测

服务启动后执行：



```
.venv\Scripts\python.exe tests\smoke\_test.py
```

当前结果：**18 项全部通过**。