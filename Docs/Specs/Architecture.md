# Architecture

The parts of Cryptex, how they depend on each other, and what happens to a script from source to result. Design sections 3 and 4.

## Components

| Component | Responsibility | Status | Spec |
|---|---|---|---|
| Composer | Build and edit scripts in code | [Built] | [Composer](Composer.md) |
| Script model | The script as data | [Built] | [Script model](ScriptModel.md) |
| Loader and serializer | Save and load scripts | [Built] | [Loading](Loading.md), [Binary format](BinaryFormat.md) |
| Validator | Reject bad scripts before they run | [Built] | [Validation](Validation.md) |
| Executor | Run chunks, hold the flags and the exit code | [Built] | [Execution](Execution.md) |
| Memory | Slots in pages | [Built] | [Memory](Memory.md) |
| Hooks | Application functions that scripts can call | [Built] | [Hooks](Hooks.md) |
| Transpiler front ends | Source languages to Cryptex | JavaScript, C#, Lua and Python subsets [Built] | [Transpiler](Transpiler.md) |
| Assembler | Text assembly to Cryptex, and back | [Built] | [Text assembly](Assembly.md) |
| Command line | Compile, check, run, inspect | [Built] | [Command line](CommandLine.md) |

## Dependencies

```mermaid
flowchart TD
    FE["Front ends and assembler"] --> COMP["Composer"]
    COMP --> MODEL["Script model"]
    LOAD["Loader"] --> MODEL
    LOAD --> VAL["Validator"]
    VAL --> MODEL
    VAL --> OPS["Opcode table"]
    EXE["Executor"] --> MODEL
    EXE --> OPS
    EXE --> MEM["Memory"]
    OPS --> INS["Instructions"]
    INS --> EXE
```

Two rules follow from the design:

- **Every language becomes a script through the composer.** Front ends and the assembler do not write bytes themselves, so the format can change in one place.
- **The runtime does not know about source languages.** The package `Cryptex` contains only the runtime, so an application that ships compiled scripts does not carry a JavaScript parser.

## Projects

| Project | Kind | Contents |
|---|---|---|
| `Cryptex` | Library, `net10.0` | The VM: model, composer, loader, validator, executor, hooks |
| `Cryptex.Native` | Library with Native AOT | C functions for [programs without .NET](NativeLibrary.md) |
| `Cryptex.Compiler` | Library, `net10.0` | Kinds and code generation, shared by all front ends |
| `CSharpTranspiler` | Library, `net10.0` | [C#](CSharp.md) front end |
| `JavaScriptTranspiler` | Console app, `net10.0` | JavaScript front end. Also runs a `.js` file. |
| `LuaTranspiler` | Library, `net10.0` | [Lua](Lua.md) front end |
| `PythonTranspiler` | Library, `net10.0`, with C code | [Python](Python.md) front end |
| `Cryptex.Cli` | Console app, `net10.0` | The [command line](CommandLine.md) tool `cryptex` |
| `CryptexTester` | Console app | Runs one fixed sample script, for trying things by hand |
| `Cryptex.Test` | xUnit | Unit and stress tests of the VM |
| `Cryptex.Cli.Tests`, `Cryptex.Compiler.Tests`, `Cryptex.Native.Tests` | xUnit | Tests of the tool, the shared code generation and the native library |
| `Cryptex.TranspilerTesting` | Library | [Tests](Testing.md#source-languages) that every source language passes |
| `Cryptex.PackageTest` | Console app, not in the solution | Uses the finished [packages](Distribution.md) |
| `CSharpTranspiler.Tests`, `JavaScriptTranspiler.Tests`, `LuaTranspiler.Tests`, `PythonTranspiler.Tests` | xUnit | Tests of the front ends |
| `Cryptex.Benchmarks` | BenchmarkDotNet | Speed of each instruction |
| `Cryptex.AotTest` | Console app | Built with Native AOT and run by CI |

Third-party packages in shipped code: MessagePack 3.1.9 (`Cryptex`), Acornima 1.9.6 (`JavaScriptTranspiler`), Roslyn 5.0.0 (`CSharpTranspiler`) and Loretta 0.2.13 (`LuaTranspiler`). `PythonTranspiler` contains the source of tree-sitter 0.27.3 and of its Python grammar 0.25.0.

## Life of a script

1. **Create.** A front end, the assembler or the application builds a `Script` with the composer.
2. **Save** (optional). `ScriptLoader.Save` writes a debug file, `SaveRelease` a signed release file.
3. **Load** (optional). `ScriptLoader.LoadAndValidate` verifies, reads and validates it.
4. **Validate.** A script that was compiled at run time skips the file, so the application calls `ScriptValidator.Validate` itself. The executor refuses a script that has not passed validation.
5. **Attach**, if the script declares [hooks](Hooks.md). `Executor.Attach` matches them with the registered ones. If one is missing, nothing runs.
6. **Run.** `new Executor(script).ExecuteScript()`.
7. **Read the result.** The return value, the exit code and the slots.

## Embedding Cryptex

```csharp
var composer = ScriptComposer.Create("hello");
var text = composer.AddConstant(VMValue.FromString("Hello"));

var script = composer
    .AddChunk("main", c => c
        .Emit(OpCodes.Load,
            new ScriptInstructionArgument(0, InstructionArgumentType.MemoryAddress),
            new ScriptInstructionArgument(text, InstructionArgumentType.Constant))
        .Emit(OpCodes.Print, new ScriptInstructionArgument(0, InstructionArgumentType.MemoryAddress))
        .Emit(OpCodes.Ret))
    .Build();

byte[] file = ScriptLoader.Save(script); // A debug file. See Builds and signing for release files.

Script? loaded = ScriptLoader.LoadAndValidate(file, out var validation, new ScriptLoadOptions { AllowDebugScripts = true });
if (loaded is null)
{
    foreach (var error in validation.Errors)
        Console.Error.WriteLine($"{error.Code}: {error.Message}");
    return;
}

var executor = new Executor(loaded) { Console = ScriptConsole.SystemConsole };
bool finished = executor.ExecuteScript();
Console.WriteLine($"finished: {finished}, exit code: {executor.GetExitCode()}");
```

Namespaces used: `Cryptex.VM.Composition`, `Cryptex.VM.Execution`, `Cryptex.VM.Execution.OperationCodes`, `Cryptex.VM.Execution.Scripts`, `Cryptex.VM.Execution.Scripts.Loaders`.

## Isolation

Each executor has its own memory, flags, console and exit code. A `Script` is only read while it runs. An application may therefore run several executors, each with its own memory, which is the design's answer to threading until [version 2](Version2.md).
