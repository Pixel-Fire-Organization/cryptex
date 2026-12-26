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
- Pages are never given back while the executor lives, even when all their slots are emptied.

One page takes 48 KiB on a 64-bit system (1,024 values of 48 bytes).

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

Memory belongs to the executor, not to a run. If the host calls `ExecuteChunk` twice on one executor, the second run sees the slots of the first. A new executor starts empty.

## The memory unit [Planned]

One memory unit per executor owns **every** slot, string, array and call frame, and charges each against a limit in bytes that the application sets.

- Integers and strings can grow without bound, so the charge must follow the **real size** of the content. A flat price per slot would not stop a script.
- [Suggested]: replacing or emptying a slot returns its charge.
- A charge that would pass the limit fails, and the script stops. Limit violations are fatal [Proposed].
- [Suggested]: the check comes before the allocation.

What would be charged. The design names slots, strings, arrays and call frames; the amounts are [Suggested]:

| Item | Charge |
|---|---|
| Page | Its full size, when it is created |
| Integer | The size of its digits, if it is not a `long` |
| String | Two bytes per UTF-16 unit |
| Array | Its elements, and the content of each |
| Call frame | Its bookkeeping, see [Functions](Functions.md) |
| Constants | Open question |

### Open questions

- What is the default byte limit?
- `load` copies a value, but .NET shares the text of a string between copies. Is each copy charged in full? Charging in full is simpler and can only overcount.
- Do constants count against the limit, or only against the limit on file size?

## Regions [Planned]

[`reg`](../OpCodes/Memory/Reg.md) limits the current chunk to a range of slots, and [`unreg`](../OpCodes/Memory/UnReg.md) removes the limit. A region keeps a called chunk away from the slots of its caller.

- The bounds are the values in the two operands of `reg`.
- Every read or write outside the region is an error, in every instruction.
- A region must lie inside the caller's region. A chunk can narrow what it may touch, never widen it.
- A chunk can remove only a region that it set itself.
- [Suggested]: without `reg`, a chunk has its caller's region, and the entry chunk has all slots. Otherwise a chunk could escape its caller's region by not using `reg`.
