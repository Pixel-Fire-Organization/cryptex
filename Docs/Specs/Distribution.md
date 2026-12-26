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

### .NET: NuGet packages [Built]

| Package | Content |
|---|---|
| `Cryptex` | The runtime: loads, validates and runs scripts. Depends only on MessagePack. |
| `Cryptex.Cli` | The [command line tool](CommandLine.md) `cryptex`, as a `dotnet` tool. Contains all front ends. |

There are no others. An application loads scripts that the tool has compiled, so it does not carry a compiler.

- `Cryptex` is one managed library, marked `IsAotCompatible`, for normal and AOT applications.
- It has no precompiled native files. When an application is published with AOT, its compiler compiles the managed library into it. A native DLL would offer no .NET API and would carry a second runtime.
- `Cryptex.Cli` is one package for all platforms, and runs on the installed .NET 10. Only the [parser of Python](Python.md#the-parser) is native. The package has it for `win-x64` and for `linux-x64` with glibc. On other platforms, a Python script is refused with a message.
- The licence is MIT. `THIRD-PARTY-NOTICES.txt` in `Cryptex.Cli` names the software of others in it.

**Version.** The first version is `0.1.0`. `1.0.0` follows when all changes for it are merged and tested. The package `0.1.x` contains the VM `0.1`: major and minor are the same, and the third number is for fixes. Both packages always have the same version. `Directory.Build.props` holds it for local builds, and a release takes it from its tag. To raise it, change that file and `Executor.VM_VERSION`.

**Debug symbols.** The packages of a pre-release contain them. Those of any other release do not.

**Installing.** The packages are in the GitHub Packages of the organization. That feed needs a GitHub token with `read:packages`, also for public packages:

```bash
dotnet nuget add source https://nuget.pkg.github.com/Pixel-Fire-Organization/index.json --name cryptex --username <user> --password <token>
dotnet add package Cryptex
dotnet tool install --global Cryptex.Cli
```

Use [package source mapping](https://learn.microsoft.com/nuget/consume-packages/package-source-mapping) for `Cryptex` and `Cryptex.*`, so that a package with the same name on nuget.org is never taken instead.

**Test.** On every push, the workflow `packages.yml` builds both packages. On Windows and Linux it then installs the tool, compiles one script of each language, and runs them in `Cryptex.PackageTest`, an AOT program that only references the package.

```bash
bash .github/scripts/pack.sh "$PWD/packages" false     # true: with debug symbols
bash .github/scripts/test-packages.sh packages false
```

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

1. Read the version from the tag, such as `v0.1.0`, or `v1.0.0-beta.1` for a pre-release. A pre-release of version 0 needs no suffix. Other tags are refused, and so are a version that does not fit the VM, and a tag or release that exists already and does not fit this run.
2. Inspect the code with ReSharper, and build and test the packages.
3. Create a GitHub release for the tag, unless it exists.
4. Publish `Cryptex` with AOT for `win-x64` and `linux-x64`, with warnings as errors. macOS is off until there is a self-hosted runner.
5. Attach the two files to the release.
6. If this fails, delete a release that this run created.
7. Attach the packages, and push them to GitHub Packages. If this fails, the release stays. Run the failed job again: a package may already be in the feed, and has to belong to the same code as the other one.

The native files are named `MyLibrary-<platform>`, which looks like a placeholder that was never changed. They export no functions, so they cannot be used yet ([G16](ImplementationGaps.md)).
