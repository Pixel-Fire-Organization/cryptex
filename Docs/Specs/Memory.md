# Memory

Where a script keeps its values, and the limits on it. Design sections 5.2, 5.3 and 6.5.

## Slots and pages [Built]

A script sees numbered slots, `$0`, `$1` and so on. Each holds one [value](Values.md) or is empty. Scripts never see addresses or raw memory.

Slots live in pages of 1,024. Page and position come from the slot number:

```
page     = slot >> 10
position = slot & 1023
```

Slot 2,050 is position 2 on page 2.

Rules:

- A new executor has no pages. Every slot is empty.
- Writing to a slot creates all pages **up to** that slot. Reading never creates one.
- The highest slot is 65,535 unless the host sets `ExecutorLimits.HighestSlot`. A script that names a higher or a negative slot fails before anything is allocated.
- Reading a slot that was never written gives `Undefined`.
- Pages are kept until the next run, even when all their slots are emptied.

One page takes 40 KiB on a 64-bit system (1,024 values of 40 bytes).

## `ExecutorMemory`

| Member | Slot below 0 | Slot on a missing page |
|---|---|---|
| `SetSlot(slot, value)` | Fails with `VM2007` | Creates the pages, or fails with `VM2020` above the highest slot |
| `GetSlot(slot)` | Returns `Undefined` | Returns `Undefined` |
| `RemoveSlot(slot)` | Returns `Undefined` | Returns `Undefined` |
| `DumpMemory()` | - | - |

`RemoveSlot` returns the old value. `DumpMemory` lists all filled slots in order, one per line as ``[1]: `11` ``, or returns `<EMPTY>`.

A host reads results through the executor: `GetValueInMemory(slot)` and `DumpMemory()`. It cannot write slots, so data goes into a script as constants or, later, through [hooks](Hooks.md).

## Lifetime

Each [call](Functions.md) has its own slots, numbered from 0. They are empty at the start, except for the arguments, and `ret` empties them again.

Memory lasts for one run. Each `ExecuteScript` or `ExecuteChunk` starts with empty slots. After the run the host can read them until the next one.

## The memory unit [Built]

`ExecutorMemory` is the memory unit: one per executor. It owns every slot, and later every array, and charges each against `ExecutorLimits.MaxMemory`. The default is 64 MiB.

| Item | Charge |
|---|---|
| Page | Its full size of 40 KiB, when it is created |
| Integer | 56 bytes and its size, if it does not fit in 64 bits. Otherwise nothing. |
| String | 24 bytes, and two bytes per UTF-16 unit |
| Open call | 72 bytes |
| Argument that waits for its call | 40 bytes and its content |
| Array [Planned] | Through the same `Charge` method |

- The charge comes **before** the allocation. One that would pass the limit stops the script with `VM2024`, and nothing is changed.
- Replacing or emptying a slot gives its charge back.
- Each copy of a string or integer is charged in full, although .NET shares the data. This can only overcount.
- Constants do not count until a script loads them into a slot. The limit on the file size covers them.
- `Executor.UsedMemory` tells the host what a script uses.

### The size of one integer [Built]

`ExecutorLimits.MaxIntegerSize` limits one integer, by default to 8 KiB, about 19,700 digits. A larger result stops the script with `VM2017`.

- `mul`, `mulimm`, `shl` and `shlmem` check the size before they calculate. Other instructions can add only one bit.
- The limit also bounds the time of one instruction. At the default limit a multiplication takes about 0.2 ms and `print` about 3 ms.
- The validator refuses larger constants. The loader refuses the text of a much larger one without parsing it.

## Regions [Planned]

[`reg`](../OpCodes/Memory/Reg.md) limits the current chunk to a range of slots, and [`unreg`](../OpCodes/Memory/UnReg.md) removes the limit. It was meant to keep a called chunk away from the slots of its caller. Since each call has its own slots, it is no longer needed for that.

- The bounds are the values in the two operands of `reg`.
- Every read or write outside the region is an error, in every instruction.
- A region must lie inside the caller's region. A chunk can narrow what it may touch, never widen it.
- A chunk can remove only a region that it set itself.
- [Suggested]: without `reg`, a chunk has its caller's region, and the entry chunk has all slots. Otherwise a chunk could escape its caller's region by not using `reg`.
