@echo off
setlocal EnableExtensions

set "ROOT=%~dp0"
if not exist "%ROOT%Launcher\Launcher.csproj" (
  echo [ERROR] Project not found: %ROOT%Launcher\Launcher.csproj
  goto :fail
)
cd /d "%ROOT%Launcher"

if not defined GODOT_BIN set "GODOT_BIN=%ROOT%test\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe"
if not exist "%GODOT_BIN%" (
  echo [ERROR] Godot mono not found: %GODOT_BIN%
  echo         Set GODOT_BIN env var to Godot_v4.7.2-stable_mono_win64.exe
  goto :fail
)
where dotnet >nul 2>&1
if errorlevel 1 (
  echo [ERROR] dotnet SDK not found. Install .NET SDK and retry.
  goto :fail
)

dotnet build Launcher.csproj -v q --nologo
if errorlevel 1 goto :fail

if not exist ".godot\imported\*" (
  echo [INFO] importing project resources, first run takes a few seconds ...
  "%GODOT_BIN%" --headless --import --path .
  if errorlevel 1 goto :fail
)

"%GODOT_BIN%" --path . %*
exit /b %ERRORLEVEL%

:fail
echo.
echo [FAIL] aborted.
echo.
echo Press any key to close ...
pause >nul
exit /b 1
