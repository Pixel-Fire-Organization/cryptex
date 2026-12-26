# Testing

Tests, benchmarks and automation. Design section 14.4. [Built]

## Tests

Every type of test has its own project, so that each can run alone.

| Project | Type | What belongs there |
|---|---|---|
| `UnitTests` | Unit | One part, called directly: instructions, memory, executor, loader, validator, assembler, code generation, limits of the parsers, and the functions of the [native library](NativeLibrary.md) |
| `IntegrationTests` | Integration | From a source file to the result of the run, in every [source language](#source-languages). The [command line](CommandLine.md) tool, started as a process. Comparisons with the real language. |
| `StressTests` | Stress | Very large integers, loops with 10,000 rounds, extreme bit patterns and large sources |
| `PerformanceTests` | Performance | [Benchmarks](#benchmarks). A program, not run by `dotnet test`. |

Each has a folder for every part it tests, such as `Cryptex`, `Compiler` or `Python`.

```bash
dotnet test --configuration Release                       # unit, integration and stress
dotnet test Tests/UnitTests --configuration Release       # one type
dotnet test Tests/IntegrationTests --configuration Release --filter "FullyQualifiedName~PythonTranspiler"
```

For C#, the real compiler also has to accept every scenario. For Lua and Python, every scenario also runs in the real language: Lua 5.4 from the package KeraLua, and `python3` or `python` 3.10 or later, which must be installed. JavaScript is only compared with the expected results.

These are no test projects, but help with testing:

| Project | Purpose |
|---|---|
| `Cryptex.TranspilerTesting` | The tests that all source languages share. `IntegrationTests` runs them. |
| `Cryptex.AotTest` | A small program that CI builds with Native AOT on each platform and runs, because the tests run only on the normal runtime. See [Distribution](Distribution.md). |
| `Cryptex.PackageTest` | Uses the finished packages, in CI on Windows and Linux. Not in the solution, because it needs them. |

### What an instruction needs

The design requires point 2. The rest follows the contributor rules, except point 5, which is [Suggested]. One test class per instruction or family, with tests for:

1. The normal result.
2. **Each check that can fail**, one test per check. The design calls an instruction complete only with these.
3. Too few, too many and no operands, and wrong operand types.
4. The edges of its values: zero, negative, very large.
5. That a rejected instruction changed nothing.

Build test scripts with the helpers in `Args` (`Mem`, `Const`, `Label`, `Build`).

### Source languages

Every source language passes the same tests. They take a source file through the whole chain: compile, save, load, validate, run, and compare the output, the exit code and the variables of the first chunk.

A new language needs three things in `Tests/IntegrationTests`:

1. A class that implements `IFrontEnd`: the name, the file extension and the compile function.
2. An empty test class that derives from `FrontEndTest<TFrontEnd>`.
3. The source files, copied to the output folder:

| File in `Sources/<Name>` | Content |
|---|---|
| `Common/<scenario>.<extension>` | A common scenario in this language |
| `Common/<scenario>.unsupported` | Instead of the source file: why the language cannot express the scenario |
| `Own/<name>.<extension>` and `.expected` | A scenario that only this language has. Optional. |
| `rejected.txt` | Code that must not compile. Each case is a line `=== (line,column): message` with the source after it. |

The common scenarios are the `.expected` files in `Tests/Cryptex.TranspilerTesting/Sources/Common`. A test fails if a language has neither a source file nor a reason for one of them, so a new scenario cannot be forgotten.

```text
# A comment. This one says what the source has to do.
> a line of output
exit 7
variable total = 13
```

`Game::Add(int, int) -> int` and `Game::Announce(string)` are the hooks that scenarios can call.

Text assembly takes part as well. It has no variables or scopes, but it shows that each scenario works in the VM.

`Cryptex.AotTest` runs the scenarios of each front end once more in a Native AOT build. It takes the classes and files from `IntegrationTests`. A new front end needs a reference in the project file and one line in `Program.cs`.

## Benchmarks

`PerformanceTests` uses BenchmarkDotNet and has a benchmark for every instruction. A new instruction needs one too.

```bash
dotnet run --project Tests/PerformanceTests --configuration Release -- --filter "*"
```

A benchmark repeats a short script 1,000 times in one chunk, so its time in microseconds is about the time of one repetition in nanoseconds. That includes loading the operands. `exit`, `crash` and `term` end a script, so they run once.

### Comparison in CI

Every push compares the benchmarks with an older commit, the baseline. `.github/benchmarks/baseline.json` names it. The job fails if a benchmark

- takes more than 25 % longer than in the baseline, in four measurements,
- allocates more than 2 % (and 64 bytes) more,
- fails, or no longer exists.

Faster ones and new ones pass. The table with all results is in the summary of the job.

There are no stored times, because the computers of GitHub are too different: in 24 runs there were six processors, and the same benchmark took up to four times as long. `compare_benchmarks.py` therefore builds both versions and measures them on the same computer. Whatever looks slower is measured up to three more times, and passes if it is fast enough once.

**What it does not notice:** a slowdown of less than 25 %. One of more than about 50 % is noticed reliably, and between the two it depends on luck, because a single measurement can be 20 % off. An instruction is measured together with the ones that load its operands, so its own time has to grow by more than that.

**When to change the baseline:** set it to a commit that is already pushed, when

- something got slower or bigger on purpose. Say why in the pull request.
- something got faster, so that it stays fast.
- a benchmark itself changed or was removed, because the old and the new one do not measure the same.

The commit can be one of the same pull request. GitHub keeps it, also after a squash merge.

```bash
python3 .github/scripts/compare_benchmarks.py results     # the same comparison, about 10 minutes
```

## Automation

| Workflow | Starts | Does |
|---|---|---|
| `dotnet-build.yml` | Every push | Restore, build, unit and integration tests |
| `aot.yml` | Every push | Native AOT builds of `Cryptex.AotTest`, the command line tool and the native library, and their checks |
| `inspect-code.yml` | Every push | ReSharper on the projects in the folder `Cryptex`, results in GitHub's security tab |
| `stress-and-benchmark.yml` | Every push, or by hand | Stress tests, and benchmarks compared with the baseline |
| `packages.yml` | Every push | Builds the NuGet packages and uses them on Windows and Linux |
| `publish-cryptex-lib.yml` | By hand | See [AOT and distribution](Distribution.md) |
