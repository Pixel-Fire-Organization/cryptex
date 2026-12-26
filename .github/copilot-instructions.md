# Copilot Instructions for Cryptex

## Project Overview

Cryptex is a .NET 10.0 virtual machine (VM) and scripting engine library written in C#. The main projects are:

- **Cryptex** — Core class library implementing the VM execution engine, instruction set, memory model, and data types. Targets `net10.0` with AOT (
  Ahead-of-Time) compilation support.
- **Cryptex.Test** — xUnit unit test project covering all instructions and VM components.
- **Cryptex.Compiler** and **Cryptex.Compiler.Tests** — the shared form of a program (`Tree/`), `KindResolver` and `CodeGenerator` for all source languages.
- **CSharpTranspiler** and **CSharpTranspiler.Tests** — compiles a subset of C# into scripts, and its tests. Rule: a script does what C# does, or it is refused.
- **JavaScriptTranspiler** and **JavaScriptTranspiler.Tests** — compiles a subset of JavaScript into scripts, and its tests.
- **LuaTranspiler** and **LuaTranspiler.Tests** — compiles a subset of Lua 5.4 into scripts, and its tests. Differences from Lua are listed in `Docs/Specs/Lua.md`.
- **PythonTranspiler** and **PythonTranspiler.Tests** — compiles a subset of Python 3 into scripts, and its tests. Differences are listed in `Docs/Specs/Python.md`. `Native/` has C code that the build compiles, so a C compiler is needed.
- **Cryptex.Cli** and **Cryptex.Cli.Tests** — the command line tool `cryptex`, and tests that start it as a process. `CRYPTEX_PROGRAM` names another program to test, such as the native one.
- **Cryptex.TranspilerTesting** — shared tests that every source language passes, see `Docs/Specs/Testing.md`.
- **Cryptex.Native** — native library with C functions (`cryptex.h`), built with Native AOT. `Cryptex.Native.Tests` tests it, also with a C program.
- **Cryptex.PackageTest** — small program that CI builds against the finished packages `Cryptex` and `Cryptex.Cli`. Not in the solution.
- **Cryptex.AotTest** — small program that CI builds with Native AOT and runs.
- **Cryptex.Benchmarks** — BenchmarkDotNet benchmarks for every instruction.
- **CryptexTester** — Console application for manually exercising the library.

## Architecture

### Core VM (`Cryptex/VM/`)

- **`Execution/`** — `Executor`, `ExecutorLimits`, `ExecutorMemory`, `ConstantsBlock`, `VMValue`
- **`Execution/OperationCodes/`** — `OpCodes` and `OpCodeInfo`, the table of operand types and implementations
- **`Execution/Scripts/`** — Script model:
    - `Script` — top-level container, holds `ScriptChunk[]`, `ScriptName`, `EntryPoint` (a chunk index), `VMVersion`, `BuildType`
    - `ScriptChunk` — block of `ScriptInstruction[]`, found by its index. The name is debug data and may be null.
    - `ScriptInstruction` — a single opcode + `ScriptInstructionArgument[]`
    - `ScriptInstructionArgument` — typed argument: `Value` (int) + `InstructionArgumentType` (`Empty`, `Constant`, `MemoryAddress`, `Label`)
    - `Loaders/ScriptLoader` — loads, validates and saves binary script files
    - `Validation/ScriptValidator` — finds all problems of a script before it runs
- **`Execution/Instructions/`** — All instructions implement `IInstruction` (`OpCode` and `Execute(ScriptInstruction, Executor)`),
  grouped by category:
    - `MathInstructions/` — `Add`, `Sub`, `Mul`, `Div`, `Inc`, `Dec` (and float variants `AddF`, `SubF`, etc.; and immediate variants `AddImm`,
      `SubImm`, `MulImm`, `DivImm`, `Mod`, `ModImm`), `IToF`, `FToI`, `Pow`, `Neg`, `Abs`, `Min`, `Max`
    - `BitwiseInstructions/` — `And`, `Or`, `Xor`, `Not`, `Shl`, `Shr`, `ShlMem`, `ShrMem`
    - `MemoryInstructions/` — `Load`, `Free`, `Swap`, `Type`
    - `ArrayInstructions/` — `ArrCreate`, `ArrAccess`, `ArrSet`, `ArrLen`, `ArrFree`
    - `StringInstructions/` — `StrCreate`, `StrSub`, `StrAppend`, `StrFree`, `StrNum`, `StrChar`, `NumStr`, `StrLen`, `StrCmp`, `StrFind`
    - `VMControlInstructions/` — `Nop`, `Exit`, `Crash`, `Term`, `GetError`
    - `IntegratedFunctionInstructions/` — `Print`, `Read`, `ReadLine`, `Random`, `RandomF`
    - `LogicInstructions/` — `Cmp`, `Jmp`, `Jeq`, `Jnq`, `Jls`, `Jgr`, `Jge`, `Jle`, `JErr`
