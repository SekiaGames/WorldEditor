#!/bin/bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")" && pwd)"

# ==== EDIT HERE ============================================================
WAR3_DIR="${WAR3_DIR:-$ROOT/test/War3_1.27a}"
GODOT="${GODOT:-/Volumes/Data/Users/sekia/Applications/Godot_mono.app/Contents/MacOS/Godot}"
# ==========================================================================

PROJECT="$ROOT/Extract"
EDITOR="$ROOT/Editor"
OUT="$EDITOR/extract"
WORK="$ROOT/test/war3-unpack"
PACK="$ROOT/test/map_gmap/extract.pck"
EXCEL_DIR="${EXCEL_DIR:-$ROOT/test/Excel}"
UNPACK_MARKER=".unpacked"

WAR3_DIR="${WAR3_DIR%/}"
GD_ARGS=(-- "--game-dir=$WAR3_DIR")

die() {
	printf '\n[ERROR] %s\n' "$1" >&2
	exit 1
}

if [ ! -x "$GODOT" ]; then
	GODOT=""
	for app in "/Applications/Godot_mono.app/Contents/MacOS/Godot" \
		"$HOME/Applications/Godot_mono.app/Contents/MacOS/Godot" \
		"/Applications/Godot.app/Contents/MacOS/Godot"; do
		if [ -x "$app" ]; then
			GODOT="$app"
			break
		fi
	done
fi
[ -n "$GODOT" ] || die "Godot mono not found. Set GODOT=/path/to/Godot_mono.app/Contents/MacOS/Godot"

if ! command -v dotnet >/dev/null 2>&1; then
	for dir in /usr/local/share/dotnet /opt/homebrew/bin /opt/homebrew/opt/dotnet/libexec "$HOME/.dotnet"; do
		if [ -x "$dir/dotnet" ]; then
			PATH="$dir:$PATH"
			export PATH
			break
		fi
	done
fi
command -v dotnet >/dev/null 2>&1 || die "dotnet SDK not found. Install .NET SDK and retry."

[ -d "$WAR3_DIR" ] || die "No such directory: $WAR3_DIR"
[ -f "$WAR3_DIR/war3.mpq" ] || die "No war3.mpq under: $WAR3_DIR"

printf 'War3   : %s\n' "$WAR3_DIR"
printf 'Godot  : %s\n' "$GODOT"
printf 'Output : %s\n' "$OUT"
printf 'Pack   : %s\n' "$PACK"
printf 'Excel  : %s\n\n' "$EXCEL_DIR"

printf '[1/8] dotnet build\n'
dotnet build "$PROJECT/Extract.csproj" -v:minimal --nologo

printf '\n[2/8] unpack mpq to %s\n' "$WORK"
mkdir -p "$WORK" "$OUT"
rm -rf "$OUT/Tables"
if [ -f "$WORK/$UNPACK_MARKER" ]; then
	printf '      marker found, skip unpack\n'
else
	"$GODOT" --headless --quiet --path "$PROJECT" "${GD_ARGS[@]}" "--war3-extract=$WAR3_DIR|$WORK"
	: > "$WORK/$UNPACK_MARKER"
fi

printf '\n[3/8] images to png\n'
"$GODOT" --headless --quiet --path "$PROJECT" "${GD_ARGS[@]}" "--image-convert=$WORK|$OUT"

printf '\n[4/8] mdx to glb\n'
"$GODOT" --headless --quiet --path "$PROJECT" "${GD_ARGS[@]}" "--source-dir=$WORK" "--mdx-export=$OUT"

printf '\n[5/8] copy audio\n'
"$GODOT" --headless --quiet --path "$PROJECT" "${GD_ARGS[@]}" "--media-copy=$WORK|$OUT"

printf '\n[6/8] importing into Editor, this takes 20 to 40 minutes\n'
dotnet build "$EDITOR/Editor.csproj" -v:minimal --nologo
if ! "$GODOT" --headless --quiet --path "$EDITOR" --import; then
	printf '      first pass failed - retrying once\n'
	"$GODOT" --headless --quiet --path "$EDITOR" --import
fi

printf '\n[7/8] config & binary tables: tables, excel preview, fdf, lighting, pathing\n'
mkdir -p "$ROOT/Launcher/Generated" "$ROOT/Editor/Generated" "$ROOT/Editor/assets/tables" "$EXCEL_DIR"
"$GODOT" --headless --quiet --path "$PROJECT" "${GD_ARGS[@]}" "--table-bin=$WORK|$ROOT/Editor/assets/tables"
"$GODOT" --headless --quiet --path "$PROJECT" "${GD_ARGS[@]}" "--table-excel=$ROOT/Editor/assets/tables|$EXCEL_DIR"
"$GODOT" --headless --quiet --path "$PROJECT" "${GD_ARGS[@]}" "--source-dir=$WORK" "--fdf-codegen=$ROOT/Launcher/Generated"
"$GODOT" --headless --quiet --path "$PROJECT" "${GD_ARGS[@]}" "--lighting-codegen=$WORK|$ROOT/Launcher/Generated"
"$GODOT" --headless --quiet --path "$PROJECT" "${GD_ARGS[@]}" "--lighting-codegen=$WORK|$ROOT/Editor/Generated"
"$GODOT" --headless --quiet --path "$PROJECT" "${GD_ARGS[@]}" "--pathing-codegen=$WORK|$ROOT/Launcher/Generated"
"$GODOT" --headless --quiet --path "$PROJECT" "${GD_ARGS[@]}" "--pathing-codegen=$WORK|$ROOT/Editor/Generated"

printf '\n[8/8] pack %s\n' "$PACK"
mkdir -p "$(dirname "$PACK")"
if [ -x /usr/local/share/dotnet/dotnet ]; then
	unset DOTNET_ROOT
fi
rm -rf "$EDITOR/.godot/exported"
rm -f "$PACK"
"$GODOT" --headless --quiet --path "$EDITOR" --export-pack "extract" "$PACK"

printf '\n[OK] resources %s\n' "$OUT"
printf '     pack      %s\n' "$PACK"
printf '     excel     %s\n' "$EXCEL_DIR"
printf '     Launcher 打开 gmap 时与该目录下的 extract.pck 一起加载\n\n'
