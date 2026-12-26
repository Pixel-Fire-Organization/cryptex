using Cryptex.VM.Assembler;
using Cryptex.VM.Composition;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.Compiler;

/// <summary>
///     Functions that generated code calls. A script only gets those that it uses. Their names contain a space, so no
///     function of the source has the same.
/// </summary>
/// <remarks>
///     A list is an array of two arrays: element 0 is an array with the elements and room for more, element 1 is an
///     array with only the length. Variables share the outer array, so all of them see a list that has grown.
/// </remarks>
internal sealed class RuntimeLibrary
{
    /// <summary>Takes a list and a value, and returns the new length.</summary>
    internal const string APPEND = "list append";

    /// <summary>Takes a list, and returns an array with exactly its elements.</summary>
    internal const string TO_ARRAY = "list to array";

    /// <summary>Takes a list and a valid index, and returns the element that was there.</summary>
    internal const string REMOVE = "list remove";

    /// <summary>Takes a count and a value, and returns a new list.</summary>
    internal const string FILL = "list fill";

    /// <summary>Takes a list, and removes all elements at its end that are empty.</summary>
    internal const string TRIM = "list trim";

    /// <summary>Takes a list and a valid index, and moves the last element there.</summary>
    internal const string MOVE_LAST = "list move last";

    /// <summary>Takes a list, a first index and the index after the last one, which are valid, and returns a new list.</summary>
    internal const string PART = "list part";

    /// <summary>Takes an index of <see cref="Tree.Slice" />, the length, and the index to use for <see cref="Tree.Nil" />.</summary>
    internal const string SLICE_BOUND = "slice bound";

    /// <summary>Takes a string and two positions, see <see cref="Tree.TextPart" />.</summary>
    internal const string TEXT_PART = "text part";

    /// <summary>Takes an integer and a count, see <see cref="Tree.Shift64" />.</summary>
    internal const string SHIFT = "shift 64";

    /// <summary>
    ///     Takes a float, the smallest integer with as many digits as the text may have, and the exponent from which on
    ///     the text shows it.
    /// </summary>
    internal const string FLOAT_TEXT = "float text";

