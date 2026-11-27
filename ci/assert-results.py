"""Checks one leg's console log against the expected order of Loaded and NavigatedTo and writes results.json and summary.md."""
import argparse
import json
import re
import sys
from pathlib import Path

ROWS = [
    "push-animated",
    "push-not-animated",
    "pop-back-animated",
    "pop-back-not-animated",
    "modal-push-not-animated",
    "shell-push-not-animated",
]
BUG_ROWS = {"push-not-animated", "pop-back-not-animated"}

parser = argparse.ArgumentParser()
parser.add_argument("--leg", required=True)
parser.add_argument("--platform", required=True, choices=["iOS", "MacCatalyst", "Android"])
parser.add_argument("--variant", required=True, choices=["default", "legacy-renderer"])
parser.add_argument("--expect", required=True, choices=["bug", "clean", "observe"])
parser.add_argument("--log", required=True)
parser.add_argument("--out", required=True)
args = parser.parse_args()

log_path = Path(args.log)
log = log_path.read_text(errors="replace") if log_path.exists() else ""

start = re.search(r"C22 START platform=(\S+) variant=(\S+) maui=(\S+)(?: handler=(\S+))?", log)
rows = {
    match.group(1): {"order": match.group(2), "loadedBeforeNavigatedTo": match.group(3), "isLoadedAtNavigatedTo": match.group(4)}
    for match in re.finditer(r"C22 ROW (\S+) order=(\S*) loadedBeforeNavigatedTo=(\S+) isLoadedAtNavigatedTo=(\S+)", log)
}

checks = []


def check(name, expected, observed, passed):
    checks.append({"check": name, "expected": expected, "observed": observed, "passed": bool(passed)})


check("app ran to the end", "START and DONE markers", f"START={start is not None}, DONE={'C22 DONE' in log}", start is not None and "C22 DONE" in log)
check("platform", args.platform, start.group(1) if start else None, start is not None and start.group(1) == args.platform)
check("variant", args.variant, start.group(2) if start else None, start is not None and start.group(2) == args.variant)
check("Microsoft.Maui.Controls version", "11.0.10", start.group(3) if start else None, start is not None and re.match(r"11\.0\.10(\+|$)", start.group(3)))

if args.platform != "Android":
    expected_handler = "NavigationRenderer" if args.variant == "legacy-renderer" else "NavigationViewHandler"
    observed_handler = start.group(4) if start else None
    check("NavigationPage handler", expected_handler, observed_handler, observed_handler == expected_handler)

for row in ROWS:
    observed = rows.get(row, {}).get("loadedBeforeNavigatedTo")
    if args.expect == "observe":
        check(f"{row}: row ran", "True or False", observed, observed in ("True", "False"))
        continue
    expected = "False" if args.expect == "bug" and row in BUG_ROWS else "True"
    meaning = " (bug: NavigatedTo before Loaded)" if expected == "False" else ""
    check(f"{row}: loadedBeforeNavigatedTo", expected + meaning, observed, observed == expected)

folder = Path(args.out)
folder.mkdir(parents=True, exist_ok=True)
(folder / "results.json").write_text(json.dumps({"leg": args.leg, "expect": args.expect, "rows": rows, "checks": checks}, indent=2))

failed = [item["check"] for item in checks if not item["passed"]]
if failed:
    verdict = "**Leg failed:** " + "; ".join(failed)
    problems = [line for line in log.splitlines() if "C22 ERROR" in line or "C22 TIMEOUT" in line]
    if problems:
        verdict += "\n\n```text\n" + "\n".join(problems) + "\n```"
elif args.expect == "bug":
    verdict = (
        "**Bug reproduced: yes** (push-not-animated, pop-back-not-animated raise NavigatedTo before Loaded). "
        "**Control rows clean: yes** (push-animated, pop-back-animated, modal-push-not-animated, shell-push-not-animated raise Loaded first)."
    )
elif args.expect == "clean":
    verdict = "**Workaround clean: yes** (every row raises Loaded first with the legacy NavigationRenderer)."
else:
    navigated_first = [row for row in ROWS if rows.get(row, {}).get("loadedBeforeNavigatedTo") == "False"]
    verdict = "**Recorded, not gated.** Rows with NavigatedTo first: " + (", ".join(navigated_first) if navigated_first else "none") + "."

lines = [f"### Leg `{args.leg}` ({args.platform}, variant `{args.variant}`, expect `{args.expect}`)", "", verdict, "", "| Check | Expected | Observed | Result |", "| --- | --- | --- | --- |"]
for item in checks:
    lines.append(f"| {item['check']} | {item['expected']} | {item['observed']} | {'PASS' if item['passed'] else 'FAIL'} |")
lines += ["", "Observed event order per row:", "", "```text"]
lines += [f"{row}: {rows[row]['order']}" for row in ROWS if row in rows]
lines += ["```", ""]
summary = "\n".join(lines)
(folder / "summary.md").write_text(summary)
print(summary)
sys.exit(0 if all(item["passed"] for item in checks) else 1)
