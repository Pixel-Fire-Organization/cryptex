using Cryptex.VM.Execution.Scripts;

namespace Cryptex.TranspilerTesting;

/// <summary>
///     What the shared tests need to know about a source language. Its files are in <c>Sources/&lt;Name&gt;</c>, as
///     described in Docs/Specs/Testing.md.
/// </summary>
public interface IFrontEnd
{
    static abstract string Name { get; }

    /// <summary>The extension of source files, with the dot.</summary>
    static abstract string Extension { get; }

    /// <summary>Whether debug data names the variables, so that tests can look at their values.</summary>
    static virtual bool NamesVariables => true;

    /// <summary>Compiles, or throws an exception with a message of the form <c>(line,column): text</c>.</summary>
    static abstract Script Compile(string source);
}
