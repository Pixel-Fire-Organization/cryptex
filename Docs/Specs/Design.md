# Cryptex: Main Design Document

| | |
|---|---|
| Version | 0.37 (draft for review) |
| Date | 2026-12-25 |
| Owner | boyan1742 |
| Scope | The Cryptex language, virtual machine, tooling and integration model |
| Code baseline | `master` (`d52e7f4`) |

This is the single place for Cryptex's core ideas. A change to a core idea is made here first. Per-instruction reference pages stay in `Docs/OpCodes/`.

**Status labels.** Each design item is marked so that intent is never mistaken for working code.

- **[Built]** present on `master`
- **[Planned]** part of the concept, decided by the owner or declared in the code, but not working yet
- **[Proposed]** a suggestion that has not been accepted

## Contents

1. Purpose
2. Design principles
3. Architecture
4. Script lifecycle
5. Values and memory
6. Instruction set
7. Text assembly
8. Script model and binary format
9. Validation, runtime checks, errors and versioning
10. Hooks
11. Sandbox and security
12. High-level concepts
13. Source languages and transpiler
14. Tooling and distribution
15. Roadmap
16. Open decisions

Appendix A: Known defects. Appendix B: Code changes this design requires. Appendix C: Change history.

## 1. Purpose

Cryptex is a byte-code language that an application embeds so that scripts can control it. It targets .NET applications first, with a command-line interface and bindings for other languages to follow.

## 2. Design principles

| Principle | Requirement |
|---|---|
| Plug and play | A script is either compiled by the app at runtime or shipped precompiled. It does not depend on one app's configuration to be built. |
| Hooks | The app and its scripts communicate both ways: the app exposes functions and classes that scripts can use. |
| Fail early | Required hooks are checked before anything runs. If one is missing, the script does not attach. |
| Simplicity | Instructions, memory and high-level concepts stay as simple as possible. |
| Sandboxing | A memory unit caps what a script can use. Scripts never touch raw memory. Calls are guarded. |
| Ahead-of-time (AOT) | **Hard requirement.** Everything Cryptex distributes works under Native AOT (section 14). |

## 3. Architecture

```mermaid
flowchart TD
    subgraph Languages["Source languages"]
        JS["JavaScript (pilot)"]
        CS["C#"]
        LUA["Lua"]
        PY["Python"]
        ETC["Others"]
    end
    ASM["Text assembly"]
    JS --> TR["Transpiler front ends"]
    CS & LUA & PY & ETC -. planned .-> TR
    TR --> API["Composer API"]
    ASM -. planned .-> API
    API --> SCR["Script"]
    FILE[("Binary file")] <--> LD["ScriptLoader"]
    LD <--> SCR
    SCR --> VAL["ScriptValidator"]
    VAL --> EXE["Executor"]
    EXE <--> MEM[("Memory unit")]
    EXE <-. planned .-> HOOK["Hooks"]
    HOOK <--> APP["Host application"]
```

| Component | Responsibility | Status |
|---|---|---|
| Composer (`ScriptComposer`, `ScriptChunkComposer`) | Build and edit scripts in code | [Built] |
| `ScriptLoader` and binary serializer | Save and load scripts | [Built] |
| `ScriptValidator` | Reject bad scripts before execution | [Built] |
| `Executor` | Run chunks, hold flags and exit code | [Built] |
| Memory (`ExecutorMemory`) | Typed slots in pages | [Built] |
| Hooks | App functions callable from scripts | [Built] |
| Transpiler front ends | Source languages to Cryptex | JavaScript, C#, Lua and Python subsets [Built] |
| Assembler | Text assembly to Cryptex, and back | [Built] |
| CLI | Compile, check, run, inspect | [Built] |

## 4. Script lifecycle

```mermaid
sequenceDiagram
    participant App as Host app
    participant L as ScriptLoader
    participant V as ScriptValidator
    participant E as Executor
    App->>L: LoadAndValidate(file)
    L->>L: Deserialize (binary)
    L->>V: Validate(script)
    V-->>L: errors and warnings
    alt has errors
        L-->>App: null and the error list
    else valid
        L-->>App: Script
        App->>E: new Executor(script)
        App->>E: Attach(hooks), if it declares any
        App->>E: ExecuteScript()
        E-->>App: success flag and exit code
    end
```

