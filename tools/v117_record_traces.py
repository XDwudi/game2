"""Record the nine runs the packaged p1.1.7 replays, again after every change of the configuration.

python tools/v117_record_traces.py record          choose seeds, record twice, verify, write evidence/v117/balance/
python tools/v117_record_traces.py check           the written files are complete and belong to the live configuration
python tools/v117_record_traces.py check --replay  the same, and the simulator writes every file again byte for byte

`record` builds the simulator into a new directory, asks it for the seed of every route (`seeds`: the lowest seed from the
route's first one whose run meets the route's conditions, so the choice depends on the configuration alone), records every
route twice in separate processes and compares the bytes. Only when everything holds are the files of --out replaced.
--config and --out record another configuration elsewhere, for example a trial of other card slots.
"""
import argparse
import concurrent.futures
import json
import os
import shutil
import subprocess
import tempfile
import time
from pathlib import Path

if __package__:
    from . import replay_v117 as replay
else:
    import replay_v117 as replay

pack = replay.pack
evidence = replay.evidence
ROOT = pack.ROOT
SCHEMA = "v117-release-traces-1"
PROJECT = "tools/balance_sim/BalanceSim.csproj"
TOOL = f"tools/{pack.LINE}_record_traces.py"
WORK = f"artifacts/cache/{pack.LINE}/traces"
# The first seed looked at. The endless route starts at the seed of p1.1.6: a merge into a full row is rare, and that run has one.
FIRST_SEED = 5000
FIRST_SEEDS = {"D1_std_endless": 5347}
ROUTES = {replay.route_name(*row[:3]): row for row in replay.ROUTES}


def run_options(name):
    tier, starting_set, route, _ = ROUTES[name]
    options = ["--difficulty", tier, "--start-set", starting_set]
    return options + {"main": [], "endless": ["--endless"], "through-three": ["--through-three"]}[route]


class Simulator:
    def __init__(self, dll, config, folder):
        self.dll, self.config, self.folder = dll, config, folder

    @classmethod
    def build(cls, root, config, folder):
        """Compile the simulator with the rules code as it is now into its own new directory."""
        target = folder / "sim"
        with (folder / "build.log").open("wb") as log:
            subprocess.run(["dotnet", "build", str(root / PROJECT), "-c", "Release", "-o", str(target), "-nologo"],
                           cwd=root, stdout=log, stderr=subprocess.STDOUT, check=True)
        return cls(target / "BalanceSim.dll", config, folder)

    def run(self, mode, options, log, accept=(0,)):
        command = ["dotnet", str(self.dll), mode, "--config", str(self.config), *options, "--log", str(log)]
        done = subprocess.run(command, cwd=ROOT, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE, text=True,
                              encoding="utf-8", errors="replace")
        if done.returncode not in accept:
            tail = log.read_text(encoding="utf-8-sig", errors="replace")[-1500:] if log.exists() else ""
            raise RuntimeError(f"BalanceSim {mode} failed ({done.returncode}): {done.stderr[-1500:]}{tail}\nLog: {log}")
        return done.returncode

    def choose(self, name, first, count, threads):
        """The report of `seeds` for a route: its lowest usable seed from `first`, or None in "seed" when `count` seeds had none."""
        out = self.folder / f"seeds_{name}.json"
        self.run("seeds", [*run_options(name), "--need", ",".join(ROUTES[name][3]), "--first", str(first), "--count", str(count),
                           "--threads", str(threads), "--out", str(out)], self.folder / f"seeds_{name}.log", (0, 5))
        return pack.delivery.read_json(out)

    def record(self, name, seed, out):
        self.run("trace", ["--w9", "--full", *run_options(name), "--seed", str(seed), "--threads", "1", "--out", str(out)],
                 out.with_suffix(".log"))


