#!/usr/bin/env bash
set -euo pipefail

base=3b904167cfdf27772618b5004822056108d5586c
historical=86e4c55616122c5e47f59d48e6ccf78d3c4a57c4
historical_tree=8e8586be88a3e0ecae0521df67ebd38694f45fd8
branch=refs/heads/ui-native-validation/linux-ui52
workflow=.github/workflows/studio-ui52-diagnostic.yml
script=eng/unity/studio-ui52-diagnostic.sh
helper=eng/unity/Ui52PoolProbe.cs
menu=MenuSample.Tests.MenuTests.ScreensSwapOnOneChannelSettingsWriteEcsCancelGoesBackAndTheHotkeyPauses
inventory=InventorySample.Tests.InventoryTests.RowsShowTheBufferClicksAndDragsReachTheBagAndNameplatesFollowTheirEntities
die() { printf 'UI52: %s\n' "$*" >&2; exit 1; }
idle() {
    python3 -B - <<'PY'
import os
import sys
from pathlib import Path
uid = os.geteuid()
for entry in os.scandir("/proc"):
    if not entry.name.isdecimal():
        continue
    process = Path(entry.path)
    try:
        comm = (process / "comm").read_text(errors="replace").strip()
    except OSError:
        comm = None
    try:
        image = os.readlink(process / "exe")
        if image.endswith(" (deleted)"):
            image = image[:-10]
        executable = os.path.basename(image)
    except OSError:
        executable = None
    if not process.exists():
        continue
    if executable in ("Unity", "Unity.exe") or comm == "Unity" or (
        comm is not None and comm.startswith(("Unity Main", "Unity Editor"))
    ):
        print("UI52: active Unity Editor identity at PID", entry.name, file=sys.stderr)
        sys.exit(1)
    if executable is None and comm is not None and comm.startswith("Unity"):
        print("UI52: uninspectable relevant Unity process at PID", entry.name, file=sys.stderr)
        sys.exit(1)
    if executable is None and comm is None:
        try:
            owner = process.stat().st_uid
        except FileNotFoundError:
            continue
        except OSError:
            print("UI52: ambiguous process identity at PID", entry.name, file=sys.stderr)
            sys.exit(1)
        if owner == uid:
            print("UI52: uninspectable runner-owned process at PID", entry.name, file=sys.stderr)
            sys.exit(1)
print("UI52: no observable active Editor or ambiguous relevant process.")
PY
}
verify() {
    [[ "$GITHUB_REPOSITORY" == IAFahim/studio && "$GITHUB_ACTOR" == "$UI52_OWNER" &&
       "$GITHUB_TRIGGERING_ACTOR" == "$UI52_OWNER" && "$GITHUB_EVENT_NAME" == push &&
       "$GITHUB_REF" == "$branch" && "$UI52_EVENT_DELETED" == false &&
       "$UI52_EVENT_AFTER" == "$GITHUB_SHA" && "$UI52_WORKFLOW_REF" == "IAFahim/studio/$workflow@$branch" &&
       "$GITHUB_SHA" =~ ^[0-9a-f]{40}$ ]] || die "Only the owner-reviewed exact push branch may run."
    local tip
    tip=$(git ls-remote --exit-code --refs https://github.com/IAFahim/studio.git "$branch") || die "Cannot verify live branch tip."
    [[ "$tip" == "$GITHUB_SHA"$'\t'"$branch" && "$(git rev-parse HEAD)" == "$GITHUB_SHA" &&
       "$(git show -s --format=%P HEAD)" == "$base" ]] || die "Unexpected validation head or parent."
    local expected actual
    expected=$(printf 'A\t%s\n' "$workflow" "$script" "$helper" | LC_ALL=C sort)
    actual=$(git diff --name-status "$base" HEAD | LC_ALL=C sort)
    [[ "$actual" == "$expected" ]] || die "Validation branch contains an unexpected change."
    [[ "$(git ls-tree HEAD "$workflow" | cut -d' ' -f1)" == 100644 &&
       "$(git ls-tree HEAD "$script" | cut -d' ' -f1)" == 100755 &&
       "$(git ls-tree HEAD "$helper" | cut -d' ' -f1)" == 100644 &&
       "$(git hash-object "$helper")" == d3b7200d0c059d82ae95a15b43d79771fd122002 &&
       "$(git rev-parse "HEAD:$helper")" == d3b7200d0c059d82ae95a15b43d79771fd122002 ]] ||
        die "Unexpected validation file mode or helper."
    printf 'UI52_VALIDATED %s historical=%s\n' "$GITHUB_SHA" "$historical"
}

[[ "$#" == 1 ]] || die "Specify verify, run or check-idle."
verify
[[ "$1" == verify ]] && exit 0
[[ "$RUNNER_OS" == Linux && "$RUNNER_ARCH" == X64 ]] || die "Historical Linux x64 diagnostic only."
if [[ "$1" == check-idle ]]; then idle; exit 0; fi
[[ "$1" == run ]] || die "Unexpected diagnostic mode."

control=$(pwd -P)
workspace=$(cd "$GITHUB_WORKSPACE" && pwd -P)
project="$workspace/$UI52_PROJECT"
reports="$UI52_REPORTS"
[[ "$control" == "$workspace/$UI52_CONTROL" &&
   "$UI52_CONTROL" == "ui52-control-$GITHUB_RUN_ID-$GITHUB_RUN_ATTEMPT" &&
   "$UI52_PROJECT" == "ui52-studio-$GITHUB_RUN_ID-$GITHUB_RUN_ATTEMPT" &&
   "$reports" == "$(cd "$RUNNER_TEMP" && pwd -P)/studio-ui52-$GITHUB_RUN_ID-$GITHUB_RUN_ATTEMPT" &&
   ! -L "$project" && -d "$project" && "$(cd "$project" && pwd -P)" == "$project" &&
   ! -L "$reports" && -d "$reports" ]] || die "Unexpected or linked scratch path."
for cmd in python3 git sha256sum; do command -v "$cmd" >/dev/null || die "Missing required tool: $cmd"; done

cd "$project"
[[ "$(git rev-parse HEAD)" == "$historical" &&
   "$(git rev-parse 'HEAD^{tree}')" == "$historical_tree" &&
   "$(git hash-object s)" == 2f73fc017cd35f1d14ff9ba5a80a2fc2823ec5b3 &&
   "$(git hash-object ProjectSettings/ProjectVersion.txt)" == 1ce7964afe769065bb094c5e6035c77d61d1f81e &&
   -z "$(git status --porcelain --untracked-files=no)" ]] || die "Historical checkout is not exact and clean."
[[ "$(git -C libs/tl.unity.ui rev-parse HEAD)" == 444dbb96d11f598c78010666367a140ebdcdcad9 &&
   "$(git -C libs/tl rev-parse HEAD)" == fe0d4ab39226c10af20fc7c74e05b584195abafd &&
   "$(git -C libs/inp rev-parse HEAD)" == 6ace6c07eb5470a729affad62ff9f550ac23c55c ]] ||
    die "Unexpected historical UI/TL/INP pin."
./s pins | tee "$reports/pins.log"
./s check | tee "$reports/packages.log"
git submodule status > "$reports/submodules.txt"

unity="$HOME/Unity/Hub/Editor/7000.0.0a22/Editor/Unity"
[[ -f "$unity" && -x "$unity" ]] || die "Historical installed Editor is absent; no installation or fallback."
export UNITY="$unity"
export STUDIO_UNITY_LOCK="${STUDIO_UNITY_LOCK:-$HOME/.studio-unity.lock}"
export STUDIO_UNITY_TIMEOUT=40m
unset S_TEST_FILTER S_TEST_PLATFORM
lock="$STUDIO_UNITY_LOCK"
[[ "$lock" == /* && "$lock" != / && "$lock" != */ &&
   "$(cd "$(dirname "$lock")" && pwd -P)" == "$(dirname "$lock")" ]] || die "Invalid shared lock path."
token="$GITHUB_REPOSITORY/$GITHUB_RUN_ID/$GITHUB_RUN_ATTEMPT/$GITHUB_SHA"
held=0
active=0
interrupted=0
uncertain=0
inner="$lock/ui52-inner"
owns_outer() {
    [[ "$held" == 1 && -d "$lock" && ! -L "$lock" &&
       -f "$lock/ui52-owner" && ! -L "$lock/ui52-owner" &&
       "$(cat "$lock/ui52-owner")" == "$token" &&
       ! -e "$inner" && ! -L "$inner" &&
       "$(find "$lock" -mindepth 1 -maxdepth 1 -printf '%f\n')" == ui52-owner ]]
}
guard_outer() {
    owns_outer || { uncertain=1; die "Shared lock ownership changed or private nested lock remains."; }
    idle || { uncertain=1; die "Cannot confirm native Editor is idle."; }
}
take_lock() {
    [[ ! -e "$lock" && ! -L "$lock" ]] || die "Shared Unity lock exists; not touching it."
    mkdir -- "$lock" || die "Shared Unity lock unavailable."
    held=1
    printf '%s\n' "$token" > "$lock/ui52-owner"
    guard_outer
    export STUDIO_UNITY_LOCK="$inner"
}
release_lock() {
    [[ "$active" == 0 && "$interrupted" == 0 && "$uncertain" == 0 ]] && owns_outer && idle ||
        { uncertain=1; return 1; }
    rm -- "$lock/ui52-owner" || { uncertain=1; return 1; }
    rmdir -- "$lock" || { uncertain=1; return 1; }
    held=0
}
on_signal() {
    interrupted=1
    printf 'UI52: interrupted; preserving owned shared lock and scratch.\n' >&2
    exit "$1"
}
on_exit() {
    local result=$?
    trap - EXIT
    if [[ "$held" == 1 ]]; then
        if ! release_lock; then
            printf 'UI52: retaining shared lock and scratch after uncertain exit.\n' >&2
            [[ "$result" != 0 ]] || result=1
        fi
    fi
    exit "$result"
}
trap 'on_signal 129' HUP
trap 'on_signal 130' INT
trap 'on_signal 143' TERM
trap on_exit EXIT
editor_header() {
    local log=$1
    [[ -s "$log" ]] || die "Missing actual Unity log: $log"
    grep -Eq '^Unity Editor version:[[:space:]]+7000\.0\.0a22 \(dbac4d68c4de\)[[:space:]]*$' "$log" ||
        die "Unexpected Editor version or revision in $log"
    if grep -iEq 'error (CS|BC)[0-9]+|scripts have compiler errors|aborting batchmode due to failure|no valid unity editor license' "$log"; then
        die "Compiler or license error in $log."
    fi
    if grep -E '(libs|Assets|(^|[[:space:]/\\])Packages[/\\]com\.iafahim\.(studio\.editor|py\.timeline))[/\\].*warning [A-Z]+[0-9]+' "$log"; then
        die "Project compiler warning in $log."
    fi
}
take_lock
version_code=0
active=1
"$unity" -version > "$reports/editor-version.txt" 2>&1 || version_code=$?
active=0
guard_outer
[[ "$version_code" == 0 ]] || die "Installed Editor version command failed."
grep -Eq '^(Unity Editor version:[[:space:]]+)?7000\.0\.0a22( \(dbac4d68c4de\))?[[:space:]]*$' "$reports/editor-version.txt" ||
    die "Installed Editor does not report the historical version."

run_setup() {
    local name=$1 command=$2 status=0
    guard_outer
    active=1
    STUDIO_LOG_DIR="$reports/$name" ./s "$command" > "$reports/$name-step.log" 2>&1 || status=$?
    active=0
    cat "$reports/$name-step.log"
    guard_outer
    [[ "$status" == 0 ]] || die "Original Studio $name step failed."
}
run_setup compile c
editor_header "$reports/compile/compile.log"
if [[ -e "$reports/compile/compile-menus.log" ]]; then editor_header "$reports/compile/compile-menus.log"; fi
run_setup demos d
editor_header "$reports/demos/demos-import.log"
editor_header "$reports/demos/demos-build.log"

verify_inputs() {
    [[ "$(git hash-object Packages/manifest.json)" == 037d2fc02d0a4a7a344b85bde2a6e7ba3974d838 &&
       "$(git hash-object Packages/packages-lock.json)" == 16ca3e5a16331b80c52ee17e49730e669ab44165 &&
       "$(git hash-object 'Assets/Samples/Tl Unity UI/0.3.0-preview.6/Menu/Tests/MenuTests.cs')" == 3c8855989e10a5838a940a41fc5e3d5094c856ea &&
       "$(git hash-object 'Assets/Samples/Tl Unity UI/0.3.0-preview.6/Inventory/Tests/InventoryTests.cs')" == 3523d17b2d94a3a0526a721743fa48a4751b50 ]] ||
        die "Historical package graph or actual imported strict test changed."
}
verify_inputs
cp Packages/manifest.json "$reports/manifest.json"
cp Packages/packages-lock.json "$reports/packages-lock.json"
test_failed=0
cohort() {
    local name=$1 filter=$2 status=0 verdict=0 mode_dir xml
    shift 2
    guard_outer
    active=1
    STUDIO_LOG_DIR="$reports/$name" S_TEST_PLATFORM=PlayMode S_TEST_FILTER="$filter" \
        ./s t > "$reports/$name-step.log" 2>&1 || status=$?
    active=0
    printf '%s\n' "$status" > "$reports/$name.exit"
    cat "$reports/$name-step.log"
    guard_outer
    verify_inputs
    shopt -s nullglob
    local dirs=("$reports/$name"/tests.*)
    shopt -u nullglob
    [[ "${#dirs[@]}" == 1 && -d "${dirs[0]}" && ! -L "${dirs[0]}" ]] ||
        die "Expected one actual test output directory for $name."
    mode_dir="${dirs[0]}"
    xml="$mode_dir/PlayMode.xml"
    if [[ -e "$mode_dir/prepare.log" ]]; then editor_header "$mode_dir/prepare.log"; fi
    if [[ -e "$mode_dir/prepare-menus.log" ]]; then editor_header "$mode_dir/prepare-menus.log"; fi
    editor_header "$mode_dir/PlayMode.log"
    python3 -B - "$xml" "$status" "$@" <<'PY' || verdict=$?
import datetime
import re
import sys
import xml.etree.ElementTree as ET
try:
    path, code, *expected = sys.argv[1:]
    code = int(code)
    root = ET.parse(path).getroot()
    cases = list(root.iter("test-case"))
    by_name = {case.attrib["fullname"]: case for case in cases}
    if len(cases) != len(expected) or len(by_name) != len(expected) or set(by_name) != set(expected):
        raise ValueError("exact selected cases not present once each")
    def timestamp(case, name):
        return datetime.datetime.fromisoformat(case.attrib[name].replace("Z", "+00:00"))
    selected = [by_name[name] for name in expected]
    for first, second in zip(selected, selected[1:]):
        if not (timestamp(first, "start-time") < timestamp(second, "start-time") and
                timestamp(first, "end-time") <= timestamp(second, "start-time")):
            raise ValueError("actual XML does not establish requested temporal order")
    passed = sum(case.attrib.get("result") == "Passed" for case in selected)
    failed = sum(case.attrib.get("result") == "Failed" for case in selected)
    if (passed + failed != len(selected) or
        any(int(root.attrib[key]) != n for key, n in (
            ("total", len(selected)), ("passed", passed), ("failed", failed),
            ("skipped", 0), ("inconclusive", 0))) or ((code == 0) != (failed == 0))):
        raise ValueError("unexpected NUnit totals, skipped/inconclusive test or command exit")
    for case in selected:
        name = case.attrib["fullname"]
        output = case.findtext("output") or ""
        print("UI52_ACTUAL_CASE", name, case.attrib["result"],
              case.attrib["start-time"], case.attrib["end-time"])
        if name.startswith("InventorySample."):
            line = re.search(r"Inventory allocation: UI code (\d+) B over (\d+) frames", output)
            if case.attrib["result"] != "Passed" or not line or int(line[1]) != 0 or int(line[2]) <= 0:
                raise ValueError("Inventory did not complete its original strict control")
            print(line[0])
        elif name.startswith("MenuSample."):
            line = re.search(r"Menu allocation: UI Toolkit panel update (\d+) B over (\d+) ticks \(largest (\d+) B\), warm-up (\d+) B over (\d+) ticks \(largest (\d+) B\)", output)
            if not line or int(line[2]) <= 0 or int(line[5]) <= 0:
                raise ValueError("Menu did not reach the original at-rest allocation measurement")
            if (int(line[1]) == 0) != (case.attrib["result"] == "Passed"):
                raise ValueError("Menu failure was not the original nonzero allocation assertion")
            print(line[0])
            if case.attrib["result"] == "Failed":
                failure = case.findtext("./failure/message") or ""
                if "the menu at rest allocates nothing in UI Toolkit's update" not in failure:
                    raise ValueError("Unexpected Menu failure, not the strict at-rest assertion")
                print(failure)
    print(f"UI52_COHORT selected={len(selected)} passed={passed} failed={failed}")
    sys.exit(1 if failed else 0)
except (OSError, KeyError, ValueError, ET.ParseError) as error:
    print("UI52_DIAGNOSTIC_INVALID:", error, file=sys.stderr)
    sys.exit(2)
PY
    case "$verdict" in
        0) [[ "$status" == 0 ]] || die "Unexplained command failure." ;;
        1) test_failed=1 ;;
        *) die "Diagnostic cohort did not qualify for interpretation." ;;
    esac
}

