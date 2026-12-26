# Sandbox

What Cryptex does to contain a script that the application's author does not trust. Design section 11.

The sandbox limits what a script can do **through Cryptex**. It cannot make an unsafe [hook](Hooks.md) safe.

## Gates

An untrusted file passes these in order. Attach is [Proposed]. Each assumes that the one before it may have missed something.

| Gate | Stops | Spec |
|---|---|---|
| Loader | Damaged or altered files | [Loading](Loading.md), [Builds and signing](Builds.md) |
| Validator | Malformed scripts | [Validation](Validation.md) |
| Attach | Scripts that need hooks the host does not offer | [Hooks](Hooks.md) |
| Instruction checks | Wrong values at run time | [Execution](Execution.md) |
| Limits | Scripts that use too much | below |
| Hook checks | Harmful requests | the application |

## Requirements

| Requirement | Status |
|---|---|
| No access to raw memory. Scripts name slots only. | [Built] |
| Byte limit on memory | [Built] |
| Every instruction checks its inputs | [Planned], partly built |
| Altered release files are noticed | [Built] |
| Instruction budget and cancellation | [Built] |
| Cap on the wait of `nop` | [Built] |
| Cap on call depth | [Built] |
| Cap on the highest slot number | [Built] |
| No exception escapes the executor | [Built] |
| Console only if the host enables it | [Built] |
| Patched serialization library | [Proposed] |

> [!WARNING]
> The instruction budget is off by default. Set one, or cancel the run, before you run untrusted scripts.

## Limits

The host sets the limits for each executor. Passing one is a fatal error, and a script can neither read nor change them.

| Limit | Protects against | Without it today |
|---|---|---|
| Memory in bytes | Filling the memory | Built: 64 MiB by default |
| Size of one integer | Numbers that grow without end | Built: 8 KiB by default |
| Size of a file | Filling the memory while loading | Built: 16 MiB by default |
| Highest slot | Large allocations from one instruction | Built: 65,535 by default, at most about 3 MB of pages |
| Instruction budget | Endless loops | Built, but **off by default**: a host that sets no budget has to cancel the run |
| Wait of `nop` | Blocking a thread | Built: one minute for each run by default |
| Call depth | Endless recursion | Built: 1,000 by default |
| Arguments of a call | Large allocations | Built: 255 by default |
| Length of `read` and `readline` | Very long input | Built: `read` takes one character, `readline` what fits into the memory that is left |
| Time in hooks | Not covered | The hook's author sets a timeout |

The instruction budget counts instructions, not time. One `mul` of two huge numbers takes far longer than one `inc`, so the budget protects only together with the limit on integer size.

A host that sets nothing gets safe default limits, not freedom.

## Out of scope

- What a hook does with valid arguments.
- Hiding the contents of a script. Signing does not encrypt.
- Bugs in .NET itself.
- Side channels, such as measuring time.
