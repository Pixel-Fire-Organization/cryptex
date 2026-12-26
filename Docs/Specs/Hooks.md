# Hooks

Functions of the application that scripts can call. Design section 10. [Built]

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

## Writing a hook

A hook is a class that inherits from `Hook<..., TResult>`. The C# types make the signature.

```csharp
public sealed class HealHook(Player player) : Hook<long, long>("Player::Heal")
{
    protected override long Execute(long amount, CancellationToken cancellationToken)
        => player.Health += Math.Clamp(amount, 0, 30);
}
```

| C# type | In the signature | Notes |
|---|---|---|
| `int`, `long` | `int` | A number of the script that does not fit is an error (`VM2012`), and the hook is not called |
| `BigInteger` | `int` | |
| `decimal` | `float` | |
| `string` | `string` | `null` is not allowed as a result |
| `VMValue[]` | `array` | A copy of the elements, in both directions |
| `NoResult`, only as the result | nothing | `exec` empties its slot |

There are classes for 0 to 4 parameters. For more of them, or when the types are known only at run time, inherit from `Hook`. It takes a `HookSignature` and gets the arguments as a list of values.

## Attaching and running

```csharp
var hooks = new HookRegistry()
    .Register(new HealHook(player));

var executor = new Executor(script);
foreach (var problem in executor.Attach(hooks))
    Console.Error.WriteLine(problem); // Nothing is attached then.

executor.ExecuteScript();
```

- A script that declares hooks does not run without a successful `Attach` (`VM2039`). One that declares none does not need it.
- Hooks that are registered later are not noticed. A changed list of declarations has to be attached again.
- One name can be registered only once in a registry.

## Names and signatures

`Player::Heal(int) -> int` is a group, a name, the types of the parameters and the type of the result. Without a result the arrow is left out: `Log::Write(string)`.

- The types are `int`, `float`, `string` and `array`. The kind of the elements is not part of the signature, so a hook has to check it.
- Group and name consist of ASCII letters, digits and `_`, and do not start with a digit. The group is only a part of the name.
- A hook matches when everything is the same.

`HookSignature.Parse` reads this form. It is also how a declaration is stored in the [file](BinaryFormat.md), in debug and in release builds.

## Calling

A script passes values with [`arg`](../OpCodes/Function/Arg.md) and calls with [`exec`](../OpCodes/Function/Exec.md). In [text assembly](Assembly.md):

```asm
.hook Player::Heal(int) -> int

.chunk main
    load $0, 25
    arg $0
    exec $1, Player::Heal
    ret
```

In the [composer](Composer.md) `DeclareHook` gives the index that `EmitExec` needs.

## Rules

- **A script reaches only what it declared.** `Script.Hooks` is a complete list of its powers, which a host or a reviewer can read.
- **Only registered objects are callable.** Nothing is found by reflection, which also suits [AOT](Distribution.md).
- **Types are checked** before the call and after it (`VM2034`). There is no conversion between integers and floats.
- **Values are copied** across the boundary. Objects of the application cannot be passed in version 1. An application can use numbers as ids.
- **An exception in a hook becomes a script error** (`VM2035`). It does not pass through the VM. The host finds it in `LastError.Cause`.
- **Registration belongs to one registry**, not to a static table. Two scripts in one process can have different hooks.
- **Hooks run on the thread of the script** and are not asynchronous. They get the cancellation token of the run.
- **A hook must not run the executor that is calling it.** That throws an `InvalidOperationException`. Other executors are fine.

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
