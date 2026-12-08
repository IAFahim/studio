#!/usr/bin/env bash
set -u
base=${1:?usage: ssh llm 'bash -s' -- BASE_REF PR_REF [KindShape args] < eng/llm/ab.sh}
pr=${2:?pr ref}
shift 2
args=${*:---rows 10000,50000 --active 40,100 --live 8 --runs 3}
root=$HOME/ci-home
until ! pgrep -f "projectPat[h] /home/runner/studio" >/dev/null && ! pgrep -f Runner.Worker >/dev/null && mkdir "$root/gate.lock" 2>/dev/null; do echo "waiting for the llm box"; sleep 60; done
trap 'rmdir "$root/gate.lock"' EXIT
for side in base pr; do
  dir=$root/bench-git/$side
  ref=$base
  [ $side = pr ] && ref=$pr
  [ -d "$dir/.git" ] || git clone -q https://github.com/IAFahim/tl.git "$dir" || exit 1
  git -C "$dir" fetch -q origin "$ref" && git -C "$dir" checkout -q -f FETCH_HEAD || { echo "cannot check out $ref"; exit 1; }
  echo "$side $(git -C "$dir" rev-parse --short HEAD)"
done
docker exec -u runner -e HOME=/home/runner ci bash -lc "export PATH=\$HOME/.dotnet:\$PATH DOTNET_ROOT=\$HOME/.dotnet DOTNET_CLI_TELEMETRY_OPTOUT=1; for s in base pr; do cd ~/bench-git/\$s && dotnet build benchmarks/KindShape/KindShape.csproj -c Release -p:NuGetAudit=false -v q 2>&1 | grep -E 'Warn|Error' | tail -2; done; for i in 1 2 3 4 5; do for d in entity pure; do for s in base pr; do cd ~/bench-git/\$s; a='$args'; [ \$d = pure ] && a=\"--domain pure \$a\"; dotnet run --project benchmarks/KindShape -c Release --no-build -- \$a 2>&1 | grep '^cell' | sed \"s/^/\$s \$d \$i | /\"; done; done; done"
