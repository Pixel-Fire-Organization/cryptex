# AOT and distribution

How Cryptex reaches applications. Design section 14.

## Native AOT is a hard requirement [Built]

Native AOT compiles to machine code ahead of time. The result starts fast and needs no .NET runtime, but it has no way to create code while running. **Everything Cryptex distributes must work under it.**

Rules for all Cryptex code:

| Rule | Reason |
|---|---|
| No generated code at run time: no `Reflection.Emit`, no compiled expressions, no `dynamic` | There is no compiler at run time |
| No plug-in assemblies | They cannot be loaded |
| Nothing found by reflection | Unused code is removed, so it may be missing |
| Serialization reads and writes its fields directly | Same. The formatters of MessagePack cause AOT warnings, so only its reader and writer are used. |
| A new dependency must build cleanly under AOT | A warning means it may fail at run time |
| CI publishes and runs an AOT build, and warnings fail it | Tests on the normal runtime do not find these problems |

### State today

CI publishes `Cryptex.AotTest` with AOT for `win-x64` and `linux-x64`, and runs it. macOS is left out until there is a self-hosted runner. The project compiles all of `Cryptex` and of each front end, and treats warnings as errors. A new front end needs a reference, a `TrimmerRootAssembly` line and one check in `Program.cs`.

| Part | Result |
|---|---|
| Core library | Saving, loading, validating and running works |
| JavaScript front end | Compiles and runs a script |
| Native library | Built by the publish workflow, but exports no functions |

`Cryptex` and the front ends set `IsAotCompatible`, so a normal build reports AOT problems too.

## Ways to use Cryptex

```mermaid
flowchart TD
    SRC["Cryptex source"] --> NUGET["NuGet package, managed library"]
    SRC --> NATIVE["Native library with C exports, one per platform"]
    NUGET --> A[".NET apps, normal and AOT"]
    NATIVE --> B["C, C++, Python, Rust and others"]
```

### .NET: NuGet package [Planned]

- One managed library, marked `IsAotCompatible`, for normal and AOT applications.
- No precompiled native files in it [Proposed]. When an application is published with AOT, its compiler compiles the managed library into it. A native DLL would offer no .NET API and would carry a second runtime.
- Front ends are separate packages [Proposed].

### Other languages: C bindings [Proposed]

| Rule | Detail |
|---|---|
| Exports | Methods with `UnmanagedCallersOnly` |
| Types that cross | Integers, pointers with a length, UTF-8 text |
| Objects | Handles |
| Errors | Every function returns an error code. No exception crosses. |
| Hooks | A C function pointer, registered with name and signature |
| Unloading | Not possible once the library is loaded |

The set of functions:

| Function | Purpose |
|---|---|
| create | Make a host instance, with its limits |
| register | Offer a hook |
| load | Read and validate a script from bytes |
| attach | Match hooks |
| run | Run the script |
| read error | Get the details of the last failure |
| destroy | Release everything |

Open questions: names and exact signatures, who frees returned text, and which threads may call. A handle that was already destroyed must give an error code, not a crash.

## Publishing today [Built]

The workflow `publish-cryptex-lib.yml` is started by hand with a tag name.

1. Inspect the code with ReSharper.
2. Create a GitHub release for the tag, unless it exists.
3. Publish `Cryptex` with AOT for `win-x64`, `linux-x64`, `osx-arm64` and `osx-x64`, with warnings as errors.
4. Attach the four files to the release.
5. If publishing fails, delete a release that this run created.

The files are named `MyLibrary-<platform>`, which looks like a placeholder that was never changed. They export no functions, so they cannot be used yet ([G16](ImplementationGaps.md)).
