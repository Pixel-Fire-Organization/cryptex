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
| `Cryptex.Native`     | Native library for C, C++, Rust and others                |
| `Cryptex.Native.Tests` | Its tests, and a C program that uses it                 |
| `Cryptex.AotTest`    | Checks that CI builds with Native AOT and runs            |
| `Cryptex.Cli`        | The command line tool `cryptex`                           |
| `Cryptex.Cli.Tests`  | End-to-end tests of the tool                              |
| `CryptexTester`      | Console app for manual testing                            |
| `Cryptex.Compiler`   | Code generation that all source languages share           |
| `Cryptex.Compiler.Tests` | Its tests, with a second small language               |
| `CSharpTranspiler`   | Compiles a subset of C# into Cryptex scripts              |
| `CSharpTranspiler.Tests` | Its tests                                             |
| `JavaScriptTranspiler` | Compiles a subset of JavaScript into Cryptex scripts    |
| `LuaTranspiler`      | Compiles a subset of Lua 5.4 into Cryptex scripts         |
| `LuaTranspiler.Tests` | Its tests                                                |
| `PythonTranspiler`   | Compiles a subset of Python 3 into Cryptex scripts        |
| `PythonTranspiler.Tests` | Its tests                                             |
| `Cryptex.TranspilerTesting` | Shared tests and scenarios for every source language  |
| `JavaScriptTranspiler.Tests` | Parser and compiler tests                         |

## Command line

```bash
cryptex compile script.js     # also .cs, .lua, .py and .casm, text assembly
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

Supported are variables, arithmetic, conditions, loops, functions, arrays, strings, `console.log`, and hooks, which are
functions of the application. Every value has a kind that the compiler works out, so a variable cannot hold a number and
later a string. [Transpiler](Docs/Specs/Transpiler.md) lists everything that is supported and each difference from
JavaScript.

Anything else is rejected with a `ScriptCompileException` that gives the line and column. Code that is not valid JavaScript
fails with a `JavaScriptASTParseException`, also with line and column.

## C#

```csharp
Script script = CSharpTranspiler.Compilation.ScriptCompiler.Compile(source);
```

A script has statements at the top level or a method `Main`, and uses `int`, `long`, `decimal`, `bool`, `char`, `string`,
`BigInteger`, arrays and `List<T>`. It does what C# does, also when a number overflows, or it is refused. [C#](Docs/Specs/CSharp.md)
lists what is supported.

## Lua

```csharp
Script script = LuaTranspiler.Compilation.ScriptCompiler.Compile(source);
```

Lua 5.4 with numbers, strings, `nil`, lists, functions and hooks. Tables with keys are not supported, and a float is a
`decimal`. [Lua](Docs/Specs/Lua.md) lists what is supported and each difference.

## Python

```csharp
Script script = PythonTranspiler.Compilation.ScriptCompiler.Compile(source);
```

Python 3 with integers of any size, floats, strings, f-strings, `None`, lists, slices, comprehensions, functions and hooks.
Type hints are optional, but checked. [Python](Docs/Specs/Python.md) lists what is supported and each difference.

## Packages

| Package       | Content                                                               |
|---------------|-----------------------------------------------------------------------|
| `Cryptex`     | The runtime, for applications                                         |
| `Cryptex.Cli` | The command line tool `cryptex`, a `dotnet` tool with all front ends |

[Distribution](Docs/Specs/Distribution.md) tells how to install them.

Programs that are not written in .NET use the [native library](Docs/Specs/NativeLibrary.md) of a release.

## CI / Workflows

| Workflow                                                                | Trigger | What it does                                                             |
|-------------------------------------------------------------------------|---------|--------------------------------------------------------------------------|
| [.NET Core Build](.github/workflows/dotnet-build.yml)                   | Push    | Restore → Build → Unit tests                                             |
| [Stress Tests & Benchmarks](.github/workflows/stress-and-benchmark.yml) | Push    | Stress tests + BenchmarkDotNet benchmarks; results uploaded as artifacts |
| [Native AOT](.github/workflows/aot.yml)                                 | Push    | AOT build of the library and front ends on four platforms, then runs it  |
| [Packages](.github/workflows/packages.yml)                              | Push    | Builds the NuGet packages, installs and uses them on Windows and Linux   |
| [Publish](.github/workflows/publish-cryptex-lib.yml)                    | Manual  | AOT publish for Windows and Linux, and the NuGet packages                |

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

The parser of the Python front end is written in C, so the build needs a C compiler: on Windows LLVM
(`winget install LLVM.LLVM`) and the C++ build tools of Visual Studio, on Linux `gcc` or `clang`. The tests also need Python
3.10 or later.

```bash
dotnet restore
dotnet build --configuration Release
dotnet test --configuration Release
```

## Licence

[MIT](LICENSE)
