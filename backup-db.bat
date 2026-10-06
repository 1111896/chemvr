@echo off
chcp 65001 >nul
title ChemVR PostgreSQL 数据库备份
cd /d %~dp0

echo ============================================
echo   ChemVR PostgreSQL 数据库备份
echo ============================================
echo.

set PG_HOST=localhost
set PG_PORT=5432
set PG_USER=chemvr
set PG_DB=chemvr
set BACKUP_DIR=%~dp0backups

if not exist "%BACKUP_DIR%" mkdir "%BACKUP_DIR%"

for /f "tokens=2 delims==" %%a in ('wmic os get localdatetime /value') do set DT=%%a
set TIMESTAMP=%DT:~0,8%_%DT:~8,6%
set BACKUP_FILE=%BACKUP_DIR%\chemvr_%TIMESTAMP%.sql.gz

echo 正在备份数据库 %PG_DB% 到 %BACKUP_FILE% ...
echo.

docker exec chemvr-postgres pg_dump -U %PG_USER% %PG_DB% | gzip > "%BACKUP_FILE%"

if exist "%BACKUP_FILE%" (
    echo.
    echo 备份成功！
    echo 文件: %BACKUP_FILE%
    for %%A in ("%BACKUP_FILE%") do echo 大小: %%~zA 字节
) else (
    echo.
    echo 备份失败，请确认 PostgreSQL 容器正在运行（docker compose up -d postgres）
)

echo.
echo 恢复命令:
echo   gunzip -c 备份文件.sql.gz ^| docker exec -i chemvr-postgres psql -U chemvr -d chemvr
echo.
echo 清理30天前的旧备份:
echo   forfiles /p "%BACKUP_DIR%" /s /m *.sql.gz /d -30 /c "cmd /c del @path"
echo ============================================
pause
