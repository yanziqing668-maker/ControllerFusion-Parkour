"""Recompute the published measurements from two pairs of Unity Editor traces."""
import csv
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools" / "PhaseD"))
import check_p2


def records(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))


def main():
    check_p2.ROOT = ROOT / "docs" / "showcase" / "traces"
    check_p2.MODES = ("0", "8")
    for folder in ("p3view", "p3playback"):
        if not (check_p2.ROOT / folder / "done").is_file():
            sys.exit(f"Incomplete trace folder: {folder}")
    with tempfile.TemporaryDirectory() as temp:
        report = Path(temp) / "report.csv"
        code = check_p2.main(["p3view", "p3playback", str(report)])
        if code:
            return code
        if records(report) != records(ROOT / "docs/performance/P3Playback.csv"):
            sys.exit("Computed results differ from P3Playback.csv")
    print("PASS  6,095 frame pairs and all ten aggregate rows match the archived report.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
