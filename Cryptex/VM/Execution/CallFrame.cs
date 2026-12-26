namespace Cryptex.VM.Execution;

/// <summary>What the VM has to remember of a chunk while the chunk that it called is running.</summary>
/// <param name="Chunk">The chunk that waits.</param>
/// <param name="NextInstruction">Where it continues.</param>
/// <param name="ResultSlot">The slot that receives the result of the call.</param>
/// <param name="Slots">The slots of the chunk that waits.</param>
/// <param name="Result">The result that the chunk that waits has set for its own caller so far.</param>
internal readonly record struct CallFrame(int Chunk, int NextInstruction, int ResultSlot, MemoryWindow Slots, VMValue Result);
