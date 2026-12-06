#!/usr/bin/env bash
set -u
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
LIBS="tl tl.unity tl.unity.ui sv grid-influence sa-motion com.sa.unity bond humanoid-clips needle-cs"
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

main_of() {
  local head
  head=$(git -C "$1" symbolic-ref --short refs/remotes/origin/HEAD 2>/dev/null)
  echo "${head#origin/}" | sed 's/^$/main/'
}

status() {
  printf '%-15s %-9s %-22s %s\n' library commit branch changes
  for lib in $LIBS; do
    local d="$ROOT/libs/$lib"
    if [ ! -e "$d/.git" ]; then printf '%-15s %s\n' "$lib" "missing: run ./s i"; continue; fi
    local sha branch dirty behind main
    sha=$(git -C "$d" rev-parse --short HEAD)
    branch=$(git -C "$d" rev-parse --abbrev-ref HEAD)
    dirty=$(git -C "$d" status --porcelain | wc -l | tr -d ' ')
    main=$(main_of "$d")
    behind=$(git -C "$d" rev-list --count "HEAD..origin/$main" 2>/dev/null || echo "?")
    printf '%-15s %-9s %-22s %s edited, %s behind %s\n' "$lib" "$sha" "$branch" "$dirty" "$behind" "$main"
  done
}

update() {
  for lib in $LIBS; do
    local d="$ROOT/libs/$lib" main
    main=$(main_of "$d")
    git -C "$d" fetch -q origin "$main" || { bad "$lib: fetch failed"; continue; }
    if [ -n "$(git -C "$d" status --porcelain)" ]; then bad "$lib: has edits, left as it is"; continue; fi
    local before after
    before=$(git -C "$d" rev-parse --short HEAD)
    git -C "$d" checkout -q --detach "origin/$main"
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

dotnet_ready() {
  [ -x "$HOME/.dotnet/dotnet" ] && export DOTNET_ROOT="$HOME/.dotnet" PATH="$HOME/.dotnet:$PATH"
  export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
  local sdk
  sdk=$(dotnet --list-sdks 2>/dev/null | sed -n 's/^\(10\.0\.4[0-9]*\) .*/\1/p' | sort -t. -k3 -n | tail -1)
  if [ -z "$sdk" ] || [ "${sdk##*.}" -lt 404 ]; then
    bad ".NET SDK 10.0.404 or a later 10.0.4xx is needed (needle-cs refuses the runtime older SDKs bring). Install it, then run ./s n again:"
    echo "      curl -fsSL https://dot.net/v1/dotnet-install.sh | bash -s -- --version 10.0.404"
    return 1
  fi
  ok ".NET SDK $sdk"
}

net_counts() {
  local passed failed
  passed=$(cat "$@" 2>/dev/null | grep -oE 'Passed: +[0-9]+' | awk '{s+=$2} END {print s+0}')
  failed=$(cat "$@" 2>/dev/null | grep -oE 'Failed: +[0-9]+' | awk '{s+=$2} END {print s+0}')
  printf '%s passed, %s failed' "$passed" "$failed"
}

net_step() {
  local name=$1 dir=$2; shift 2
  local log="$OUT/net-$name.log" started=$SECONDS
  echo "    $name: running"
  (cd "$ROOT/libs/$dir" && "$@") > "$log" 2>&1
  local code=$? secs=$((SECONDS - started)) counts
  counts=$(net_counts "$log")
  [ "$name" = sa-motion ] && counts=$(net_counts "$ROOT"/libs/sa-motion/artifacts/verify/dotnet-*.log)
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
  while read -r name url pin; do
    case "$name" in ''|'#'*) continue ;; esac
    head=$(git -C "$ROOT/libs/$name" rev-parse HEAD 2>/dev/null)
    if [ "$head" != "$pin" ]; then bad "bond's eng/siblings.lock pins $name ${pin:0:7}, studio has ${head:0:7}"; bad=1; fi
  done < "$ROOT/libs/bond/eng/siblings.lock"
  [ "$bad" = 0 ] && ok "bond's sibling pins are studio's pins"
  return $bad
}

net() {
  dotnet_ready || return 1
  mkdir -p "$OUT"
  git -C "$ROOT" submodule update --init libs/needle-cs > /dev/null 2>&1
  git -C "$ROOT/libs/tl.unity" submodule update --init external/tl-kinds > /dev/null 2>&1
  for lib in tl tl.unity tl.unity.ui sv grid-influence sa-motion bond needle-cs; do
    [ -n "$(git -C "$ROOT/libs/$lib" status --porcelain 2>/dev/null)" ] && bad "$lib has edits: they are tested too"
  done
  echo "Every library outside Unity, in plain .NET, at the commits studio pins (about 30 minutes)."
  NET_FAILED=0
  net_step tl tl sh -c 'dotnet build tl.slnx -c Release -m:1 -p:NuGetAudit=false -warnaserror && dotnet test tl.slnx -c Release --no-build -p:NuGetAudit=false'
  net_step tl.unity tl.unity dotnet test tests/Tl.Gen.Plain.Tests -c Release -p:NuGetAudit=false -warnaserror
  net_step tl.unity.ui tl.unity.ui dotnet test "com.tl.ui/Tests~/Tl.Ui.Tests" -c Release -p:NuGetAudit=false -warnaserror "-p:TlRoot=$ROOT/libs/tl/"
  net_step sv sv env "TL_ROOT=$ROOT/libs/tl" "TL_UNITY_ROOT=$ROOT/libs/tl.unity" bash eng/v3-verify.sh
  net_step grid-influence grid-influence sh -c 'dotnet build Gi.slnx -c Release -m:1 -warnaserror && dotnet test Gi.slnx -c Release --no-build'
  net_step sa-motion sa-motion bash eng/verify.sh --no-unity
  if [ ! -f "$ROOT/libs/needle-cs/ref/golden/whistle/test/meta.json" ] || [ ! -f "$ROOT/libs/needle-cs/ref/golden/golden.json" ]; then
    echo "    needle-cs makes its reference answers once with Python (15-25 minutes)"
    net_step needle-cs-ref needle-cs sh -c 'bash tools/fetch.sh && python3 -m venv "$0" && "$0/bin/pip" install -q numpy sentencepiece soxr && "$0/bin/python" tools/golden.py 40 && "$0/bin/python" tools/golden_confidence.py && "$0/bin/python" tools/golden_whistle.py' "$OUT/needle-venv"
  fi
  net_step needle-cs needle-cs sh -c 'bash tools/fetch.sh && dotnet test tests/Needle.Tests -c Release'
  net_step bond bond env BOND_SIBLINGS=any bash eng/bond-verify.sh integration
  net_together || NET_FAILED=1
  bond_lock || NET_FAILED=1
  if [ "$NET_FAILED" = 0 ]; then ok "every library runs outside Unity (logs: Logs/s/net-*.log)"; else bad "see the lines marked ! above"; return 1; fi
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
  n  net      run every library outside Unity, in plain .NET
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
    n|ne|net|dotnet|nte|.net) net ;;
    "") menu ;;
    *) bad "unknown key '$1'"; menu ;;
  esac
}

run "${1:-}"
