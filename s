#!/usr/bin/env bash
set -u
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -P)" || exit 1
LIBS="tl tl.motion tl.target tl.unity.ui sv grid-influence sa bond py inp humanoid-clips needle-cs"
OUT="${STUDIO_LOG_DIR:-$ROOT/Logs/s}"

ok() { printf 'ok  %s\n' "$*"; }
bad() { printf '!   %s\n' "$*"; }

want_version() { sed -n 's/\r$//; s/^m_EditorVersion: //p' "$ROOT/ProjectSettings/ProjectVersion.txt"; }
want_changeset() { sed -n 's/\r$//; s/^m_EditorVersionWithRevision: .*(\(.*\))/\1/p' "$ROOT/ProjectSettings/ProjectVersion.txt"; }

windows() { [[ "$OSTYPE" = msys* || "$OSTYPE" = cygwin* ]]; }

project_relative_path() {
  if windows; then
    (cd "$ROOT" && cygpath -au "$1")
  elif [[ "$1" = /* ]]; then
    printf '%s\n' "$1"
  else
    printf '%s/%s\n' "$ROOT" "$1"
  fi
}

OUT=$(project_relative_path "$OUT") || exit 1
export TL_ROOT="$ROOT/libs/tl" TL_UNITY_ROOT="$ROOT/libs/tl"

editor_in() {
  local path=$1 exe
  [ -n "$path" ] || return 1
  if windows; then path=$(cygpath -au "$path") || return 1; fi
  for exe in "$path" "$path/Editor/Unity" "$path/Editor/Unity.exe" "$path/Contents/MacOS/Unity" "$path/Unity.app/Contents/MacOS/Unity"; do
    if [ -f "$exe" ] && [ -x "$exe" ]; then printf '%s\n' "$exe"; return 0; fi
  done
  return 1
}

find_editor() {
  if [ -n "${UNITY:-}" ]; then editor_in "$UNITY"; return; fi
  local want registered base
  want=$(want_version)
  if command -v unity > /dev/null 2>&1; then
    registered=$(unity --no-banner editors path "$want" --format human 2>/dev/null) &&
      editor_in "${registered%$'\r'}" && return
  fi
  for base in "$HOME/Unity/Hub/Editor" "/c/Program Files/Unity/Hub/Editor" "/Applications/Unity/Hub/Editor"; do
    editor_in "$base/$want" && return
  done
  return 1
}

editor_example() {
  printf '      Git Bash example: UNITY="D:/Unity/Editors/%s/Editor/Unity.exe" ./s %s\n' "$(want_version)" "$1" >&2
}

editor() {
  find_editor && return 0
  if [ -n "${UNITY:-}" ]; then
    bad "UNITY does not point to a runnable Editor: $UNITY" >&2
  else
    bad "Could not find Unity $(want_version). Run ./s g to install it, or set UNITY to the Editor path." >&2
  fi
  editor_example o
  return 1
}

need_editor() {
  if find_editor > /dev/null; then ok "Unity $(want_version) is installed"; return 0; fi
  if [ -n "${UNITY:-}" ]; then editor >/dev/null; return 1; fi
  local want changeset; want=$(want_version); changeset=$(want_changeset)
  if ! command -v unity > /dev/null 2>&1; then
    bad "Unity $want is not installed, and neither is the Unity command line tool. Install the tool, open a new terminal, then run ./s g again:"
    echo "      Linux or macOS:      curl -fsSL https://unity.com/install.sh | bash"
    echo "      Windows PowerShell:  irm https://unity.com/install.ps1 | iex"
    return 1
  fi
  echo "Installing Unity $want. Unity may ask you to accept the Editor Software Terms."
  unity install "$want" --changeset "$changeset" || { bad "Unity did not install. Try: unity install $want --changeset $changeset"; return 1; }
  find_editor > /dev/null || { bad "Could not find the installed Unity $want. Set UNITY to the Editor path."; editor_example g; return 1; }
  ok "Unity $want is installed"
}

license_guidance() {
  echo "In Unity Hub, sign in and activate your Unity license. Then run ./s g again."
}

check_license() {
  local result code
  if command -v unity > /dev/null 2>&1; then
    result=$(unity --no-banner license status --format json 2>&1)
    code=$?
    if [[ "$result" = *LICENSE_NOT_ACTIVE* ]] || grep -qi 'no active licen[cs]e' <<< "$result"; then
      if unity --no-banner license server status --format json >/dev/null 2>&1; then return 0; fi
      bad "Unity has no active license."
      license_guidance
      return 1
    fi
    [ "$code" = 0 ] && return 0
  fi
  echo "Could not verify the Unity license from the command line. Check the active license in Unity Hub."
}

check_access() {
  local failed=0 url
  while read -r _ url; do
    if ! GIT_TERMINAL_PROMPT=0 git ls-remote "$url" HEAD > /dev/null 2>&1; then
      bad "cannot read $url"
      failed=1
    fi
  done < <(git -C "$ROOT" config -f .gitmodules --get-regexp '^submodule\..*\.url$')
  if [ "$failed" = 1 ]; then
    echo "      Some libraries are private. Ask the owner for access, then log git in: gh auth login && gh auth setup-git"
    return 1
  fi
  ok "every library is readable"
}

init() {
  git -C "$ROOT" submodule update --init || { bad "could not get the libraries"; return 1; }
  ok "libraries are in libs/: $LIBS"
}

library_edits() {
  local -a python=(python3)
  select_python
  "${python[@]}" "$ROOT/eng/library-edits.py" "$1"
}

status() {
  printf '%-15s %-9s %-22s %s\n' library commit branch changes
  for lib in $LIBS; do
    local d="$ROOT/libs/$lib"
    if [ ! -e "$d/.git" ]; then printf '%-15s %s\n' "$lib" "missing: run ./s i"; continue; fi
    local sha branch dirty behind main
    sha=$(git -C "$d" rev-parse --short HEAD)
    branch=$(git -C "$d" rev-parse --abbrev-ref HEAD)
    dirty=$(library_edits "$d") || return 1
    main=$(git -C "$d" symbolic-ref -q --short refs/remotes/origin/HEAD) || main="?"
    main=${main#origin/}
    behind=$(git -C "$d" rev-list --count "HEAD..origin/$main" 2>/dev/null || echo "?")
    printf '%-15s %-9s %-22s %s edited, %s behind %s\n' "$lib" "$sha" "$branch" "$dirty" "$behind" "$main"
  done
}

pins() {
  local entries entry mode expected path directory actual changes count=0
  git -C "$ROOT" diff --cached --quiet --ignore-submodules=none HEAD -- libs || {
    bad "Studio has staged library changes."
    return 1
  }
  entries=$(git -C "$ROOT" ls-tree -r HEAD -- libs) || return 1
  while IFS=$'\t' read -r entry path; do
    read -r mode _ expected <<< "$entry"
    [ "$mode" = 160000 ] || continue
    directory="$ROOT/$path"
    if [ -L "$directory" ] || [ -L "$directory/.git" ]; then bad "$path is linked."; return 1; fi
    if [ ! -e "$directory/.git" ]; then bad "$path is missing. Run ./s i."; return 1; fi
    actual=$(git -C "$directory" rev-parse --verify HEAD) || return 1
    if [ "$actual" != "$expected" ]; then bad "$path is at $actual, expected $expected."; return 1; fi
    changes=$(library_edits "$directory") || return 1
    if [ "$changes" != 0 ]; then bad "$path has local changes."; return 1; fi
    ok "$path $actual"
    count=$((count + 1))
  done <<< "$entries"
  if [ "$count" = 0 ]; then bad "Studio has no pinned libraries."; return 1; fi
}

update() {
  local lib d top head branch dirty before after
  for lib in $LIBS; do
    d="$ROOT/libs/$lib"
    [ -e "$d/.git" ] &&
      top=$(git -C "$d" rev-parse --show-toplevel 2>/dev/null) &&
      top=$(cd "$top" && pwd -P) &&
      [ "$top" = "$d" ] || {
        bad "Libraries are missing. Run ./s i first."
        return 1
      }
    dirty=$(git -C "$d" status --porcelain --untracked-files=all --ignore-submodules=none) || return 1
    if [ -n "$dirty" ]; then bad "$lib: has edits, left as it is"; return 1; fi
  done

  for lib in $LIBS; do
    d="$ROOT/libs/$lib"
    head=$(git -C "$d" ls-remote --symref origin HEAD) || { bad "$lib: could not read origin HEAD"; return 1; }
    branch=$(awk '$1 == "ref:" && $3 == "HEAD" && sub(/^refs\/heads\//, "", $2) {print $2}' <<< "$head")
    [ -n "$branch" ] || { bad "$lib: origin has no default branch"; return 1; }
    git -C "$d" fetch -q origin "refs/heads/$branch:refs/remotes/origin/$branch" || { bad "$lib: fetch failed"; return 1; }
    git -C "$d" remote set-head origin "$branch" || return 1
    before=$(git -C "$d" rev-parse --short HEAD) || return 1
    git -C "$d" checkout -q --detach "refs/remotes/origin/$branch" || { bad "$lib: checkout failed"; return 1; }
    after=$(git -C "$d" rev-parse --short HEAD) || return 1
    if [ "$before" = "$after" ]; then ok "$lib $after"; else ok "$lib $before -> $after"; fi
  done
  echo "Now run ./s t. When it is green, commit: git add libs && git commit -m 'Update library pins'"
}

project_is_open() {
  if windows; then
    local native_root
    native_root=$(cygpath -aw "$ROOT") || return 2
    STUDIO_PROJECT_PATH="$native_root" MSYS2_ARG_CONV_EXCL='*' powershell.exe -NoProfile -NonInteractive -Command '
      try {
        $editors = Get-CimInstance Win32_Process -Filter "Name = `"Unity.exe`"" -ErrorAction Stop
        foreach ($editor in $editors) {
          $match = [regex]::Match($editor.CommandLine + "", "(?i)(?:^|\s)-projectPath\s+(?:`"([^`"]+)`"|(\S+))")
          if ($match.Success) {
            $path = $match.Groups[1].Value + $match.Groups[2].Value
            if ([IO.Path]::IsPathRooted($path)) {
              $fullPath = [IO.Path]::GetFullPath($path).TrimEnd([char]92, [char]47)
              if ($fullPath -ieq $env:STUDIO_PROJECT_PATH) { exit 0 }
              continue
            }
          }
          if ([IO.File]::Exists([IO.Path]::Combine($env:STUDIO_PROJECT_PATH, "Temp", "UnityLockfile"))) { exit 0 }
        }
        exit 1
      } catch { exit 2 }
    '
    return
  fi

  if [[ "$OSTYPE" != linux* ]]; then [ -f "$ROOT/Temp/UnityLockfile" ]; return; fi
  local exe process path arg
  for process in /proc/[0-9]*; do
    exe=$(readlink "$process/exe" 2>/dev/null) || continue
    [ "${exe##*/}" = Unity ] || continue
    path=""
    while IFS= read -r -d '' arg; do
      if [ "$arg" = -projectPath ]; then IFS= read -r -d '' path; break; fi
    done 2>/dev/null < "$process/cmdline"
    if [[ "$path" != /* ]]; then path="$process/cwd/$path"; fi
    [ "$(cd "$path" 2>/dev/null && pwd -P)" = "$ROOT" ] && return 0
  done
  return 1
}

take_unity_lock() {
  mkdir -p "$(dirname "$1")" || return 1
  if ! mkdir "$1" 2>/dev/null; then
    bad "Could not take the Unity lock at $1. Check for active Studio commands and Unity processes before removing a stale lock."
    return 1
  fi
}

exit_batch() {
  local code=$1
  trap '' HUP INT TERM
  if [ -n "$unity_pid" ]; then
    kill -TERM "$unity_pid" 2>/dev/null
    wait "$unity_pid"
  fi
  exit "$code"
}

with_batch_editor() {
  local exe code
  unity_lock=$(project_relative_path "${STUDIO_UNITY_LOCK:-$ROOT/Logs/s/unity.lock}") || return 1
  unity_pid=""
  exe=$(editor) || return 1
  take_unity_lock "$unity_lock" || return 1
  trap 'rmdir "$unity_lock"' EXIT
  trap 'exit_batch 129' HUP
  trap 'exit_batch 130' INT
  trap 'exit_batch 143' TERM
  run_batch_editor "$exe" "$@"
  code=$?
  trap '' HUP INT TERM
  trap - EXIT
  rmdir "$unity_lock" || code=1
  trap - HUP INT TERM
  return "$code"
}

run_batch_editor() {
  local exe=$1 status
  shift
  project_is_open
  status=$?
  if [ "$status" = 0 ]; then
    bad "Close this Studio project in Unity before running this command."
    return 1
  elif [ "$status" != 1 ]; then
    bad "Could not check whether this Studio project is open in Unity."
    return 1
  fi
  mkdir -p "$OUT" || return 1
  OUT=$(cd "$OUT" && pwd -P) || return 1
  "$@" "$exe"
}

batch() {
  local exe=$1 code; shift
  local -a cmd=("$exe") device=(-nographics)
  if [ "${1:-}" = --graphics ] || [ "${1:-}" = --preview ]; then
    if windows && [ "$1" = --preview ]; then device=(-force-vulkan)
    elif windows; then device=(-force-d3d11)
    elif [ "$(uname -s)" = Linux ]; then device=(-force-vulkan)
    else device=()
    fi
    shift
  fi
  if [ -n "${STUDIO_UNITY_TIMEOUT:-}" ]; then
    cmd=(timeout --kill-after=30s "$STUDIO_UNITY_TIMEOUT" "$exe")
  fi
  "${cmd[@]}" -batchmode "${device[@]}" -projectPath "$ROOT" "$@" &
  unity_pid=$!
  wait "$unity_pid"
  code=$?
  unity_pid=""
  return "$code"
}

sample_list() {
  awk '
    function value(line) { sub(/^[^:]*:[[:space:]]*"/, "", line); sub(/".*$/, "", line); return line }
    /^[[:space:]]*"samples"[[:space:]]*:/ { inside = ($0 !~ /\]/); next }
    !inside && top == "" && /^[[:space:]]*"displayName"[[:space:]]*:/ { top = value($0) }
    inside && /^[[:space:]]*"displayName"[[:space:]]*:/ { name = value($0) }
    inside && /^[[:space:]]*"path"[[:space:]]*:/ { path = value($0) }
    inside && /^[[:space:]]*}/ { if (name != "" && path != "") samples[++count] = name "\t" path; name = ""; path = "" }
    inside && /^[[:space:]]*\]/ { inside = 0 }
    END { if (top != "") { print top; for (i = 1; i <= count; i++) print samples[i] } }
  ' "$1"
}

sample_code_files() {
  find "$1" -type f \( -iname '*.cs' -o -iname '*.asmdef' -o -iname '*.asmref' \) -print0
}

check_sample_copy() (
  set -o pipefail
  local copy=$1 source=$2 resolved links file relative failed=0
  resolved=$(cd "$copy" && pwd -P) || return 1
  links=$(find "$copy" -type l -print -quit) || return 1
  if [[ "$resolved" != "$copy" || "$resolved" != "$ROOT/Assets/Samples/"* || -n "$links" ]]; then
    bad "Imported sample contains a linked path: ${copy#"$ROOT"/}"
    return 1
  fi
  if [ -n "$source" ]; then
    if [ ! -d "$source" ]; then
      bad "Package sample directory is missing: ${source#"$ROOT"/}"
      return 1
    fi
    sample_code_files "$source" | (
      while IFS= read -r -d '' file; do
        relative=${file#"$source"/}
        if ! cmp -s "$file" "$copy/$relative"; then
          bad "Missing or differing sample code: ${copy#"$ROOT"/}/$relative (package: ${file#"$ROOT"/})"
          failed=1
        fi
      done
      exit "$failed"
    ) || failed=1
  fi
  sample_code_files "$copy" | (
    while IFS= read -r -d '' file; do
      relative=${file#"$copy"/}
      if [ -n "$source" ] && [ -f "$source/$relative" ]; then continue; fi
      bad "Sample code has no matching package file: ${file#"$ROOT"/}"
      failed=1
    done
    exit "$failed"
  ) || failed=1
  exit "$failed"
)

check_sample_sources() {
  local packages package records top name path source copy failed=0
  packages=$(sed -n 's/^ *"[^"]*": *"file:\.\.\/\(libs\/[^"]*\)".*/\1/p' "$ROOT/Packages/manifest.json") || return 1
  while IFS= read -r package; do
    [ -n "$package" ] || continue
    [ -f "$ROOT/$package/package.json" ] || continue
    records=$(sample_list "$ROOT/$package/package.json") || return 1
    top=${records%%$'\n'*}
    [ -n "$top" ] || continue
    for copy in "$ROOT/Assets/Samples/$top"/*/*; do
      [ -d "$copy" ] || continue
      source=""
      while IFS=$'\t' read -r name path; do
        if [ -n "$path" ] && [ "$name" = "${copy##*/}" ]; then
          source="$ROOT/$package/$path"
          break
        fi
      done <<< "${records#*$'\n'}"
      check_sample_copy "$copy" "$source" || failed=1
    done
  done <<< "$packages"
  if [ "$failed" = 0 ]; then
    ok "imported sample code matches its packages"
  else
    bad "Preserve your edits and reconcile the listed files with the package, or back up the sample and use Studio > Demos > Reset Sample. See README.md."
    return 1
  fi
}

compile() { with_batch_editor compile_batch; }

check_batch_log() {
  local code=$1 log=$2 phase=$3 errors warnings
  if [ ! -s "$log" ]; then bad "$phase: missing Unity log (exit $code, expected $log)"; return 1; fi
  errors=$(grep -icE 'error (CS|BC)[0-9]+|scripts have compiler errors|aborting batchmode due to failure|no valid Unity Editor license' "$log")
  warnings=$(grep -E '(libs|Assets|(^|[[:space:]/\\])Packages[/\\]com\.iafahim\.(studio\.editor|py\.timeline))[/\\].*warning [A-Z]+[0-9]+' "$log" | sort -u)
  if [ "$code" != 0 ] || [ "$errors" != 0 ]; then
    bad "$phase: exit $code, $errors error lines (log: $log)"
    grep -im 12 -E 'error (CS|BC)[0-9]+|scripts have compiler errors|aborting batchmode due to failure|no valid Unity Editor license' "$log"
    return 1
  fi
  if [ -n "$warnings" ]; then
    bad "$phase: $(wc -l <<< "$warnings" | tr -d ' ') warnings from Studio or its libraries (log: $log)"
    printf '%s\n' "$warnings"
    return 1
  fi
}

compile_scripts() {
  local exe=$1 log=$2 phase=$3
  local pass
  for pass in 1 2; do
    rm -f "$log" || return 1
    batch "$exe" -quit -executeMethod Studio.Editor.StudioDemos.ConfirmCompilation -logFile "$log"
    check_batch_log "$?" "$log" "$phase" || return 1
    if ! grep -Fq "STUDIO_COMPILE Loaded the Studio Editor assembly in Unity $(want_version)" "$log"; then
      bad "$phase: the pinned Editor did not confirm compilation (log: $log)"
      return 1
    fi
    if ! grep -Fq 'STUDIO_COMPILE Generated Timeline menu scripts.' "$log"; then return 0; fi
    if [ "$pass" = 1 ]; then
      log="${log%.log}-menus.log"
      phase="Compile generated Timeline menus"
    fi
  done
  bad "Timeline menu scripts changed on both compile passes (log: $log)"
  return 1
}

compile_batch() {
  local log="$OUT/compile.log" library="$ROOT/Library"
  if [ -L "$library" ] || { [ -d "$library" ] && [ "$(cd "$library" && pwd -P)" != "$library" ]; }; then
    bad "Cannot clear compile outputs through a linked Library: $library"
    return 1
  fi
  check_sample_sources || return 1
  echo "Compiling every assembly from scratch (a few minutes)."
  rm -rf "$library/Bee" "$library/ScriptAssemblies" || return 1
  rm -f "$log" || return 1
  compile_scripts "$1" "$log" "Compile" || return 1
  ok "compiles: 0 errors, 0 warnings (log: $log)"
}

tests() { with_batch_editor test_batch; }

timeline_menus_ready() {
  local assemblies="$ROOT/Library/ScriptAssemblies" menus="$ROOT/Assets/Tl Generated/Editor/TlMenus" stub
  [ -s "$assemblies/Studio.Editor.dll" ] && [ -s "$assemblies/Tl.Generated.Menus.Editor.dll" ] &&
    [ -s "$menus/Tl.Generated.Menus.Editor.asmdef" ] || return 1
  for stub in "$menus/"*_TlMenu.cs; do
    if [ -f "$stub" ] && [ -s "$stub" ]; then return 0; fi
  done
  return 1
}

test_batch() {
  local exe=$1 results
  check_sample_sources || return 1
  results=$(mktemp -d "$OUT/tests.XXXXXX") || return 1
  if ! timeline_menus_ready; then
    compile_scripts "$exe" "$results/prepare.log" "Prepare Timeline menus for tests" || return 1
    if ! timeline_menus_ready; then
      bad "Timeline menu outputs are missing after preparation (log directory: $results)"
      return 1
    fi
  fi
  run_tests "$exe" "$results"
}

select_python() {
  if windows; then
    if command -v python >/dev/null 2>&1; then python=(python)
    elif command -v py >/dev/null 2>&1; then python=(py -3)
    fi
  fi
}

run_tests() {
  local exe=$1 results=$2 require_showcase=${3:-0} failed=0 mode code xml log summary
  local -a python=(python3) platforms=(EditMode PlayMode) required=()
  case "${S_TEST_PLATFORM:-}" in
    "") ;;
    EditMode|PlayMode) platforms=("$S_TEST_PLATFORM") ;;
    *) bad "S_TEST_PLATFORM must be EditMode or PlayMode."; return 1 ;;
  esac
  select_python
  if ! command -v "${python[0]}" >/dev/null 2>&1; then
    bad "Python 3 is needed to validate Unity test results."
    return 1
  fi
  for mode in "${platforms[@]}"; do
    xml="$results/$mode.xml"
    log="$results/$mode.log"
    batch "$exe" -runTests -testPlatform "$mode" ${S_TEST_FILTER:+-testFilter "$S_TEST_FILTER"} -testResults "$xml" -logFile "$log"
    code=$?
    if [ "$mode" = EditMode ] && [ "$require_showcase" = 1 ]; then
      required=(
        Inp.UnityHost.Tests.StarterTests.StarterCreatesLinkedAssetsAndKeepsDesignerEdits
        Studio.MotionMatching.Tests.StudioWalkProgramTests.SeveralWholeCyclesPreserveTheCurrentStepsElapsedTime
        Studio.MotionMatching.Tests.StudioWalkProgramTests.ACorruptClockRecoversOnTheNextUpdate
        Studio.Editor.Tests.StudioPyDemoListTests.PyGrabAndPySurfacesAreListedUnderPyWithTheirCards
        Studio.Editor.Tests.StudioBondElementsListTests.SetUpAllDemosBuildsTheElementsPlaygroundAndTheWindowShowsItsCard
      )
    elif [ "$mode" = PlayMode ] && [ "$require_showcase" = 1 ]; then
      required=(
        Studio.Showcase.Tests.InputLabTests.AGamepadDrivesTheGeneratedActionsAndCombo
        Studio.Showcase.Tests.InputLabTests.BlockClearHoldAndMashReachTheLiveSession
        Studio.Showcase.Tests.InputLabTests.ShowComboDeliversToEverySquadMember
        Studio.Showcase.Tests.MotionMatchingPlaybackTests.TheMotionMatchingDemoPlaysEveryRequestedGait
        Studio.Showcase.Tests.StudioShowcaseTests.EveryLibraryRunsTogether
        Studio.Showcase.Tests.StudioShowcaseTests.ThePanelDrawsTheLiveNumbers
        Studio.Showcase.Tests.StudioPyGrabTests.TheBuiltSceneGrabsWithItsSettingsAsset
        Studio.Showcase.Tests.StudioPySurfacesTests.TheBuiltSceneRunsWithItsSettingsAsset
        Studio.Showcase.Tests.StudioBondElementsTests.TheBuiltPlaygroundSpreadsFireAndKeepsTheSoakedCrateWet
        Bond.Unity.Sv.Tl.Tests.PlayMode.BondTimelineUnitPlayModeTests.ARulePlaysTheDesignersTimelineInTheRealSceneAndRewindPutsItBack
        Bond.Unity.Sv.Tl.Tests.PlayMode.BondTimelineUnitPlayModeTests.DefaultLowHealthRuleStartsRetreatFromSvAndReentersOnce
      )
    fi
    if summary=$("${python[@]}" "$ROOT/eng/unity-test-results.py" "$xml" "${required[@]}"); then
      if check_batch_log "$code" "$log" "$mode"; then
        ok "$mode: $summary ($xml)"
      else
        printf '    %s (%s)\n' "$summary" "$xml"
        failed=1
      fi
    else
      bad "$mode: $summary (exit $code, log: $log, results: $xml)"
      failed=1
    fi
  done
  if [ "$failed" = 0 ] && [ "$require_showcase" = 1 ] && [ "${graphics_pass:-0}" = 1 ]; then
    local filter previous
    mkdir "$results/graphics" || return 1
    for mode in EditMode PlayMode; do
      previous="$results/$mode.xml"
      xml="$results/graphics/$mode.xml"
      log="$results/graphics/$mode.log"
      if ! filter=$("${python[@]}" "$ROOT/eng/unity-test-results.py" --graphics-filter "$previous"); then
        bad "Graphics $mode: $filter"
        return 1
      fi
      filter=${filter%$'\r'}
      batch "$exe" --graphics -runTests -testPlatform "$mode" -testFilter "$filter" -testResults "$xml" -logFile "$log"
      code=$?
      if summary=$("${python[@]}" "$ROOT/eng/unity-test-results.py" --verify-graphics "$previous" "$xml"); then
        if check_batch_log "$code" "$log" "Graphics $mode"; then
          ok "Graphics $mode: $summary ($xml)"
        else
          failed=1
        fi
      else
        bad "Graphics $mode: $summary (exit $code, log: $log, results: $xml)"
        failed=1
      fi
    done
  fi
  return $failed
}