def choose_seeds(sim, names, first_seeds, count, threads):
    """The report of `seeds` for every route. Four routes are searched at a time, each with a quarter of the threads."""
    def choose(name):
        started = time.monotonic()
        report = sim.choose(name, first_seeds.get(name, FIRST_SEED), count, max(1, threads // 4))
        if report["seed"] is None:
            raise ValueError(f"{name}: none of the {len(report['tried'])} seeds from {report['first']} meets "
                             f"{', '.join(report['need'])}; raise --max-seeds")
        print(f"{name}: seed {report['seed']} ({len(report['tried'])} played, {time.monotonic() - started:.0f} s)", flush=True)
        return report

    with concurrent.futures.ThreadPoolExecutor(max_workers=min(4, threads)) as pool:
        return dict(zip(names, pool.map(choose, names)))


def record_all(sim, seeds, folder, threads):
    """Every route in a process of its own. Returns the written files by route."""
    folder.mkdir(parents=True)
    paths = {name: folder / replay.trace_file(name) for name in seeds}
    with concurrent.futures.ThreadPoolExecutor(max_workers=threads) as pool:
        for future in [pool.submit(sim.record, name, seed, paths[name]) for name, seed in seeds.items()]:
            future.result()
    return paths


def verify_traces(paths, config_path):
    """The recordings are complete, belong to this configuration and are the release routes in order."""
    config = pack.delivery.read_json(config_path)
    config_sha = pack.delivery.sha(config_path)
    traces = [replay.validated_trace(paths[name], config) for name in ROUTES]
    for name, trace in zip(ROUTES, traces):
        if trace["configSha256"] != config_sha:
            raise ValueError(f"{name} was recorded on another configuration")
    replay.require_routes(traces)
    return dict(zip(ROUTES, traces))


def manifest(paths, traces, config_path, first_seeds):
    rows = []
    for name, trace in traces.items():
        marks = replay.marks(trace)
        rows.append({"route": name, "file": paths[name].name, "sha256": pack.delivery.sha(paths[name]), "seed": trace["seed"],
                     "firstSeed": first_seeds.get(name, FIRST_SEED), "need": list(ROUTES[name][3]),
                     "steps": len(trace["steps"]), "terminalPhase": trace["terminalPhase"], "finalStage": trace["finalStage"],
                     "endlessStoppedAt": trace["endlessStoppedAt"], "milestones": replay.milestones(trace),
                     "marks": {mark: sum(m.endswith(":" + mark) for m in marks) for mark in replay.MARKS if any(m.endswith(":" + mark) for m in marks)}})
    return {"schema": SCHEMA, "configVersion": pack.VERSION, "configSha256": pack.delivery.sha(config_path),
            "tool": TOOL, "routes": rows}


def text(value):
    return (json.dumps(value, ensure_ascii=False, indent=2) + "\n").encode("utf-8")


def compare(first, second):
    for name in first:
        if first[name].read_bytes() != second[name].read_bytes():
            raise ValueError(f"{name}: two recordings of seed and configuration differ: {first[name]} {second[name]}")


def record(root, config_path, out, *, threads, count, first_seeds):
    config_sha = pack.delivery.sha(config_path)
    (root / WORK).mkdir(parents=True, exist_ok=True)
    folder = Path(tempfile.mkdtemp(prefix="run-", dir=root / WORK))
    print("Work folder:", folder, flush=True)
    sim = Simulator.build(root, config_path, folder)
    chosen = choose_seeds(sim, ROUTES, first_seeds, count, threads)
    seeds = {name: chosen[name]["seed"] for name in ROUTES}
    first = record_all(sim, seeds, folder / "first", threads)
    second = record_all(sim, seeds, folder / "second", threads)
    compare(first, second)
    print("Two recordings are byte for byte the same", flush=True)
    traces = verify_traces(first, config_path)
    files = {first[name].name: first[name].read_bytes() for name in ROUTES}
    files[replay.DIFF_NAME] = text(replay.config_diff(root, config_path))
    files[replay.MANIFEST_NAME] = text(manifest(first, traces, config_path, first_seeds))
    if pack.delivery.sha(config_path) != config_sha:
        raise ValueError("The configuration changed during the recording")
    out.mkdir(parents=True, exist_ok=True)
    for name, data in files.items():
        pending = out / (name + ".tmp")
        pending.write_bytes(data)
        os.replace(pending, out / name)
    return check(root, config_path, out)


def check(root, config_path, out, *, again=False, threads=4):
    listed = pack.delivery.read_json(out / replay.MANIFEST_NAME)
    first_seeds = {row["route"]: row["firstSeed"] for row in listed["routes"]}
    paths = {name: out / replay.trace_file(name) for name in ROUTES}
    unexpected = {p.name for p in out.glob(replay.PREFIX + "_*.json")} - {p.name for p in paths.values()} - {replay.DIFF_NAME, replay.MANIFEST_NAME}
    if unexpected:
        raise ValueError("Files that belong to no route: " + ", ".join(sorted(unexpected)))
    if listed != manifest(paths, verify_traces(paths, config_path), config_path, first_seeds):
        raise ValueError("The list of recordings differs from the files; record them again")
    if pack.delivery.read_json(out / replay.DIFF_NAME) != replay.config_diff(root, config_path):
        raise ValueError("The list of configuration differences is stale; record again")
    if again:
        (root / WORK).mkdir(parents=True, exist_ok=True)
        folder = Path(tempfile.mkdtemp(prefix="check-", dir=root / WORK))
        sim = Simulator.build(root, config_path, folder)
        compare(paths, record_all(sim, {row["route"]: row["seed"] for row in listed["routes"]}, folder / "again", threads))
        shutil.rmtree(folder)
    return listed


def seed_option(value):
    name, _, seed = value.partition("=")
    if name not in ROUTES or not seed.isdigit() or int(seed) > 0xffffffff:
        raise argparse.ArgumentTypeError("expected <route>=<seed> with a route of " + ", ".join(ROUTES))
    return name, int(seed)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest="command", required=True)
    for name, help_text in (("record", "Choose seeds, record all nine routes twice and write them"),
                            ("check", "Verify the written files without changing them")):
        p = sub.add_parser(name, help=help_text)
        p.add_argument("--config", default=str(ROOT / pack.delivery.CONFIG), help="Configuration file (default: the game's)")
        p.add_argument("--out", default=str(ROOT / replay.BALANCE), help="Folder of the recordings (default: evidence/v117/balance)")
        p.add_argument("--threads", type=int, default=8, help="Runs played at the same time")
        if name == "record":
            p.add_argument("--max-seeds", type=int, default=64, help="Seeds tried per route before giving up")
            p.add_argument("--first-seed", action="append", type=seed_option, default=[], metavar="ROUTE=SEED",
                           help="Look for this route from another seed on, repeatable")
        else:
            p.add_argument("--replay", action="store_true", help="Record every route once more and compare the bytes")
    args = parser.parse_args()
    config, out = Path(args.config).resolve(), Path(args.out).resolve()
    if args.command == "record":
        listed = record(ROOT, config, out, threads=args.threads, count=args.max_seeds, first_seeds={**FIRST_SEEDS, **dict(args.first_seed)})
    else:
        listed = check(ROOT, config, out, again=args.replay, threads=args.threads)
    print(json.dumps({"out": str(out), "configSha256": listed["configSha256"],
                      "routes": {row["route"]: [row["seed"], row["steps"], row["finalStage"]] for row in listed["routes"]}}))


if __name__ == "__main__":
    main()
