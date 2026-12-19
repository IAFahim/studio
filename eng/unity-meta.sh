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

for path in libs/tl.unity.ui/com.tl.unity.ui/Packs/Inventory/Tl.Unity.UI.Pack.Inventory.asmdef.meta libs/tl.unity.ui/com.tl.unity.ui/Packs/Inventory/TlUiBag.cs.meta libs/tl.unity.ui/com.tl.unity.ui/Packs/Inventory/TlUiBagView.cs.meta libs/tl.unity.ui/com.tl.unity.ui/Packs/Stats/Tl.Unity.UI.Pack.Stats.asmdef.meta libs/tl.unity.ui/com.tl.unity.ui/Packs/Stats/TlUiStats.cs.meta libs/tl.unity.ui/com.tl.unity.ui/Packs/Stats/TlUiStatsView.cs.meta libs/tl.unity.ui/com.tl.unity.ui/Runtime/Data/TlUiEntityReadout.cs.meta libs/tl.unity.ui/com.tl.unity.ui/Tests/Packs/Tl.Unity.UI.Packs.Tests.asmdef.meta libs/tl.unity.ui/com.tl.unity.ui/Tests/Packs/TlUiPackViewsTests.cs.meta libs/tl.unity.ui/com.tl.unity.ui/Packs.meta libs/tl.unity.ui/com.tl.unity.ui/Packs/Inventory.meta libs/tl.unity.ui/com.tl.unity.ui/Packs/Stats.meta libs/tl.unity.ui/com.tl.unity.ui/Tests/Packs.meta; do
  if [ -f "$out/meta/$path" ]; then
    printf 'UI package import %s ' "$path"
    base64 < "$out/meta/$path" | tr -d '\n'
    printf '\n'
  fi
done