ci() {
  local graphics_pass=0
  with_batch_editor ci_batch
}

graphics() {
  local graphics_pass=1
  if [ -n "${S_TEST_FILTER:-}${S_TEST_PLATFORM:-}" ]; then
    bad "The graphics gate requires both full test reports. Clear S_TEST_FILTER and S_TEST_PLATFORM."
    return 1
  fi
  with_batch_editor ci_batch
}

ci_batch() {
  OUT=$(mktemp -d "$OUT/ci.XXXXXX") || return 1
  printf 'Unity gate logs: %s\n' "$OUT"
  compile_batch "$1" || return 1
  local filtered=0
  [ -z "${S_TEST_FILTER:-}${S_TEST_PLATFORM:-}" ] || filtered=1
  if [ "$filtered" = 0 ] || [ "${STUDIO_CI_PREPARE_DEMOS:-0}" = 1 ]; then
    build_demos "$1" && check_sample_sources || return 1
    compile_scripts "$1" "$OUT/after-demos.log" "After demo generation" || return 1
    ok "generated demo scripts compiled"
  fi
  if [ "$filtered" = 1 ]; then
    run_tests "$1" "$OUT"
  else
    run_tests "$1" "$OUT" 1
  fi
}

demos() { with_batch_editor demos_batch; }

