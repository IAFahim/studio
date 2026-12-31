#!/usr/bin/env bash
set -euo pipefail

fail() { printf '!   %s\n' "$*" >&2; exit 1; }

name=${1:-}
commit=${2:-}
[[ "$name" =~ ^[A-Za-z0-9][A-Za-z0-9_-]{0,63}$ && "$commit" =~ ^[0-9a-f]{40}$ ]] ||
  fail "Usage: gate.sh NAME REVIEWED_STUDIO_SHA [libs/NAME=REVIEWED_LIBRARY_SHA ...]"
shift 2

declare -A overrides=()
for pin in "$@"; do
  [[ "$pin" =~ ^(libs/[A-Za-z0-9][A-Za-z0-9._-]*)=([0-9a-f]{40})$ ]] ||
    fail "Expected an exact library pin, got $pin"
  path=${BASH_REMATCH[1]}
  sha=${BASH_REMATCH[2]}
  [[ ! -v "overrides[$path]" ]] || fail "Duplicate override for $path"
  overrides[$path]=$sha
done

root=${STUDIO_LLM_HOME:-$HOME/ci-home}
cd "$root"
root=$(pwd -P)
exec 9>"$root/studio-gate.flock"
flock -n 9 || fail "The llm gate or benchmark already holds $root/studio-gate.flock."
[[ ! -d "$root/gate.lock" ]] || fail "A legacy llm lock is present at $root/gate.lock."
if pgrep -x Runner.Worker >/dev/null; then
  fail "The llm machine is running a CI job."
elif [ "$?" != 1 ]; then
  fail "Could not check whether the llm machine is idle."
fi

out=$(mktemp -d "$root/gate-$name.XXXXXX")
container_out="/home/runner/${out##*/}"
project="$out/project"

run_gate() {
  export GIT_TERMINAL_PROMPT=0
  printf 'Run logs: %s\n' "$out"
  printf 'Studio commit: %s\n' "$commit"
  git init -q "$project"
  git -C "$project" remote add origin "${STUDIO_LLM_ORIGIN:-https://github.com/IAFahim/studio.git}"
  git -C "$project" fetch --no-tags -q origin "$commit"
  actual=$(git -C "$project" rev-parse --verify 'FETCH_HEAD^{commit}')
  [ "$actual" = "$commit" ] || fail "Fetched Studio commit $actual, expected $commit."
  git -C "$project" checkout -q --detach "$commit"

  git -C "$project" ls-tree -rz HEAD -- libs > "$out/tree"
  declare -A pins=()
  while IFS=$'\t' read -r -d '' entry path; do
    read -r mode _ sha <<< "$entry"
    [ "$mode" = 160000 ] || continue
    [[ "$path" =~ ^libs/[A-Za-z0-9][A-Za-z0-9._-]*$ ]] || fail "Unexpected library path $path"
    pins[$path]=$sha
  done < "$out/tree"
  rm "$out/tree"
  [ "${#pins[@]}" -gt 0 ] || fail "Studio has no pinned libraries."
  for path in "${!overrides[@]}"; do
    [[ -v "pins[$path]" ]] || fail "$path is not a tracked Studio submodule."
  done

  git -C "$project" submodule update --init
  for path in "${!overrides[@]}"; do
    sha=${overrides[$path]}
    git -C "$project/$path" fetch --no-tags -q origin "$sha"
    actual=$(git -C "$project/$path" rev-parse --verify 'FETCH_HEAD^{commit}')
    [ "$actual" = "$sha" ] || fail "Fetched $path at $actual, expected $sha."
    git -C "$project/$path" checkout -q --detach "$sha"
    pins[$path]=$sha
  done

  for path in "${!pins[@]}"; do
    [ -e "$project/$path/.git" ] || fail "Missing Studio submodule $path."
    actual=$(git -C "$project/$path" rev-parse --verify HEAD)
    [ "$actual" = "${pins[$path]}" ] || fail "$path is at $actual, expected ${pins[$path]}."
    printf '%s %s\n' "$path" "$actual"
  done | sort > "$out/pins.txt"
  cat "$out/pins.txt"
  (cd "$project" && ./s check) | tee "$out/packages.log"

  if [ -n "${S_TEST_FILTER:-}${S_TEST_PLATFORM:-}" ]; then
    printf 'Test selection (diagnostic run): platform=%s filter=%s\n' "${S_TEST_PLATFORM:-both}" "${S_TEST_FILTER:-all}"
  fi
  local code=0
  docker exec -u runner -e HOME=/home/runner -e S_TEST_FILTER="${S_TEST_FILTER:-}" \
    -e S_TEST_PLATFORM="${S_TEST_PLATFORM:-}" -e UNITY="${UNITY:-}" \
    -e STUDIO_LOG_DIR="$container_out/logs" -e STUDIO_UNITY_LOCK=/home/runner/.studio-unity.lock \
    -e STUDIO_UNITY_TIMEOUT=40m -w "$container_out/project" ci bash -c '
      export PATH="$HOME/.dotnet:$HOME/.local/bin:$PATH" DOTNET_ROOT="$HOME/.dotnet"
      code=0
      STUDIO_CI_PREPARE_DEMOS=1 ./s ci || code=$?
      printf "%s\n" "$code" > ../exit.txt || exit 1
      exit "$code"
    ' || code=$?
  if [ ! -f "$out/exit.txt" ] || [ "$(cat "$out/exit.txt")" != "$code" ]; then
    fail "The container did not record its exit status. Checkout retained at $project."
  fi

  : > "$out/new-meta.txt"
  git -C "$project" ls-files -z --others --exclude-standard -- '*.meta' > "$out/meta-list"
  while IFS= read -r -d '' file; do
    [ ! -L "$project/$file" ] || fail "Generated metadata is a symlink: $file"
    mkdir -p "$out/meta/$(dirname "$file")"
    cp "$project/$file" "$out/meta/$file"
    printf '%s\n' "$file" >> "$out/new-meta.txt"
  done < "$out/meta-list"
  for path in "${!pins[@]}"; do
    git -C "$project/$path" ls-files -z --others --exclude-standard -- '*.meta' > "$out/meta-list"
    while IFS= read -r -d '' file; do
      [ ! -L "$project/$path/$file" ] || fail "Generated metadata is a symlink: $path/$file"
      mkdir -p "$out/meta/$path/$(dirname "$file")"
      cp "$project/$path/$file" "$out/meta/$path/$file"
      printf '%s\n' "$path/$file" >> "$out/new-meta.txt"
    done < "$out/meta-list"
  done
  rm -f "$out/meta-list"
  rm -rf -- "$project"

  [ "$code" = 0 ] || fail "Unity gate failed (exit $code). See $out."
  printf 'ok  Unity gate passed. See %s\n' "$out"
}

run_gate 2>&1 | tee "$out/gate.log"
