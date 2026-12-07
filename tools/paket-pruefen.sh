#!/usr/bin/env bash
# Checks a release package (zip or directory) of the host - locally and in .github/workflows/auslieferung.yml (R12 spur auslieferung).
#
#   tools/paket-pruefen.sh <zip|directory> [win-x64|linux-x64]
#   tools/paket-pruefen.sh --assets <file name>...      (release asset list, see below)
#
# Release scope (user decision 05.12.2026, #416): the release ships win-x64 only. The linux-x64 package is still built and checked in
# the pull_request run of auslieferung.yml (start check, counter-checks), but never uploaded; the check of the platform argument below
# therefore stays for both platforms.
#
# --assets: fails (exit code 1) unless the names are exactly one *win-x64*.zip and SHA256SUMS.txt (a linux-x64 ZIP or any other file in
# the asset list is an error). Only file names are looked at; used by the release job and its counter-checks.
#
# Fails (exit code 1) if
#   - a file of the package carries a name from tools/originale/SHA256SUMS.* (original file names, case-insensitive),
#   - the package holds a symbolic link (a link could point at an original file or a library outside the package; the check never
#     follows it, the link itself is the error),
#   - a file has the extension .PP or .CMF, or is an archive (.zip, .7z, .rar, .tar, .tar.gz|xz|bz2, .tgz, .gz) or a disk image (.img, .ima, .adf),
#   - the SHA-256 of any file equals a hash of tools/originale/SHA256SUMS.* (copy under another name),
#   - OpenAL Soft is in the package (file name containing "openal" or "soft_oal"; or a file containing the configuration variable
#     ALSOFT_DRIVERS (uncompressed bundle) or the file name libopenal.so / openal32.dll / soft_oal.dll, which the bundle manifest of a
#     compressed single file keeps in plain text; the host plays its sound over SDL2, fix ton-sdl2, #379),
#   - the package tree is not the target tree of R12A-3 (user decision 03.12.2026): in the root directory only the host (Traders.exe for
#     win-x64, traders for linux-x64) and LIESMICH.txt (future configuration files: add them to ROOT_FILES); folders only lizenzen/,
#     gamedata/dos/ (only HIER-ORIGINALDATEIEN.txt) and spielstaende/ (shipped empty; the program writes the save game there); lizenzen/ only .txt/.md
#   - a required file is missing: LIESMICH.txt, gamedata/dos/HIER-ORIGINALDATEIEN.txt, lizenzen/LIZENZEN.txt, lizenzen/THIRD_PARTY.md, the license
#     texts (see LICENSE_FILES) and the host (without the second argument the platform follows from the presence of one of the two).
# Exit code 2: wrong call or unreadable package. The original files themselves are never part of the package (AGENTS.md section 2).
set -uo pipefail

if [ "${1:-}" = "--assets" ]; then
  shift
  zips=0; sums=0; bad=0
  for f in "$@"; do
    case "$f" in
      SHA256SUMS.txt) sums=$((sums + 1)) ;;
      *win-x64*.zip) case "$f" in *linux*) echo "FEHLER: Linux-Asset in der Release-Liste: $f" >&2; bad=1 ;; *) zips=$((zips + 1)) ;; esac ;;
      *) echo "FEHLER: Unerlaubtes Release-Asset: $f" >&2; bad=1 ;;
    esac
  done
  [ "$zips" -eq 1 ] || { echo "FEHLER: erwartet genau ein win-x64-ZIP, gefunden: $zips" >&2; bad=1; }
  [ "$sums" -eq 1 ] || { echo "FEHLER: erwartet genau eine SHA256SUMS.txt, gefunden: $sums" >&2; bad=1; }
  [ "$bad" -eq 0 ] && echo "Release-Assets erlaubt: $*"
  exit "$bad"
