# Testing

Tests, benchmarks and automation. Design section 14.4. [Built]

## Tests

| Project | Covers |
|---|---|
| `Cryptex.Test` | Every instruction, memory, executor, loader, binary format, validator, assembler, stress |
| `Cryptex.Cli.Tests` | The [command line](CommandLine.md) tool, started as a process |
| `Cryptex.Compiler.Tests` | Kinds and code generation, with a small language that only exists there |
| `Cryptex.Native.Tests` | The functions of the [native library](NativeLibrary.md). CI also uses the finished library in a C program. |
| `CSharpTranspiler.Tests` | The C# front end. The real compiler also has to accept every scenario. |
| `JavaScriptTranspiler.Tests` | The JavaScript front end |
| `LuaTranspiler.Tests` | The Lua front end. Every scenario also runs in the real Lua 5.4, from the package KeraLua. |
| `Cryptex.PackageTest` | The finished packages, in CI on Windows and Linux. See [Distribution](Distribution.md). |
| `PythonTranspiler.Tests` | The Python front end. Every scenario also runs in the real Python, so `python3` or `python` 3.10 or later must be installed. |
| `Cryptex.TranspilerTesting` | No tests of its own, but the shared tests for every source language |

`Cryptex.AotTest` is not a test project but a small program. CI builds it with Native AOT on each platform and runs it, because the tests above run only on the normal runtime. See [Distribution](Distribution.md).

```bash
dotnet test --configuration Release
dotnet test --configuration Release --filter "Category=Stress"
```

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

A test project needs three things for a language:

1. A class that implements `IFrontEnd`: the name, the file extension and the compile function.
2. An empty test class that derives from `FrontEndTest<TFrontEnd>`.
3. The source files, copied to the output folder:

| File in `Sources/<Name>` | Content |
|---|---|
| `Common/<scenario>.<extension>` | A common scenario in this language |
| `Common/<scenario>.unsupported` | Instead of the source file: why the language cannot express the scenario |
| `Own/<name>.<extension>` and `.expected` | A scenario that only this language has. Optional. |
| `rejected.txt` | Code that must not compile. Each case is a line `=== (line,column): message` with the source after it. |

The common scenarios are the `.expected` files in `Cryptex.TranspilerTesting/Sources/Common`. A test fails if a language has neither a source file nor a reason for one of them, so a new scenario cannot be forgotten.

```text
# A comment. This one says what the source has to do.
> a line of output
exit 7
variable total = 13
```

`Game::Add(int, int) -> int` and `Game::Announce(string)` are the hooks that scenarios can call.

Text assembly takes part as well. It has no variables or scopes, but it shows that each scenario works in the VM.

`Cryptex.AotTest` runs the scenarios of each front end once more in a Native AOT build. A new front end adds its class and files to `Cryptex.AotTest.csproj` and one line to `Program.cs`.

### Stress tests

They are marked with the category `Stress`, which the filter above selects. They use very large integers, loops with 10,000 rounds and extreme bit patterns.

## Benchmarks

`Cryptex.Benchmarks` uses BenchmarkDotNet and has a benchmark for every instruction. A new instruction needs one too.

```bash
dotnet run --project Cryptex.Benchmarks --configuration Release -- --filter "*"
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
| `dotnet-build.yml` | Every push | Restore, build, all tests |
| `aot.yml` | Every push | Native AOT builds of `Cryptex.AotTest`, the command line tool and the native library, and their checks |
| `inspect-code.yml` | Every push | ReSharper on the `Cryptex` project, results in GitHub's security tab |
| `stress-and-benchmark.yml` | Every push, or by hand | Stress tests, and benchmarks compared with the baseline |
| `packages.yml` | Every push | Builds the NuGet packages and uses them on Windows and Linux |
| `publish-cryptex-lib.yml` | By hand | See [AOT and distribution](Distribution.md) |
