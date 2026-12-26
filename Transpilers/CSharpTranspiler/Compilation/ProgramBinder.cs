using Cryptex.Compiler;
using Cryptex.Compiler.Tree;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSharpTranspiler.Compilation;

/// <summary>
///     Finds the methods of a source and the place where it starts: either statements outside of a class, or a method
///     <c>Main</c> in the only class.
/// </summary>
internal sealed class ProgramBinder
{
    private const string MAIN = "Main";

    private static readonly HashSet<string> s_namespaces = ["System", "System.Collections.Generic", "System.Numerics"];

    private readonly HookDeclarations m_hooks;
    private readonly TypeReader m_types = new();
    private readonly Dictionary<string, Method> m_methods = [];

    private ProgramBinder(HookDeclarations hooks) => m_hooks = hooks;

    /// <exception cref="ScriptCompileException">The source breaks a rule of C#, or uses something outside the supported subset.</exception>
    internal static Program Bind(CompilationUnitSyntax root, string name)
    {
        var binder = new ProgramBinder(HookDeclarations.Read(root));
        var functions = binder.Bind(root);
        return new Program(name, functions) { Hooks = binder.m_hooks.Signatures };
    }

    private List<Function> Bind(CompilationUnitSyntax root)
    {
        if (root.AttributeLists.FirstOrDefault() is { } attribute)
            throw Errors.NotSupported(attribute);
        if (root.Externs.FirstOrDefault() is { } alias)
            throw Errors.NotSupported(alias);
        ReadUsings(root.Usings);

        if (root.Members.FirstOrDefault() is not GlobalStatementSyntax)
            return BindClass(FindClass(root.Members));

        var statements = root.Members.Select(member => member is GlobalStatementSyntax global
            ? global.Statement
            : throw Errors.At(member, "A script with statements outside of a class cannot have types as well.")).ToList();
        foreach (var function in statements.OfType<LocalFunctionStatementSyntax>())
            Declare(function);
        return [MethodBinder.BindStart(MAIN, statements, m_methods, m_hooks, m_types), .. m_methods.Values.Select(method => method.Function)];
    }

    private void ReadUsings(SyntaxList<UsingDirectiveSyntax> usings)
    {
        foreach (var directive in usings)
        {
            var name = directive.Name?.ToString();
            if (name is null || directive.Alias is not null || !directive.StaticKeyword.IsKind(SyntaxKind.None)
                || !directive.UnsafeKeyword.IsKind(SyntaxKind.None) || !s_namespaces.Contains(name))
                throw Errors.At(directive, $"Only these can be used: {string.Join(", ", s_namespaces)}.");
            m_types.HasNumerics |= name == "System.Numerics";
        }
    }

    private ClassDeclarationSyntax FindClass(SyntaxList<MemberDeclarationSyntax> members)
    {
        if (members.Count == 0)
            throw new ScriptCompileException("The source has no statements and no class with a method 'Main'.", new CodeLocation(1, 1));
        if (members.Count > 1)
            throw Errors.At(members[1], "Only one class is supported.");

        switch (members[0])
        {
            case BaseNamespaceDeclarationSyntax space:
                if (space.Externs.FirstOrDefault() is { } alias)
                    throw Errors.NotSupported(alias);
                ReadUsings(space.Usings);
                return space.Members.Count > 0 ? FindClass(space.Members) : throw Errors.At(space, "The namespace has no class.");
            case ClassDeclarationSyntax { TypeParameterList: null, ParameterList: null, BaseList: null, AttributeLists.Count: 0 } type:
                CheckModifiers(type.Modifiers, SyntaxKind.PublicKeyword, SyntaxKind.InternalKeyword, SyntaxKind.StaticKeyword, SyntaxKind.SealedKeyword);
                return type;
            default:
                throw Errors.At(members[0], "Only a simple class is supported here.");
        }
    }

