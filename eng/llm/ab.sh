#!/usr/bin/env bash
set -euo pipefail

base=${1:?usage: ssh llm 'bash -s' -- BASE_REF PR_REF [KindShape args] < eng/llm/ab.sh}
pr=${2:?pr ref}
shift 2
if [ "$#" = 0 ]; then set -- --rows 10000,50000 --active 40,100 --live 8 --runs 3; fi
for ref in "$base" "$pr"; do
  if [[ "$ref" = -* ]] || ! git check-ref-format --allow-onelevel "$ref"; then
    echo "Invalid benchmark ref: $ref" >&2
    exit 1
  fi
done

root=${STUDIO_LLM_HOME:-$HOME/ci-home}
cd "$root"
root=$(pwd -P)
exec 9>"$root/studio-gate.flock"
flock -n 9 || { echo "The llm gate or benchmark already holds $root/studio-gate.flock." >&2; exit 1; }
[ ! -d "$root/gate.lock" ] || { echo "A legacy llm lock is present at $root/gate.lock." >&2; exit 1; }
if pgrep -x Runner.Worker >/dev/null; then
  echo "The llm machine is running a CI job." >&2
  exit 1
elif [ "$?" != 1 ]; then
  echo "Could not check whether the llm machine is idle." >&2
  exit 1
fi

for side in base pr; do
  dir=$root/bench-git/$side
  ref=$base
  [ "$side" = pr ] && ref=$pr
  [ -d "$dir/.git" ] || git clone -q https://github.com/IAFahim/tl.git "$dir"
  changes=$(git -C "$dir" status --porcelain)
  [ -z "$changes" ] || { echo "Benchmark checkout has changes: $dir" >&2; exit 1; }
  git -C "$dir" fetch -q origin "$ref"
  git -C "$dir" checkout -q --detach FETCH_HEAD
  echo "$side $(git -C "$dir" rev-parse HEAD)"
done

docker exec -u runner -e HOME=/home/runner ci bash -c '
  set -euo pipefail
  export PATH="$HOME/.dotnet:$HOME/.local/bin:$PATH" DOTNET_ROOT="$HOME/.dotnet" DOTNET_CLI_TELEMETRY_OPTOUT=1
  for side in base pr; do
    cd "$HOME/bench-git/$side"
    dotnet build benchmarks/KindShape/KindShape.csproj -c Release -p:NuGetAudit=false -v q
  done
  for iteration in 1 2 3 4 5; do
    for domain in entity pure; do
      domain_args=()
      [ "$domain" = pure ] && domain_args=(--domain pure)
      for side in base pr; do
        cd "$HOME/bench-git/$side"
        dotnet run --project benchmarks/KindShape -c Release --no-build -- "${domain_args[@]}" "$@" |
          grep "^cell" | sed "s/^/$side $domain $iteration | /"
      done
    done
  done
' benchmark "$@"