previews() { with_batch_editor previews_batch; }

previews_batch() {
  local log="$OUT/previews.log"
  check_license || return 1
  echo "Playing every demo scene and recording its preview (a few minutes)."
  batch "$1" --preview -executeMethod Studio.Editor.StudioPreviewRecorder.RecordAllThenQuit -logFile "$log"
  check_batch_log $? "$log" "Preview recording" || { grep -m 20 'STUDIO_PREVIEW Could not' "$log"; return 1; }
  ok "preview sheets and screenshots are in Logs/previews (log: $log)"
}

demos_batch() {
  check_license && check_sample_sources && build_demos "$1"
}

build_demos() {
  local exe=$1 phase method code log
  for phase in import build; do
    case "$phase" in
      import) method=ImportAllThenQuit ;;
      build) method=BuildAllThenQuit ;;
    esac
    log="$OUT/demos-$phase.log"
    rm -f "$log" || return 1
    batch "$exe" -quit -executeMethod "Studio.Editor.StudioDemos.$method" -logFile "$log"
    code=$?
    if [ -f "$log" ]; then sed -n 's/^.*STUDIO_DEMO /    /p' "$log"; fi
    if ! check_batch_log "$code" "$log" "Demo $phase"; then
      if grep -qiE 'no valid unity editor license|no valid licen[cs]e|licen[cs]e is not active' "$log" 2>/dev/null; then
        license_guidance
      fi
      return 1
    fi
    if ! grep -Fq "STUDIO_DEMO Completed $phase with 0 failures." "$log"; then
      bad "Demo $phase: Unity did not record completion (log: $log)"
      return 1
    fi
    ok "Demo $phase (log: $log)"
  done
}

