# Compatibility Mode

How Cryptex decides whether a script may run on a VM.

> [!IMPORTANT]
> The rule changed. Cryptex used to promise that every older script runs on every newer VM, and it ran newer scripts with a warning. The [design](../Specs/Design.md) (section 9.4) replaces both. The new rule is [Planned]; the code still follows the old one, described under [Current implementation](#current-implementation).

## The rule [Planned]

Versions have the form `major.minor`. A script runs only on a VM with the **same major** version and an **equal or newer minor** version.

| Script | VM 1.0 | VM 1.1 | VM 2.0 |
|---|---|---|---|
| 1.0 | Runs | Runs | Rejected |
| 1.1 | Rejected | Runs | Rejected |
| 2.0 | Rejected | Rejected | Runs |

- **Newer minor on an older VM is rejected.** A minor version may change an instruction to close a weakness. An older VM would run the unpatched instruction.
- **Another major version is rejected** in both directions. Moving a script to a new major version means rebuilding it from its source.
- It follows that there is no "run it anyway" mode.

## What may change in each kind of version

The design says that a minor version may change how an instruction behaves, and proposes that new opcodes are added at the end within a major version. The rest of this table is [Suggested].

| Change | Minor | Major |
|---|:---:|:---:|
| Add an instruction, after the existing numbers [Proposed] | yes | yes |
| Change how an instruction behaves, for example to close a weakness | yes | yes |
| Renumber or remove an instruction | no | yes |

[Proposed]: a VM keeps only the latest behaviour of each instruction. A 1.0 script on VM 1.1 gets the patched instruction. Otherwise a script could ask for the old, weak behaviour by declaring an old version.

[Suggested]: a change of behaviour is recorded on the instruction's reference page.

## Current implementation

As of `d52e7f4`:

- The version is one integer. `Executor.VM_VERSION` is 1 and `Script.VMVersion` defaults to it.
- `VMVersion` below 1 is a validation error (`InvalidVersion`).
- An older or equal version runs without a warning.
- A **newer** version runs in what the code calls compatibility mode:
  - `ScriptValidator.Validate` returns a valid result with the warning `CompatibilityModeActive`.
  - `Executor.IsInCompatibilityMode` is `true`.
  - The first `ExecuteScript` or `ExecuteChunk` on that executor writes one warning through `PrintingDelegates.WriteWarning`.
  - The instructions behave as in the current VM.
- An instruction that is newer than the script's version is rejected with `UnsupportedOpCode`.
- `OpCodeInfo.GetTable(scriptVersion)` can choose the implementations by script version. Only version 1 exists, so it never has to. The proposal above would remove the need for it.

A host that wants the designed behaviour today can refuse such scripts itself:

```csharp
var script = new Script("example", [new ScriptChunk("main", [])]);

var result = ScriptValidator.Validate(script);
if (!result.IsValid || result.HasWarnings)
    throw new InvalidOperationException("This script was made for another Cryptex version.");
```

## Work needed

Steps [Suggested]:

1. Store major and minor in `Script` and in the [file header](../Specs/BinaryFormat.md).
2. Reject by the rule above in the validator, with an error in place of the warning.
3. Remove `IsInCompatibilityMode`, the runtime warning and `CompatibilityModeActive`.
4. Keep this file's name until step 3 is done, because the runtime warning prints its path.

## Open questions

- Which version do scripts saved by today's VM count as: 1.0, or none?