- **`Composition/`** — `ScriptComposer` and `ScriptChunkComposer`, which build scripts in code
- **`Assembler/`** — `ScriptAssembler` and `ScriptDisassembler` for text assembly (`.casm`)
- **`Hooks/`** — `Hook` and its typed variants, `HookRegistry`, `HookSignature`: functions of the host that scripts call with `exec`
- **Argument notation** (used in opcode docs and assembly):
    - `X, Y, Z` — constants fetched from the **Constants Block** (integer index into the script's constant table)
    - `$A, $B, $C` — memory address arguments (`InstructionArgumentType.MemoryAddress`)
    - `L` — index of an instruction in the same chunk (`InstructionArgumentType.Label`)
- **VM Flags** — two runtime flags managed by the executor:
    - `Compare` — set by `cmp`; read and cleared by jump instructions; values: `None`, `Equals`, `Greater`, `Less`
    - `Error` — set by a recoverable error; cleared/transferred to memory by `geterror`

### Serialization

- Script files are binary: a `CRXB` header, then **MessagePack** data. See `Docs/Specs/BinaryFormat.md`.
- `ScriptMessagePack` reads and writes each field with `MessagePackReader` and `MessagePackWriter`. Do not use `MessagePackSerializer` or its
  attributes, because they cause AOT warnings.
- Use `ScriptLoader.LoadAndValidate(...)` to load scripts and `ScriptLoader.Save(...)` or `SaveRelease(...)` to save them. Loading refuses
  unsigned debug files unless `ScriptLoadOptions.AllowDebugScripts` is set.

### Documentation

- `Docs/Specs/` — how Cryptex works and why. `Design.md` holds the core ideas, `ImplementationGaps.md` what the code does differently.
- `Docs/OpCodes/` — per-opcode Markdown reference pages, organized by category (VM, Math, Memory, Bitwise, Logic, Function, String, Array).
- `Docs/OpCodes/OpCodes.md` — master opcode table with implementation status and VM version.
- `Docs/VM/VM Flags.md` — flag lifecycle documentation.
- `Docs/ErrorCodes.md` — all VM error codes and their messages.

### Error Handling

- `ErrorCodes.cs` — VM error code enumeration (e.g., `VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction`)
- `Exceptions/` — Custom exceptions: `VMRuntimeException`, `TerminateInstructionFoundException`

## Technology Stack

| Component      | Details                                                             |
|----------------|---------------------------------------------------------------------|
| Language       | C# 14, .NET 10.0                                                    |
| SDK            | .NET 10.0 SDK (build/CI)                                            |
| Test Framework | xUnit 2.9.3                                                         |
| Test Coverage  | coverlet.collector                                                  |
| Serialization  | MessagePack v3.1.9, reader and writer only (binary script format) |
| Code Quality   | JetBrains ReSharper InspectCode, `.editorconfig`                    |
| CI/CD          | GitHub Actions                                                      |
| Compilation    | Native AOT (win-x64, linux-x64; macOS is off until there is a self-hosted runner) |

## Coding Conventions

- **Nullable reference types** are enabled (`<Nullable>enable</Nullable>`).
- **Implicit usings** are enabled.
- **Unsafe code** is allowed in the `Cryptex` core library.
- Member naming follows the pattern:
    - Private fields: `m_camelCase` (e.g., `m_script`, `m_memory`)
    - Private constants / `internal const`: `UPPER_SNAKE_CASE` (e.g., `DEFAULT_HIGHEST_SLOT`)
    - Public properties and methods: `PascalCase`
- Classes and their members are `sealed` where possible.
- Instruction classes follow a consistent single-responsibility pattern — one class per opcode variant.
- All code style rules are enforced via `.editorconfig`.
- Make comments when absolutely nescessary. Comment only the `WHY` not the `WHAT`.
- **Never use visual separator comments** such as `// ── Section ────────────` or any comment whose sole purpose is decorative horizontal separation.
  Remove them on sight.

### SOLID Design

All C# code in `Cryptex` must follow SOLID principles:

- **Single Responsibility** — each class has exactly one reason to change. Instruction classes encapsulate exactly one opcode's behaviour.
- **Open/Closed** — add new behaviour by adding new classes; do not modify existing instruction implementations to support unrelated operations.
- **Liskov Substitution** — every `IInstruction` implementation must be substitutable for any other; the executor must not down-cast or type-check
  instances.
- **Interface Segregation** — `IInstruction` is intentionally minimal. Do not bloat it.
- **Dependency Inversion** — instructions depend on `Executor` (abstraction), not on concrete memory dictionaries or internal VM state directly.

### AOT Compatibility

The `Cryptex` library is part of programs with Native AOT, and of the native library `Cryptex.Native`. The following are **strictly forbidden**:

- `System.Reflection` APIs (`Type.GetMethod`, `MethodInfo.Invoke`, `Activator.CreateInstance`, etc.)
- `dynamic` keyword
- `System.Reflection.Emit` (no runtime IL generation)
- `System.Linq.Expressions` that compile to delegates at runtime
- Unbound generic type operations that cannot be resolved at compile time
- Any attribute or API that requires a runtime metadata manifest not trimmed by the AOT linker

When in doubt, check whether the API is tagged `[RequiresUnreferencedCode]` or `[RequiresDynamicCode]` in the .NET docs — if it is, do not use it.

### Instruction Reuse and Composition

**Never add a new opcode to implement a compound operation** that can already be expressed using existing opcodes. The VM instruction set is
intentionally minimal; complex algorithms must be composed from primitives.

> ✅ Correct — sum 10 elements: use `load`, `add`, `jmp`  
> ❌ Wrong — add a `SumArray` opcode to the VM

When reviewing a proposed new opcode ask: *"Can this be achieved by sequencing existing instructions?"*. If yes, reject the new opcode and document
the composition pattern instead.

### Instruction Performance

Instructions execute on every VM tick and lie in the hot path. Follow these rules:

- **No allocations in `Execute`** — avoid `new`, LINQ, `string.Format`, or `StringBuilder` inside `Execute()`; pre-compute or cache anything reusable.
- **No boxing** — do not cast value types to `object` inside `Execute()`.
- **Parse once** — read and validate arguments at the top of `Execute()`; do not re-read them in multiple branches.
- **Early exit on error** — throw `VMRuntimeException` as soon as invalid state is detected; do not continue partial execution.

## CI/CD Pipelines

| Workflow                                    | Trigger             | Purpose                                              |
|---------------------------------------------|---------------------|------------------------------------------------------|
| `.github/workflows/dotnet-build.yml`        | Push                | Restore, build (`Release`), and test                 |
| `.github/workflows/inspect-code.yml`        | Push                | Run ReSharper InspectCode; upload SARIF              |
| `.github/workflows/aot.yml`                 | Push                | Publish `Cryptex.AotTest`, `Cryptex.Cli` and `Cryptex.Native` with Native AOT, and test them |
| `.github/workflows/stress-and-benchmark.yml` | Push               | Stress tests, and benchmarks compared with the commit in `.github/benchmarks/baseline.json` |
| `.github/workflows/publish-cryptex-lib.yml` | `workflow_dispatch` | Publish the native library and the NuGet packages; create GitHub Release |

- All workflows run inside `mcr.microsoft.com/dotnet/sdk:10.0` container (or `actions/setup-dotnet@v4` for AOT matrix).
- The shared action `.github/actions/resharper-inspect/action.yml` encapsulates ReSharper execution and SARIF upload.
- Build and publish always use `--configuration Release`.

## Testing Conventions

- Every instruction (opcode) has a dedicated test class in `Cryptex.Test/InstructionsTests/`.
- Test class naming: `<Instruction>InstructionTest` (e.g., `AddInstructionTest`).
- Tests construct `ScriptInstruction[]` (with `ScriptInstructionArgument[]`), build a `ScriptChunk` and `Script`, create an `Executor`, call
  `ExecuteScript()`, and assert on memory slot values via `GetValueInMemory(int)`.
- Each instruction is tested for: correct values, wrong argument types, too few arguments, too many arguments, and no arguments.
- Use `Assert.True`/`Assert.False` for the `ExecuteScript()` return value; use `Assert.Equal` with a `VMValue` for memory slot content.
- No mocking frameworks are used — tests exercise the real VM.

## Key Build Commands

```bash
# Restore dependencies
dotnet restore

# Build in Release mode
dotnet build --configuration Release

# Run all tests
dotnet test --configuration Release

# Final verification — build with TreatWarningsAsErrors to surface AOT and nullable warnings
dotnet build Cryptex --configuration Release -p:TreatWarningsAsErrors=true

# AOT publish for a specific platform (example: linux-x64)
bash .github/scripts/pack-native.sh linux-x64 native
```

> **Important:** Always run the `TreatWarningsAsErrors` build as the final step before considering any C# change complete. AOT-incompatible APIs,
> unused nullability suppressions, and trim-unsafe calls will surface here and must be resolved before merging.

## Copilot Skills and Prompts Available

| File                                             | Purpose                                   |
|--------------------------------------------------|-------------------------------------------|
| `.github/skills/create-new-instruction/SKILL.md` | How to add a new VM instruction           |
| `.github/skills/write-csharp-code/SKILL.md`      | C# coding standards for this repo         |
| `.github/skills/write-unit-tests/SKILL.md`       | How to write xUnit tests for instructions |
| `.github/skills/github-cicd/SKILL.md`            | CI/CD workflow authoring guidance         |
| `.github/prompts/build-project.prompt.md`        | Prompt to build the project               |
| `.github/prompts/test-project.prompt.md`         | Prompt to run all tests                   |
| `.github/prompts/code-review.prompt.md`          | Prompt to perform a code review           |