cohort menu-only "$menu" "$menu"
cohort inventory-menu "$inventory;$menu" "$inventory" "$menu"

verify_inputs
probe_dir=Assets/Editor/Ui52NativeDiagnostic
[[ ! -e "$probe_dir" && ! -L "$probe_dir" && ! -e "$probe_dir.meta" && ! -L "$probe_dir.meta" ]] ||
    die "Refusing to overwrite an existing scratch probe."
guard_outer
mkdir -p "$probe_dir"
cp "$control/$helper" "$probe_dir/Ui52PoolProbe.cs"
[[ "$(git hash-object "$probe_dir/Ui52PoolProbe.cs")" == d3b7200d0c059d82ae95a15b43d79771fd122002 ]] || die "Unexpected imported diagnostic source."
probe_code=0
active=1
"$unity" -batchmode -nographics -quit -projectPath "$project" \
    -executeMethod Studio.Diagnostics.Ui52PoolProbe.Run -logFile "$reports/pool-probe.log" || probe_code=$?
active=0
guard_outer
editor_header "$reports/pool-probe.log"
[[ "$probe_code" == 0 ]] || die "Native public pool probe failed."
python3 -B - "$reports/pool-probe.log" <<'PY'
import re
import sys
from pathlib import Path
lines = Path(sys.argv[1]).read_text(errors="replace").splitlines()
matches = [re.fullmatch(r"UI52_POOL_BYTES editor=7000\.0\.0a22 pointer=8 defaultCapacity=10 maxSize=32 releases=13 bytes=(\d+(?:,\d+){12})", line.strip()) for line in lines]
matches = [match for match in matches if match]
if len(matches) != 1:
    raise SystemExit("Missing or duplicate real public pool receipt.")
values = list(map(int, matches[0][1].split(",")))
print("UI52_ACTUAL_POOL_BYTES", values)
print("The twelfth-release byte count is a size discriminator only; it does not identify any TlRowDrag owner.")
PY
guard_outer
release_lock || die "Cannot safely release the owned shared lock."
printf '%s\n' "$token" > "$reports/cleanup-safe"
printf 'UI52: diagnostic completed; selected original cases only, not a full native gate. Strict failure=%s\n' "$test_failed"
exit "$test_failed"
