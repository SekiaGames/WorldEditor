@echo off
setlocal EnableExtensions

set "ROOT=%~dp0"
if not defined CLIENT_DIR set "CLIENT_DIR=%ROOT%test\Open-Warcraft3"
if not exist "%CLIENT_DIR%\VisualStudio\OpenWC3.Game.csproj" (
  echo [ERROR] Client project not found: %CLIENT_DIR%\VisualStudio\OpenWC3.Game.csproj
  echo         Set CLIENT_DIR env var to the client repo root.
  goto :fail
)
cd /d "%CLIENT_DIR%"

set "GAME=%OPENWC3_GAME_BIN%"
if not defined GAME for /f "delims=" %%a in ('dir /b /s "VisualStudio\bin\Debug\OpenWC3.Game.exe" 2^>nul') do if not defined GAME set "GAME=%%a"
if not defined GAME if exist ".Building\rel\OpenWC3.Game.exe" set "GAME=.Building\rel\OpenWC3.Game.exe"
if not defined GAME if exist "[0]output\OpenWC3.Game.exe" set "GAME=[0]output\OpenWC3.Game.exe"

if not defined GAME (
  echo [ERROR] Executable not found.
  echo   Looked for: VisualStudio\bin\Debug\**\OpenWC3.Game.exe
  echo               .Building\rel\OpenWC3.Game.exe
  echo               [0]output\OpenWC3.Game.exe
  echo   Run build_windows.bat once.
  goto :fail
)

for %%i in ("%GAME%") do set "GAME_DIR=%%~dpi"

echo OpenWC3
echo   Work dir: %CD%
echo   Binary  : %GAME%
if not "%~1"=="" echo   Args    : %*
echo.

"%GAME%" %*
set "RC=%ERRORLEVEL%"

if not "%RC%"=="0" (
  echo.
  echo [FAIL] exit code %RC%
  if exist "%GAME_DIR%logs" echo   Crash logs: %GAME_DIR%logs
  echo.
  echo Press any key to close ...
  pause >nul
)

exit /b %RC%

:fail
echo.
echo Press any key to close ...
pause >nul
exit /b 1
