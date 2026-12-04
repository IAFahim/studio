#!/usr/bin/env bash
set -u
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
LIBS="tl tl.unity tl.unity.ui sv grid-influence sa-motion com.sa.unity bond humanoid-clips"
OUT="$ROOT/Logs/s"

ok() { printf 'ok  %s\n' "$*"; }
bad() { printf '!   %s\n' "$*"; }

want_version() { sed -n 's/^m_EditorVersion: //p' "$ROOT/ProjectSettings/ProjectVersion.txt"; }
want_changeset() { sed -n 's/^m_EditorVersionWithRevision: .*(\(.*\))/\1/p' "$ROOT/ProjectSettings/ProjectVersion.txt"; }

find_editor() {
  if [ -n "${UNITY:-}" ]; then [ -x "$UNITY" ] && echo "$UNITY"; return; fi
  local want; want=$(want_version)
  for base in "$HOME/Unity/Hub/Editor" "/c/Program Files/Unity/Hub/Editor" "/Applications/Unity/Hub/Editor"; do
    for exe in "$base/$want/Editor/Unity" "$base/$want/Editor/Unity.exe" "$base/$want/Unity.app/Contents/MacOS/Unity"; do
      [ -x "$exe" ] && { echo "$exe"; return; }
    done
  done
}

editor() {
  local exe; exe=$(find_editor)
  if [ -n "$exe" ]; then echo "$exe"; return; fi
  bad "Unity $(want_version) is not installed. Run ./s g to install it, or set UNITY to the editor path." >&2
  exit 1
}

need_editor() {
  [ -n "$(find_editor)" ] && { ok "Unity $(want_version) is installed"; return 0; }
  local want changeset; want=$(want_version); changeset=$(want_changeset)
  if ! command -v unity > /dev/null 2>&1; then
    bad "Unity $want is not installed, and neither is the Unity command line tool. Install the tool, open a new terminal, then run ./s g again:"
    echo "      Linux or macOS:      curl -fsSL https://unity.com/install.sh | bash"
    echo "      Windows PowerShell:  irm https://unity.com/install.ps1 | iex"
    return 1
  fi
  echo "Installing Unity $want. Unity asks you to accept its licence: read it and answer."
  unity install "$want" --changeset "$changeset" || { bad "Unity did not install. Try: unity install $want --changeset $changeset"; return 1; }
  [ -n "$(find_editor)" ] || { bad "Unity $want installed somewhere ./s does not look. Set UNITY to the editor path."; return 1; }
  ok "Unity $want is installed"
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
  if pgrep -f "projectPath $ROOT" > /dev/null 2>&1; then bad "Unity has this project open. Close it, then run ./s c again."; return 1; fi
  echo "Compiling every assembly from scratch (a few minutes)."
  rm -rf "$ROOT/Library/Bee" "$ROOT/Library/ScriptAssemblies"
  batch -quit -projectPath "$ROOT" -logFile "$OUT/compile.log"
  local code=$? errors warnings count
  errors=$(grep -c 'error CS' "$OUT/compile.log")
  warnings=$(grep -h 'warning [A-Z]*[0-9]*' "$OUT/compile.log" | grep 'libs/\|Assets/' | sort -u)
  count=$(printf '%s' "$warnings" | grep -c .)
  if [ "$code" = 0 ] && [ "$errors" = 0 ]; then ok "compiles: 0 errors, $count warnings (log: Logs/s/compile.log)"; else bad "compile failed: $errors errors, exit $code (log: Logs/s/compile.log)"; return 1; fi
  [ "$count" = 0 ] || printf '%s\n' "$warnings" | sed -n 's|.*libs/\([^/]*\)/.*|\1|p; t; s|^.*Assets/.*|Assets|p' | sort | uniq -c | awk '{printf "    %-15s %s warnings\n", $2, $1}'
}

tests() {
  local failed=0
  for mode in EditMode PlayMode; do
    batch -projectPath "$ROOT" -runTests -testPlatform "$mode" -testResults "$OUT/$mode.xml" -logFile "$OUT/$mode.log"
    local line
    line=$(grep -o '<test-run [^>]*' "$OUT/$mode.xml" 2>/dev/null | head -1)
    if [ -z "$line" ]; then bad "$mode: no results (log: Logs/s/$mode.log)"; failed=1; continue; fi
    local total passed fails skipped unsure
    total=$(echo "$line" | sed -n 's/.* total="\([0-9]*\)".*/\1/p')
    passed=$(echo "$line" | sed -n 's/.* passed="\([0-9]*\)".*/\1/p')
    fails=$(echo "$line" | sed -n 's/.* failed="\([0-9]*\)".*/\1/p')
    skipped=$(echo "$line" | sed -n 's/.* skipped="\([0-9]*\)".*/\1/p')
    unsure=$(echo "$line" | sed -n 's/.* inconclusive="\([0-9]*\)".*/\1/p')
    if [ "$fails" = 0 ]; then ok "$mode: $passed of $total passed, $skipped skipped, ${unsure:-0} inconclusive (a test that needs a GPU is inconclusive here)"; else bad "$mode: $fails of $total failed (Logs/s/$mode.xml)"; failed=1; fi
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
  if command -v setsid > /dev/null 2>&1; then
    (setsid nohup "$exe" -projectPath "$ROOT" -executeMethod Studio.Editor.StudioShowcaseBuilder.OpenForPeople > /dev/null 2>&1 &)
  else
    (nohup "$exe" -projectPath "$ROOT" -executeMethod Studio.Editor.StudioShowcaseBuilder.OpenForPeople > /dev/null 2>&1 &)
  fi
  ok "Unity is opening on the Studio Showcase. Press Play. The Studio window lists every other demo."
}

go() {
  check_access && init && need_editor && demos && open_editor
}

menu() {
  cat <<'EOF'
studio: every library in one Unity project

  g  go       everything: libraries, Unity, demos, then open the showcase
  i  init     get the libraries (after cloning)
  d  demos    import and build every demo
  o  open     open Unity on the showcase scene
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
    g|go|og|start|setup|set|all) go ;;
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
