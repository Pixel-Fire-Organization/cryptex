using Cryptex.VM.Execution.Scripts;
using Cryptex.VM.Execution.Scripts.Validation;
using JavaScriptTranspiler.Data;

namespace JavaScriptTranspiler.Compilation;

/// <summary>
///     Compiles the supported JavaScript subset into a validated Cryptex <see cref="Script" />.
/// </summary>
public static class ScriptCompiler
{
    /// <exception cref="Exceptions.JavaScriptASTParseException">The source is not valid JavaScript.</exception>
    /// <exception cref="ScriptCompileException">The source uses something outside the supported subset.</exception>
    public static Script Compile(string source, string name = "script")
    {
        Transpiler.Transpile(source, out ProgramNode? program);
        if (program is null)
            throw new InvalidOperationException("The JavaScript syntax tree could not be built.");

        var script = new CodeGenerator(source, name).Generate(program);

        var result = ScriptValidator.Validate(script);
        if (!result.IsValid)
            throw new InvalidOperationException(
                "The compiler produced an invalid script: " + string.Join("; ", result.Errors.Select(e => e.Message)));

        return script;
    }
}
