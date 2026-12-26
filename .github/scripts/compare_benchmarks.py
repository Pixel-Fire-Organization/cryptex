#!/usr/bin/env python3
"""Fails if a benchmark got slower, or allocates more, than in the commit that .github/benchmarks/baseline.json names.

The computers of GitHub differ by a factor of two, so stored times would be useless. This measures both versions on the
same computer instead, and measures again whatever looks slower. See Docs/Specs/Testing.md.
"""
import glob
import json
import os
import subprocess
import sys
import tempfile
from dataclasses import dataclass, field

REPOSITORY = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
PROJECT = "Tests/PerformanceTests"
BASELINE = os.path.join(REPOSITORY, ".github", "benchmarks", "baseline.json")

# A benchmark is slower if it needs this much more time in every round.
SLOWER = 1.25
ROUNDS = 4

# Allocations hardly vary, but the measurement adds a few bytes.
MORE_MEMORY = 1.02
MORE_BYTES = 64


class Problem(Exception):
    """The benchmarks could not be compared."""


@dataclass
class Result:
    time: float  # Nanoseconds, the median.
    memory: int  # Bytes.


@dataclass
class Comparison:
    ratios: dict = field(default_factory=dict)  # Name -> how many times slower, one number for each round.
    memory: dict = field(default_factory=dict)  # Name -> (bytes before, bytes now), only if there are more.
    missing: list = field(default_factory=list)
    new: list = field(default_factory=list)

    @property
    def slower(self):
        return sorted(name for name, ratios in self.ratios.items() if min(ratios) > SLOWER)

    @property
    def failed(self):
        return bool(self.slower or self.memory or self.missing)


def read_results(folder):
    files = glob.glob(os.path.join(folder, "results", "*-report-full-compressed.json"))
    if not files:
        raise Problem(f"There are no results in {folder}.")

    results = {}
    broken = []
    for path in files:
        with open(path, encoding="utf-8-sig") as file:
            benchmarks = json.load(file)["Benchmarks"]
        for benchmark in benchmarks:
            name = benchmark["FullName"].removeprefix("Cryptex.Benchmarks.Benchmarks.")
            statistics, memory = benchmark.get("Statistics"), benchmark.get("Memory")
            if statistics and memory:
                results[name] = Result(statistics["Median"], memory["BytesAllocatedPerOperation"])
            else:
                broken.append(name)
    if broken:
        raise Problem("These benchmarks failed: " + ", ".join(sorted(broken)))
    return results


def compare(measure, rounds=ROUNDS):
    """measure(version, names) returns the results of "baseline" or "current". No names means all benchmarks."""
    baseline, current = measure("baseline", None), measure("current", None)
    comparison = Comparison(missing=sorted(baseline.keys() - current.keys()), new=sorted(current.keys() - baseline.keys()))
    for name in sorted(baseline.keys() & current.keys()):
        old, new = baseline[name], current[name]
        comparison.ratios[name] = [new.time / old.time]
        if new.memory > old.memory * MORE_MEMORY + MORE_BYTES:
            comparison.memory[name] = (old.memory, new.memory)

    for number in range(1, rounds):
        suspects = comparison.slower
        if not suspects:
            break
        print(f"Measuring again: {', '.join(suspects)}", flush=True)
        # The other order, in case the computer gets slower or faster all the time.
        order = ("current", "baseline") if number % 2 else ("baseline", "current")
        results = {version: measure(version, suspects) for version in order}
        for name in suspects:
            comparison.ratios[name].append(results["current"][name].time / results["baseline"][name].time)
    return comparison


def report(comparison):
    lines = []
    for name in comparison.slower:
        rounds = ", ".join(f"{ratio - 1:+.0%}" for ratio in comparison.ratios[name])
        lines.append(f"- **{name}** is slower: {rounds}")
    lines += [f"- **{name}** allocates {new:,} bytes instead of {old:,}" for name, (old, new) in comparison.memory.items()]
    lines += [f"- **{name}** is missing" for name in comparison.missing]
    if lines:
        lines += ["", "If this is intended, put a commit with the new state into `.github/benchmarks/baseline.json`."]
    else:
        lines.append(f"No benchmark is more than {SLOWER - 1:.0%} slower than the baseline, and none allocates more.")

    lines += ["", "| Benchmark | Time compared with the baseline |", "|---|---:|"]
    lines += [f"| {name} | {' / '.join(f'{ratio - 1:+.1%}' for ratio in ratios)} |" for name, ratios in comparison.ratios.items()]
    lines += [f"| {name} | new |" for name in comparison.new]
    return "\n".join(lines) + "\n"


def run(*command, folder=REPOSITORY, output=None):
    print("> " + " ".join(command), flush=True)
    if subprocess.run(command, cwd=folder, stdout=output, check=False).returncode != 0:
        raise Problem(f"This command failed: {' '.join(command)}")


def main():
    results = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else "benchmark-results")
    os.makedirs(results, exist_ok=True)
    with open(BASELINE, encoding="utf-8-sig") as file:
        commit = json.load(file)["commit"]

    with tempfile.TemporaryDirectory() as temporary:
        # Outside of the repository, because BenchmarkDotNet looks for its project in all folders.
        checkout = os.path.join(temporary, "baseline")
        try:
            run("git", "fetch", "--depth", "1", "origin", commit)
        except Problem:
            print("Using the local copy of the commit, if there is one.")
        run("git", "worktree", "add", "--detach", checkout, commit)
        try:
            versions = {"baseline": checkout, "current": REPOSITORY}
            for folder in versions.values():
                run("dotnet", "build", PROJECT, "-c", "Release", "-v", "quiet", folder=folder)

            counts = {"baseline": 0, "current": 0}

            def measure(version, names):
                counts[version] += 1
                target = os.path.join(results, f"{version}-{counts[version]}")
                filters = ["*"] if names is None else [f"*.{name}" for name in names]
                with open(target + ".log", "w", encoding="utf-8") as log:
                    run("dotnet", "run", "--project", PROJECT, "-c", "Release", "--no-build", "--",
                        "--filter", *filters, "--exporters", "json", "--artifacts", target, folder=versions[version], output=log)
                return read_results(target)

            comparison = compare(measure)
        finally:
            run("git", "worktree", "remove", "--force", checkout)

    text = report(comparison)
    print(text)
    if "GITHUB_STEP_SUMMARY" in os.environ:
        with open(os.environ["GITHUB_STEP_SUMMARY"], "a", encoding="utf-8") as summary:
            summary.write("## Benchmarks\n\n" + text)
    return 1 if comparison.failed else 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except Problem as problem:
        sys.exit(f"Error: {problem}")