[Built] as shown.

A script that is compiled at runtime skips the file and goes from the composer, assembler or transpiler to the validator. The executor refuses a script that has not passed validation, so that path cannot skip it. [Built]

## 5. Values and memory

### 5.1 Values [Built]

Every slot and constant holds a `VMValue`:

| Kind | Backed by |
|---|---|
| Undefined | nothing (an empty slot) |
| Integer | `long`, or `BigInteger` if it does not fit (section 5.4). Limited only by the host (section 5.3). |
| Float | `decimal` |
| String | .NET `string` |

`Array` is a kind too. `Object`, a handle to something the app owns, is not part of version 1.

### 5.2 Memory [Built]

Memory is a list of pages of 1,024 slots each. A script addresses slots by number (`$5`). Pages are allocated up to the highest slot written.

```mermaid
flowchart LR
    I["Instruction: slot 2050"] --> P["page = 2050 >> 10 = 2"]
    I --> O["offset = 2050 and 1023 = 2"]
    P --> M[("pages[2][2]")]
    O --> M
```

### 5.3 The memory unit [Built]

One memory unit per executor owns every slot, string, array and call frame, and charges each against a byte limit set by the app. The charge follows the real size of integers and strings. The default is 64 MiB. Open calls count too. Arrays will be charged when they exist. The size of one integer is limited too, to 8 KiB by default, and the highest slot is 65,535 unless the host sets another limit. See [Memory](Memory.md).

### 5.4 Large integers

Integers have no fixed size on purpose, so that scripts can work beyond 64 bits. [Built]