open_editor() (
  local exe pid lock status
  lock=$(project_relative_path "${STUDIO_UNITY_LOCK:-$ROOT/Logs/s/unity.lock}") || return 1
  project_is_open
  status=$?
  if [ "$status" = 0 ]; then
    ok "In Unity, choose Studio > Demos > Showcase > Open."
    return 0
  elif [ "$status" != 1 ]; then
    bad "Could not check whether this Studio project is open in Unity."
    return 1
  fi
  exe=$(editor) || return 1
  take_unity_lock "$lock" || return 1
  trap 'rmdir "$lock"' EXIT
  mkdir -p "$OUT" || return 1
  (
    trap '' HUP
    trap 'rmdir "$lock"' EXIT
    "$exe" -projectPath "$ROOT" -executeMethod Studio.Editor.StudioShowcaseBuilder.OpenForPeople -logFile "$OUT/open.log"
  ) </dev/null > "$OUT/open-launch.log" 2>&1 &
  pid=$!
  trap - EXIT
  sleep 0.2
  if ! kill -0 "$pid" 2>/dev/null; then
    bad "Unity exited during launch. See Logs/s/open-launch.log and Logs/s/open.log."
    return 1
  fi
  ok "Unity launch requested (log: Logs/s/open.log)."
)

studio_sdk() {
  "$1" --list-sdks 2>/dev/null | sed -n 's/^\(10\.0\.4[0-9]*\) .*/\1/p' | sort -t. -k3 -n | tail -1
}

