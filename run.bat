@echo off
setlocal enabledelayedexpansion

:menu
cls
echo ==========================================
echo    StadiumSystem - Launcher
echo ==========================================
echo.
echo   [1] Ejecutar (sin compilar)
echo   [2] Compilar Release + Ejecutar
echo   [3] Solo compilar Release (.exe)
echo   [4] Salir
echo.
set /p op="Opcion: "

if "%op%"=="1" goto run
if "%op%"=="2" goto buildrun
if "%op%"=="3" goto buildonly
if "%op%"=="4" goto end
goto menu

:ensure_docker
for /f %%i in ('docker ps --format {{.Names}} 2^>nul ^| find "estadio_db"') do set RUNNING=1
if not defined RUNNING (
    echo Levantando Docker...
    docker-compose up -d
    timeout /t 5 /nobreak >nul
)

echo Aplicando migraciones...
dotnet ef database update >nul 2>&1
goto :eof

:run
call :ensure_docker
echo.
echo Ejecutando...
dotnet run --no-build
echo.
set /p choice="Detener Docker (s/n): "
if /i "%choice%"=="s" docker-compose down
goto menu

:buildrun
call :ensure_docker
echo.
echo Compilando Release...
dotnet publish -c Release -o bin\Release\publish --no-restore
echo.
echo Ejecutando Release...
bin\Release\publish\StadiumSystem.exe
echo.
set /p choice="Detener Docker (s/n): "
if /i "%choice%"=="s" docker-compose down
goto menu

:buildonly
echo.
echo Compilando Release...
dotnet publish -c Release -o bin\Release\publish --no-restore
echo.
echo Release generado en bin\Release\publish\
echo.
pause
goto menu

:end
echo Adios.
exit /b 0
