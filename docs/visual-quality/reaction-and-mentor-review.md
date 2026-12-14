# 反应表现与 AI 导师验收

## Windows 预览

新版可执行文件在 `Builds/ReactionFollowUpPreview/ChemVR.exe`，不会覆盖 `Builds/Windows` 或之前的预览包。主项目版本仍然保留为 `t17`；本机使用 `t18` 在独立副本完成运行验证和构建。

桌面文本问答仍走 Java `8080`。语音提问先转写，再将转写发到同一个问答入口；播报也经 Java 请求配置好的 Python 服务。若旧 Docker AI 占用 `8090`，停止已有的本地 Java 实例后，可使用 JDK 21 执行 `.\scripts\start-all.ps1 -BuildJava -PythonPort 18090`。该脚本不会更新 Docker 容器。`/api/v1/vr/system/status` 显示配置和可达性；只有实际问答的 `engine=llm` 才证明模型生成成功，`usedRetrieval=true` 表示模型请求包含本次检索资料。

供导师参考的虚拟反应资料位于 `deploy/mentor-knowledge`。不需要 Qdrant 即可检索本地文件。Docker 使用独立的导师观察集合，原知识库的数据不会自动合并进该集合。

## 复验

`ChemistryLab.EditorTools.ChemVRReactionReview.Run` 使用带图形设备的 Tuanjie 批处理运行，不能加 `-quit` 或 `-nographics`。测试在独立 Play Mode 场景里调用混合入口或器材的特效入口，对比同一画面开关效果时的像素差，并核对液量与粒子方向。`RunWithMentorPlayback` 还会调用 Java TTS，核对 Unity `AudioSource` 的播放位置是否持续前进。输出在 `outputs/reaction-review`。

已检查气泡、沉淀、指示剂显色、中和褪色、放热相关液面扰动、催化气泡、水槽气泡、局部气雾和焰色的近景渲染；八项安全门回归通过，包括与其他器材的危险确认隔离。用本机生成的普通话 WAV 验证了 Vosk 转写、带资料检索的大模型答疑、中文 SAPI 音频返回，并在 Unity 中验证音频解码和实际播放时钟。

`ChemistryLab.EditorTools.ChemVRAuthoredReactionReview.Run` 在主场景里核对八个工位引用，并通过“执行当前步”按钮验收沉淀、中和、产气和催化四个工位中的五种现象。检查实际使用的观察器皿、步骤推进和近景的像素差；产气要求从正面看见瓶内气泡。主场景近景输出在 `outputs/reaction-authored`，不替代手柄逐步操作。

测试也通过桌面问答按钮核对等待状态、真实模型回答、资料来源行、滚动正文和同次实验追问。客户端只记住同一学生、同一实验轮次的上一轮有效问答；换实验或重新开始不会沿用，切换前在途的答案不会盖到新实验。物理麦克风、耳机出声和头显双目仍未实测。