fi

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
if [ $# -lt 1 ] || [ $# -gt 2 ]; then
  echo "Aufruf: tools/paket-pruefen.sh <zip|Verzeichnis> [win-x64|linux-x64]" >&2
  exit 2
fi
SRC="$1"; RID="${2:-}"
case "$RID" in ""|win-x64|linux-x64) ;; *) echo "Unbekannte Plattform: $RID" >&2; exit 2 ;; esac

TMP=""
cleanup() { [ -n "$TMP" ] && rm -rf "$TMP"; }
trap cleanup EXIT

if [ -d "$SRC" ]; then
  DIR="$SRC"
elif [ -f "$SRC" ]; then
  TMP="$(mktemp -d)"
  if command -v unzip >/dev/null 2>&1; then
    unzip -q "$SRC" -d "$TMP" || { echo "ZIP nicht lesbar: $SRC" >&2; exit 2; }
  else
    python3 -I - "$SRC" "$TMP" <<'PY' || { echo "ZIP nicht lesbar: $SRC" >&2; exit 2; }
import sys, zipfile
zipfile.ZipFile(sys.argv[1]).extractall(sys.argv[2])
PY
  fi
  DIR="$TMP"
else
  echo "Nicht gefunden: $SRC" >&2
  exit 2
fi

# A package with one top-level folder (traders-redone-<version>-<platform>/...): check the folder's contents.
if [ ! -e "$DIR/LIESMICH.txt" ] && [ "$(find "$DIR" -mindepth 1 -maxdepth 1 | wc -l)" -eq 1 ] \
   && [ -d "$(find "$DIR" -mindepth 1 -maxdepth 1)" ]; then
  DIR="$(find "$DIR" -mindepth 1 -maxdepth 1)"
fi

# Hash and name lists of the original files: field 1 hash, rest of the line the name (names may contain spaces).
HASHES="$(cat "$ROOT"/tools/originale/SHA256SUMS.* | awk '{print tolower($1)}' | sort -u)"
NAMES="$(cat "$ROOT"/tools/originale/SHA256SUMS.* | sed -E 's/^[0-9a-fA-F]{64} +\*?//' | tr 'A-Z' 'a-z' | sort -u)"
if [ -z "$HASHES" ] || [ -z "$NAMES" ]; then
  echo "Hashlisten tools/originale/SHA256SUMS.* leer oder nicht lesbar" >&2
  exit 2
fi

fail=0
err() { echo "FEHLER: $*"; fail=1; }

count=0
while IFS= read -r -d '' f; do
  count=$((count + 1))
  rel="${f#"$DIR"/}"
  # A symbolic link is an error of its own and never read (its target may lie outside the package): R12P5-2, #401
  if [ -L "$f" ]; then
    err "Symbolischer Link im Paket: $rel"
    continue
  fi
  base="$(basename "$f")"
  lower="$(printf '%s' "$base" | tr 'A-Z' 'a-z')"
  if printf '%s\n' "$NAMES" | grep -Fxq -- "$lower"; then
    err "Name eines Originals: $rel"
  fi
  case "$lower" in
    *.pp|*.cmf) err "Originalendung (.PP/.CMF): $rel" ;;
    *.zip|*.7z|*.rar|*.tar|*.tar.gz|*.tar.xz|*.tar.bz2|*.tgz|*.gz|*.img|*.ima|*.adf) err "Archiv oder Diskettenabbild im Paket: $rel" ;;
  esac
  # OpenAL Soft (LGPL) is not shipped: the host plays over SDL2 (fix ton-sdl2, #379) - by name or, bundled into another
  # file (single-file host), by its configuration variable ALSOFT_DRIVERS (uncompressed bundle) or by the file name in the bundle
  # manifest (stays plain text although EnableCompressionInSingleFile deflates the embedded libraries, where ALSOFT_DRIVERS is invisible)
  case "$lower" in
    *openal*|soft_oal*) err "OpenAL-Datei im Paket: $rel" ;;
    *) if grep -a -q -E 'ALSOFT_DRIVERS|libopenal\.so|openal32\.dll|soft_oal\.dll' -- "$f"; then err "OpenAL Soft eingebettet in: $rel"; fi ;;
  esac
  sum="$(sha256sum "$f" | awk '{print tolower($1)}')"
  if printf '%s\n' "$HASHES" | grep -Fxq -- "$sum"; then
    err "Prüfsumme eines Originals: $rel"
  fi
