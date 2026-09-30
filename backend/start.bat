@echo off
chcp 65001 >nul
cd /d %~dp0
title ChemVR AI Backend (Python :8090)

if not exist ".venv\Scripts\python.exe" (
  echo [1/3] 首次运行，正在创建虚拟环境...
  python -m venv .venv
)

echo [2/3] 检查依赖...
".venv\Scripts\python.exe" -m pip install -r requirements.txt

echo [3/3] 启动 ChemVR AI 后端服务（端口 8090）...
echo.
echo   - AI 接口文档 : http://localhost:8090/docs
echo   - 教师看板请启动 Java 服务 : http://localhost:8080/
echo   - 按 Ctrl+C 可停止服务
echo.
".venv\Scripts\python.exe" -m uvicorn app.main:app --host 0.0.0.0 --port 8090
pause
