"""Tests of compare_benchmarks.py with made-up results. python3 -m unittest discover .github/scripts"""
import json
import os
import tempfile
import unittest

from compare_benchmarks import Problem, Result, compare, read_results, report


def computer(baseline, *current):
    """Measures the same numbers each time for the baseline, and the next ones each time for the current version."""
    rounds = iter(current)

    def measure(version, names):
        results = baseline if version == "baseline" else next(rounds)
        return {name: Result(*result) for name, result in results.items() if names is None or name in names}

    return measure


class CompareTest(unittest.TestCase):
    def test_same_speed_passes(self):
        self.assertFalse(compare(computer({"A": (100, 400)}, {"A": (110, 410)})).failed)

    def test_faster_and_smaller_passes(self):
        self.assertFalse(compare(computer({"A": (100, 400)}, {"A": (10, 0)})).failed)

    def test_slower_in_every_round_fails(self):
        old, slow = {"A": (100, 400), "B": (100, 400)}, {"A": (150, 400), "B": (100, 400)}
        comparison = compare(computer(old, slow, slow, slow, slow))
        self.assertEqual(["A"], comparison.slower)
        self.assertEqual(4, len(comparison.ratios["A"]))
        self.assertIn("**A** is slower: +50%", report(comparison))

    def test_slower_once_passes(self):
        slow, normal = {"A": (150, 400)}, {"A": (101, 400)}
        self.assertFalse(compare(computer({"A": (100, 400)}, slow, slow, normal)).failed)

    def test_more_memory_fails(self):
        comparison = compare(computer({"A": (100, 1000)}, {"A": (100, 1100)}))
        self.assertTrue(comparison.failed)
        self.assertIn("allocates 1,100 bytes instead of 1,000", report(comparison))

    def test_missing_fails_and_new_passes(self):
        self.assertEqual(["A"], compare(computer({"A": (1, 0), "B": (1, 0)}, {"B": (1, 0)})).missing)
        comparison = compare(computer({"A": (1, 0)}, {"A": (1, 0), "B": (1, 0)}))
        self.assertFalse(comparison.failed)
        self.assertIn("| B | new |", report(comparison))


class ReadResultsTest(unittest.TestCase):
    def read(self, *benchmarks):
        with tempfile.TemporaryDirectory() as folder:
            os.mkdir(os.path.join(folder, "results"))
            if benchmarks:
                with open(os.path.join(folder, "results", "A-report-full-compressed.json"), "w", encoding="utf-8") as file:
                    json.dump({"Benchmarks": benchmarks}, file)
            return read_results(folder)

    def test_reads_time_and_memory(self):
        self.assertEqual({"A.B": Result(5, 7)}, self.read({"FullName": "Cryptex.Benchmarks.Benchmarks.A.B",
                         "Statistics": {"Median": 5}, "Memory": {"BytesAllocatedPerOperation": 7}}))

    def test_no_results_are_an_error(self):
        self.assertRaises(Problem, self.read)

    def test_failed_benchmark_is_an_error(self):
        self.assertRaisesRegex(Problem, "A.B", self.read, {"FullName": "A.B", "Statistics": None, "Memory": {}})


if __name__ == "__main__":
    unittest.main()
