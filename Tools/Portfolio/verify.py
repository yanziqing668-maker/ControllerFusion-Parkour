"""Check the grapple capture and recompute the historical Unity Editor measurements."""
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


def verify_grapple():
    rows = records(ROOT / "docs/showcase/traces/grapple.csv")
    if [int(r["frame"]) for r in rows] != list(range(1, 491)):
        sys.exit("Incomplete grapple capture")
    changes = [(int(b["frame"]), b["state"]) for a, b in zip(rows, rows[1:])
               if a["state"] != b["state"]]
    expected = [(26, "PlayerDashingState")]
    for start, release in ((43, 102), (131, 180), (211, 257)):
        expected.extend([(start, "PlayerGrapplingState"), (release, "PlayerFallingState")])
        held = rows[start - 1:release - 1]
        if any(r["right_button"] != "True" or not r["anchor_z_m"] for r in held):
            sys.exit(f"Missing input or anchor during swing at frame {start}")
        free = rows[release - 1]
        if free["right_button"] != "False" or not (float(free["vy_mps"]) > 0 and float(free["vz_mps"]) > 0):
            sys.exit(f"Expected upward and forward velocity on release at frame {release}")
    expected.extend([(390, "PlayerRollingState"), (452, "PlayerSprintingState")])
    if changes != expected:
        sys.exit(f"Unexpected grapple sequence: {changes}")
    for row in rows[460:]:
        if (row["sprint_clip"] != "Mvm_Boost" or float(row["clip_weight"]) != 1
                or float(row["reshape_weight"]) != 0):
            sys.exit(f"Unexpected sprint pose at frame {row['frame']}")
    print("PASS  490 frames: three releases, landing roll and 30 frames of original sprint.")


def main():
    verify_grapple()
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