    private const string SOURCE = """
        .entry "list append"

        .chunk "list append"
            arraccess $2, $0, 0     ; the elements
            arraccess $3, $0, 1
            arraccess $4, $3, 0     ; the length
            arrlen $5, $2
            cmp $4, $5
            jls store
            addimm $5, 16           ; no room, so move to a larger array
            arrcreate $6, $5
            load $7, 0
        next:
            cmp $7, $4
            jge moved
            arraccess $8, $2, $7
            arrset $8, $6, $7
            inc $7
            jmp next
        moved:
            arrset $6, $0, 0
            load $2, $6
        store:
            arrset $1, $2, $4
            inc $4
            arrset $4, $3, 0
            res $4
            ret

        .chunk "list to array"
            arraccess $1, $0, 0
            arraccess $2, $0, 1
            arraccess $2, $2, 0
            arrcreate $3, $2
            load $4, 0
        next:
            cmp $4, $2
            jge end
            arraccess $5, $1, $4
            arrset $5, $3, $4
            inc $4
            jmp next
        end:
            res $3
            ret

        .chunk "list remove"
            arraccess $2, $0, 0     ; the elements
            arraccess $3, $0, 1
            arraccess $4, $3, 0     ; the length
            arraccess $5, $2, $1
            dec $4
        next:
            cmp $1, $4
            jge end
            load $6, $1
            inc $6
            arraccess $7, $2, $6
            arrset $7, $2, $1
            load $1, $6
            jmp next
        end:
            load $7, empty
            arrset $7, $2, $4       ; so that the array does not hold it twice
            arrset $4, $3, 0
            res $5
            ret

        .chunk "list fill"
            arrcreate $2, $0
            load $3, 0
        next:
            cmp $3, $0
            jge end
            arrset $1, $2, $3
            inc $3
            jmp next
        end:
            arrcreate $4, 1
            arrset $0, $4, 0
            arrcreate $5, 2
            arrset $2, $5, 0
            arrset $4, $5, 1
            res $5
            ret

        .chunk "list trim"
            arraccess $1, $0, 0     ; the elements
            arraccess $2, $0, 1
            arraccess $3, $2, 0     ; the length
            load $4, 0              ; also the kind of an empty slot
        next:
            cmp $3, $4
            jle end
            dec $3
            arraccess $5, $1, $3
            type $5, $5
            cmp $5, $4
            jeq next
            inc $3
        end:
            arrset $3, $2, 0
            ret

        .chunk "list move last"
            arraccess $2, $0, 0     ; the elements
            arraccess $3, $0, 1
            arraccess $3, $3, 0
            dec $3
            arraccess $4, $2, $3
        next:
            cmp $3, $1
            jle end
            load $5, $3
            dec $5
            arraccess $6, $2, $5
            arrset $6, $2, $3
            load $3, $5
            jmp next
        end:
            arrset $4, $2, $1
            ret

        .chunk "list part"
            arraccess $3, $0, 0     ; the elements
            load $4, $2
            sub $4, $1              ; the new length
            arrcreate $5, $4
            load $6, 0
        next:
            cmp $6, $4
            jge end
            arraccess $7, $3, $1
            arrset $7, $5, $6
            inc $1
            inc $6
            jmp next
        end:
            arrcreate $6, 1
            arrset $4, $6, 0
            arrcreate $7, 2
            arrset $5, $7, 0
            arrset $6, $7, 1
            res $7
            ret

        .chunk "slice bound"
            type $3, $0
            load $4, 0              ; also the kind of an empty slot
            cmp $3, $4
            jeq missing
            cmp $0, $4
            jge high
            add $0, $1              ; from the end
            cmp $0, $4
            jge done
            load $0, $4
            jmp done
        high:
            cmp $0, $1
            jle done
            load $0, $1
        done:
            res $0
            ret
        missing:
            res $2
            ret

        .chunk "text part"
            strlen $3, $0
            load $4, 0
            cmp $1, $4
            jgr first
            cmp $1, $4
            jeq one
            add $1, $3              ; from the end
            inc $1
            cmp $1, $4
            jgr first
        one:
            load $1, 1
        first:
            cmp $2, $4
            jge last
            add $2, $3
            inc $2
        last:
            cmp $2, $3
            jle inside
            load $2, $3
        inside:
            cmp $1, $2
            jgr nothing
            dec $1
            strsub $5, $0, $1, $2
            res $5
            ret
        nothing:
            load $5, ""
            res $5
            ret

        .chunk "shift 64"
            load $2, 18446744073709551615
            and $0, $2              ; without a sign
            load $3, 0
            load $4, 64
            cmp $1, $3
            jls right
            cmp $1, $4
            jge nothing
            shlmem $0, $1
            jmp sign
        right:
            neg $1
            cmp $1, $4
            jge nothing
            shrmem $0, $1
        sign:
            addimm $0, 9223372036854775808
            and $0, $2
            subimm $0, 9223372036854775808
            res $0
            ret
        nothing:
            res $3
            ret

        .chunk "float text"
            load $3, ""             ; the sign
            load $4, 0.0
            cmp $0, $4
            jgr positive
            cmp $0, $4
            jeq zero
            load $3, "-"
            neg $0
        positive:
            load $5, 0              ; the exponent
            load $6, 10.0
            load $7, 1.0
        large:
            cmp $0, $6
            jls small
            divf $0, $6
            inc $5
            jmp large
        small:
            cmp $0, $7
            jge scaled
            mulf $0, $6
            dec $5
            jmp small
        scaled:
            load $8, $1             ; round to a whole number with all digits
            itof $8
            mulf $0, $8
            load $9, $0
            ftoi $9
            load $10, $9
            itof $10
            subf $0, $10
            load $14, 0
            load $11, 0.5
            cmp $0, $11
            jls rounded
            cmp $0, $11
            jgr up
            load $12, $9
            modimm $12, 2
            cmp $12, $14
            jeq rounded
        up:
            inc $9
        rounded:
            load $13, $1
            mulimm $13, 10
            cmp $9, $13
            jls strip
            load $9, $1
            inc $5
        strip:
            load $12, $9
            modimm $12, 10
            cmp $12, $14
            jnq digits
            divimm $9, 10
            jmp strip
        digits:
            numstr $15, $9
            strlen $16, $15
            load $17, "0"
            load $18, -4
            cmp $5, $18
            jls exponent
            cmp $5, $2
            jge exponent
            cmp $5, $14
            jls fraction
            load $19, $5
            inc $19
        pad:
            cmp $16, $19
            jge split
            strappend $15, $17
            inc $16
            jmp pad
        split:
            strsub $20, $15, 0, $19
            load $21, "."
            strappend $20, $21
            cmp $16, $19
            jeq whole
            strsub $21, $15, $19, $16
            strappend $20, $21
            jmp done
        whole:
            strappend $20, $17
            jmp done
        fraction:
            load $20, "0."
        zeros:
            inc $5
            cmp $5, $14
            jge tail
            strappend $20, $17
            jmp zeros
        tail:
            strappend $20, $15
            jmp done
        exponent:
            strsub $20, $15, 0, 1
            load $19, 1
            cmp $16, $19
            jeq mark
            load $21, "."
            strappend $20, $21
            strsub $21, $15, 1, $16
            strappend $20, $21
        mark:
            load $21, "e+"
            cmp $5, $14
            jge number
            load $21, "e-"
            neg $5
        number:
            strappend $20, $21
            load $22, 10
            cmp $5, $22
            jge wide
            strappend $20, $17
        wide:
            numstr $21, $5
            strappend $20, $21
        done:
            strappend $3, $20
            res $3
            ret
        zero:
            load $3, "0.0"
            res $3
            ret
        """;

    private readonly SortedSet<string> m_used = new(StringComparer.Ordinal);

    internal string Use(string name)
    {
        m_used.Add(name);
        return name;
    }

    internal void AddTo(ScriptComposer composer, ConstantTable constants)
    {
        if (m_used.Count == 0)
            return;

        if (!ScriptAssembler.TryAssemble(SOURCE, out var library, out var errors))
            throw new InvalidOperationException(string.Join("; ", errors));

        var values = ScriptComposer.FromExisting(library);
        foreach (var chunk in library.Chunks)
            if (m_used.Contains(chunk.ChunkName!))
                composer.AddChunk(new ScriptChunk(chunk.ChunkName, [.. chunk.Instructions.Select(Move)]));

        ScriptInstruction Move(ScriptInstruction instruction)
        {
            return new ScriptInstruction(instruction.Code,
                [.. instruction.Args.Select(operand => operand.Type is InstructionArgumentType.Constant ? constants.Get(values.GetConstant(operand.Value)) : operand)]);
        }
    }
}
