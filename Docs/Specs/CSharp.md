# C#

The C# front end compiles a subset of C# 14 into scripts. [Built] It is one of the [front ends](Transpiler.md).

```csharp
using CSharpTranspiler.Compilation;

Script script = ScriptCompiler.Compile("int x = 2; Console.WriteLine(x * 21);", "answer");
new Executor(script).ExecuteScript();
```

Or for a file, with the [command line](CommandLine.md): `cryptex run script.cs`.

**Rule: a script does what C# does, or it is refused.** The exceptions are in [Differences](#differences-from-c). A `ScriptCompileException` tells the line and column, for wrong C# and for C# outside the subset.

## The form of a script

Either statements outside of a class, with functions between them:

```csharp
Console.WriteLine(Add(2, 3));
return 7;                       // the exit code

int Add(int a, int b) => a + b;
```

Or one class with static methods and constants. The script starts at `Main`, which has no parameters and returns `void` or `int`:

```csharp
class Program
{
    const int LIMIT = 3;

    static void Main() => Console.WriteLine(Twice(LIMIT));

    static int Twice(int n) => n * 2;
}
```

A file cannot have both. The namespaces `System` and `System.Collections.Generic` are always there. `BigInteger` needs `using System.Numerics;`, and no other `using` is accepted.

## Supported language

| Area | Supported | Refused |
|---|---|---|
| Types | `int`, `long`, `decimal`, `bool`, `char`, `string`, `BigInteger`, `T[]`, `List<T>`, `var` | `float`, `double`, unsigned and small types, `null`, `T?`, tuples, own types |
| Variables | With a value; several in one line; `const` | Without a value |
| Numbers | `+ - * / %`, `& \| ^ ~`, `<< >>`, `++ --`, all forms with `=` | `>>>`, `%` for `decimal`, `checked` |
| Comparison | Numbers, characters; `==` and `!=` also for `string` and `bool` | Arrays and lists |
| Logic | `&& \|\| !`, `& \| ^` for `bool`, `?:` | `??`, `is`, `switch` |
| Conversions | All of C# between these types | A character from a number that is not constant |
| Text | `+`, `$"{x}"` in all forms, `s[i]`, `Length`, `ToString()`, `string.CompareOrdinal`, `string.Empty` | Width and format as in `{x:f2}`, all other methods |
| Arrays | `[1, 2]`, `new int[] { 1, 2 }`, `new[] { 1, 2 }`, `new int[n]`, `a[i]`, `Length` | `new T[n]` where the elements would be `null`, `int[,]`, `^1`, `..` |
| Lists | `[]`, `new()`, `new List<int> { 1 }`, `list[i]`, `Count`, `Add`, `RemoveAt` | All other methods |
| Control flow | `if`, `while`, `do`, `for`, `foreach` over arrays, lists and strings, `break`, `continue`, `return` | `switch`, `goto`, `try`, `throw`, `using` |
| Functions | Parameters, results, recursion, `=>` | Two with the same name, default values, `ref`, `out`, type parameters, functions inside of functions, functions as values |
| Output | `Console.WriteLine` with one value or none | `Console.Write`, several values |
| Limits | `MinValue` and `MaxValue` of `int`, `long` and `decimal` | |

Lines that start with `#` are refused.

## Numbers

- **`int` and `long` overflow as in C#:** `int.MaxValue + 1` in a variable gives `-2147483648`. The compiler adds three instructions after each `+`, `-`, `*` and `<<` for that. `BigInteger` and `decimal` do not need them, so a script that calculates a lot is faster with `BigInteger`.
- **Constants are calculated when compiling.** One that does not fit its type is an error, as in C#.
- **`decimal` is the float of the VM**, so it gives the same digits as in C#. The two binary types would not, so they are refused.
- A cast from `decimal` or `BigInteger` to a type where the number does not fit stops the script with `VM2041`. C# throws an exception there.

## Hooks

A comment declares each [hook](Hooks.md):

```csharp
// hook Player::Heal(int) -> int
// hook World::Names(long) -> string[]

int health = Player.Heal(25);
foreach (string name in World.Names(5)) Console.WriteLine(name);
```

The VM only knows integers of any size and arrays of anything. So the comment uses the types of C#, which say what the script can do with a value:

| In the comment | In the signature of the hook |
|---|---|
| `int`, `long`, `BigInteger` | `int` |
| `decimal`, or `float` | `float` |
| `string` | `string` |
| `int[]` and arrays of the other types above | `array` |

A result that does not fit into `int` or `long` stops the script with `VM2041`. The elements of an array are not checked.

## Differences from C#

- **An exit code must be constant**, because the instruction `exit` needs that.
- **Functions do not see the variables around them**, because every call has its own slots. They can use a `const`. Other values have to be passed as arguments.
- **An exception ends the script** with the error of the VM, for example `VM2030` for a wrong index and `VM2015` for a division by zero.
- **`foreach` over a list** stops with `VM2042` if the number of elements has changed. C# also throws an exception if an element was replaced, or if as many were added as removed. A script goes on then.
- **`int.MinValue % -1`** is 0. C# throws an exception on most computers.
- **`string.CompareOrdinal`** gives -1, 0 or 1. C# only promises the sign.
- Constants of a class have to be declared before the constants that use them.

## The parser

The source is read by [Roslyn](https://github.com/dotnet/roslyn), the compiler of C# itself, in version 5.0.0. It works with Native AOT and adds about 10 MB to an application that includes this front end.

Roslyn runs out of stack for some deeply nested code, which ends the whole process. So the front end checks the nesting first and refuses more than 200 levels. **There is no limit for the time.** Some short sources with about 25 nested brackets keep the parser busy for minutes. An application that compiles sources from strangers should do that in a process that it can stop.
