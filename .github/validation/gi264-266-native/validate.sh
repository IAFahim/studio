#!/usr/bin/env bash
set -euo pipefail
export LC_ALL=C LANG=C GIT_TERMINAL_PROMPT=0
base=4d65bfa6b5d76873a2d712f33251ad5c7dc2a64b
base_tree=5e3d15642bcaab7bc32578a3d62b8e2cb6f75775
pr264=c6d3ccb174f0f4846ac06e5e32e96eb0cf654eed
tree264=5a2ef34f5433ec6d9eccba157e944d18b18cfc9d
pr266=ab45af9aea005e713dc4ae69a3a8f1703ca657dd
tree266=9648f4f2b2efe7bf450c076f907319e6f08089c8
studio=3b904167cfdf27772618b5004822056108d5586c
studio_tree=501ae0a9e02c6b172ac795eb4bf7978bcd9a79db
origin=https://github.com/IAFahim/grid-influence.git
version=7000.0.0a22
revision=dbac4d68c4de
profile=unity/com.gi.entities/Gi.Entities.Editor.Tests/Profile/GiProfileEditorTests.cs
stamp=unity/com.gi.entities/Gi.Entities.Editor.Tests/StampStudio/GiStampStudioTests.cs
thumb=unity/com.gi.entities/Gi.Entities/Columns/GiProfileThumbnails.cs
preview=unity/com.gi.entities/Gi.Entities/Columns/GiStampPreview.cs
portable264=unity/tests/Gi.Entities.Columns.Tests/ProfileThumbnailSignedTests.cs
portable266=unity/tests/Gi.Entities.Columns.Tests/StampPreviewScaleTests.cs
profile_test=Gi.Entities.Editor.Tests.GiProfileEditorTests.AValidSaturatedNegativeSumLayerShowsItsSignedThumbnail
stamp_test=Gi.Entities.Editor.Tests.GiStampStudioTests.AValidQuantizedBoundaryScaleKeepsTheRealStudioPreview

fail() { printf '%s\n' "$*" >&2; exit 1; }
[[ "$RUNNER_OS" == Windows && "$RUNNER_ARCH" == X64 && "$RUNNER_NAME" == studio-unity-win ]] || fail "wrong Studio runner"
[[ "$GITHUB_RUN_ID" =~ ^[0-9]+$ && "$GITHUB_RUN_ATTEMPT" == 1 ]] || fail "not first attempt"
temp=$(cygpath -au "$RUNNER_TEMP")
out="$temp/gi264-266-native-$GITHUB_RUN_ID-$GITHUB_RUN_ATTEMPT"
[[ ! -e "$out" && ! -L "$out" ]] || fail "scratch already exists"
mkdir -p "$out/artifacts"
receipts="$out/artifacts"
exec > >(tee -a "$receipts/validation.log") 2>&1
script_dir=$(cd -- "$(dirname -- "$0")" && pwd -P)
[[ "$(git rev-parse HEAD)" == "$GITHUB_SHA" && "$(git show -s --format=%P HEAD)" == "$studio" ]] || fail "wrong Studio validation parent"
[[ "$(git rev-parse "$studio^{tree}")" == "$studio_tree" ]] || fail "wrong Studio accepted tree"
[[ "$(git diff --name-only "$studio" HEAD | sort)" == "$(printf '%s\n' .github/workflows/gi264-266-native-check.yml .github/validation/gi264-266-native/validate.sh .github/validation/gi264-266-native/receipt.py | sort)" ]] || fail "validation branch changed other paths"
[[ -z "$(git status --porcelain --untracked-files=all)" ]] || fail "dirty validation checkout"

for tool in git cygpath bash timeout python3 unity sha256sum powershell.exe; do
  command -v "$tool" >/dev/null || fail "required installed tool missing: $tool"
