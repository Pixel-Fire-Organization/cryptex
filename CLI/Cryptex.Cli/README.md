# Cryptex.Cli

The command line tool of [Cryptex](https://github.com/Pixel-Fire-Organization/cryptex), a virtual machine for scripts in
.NET applications.

The packages are in GitHub Packages, not on nuget.org. [Add that feed](https://github.com/Pixel-Fire-Organization/cryptex/blob/master/Docs/Specs/Distribution.md) first.

```bash
dotnet tool install --global Cryptex.Cli

cryptex run script.js         # also .cs, .lua, .py and .casm, text assembly
cryptex compile script.js     # writes script.crx for an application
cryptex check script.js       # only shows errors
cryptex inspect script.crx    # shows the instructions
```

Python scripts can be compiled on Windows x64 and on Linux x64 with glibc. All other languages work wherever .NET 10 does.

[All commands](https://github.com/Pixel-Fire-Organization/cryptex/blob/master/Docs/Specs/CommandLine.md)
