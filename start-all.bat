@echo off
chcp 65001 >nul
title ChemVR 一键启动（Java 8080 + Python 8090）
cd /d %~dp0
set JAVA_HOME=D:\tuanjie\AndroidOpenJDK17

echo ============================================
echo   ChemVR AI+VR 化学实验平台 一键启动
echo   Java 业务服务 :8080 （教师看板/成绩/日志/监控）
echo   Python AI 服务 :8090 （语音/视觉/TTS/AI问答）
echo ============================================
echo.

REM ---------- 1. Python AI 服务 (8090) ----------
echo [1/3] 启动 Python AI 服务 (8090)...
start "ChemVR-Python-8090" cmd /k "cd /d %~dp0backend && .venv\Scripts\activate.bat && uvicorn main:app --host 0.0.0.0 --port 8090"

REM ---------- 2. Java 业务服务 (8080) ----------
echo [2/3] 启动 Java 业务服务 (8080)...
set JAR=%~dp0chemvr-springboot\target\chemvr-springboot-1.0.0.jar
if not exist "%JAR%" (
  echo     未找到 jar，先构建...
  pushd %~dp0chemvr-springboot
  call mvnw.cmd -q package -DskipTests
  popd
)
if exist "%JAR%" (
  start "ChemVR-Java-8080" cmd /k "cd /d %~dp0chemvr-springboot && %JAVA_HOME%\bin\java.exe -jar target\chemvr-springboot-1.0.0.jar"
) else (
  echo     [警告] jar 构建失败，请手动检查 Maven。
)

echo.
echo [3/3] 等待服务就绪...
timeout /t 12 /nobreak >nul

echo.
echo ============================================
echo   启动完成！可访问：
echo ============================================
echo.
echo   教师端登录:  http://localhost:8080/login.html
echo   教师端管理:  http://localhost:8080/index.html
echo   数字大屏:    http://localhost:8080/bigscreen.html
echo   系统监控:    http://localhost:8080/monitor.html
echo   API文档:     http://localhost:8080/swagger-ui.html
echo   Python AI:   http://localhost:8090/docs
echo.
echo   默认账号: admin / chemvr@2026
echo   关闭服务请运行 stop-all.bat
echo ============================================
pause
