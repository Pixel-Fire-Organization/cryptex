---
name: write-unit-tests
description: Guides writing xUnit unit tests for Cryptex VM instructions. Use when creating or updating test files in Tests/UnitTests, or when asked to add tests for an instruction.
metadata:
  author: Pixel-Fire-Organization
  version: "1.0"
---

# Write Unit Tests for Cryptex

Follow this guide when writing or updating xUnit tests in `Tests/UnitTests`. Tests that take a source file to its result, start the tool or run for long belong to `IntegrationTests` or `StressTests`, see `Docs/Specs/Testing.md`.

## Test Framework

- **xUnit 2.9.3** — use `[Fact]` for parameterless tests and `[Theory]` + `[InlineData]` for data-driven tests.
- **coverlet.collector** is configured for coverage; no extra setup needed.
- No mocking framework is used — test against the real VM.

## File and Class Structure

| Convention | Example |
|-----------|---------|
| Test file location | `Tests/UnitTests/Cryptex/InstructionsTests/<Name>InstructionTest.cs` |
| Test class name | `<Name>InstructionTest` (e.g., `AddInstructionTest`) |
| Test class modifier | `public sealed class` |
| Namespace | `Cryptex.Test.InstructionsTests` |
| Test method name | `Test<Instruction>_<Scenario>` (e.g., `TestAdd_CorrectValues`) |

## Script Model Overview

Scripts are built from structured objects — not text strings:

- `ScriptInstruction(OpCodes code, ScriptInstructionArgument[] args)` — represents a single instruction.
- `ScriptInstructionArgument(int value, InstructionArgumentType type)` — a typed argument.
  - `InstructionArgumentType.MemoryAddress` — `value` is the memory slot index (e.g., `1` for `$1`).
  - `InstructionArgumentType.Constant` — `value` is the index into the script's constants table.
  - `InstructionArgumentType.Label` — `value` is the index of an instruction in the same chunk.
  - `InstructionArgumentType.Empty` — no argument (use `ScriptInstructionArgument.Default`).
- `ScriptChunk(string chunkName, ScriptInstruction[] instructions)`
- `Script(string scriptName, ScriptChunk[] chunks, VMValue[] constants)`

The helpers in `Args` (`Mem`, `Const`, `Label`, `Build`) make these shorter.

## Standard Test Pattern

Every instruction test follows this pattern:

```csharp
// 1. Build script
Script script = Args.Build("script",
    [VMValue.FromInteger(5), VMValue.FromInteger(6)],
    new ScriptInstruction(OpCodes.Load, [Args.Mem(1), Args.Const(0)]),
    new ScriptInstruction(OpCodes.Load, [Args.Mem(2), Args.Const(1)]),
    new ScriptInstruction(OpCodes.Add, [Args.Mem(1), Args.Mem(2)]));

// 2. Execute
Executor executor = new Executor(script);
Assert.True(executor.ExecuteScript());   // or Assert.False for error cases

// 3. Read memory and assert
Assert.Equal(VMValue.FromInteger(11), executor.GetValueInMemory(1));
```

## Required Test Cases for Every Instruction

Each instruction (and each variant, e.g., `Add` and `AddF`) must have tests for:

| Scenario | Expected `ExecuteScript()` result | Notes |
|----------|------------------------------------|-------|
| Correct values (happy path) | `true` | Verify output memory slot(s) |
| Wrong argument type (e.g., `Constant` where `MemoryAddress` is expected) | `false` | Memory unchanged |
| Too few arguments | `false` | Memory unchanged |
| Too many arguments | `false` | Memory unchanged |
| No arguments (empty args array) | `false` | Memory unchanged |
| Instruction-specific edge cases | varies | e.g., division by zero, overflow |

## Naming Test Methods

Use the pattern `Test<Instruction>_<Scenario>`:

```
TestAdd_CorrectValues
TestAddf_CorrectValues
TestAdd_ArgumentNotMemory
TestAdd_TooFewArguments
TestAdd_TooMuchArguments
TestAdd_NoArguments
```

## Memory Slot Conventions

- Memory slots are addressed by integer index (e.g., slot `1`, slot `2`) in `ScriptInstructionArgument`.
- `GetValueInMemory(int)` returns a `VMValue`. Compare it with `VMValue.FromInteger`, `FromFloat` or `FromString`.
- An empty slot is `VMValue.Undefined`.
- To check which error code a script stopped with, use `ErrorOutput`.

## GlobalUsings

`Tests/UnitTests/Cryptex` has a `GlobalUsings.cs` to import common namespaces. Check it before adding redundant `using` directives.

## Running Tests

```bash
# Run all tests
dotnet test --configuration Release

# Run the unit tests
dotnet test Tests/UnitTests --configuration Release

# Run a specific test class
dotnet test --configuration Release --filter "FullyQualifiedName~AddInstructionTest"

# Run a single test method
dotnet test --configuration Release --filter "FullyQualifiedName~AddInstructionTest.TestAdd_CorrectValues"
```

