# Cryptex documentation

Cryptex is a byte-code language and virtual machine that an application embeds so that scripts can control it.

## How to read these pages

[Design](Specs/Design.md) holds the core ideas and decides what Cryptex should be. The other pages work those ideas out in detail. If a page and the design disagree, the design wins.

The code does not match the design everywhere. Some of the difference is intended: the design describes the goal, not only what exists. Pages describe the designed behaviour first and put differences under **Current implementation**. "Current" means commit `d52e7f4`. All known differences are listed in [Implementation gaps](Specs/ImplementationGaps.md).

| Label | Meaning |
|---|---|
| [Built] | Works in the code today |
| [Planned] | Decided, but not working yet |
| [Proposed] | A suggestion in the design that has not been accepted |
| [Suggested] | An idea added while writing these pages. It is **not in the design** and has not been reviewed by the owner. |
| Open question | Neither the design nor the code gives an answer. The owner has to decide. |

A page may explain a consequence of the design in more detail than the design does. If such a detail turns out to be a decision, it belongs in the design, and it is only a suggestion until it is there.

## Reference

| Page | Contents |
|---|---|
| [OpCodes](OpCodes/OpCodes.md) | Every instruction, with a page for each |
| [Jump instructions](OpCodes/Logic/JumpInstructions.md) | Jumps compared, with patterns |
| [Error codes](ErrorCodes.md) | Runtime and validation codes |
| [VM Flags](VM/VM%20Flags.md) | The `Compare` and `Error` flags |
| [Constants Block](VM/Constants%20Block.md) | The script's table of constants |
| [Versions](VM/Versions.md) | Versions, and which scripts run where |

## Specifications

| Page | Contents | Status |
|---|---|---|
| [Design](Specs/Design.md) | The main design document | |
| [Architecture](Specs/Architecture.md) | Components, projects and the life of a script | Built, parts planned |
| [Values](Specs/Values.md) | Integers, floats, strings, empty slots | Built, small integers planned |
| [Memory](Specs/Memory.md) | Slots, pages and limits | Slots built, limits planned |
| [Script model](Specs/ScriptModel.md) | Script, chunk, instruction, operand | Built |
| [Composer](Specs/Composer.md) | Building and editing scripts in code | Built |
| [Binary format](Specs/BinaryFormat.md) | The bytes of a script file | Built, header additions proposed |
| [Loading](Specs/Loading.md) | Reading and saving scripts | Built |
| [Validation](Specs/Validation.md) | Checks before a script runs | Built, partial |
| [Execution](Specs/Execution.md) | The executor, the run loop, rules for instructions | Built, partial |
| [Errors](Specs/Errors.md) | Fatal and recoverable errors | Built, partial |
| [Console input and output](Specs/ConsoleIO.md) | Printing, reading and messages | Built, switch proposed |
| [Functions](Specs/Functions.md) | Calls, arguments, results | Planned |
| [Arrays and strings](Specs/ArraysAndStrings.md) | Values with parts | Built |
| [Hooks](Specs/Hooks.md) | Functions the application offers to scripts | Built |
| [Sandbox](Specs/Sandbox.md) | Limits on untrusted scripts | Mostly planned |
| [Text assembly](Specs/Assembly.md) | Writing scripts by hand | Built |
| [Builds and signing](Specs/Builds.md) | Debug and release scripts | Planned |
| [Transpiler](Specs/Transpiler.md) | What all front ends share, and JavaScript | JavaScript subset built |
| [C#](Specs/CSharp.md) | The C# front end | C# subset built |
| [Lua](Specs/Lua.md) | The Lua front end | Lua 5.4 subset built |
| [Python](Specs/Python.md) | The Python front end | Python 3 subset built |
| [AOT and distribution](Specs/Distribution.md) | Native AOT, NuGet, releases | Built |
| [Native library](Specs/NativeLibrary.md) | Cryptex in C, C++, Rust and others | Built |
| [Command line](Specs/CommandLine.md) | `compile`, `check`, `run`, `inspect` | Built |
| [Testing](Specs/Testing.md) | Tests, benchmarks and CI | Built |
| [Version 2](Specs/Version2.md) | Threading and networking | Planned for v2 |
| [Implementation gaps](Specs/ImplementationGaps.md) | Where the code differs from the design | |
