import sys
from collections import Counter
from xml.etree import ElementTree


def describe_run(path):
    result = ElementTree.parse(path).getroot()
    if result.tag != "test-run":
        raise ValueError("expected an NUnit test-run")
    counts = {
        name: int(result.attrib[name])
        for name in ("total", "passed", "failed", "skipped", "inconclusive")
    }
    cases = Counter(case.attrib.get("result") for case in result.iter("test-case"))
    expected = {name.capitalize(): count for name, count in counts.items() if name != "total" and count}
    if dict(cases) != expected or counts["total"] != sum(expected.values()):
        raise ValueError("NUnit summary and test cases disagree")
    summary = (
        "{passed} of {total} passed, {failed} failed, "
        "{skipped} skipped, {inconclusive} inconclusive"
    ).format(**counts)
    print(summary)
    accepted = {"Passed", "Skipped", "Skipped:Ignored", "Inconclusive"}
    return counts["passed"] > 0 and counts["failed"] == 0 and result.get("result") in accepted


if __name__ == "__main__":
    try:
        sys.exit(0 if describe_run(sys.argv[1]) else 1)
    except (ElementTree.ParseError, OSError, KeyError, ValueError) as error:
        print(f"invalid or missing NUnit results: {error}")
        sys.exit(1)