dotnet_ready() {
  export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
  local sdk
  sdk=$(studio_sdk dotnet)
  if [ -x "$HOME/.dotnet/dotnet" ] && { [ -z "$sdk" ] || [ "${sdk##*.}" -lt 404 ]; }; then
    export DOTNET_ROOT="$HOME/.dotnet" PATH="$HOME/.dotnet:$PATH"
    sdk=$(studio_sdk dotnet)
  fi
  if [ -z "$sdk" ] || [ "${sdk##*.}" -lt 404 ]; then
    bad ".NET SDK 10.0.404 or a later 10.0.4xx is needed (needle-cs refuses the runtime older SDKs bring). Install it, then run ./s n again:"
    echo "      curl -fsSL https://dot.net/v1/dotnet-install.sh | bash -s -- --version 10.0.404"
    return 1
  fi
  ok ".NET SDK $sdk"
}

net_counts() {
  cat "$@" 2>/dev/null | awk '
    {
      for (i = 1; i < NF; i++) {
        key = tolower($i)
        if (key == "passed:" || key == "succeeded:") passed += $(i + 1)
        if (key == "failed:") failed += $(i + 1)
        if (key == "skipped:") skipped += $(i + 1)
      }
    }
    END {printf "%d passed, %d failed, %d skipped", passed, failed, skipped}
  '
}

