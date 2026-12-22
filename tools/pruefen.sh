#!/usr/bin/env bash
# Uniform check before every push - the same for all agents (AGENTS.md, section "Tests").
#
#   tools/pruefen.sh            hashes, architecture, coverage, restore (lock files), build without warnings and three test runs
#                               (integration PRs, first reviews, changes to the test infrastructure)
#   tools/pruefen.sh --schnell  the same with one test run: with original data if present, otherwise without (normal PR)
#   tools/pruefen.sh --hintergrund [--schnell]
#                               starts the check detached and returns at once; log TR_PRUEF_STAND/lauf.log (default
#                               ${TMPDIR:-/tmp}/traders-pruefen/lauf.log). The log ends with the table and then, as its very
#                               last line, "ENDE-MARKER rc=<exit code>" - only that line means the run has finished.
#   tools/pruefen.sh --teil <n|ohne-daten>
#                               one part of the split CI run (build.yml, matrix): all checks, then only part <n> (1..TEILE_ANZAHL) of the
#                               run with original data, selected by dotnet test --filter (see teil_filter), or - ohne-daten - only
#                               the run without data and the mandatory run (with the marker check). Together the parts run
#                               every test exactly once (tools/ci-teile.py pruefen; TR_TESTLISTE=<file> receives the test list of
#                               the part). Locally the full run without this option stays the default.
#   tools/pruefen.sh --stand    reports a background run: "läuft"/"fertig" (rc), last step, test results so far per run, and
#                               after the end marker the table; exit code 0 = finished green, 2 = still running, 1 = finished red,
#                               3 = no run known
#
# Test runs:
#   1. with original data   TR_REQUIRE_GAMEDATA=1 - fails if gamedata/ is missing (only when present)
#   2. without original data TR_SKIP_GAMEDATA=1 (data hidden) - like CI without the reference repo: original-data tests
#      skipped visibly, all others must pass without any original file
#   3. mandatory run without data (TR_REQUIRE_GAMEDATA=1, TRADERS_GAMEDATA pointing nowhere) - MUST fail; otherwise
#      original-data tests silently run empty. Every test that passes here must also pass in run 2: a test that passes
#      without data but is skipped in run 2 carries [GameDataFact]/[GameDataTheory] needlessly and would no longer run in CI
# Hang limit per test run: TR_HANG_TIMEOUT (default 20m, dotnet test --blame-hang-timeout); a hang counts as an error.
# The original files come from the private repo kaaasi/traders-referenz (tools/claude/fetch-reference.sh original).
# Prints the table for PR and handoff at the end. Exit code 0 only if every step is green and run 3 fails.
set -uo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
SLN=TradersRedone.slnx
STAND="${TR_PRUEF_STAND:-${TMPDIR:-/tmp}/traders-pruefen}"
QUICK=0; BG=0; QUERY=0; TEIL=""
while [ $# -gt 0 ]; do
  case "$1" in
    --schnell) QUICK=1 ;;
    --hintergrund) BG=1 ;;
    --stand) QUERY=1 ;;
    --teil)
      shift
      # review B-5 (PR #435): without a value the run would silently be the whole run
      [ $# -gt 0 ] && [ -n "$1" ] || { echo "--teil braucht einen Wert: 1..n oder ohne-daten"; exit 64; }
      TEIL="$1" ;;
    *) echo "Unbekannte Option: $1 (--schnell, --hintergrund, --stand, --teil <n|ohne-daten>)"; exit 64 ;;
  esac
  shift
done

