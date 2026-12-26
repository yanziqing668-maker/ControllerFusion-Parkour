"""Compare two completed Demo18 capture folders and write P2 comparison metrics."""
import csv
import math
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / 'Library' / 'Demo18'
MODES = ('0', '8', '80', '81', '82', '83')
FIELDS = ('stage', 'state', 'fov', 'rush')
WAIT_SECONDS = 180


def wait_for_done(folder):
    marker = folder / 'done'
    deadline = time.monotonic() + WAIT_SECONDS
    while not marker.exists() and time.monotonic() < deadline:
        time.sleep(min(2.0, max(0.0, deadline - time.monotonic())))
    if not marker.exists():
        raise TimeoutError(f'{marker}: did not appear within {WAIT_SECONDS}s')


def read_run(folder, mode):
    csv_path = folder / f'{mode}.csv'
    txt_path = folder / f'{mode}.txt'
    if not csv_path.is_file() or not txt_path.is_file():
        raise FileNotFoundError(f'{folder}: missing {mode}.csv or {mode}.txt')
    with csv_path.open(newline='', encoding='utf-8-sig') as stream:
        reader = csv.DictReader(stream)
        if not reader.fieldnames:
            raise ValueError(f'{csv_path}: missing header')
        rows = list(reader)
        headers = set(reader.fieldnames)
    required = {'frame', *FIELDS, 'gcBytes', 'mainNs', 'drawCalls', 'elapsedMs'}
    missing = required - headers
    if missing:
        raise ValueError(f'{csv_path}: missing columns {sorted(missing)}')
    if not rows:
        raise ValueError(f'{csv_path}: no data rows')
    for frame, row in enumerate(rows, 1):
        try:
            actual_frame = int(row['frame'])
        except Exception as exc:
            raise ValueError(f'{csv_path}: invalid frame at row {frame}: {row.get("frame")!r}') from exc
        if actual_frame != frame:
            raise ValueError(f'{csv_path}: frame discontinuity at row {frame}: found {actual_frame}')
        for key, value in row.items():
            if key == 'state':
                continue
            try:
                number = float(value)
            except Exception as exc:
                raise ValueError(f'{csv_path}: nonnumeric {key} at frame {frame}: {value!r}') from exc
            if not math.isfinite(number):
                raise ValueError(f'{csv_path}: nonfinite {key} at frame {frame}: {value!r}')
    status = txt_path.read_text(encoding='utf-8-sig').split()
    if not status or status[0] != 'FINISH':
        raise ValueError(f'{txt_path}: expected FINISH, found {status!r}')
    try:
        finish_seconds = float(status[1].removesuffix('s'))
    except (IndexError, ValueError) as exc:
        raise ValueError(f'{txt_path}: missing/invalid finish time: {status!r}') from exc
    if not math.isfinite(finish_seconds) or finish_seconds < 0:
        raise ValueError(f'{txt_path}: invalid finish time: {finish_seconds}')
    exits = []
    for i, (previous, current) in enumerate(zip(rows, rows[1:]), start=2):
        if previous['state'] == 'PlayerWallRunningState' and current['state'] != previous['state']:
            exits.append((i, current['state']))
    triangles_col = next((c for c in ('triangles', 'triangleCount', 'triangleCounts') if c in headers), None)
    return {'path': csv_path, 'rows': rows, 'time': finish_seconds, 'exits': exits, 'triangles_col': triangles_col}


