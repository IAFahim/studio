#!/usr/bin/env bash
set -u
name=${1:?usage: ssh llm 'bash -s' -- NAME [libs/x=REF ...] < eng/llm/gate.sh}
shift
root=$HOME/ci-home
until ! pgrep -f Runner.Worker >/dev/null && mkdir "$root/gate.lock" 2>/dev/null; do echo "waiting for the llm gate lock or a CI job"; sleep 60; done
trap 'rmdir "$root/gate.lock"' EXIT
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
