using KeraLua;

namespace LuaTranspiler.Tests;

/// <summary>Every scenario must print the same in the real Lua 5.4.</summary>
public sealed class RealLuaTest
{
    // Collects what the script prints, and what the hooks of the tests do. "os.exit" would end the process of the tests.
    private const string BEFORE = """
                                  local lines = {}
                                  function print(...)
                                    local texts = table.pack(...)
                                    for i = 1, texts.n do texts[i] = tostring(texts[i]) end
                                    lines[#lines + 1] = table.concat(texts, "\t")
                                  end
                                  local exit = {}
                                  os.exit = function(code)
                                    if code == true then code = 0 elseif code == false then code = 1 end
                                    if code and code ~= 0 then lines[#lines + 1] = "exit " .. code end
                                    error(exit)
                                  end
                                  Game = { Add = function(a, b) return a + b end, Announce = function(text) print("announced: " .. text) end }
                                  function RunScenario(source)
                                    local ok, problem = pcall(assert(load(source)))
                                    if not ok and problem ~= exit then return "failed: " .. tostring(problem) end
                                    return table.concat(lines, "\n")
                                  end
                                  """;

    public static TheoryData<string> Sources() =>
    [
        .. Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "Sources", LuaFrontEnd.Name), "*" + LuaFrontEnd.Extension, SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(AppContext.BaseDirectory, path))
    ];

    [Theory]
    [MemberData(nameof(Sources))]
    public void Scenario_GivesTheSameInRealLua(string path)
    {
        var expected = File.ReadLines(ExpectedPath(Path.Combine(AppContext.BaseDirectory, path)))
            .Where(line => line.StartsWith("> ", StringComparison.Ordinal) || line.StartsWith("exit ", StringComparison.Ordinal))
            .Select(line => line.StartsWith('>') ? line[2..] : line);

        Assert.Equal(expected, Run(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, path))).Split('\n'));
    }

    private static string ExpectedPath(string source)
    {
        var own = Path.ChangeExtension(source, ".expected");
        return File.Exists(own) ? own : Path.Combine(AppContext.BaseDirectory, "Sources", "Common", Path.GetFileName(own));
    }

    private static string Run(string source)
    {
        using var lua = new Lua();
        lua.OpenLibs();
        Assert.False(lua.DoString(BEFORE), "The preparation failed.");
        lua.GetGlobal("RunScenario");
        lua.PushString(source);
        lua.Call(1, 1);
        return lua.ToString(-1);
    }
}
