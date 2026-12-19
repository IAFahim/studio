import sys
from collections import Counter
from xml.etree import ElementTree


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
    accepted = {"Passed", "Skipped", "Skipped:Ignored"}
    return counts["passed"] > 0 and not (missing or failures or unresolved) and result.get("result") in accepted


if __name__ == "__main__":
    try:
        sys.exit(0 if describe_run(sys.argv[1], sys.argv[2:]) else 1)
    except (ElementTree.ParseError, OSError, KeyError, ValueError) as error:
        print(f"invalid or missing NUnit results: {error}")
        sys.exit(1)