# Split of the run with original data for CI (build.yml, matrix "tests"). Parts 1..TEILE_ANZAHL-1 are named namespaces/classes
# (dotnet test --filter, FullyQualifiedName~ substring); the last part is the remainder: everything the others do not name.
# So every test is in exactly one part by construction; tools/ci-teile.py pruefen proves it in CI from the test lists.
# Rebalance by moving a pattern; keep the patterns of one part in TEIL_MUSTER and nothing else.
TEILE_ANZAHL=4
# Part 1: the long computing-time tests of one RefEmu scenario each (class ComputingTimeDifferentialTests runs its tests one after
# the other, so it is split by method over parts 1 and 2) and the host whole-game runs.
TEIL_MUSTER_1=(
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Robot_phase
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Robot_battle_pictures
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Catastrophes_count
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Harvest_counts
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Planting_counts
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Second_field
  Traders.Tests.App.
)
# Part 2: the other computing-time tests, the robot battles and the catastrophes (moved from part 3, review B-7 of PR #435: part 3
# was the longest job).
TEIL_MUSTER_2=(
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Fat_Mike
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Contest_counts
  Traders.Tests.Timing.FatMikeCostTests
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Report_wait
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Robot_purchase
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Lineup_counts
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Battle_head
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Battle_passes
  Traders.Tests.Timing.ComputingTimeDifferentialTests.End_screens
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Page_copies
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Report_wipe
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Palette_steps
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Trade_counts
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Stations_count
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Purchase_counts
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Extra_phase_counts
  Traders.Tests.Timing.ComputingTimeDifferentialTests.Incidents_count
  Traders.Tests.Robots.
  Traders.Tests.Disasters.
)
# Part 3: AI and phase tests, the battle field's cost test (spur rechenzeit-phasen part 5) and the host sound latency tests
# (fix ton-latenz, #447, fix ton-stockung, #454, and fix ton-wasapi, #465; the probe is skipped without TON_LATENZ_OUT). Everything else (the remainder,
# part 4) is the rest.
TEIL_MUSTER_3=(
  Traders.Tests.Audio.AudioThread
  Traders.Tests.Audio.MusicScheduleTests
  Traders.Tests.Ai.
  Traders.Tests.Phases.
  Traders.Tests.Timing.BattleFieldCostTests
  Traders.Tests.Timing.RobotPurchasePlanCostTests
  Traders.Tests.Audio.HostAudioWorkTests
  Traders.Tests.Audio.HostAudioLatencyTests
  Traders.Tests.Audio.HostAudioLongUpdateTests
  Traders.Tests.Audio.HostAudioStallPatternTests
  Traders.Tests.Audio.HostAudioBurstTests
  Traders.Tests.Audio.HostAudioSingleUpdateTests
  Traders.Tests.Audio.SoundLatencyProbeRuns
)
teil_filter() {   # teil_filter <n> -> filter expression for dotnet test
  local n="$1" i m out=""
  if [ "$n" -lt "$TEILE_ANZAHL" ]; then
    local -n muster="TEIL_MUSTER_$n"
    for m in "${muster[@]}"; do out+="${out:+|}FullyQualifiedName~$m"; done
  else
    for ((i = 1; i < TEILE_ANZAHL; i++)); do
      local -n muster="TEIL_MUSTER_$i"
      for m in "${muster[@]}"; do out+="${out:+&}FullyQualifiedName!~$m"; done
    done
  fi
  echo "$out"
}
RUN_MIT=1; RUN_OHNE=1; FILTER=()
if [ -n "$TEIL" ]; then
  [ "$QUICK" -eq 0 ] && [ "$BG" -eq 0 ] && [ "$QUERY" -eq 0 ] || { echo "--teil nicht mit --schnell/--hintergrund/--stand kombinierbar"; exit 64; }
  if [ "$TEIL" = "ohne-daten" ]; then RUN_MIT=0
  elif [[ "$TEIL" =~ ^[0-9]+$ ]] && [ "$TEIL" -ge 1 ] && [ "$TEIL" -le "$TEILE_ANZAHL" ]; then RUN_OHNE=0; FILTER=(--filter "$(teil_filter "$TEIL")")
  else echo "--teil: 1..$TEILE_ANZAHL oder ohne-daten erwartet, nicht '$TEIL'"; exit 64; fi
fi

