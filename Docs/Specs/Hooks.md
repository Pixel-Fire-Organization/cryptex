# Hooks

Functions of the application that scripts can call. Design section 10.

Only two types are [Built], and no instruction reaches them. Everything else on this page is [Proposed] unless marked otherwise. That hooks exist and are checked before a script runs is a core principle of the design.

## Model

1. The **script declares** the hooks it needs, each with its name and signature.
2. The **application registers** the hooks it offers.
3. **Attaching** matches the two before anything runs.

```mermaid
flowchart LR
    S["Script: declared hooks"] --> M{"Attach"}
    A["App: registered hooks"] --> M
    M -- "all match" --> R["Ready to run"]
    M -- "missing or different" --> F["Refused, lists every problem"]
```

Attaching is all or nothing. A script never starts and then finds a hook missing.

## Names and signatures

The text form in the design's example is `Player::Heal(int) -> int`: a group, a name, the parameter types and the result type.

- A hook matches when the name, the number and types of the parameters, and the result type are the same.
- Types are the [value kinds](Values.md): integer, float, string, and later array and object.

In [text assembly](Assembly.md) a declaration is `.hook Player::Heal(int) -> int`.

## Calling

A script passes values with [`arg`](../OpCodes/Function/Arg.md) and calls with [`exec`](../OpCodes/Function/Exec.md):

```asm
.hook Player::Heal(int) -> int

.chunk main
    load $0, 25
    arg $0
    exec $1, Player::Heal
    exit 0
```

The VM checks the number and types of the arguments before the call, and the type of the result after it.

## Rules

- **A script reaches only what it declared.** Its declarations are a complete list of its powers, which a host or a reviewer can read.
- **Only registered delegates are callable.** Nothing is found by reflection, which also suits [AOT](Distribution.md).
- **Values are copied** across the boundary. An object crosses as a handle: a value that a script can store and pass back, but not look into or invent. This is how "classes" work.
- **An exception in a hook becomes a script error.** It does not pass through the VM.
- **Registration belongs to one host instance**, not to a static table. Two scripts in one process can have different hooks.

## Responsibility

A hook is the application's code and runs with all its rights. A script can call it in any order, as often as its limits allow, with any values of the declared types. Cryptex cannot tell whether that is safe. **Hook safety is the responsibility of the application's developer.**

### Checklist for hook authors

1. Treat every argument as hostile. Check ranges, lengths and formats.
2. Offer narrow actions such as `Player::Heal(amount)`, not "run command" or "open any file".
3. Never pass on file paths, URLs, SQL or shell text without an allow list.
4. Expect repeated calls. Limit the rate and the total effect.
5. Do not rely on the order of calls. Check the state inside the hook.
6. Keep hooks short, and give slow work a timeout. The instruction budget does not count time inside a hook.
7. Return only what the script needs. Keep secrets out of results and error messages.
8. Register only the hooks that this script should have.

## Current implementation

As of `d52e7f4`, in `Cryptex.VM.ExternalExecutor`:

| Type | What it does |
|---|---|
| `IExecutorFunctionDelegate` | `object? Execute(object?[]? params)`, implemented by the application |
| `ExternalExecutorFunction` | A name and such an object, with `Invoke` for 0 to 3 typed arguments |
| `ExternalExecutor` | A named group of functions. `Invoke(name, params)` calls every function with that name. |
| `ExternalRegister` | Empty. A private static dictionary that nothing uses. |

They are a starting point, not the design ([G14](ImplementationGaps.md)):

- Results are thrown away.
- An unknown name does nothing, without an error.
- An empty name writes a message and then continues.
- There are no signatures, and `object` lets any type through.
- `ExternalRegister` is static, which the design rules out.

## Open questions

1. How does C# code register a hook with typed parameters without reflection?
2. What is `Player` in `Player::Heal`: only a prefix, or a type with instances? If scripts hold objects, `Player::Heal` needs the object as an argument.
3. When is a handle released?
4. May a hook run a script again (re-entry)?
5. Can hooks be asynchronous?