sa_results() {
  local log=$1 step status seconds extra
  while read -r step status seconds extra; do
    [[ "$step" = dotnet-* && "$status" =~ ^(pass|FAIL)$ && "$seconds" =~ ^[0-9]+s$ && -z "$extra" ]] || continue
    cat "$ROOT/libs/sa/artifacts/verify/$step.log"
  done < "$log"
  sed -n '/^Test run summary:/,/^[[:space:]]*skipped:/p' "$log"
}

net_step() {
  local name=$1 dir=$2; shift 2
  local log="$OUT/net-$name.log" started=$SECONDS
  echo "    $name: running"
  (cd "$ROOT/libs/$dir" && "$@") > "$log" 2>&1
  local code=$? secs=$((SECONDS - started)) counts
  if [ "$name" = sa ]; then
    counts=$(net_counts <(sa_results "$log"))
  else
    counts=$(net_counts "$log")
  fi
  if [ "$code" = 0 ]; then ok "$name: $counts, ${secs} s"; return; fi
  bad "$name: failed after ${secs} s, $counts (log: Logs/s/net-$name.log)"
  grep -v '^\s*$' "$log" | tail -1 | cut -c1-300 | sed 's/^/      /'
  NET_FAILED=1
}

net_together() {
  local log="$OUT/net-together.log" line parity
  (cd "$ROOT/libs/bond" && dotnet test tests/Bond.Integration.Tests -c Release --no-build --nologo \
    --filter "FullyQualifiedName~SynergyFrameTests|FullyQualifiedName~UnitySmokeParityTests" --logger "console;verbosity=detailed") > "$log" 2>&1
  local code=$?
  line=$(grep -m1 -o 'synergy units=.*' "$log")
  parity=$(grep -c 'Passed .*TheSvPlaygroundSmokeScriptPrintsTheUnityEditorsLineInPlainDotNet' "$log")
  if [ "$code" != 0 ] || [ -z "$line" ]; then bad "the libraries together: failed (log: Logs/s/net-together.log)"; return 1; fi
  ok "the libraries in one frame: ${line#synergy }"
  [ "$parity" -ge 1 ] && ok "plain .NET prints the Unity Editor's BOND_SV_SMOKE line"
}