    private List<Function> BindClass(ClassDeclarationSyntax type)
    {
        var constants = new Dictionary<string, Local>();
        MethodDeclarationSyntax? main = null;
        foreach (var member in type.Members)
            switch (member)
            {
                case FieldDeclarationSyntax { AttributeLists.Count: 0 } field when field.Modifiers.Any(SyntaxKind.ConstKeyword):
                    CheckModifiers(field.Modifiers, SyntaxKind.ConstKeyword, SyntaxKind.PublicKeyword, SyntaxKind.PrivateKeyword, SyntaxKind.InternalKeyword);
                    break;
                case FieldDeclarationSyntax:
                    throw Errors.At(member, "Only constants can be declared outside of a method.");
                case MethodDeclarationSyntax method when method.Identifier.ValueText == type.Identifier.ValueText:
                    throw Errors.At(method, "A method cannot have the name of its class.");
                case MethodDeclarationSyntax { Identifier.ValueText: MAIN } method:
                    CheckMain(method);
                    main = main is null ? method : throw Errors.At(method, "There can only be one method 'Main'.");
                    break;
                case MethodDeclarationSyntax method:
                    Declare(method);
                    break;
                default:
                    throw Errors.NotSupported(member);
            }

        if (main is null)
            throw Errors.At(type, "The class has no method 'Main'.");

        foreach (var field in type.Members.OfType<FieldDeclarationSyntax>())
        foreach (var (local, name) in MethodBinder.BindConstants(field.Declaration, constants, m_types))
            if (m_methods.ContainsKey(local.Name) || local.Name == MAIN || local.Name == type.Identifier.ValueText || !constants.TryAdd(local.Name, local))
                throw new ScriptCompileException($"The name '{local.Name}' is used twice.", name);

        var hasExitCode = m_types.Read(main.ReturnType, true) == CSharpType.Int;
        var functions = new List<Function>();
        // In the order of the source, so that the first error is reported.
        foreach (var method in type.Members.OfType<MethodDeclarationSyntax>())
            if (method == main)
                functions.Insert(0, MethodBinder.BindStart(main, hasExitCode, constants, m_methods, m_hooks, m_types));
            else
                functions.Add(MethodBinder.Bind(m_methods[method.Identifier.ValueText], constants, m_methods, m_hooks, m_types));
        return functions;
    }

    private void CheckMain(MethodDeclarationSyntax method)
    {
        CheckMethod(method);
        var result = m_types.Read(method.ReturnType, true);
        if (method.ParameterList.Parameters.Count > 0 || (result != CSharpType.Void && result != CSharpType.Int))
            throw Errors.At(method, "'Main' cannot have parameters, and returns 'void' or 'int'.");
    }

    private void Declare(MethodDeclarationSyntax method)
    {
        CheckMethod(method);
        Declare(method, true, method.Identifier, method.ReturnType, method.ParameterList, method.Body, method.ExpressionBody);
    }

    private static void CheckMethod(MethodDeclarationSyntax method)
    {
        if (method.AttributeLists.Count > 0 || method.TypeParameterList is not null || method.ExplicitInterfaceSpecifier is not null)
            throw Errors.At(method, "Only simple methods are supported, without attributes and type parameters.");
        CheckModifiers(method.Modifiers, SyntaxKind.StaticKeyword, SyntaxKind.PublicKeyword, SyntaxKind.PrivateKeyword, SyntaxKind.InternalKeyword);
        if (!method.Modifiers.Any(SyntaxKind.StaticKeyword))
            throw Errors.At(method, "A method must be 'static', because there are no objects.");
    }

    private void Declare(LocalFunctionStatementSyntax function)
    {
        if (function.AttributeLists.Count > 0 || function.TypeParameterList is not null)
            throw Errors.At(function, "Only simple functions are supported, without attributes and type parameters.");
        CheckModifiers(function.Modifiers, SyntaxKind.StaticKeyword);
        Declare(function, function.Modifiers.Any(SyntaxKind.StaticKeyword), function.Identifier, function.ReturnType, function.ParameterList, function.Body, function.ExpressionBody);
    }

    private void Declare(SyntaxNode node, bool isStatic, SyntaxToken identifier, TypeSyntax resultType, ParameterListSyntax parameters, BlockSyntax? body,
        ArrowExpressionClauseSyntax? expression)
    {
        var name = identifier.ValueText;
        if (body is null && expression is null)
            throw Errors.At(node, $"'{name}' has no body.");

        var result = m_types.Read(resultType, true);
        var types = parameters.Parameters.Select(parameter =>
        {
            if (parameter.Default is not null || parameter.Modifiers.Count > 0 || parameter.AttributeLists.Count > 0 || parameter.Type is null)
                throw Errors.At(parameter, "A parameter can only have a type and a name.");
            return m_types.Read(parameter.Type);
        }).ToArray();

        var function = new Function(name, Errors.LocationOf(node), result == CSharpType.Void ? null : result.Kind)
        {
            Parameters = [.. parameters.Parameters.Select((parameter, i) => new Variable(parameter.Identifier.ValueText, types[i].Kind))]
        };
        if (!m_methods.TryAdd(name, new Method(function, isStatic, parameters, types, result, body, expression?.Expression)))
            throw Errors.At(node, $"'{name}' is declared twice. Only one method with a name is supported.");
    }

    private static void CheckModifiers(SyntaxTokenList modifiers, params ReadOnlySpan<SyntaxKind> allowed)
    {
        foreach (var modifier in modifiers)
            if (!allowed.Contains(modifier.Kind()))
                throw new ScriptCompileException($"'{modifier.ValueText}' is not supported here.", SourceReader.LocationOf(modifier.GetLocation()));
    }
}