done
[[ "$(timeout --version)" == *'GNU coreutils'* ]] || fail "GNU timeout required"
python3 -I -c 'import sys; assert sys.version_info >= (3, 10)'
python3 -I "$script_dir/receipt.py" guard native
editor="/c/Program Files/Unity/Hub/Editor/$version/Editor/Unity.exe"
[[ -x "$editor" && -f "$editor" ]] || fail "exact historically proven Unity $version not installed; no fallback"
[[ -x "$(dirname "$editor")/Data/DotNetSdk/dotnet.exe" ]] || fail "Unity Windows bundled SDK missing"
export UNITY_EDITOR="$editor"
native_editor=$(cygpath -am "$editor")
printf 'Studio %s / %s, GI base %s, candidates %s %s\n' "$GITHUB_SHA" "$studio_tree" "$base" "$pr264" "$pr266"

lock=$(cygpath -au "${STUDIO_UNITY_LOCK:-$HOME/.studio-unity.lock}")
[[ -n "$lock" && -d "$(dirname "$lock")" && ! -L "$lock" ]] || fail "invalid existing Studio lock location"
owned=0
uncertain=0
work=""
marker="$lock/gi264-266-owned-run"
token="gi264-266-native:$GITHUB_RUN_ID:$GITHUB_RUN_ATTEMPT:$GITHUB_SHA"
token_hash=$(printf '%s\n' "$token" | sha256sum | awk '{print $1}')
idle() {
  MSYS2_ARG_CONV_EXCL='*' powershell.exe -NoProfile -NonInteractive -Command '
    try {
      $editors = @(Get-CimInstance Win32_Process -Filter ([string]::Concat("Name = ",[char]39,"Unity.exe",[char]39)) -ErrorAction Stop)
      if ($editors.Count -ne 0) { exit 1 }
      exit 0
    } catch { exit 2 }
  '
}
outer_valid() (
  [[ "$owned" == 1 && -d "$lock" && ! -L "$lock" && -f "$marker" && ! -L "$marker" ]] || return 1
  local actual_token entries
  actual_token=$(sha256sum "$marker" | awk '{print $1}') || return 1
  shopt -s nullglob dotglob
  entries=("$lock"/*)
  [[ "$actual_token" == "$token_hash" && "${#entries[@]}" == 1 && "${entries[0]}" == "$marker" ]] || return 1
  idle
)
guard_outer() {
  if [[ "$uncertain" == 0 ]] && outer_valid; then return 0; fi
  uncertain=1
  printf 'Shared lock identity changed, active Editor, or idle cannot be verified; preserve lock and owned scratch.\n' >&2
  return 1
}
safe_owned_work() {
  [[ -d "$out" && ! -L "$out" && -d "$work" && ! -L "$work" ]] || return 1
  [[ "$(cd "$out" && pwd -P)" == "$out" && "$(cd "$work" && pwd -P)" == "$work" ]] || return 1
  GI_OWNED_ROOT=$(cygpath -aw "$out") GI_OWNED_WORK=$(cygpath -aw "$work") MSYS2_ARG_CONV_EXCL='*' \
    powershell.exe -NoProfile -NonInteractive -Command '
      try {
        $parent = [IO.Path]::GetFullPath($env:GI_OWNED_ROOT)
        $child = [IO.Path]::GetFullPath($env:GI_OWNED_WORK)
        $rootItem = Get-Item -LiteralPath $parent -Force -ErrorAction Stop
        $workItem = Get-Item -LiteralPath $child -Force -ErrorAction Stop
        if (!$rootItem.PSIsContainer -or !$workItem.PSIsContainer) { exit 1 }
        if (($rootItem.Attributes -band [IO.FileAttributes]::ReparsePoint) -or ($workItem.Attributes -band [IO.FileAttributes]::ReparsePoint)) { exit 1 }
        if ($rootItem.FullName -ine $parent -or $workItem.FullName -ine $child -or $workItem.Parent.FullName -ine $rootItem.FullName) { exit 1 }
        exit 0
      } catch { exit 2 }
    '
}
remove_work() {
  guard_outer || return 1
  if [[ -z "$work" ]]; then return 0; fi
  case "$work" in "$out/work-stock"|"$out/work-264"|"$out/work-266") ;; *) uncertain=1; return 1 ;; esac
  if [[ ! -e "$work" && ! -L "$work" ]]; then work=""; return 0; fi
  if ! safe_owned_work; then uncertain=1; return 1; fi
  guard_outer || return 1
  rm -rf -- "$work" || { uncertain=1; return 1; }
  [[ ! -e "$work" && ! -L "$work" ]] || { uncertain=1; return 1; }
  work=""
}
cleanup() {
  local code=$?
  trap - EXIT HUP INT TERM
  set +e
  if [[ "$owned" == 1 ]]; then
    if guard_outer && remove_work && guard_outer; then
      rm -- "$marker" && rmdir -- "$lock" || code=1
    else
      printf 'Uncertain termination, active Editor, or unverifiable lock/scratch; preserving shared lock and owned scratch.\n' >&2
      code=1
    fi
  fi
  exit "$code"
}
trap cleanup EXIT
trap 'uncertain=1; exit 129' HUP
trap 'uncertain=1; exit 130' INT
trap 'uncertain=1; exit 143' TERM
mkdir -- "$lock" || fail "existing Studio shared Unity lock held; no override"
owned=1
(set -o noclobber; printf '%s\n' "$token" > "$marker") || fail "could not write owned lock token"
guard_outer || fail "a Unity process is already running or cannot establish owned idle; no launch"
unity version
guard_outer || fail "owned idle required before version preflight"
uncertain=1
actual=$("$editor" -version | tr -d '\r')
outer_valid || fail "cannot establish owned idle after Editor version preflight"
uncertain=0
printf 'Installed editor: %s\n' "$actual"
[[ "$actual" == "$version" ]] || fail "wrong installed Editor"

check_space() {
  local free
  free=$(df -Pk "$out" | awk 'END { print $4 }')
  [[ "$free" =~ ^[0-9]+$ && "$free" -ge 12582912 ]] || fail "less than 12 GiB free before fresh own project"
}
fetch_exact() {
  local sha=$1
  git -C "$work" fetch --no-tags --depth=1 -q "$origin" "$sha"
  [[ "$(git -C "$work" rev-parse 'FETCH_HEAD^{commit}')" == "$sha" ]] || fail "wrong fetched GI commit"
}
pin() {
  [[ -f "$work/$1" && ! -L "$work/$1" && "$(git -C "$work" hash-object "$1")" == "$2" ]] || fail "wrong GI file $1"
}
make_work() {
  local label=$1 commit=$2 tree=$3
  guard_outer || fail "owned idle required before project checkout"
  check_space
  work="$out/work-$label"
  [[ ! -e "$work" && ! -L "$work" ]] || fail "scratch occupied"
  git init -q "$work"
  fetch_exact "$base"
  if [[ "$commit" != "$base" ]]; then fetch_exact "$commit"; fi
  git -C "$work" checkout -q --detach "$commit"
  [[ "$(git -C "$work" rev-parse HEAD)" == "$commit" && "$(git -C "$work" rev-parse 'HEAD^{tree}')" == "$tree" ]] || fail "wrong exact GI checkout"
  [[ -z "$(git -C "$work" status --porcelain --untracked-files=all)" ]] || fail "dirty GI checkout"
}
check_pins() {
  pin unity/project/ProjectSettings/ProjectVersion.txt 1ce7964afe769065bb094c5e6035c77d61d1f81e
  pin unity/project/ProjectSettings/ProjectSettings.asset 310c3e5075c4526d974008d1bd30bfaca0d2089b
  pin unity/project/Packages/manifest.json d99bbed8ddfb1369fb5a24048f7751960508e79d
  pin unity/project/Packages/packages-lock.json 545679b8aae5867d517d101d1f63cd6770da80c1
  pin unity/com.gi.entities/package.json bb0ad6631b2b64e229100e998018478be3d52ddf
  pin unity/compile.sh 2521786c94b3ff61226b74c7477c392253286b75
  pin tools/check-unity-lifecycle.sh 3c731c4c15566bc619dde24d5c8bcecbb5139023
  pin tools/unity-diagnostics.sh 9b671bfc0d0327409f25d114e172d10984de4459
  pin tools/sync-unity.sh dfd0ccbfa0e7f0fc6cae70aacf5f6bede1f5b972
  pin unity/validate.sh d394558c8f7adb099584d1f7b0d3f84f00017466
}
check_exact() {
  local label=$1 actual expected commit tree
  check_pins
  case "$label" in
    stock)
      commit=$base; tree=$base_tree
      pin "$profile" e3e5ef9c4f977b1670a2da933c4e32c3dd759bae
      pin "$stamp" cad0f0076ef3cd7d6e55a2a0ee6ee0e5d573fc5e
      pin "$thumb" 83cf760a94b19991ea52057b8b823d370403b352
      pin "$preview" 0e0e9a915773c6b78abf5e05168a26d89f305402
      expected=$(printf '%s\n' "$profile" "$stamp" | sort) ;;
    264)
      commit=$pr264; tree=$tree264
      pin "$profile" e3e5ef9c4f977b1670a2da933c4e32c3dd759bae
      pin "$thumb" b28a279e4d98ad9b06e3b6ed79d656825f95b26a
      pin "$portable264" c348e77e5e8bf5a477a885ff029e20f8e141a870
      expected="" ;;
    266)
      commit=$pr266; tree=$tree266
      pin "$stamp" cad0f0076ef3cd7d6e55a2a0ee6ee0e5d573fc5e
      pin "$preview" 45a72d575d61d2f5c7b7cfc74947f6c1d2ae337e
      pin "$portable266" a42636a1cd01919da192a223c6fe39c5f077087b
      expected="" ;;
    *) fail "unexpected source label" ;;
  esac
  [[ "$(git -C "$work" rev-parse HEAD)" == "$commit" && "$(git -C "$work" rev-parse 'HEAD^{tree}')" == "$tree" ]] || fail "GI checkout identity changed"
  actual=$(git -C "$work" diff --name-only HEAD | sort)
  [[ "$actual" == "$expected" ]] || fail "tracked project or source drift: $actual"
  git -C "$work" ls-files --others --exclude-standard > "$receipts/$label-untracked.txt"
  awk '$0 !~ /\.gen\.csproj$|\.Analyzers\.gen\.props$/' "$receipts/$label-untracked.txt" > "$receipts/$label-unexpected-untracked.txt"
  [[ ! -s "$receipts/$label-unexpected-untracked.txt" ]] || fail "unexpected untracked project files"
}
check_log() {
  local log=$1 diagnostics
  [[ -s "$log" ]] || fail "missing actual Editor log"
  if ! grep -Fq "Version is '$version ($revision)" "$log" && ! grep -Fq "Initialize engine version: $version ($revision)" "$log"; then
    fail "no exact running Editor revision in raw log"
  fi
  diagnostics=$(bash "$work/tools/unity-diagnostics.sh" "$log") || fail "diagnostics tool failed"
  [[ -z "$diagnostics" ]] || fail "own package or Burst compiler diagnostics"
  if grep -Eq 'error CS[0-9]+|Synchronous compilation was requested for method .* during script compilation' "$log"; then
    fail "compiler error or Burst refused synchronous compilation"
  fi
}
compile() {
  local label=$1 rc=0
  check_exact "$label"
  (cd "$work" && bash tools/sync-unity.sh --check && bash unity/lint.sh) > "$receipts/$label-source.log" 2>&1
  guard_outer || fail "owned idle required before compile"
  uncertain=1
  (cd "$work" && bash unity/compile.sh) > "$receipts/$label-compile-summary.log" 2>&1 || rc=$?
  if [[ -f "$work/unity/project/Logs/compile.log" ]]; then cp -- "$work/unity/project/Logs/compile.log" "$receipts/$label-compile.log"; fi
  cat "$receipts/$label-compile-summary.log"
  [[ "$rc" == 0 ]] || fail "official compile failed $label ($rc)"
  outer_valid || fail "cannot establish owned idle after completed compile"
  uncertain=0
  for pattern in '^errors:[[:space:]]+0$' '^burst:[[:space:]]+0$' '^diagnostics:[[:space:]]+0$' '^lifecycle:[[:space:]]+ok$'; do
    grep -Eq "$pattern" "$receipts/$label-compile-summary.log" || fail "official compile/lifecycle missing pass"
  done
  check_log "$receipts/$label-compile.log"
  guard_outer || fail "owned idle required after compile"
  check_exact "$label"
}
run_test() {
  local label=$1 name=$2 mode=$3 filter=$4 rc=0
  local project xml log cli
  project=$(cygpath -am "$work/unity/project")
  xml=$(cygpath -am "$receipts/$name.xml")
  log=$(cygpath -am "$receipts/$name.log")
  cli="$receipts/$name-cli.log"
  local args=(test "$project" --editor-path "$native_editor" --mode "$mode" --report-format junit
              --output "$xml" --non-interactive --no-banner --timeout 900)
  if [[ -n "$filter" ]]; then args+=(--filter "$filter"); fi
  guard_outer || fail "owned idle required before tests"
  uncertain=1
  unity "${args[@]}" -- -logFile "$log" > "$cli" 2>&1 || rc=$?
  printf '%s\n' "$rc" > "$receipts/$name-exit.txt"
  cat "$cli"
  [[ "$rc" == 0 || "$rc" == 8 ]] || fail "unexpected Unity CLI exit $rc"
  outer_valid || fail "cannot establish owned idle after completed test"
  uncertain=0
  check_log "$receipts/$name.log"
  guard_outer || fail "owned idle required after test"
  check_exact "$label"
  [[ -s "$receipts/$name.xml" ]] || fail "missing native report"
  if [[ "$label" == stock ]]; then
    python3 -I "$script_dir/receipt.py" stock "$receipts/$name.xml" "$filter" "$rc" | tee "$receipts/$name-receipt.json"
  else
    [[ "$rc" == 0 ]] || fail "candidate test CLI exit $rc"
  fi
}

make_work stock "$base" "$base_tree"
fetch_exact "$pr264"
[[ "$(git -C "$work" rev-parse "$pr264^{tree}")" == "$tree264" ]] || fail "wrong 264 test source tree"
fetch_exact "$pr266"
[[ "$(git -C "$work" rev-parse "$pr266^{tree}")" == "$tree266" ]] || fail "wrong 266 test source tree"
git -C "$work" show "$pr264:$profile" > "$work/$profile"
git -C "$work" show "$pr266:$stamp" > "$work/$stamp"
compile stock
run_test stock stock-264 EditMode "$profile_test"
run_test stock stock-266 EditMode "$stamp_test"
remove_work

for label in 264 266; do
  if [[ "$label" == 264 ]]; then
    commit=$pr264; tree=$tree264; target=$profile_test
    three=$(printf '%s\n' "$profile" "$thumb" "$portable264" | sort)
  else
    commit=$pr266; tree=$tree266; target=$stamp_test
    three=$(printf '%s\n' "$stamp" "$preview" "$portable266" | sort)
  fi
  make_work "$label" "$commit" "$tree"
  [[ "$(git -C "$work" diff --name-only "$base" HEAD | sort)" == "$three" ]] || fail "candidate changed unexpected paths"
  compile "$label"
  run_test "$label" "$label-EditMode" EditMode ""
  run_test "$label" "$label-PlayMode" PlayMode ""
  python3 -I "$script_dir/receipt.py" candidate "$receipts/$label-EditMode.xml" "$receipts/$label-PlayMode.xml" "$target" | tee "$receipts/$label-candidate-receipt.json"
  remove_work
done
printf 'Both exact stock reds and independent native candidate compile/EditMode/PlayMode/Burst gates verified; optional unimported samples not credited; no timing claim.\n'
