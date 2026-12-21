import re
import sys
from collections import Counter
from xml.etree import ElementTree


def graphics_cases(path):
    cases = []
    for case in ElementTree.parse(path).iter("test-case"):
        if case.get("result") != "Skipped":
            continue
        reason = case.findtext("reason/message") or ""
        if re.search(r"graphics device|compute shaders?|-nographics", reason, re.IGNORECASE):
            cases.append(case)
    if not cases:
        raise ValueError("no tests reported skipping for lack of graphics")
    return cases


def graphics_filter(path):
    methods = set()
    for case in graphics_cases(path):
        method = case.attrib["classname"] + "." + case.attrib["methodname"]
        if not re.fullmatch(r"[A-Za-z0-9_+.]+", method):
            raise ValueError(f"unexpected graphics test name {method}")
        methods.add(method)
    return ";".join(sorted(methods))


def describe_run(path, required):
    result = ElementTree.parse(path).getroot()
    if result.tag != "test-run":
        raise ValueError("expected an NUnit test-run")
    counts = {
        name: int(result.attrib[name])
        for name in ("total", "passed", "failed", "skipped", "inconclusive")
    }
    cases = list(result.iter("test-case"))
    outcomes = Counter(case.attrib.get("result") for case in cases)
    expected = {name.capitalize(): count for name, count in counts.items() if name != "total" and count}
    if dict(outcomes) != expected or counts["total"] != sum(expected.values()):
        raise ValueError("NUnit summary and test cases disagree")
    summary = (
        "{passed} of {total} passed, {failed} failed, "
        "{skipped} skipped, {inconclusive} inconclusive"
    ).format(**counts)
    passed = {case.get("fullname") for case in cases if case.get("result") == "Passed"}
    missing = [name for name in required if name not in passed]
    print(summary)
    if missing:
        print(f"Required tests did not pass: {', '.join(missing)}")
    failures = [case.get("fullname", "(unnamed)") for case in cases if case.get("result") == "Failed"]
    for name in failures[:15]:
        print(f"Failed test: {name}")
    unresolved = [case.get("fullname", "(unnamed)") for case in cases if case.get("result") == "Inconclusive"]
    for name in unresolved[:15]:
        print(f"Inconclusive test: {name}")
    failed_suites = [suite for suite in result.iter("test-suite") if suite.get("result", "").startswith("Failed")]
    direct = [suite for suite in failed_suites if suite.get("site") != "Child"]
    for suite in direct[:15]:
        name = suite.get("fullname") or suite.get("name") or "(unnamed)"
        site = suite.get("site")
        phase = f" during {site}" if site else ""
        message = (suite.findtext("failure/message") or "").strip().partition("\n")[0]
        print(f"Test suite {name} failed{phase}" + (f": {message}" if message else ""))
    accepted = {"Passed", "Skipped", "Skipped:Ignored"}
    if result.get("result") not in accepted:
        print(f"NUnit reported {result.get('result', '(missing result)')}")
        return False
    return counts["passed"] > 0 and not (missing or failures or failed_suites or unresolved)


if __name__ == "__main__":
    try:
        if sys.argv[1] == "--graphics-filter":
            print(graphics_filter(sys.argv[2]))
        elif sys.argv[1] == "--verify-graphics":
            required = [case.attrib["fullname"] for case in graphics_cases(sys.argv[2])]
            sys.exit(0 if describe_run(sys.argv[3], required) else 1)
        else:
            sys.exit(0 if describe_run(sys.argv[1], sys.argv[2:]) else 1)
    except (ElementTree.ParseError, OSError, KeyError, ValueError) as error:
        print(f"invalid or missing NUnit results: {error}")
        sys.exit(1)
