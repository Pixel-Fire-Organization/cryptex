namespace Cryptex.VM.Execution;

/// <summary>The slots of one call inside the memory of the executor.</summary>
internal readonly record struct MemoryWindow(long FirstSlot, int UsedSlots);
