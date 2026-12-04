#!/usr/bin/env bash
# Checks a release package (zip or directory) of the host - locally and in .github/workflows/auslieferung.yml (R12 spur auslieferung).
#
#   tools/paket-pruefen.sh <zip|directory> [win-x64|linux-x64]
#
# Fails (exit code 1) if
#   - a file of the package carries a name from tools/originale/SHA256SUMS.* (original file names, case-insensitive),
#   - a file has the extension .PP or .CMF, or is an archive (.zip, .7z, .rar, .tar, .tar.gz|xz|bz2, .tgz, .gz) or a disk image (.img, .ima, .adf),
#   - the SHA-256 of any file equals a hash of tools/originale/SHA256SUMS.* (copy under another name),
#   - OpenAL Soft is in the package (file name containing "openal" or "soft_oal", or a file containing OpenAL Soft's
#     configuration variable ALSOFT_DRIVERS; the host plays its sound over SDL2, fix ton-sdl2, #379),
#   - a required file is missing: LIESMICH.txt, THIRD_PARTY.md, LIZENZEN.txt, the license texts lizenzen/*.txt (see LICENSE_FILES) and the host (traders.exe for win-x64, traders for
#     linux-x64; without the second argument the platform follows from the presence of one of the two).
# Exit code 2: wrong call or unreadable package. The original files themselves are never part of the package (AGENTS.md section 2).
set -uo pipefail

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
  # file (single-file host), by its configuration variable ALSOFT_DRIVERS
  case "$lower" in
    *openal*|soft_oal*) err "OpenAL-Bibliothek im Paket: $rel" ;;
    *) if grep -a -q -F 'ALSOFT_DRIVERS' -- "$f"; then err "OpenAL Soft eingebettet in: $rel"; fi ;;
  esac
  sum="$(sha256sum "$f" | awk '{print tolower($1)}')"
  if printf '%s\n' "$HASHES" | grep -Fxq -- "$sum"; then
    err "Prüfsumme eines Originals: $rel"
  fi
done < <(find "$DIR" -type f -print0)

if [ "$count" -eq 0 ]; then err "Paket ist leer"; fi

# License texts of the third-party components (packaging/lizenzen/, B-5 of R12A-1); a package without them is not releasable.
LICENSE_FILES=(
  DOTNET-MIT.txt DOTNET-THIRD-PARTY-NOTICES.txt MONOGAME-MS-PL.txt SDL2-zlib.txt
  OPENAL-SOFT-LGPL-2.1.txt OPENAL-BSD-3-Clause-Anteile.txt NVORBIS-MIT.txt
)
need=(LIESMICH.txt THIRD_PARTY.md LIZENZEN.txt)
for n in "${LICENSE_FILES[@]}"; do need+=("lizenzen/$n"); done
if [ -z "$RID" ]; then
  if [ -f "$DIR/traders.exe" ]; then RID=win-x64; elif [ -f "$DIR/traders" ]; then RID=linux-x64; fi
fi
case "$RID" in
  win-x64) need+=(traders.exe) ;;
  linux-x64) need+=(traders) ;;
  *) err "Weder traders.exe noch traders im Paket (Plattform unbekannt)" ;;
esac
for n in "${need[@]}"; do
  [ -s "$DIR/$n" ] || err "Pflichtdatei fehlt oder ist leer: $n"
done

if [ "$fail" -ne 0 ]; then
  echo "Paketprüfung ROT: $SRC ($count Dateien)"
  exit 1
fi
echo "Paketprüfung grün: $SRC ($count Dateien, ${RID})"