done < <(find "$DIR" \( -type f -o -type l \) -print0)

if [ "$count" -eq 0 ]; then err "Paket ist leer"; fi

# License texts of the third-party components (packaging/lizenzen/, B-5 of R12A-1); a package without them is not releasable.
LICENSE_FILES=(
  dotnet/DOTNET-MIT.txt dotnet/DOTNET-THIRD-PARTY-NOTICES.txt MONOGAME-MS-PL.txt SDL2-zlib.txt
  NVORBIS-MIT.txt
)
need=(LIESMICH.txt gamedata/dos/HIER-ORIGINALDATEIEN.txt lizenzen/LIZENZEN.txt lizenzen/THIRD_PARTY.md)
for n in "${LICENSE_FILES[@]}"; do need+=("lizenzen/$n"); done
if [ -z "$RID" ]; then
  if [ -f "$DIR/Traders.exe" ]; then RID=win-x64; elif [ -f "$DIR/traders" ]; then RID=linux-x64; fi
fi
HOST=""
case "$RID" in
  win-x64) HOST=Traders.exe ;;
  linux-x64) HOST=traders ;;
  *) err "Weder Traders.exe noch traders im Paket (Plattform unbekannt)" ;;
esac
[ -n "$HOST" ] && need+=("$HOST")
# Target tree (R12A-3): the root holds only the host and the Liesmich; everything else lives in the named folders.
ROOT_FILES=(LIESMICH.txt)
[ -n "$HOST" ] && ROOT_FILES+=("$HOST")
ROOT_DIRS=(lizenzen gamedata spielstaende)
while IFS= read -r -d '' e; do
  name="$(basename "$e")"
  if [ -d "$e" ]; then
    printf '%s\n' "${ROOT_DIRS[@]}" | grep -Fxq -- "$name" || err "Unerlaubter Ordner im Wurzelverzeichnis: $name/"
  else
    printf '%s\n' "${ROOT_FILES[@]}" | grep -Fxq -- "$name" || err "Unerlaubte Datei im Wurzelverzeichnis: $name (erlaubt: ${ROOT_FILES[*]})"
  fi
done < <(find "$DIR" -mindepth 1 -maxdepth 1 -print0)
while IFS= read -r -d '' f; do
  rel="${f#"$DIR"/}"
  case "$rel" in
    gamedata/dos/HIER-ORIGINALDATEIEN.txt) ;;
    gamedata/*) err "Unerlaubte Datei in gamedata/ (nur dos/HIER-ORIGINALDATEIEN.txt): $rel" ;;
    spielstaende/*) err "Spielstand oder Datei in spielstaende/ (muss leer sein, das Programm legt den Ordner an): $rel" ;;
    lizenzen/*.txt|lizenzen/*.md|lizenzen/*/*.txt|lizenzen/*/*.md) ;;
    lizenzen/*) err "Unerlaubte Datei in lizenzen/ (nur .txt/.md): $rel" ;;
  esac
done < <(find "$DIR" -mindepth 2 -type f -print0)
[ -d "$DIR/spielstaende" ] || err "Ordner fehlt: spielstaende/ (leer mitliefern, B-1 von R12A-3)"
for n in "${need[@]}"; do
  [ -s "$DIR/$n" ] || err "Pflichtdatei fehlt oder ist leer: $n"
done

if [ "$fail" -ne 0 ]; then
  echo "Paketprüfung ROT: $SRC ($count Dateien)"
  exit 1
fi
echo "Paketprüfung grün: $SRC ($count Dateien, ${RID})"
