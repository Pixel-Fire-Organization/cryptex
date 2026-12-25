# Cryptex

A .NET virtual machine and scripting engine library.

[![Build](https://github.com/Pixel-Fire-Organization/cryptex/actions/workflows/dotnet-build.yml/badge.svg)](https://github.com/Pixel-Fire-Organization/cryptex/actions/workflows/dotnet-build.yml)
[![Stress Tests & Benchmarks](https://github.com/Pixel-Fire-Organization/cryptex/actions/workflows/stress-and-benchmark.yml/badge.svg)](https://github.com/Pixel-Fire-Organization/cryptex/actions/workflows/stress-and-benchmark.yml)

## Overview

Cryptex is a .NET virtual machine library that provides a full instruction set for integer and floating-point arithmetic, bitwise operations,
conditional jumps, and memory management. Scripts are serialized with [MessagePack](https://github.com/MessagePack-CSharp/MessagePack-CSharp) and
executed by a lightweight stack-less VM.

## Projects

| Project              | Description                                               |
|----------------------|-----------------------------------------------------------|
| `Cryptex`            | Core VM library — instruction set, executor, memory model |
| `Cryptex.Test`       | xUnit unit and stress tests                               |
| `Cryptex.Benchmarks` | BenchmarkDotNet benchmarks for every instruction          |
| `Cryptex.AotTest`    | Checks that CI builds with Native AOT and runs            |
| `Cryptex.Cli`        | The command line tool `cryptex`                           |
| `Cryptex.Cli.Tests`  | End-to-end tests of the tool                              |
| `CryptexTester`      | Console app for manual testing                            |
| `Cryptex.Compiler`   | Code generation that all source languages share           |
| `Cryptex.Compiler.Tests` | Its tests, with a second small language               |
| `JavaScriptTranspiler` | Compiles a subset of JavaScript into Cryptex scripts    |
| `Cryptex.TranspilerTesting` | Shared tests and scenarios for every source language  |
| `JavaScriptTranspiler.Tests` | Parser and compiler tests                         |

## Command line

```bash
cryptex compile script.js     # also .casm, text assembly
cryptex run script.crx
```

See [Command line](Docs/Specs/CommandLine.md) for all commands and options.

## JavaScript

```csharp
Script script = ScriptCompiler.Compile(source);
new Executor(script).ExecuteScript();
```

Or run a file: `dotnet run --project Cryptex.Cli -- run script.js`. The [exit codes](Docs/Specs/CommandLine.md#errors-and-exit-codes) are the
script's `return` value, or 1 to 5 for a failure.

Supported:

- `let` and `const`, with an initial value and block scoping
- integers (unbounded), decimals, strings and booleans
- `+ - * %`, `& | ^ ~` and `<< >>` on integers, `+ - * /` on decimals
- comparisons, `&& || !`, assignment, compound assignment, `++ --`
- `if`, `while`, `do`, `for`, `break`, `continue`
- `console.log` with one integer, decimal or string argument
- top-level `return` with an optional integer literal, which sets the exit code

Differences from JavaScript:

- A variable keeps the type it was declared with. `10` is an integer and `10.0` is a decimal; an integer literal is
  converted where a decimal is expected, but integer and decimal variables cannot be mixed.
- Bitwise operators and shifts are not cut to 32 bits, so `1 << 40` is 1099511627776. A negative shift amount stops the
  script.
- Integers cannot be divided, because the VM would drop the remainder.
- `&&` and `||` can only be used as values when both sides are booleans.

Anything else, including functions, arrays, objects, string operations and hooks, is rejected with a
`ScriptCompileException` that gives the line and column. Code that is not valid JavaScript fails with a
`JavaScriptASTParseException`, also with line and column.

## CI / Workflows

| Workflow                                                                | Trigger | What it does                                                             |
|-------------------------------------------------------------------------|---------|--------------------------------------------------------------------------|
| [.NET Core Build](.github/workflows/dotnet-build.yml)                   | Push    | Restore → Build → Unit tests                                             |
| [Stress Tests & Benchmarks](.github/workflows/stress-and-benchmark.yml) | Push    | Stress tests + BenchmarkDotNet benchmarks; results uploaded as artifacts |
| [Native AOT](.github/workflows/aot.yml)                                 | Push    | AOT build of the library and front ends on four platforms, then runs it  |
| [Publish](.github/workflows/publish-cryptex-lib.yml)                    | Manual  | AOT publish for win-x64, linux-x64, osx-arm64, osx-x64                   |

## Stress Tests

Stress tests live in `Cryptex.Test/StressTests/` and are tagged `[Trait("Category", "Stress")]`.  
They verify that every instruction produces **consistent results** under extreme conditions:

- Very large integer values (up to `BigInteger.Pow(2, 127)`)
- 10_000-iteration VM loops testing convergence and loop termination
- Edge cases: zero masks, double negation, all-bits-set patterns

Run locally:

```bash
dotnet test --configuration Release --filter "Category=Stress"
```

## Benchmarks

Benchmarks are in `Cryptex.Benchmarks/` and use [BenchmarkDotNet](https://benchmarkdotnet.org/).  
Each instruction has a dedicated `[Benchmark]` method. Results are exported as JSON and Markdown, uploaded as GitHub Actions artifacts, and written to the workflow job summary.

The benchmark runner enforces a **10 % maximum relative error** threshold — if measurements for any instruction are too noisy the CI step fails.

Run locally (full precision):

```bash
dotnet run --project Cryptex.Benchmarks --configuration Release -- --filter *
```

Run quickly (dry mode):

```bash
dotnet run --project Cryptex.Benchmarks --configuration Release -- --filter * --job dry
```

## Build

```bash
dotnet restore
dotnet build --configuration Release
dotnet test --configuration Release
```
