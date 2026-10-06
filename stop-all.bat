@echo off
chcp 65001 >nul
title ChemVR 停止服务
echo ============================================
echo   ChemVR 停止所有服务
echo ============================================
echo.

echo 正在停止 Java 后端 (端口 8080)...
for /f "tokens=5" %%a in ('netstat -ano ^| findstr ":8080" ^| findstr "LISTENING"') do (
    taskkill /PID %%a /F >nul 2>&1
    echo 已终止 Java 进程 PID: %%a
)

echo 正在停止 Python AI 服务 (端口 8090)...
for /f "tokens=5" %%a in ('netstat -ano ^| findstr ":8090" ^| findstr "LISTENING"') do (
    taskkill /PID %%a /F >nul 2>&1
    echo 已终止 Python 进程 PID: %%a
)

echo.
echo 所有服务已停止。
echo ============================================
timeout /t 3 /nobreak >nul
