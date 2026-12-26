using Cryptex.Compiler.Tree;
using Cryptex.VM.Composition;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Scripts;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.Compiler;

/// <summary>Turns the shared form of a program into a script. The last step of every front end.</summary>
public static class ProgramCompiler
{
    /// <param name="program">The program. Every object in it may only be used once, and only for one call.</param>
    /// <param name="limits">The limits of the executor that will run the script.</param>
    /// <returns>A validated script.</returns>
    /// <exception cref="ScriptCompileException">The program uses kinds in a way that cannot be translated, or too many slots.</exception>
    public static Script Compile(Program program, ExecutorLimits? limits = null)
    {
        limits ??= ExecutorLimits.Default;

        KindResolver.Resolve(program);

        var composer = ScriptComposer.Create(program.Name);
        var parts = new ScriptParts(composer, program);
        composer.WithEntryPoint(parts.NameOf(program.Functions[0]));
        foreach (var function in program.Functions)
            composer.AddChunk(CodeGenerator.Generate(function, parts, limits.HighestSlot));
        parts.Library.AddTo(composer, parts.Constants);
        var script = composer.Build();

        var result = ScriptValidator.Validate(script, limits);
        if (!result.IsValid)
            throw new InvalidOperationException(
                "The compiler produced an invalid script: " + string.Join("; ", result.Errors.Select(e => e.Message)));

        return script;
    }
}
