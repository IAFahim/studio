#!/usr/bin/env bash
set -u
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
LIBS="tl tl.unity tl.unity.ui sv grid-influence sa-motion com.sa.unity bond"
OUT="$ROOT/Logs/s"

ok() { printf 'ok  %s\n' "$*"; }
bad() { printf '!   %s\n' "$*"; }

editor() {
  if [ -n "${UNITY:-}" ]; then echo "$UNITY"; return; fi
  local want; want=$(sed -n 's/^m_EditorVersion: //p' "$ROOT/ProjectSettings/ProjectVersion.txt")
  for base in "$HOME/Unity/Hub/Editor" "/c/Program Files/Unity/Hub/Editor" "/Applications/Unity/Hub/Editor"; do
    for exe in "$base/$want/Editor/Unity" "$base/$want/Editor/Unity.exe" "$base/$want/Unity.app/Contents/MacOS/Unity"; do
      [ -x "$exe" ] && { echo "$exe"; return; }
    done
  done
  bad "Unity $want is not installed. Install it with Unity Hub, or set UNITY to the editor path."
  exit 1
}

init() {
  git -C "$ROOT" submodule update --init
  ok "libraries are in libs/: $LIBS"
}

status() {
  printf '%-15s %-9s %-22s %s\n' library commit branch changes
  for lib in $LIBS; do
    local d="$ROOT/libs/$lib"
    if [ ! -e "$d/.git" ]; then printf '%-15s %s\n' "$lib" "missing: run ./s i"; continue; fi
    local sha branch dirty behind
    sha=$(git -C "$d" rev-parse --short HEAD)
    branch=$(git -C "$d" rev-parse --abbrev-ref HEAD)
    dirty=$(git -C "$d" status --porcelain | wc -l | tr -d ' ')
    behind=$(git -C "$d" rev-list --count HEAD..origin/main 2>/dev/null || echo "?")
    printf '%-15s %-9s %-22s %s edited, %s behind main\n' "$lib" "$sha" "$branch" "$dirty" "$behind"
  done
}

update() {
  for lib in $LIBS; do
    local d="$ROOT/libs/$lib"
    git -C "$d" fetch -q origin main || { bad "$lib: fetch failed"; continue; }
    if [ -n "$(git -C "$d" status --porcelain)" ]; then bad "$lib: has edits, left as it is"; continue; fi
    local before after
    before=$(git -C "$d" rev-parse --short HEAD)
    git -C "$d" checkout -q --detach origin/main
    after=$(git -C "$d" rev-parse --short HEAD)
    if [ "$before" = "$after" ]; then ok "$lib $after"; else ok "$lib $before -> $after"; fi
  done
  echo "Now run ./s t. When it is green, commit: git add libs && git commit -m 'Move libraries to main'"
}

batch() {
  mkdir -p "$OUT"
  "$(editor)" -batchmode -nographics "$@"
}

compile() {
  batch -quit -projectPath "$ROOT" -logFile "$OUT/compile.log"
  local code=$? errors warnings
  errors=$(grep -c 'error CS' "$OUT/compile.log")
  warnings=$(grep -h 'warning [A-Z]*[0-9]*' "$OUT/compile.log" | grep -c 'libs/\|Assets/')
  if [ "$code" = 0 ] && [ "$errors" = 0 ]; then ok "compiles: 0 errors, $warnings warnings (log: Logs/s/compile.log)"; else bad "compile failed: $errors errors, exit $code (log: Logs/s/compile.log)"; return 1; fi
}

tests() {
  local failed=0
  for mode in EditMode PlayMode; do
    batch -projectPath "$ROOT" -runTests -testPlatform "$mode" -testResults "$OUT/$mode.xml" -logFile "$OUT/$mode.log"
    local line
    line=$(grep -o '<test-run [^>]*' "$OUT/$mode.xml" 2>/dev/null | head -1)
    if [ -z "$line" ]; then bad "$mode: no results (log: Logs/s/$mode.log)"; failed=1; continue; fi
    local total passed fails skipped
    total=$(echo "$line" | sed -n 's/.* total="\([0-9]*\)".*/\1/p')
    passed=$(echo "$line" | sed -n 's/.* passed="\([0-9]*\)".*/\1/p')
    fails=$(echo "$line" | sed -n 's/.* failed="\([0-9]*\)".*/\1/p')
    skipped=$(echo "$line" | sed -n 's/.* skipped="\([0-9]*\)".*/\1/p')
    if [ "$fails" = 0 ]; then ok "$mode: $passed of $total passed, $skipped skipped"; else bad "$mode: $fails of $total failed (Logs/s/$mode.xml)"; failed=1; fi
  done
  return $failed
}

demos() {
  batch -quit -projectPath "$ROOT" -executeMethod Studio.Editor.StudioDemos.ImportAllThenQuit -logFile "$OUT/demos-import.log"
  local imported=$?
  batch -quit -projectPath "$ROOT" -executeMethod Studio.Editor.StudioDemos.BuildAllThenQuit -logFile "$OUT/demos-build.log"
  local built=$?
  cat "$OUT/demos-import.log" "$OUT/demos-build.log" | grep 'STUDIO_DEMO' | sed 's/^.*STUDIO_DEMO /    /'
  if [ "$imported" = 0 ] && [ "$built" = 0 ]; then ok "demos are set up. Run ./s o and pick one in the Studio window."; else bad "demo set-up failed (logs: Logs/s/demos-import.log, Logs/s/demos-build.log)"; return 1; fi
}

open_editor() {
  local exe; exe=$(editor)
  if [ -f "$ROOT/Temp/UnityLockfile" ] && pgrep -f "projectPath $ROOT" > /dev/null 2>&1; then ok "Unity already has this project open"; return; fi
  (setsid nohup "$exe" -projectPath "$ROOT" -executeMethod Studio.Editor.StudioWindow.Open > /dev/null 2>&1 &)
  ok "Unity is opening. The Studio window lists every demo."
}

menu() {
  cat <<'EOF'
studio: every library in one Unity project

  i  init     get the libraries (after cloning)
  d  demos    import and build every demo
  o  open     open Unity with the Studio window
  s  status   which commit each library is on
  u  update   move every library to its latest main
  c  compile  compile everything, count errors and warnings
  t  test     run every library's tests together
EOF
  printf '\nkey: '
  read -r key
  run "$key"
}

run() {
  local key; key=$(printf '%s' "${1:-}" | tr '[:upper:]' '[:lower:]')
  case "$key" in
    i|in|ini|init|int|nit) init ;;
    d|de|dem|demo|demos|deom|dmeo|demso) demos ;;
    o|op|ope|open|opne|oepn) open_editor ;;
    s|st|sta|stat|status|staus|stauts|satus) status ;;
    u|up|upd|update|udpate|upate|updte) update ;;
    c|co|com|compile|comile|compiel|complie) compile ;;
    t|te|tes|test|tests|tset|tets) tests ;;
    "") menu ;;
    *) bad "unknown key '$1'"; menu ;;
  esac
}

run "${1:-}"