bond_lock() {
  local name url pin head bad=0
  if [ ! -f "$ROOT/libs/bond/eng/siblings.lock" ]; then
    bad "Could not check bond's sibling pins. Run ./s i first."
    return 1
  fi
  while read -r name url pin; do
    case "$name" in ''|'#'*) continue ;; esac
    head=$(git -C "$ROOT/libs/$name" rev-parse HEAD 2>/dev/null)
    if [ "$head" != "$pin" ]; then bad "bond's eng/siblings.lock pins $name ${pin:0:7}, studio has ${head:0:7}"; bad=1; fi
  done < "$ROOT/libs/bond/eng/siblings.lock"
  [ "$bad" = 0 ] && ok "bond's sibling pins are studio's pins"
  return $bad
}

needle_reference() {
  local venv=$1 venv_python
  local -a python=(python3)
  select_python
  bash tools/fetch.sh && "${python[@]}" -m venv "$venv" || return 1
  venv_python="$venv/bin/python"
  if [ -x "$venv/Scripts/python.exe" ]; then venv_python="$venv/Scripts/python.exe"; fi
  "$venv_python" -m pip install -q numpy sentencepiece soxr onnxruntime &&
    "$venv_python" tools/golden.py 40 &&
    "$venv_python" tools/golden_confidence.py &&
    "$venv_python" tools/golden_whistle.py &&
    "$venv_python" tools/golden_tts.py
}

