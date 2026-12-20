#!/usr/bin/env bash
set -euo pipefail

root=$(pwd -P)
out=$(cd "${1:?usage: unity-meta.sh REPORT_DIR}" && pwd -P)
entries=$(mktemp "$out/.gitlinks.XXXXXX")
trap 'rm -f -- "$entries"' EXIT
files=$(mktemp "$out/.metas.XXXXXX")
trap 'rm -f -- "$entries" "$files"' EXIT
git ls-tree -rz HEAD -- libs > "$entries"

projects=(.)
while IFS=$'\t' read -r -d '' entry path; do
  [[ "$entry" = "160000 commit "* ]] || continue
  projects+=("$path")
done < "$entries"

: > "$out/new-meta.txt"
for project in "${projects[@]}"; do
  [[ -e "$root/$project/.git" ]]
  git -C "$root/$project" ls-files -z --others --exclude-standard -- '*.meta' > "$files"
  while IFS= read -r -d '' file; do
    path=${project#./}/$file
    path=${path#./}
    source="$root/$path"
    [[ -f "$source" && ! -L "$source" ]]
    mkdir -p "$out/meta/$(dirname "$path")"
    cp "$source" "$out/meta/$path"
    printf '%s\n' "$path" >> "$out/new-meta.txt"
  done < "$files"
done

settings="Assets/Studio/Studio Settings.asset"
if [[ -f "$settings" && ! -L "$settings" ]] && ! git diff --quiet HEAD -- "$settings"; then
  cp "$settings" "$out/Studio Settings.asset"
fi