if [ "$QUERY" -eq 1 ]; then
  [ -f "$STAND/lauf.log" ] || { echo "Kein Hintergrundlauf bekannt ($STAND/lauf.log fehlt)"; exit 3; }
  ende=$(grep -E '^ENDE-MARKER rc=[0-9]+$' "$STAND/lauf.log" | tail -1)
  pid=$(cat "$STAND/lauf.pid" 2>/dev/null || true)
  if [ -z "$ende" ] && { [ -z "$pid" ] || ! kill -0 "$pid" 2>/dev/null; }; then
    echo "Lauf abgebrochen ohne Ende-Marker (Prozess ${pid:-?} läuft nicht mehr); letzte Zeilen:"; tail -5 "$STAND/lauf.log"; exit 1
  fi
  [ -z "$ende" ] && echo "läuft (Prozess $pid)" || echo "fertig (${ende#ENDE-MARKER })"
  echo "Schritt: $(grep -E '^== ' "$STAND/lauf.log" | tail -1)"
  protokolle=$(grep -m1 -E '^Protokolle: ' "$STAND/lauf.log" | sed 's/^Protokolle: //')
  if [ -n "$protokolle" ] && ls "$protokolle"/test-*.txt >/dev/null 2>&1; then
    for t in "$protokolle"/test-*.txt; do
      # Result lines only ("Passed <name> [<time>]", "Failed <name> [<time>]"); other console lines that start with "Failed " (a
      # PulseAudio message without an audio device, #328) are no failed tests. The final table reads the TRX files.
      echo "  $(basename "$t" .txt): $(grep -c -E '^\s*Passed .*\[[^]]*\]$' "$t") bestanden, $(grep -c -E '^\s*Failed .*\[[^]]*\]$' "$t") fehlgeschlagen bisher"
    done
  fi
  if [ -n "$ende" ]; then
    sed -n '/^### Tests zum Head/,/^Ergebnis:/p' "$STAND/lauf.log"
    [ "$ende" = "ENDE-MARKER rc=0" ] && exit 0 || exit 1
  fi
  exit 2
fi

if [ "$BG" -eq 1 ]; then
  mkdir -p "$STAND"
  if [ -f "$STAND/lauf.pid" ] && kill -0 "$(cat "$STAND/lauf.pid")" 2>/dev/null; then
    echo "Es läuft schon eine Prüfung (Prozess $(cat "$STAND/lauf.pid")); Abfrage: tools/pruefen.sh --stand"; exit 65
  fi
  args=(); [ "$QUICK" -eq 1 ] && args+=(--schnell)
  : >"$STAND/lauf.log"
  # the end marker is written by the wrapper after the child has returned, i.e. after the table
  TR_LOG="$STAND/lauf.log" setsid nohup bash -c 'rc=0; "$0" "$@" >>"$TR_LOG" 2>&1 || rc=$?; echo "ENDE-MARKER rc=$rc" >>"$TR_LOG"' "$0" ${args[@]+"${args[@]}"} \
    >/dev/null 2>&1 </dev/null &
  echo $! >"$STAND/lauf.pid"
  echo "Prüfung im Hintergrund gestartet (Prozess $!). Abfrage: tools/pruefen.sh --stand; Log: $STAND/lauf.log"
  exit 0
fi
GAMEDATA="${TRADERS_GAMEDATA:-$ROOT/gamedata}"
DATA=0; [ -f "$GAMEDATA/dos/T.EXE" ] && DATA=1
LOG="$(mktemp -d)"
echo "Protokolle: $LOG"
STATUS=0
schritt() { echo "== $1"; }
fehler() { echo "FEHLER: $1"; STATUS=1; }

schritt "Originaldateien (SHA-256 gegen tools/originale/)"
if [ "$DATA" -eq 1 ]; then
  ( cd "$GAMEDATA/dos" && sha256sum --quiet -c "$ROOT/tools/originale/SHA256SUMS.dos" ) || fehler "Hash DOS"
  if [ -d "$GAMEDATA/amiga" ]; then
    ( cd "$GAMEDATA/amiga" && sha256sum --quiet -c "$ROOT/tools/originale/SHA256SUMS.amiga" ) || fehler "Hash Amiga"
  fi
else
  echo "Originaldaten fehlen ($GAMEDATA) – nicht geprüft (tools/claude/fetch-reference.sh original)"
fi

schritt "Selbsttest tools/claude/fetch-reference.sh (lokales Bare-Repo)"
tools/claude/fetch-reference-selbsttest.sh >"$LOG/fetch-selbsttest.txt" 2>&1 || { cat "$LOG/fetch-selbsttest.txt"; fehler "Selbsttest fetch-reference.sh"; }

schritt "Architekturgrenzen"
python3 tools/check-architecture.py || fehler "Architekturprüfung"

schritt "Abdeckung (STATUS.md, Marker, Befunde, Differenztests)"
if [ "$DATA" -eq 1 ]; then
  python3 tools/abdeckung.py --check || fehler "Abdeckung – tools/abdeckung.py --write"
else
  echo "Abdeckung nicht geprüft (braucht gamedata/dos/T.EXE)"
fi

if [ -d tests/tools ] && ls tests/tools/test_*.py >/dev/null 2>&1; then
  schritt "Python-Tests der Werkzeuge"
  python3 -m unittest discover -s tests/tools -q 2>"$LOG/py.txt" || { tail -20 "$LOG/py.txt"; fehler "Python-Tests"; }