SIMD helps less than it might seem. Adding big numbers means passing a carry from each part to the next, and SIMD lanes do not carry into each other. A [2026 study](https://arxiv.org/pdf/2604.21566) with AVX-512 reports gains that are modest at 512 to 4,096 bits and larger from 6,144 bits up. With SSE and AVX2 the gains for addition were small or negative.

**Representation [Built].** An integer is held as a 64-bit `long` while it fits. When a result no longer fits, it becomes a `BigInteger`. Very large numbers are expected to be rare, but they stay supported. Scripts see no difference.

- Arithmetic on two `long` values checks for overflow and, if it overflows, redoes the operation with `BigInteger`.
- **Upcast:** a result too large for 64 bits becomes a `BigInteger`.
- **Downcast:** a `BigInteger` result that fits in 64 bits becomes a `long` again, for example after a large number is divided by 2. This applies to every operation that can shrink a number, including `div`, `mod`, `sub`, `shr` and the bitwise instructions.
- `shl` and `mul` must detect overflow too, not only `add` and `sub`.

Further speed work is [Proposed], only if benchmarks call for it:
1. **Use runtime improvements.** A [rewrite of `BigInteger`](https://github.com/dotnet/runtime/pull/125799), merged during .NET 11 development, roughly doubles some multiplications using 64-bit parts and CPU carry instructions, not SIMD. A [reported issue](https://github.com/dotnet/runtime/issues/138076) says small multiplications became slower, so benchmark before upgrading.
2. **SIMD or a native library** only if benchmarks show that very large numbers are a real workload.

The memory unit enforces a size limit for each integer (section 5.3).

## 6. Instruction set

An instruction is a one-byte opcode and a list of typed arguments. [Built]

| Notation | Argument type | Meaning |
|---|---|---|
| `$A`, `$B` | MemoryAddress | A slot number. `[$A]` is its value. |
| `X`, `Y` | Constant | Index into the script's constants block |
| `L` | Label | A target in the script |
| `E` | External | A hook declared by the script |

The **Checks** column lists what each instruction must verify when it runs (section 9.2). 46 of 64 opcodes are implemented.

### 6.1 VM control [Built]

| Instruction | Effect | Checks |
|---|---|---|
| `term` | Stops the VM. Fail-safe for corrupt data, never written by authors. | none |
| `nop X` | Waits X milliseconds | X is an integer from 0 to 2^31-1, within the time limit |
| `exit X` | Stops with exit code X (0 means success) | X is an integer |
| `crash X` | Stops with error code X | X is a known error code |
| `geterror $A` | Stores the pending error code in `$A` and clears the error flag | `$A` is in range |

### 6.2 Math [Built]

Integer forms need integers, `f` forms need floats. All check that slots are in range and filled.

| Instruction | Effect | Extra checks |
|---|---|---|
| `inc $A`, `dec $A` | `[$A] + 1`, `[$A] - 1` | Result size |
| `incf $A`, `decf $A` | Same for floats | Overflow |
| `add $A, $B`, `sub $A, $B`, `mul $A, $B` | `$A = [$A] op [$B]` | Result size |
| `div $A, $B`, `mod $A, $B` | `$A = [$A] op [$B]` | Divisor is not zero |
| `addf $A, $B`, `subf $A, $B`, `mulf $A, $B`, `divf $A, $B` | Float arithmetic | Overflow, divisor is not zero |
| `addimm $A, X`, `subimm $A, X`, `mulimm $A, X` | `$A = [$A] op X` | Result size |
| `divimm $A, X`, `modimm $A, X` | `$A = [$A] op X` | X is not zero |

### 6.3 Comparison and jumps [Built]

| Instruction | Jumps to `L` when | Checks |
|---|---|---|
| `cmp $A, $B` | Does not jump. Sets the compare flag. | Both are numbers of the same kind |
| `jmp L` | Always | `L` is inside the current chunk |
| `jeq L`, `jnq L` | Equal, not equal | As `jmp` |
| `jls L`, `jgr L` | Less, greater | As `jmp` |
| `jle L`, `jge L` | Less or equal, greater or equal | As `jmp` |

Each conditional jump clears the flag, so it needs its own `cmp`. The jump must directly follow the `cmp`, and no other jump may lead to it. The validator checks both.

### 6.4 Bitwise [Built]

| Instruction | Effect | Checks |
|---|---|---|
| `and $A, $B`, `or $A, $B`, `xor $A, $B` | `$A = [$A] op [$B]` | Both are integers |
| `not $A` | `$A = ~[$A]` | Integer |
| `shl $A, X`, `shr $A, X` | Shift left or right by X | X is not negative, result size |
| `shlmem $A, $B`, `shrmem $A, $B` | Shift left or right by `[$B]` | Both are integers, `[$B]` is not negative, result size |

### 6.5 Memory

| Instruction | Effect | Checks | Status |
|---|---|---|---|
| `load $A, $B` | Copies `[$B]` into `$A`. An empty `$B` frees `$A`. | Slots in range | [Built] |
| `load $A, X` | Stores the constant in `$A` | As above, memory limit | [Built] |
| `free $A` | Empties `$A` | Slot in range | [Built] |

### 6.6 Integrated functions [Built]

| Instruction | Effect | Checks |
|---|---|---|
| `print $A` | Writes `[$A]` | `$A` is filled, output is enabled |
| `read $A` | Stores the code of one character. The end of the input sets the error flag. | Input is enabled |
| `readline $A` | Reads a line as a string | Input is enabled, length limit |
| `random $A` | Stores a random integer | Slot in range |
| `randomf $A` | Stores a random float from 0.0 to 1.0 | Slot in range |

### 6.7 Functions [Built]

| Instruction | Effect | Checks |
|---|---|---|
| `arg $A` | Adds `[$A]` to the arguments of the next `call` or `exec` | Argument count limit |
| `call $A, L` | Runs chunk `L`, stores its result in `$A` | Chunk exists, call depth |
| `res $A` | Sets the current chunk's result | Inside a call |
| `ret` | Returns and clears the chunk's slots. Ends the script in the first chunk. | Every chunk ends with one |
| `exec $A, E` | Calls hook `E`, stores its result in `$A` | Declared hook, argument and result types |

Each call has its own slots, with the arguments in the first ones. See [Functions](Functions.md).

### 6.8 Arrays [Built]

| Instruction | Effect | Checks |
|---|---|---|
| `arrcreate $A, X` | Creates an array of size X | Size not negative, memory limit |
| `arraccess $A, $B, X` | `$A` = element X of array `$B` | `$B` is an array, index in bounds |
| `arrset $A, $B, X` | Element X of array `$B` = `[$A]` | As above, memory limit |
| `arrlen $A, $B` | `$A` = length of `$B` | `$B` is an array |
| `arrfree $A` | Empties `$A`. Other slots keep the array. | `$A` is an array |

The length and the index may come from a slot, so that loops can walk an array. An array holds one kind of value, and `load` shares it instead of copying it. See [Arrays and strings](ArraysAndStrings.md).

### 6.9 Strings [Built]

| Instruction | Effect | Checks |
|---|---|---|
| `strcreate $A, X` | Creates a string of X spaces | Size limit |
| `strappend $A, $B` | `$A = [$A] + [$B]` | Both strings, memory limit |
| `strsub $A, $B, X, Y` | Substring of `$B` from X up to, but not including, Y | String, bounds |
| `strchar $A, $B, X` | Code of character X of `$B` | String, index in bounds |
| `strnum $A, $B` | Parses `$B` as a number | String holds a number |
| `strfree $A` | Empties `$A` | `$A` is a string |

### 6.10 Additional instructions [Built]

They are needed by compilers for higher-level languages. All check that slots are in range.

| Instruction | Effect | Extra checks |
|---|---|---|
| `itof $A`, `ftoi $A` | Convert between integer and float. `ftoi` cuts the fraction off. | Value kind, range of a float |
| `numstr $A, $B` | Number to string, the reverse of `strnum` | Number, length limit |
| `type $A, $B` | Store the kind of `[$B]`, so a script can check before acting | none |
| `jerr L` | Jump if the error flag is set | `L` inside the chunk |
| `pow $A, $B` | Power | Both integers, exponent not negative, result size |
| `neg $A`, `abs $A` | Negate, absolute value | Number, result size |
| `min $A, $B`, `max $A, $B` | Keep the smaller or larger in `$A` | Numbers of the same kind |
| `swap $A, $B` | Exchange two slots | Both filled |
| `strlen $A, $B` | Length of a string | String |
| `strcmp $A, $B` | Compare two strings and set the compare flag | Both strings |
| `strfind $A, $B, $C` | Position of `$C` in `$B`, or -1 | Both strings |

## 7. Text assembly

[Built]: a line-based assembly in the style of 8086 assembly, for writing scripts by hand, for tests and for inspection. It follows the syntax of the opcode reference pages.

- One instruction per line: mnemonic, then operands separated by commas. The first operand is usually the destination.
- `$n` is a slot. A bare number or quoted string is a constant.
- `name:` is a label. `;` starts a comment.
- `.chunk name` starts a chunk. `.hook` declares a hook. `.entry name` sets the first chunk, if it is not `main`.

```asm
.hook Player::Heal(int) -> int

.chunk main
    load $0, 0          ; counter
    load $1, 3          ; limit
loop:
    call $2, heal_once
    inc $0
    cmp $0, $1
    jls loop
    ret

.chunk heal_once
    load $0, 25
    arg $0
    exec $1, Player::Heal
    res $1
    ret
```

The assembler turns labels into instruction positions and constants into entries in the constants block.

## 8. Script model and binary format

```mermaid
classDiagram
    class Script {
        ScriptName
        VMVersion
        EntryPoint
        BuildType
    }
    class ScriptChunk {
        ChunkName
        DebugData
    }
    class ScriptInstruction {
        Code
    }
    class ScriptInstructionArgument {
        Type
        Value
    }
    class ConstantsBlock {
        Values
    }
    Script "1" --> "*" ScriptChunk
    Script "1" --> "1" ConstantsBlock
    ScriptChunk "1" --> "*" ScriptInstruction
    ScriptInstruction "1" --> "*" ScriptInstructionArgument
```

Constants are stored once per script and referenced by index, so no text is parsed while the script runs. [Built]

### 8.1 Binary only

Scripts are distributed only in binary form: a `CRXB` header, then MessagePack of the script and its constants. [Built]

The header holds the format version, the VM version (major and minor), the build type and room for a signature. The [binary format](BinaryFormat.md) page has the layout. [Built] A file with another format version is refused, and so are all files from before format version 1.

Every opcode has an explicit number. Within a major version, new opcodes are only added at the end. [Built]

### 8.2 Debug and release builds [Built]

| | Debug | Release |
|---|---|---|
| Names and source positions | Included | Left out |
| CLI inspection | Allowed | Refused |
| CLI modification (no command does this yet) | Allowed | Refused |
| Signature | Optional | Required |

A build flag alone cannot prevent tampering, because other tools can edit the bytes and flip the flag. So release files are signed with a private key, and the host verifies them with the public key. A changed file then fails to load. Signing does not hide the contents. The algorithm is ECDSA with P-256 and SHA-256, which is built into .NET.

A host can give several public keys, so that a key can be replaced. The loader refuses debug files unless the host allows them. Otherwise a changed release file could pass as an unsigned debug file.

Chunks are found by their index in both builds. Only debug files contain a table with the names of the chunks, their labels and variables, and source positions.

## 9. Validation, runtime checks, errors and versioning

### 9.1 Validation before running [Built]

The validator collects all problems: VM version, entry point, chunk names, unknown or unimplemented opcodes, `term`, argument count and type, slot numbers, constants, jump targets, and that each conditional jump has its comparison. Every `exec` must name a declared hook.

### 9.2 Checks in every instruction [Built]

Validation sees only the script's text. It cannot know what a slot will hold after branches, input or hook results. So **every instruction checks its own inputs when it runs**, even in a validated script:

```mermaid
flowchart TD
    A["Fetch instruction"] --> B["Operand count and types"]
    B --> C["Slots in range"]
    C --> D["Value kinds"]
    D --> E["Value limits: zero, index, shift, size"]
    E --> F["Memory and instruction budget"]
    F --> G["Execute"]
    B & C & D & E & F -- "fails" --> X["Script error"]
```

A new instruction is complete only when it has tests for each failing check. Today instructions check operand count, operand types and value kinds. Slot bounds are checked by the run loop for all of them. Limits on memory, integer size and the number of instructions are checked too.

### 9.3 Errors [Built]

A runtime error stops execution and `ExecuteScript` returns `false`. `LastError` tells the host the code, the chunk and the instruction. Each run starts with everything reset. `crash` raises a chosen error code. An error flag, read and cleared by `geterror`, lets a script recover; today only `read` and `readline` set it.

Each code is either recoverable (sets the flag) or fatal (stops the script). Recoverable are only missing input, text that is not a number, and a position outside a string. Limits, division by zero and all hook errors are fatal. See [Error codes](../ErrorCodes.md).

### 9.4 Versioning [Built]

Versions are `major.minor`. A script runs only on a VM with the same major version and an equal or newer minor version.

```mermaid
flowchart TD
    S["Load script"] --> Q{"Same major version?"}
    Q -- "no" --> X["Rejected"]
    Q -- "yes" --> M{"Script minor newer than VM minor?"}
    M -- "no" --> R["Runs"]
    M -- "yes" --> Y["Rejected"]
```

| Script | VM 1.0 | VM 1.1 | VM 2.0 |
|---|---|---|---|
| 1.0 | Runs | Runs | Rejected |
| 1.1 | Rejected | Runs | Rejected |
| 2.0 | Rejected | Rejected | Runs |

A newer minor script never runs on an older VM. A minor version may change how an instruction behaves, for example to close a weakness, and an older VM would run the unpatched instruction.

A VM keeps only its latest behaviour for each instruction, so a 1.0 script on VM 1.1 gets the patched one. This stops a script from asking for old behaviour by declaring an old version.

Moving a script to a new major version means rebuilding it.

## 10. Hooks

[Built]. See [Hooks](Hooks.md) for the classes.

A script declares the hooks it needs, the app registers the hooks it offers, and attaching matches the two.

```mermaid
sequenceDiagram
    participant App as Host app
    participant H as Cryptex host
    participant S as Script
    App->>H: Register(new HealHook())
    App->>H: Attach(hooks)
    H->>S: Read declared hooks
    alt a hook is missing or its signature differs
        H-->>App: Attach fails, lists every problem
    else all match
        H-->>App: No problems
        App->>H: Run()
        H->>App: exec calls Player::Heal(25)
        App-->>H: result or error
    end
```

Rules:
- Attaching is all or nothing.
- A script can call only what it declared, so its declarations show everything it can reach.
- Only registered objects are callable. Nothing is looked up by reflection, which also suits AOT builds.
- Values are copied across the boundary. Objects of the app cannot be passed in version 1.
- An exception thrown by a hook becomes a script error.
- Registration belongs to one host instance, not to a static global.

### 10.1 What Cryptex cannot guarantee

A hook is the app's own code and runs with the app's full rights. A script can call it in any order, as often as its limits allow, with any values of the declared types. Cryptex cannot tell whether that is safe. **Hook safety is the responsibility of the app developer.**

### 10.2 Guidelines for hook authors

1. Treat every argument as hostile input. Check ranges, lengths and formats.
2. Expose narrow actions such as `Player::Heal(amount)`, not general ones such as "run command" or "open any file".
3. Never pass through file paths, URLs, SQL or shell text without an allow list.
4. Assume calls repeat. Limit rate and total effect.
5. Do not rely on call order. Check state inside the hook.
6. Keep hooks short, and give slow work a timeout. The instruction budget does not cover time spent inside a hook.
7. Return only what the script needs. Keep secrets out of results and error messages.
8. Register only the hooks a given script should have.

## 11. Sandbox and security

The threat is a script that the app author does not trust. The sandbox limits what a script can do through Cryptex. It cannot make an unsafe hook safe (section 10.1).

```mermaid
flowchart TD
    U["Untrusted file"] --> G1["Loader checks"]
    G1 --> G2["Validator"]
    G2 --> G3["Executor limits"]
    G3 --> G4["Declared hooks only"]
    G4 --> APP["Host application"]
```

| Requirement | Status |
|---|---|
| No raw memory access | [Built]: scripts only name slots |
| Byte limit on memory | [Built] |
| Input checks in every instruction | [Built] |
| Release files cannot be altered unnoticed | [Built]: signatures |
| Instruction budget and cancellation | [Built] |
| Cap on `nop` sleep | [Built] |
| Cap on call depth | [Built] |
| No exception escapes the executor | [Built] |
| Console input and output only if the app enables it | [Built] |
| Patched serialization library | [Built]: MessagePack 3.1.9 has no known vulnerabilities. Only its reader and writer are used. |

## 12. High-level concepts

| Concept | Direction |
|---|---|
| Arrays | [Built]: a value kind held in the memory unit |
| Strings | [Built] |
| Threading | [Planned] for v2. Until then an app may run several executors, each with its own memory. |
| Networking | [Planned] for v2. [Proposed]: opt-in for the app, so no script gets network access by accident. |

## 13. Source languages and transpiler

JavaScript is the pilot language. The design is open to C#, Lua, Python and others: each language gets its own front end, and all front ends produce scripts through the composer.

```mermaid
flowchart TD
    subgraph JSF["JavaScript front end (pilot)"]
        A["Acornima parser"] --> C["Code generator"]
    end
    subgraph OTH["Other front ends"]
        D["C#"]
        E["Lua"]
        F["Python"]
    end
    C --> G["Composer API"]
    D --> G
    E --> G
    F --> G
    G --> V["Validator"]
    V --> S["Script"]
```

### 13.1 JavaScript today [Built]

`ScriptCompiler.Compile(source)` turns a subset of JavaScript into a validated script, covered by tests.

| Supported | Not supported |
|---|---|
| `let` and `const` with block scoping | Functions as values, closures |
| Integers, decimals, strings, booleans | Objects and classes |
| Arithmetic, bitwise operators and shifts (no integer division) | |
| Comparisons, logic, assignment, `++` and `--` | |
| `if`, `while`, `do`, `for`, `for of`, `break`, `continue` | |
| Functions with parameters, results and recursion | |
| Arrays that grow, joining strings, single characters | Most methods |
| Hooks, declared with a comment: `// hook Player::Heal(int) -> int` | |
| `console.log` with one argument, `return` as exit code | |

A variable keeps the type it was declared with. Unsupported code is rejected with its line and column. The full list of rules is in [Transpiler](Transpiler.md).

All front ends produce a shared form, and `Cryptex.Compiler` turns it into a script. So code generation is written once. The kind of every value is decided when compiling, in every language. Code where that is not possible is refused. See [Transpiler](Transpiler.md).

### 13.2 Other languages [Built]

- [C#](CSharp.md), [Lua](Lua.md) and [Python](Python.md) are built. A call of an unknown function is looked up in the hook table of the script, in every language.
- Front ends are not in the runtime package, so it stays small. The tool `Cryptex.Cli` contains them.

## 14. Tooling and distribution

### 14.1 AOT is a hard requirement [Built]

Native AOT compiles to machine code ahead of time. It starts and runs fast, needs no .NET runtime, and is built separately for each platform.

```mermaid
flowchart TD
    SRC["Cryptex source, AOT compatible"] --> LIB["Managed library"]
    SRC --> NAT["Native shared library with C exports, one per platform"]
    LIB --> JIT[".NET app, JIT"]
    LIB --> AOTAPP[".NET app, Native AOT"]
    NAT --> FFI["C, C++, Python, Rust and others"]
```

- **.NET apps** reference the managed library from the NuGet package `Cryptex` [Built]. It is marked `IsAotCompatible`, so it works in both JIT and AOT apps and keeps the C# API.
- **No AOT binaries are in the package.** When an app is published with Native AOT, its compiler compiles the managed library into the app. Swapping in a precompiled native DLL would not work as a reference: it has no .NET API, only C exports, and it carries its own runtime. A test app published with AOT and referencing the core library ran correctly.
- **Other languages** load the native library through C bindings. It cannot be unloaded once loaded ([Microsoft](https://learn.microsoft.com/dotnet/core/deploying/native-aot/libraries)).

Rules for all Cryptex code:
- No runtime code generation, no loading of plug-in assemblies, no discovery by reflection.
- Serialization writes and reads its fields directly, without formatters found or built at run time.
- A new dependency must build cleanly under AOT.
- CI publishes and runs an AOT build, and treats AOT and trim warnings as failures.

### 14.2 C bindings [Built]

- Functions are exported with `UnmanagedCallersOnly`.
- Only plain types cross: integers, pointers with lengths, and UTF-8 text. Objects cross as handles.
- Every function returns an error code. No exception may cross the boundary.
- A hook is a C function pointer registered with a name and signature.
- The basic set is: create, register, load, attach, run, cancel, read error, destroy. Others change limits, keys and the console, and read and write the values of hooks.
- One handle holds a script with its hooks and limits. It does one thing at a time, for any thread. Only cancel is allowed during a run.
- The caller gives the buffer for returned text.

[Native library](NativeLibrary.md) has the details. In CI, a C program uses it on each platform.

### 14.3 Current AOT state

CI publishes `Cryptex.AotTest` for `win-x64` and `linux-x64` and runs it. macOS is left out until there is a self-hosted runner. Any warning fails the job.

| Part | Result under AOT |
|---|---|
| Core library | Saving, loading, validating and running works, without warnings |
| JavaScript transpiler | Builds without warnings, compiles and runs a script |
| Native library | Builds without warnings, and a C program uses it |

### 14.4 Tooling

| Item | Status |
|---|---|
| CLI: `compile`, `check`, `run` | [Built] |
| CLI: `inspect` for debug scripts only (section 8.2) | [Built], replaces the removed WPF inspector |
| Unit and stress tests, shared tests for all source languages, benchmarks | [Built] |

## 15. Roadmap

### Version 1 [Built]

```mermaid
flowchart TD
    A["1. Fix Appendix A and check AOT in CI"] --> B["2. Runtime checks and limits"]
    B --> C["3. Functions: call, ret, res, arg"]
    C --> D["4. Hooks, attach and guidelines"]
    C --> E["5. Arrays and strings"]
    D --> H["6. Text assembly and CLI"]
    E --> H
    H --> F["7. JavaScript: functions, arrays, strings, hooks"]
    F --> G["8. Language bindings"]
```

### Version 2 [Planned]

Threading and networking.

## 16. Open decisions

None at present.

## Appendix A: Known defects

None at present. Fixed defects are removed, and the numbers are not reused.

## Appendix B: Code changes this design requires

| Change | Today on `master` |
|---|---|
| Update `Constants Block.md` | Still describes hex constants and string arguments |

## Appendix C: Change history

| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-12-25 | First draft |
| 0.2 | 2026-12-25 | Restructured as the main design document, diagrams added |
| 0.3 | 2026-12-25 | Owner review: binary only, more source languages, text assembly, full instruction set, runtime checks, hook guidelines, debug and release builds, large integers, v2 scope, versioning rule |
| 0.4 | 2026-12-25 | AOT requirement and C bindings, no newer-minor scripts on older VMs, signed releases, more instructions, `long` and `BigInteger` integers |
| 0.5 | 2026-12-25 | NuGet distribution of the managed library confirmed |
| 0.6 | 2026-12-25 | Updated to `master` with the JavaScript compiler |
| 0.7 | 2026-12-25 | Added `shlmem` and `shrmem`, defect A3 fixed |
| 0.8 | 2026-12-25 | Highest slot decided: 65,535 by default, set per executor. Defect A1 fixed |
| 0.9 | 2026-12-25 | The validator rejects `term` and checks jumps, constants and chunk names. Defect A2 fixed |
| 0.10 | 2026-12-25 | JavaScript is parsed by Acornima instead of `acorn.js` in Jint. Defect A4 fixed |
| 0.11 | 2026-12-25 | JSON format removed. The binary format is read and written without MessagePack formatters, because they cause AOT warnings. CI checks AOT builds |
| 0.12 | 2026-12-25 | File header decided: format version, VM version, build type and signature length. Older files are refused. Opcodes have explicit numbers |
| 0.13 | 2026-12-25 | `major.minor` versions replace compatibility mode. A VM always uses the latest behaviour of an instruction |
| 0.14 | 2026-12-25 | Debug and release builds. ECDSA P-256 with several keys, debug files refused by default, chunks found by index |
| 0.15 | 2026-12-25 | `false` means a runtime error, with details in `LastError`. Each run resets everything. The executor refuses scripts that are not validated |
| 0.16 | 2026-12-25 | Each error is fatal or recoverable, and the planned checks have codes. `free` on an empty slot does nothing |
| 0.17 | 2026-12-25 | Memory unit with a byte limit, 64 MiB by default, and integers of at most 8 KiB by default |
| 0.18 | 2026-12-25 | Instruction budget (off by default), cancellation, and one minute for all waits of a run |
| 0.19 | 2026-12-25 | Console per executor, off by default. `read` stores the code of one character. No static output |
| 0.20 | 2026-12-25 | Integers are held as `long` while they fit |
| 0.21 | 2026-12-25 | Functions: own slots for each call, `ret` at the end of every chunk, limits on depth and arguments |
| 0.22 | 2026-12-25 | `reg` and `unreg` dropped, because each call has its own slots |
| 0.23 | 2026-12-25 | Hooks: classes that inherit from `Hook`, attached to an executor. No objects, no asynchronous hooks and no re-entry in version 1 |
| 0.24 | 2026-12-25 | Arrays: shared by `load`, one kind for each array, arrays of arrays |
| 0.25 | 2026-12-25 | String instructions: UTF-16 units, comparison by character code, positions from slots |
| 0.26 | 2026-12-25 | Conversions, `pow`, `neg`, `abs`, `min`, `max`, `swap`, `type` and `jerr`. All planned instructions are built. |
| 0.27 | 2026-12-25 | Text assembler and disassembler |
| 0.28 | 2026-12-25 | Command line tool `cryptex` |
| 0.29 | 2026-12-25 | Shared form and code generation for all front ends, kinds are decided when compiling |
| 0.30 | 2026-12-26 | JavaScript: functions, growing arrays, strings and hooks |
| 0.31 | 2026-12-26 | C# front end, error codes 2041 and 2042 |
| 0.32 | 2026-12-26 | Lua front end, error code 2043 |
| 0.33 | 2026-12-26 | Python front end |
| 0.34 | 2026-12-26 | NuGet packages `Cryptex` and `Cryptex.Cli`. The first version is 0.1; 1.0 follows after testing |
| 0.35 | 2026-12-26 | Native library with C functions |
| 0.36 | 2026-12-26 | CI compares benchmarks with an older commit |
| 0.37 | 2026-12-26 | Projects are sorted into folders, and each type of test has its own project |
