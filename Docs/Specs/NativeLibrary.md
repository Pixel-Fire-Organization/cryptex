# Native library

Cryptex for programs that are not written in .NET: C, C++, Rust, Python and others. Design section 14.2. [Built]

Each release has one archive per platform, `cryptex-win-x64.tar.gz` and `cryptex-linux-x64.tar.gz`:

| File | Content |
|---|---|
| `cryptex.h` | All functions, with their rules. Works in C and C++. |
| `cryptex_native.dll`, `cryptex_native.lib` | The library for Windows, and what a linker needs for it |
| `libcryptex_native.so` | The library for Linux with glibc 2.35 or later |
| `LICENSE`, `*-NOTICES.txt` | Licences. Pass them on with the library. |

The library needs no .NET runtime. Do not rename the DLL, because the `.lib` contains its name.

## Example

```c
#include "cryptex.h"
#include <stdio.h>

static int32_t CRYPTEX_CALL heal(void *user_data, cryptex_call call)
{
    int64_t *health = user_data;
    int64_t amount;
    if (cryptex_get_argument_integer(call, 0, CRYPTEX_NO_ELEMENT, &amount) != CRYPTEX_OK || amount < 0 || amount > 100)
        return 1; /* Stops the script. */
    *health += amount;
    return cryptex_set_result_integer(call, *health);
}

int main(void)
{
    static const char SIGNATURE[] = "Player::Heal(int) -> int";
    static char script[65536], error[1024];
    int64_t health = 75, length;
    cryptex_host host;
    cryptex_status status;
    FILE *file = fopen("game.crx", "rb");
    if (file == NULL)
        return 1;
    length = (int64_t)fread(script, 1, sizeof script, file);
    fclose(file);

    cryptex_create(&host);
    cryptex_use_system_console(host);
    cryptex_allow_debug_scripts(host, 1); /* Only for development. */
    cryptex_set_limit(host, CRYPTEX_MAX_INSTRUCTIONS, 1000000);
    cryptex_register_hook(host, SIGNATURE, sizeof SIGNATURE - 1, heal, &health);

    status = cryptex_load(host, script, length);
    if (status == CRYPTEX_OK)
        status = cryptex_attach(host);
    if (status == CRYPTEX_OK)
        status = cryptex_run(host);
    if (status != CRYPTEX_OK && cryptex_get_error(host, NULL, error, sizeof error, &length) == CRYPTEX_OK)
        fprintf(stderr, "%s\n", error);

    cryptex_destroy(host);
    return status;
}
```

The [command line tool](CommandLine.md) makes `game.crx`. Build the program with one of these, in the folder of the archive:

```bash
clang game.c cryptex_native.lib -o game.exe                 # Windows
cc game.c -L. -lcryptex_native '-Wl,-rpath,$ORIGIN' -o game         # Linux
```

## Rules

| Subject | Rule |
|---|---|
| Handles | A host is a number that is never used again. After `cryptex_destroy` it gives `CRYPTEX_INVALID_HANDLE`, and does not crash. |
| Errors | Every function returns a status. No .NET exception leaves the library. `cryptex_get_error` has the details of the last failure. |
| Text | UTF-8. The caller gives a buffer. If it is too small, the function only tells the needed length. Nothing has to be freed. |
| Threads | Any thread may call, but a host does one thing at a time. A second call gets `CRYPTEX_BUSY` and does not wait. |
| Cancelling | `cryptex_cancel` is the only function that may be called while the host works, from any thread or from a hook. |
| Unloading | Not possible once the library is loaded |

Callbacks must not throw C++ exceptions or use `longjmp` to leave, because .NET code is below them on the stack.

## Loading scripts

As everywhere in Cryptex, [nothing loads](Builds.md) until the application says what it accepts: scripts that are signed with a key of `cryptex_add_public_key`, or debug scripts after `cryptex_allow_debug_scripts`.

On Linux, checking a signature needs OpenSSL (`libssl`) on the computer. .NET ends the process if a key is added and there is none.

## Values

| Kind | How it crosses |
|---|---|
| Integer | As `int64_t`, or as text if it is larger |
| Float | As text, such as `-12.50`. It is a decimal number with 28 digits, which a `double` would change. |
| String | As text |
| Array | Arguments are read by element. A result is built by adding elements. Arrays inside arrays do not cross. |

The kinds of arguments always fit the signature, because `cryptex_attach` compares it. Their values are up to the script, so check them as described in [Hooks](Hooks.md).

## In the code

`Cryptex/Cryptex.Native` contains the header and the library. `Exports.cs` has one short method for each function, and `Host.cs` does the work. The library is a project of its own, so that the [NuGet package](Distribution.md) stays a normal .NET library.

`Tests/UnitTests/Native` calls the same methods from .NET. In CI, on Windows and Linux, `Tests/IntegrationTests/Native/test.c` also uses the finished library:

```bash
bash .github/scripts/pack-native.sh linux-x64 native
bash .github/scripts/test-native.sh native/cryptex-linux-x64 <path to the program cryptex>
```
