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
| Byte limit on memory | [Planned] |
| Every instruction checks its inputs | [Planned], partly built |
| Altered release files are noticed | [Planned] |
| Instruction budget and cancellation | [Proposed] |
| Cap on the wait of `nop` | [Proposed] |
| Cap on call depth | [Proposed] |
| Cap on the highest slot number | [Built] |
| No exception escapes the executor | [Proposed] |
| Console only if the host enables it | [Proposed] |
| Patched serialization library | [Proposed] |

> [!WARNING]
> Do not run untrusted scripts with the current version. Most limits are missing.

## Limits

The host sets the limits for each executor. Passing one is a fatal error [Proposed]. [Suggested]: a script can neither read nor change them.

| Limit | Protects against | Without it today |
|---|---|---|
| Memory in bytes | Filling the memory | Strings and integers grow without limit |
| Size of one integer | Numbers that grow without end | Repeated `mul $0, $0` doubles the number of digits each time |
| Size of a file | Filling the memory while loading | Built: 16 MiB by default |
| Highest slot | Large allocations from one instruction | Built: 65,535 by default, at most about 3 MB of pages |
| Instruction budget | Endless loops | `jmp` to itself never ends |
| Wait of `nop` | Blocking a thread | One `nop` can wait 24.8 days |
| Call depth | Endless recursion | Calls do not exist yet |
| Length of `readline` | Very long input | Unlimited |
| Time in hooks | Not covered | The hook's author sets a timeout |

The instruction budget counts instructions, not time. One `mul` of two huge numbers takes far longer than one `inc`, so the budget protects only together with the limit on integer size.

[Suggested]: a host that sets nothing gets safe default limits, not freedom. The default values are an open question.

## Out of scope

- What a hook does with valid arguments.
- Hiding the contents of a script. Signing does not encrypt.
- Bugs in .NET itself.
- Side channels, such as measuring time.
