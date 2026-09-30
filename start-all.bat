@echo off
chcp 65001 >nul
title ChemVR 一键启动（Java 8080 + Python 8090）
cd /d %~dp0

echo ============================================
echo   ChemVR 三线相连 - 一键启动
echo   Java 业务服务 :8080 （教师看板/成绩/日志）
echo   Python AI 服务 :8090 （语音/视觉/TTS/AI）
echo   exe/APK 连本机两个服务 + SQLite 数据库
echo ============================================
echo.

REM ---------- 1. Python AI 服务 (8090) ----------
echo [1/3] 启动 Python AI 服务 (8090)...
start "ChemVR-AI-Python-8090" /min cmd /c "cd /d %~dp0backend && start.bat"

REM ---------- 2. Java 业务服务 (8080) ----------
echo [2/3] 启动 Java 业务服务 (8080)...
set JAR=%~dp0chemvr-springboot\target\chemvr-springboot-1.0.0.jar
if not exist "%JAR%" (
  echo     未找到 jar，先构建（mvn package -DskipTests）...
  pushd %~dp0chemvr-springboot
  call mvnw.cmd -q package -DskipTests
  popd
)
if exist "%JAR%" (
  start "ChemVR-Java-8080" /min cmd /c "cd /d %~dp0chemvr-springboot && java -jar target\chemvr-springboot-1.0.0.jar"
) else (
  echo     [警告] jar 构建失败，请手动检查 Maven。
)

echo.
echo [3/3] 等待服务就绪...
timeout /t 12 /nobreak >nul

echo.
echo   已启动完成，可访问：
echo   - 教师看板 : http://localhost:8080/
echo   - Java 接口 : http://localhost:8080/api/vr/system/status
echo   - Python AI : http://localhost:8090/docs
echo   - 数据库 : backend\data\chemvr.db (SQLite)
echo.
echo   两个服务窗口请保持开启（分别按 Ctrl+C 可停止）。
echo   接下来可直接运行桌面版 exe 或头显 APK（真机时把
echo   AppConfig.serverUrl 改成这台电脑的局域网 IP）。
pause
