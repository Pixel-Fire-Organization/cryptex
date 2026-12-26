using Cryptex.Compiler.Tree;
using Cryptex.VM.Composition;
using Cryptex.VM.Hooks;

namespace Cryptex.Compiler;

/// <summary>What the chunks of one script share.</summary>
internal sealed class ScriptParts
{
    private readonly ScriptComposer m_composer;
    private readonly Dictionary<Function, string> m_names = [];

    internal ScriptParts(ScriptComposer composer, Program program)
    {
        m_composer = composer;
        Constants = new ConstantTable(composer);
        foreach (var hook in program.Hooks)
            composer.DeclareHook(hook);

        // The composer finds chunks by name, and a source may have a function with the name of the start.
        var used = new HashSet<string>();
        foreach (var function in program.Functions)
        {
            var name = function.Name;
            while (!used.Add(name))
                name += "_";
            m_names.Add(function, name);
        }
    }

    internal ConstantTable Constants { get; }

    internal RuntimeLibrary Library { get; } = new();

    internal string NameOf(Function function) => m_names[function];

    internal int IndexOf(HookSignature hook) => m_composer.DeclareHook(hook);
}
