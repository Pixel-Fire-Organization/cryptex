# Versions

How Cryptex decides whether a script may run on a VM.

## The rule [Built]

Versions have the form `major.minor`. A script runs only on a VM with the **same major** version and an **equal or newer minor** version.

| Script | VM 1.0 | VM 1.1 | VM 2.0 |
|---|---|---|---|
| 1.0 | Runs | Runs | Rejected |
| 1.1 | Rejected | Runs | Rejected |
| 2.0 | Rejected | Rejected | Runs |

- **Newer minor on an older VM is rejected.** A minor version may change an instruction to close a weakness. An older VM would run the unpatched instruction.
- **Another major version is rejected** in both directions. Moving a script to a new major version means rebuilding it from its source.
- Version 0.1 is for testing before 1.0. The rule is the same, so its scripts have to be compiled again for 1.0.
- It follows that there is no "run it anyway" mode.

## What may change in each kind of version

The design says that a minor version may change how an instruction behaves, and proposes that new opcodes are added at the end within a major version. The rest of this table is [Suggested].

| Change | Minor | Major |
|---|:---:|:---:|
| Add an instruction, after the existing numbers [Proposed] | yes | yes |
| Change how an instruction behaves, for example to close a weakness | yes | yes |
| Renumber or remove an instruction | no | yes |

A VM keeps only the latest behaviour of each instruction. [Built] A 1.0 script on VM 1.1 gets the patched instruction. Otherwise a script could ask for the old, weak behaviour by declaring an old version.

[Suggested]: a change of behaviour is recorded on the instruction's reference page.

## In the code

- `VMVersion` holds a major and a minor number. `Executor.VM_VERSION` is 0.1, the first version, and new scripts get the current version.
- `VMVersion.CanRun` is the rule above.
- The loader refuses an incompatible file from its [header](../Specs/BinaryFormat.md), before it reads the content.
- `ScriptValidator.Validate` reports `IncompatibleVersion` or `InvalidVersion` and stops there, because opcodes may mean something else in another version.
- The executor checks the version again on each run, so a script that was not validated fails with `VM2021`.
- An instruction that is newer than the script's version is rejected with `UnsupportedOpCode`.