check() (
  cd "$ROOT" || return 1
  local -a python=(python3)
  select_python
  "${python[@]}" eng/check-docs.py || return 1
  "${python[@]}" eng/audit-unity-packages.py --check-reviewed eng/unity-package-review.txt --libraries $LIBS || return 1
  local lib
  for lib in tl sv grid-influence sa bond needle-cs; do
    echo "Checking libs/$lib against its Unity sources"
    (cd "libs/$lib" && bash tools/sync-unity.sh --check) || return 1
  done
  bash libs/sv/eng/tl-plain-sync.sh check
)

net() {
  check || return 1
  dotnet_ready || return 1
  mkdir -p "$OUT"
  local lib edits
  for lib in $LIBS; do
    edits=$(library_edits "$ROOT/libs/$lib") || return 1
    [ "$edits" = 0 ] || bad "$lib has edits: they are tested too"
  done
  echo "Standalone .NET checks at the commits Studio pins (about 30 minutes)."
  NET_FAILED=0
  net_step tl tl sh -c 'dotnet build tl.slnx -c Release -m:1 -p:NuGetAudit=false -warnaserror && dotnet test tl.slnx -c Release --no-build -p:NuGetAudit=false'
  net_step sv sv bash eng/v3-verify.sh
  net_step grid-influence grid-influence sh -c 'dotnet build Gi.slnx -c Release -m:1 -warnaserror && dotnet test Gi.slnx -c Release --no-build'
  net_step sa sa bash scripts/verify-sa.sh --no-unity
  net_step py py sh -c 'dotnet build py.slnx -c Release && dotnet test py.slnx -c Release --no-build && dotnet test tests/Py.Tests -c Release -p:PyNetStandard=true'
  net_step inp inp sh -c 'dotnet build inp.slnx -c Release -warnaserror -p:NuGetAudit=false && dotnet test inp.slnx -c Release --no-build && dotnet run --project samples/Standalone -c Release --no-build && dotnet run --project samples/Studio -c Release -p:NuGetAudit=false'
  if [ ! -f "$ROOT/libs/needle-cs/ref/golden/whistle/test/meta.json" ] || [ ! -f "$ROOT/libs/needle-cs/ref/golden/golden.json" ] ||
    [ ! -f "$ROOT/libs/needle-cs/ref/golden/tts/golden.json" ]; then
    echo "    needle-cs makes its reference answers once with Python (15-25 minutes)"
    net_step needle-cs-ref needle-cs needle_reference "$OUT/needle-venv"
  fi
  net_step needle-cs needle-cs sh -c 'bash tools/fetch.sh && dotnet test tests/Needle.Tests -c Release'
  net_step bond bond env BOND_SIBLINGS=any bash eng/bond-verify.sh integration
  net_step binding .. dotnet test eng/Binding.Tests -c Release -m:1 -p:NuGetAudit=false --nologo
  net_together || NET_FAILED=1
  bond_lock || NET_FAILED=1
  if [ "$NET_FAILED" = 0 ]; then
    ok "Standalone .NET checks passed for the libraries with .NET targets. For Unity packages and scenes, use ./s t."
  else
    bad "See the lines marked ! above (logs: Logs/s/net-*.log)."
    return 1
  fi
}

go() {
  check_access && init && need_editor && demos && open_editor
}

menu() {
  cat <<'EOF'
studio: every library in one Unity project

  g  go       everything: libraries, Unity, demos, then open the showcase
  i  init     get the libraries (after cloning)
  d  demos    import missing samples and build demos for the first time
  p  previews record the looping preview of each demo (STUDIO_PREVIEW_ONLY=name,name for some)
  o  open     open Unity on the showcase scene
  s  status   which commit each library is on
  u  update   move each library to its latest default branch commit
  c  compile  compile everything, count errors and warnings
  t  test     run every library's tests together
      ci      compile and test under one Unity lock
      graphics  run ci, then require every graphics skip to pass with a graphics device
      check   validate the local packages and shared sources offline
      pins    verify libraries match the committed pins
  n  net      run standalone checks for libraries with .NET targets
  q  Quit
EOF
  local key code
  while printf '\nkey: ' && IFS= read -r key; do
    [ -n "$key" ] || continue
    run "$key"
    code=$?
    [ "$code" = 64 ] || return "$code"
  done
}

run() {
  local key; key=$(printf '%s' "${1:-}" | tr '[:upper:]' '[:lower:]')
  case "$key" in
    g|go|og|start|setup|set|all) go ;;
    i|in|ini|init|int|nit) init ;;
    d|de|dem|demo|demos|deom|dmeo|demso) demos ;;
    p|pr|pre|preview|previews) previews ;;
    o|op|ope|open|opne|oepn) open_editor ;;
    s|st|sta|stat|status|staus|stauts|satus) status ;;
    u|up|upd|update|udpate|upate|updte) update ;;
    c|co|com|compile|comile|compiel|complie) compile ;;
    t|te|tes|test|tests|tset|tets) tests ;;
    ci) ci ;;
    graphics) graphics ;;
    pins) pins ;;
    check) check ;;
    n|ne|net|dotnet|nte|.net) net ;;
    q|quit) return 0 ;;
    *) bad "unknown key '$1'"; return 64 ;;
  esac
}

if [ -n "${1:-}" ]; then run "$1"; else menu; fi
