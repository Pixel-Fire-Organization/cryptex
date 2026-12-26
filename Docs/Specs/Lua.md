# Lua

The Lua front end compiles a subset of Lua 5.4 into scripts. [Built] It is one of the [front ends](Transpiler.md).

```csharp
using LuaTranspiler.Compilation;

Script script = ScriptCompiler.Compile("local x = 2 print(x * 21)", "answer");
new Executor(script).ExecuteScript();
```

Or for a file, with the [command line](CommandLine.md): `cryptex run script.lua`.

```lua
-- hook Player::Heal(int) -> int

local wounds = {5, 10, 25}
wounds[#wounds + 1] = 40

local function heal(amount)
  if amount > 30 then return nil end
  return Player.Heal(amount)
end

for i, wound in ipairs(wounds) do
  print(i, heal(wound) or 0)
end
os.exit(7)
```

A `ScriptCompileException` tells the line and column, for wrong Lua and for Lua outside the subset.

## Supported language

| Area | Supported | Refused |
|---|---|---|
| Values | Integers, floats, strings, `true`, `false`, `nil`, lists | Tables with keys, metatables, coroutines, functions as values |
| Variables | `local`, `<const>`, global variables outside of functions, `a, b = b, a` | `<close>`, setting a global variable in a function |
| Numbers | `+ - * / // %`, `& \| ~ << >>`, `^` with a whole exponent from 0 to 100 that is written in the source | Other exponents, hexadecimal floats |
| Comparison | Numbers with numbers, strings with strings, everything with `nil` | `==` between lists |
| Logic | `and`, `or`, `not`, with the values that Lua gives | |
| Text | `..`, `#s`, `s:sub(i, j)`, `s:len()`, `tostring` | All other methods, texts as numbers such as `"1" + 1` |
| Lists | `{1, 2}`, `t[i]`, `#t`, `t[#t + 1] = x`, `table.insert`, `table.remove`, `ipairs` | `pairs`, `table.sort`, `table.concat` and others |
| Control flow | `if`, `while`, `repeat`, both forms of `for`, `break`, `do`, `return` | `goto` |
| Functions | `function f()`, `local function f()`, `local f = function()`, recursion, fewer arguments than parameters | `...`, several results, more arguments than parameters, functions in blocks and in functions |
| Others | `print`, `math.floor`, `math.maxinteger`, `math.mininteger`, `os.exit` with a number that is written in the source | The rest of the standard library |

Functions of the application are [hooks](Hooks.md). A comment `-- hook Player::Heal(int) -> int` declares one, and `Player.Heal(25)` calls it. A hook can also add what is missing above, for example `math::sqrt`.

## nil

`nil` is an empty slot. A variable without a value, a missing argument, a `return` without a value and an element outside of a list are all `nil`. It can be compared, tested, stored and printed. Calculating with it stops the script with `VM2011`.

There is no fixed slot that stays empty for it. `load` can empty any slot, and in a function the first slots belong to the arguments.

## Kinds

Each variable, parameter, result and list has one [kind](Transpiler.md#kinds) that the compiler works out, or `nil`. In Lua, a variable can hold a number and later a text. Here that is refused.

**Integers and floats are different kinds.** They can be mixed in calculations and comparisons, but a variable has only one of them:

```lua
local sum = 0
sum = sum + 0.5     -- refused: sum is an integer

local total = 0.0
total = total + 1   -- fine
```

## Numbers

- **Integers have 64 bits and wrap around**, as in Lua. The compiler adds three instructions after each `+`, `-` and `*` for that.
- `//` and `%` round down, and `>>` fills with zeros, as in Lua.
- **A float is a `decimal`**, because that is the float of the VM. In Lua it is binary. So:

| | Lua | Cryptex |
|---|---|---|
| `0.1 + 0.2 == 0.3` | `false` | `true` |
| Largest float | About 1.8e308 | About 7.9e28. More stops the script. |
| `1 / 0` | `inf` | Stops the script |
| `-0.0` | Exists | Is `0.0` |
| Integers above 2^53 as floats | Lose digits | Keep them |

Floats print as in Lua, with up to 14 digits: `3.0`, `0.1`, `1e+15`. The last digit can differ, because the value itself does.

## Lists

- The first index is 1. An index outside of the list reads `nil`.
- Only the index right after the last element adds one. Every other index outside, also 0, stops the script with `VM2030`. In Lua it would become a key.
- `nil` in the last element removes it. `nil` further in front leaves a hole, and `ipairs` stops there. `#t` is always a position with a value and nothing after it. If a list has holes, Lua may choose another one of these positions.
- `nil` as an index stops the script. In Lua it reads `nil`.

## Other differences from Lua

- **Functions do not see the local and global variables of the script**, because every call has its own slots. They can use a `<const>` whose value is written in the source. Other values have to be passed as arguments.
- **A function must be declared above the first call that needs it.** Lua only notices this when it runs.
- **A function that ends without `return` gives `nil`** if another place in it returns a value. In Lua it gives nothing there, so `print(f())` prints an empty line and not `nil`. If no place returns a value, using the result is refused.
- **A string has UTF-16 characters** and not bytes, so `#"é"` is 1 and not 2.
- An error ends the script. There is no `pcall`.

## The parser

The source is read by [Loretta](https://github.com/GGG-KILLER/Loretta) 0.2.13, which is written in C# and works with Native AOT. It accepts some code that is not Lua, such as `!=` and `continue`, and the front end refuses that.

Loretta fails with an internal error on deeply nested code. So the front end first counts the nesting and refuses more than 200 levels, the same limit as in Lua itself.
