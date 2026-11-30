@echo off
setlocal EnableExtensions

set "ROOT=%~dp0"
cd /d "%ROOT%"

rem ==== EDIT HERE ============================================================
if not defined WAR3_DIR set "WAR3_DIR=%ROOT%test\War3_1.27a"
if not defined GODOT set "GODOT=%ROOT%test\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
rem ==========================================================================

set "PROJECT=%ROOT%Extract"
set "OUT=%PROJECT%\extract"
set "WORK=%ROOT%test\war3-unpack"
set "PACK=%ROOT%extract.pck"
set "UNPACK_MARKER=.unpacked"

if not exist "%GODOT%" (
  echo [ERROR] Godot mono not found: %GODOT%
  echo         Set GODOT env var to Godot_v4.7.2-stable_mono_win64_console.exe
  goto :fail
)
where dotnet >nul 2>&1
if errorlevel 1 (
  echo [ERROR] dotnet SDK not found. Install .NET SDK and retry.
  goto :fail
)
if not exist "%WAR3_DIR%\" (
  echo [ERROR] No such directory: %WAR3_DIR%
  goto :fail
)
if not exist "%WAR3_DIR%\war3.mpq" (
  echo [ERROR] No war3.mpq under: %WAR3_DIR%
  goto :fail
)

echo War3   : %WAR3_DIR%
echo Godot  : %GODOT%
echo Output : %OUT%
echo Pack   : %PACK%
echo.

echo [1/8] dotnet build
dotnet build "%PROJECT%\Extract.csproj" -v:minimal --nologo
if errorlevel 1 goto :fail

echo.
echo [2/8] unpack mpq to %WORK%
if not exist "%WORK%" mkdir "%WORK%"
if not exist "%OUT%" mkdir "%OUT%"
if exist "%OUT%\Tables" rmdir /s /q "%OUT%\Tables"
if exist "%OUT%\Texts" rmdir /s /q "%OUT%\Texts"
if exist "%WORK%\%UNPACK_MARKER%" (
  echo       marker found, skip unpack
) else (
  "%GODOT%" --headless --quiet --path "%PROJECT%" -- "--game-dir=%WAR3_DIR%" "--war3-extract=%WAR3_DIR%|%WORK%"
  if errorlevel 1 goto :fail
  type nul > "%WORK%\%UNPACK_MARKER%"
)

echo.
echo [3/8] images to png
"%GODOT%" --headless --quiet --path "%PROJECT%" -- "--game-dir=%WAR3_DIR%" "--image-convert=%WORK%|%OUT%"
if errorlevel 1 goto :fail

echo.
echo [4/8] mdx to glb
"%GODOT%" --headless --quiet --path "%PROJECT%" -- "--game-dir=%WAR3_DIR%" "--source-dir=%WORK%" "--mdx-export=%OUT%"
if errorlevel 1 goto :fail

echo.
echo [5/8] copy audio
"%GODOT%" --headless --quiet --path "%PROJECT%" -- "--game-dir=%WAR3_DIR%" "--media-copy=%WORK%|%OUT%"
if errorlevel 1 goto :fail

echo.
echo [6/8] importing into godot, this takes 20 to 40 minutes
"%GODOT%" --headless --quiet --path "%PROJECT%" --import
if errorlevel 1 (
  echo       first pass failed - retrying once
  "%GODOT%" --headless --quiet --path "%PROJECT%" --import
  if errorlevel 1 goto :fail
)

echo.
echo [7/8] config to C#: tables, texts, fdf, lighting
if not exist "%ROOT%Launcher\Generated" mkdir "%ROOT%Launcher\Generated"
"%GODOT%" --headless --quiet --path "%PROJECT%" -- "--game-dir=%WAR3_DIR%" "--source-dir=%WORK%" "--table-codegen=%ROOT%Launcher\Generated"
if errorlevel 1 goto :fail
"%GODOT%" --headless --quiet --path "%PROJECT%" -- "--game-dir=%WAR3_DIR%" "--source-dir=%WORK%" "--sound-codegen=%WORK%|%ROOT%Launcher\Generated"
if errorlevel 1 goto :fail
"%GODOT%" --headless --quiet --path "%PROJECT%" -- "--game-dir=%WAR3_DIR%" "--source-dir=%WORK%" "--text-codegen=%ROOT%Launcher\Generated"
if errorlevel 1 goto :fail
"%GODOT%" --headless --quiet --path "%PROJECT%" -- "--game-dir=%WAR3_DIR%" "--source-dir=%WORK%" "--fdf-codegen=%ROOT%Launcher\Generated"
if errorlevel 1 goto :fail
"%GODOT%" --headless --quiet --path "%PROJECT%" -- "--game-dir=%WAR3_DIR%" "--lighting-codegen=%WORK%|%ROOT%Launcher\Generated"
if errorlevel 1 goto :fail
"%GODOT%" --headless --quiet --path "%PROJECT%" -- "--game-dir=%WAR3_DIR%" "--pathing-codegen=%WORK%|%ROOT%Launcher\Generated"
if errorlevel 1 goto :fail

echo.
echo [8/8] pack %PACK%
if exist "%PACK%" del /q "%PACK%"
"%GODOT%" --headless --quiet --path "%PROJECT%" --export-pack "extract.pck" "%PACK%"
if errorlevel 1 goto :fail

echo.
echo [OK] resources %OUT%
echo      pack      %PACK%
echo      copy the pack next to Editor
echo.
echo Press any key to close ...
pause >nul
exit /b 0

:fail
echo.
echo [FAIL] aborted, see output above.
echo.
echo Press any key to close ...
pause >nul
exit /b 1