fi

command -v dotnet >/dev/null || { fehler "dotnet fehlt (Claude: tools/claude/setup-workspace.sh, dann source ~/claude-tools-traders/env.sh)"; exit 1; }
CONFIG=(); [ -n "${TRADERS_NUGET_CONFIG:-}" ] && CONFIG=(--configfile "$TRADERS_NUGET_CONFIG")

schritt "Restore (Lockdateien, --locked-mode)"
dotnet restore "$SLN" --locked-mode "${CONFIG[@]}" >"$LOG/restore.txt" 2>&1 || { tail -20 "$LOG/restore.txt"; fehler "Restore"; exit 1; }

schritt "Build (Release, Warnungen als Fehler)"
dotnet build "$SLN" -c Release --no-restore -warnaserror >"$LOG/build.txt" 2>&1 || { grep -E "error|warn" "$LOG/build.txt" | sort -u | head -30; fehler "Build"; exit 1; }

# Every test project must report a result line; a missing one means a project crashed or was not loaded.
PROJEKTE=$(ls tests/*/*.csproj 2>/dev/null | wc -l)
ZEILEN_TAB=()
lauf() {   # lauf <id> <name> <must_fail 0|1> <env...>   (TRX results in $LOG/trx-<id>/; FILTER narrows the run to one CI part)
  local id="$1" name="$2" soll="$3"; shift 3
  local log="$LOG/test-$id.txt" rc=0
  schritt "Tests: $name"
  # --blame-hang-timeout: a hanging test aborts the run as an error naming the test (TR_HANG_TIMEOUT, default 20m);
  # console logger "normal": the log shows during the run which tests have finished (the table still comes from the TRX).
  env "$@" dotnet test "$SLN" -c Release --no-build ${FILTER[@]+"${FILTER[@]}"} --logger trx --logger "console;verbosity=normal" \
    --blame-hang-timeout "${TR_HANG_TIMEOUT:-20m}" --blame-hang-dump-type none \
    --results-directory "$LOG/trx-$id" >"$log" 2>&1 || rc=$?
  # Table source is the TRX (Counters of every test project), not the console output.
  local trx; trx=$(python3 - "$LOG/trx-$id" <<'PY'
import glob, sys, xml.etree.ElementTree as ET
p = f = s = n = 0
for fn in glob.glob(sys.argv[1] + "/*.trx"):
    for e in ET.parse(fn).iter():
        if e.tag.endswith("Counters"):
            p += int(e.get("passed", 0)); f += int(e.get("failed", 0)) + int(e.get("error", 0)) + int(e.get("timeout", 0)) + int(e.get("aborted", 0))
            s += int(e.get("total", 0)) - int(e.get("executed", 0)); n += 1   # skipped = total - executed
print(p, f, s, n)
PY
)
  local np nf ns nt; read -r np nf ns nt <<<"$trx"
  # An aborted run (hang limit, test host crash, "Test Run Aborted", missing TRX) is an error in EVERY run, the mandatory
  # run included, and shows in the table row: the hanging test never reaches the TRX counters, so the row would look green.
  local abgebrochen=0
  if grep -q -E "^\s*Test Run Aborted" "$log" || [ "$nt" -ne "$PROJEKTE" ]; then abgebrochen=1; fi
  if [ "$abgebrochen" -eq 1 ]; then
    # all tests running at the abort (the block ends at the first empty line)
    sed -n '/The test running when/,/^\s*$/p' "$log" | head -40
    grep -E "hang timeout|inactivity time|Test Run Aborted" "$log" | head -5
    [ "$nt" -eq "$PROJEKTE" ] || echo "  Ergebnisse für $nt von $PROJEKTE Testprojekten"
    fehler "$name abgebrochen (Hang-Limit, Testhost-Absturz oder fehlende Ergebnisse)"
    [ "$nf" -ge 1 ] || nf=1   # never an all-green row for an aborted run
  elif [ "$soll" -eq 1 ]; then
    [ "$rc" -ne 0 ] || fehler "$name lief grün – Originaldaten-Tests laufen ohne Daten still leer"
  else
    [ "$rc" -eq 0 ] || { grep -E -A1 "^\s*Failed .*\[[^]]*\]$" "$log" | head -30; fehler "$name"; }
  fi
  local marke=""; [ "$abgebrochen" -eq 1 ] && marke=" – **abgebrochen**"
  ZEILEN_TAB+=("| $name$marke | $np | $nf | $ns |")
}
# Name of a CI part in the table row and in the log.
MIT_NAME="Mit Originaldaten (TR_REQUIRE_GAMEDATA=1)"
[ -n "$TEIL" ] && [ "$RUN_MIT" -eq 1 ] && MIT_NAME="Mit Originaldaten, Teil $TEIL von $TEILE_ANZAHL (TR_REQUIRE_GAMEDATA=1)"
if [ "$RUN_MIT" -eq 1 ]; then
  if [ "$DATA" -eq 1 ]; then
    lauf mit "$MIT_NAME" 0 TR_REQUIRE_GAMEDATA=1
    [ -n "${TR_TESTLISTE:-}" ] && python3 tools/ci-teile.py liste "$LOG/trx-mit" >"$TR_TESTLISTE"
  elif [ -n "$TEIL" ]; then
    # CI part without the original files: nothing to run, the check of the parts then says "not checked"
    echo "Originaldaten fehlen – Teil $TEIL nicht geprüft"
    [ -n "${TR_TESTLISTE:-}" ] && echo "#ohne-daten" >"$TR_TESTLISTE"
  fi
fi
FILTER=()
if [ "$RUN_OHNE" -eq 1 ] && { [ "$QUICK" -eq 0 ] || [ "$DATA" -eq 0 ] || [ "$TEIL" = "ohne-daten" ]; }; then
  lauf ohne "Ohne Originaldaten (TR_SKIP_GAMEDATA=1)" 0 TR_SKIP_GAMEDATA=1 TRADERS_GAMEDATA="$LOG/keine-originaldaten"
fi
if [ "$RUN_OHNE" -eq 1 ] && [ "$QUICK" -eq 0 ]; then
  lauf pflicht "Pflichtlauf ohne Daten (muss scheitern)" 1 TR_REQUIRE_GAMEDATA=1 TRADERS_GAMEDATA="$LOG/keine-originaldaten"
  # the mandatory run enumerates every test row (also those that need original data and fail there): the expected list of
  # the exactly-once check of the CI parts
  [ -n "${TR_TESTLISTE:-}" ] && python3 tools/ci-teile.py liste "$LOG/trx-pflicht" >"$TR_TESTLISTE"
  schritt "Marker: kein Originaldaten-Test kommt ohne Daten aus (Pflichtlauf gegen Lauf ohne Daten)"
  python3 - "$LOG/trx-ohne" "$LOG/trx-pflicht" <<'PY' || fehler "Unnötig markierte Originaldaten-Tests – [GameDataFact]/[GameDataTheory] durch [Fact]/[Theory] ersetzen"
import glob, sys, xml.etree.ElementTree as ET

def passed(folder):
    # Test method -> passed at least once (theory rows "Method(args)" count for their method).
    files = glob.glob(folder + "/*.trx")
    if not files:
        sys.exit(f"keine TRX-Ergebnisse in {folder}")
    result = {}
    for f in files:
        for e in ET.parse(f).iter():
            if e.tag.endswith("UnitTestResult"):
                method = e.get("testName").split("(")[0]
                result[method] = result.get(method, False) or e.get("outcome") == "Passed"
    return result

without, mandatory = passed(sys.argv[1]), passed(sys.argv[2])
needless = sorted(m for m, ok in mandatory.items() if ok and not without.get(m, False))
for m in needless:
    print(f"  bestanden ohne Daten, im Lauf ohne Daten aber übersprungen: {m}")
sys.exit(1 if needless else 0)
PY
fi

echo
python3 tools/markerbericht.py
echo
echo "### Tests zum Head \`$(git rev-parse --short HEAD)\`$( [ -n "$(git status --porcelain)" ] && echo ' (mit lokalen Änderungen)')"
echo
echo "| Lauf | bestanden | fehlgeschlagen | übersprungen |"
echo "|---|---:|---:|---:|"
printf '%s\n' "${ZEILEN_TAB[@]}"
echo
echo "dotnet $(dotnet --version)$( [ "$DATA" -eq 1 ] || echo ' · **Originaldaten nicht geprüft**')"
echo
[ "$STATUS" -eq 0 ] && echo "Ergebnis: grün" || echo "Ergebnis: ROT – Protokolle in $LOG"
exit "$STATUS"
