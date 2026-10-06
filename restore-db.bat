@echo off
chcp 65001 >nul
title ChemVR PostgreSQL 数据库恢复
cd /d %~dp0

echo ============================================
echo   ChemVR PostgreSQL 数据库恢复
echo ============================================
echo.

set BACKUP_DIR=%~dp0backups

if not exist "%BACKUP_DIR%" (
    echo 备份目录不存在: %BACKUP_DIR%
    pause
    exit /b 1
)

echo 可用备份文件:
echo.
dir /b /o-d "%BACKUP_DIR%\*.sql.gz" 2>nul
echo.

set /p BACKUP_NAME=请输入要恢复的备份文件名（含扩展名）:
set BACKUP_FILE=%BACKUP_DIR%\%BACKUP_NAME%

if not exist "%BACKUP_FILE%" (
    echo 文件不存在: %BACKUP_FILE%
    pause
    exit /b 1
)

echo.
echo 警告：恢复将覆盖当前数据库中的所有数据！
set /p CONFIRM=确认恢复？(输入 YES 继续):
if /i not "%CONFIRM%"=="YES" (
    echo 已取消。
    pause
    exit /b 0
)

echo.
echo 正在恢复 %BACKUP_FILE% ...
gunzip -c "%BACKUP_FILE%" | docker exec -i chemvr-postgres psql -U chemvr -d chemvr

echo.
echo 恢复完成。
echo ============================================
pause