def stats(rows, column, multiplier=1.0):
    values = sorted(float(row[column]) * multiplier for row in rows[120:])
    if not values or values[0] < 0 or values[-1] == 0:
        raise ValueError(f'invalid or unavailable post-120 samples for {column}')
    n = len(values)
    median = (values[n // 2] if n % 2 else (values[n // 2 - 1] + values[n // 2]) / 2)
    pos = (n - 1) * .95
    lo = int(pos)
    p95 = values[lo] + (values[min(lo + 1, n - 1)] - values[lo]) * (pos - lo)
    return median, p95, sum(values) / n


def main(args):
    if len(args) != 3:
        print('usage: python Tools/PhaseD/check_p2.py <dirA> <dirB> <output.csv>', file=sys.stderr)
        return 2
    folder_a, folder_b = (ROOT / args[0], ROOT / args[1])
    output_path = Path(args[2])
    if not output_path.is_absolute():
        output_path = Path.cwd() / output_path
    if not folder_a.is_dir() or not folder_b.is_dir():
        print(f'ERROR: both input directories must exist under {ROOT}', file=sys.stderr)
        return 2
    try:
        wait_for_done(folder_b)
        if not (folder_a / 'done').is_file():
            raise FileNotFoundError(f'{folder_a / "done"}: missing completion marker')
        out_rows = []
        for mode in MODES:
            a = read_run(folder_a, mode)
            b = read_run(folder_b, mode)
            ra, rb = a['rows'], b['rows']
            first_diff = ''
            if len(ra) != len(rb):
                first_diff = f'frame-count {len(ra)} != {len(rb)}'
            else:
                for index, (x, y) in enumerate(zip(ra, rb), 1):
                    diffs = [key for key in FIELDS if x[key] != y[key]]
                    if diffs:
                        first_diff = f'frame {index}: ' + ', '.join(f'{key}={x[key]!r}/{y[key]!r}' for key in diffs)
                        break
            wall_ok = True
            for name, item in ((args[0], a), (args[1], b)):
                if mode != '0' and (len(item['exits']) != 2 or any(state != 'PlayerJumpingState' for _, state in item['exits'])):
                    wall_ok = False
                    if not first_diff:
                        first_diff = f'{name}: expected two wall exits directly to PlayerJumpingState; got {item["exits"]}'
            if not first_diff and a['time'] != b['time']:
                first_diff = f"finish {a['time']} != {b['time']}"
            passed = not first_diff and wall_ok
            metric_specs = [('gcBytes', 'gcBytes', 1.0), ('mainThreadMs', 'mainNs', 1e-6), ('drawCalls', 'drawCalls', 1.0), ('elapsedMs', 'elapsedMs', 1.0)]
            if a['triangles_col'] and b['triangles_col']:
                metric_specs.append(('triangles', 'triangles', 1.0))
            for metric, column, scale in metric_specs:
                acol = a['triangles_col'] if metric == 'triangles' else column
                bcol = b['triangles_col'] if metric == 'triangles' else column
                am, ap, _ = stats(ra, acol, scale)
                bm, bp, _ = stats(rb, bcol, scale)
                row = {
                    'mode': mode, 'framesA': len(ra), 'framesB': len(rb),
                    'finishSecondsA': f'{a["time"]:.6f}', 'finishSecondsB': f'{b["time"]:.6f}',
                    'finishDeltaSeconds': f'{b["time"] - a["time"]:.6f}',
                    'discardedFrames': 120, 'sampleFramesA': len(ra) - 120, 'sampleFramesB': len(rb) - 120,
                    'metric': metric, 'medianA': f'{am:.6f}', 'linearP95A': f'{ap:.6f}',
                    'medianB': f'{bm:.6f}', 'linearP95B': f'{bp:.6f}',
                    'meanDrawCallsA': '', 'meanDrawCallsB': '', 'meanTrianglesA': '', 'meanTrianglesB': '',
                    'wallExitsA': len(a['exits']), 'wallExitFramesA': '|'.join(str(f) for f, _ in a['exits']),
                    'wallExitsB': len(b['exits']), 'wallExitFramesB': '|'.join(str(f) for f, _ in b['exits']),
                    'passed': str(passed).lower(), 'firstDifference': first_diff,
                }
                if metric == 'drawCalls':
                    row['meanDrawCallsA'] = f'{stats(ra, "drawCalls")[2]:.6f}'
                    row['meanDrawCallsB'] = f'{stats(rb, "drawCalls")[2]:.6f}'
                if metric == 'triangles':
                    row['meanTrianglesA'] = f'{stats(ra, a["triangles_col"])[2]:.6f}'
                    row['meanTrianglesB'] = f'{stats(rb, b["triangles_col"])[2]:.6f}'
                out_rows.append(row)
        output_path.parent.mkdir(parents=True, exist_ok=True)
        columns = list(out_rows[0])
        with output_path.open('w', newline='', encoding='utf-8') as stream:
            writer = csv.DictWriter(stream, fieldnames=columns, lineterminator='\n')
            writer.writeheader()
            writer.writerows(out_rows)
        print(f'WROTE {output_path}; modes={len(MODES)}; rows={len(out_rows)}')
        for mode in MODES:
            selected = next(r for r in out_rows if r['mode'] == mode)
            print(f'{mode}: frames={selected["framesA"]}/{selected["framesB"]} finish={selected["finishSecondsA"]}/{selected["finishSecondsB"]} pass={selected["passed"]} firstDiff={selected["firstDifference"] or "none"}')
        return 0 if all(r['passed'] == 'true' for r in out_rows) else 1
    except Exception as exc:
        print(f'ERROR: {exc}', file=sys.stderr)
        return 1


if __name__ == '__main__':
    raise SystemExit(main(sys.argv[1:]))

