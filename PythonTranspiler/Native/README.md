# Native code of the Python front end

| Folder | Content | Version | Licence |
|---|---|---|---|
| `tree-sitter` | [tree-sitter](https://github.com/tree-sitter/tree-sitter), without the parts for WebAssembly | 0.27.3 | MIT |
| `tree-sitter-python` | [The grammar of Python](https://github.com/tree-sitter/tree-sitter-python) | 0.25.0 | MIT |
| `cryptex_python.c` | The functions that C# calls | | As Cryptex |

`dotnet build` compiles them, see `../Native.targets`.

## Change to the original

In `tree-sitter-python/src/scanner.c`, the loop that saves the indentation has the condition `size + 1 < TREE_SITTER_SERIALIZATION_BUFFER_SIZE` instead of `size < …`. Each round writes two bytes, so the original writes one byte behind the buffer when a source has about 500 levels of indentation and an open string. That ends the process. Keep the change when you replace the file with a newer version, unless it is fixed there. `NativeParserTest` checks it.
