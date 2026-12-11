#!/bin/zsh
set -e
cd "$(dirname "$0")/Launcher1"

if [ -n "${GODOT_BIN:-}" ]; then
  GODOT="$GODOT_BIN"
else
  GODOT=""
  for app in /Applications/Godot_mono.app/Contents/MacOS/Godot "$HOME/Applications/Godot_mono.app/Contents/MacOS/Godot"; do
    if [ -x "$app" ] && "$app" --version 2>/dev/null | grep -q '^4\.8'; then
      GODOT="$app"
      break
    fi
  done
fi
if [ ! -x "${GODOT:-}" ]; then
  echo "找不到 4.8 版 Godot_mono：请设置 GODOT_BIN 环境变量"
  exit 1
fi
dotnet build Launcher.csproj -v q --nologo
if [ ! -d ".godot/imported" ]; then
  echo "首次运行，导入资源..."
  "$GODOT" --headless --import --path .
fi
exec "$GODOT" --path . "$@"
