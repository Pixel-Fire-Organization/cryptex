using System.Text;
using Cryptex.VM.Assembler;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Scripts;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Execution.Scripts.Validation;
using Cryptex.VM.Hooks;

namespace Cryptex.Cli;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args is ["--help" or "-h" or "help", ..])
        {
            Console.WriteLine(Arguments.Usage);
            return ExitCodes.SUCCESS;
        }

        if (args is ["--version"])
        {
            Console.WriteLine($"VM version {Executor.VM_VERSION}");
            return ExitCodes.SUCCESS;
        }

        if (args.Length == 0)
        {
            Console.Error.WriteLine(Arguments.Usage);
            return ExitCodes.WRONG_ARGUMENTS;
        }

        StreamWriter? log = null;
        try
        {
            var arguments = Arguments.Read(args);
            // Opened before anything runs, because a missing log must not be noticed only when it is needed.
            log = arguments.Log is null ? null : Files.OpenLog(arguments.Log);
            return Run(arguments);
        }
        catch (ToolException ex)
        {
            foreach (var message in ex.Messages)
            {
                Console.Error.WriteLine(message);
                log?.WriteLine(message);
            }

            return ex.ExitCode;
        }
        finally
        {
            log?.Dispose();
        }
    }

    private static int Run(Arguments arguments)
    {
        var limits = arguments.ReadLimits();
        return arguments.Command switch
        {
            "compile" => Compile(arguments, limits),
            "check" => Check(arguments, limits),
            "run" => RunScript(arguments, limits),
            _ => Inspect(arguments, limits)
        };
    }

    private static int Compile(Arguments arguments, ExecutorLimits limits)
    {
        var script = ScriptFiles.Compile(arguments.File, limits);
        var output = arguments.Output ?? Path.ChangeExtension(arguments.File, ScriptFiles.EXTENSION);
        CheckOutput(arguments.File, output);

        if (arguments.PrivateKey is null)
        {
            Files.WriteBytes(output, ScriptLoader.Save(script));
            return ExitCodes.SUCCESS;
        }

        using var key = ScriptFiles.ReadPrivateKey(arguments.PrivateKey);
        byte[] data;
        try
        {
            data = ScriptLoader.SaveRelease(script, key);
        }
        catch (ArgumentException)
        {
            throw new ToolException(ExitCodes.FILE_ERROR, $"{arguments.PrivateKey}: The key is not on the curve P-256.");
        }

        Files.WriteBytes(output, data);
        return ExitCodes.SUCCESS;
    }

    private static int Check(Arguments arguments, ExecutorLimits limits)
    {
        // Loading and compiling already failed on errors, but they do not return the warnings.
        foreach (var warning in ScriptValidator.Validate(Open(arguments, limits), limits).Warnings)
            Console.WriteLine($"{arguments.File}: Warning: {warning.Message}");

        Console.WriteLine($"{arguments.File}: No errors.");
        return ExitCodes.SUCCESS;
    }

    private static int RunScript(Arguments arguments, ExecutorLimits limits)
    {
        var path = arguments.File;
        var executor = new Executor(Open(arguments, limits), limits) { Console = ScriptConsole.SystemConsole };

        // Hooks come from an application, so there are none here.
        var missing = executor.Attach(new HookRegistry());
        if (missing.Count > 0)
            throw new ToolException(ExitCodes.REFUSED,
                [.. missing.Select(problem => $"{path}: The script needs the hook {problem.Declared}, which only an application can offer.")]);

        if (!executor.ExecuteScript())
        {
            var error = executor.LastError!;
            throw new ToolException(ExitCodes.RUNTIME_ERROR, error.Source is { } place
                ? $"{path}({place.Line},{place.Column}): {(int)error.Code} | {error.Message}"
                : $"{path}: {error}");
        }

        var result = executor.GetExitCode();
        return result >= int.MinValue && result <= int.MaxValue
            ? (int)result
            : throw new ToolException(ExitCodes.RESULT_OUT_OF_RANGE,
                $"{path}: The script returned {result}, which does not fit in an exit code of 32 bits.");
    }

    private static int Inspect(Arguments arguments, ExecutorLimits limits)
    {
        var path = arguments.File;
        if (Files.GetSize(path) <= limits.MaxFileSize &&
            ScriptLoader.ReadBuildType(Files.ReadBytes(path)) is ScriptBuildType.Release)
            throw new ToolException(ExitCodes.REFUSED, $"{path}: A release script cannot be inspected.");

        var text = ScriptDisassembler.Disassemble(ScriptFiles.Load(path, limits, arguments.PublicKeys, allowDebug: true), limits);
        if (arguments.Output is not null)
        {
            CheckOutput(path, arguments.Output);
            Files.WriteText(arguments.Output, text);
        }
        else if (Console.IsOutputRedirected)
        {
            // The encoding of the console may not have all characters, and the text may become a source file again.
            using var output = Console.OpenStandardOutput();
            output.Write(Encoding.UTF8.GetBytes(text));
        }
        else
        {
            Console.Write(text);
        }

        return ExitCodes.SUCCESS;
    }

    private static Script Open(Arguments arguments, ExecutorLimits limits) => ScriptFiles.IsSource(arguments.File)
        ? ScriptFiles.Compile(arguments.File, limits)
        // Someone who gives a key wants signed scripts only. Anyone could turn one into a debug script and change it.
        : ScriptFiles.Load(arguments.File, limits, arguments.PublicKeys, allowDebug: arguments.PublicKeys.Count == 0);

    private static void CheckOutput(string input, string output)
    {
        if (string.Equals(Path.GetFullPath(input), Path.GetFullPath(output), StringComparison.OrdinalIgnoreCase))
            throw new ToolException(ExitCodes.WRONG_ARGUMENTS, $"{output}: The output would replace the input.");
    }
}
