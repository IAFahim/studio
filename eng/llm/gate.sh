#!/usr/bin/env bash
set -u
name=${1:?usage: ssh llm 'bash -s' -- NAME [libs/x=REF ...] < eng/llm/gate.sh}
shift
if [[ $name == --project* ]]; then echo 'put the run name before --project' >&2; exit 2; fi
needle=0
for arg in "$@"; do
  if [[ $arg == --project* ]]; then
    if [[ $# != 2 || $1 != --project || $2 != NeedleDemo || ! $name =~ ^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$ || -n ${STUDIO_REF:-}${S_TEST_FILTER:-}${UNITY:-} ]]; then
      echo 'usage: gate.sh NAME --project NeedleDemo (no ref overrides or test filter)' >&2; exit 2
    fi
    needle=1
  fi
done
root=$HOME/ci-home
until ! pgrep -f Runner.Worker >/dev/null && mkdir "$root/gate.lock" 2>/dev/null; do echo "waiting for the llm gate lock or a CI job"; sleep 60; done
trap 'rmdir "$root/gate.lock"' EXIT
if (( needle )); then
  set -eo pipefail
  export GIT_NO_REPLACE_OBJECTS=1 GIT_NO_LAZY_FETCH=1 GIT_ALLOW_PROTOCOL=
  studio=$(git -C "$root/studio" rev-parse --verify 'refs/remotes/origin/main^{commit}')
  git -C "$root/studio" show "$studio:eng/llm/needle-demo.py" |
    docker exec -i -u runner -e DISPLAY=:0 -e HOME=/home/runner -w /home/runner/studio ci \
      python3 -I -B - "$name" "$studio"
  exit 0
fi
cd "$root/studio" || exit 1
git fetch -q origin || exit 1
git checkout -q -f "${STUDIO_REF:-origin/main}" || exit 1
git submodule -q update --init --force || exit 1
for pin in "$@"; do
  path=${pin%%=*}
  ref=${pin#*=}
  git -C "$path" fetch -q origin "$ref" && git -C "$path" checkout -q -f FETCH_HEAD || { echo "cannot check out $ref in $path"; exit 1; }
done
git submodule --quiet foreach 'git clean -fdq'
git submodule --quiet foreach 'echo "$sm_path $(git rev-parse --short HEAD)"'
out=$root/gate-$name
rm -rf "$out"
mkdir -p "$out"
docker exec -u runner -e DISPLAY=:0 -e HOME=/home/runner -e S_TEST_FILTER="${S_TEST_FILTER:-}" -e UNITY="${UNITY:-}" -w /home/runner/studio ci bash -lc "export PATH=\$HOME/.dotnet:\$HOME/.local/bin:\$PATH DOTNET_ROOT=\$HOME/.dotnet; ./s c > /home/runner/gate-$name/c.log 2>&1; ./s t > /home/runner/gate-$name/t.log 2>&1"
d=$(ls -td "$root"/studio/Logs/s/tests.* 2>/dev/null | head -1)
[ -n "$d" ] && cp -r "$d" "$out/tests"
grep -hE '^(ok|!) ' "$out/c.log" "$out/t.log"
git submodule --quiet foreach 'git ls-files --others --exclude-standard -- "*.meta" | sed "s|^|$sm_path/|"' > "$out/new-meta.txt"
while IFS= read -r meta; do
  mkdir -p "$out/meta/$(dirname "$meta")" && cp "$root/studio/$meta" "$out/meta/$meta" && echo "$meta (saved as ~/ci-home/gate-$name/meta/$meta)"
done < "$out/new-meta.txt"
echo "gate $name done: logs in ~/ci-home/gate-$name"
