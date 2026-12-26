/*
 * Cryptex: runs scripts in a program that is not written in .NET.
 *
 * Rules for all functions:
 * - They return a cryptex_status. CRYPTEX_OK is 0.
 * - Lengths are in bytes. Text is UTF-8. Text that a function takes needs no 0 at its end.
 * - Text that a function gives goes into a buffer of the caller. "length" receives the length without the 0 that is
 *   added at the end, so the buffer needs length + 1 bytes. If it is too small, only "length" is set, and the function
 *   returns CRYPTEX_BUFFER_TOO_SMALL. The buffer may be NULL if its capacity is 0.
 * - Every thread may call. A host does one thing at a time: a call while another one works on the same host returns
 *   CRYPTEX_BUSY, also when a hook or the output function makes it. Only cryptex_cancel is allowed then.
 * - A host that was destroyed gives CRYPTEX_INVALID_HANDLE.
 *
 * Functions that are passed to Cryptex must not throw C++ exceptions or jump out with longjmp, and must stay valid
 * until the host is destroyed. The library cannot be unloaded.
 */
#ifndef CRYPTEX_H
#define CRYPTEX_H

#include <stdint.h>

#ifdef _WIN32
#define CRYPTEX_CALL __cdecl
#define CRYPTEX_IMPORT __declspec(dllimport)
#else
#define CRYPTEX_CALL
#define CRYPTEX_IMPORT
#endif

#ifdef __cplusplus
extern "C" {
#endif

/* One script with its hooks, limits and console. 0 is never a host. */
typedef uint64_t cryptex_host;

/* One call of a hook. Valid until the hook returns, and only on the thread that runs the hook. */
typedef uint64_t cryptex_call;

typedef int32_t cryptex_status;

enum {
    CRYPTEX_OK = 0,
    CRYPTEX_INVALID_HANDLE = 1,    /* The host was destroyed, the hook has returned, or there never was one. */
    CRYPTEX_BUSY = 2,              /* The host is working, or this is not the thread of the hook. */
    CRYPTEX_INVALID_ARGUMENT = 3,  /* NULL, a negative length, wrong UTF-8, or a value that is not allowed. */
    CRYPTEX_BUFFER_TOO_SMALL = 4,
    CRYPTEX_NO_SCRIPT = 5,         /* No script is loaded. */
    CRYPTEX_LOAD_FAILED = 6,
    CRYPTEX_ATTACH_FAILED = 7,     /* A hook is missing or has another signature. */
    CRYPTEX_RUN_FAILED = 8,
    CRYPTEX_NOT_RUNNING = 9,       /* There is no run to cancel. */
    CRYPTEX_WRONG_KIND = 10,       /* The value is of another kind. */
    CRYPTEX_OUT_OF_RANGE = 11,     /* The integer does not fit in 64 bits. */
    CRYPTEX_INTERNAL_ERROR = 12
};

/* The kinds of values. An array contains values of one kind, and may have empty places. */
enum {
    CRYPTEX_EMPTY = 0,
    CRYPTEX_INTEGER = 1,  /* Of any size. */
    CRYPTEX_FLOAT = 2,    /* A decimal number with 28 digits. Crosses as text, because a double would change it. */
    CRYPTEX_STRING = 3,
    CRYPTEX_ARRAY = 4
};

/* Limits of a script. Docs/Specs/Sandbox.md has the default values. */
enum {
    CRYPTEX_HIGHEST_SLOT = 1,
    CRYPTEX_MAX_FILE_SIZE = 2,        /* Bytes. */
    CRYPTEX_MAX_MEMORY = 3,           /* Bytes. */
    CRYPTEX_MAX_INTEGER_SIZE = 4,     /* Bytes. */
    CRYPTEX_MAX_CALL_DEPTH = 5,
    CRYPTEX_MAX_CALL_ARGUMENTS = 6,
    CRYPTEX_MAX_INSTRUCTIONS = 7,     /* No limit by default. Set it for scripts of others. */
    CRYPTEX_MAX_WAIT = 8              /* Milliseconds for all waits of a run. */
};

/* Instead of the number of an element, for an argument that is not an array. */
#define CRYPTEX_NO_ELEMENT ((int64_t)-1)

/*
 * A function that scripts can call. Returns 0, or any other number to stop the script with an error.
 * It runs on the thread that called cryptex_run. Check every argument, because the script chooses them.
 */
typedef int32_t (CRYPTEX_CALL *cryptex_hook)(void *user_data, cryptex_call call);

/* Receives each text that the script prints. A 0 follows the text, but the text may contain others. */
typedef void (CRYPTEX_CALL *cryptex_output)(void *user_data, const char *text, int64_t length);

/* The version of the virtual machine. It runs scripts with the same major and the same or an older minor version. */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_get_version(int32_t *major, int32_t *minor);

CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_create(cryptex_host *host);

/* Releases everything. Returns CRYPTEX_BUSY and does nothing while the host works. */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_destroy(cryptex_host host);

/* Limits, keys and the permission for debug scripts apply to scripts that are loaded after them. */

CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_set_limit(cryptex_host host, int32_t limit, int64_t value);

/*
 * Accepts release scripts that are signed with this key: ECDSA P-256, public, in the DER format (SubjectPublicKeyInfo).
 * "openssl ec -in private.pem -pubout -outform DER" writes it. More than one key can be added.
 */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_add_public_key(cryptex_host host, const void *key, int64_t length);

/* Not 0 also accepts debug scripts, which need no signature. Only for development. */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_allow_debug_scripts(cryptex_host host, int32_t allow);

/*
 * Without one of these two, print does nothing and reading finds no input. They apply from the next run.
 * NULL takes the output away again.
 */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_set_output(cryptex_host host, cryptex_output output, void *user_data);

/* Prints to and reads from the console of the process. */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_use_system_console(cryptex_host host);

/*
 * Offers a hook. The signature is the same text as in the script, such as "Player::Heal(int) -> int".
 * Each name can be registered once, and applies to every cryptex_attach after it.
 */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_register_hook(cryptex_host host, const char *signature, int64_t length,
                                                                cryptex_hook hook, void *user_data);

/*
 * Loads a compiled script (.crx) and copies it. It replaces the script before it, also if this fails.
 * Without a key and without cryptex_allow_debug_scripts, no script is accepted.
 */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_load(cryptex_host host, const void *data, int64_t length);

/* Connects the hooks that the script declares. Needed after each load, if it declares any. */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_attach(cryptex_host host);

/* Runs the script from its start, and returns when it ends. A script can run any number of times. */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_run(cryptex_host host);

/*
 * Stops the run between two instructions. It then fails with the error 2026. For any thread, and for hooks.
 * It cannot interrupt a hook, or a script that waits for input. CRYPTEX_NOT_RUNNING means that nothing was stopped: if
 * another thread is about to call cryptex_run, try again.
 */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_cancel(cryptex_host host);

/* What the script returned in its last run. */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_get_exit_code(cryptex_host host, int64_t *exit_code);

/*
 * The last failure of this host. "code" is the number of the runtime error, or 0 for every other failure, and may be
 * NULL. CRYPTEX_INVALID_HANDLE, CRYPTEX_BUSY and CRYPTEX_BUFFER_TOO_SMALL do not change it.
 */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_get_error(cryptex_host host, int32_t *code,
                                                            char *buffer, int64_t capacity, int64_t *length);

/*
 * For hooks. Arguments count from 0, and so do elements. The number and the kinds of the arguments always fit the
 * signature. For an argument that is not an array, "element" is CRYPTEX_NO_ELEMENT.
 */

CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_get_argument_count(cryptex_call call, int32_t *count);

/* With CRYPTEX_NO_ELEMENT, the kind of an array is CRYPTEX_ARRAY. */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_get_argument_kind(cryptex_call call, int32_t argument, int64_t element,
                                                                    int32_t *kind);

/* The number of elements of an array. */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_get_argument_elements(cryptex_call call, int32_t argument, int64_t *count);

CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_get_argument_integer(cryptex_call call, int32_t argument, int64_t element,
                                                                       int64_t *value);

/* A string, or a number as text. Large integers and floats are only available like this. */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_get_argument_text(cryptex_call call, int32_t argument, int64_t element,
                                                                    char *buffer, int64_t capacity, int64_t *length);

/* The result has to be of the kind in the signature. A hook with a result has to set it. */

CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_set_result_integer(cryptex_call call, int64_t value);

/* A string, or an integer or float as text, such as "-12.50". */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_set_result_text(cryptex_call call, const char *text, int64_t length);

/* Makes the result an empty array. The two functions below add elements to it, which must all be of one kind. */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_set_result_array(cryptex_call call);

CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_add_result_integer(cryptex_call call, int64_t value);

/* "kind" is CRYPTEX_INTEGER, CRYPTEX_FLOAT or CRYPTEX_STRING. */
CRYPTEX_IMPORT cryptex_status CRYPTEX_CALL cryptex_add_result_text(cryptex_call call, int32_t kind,
                                                                  const char *text, int64_t length);

#ifdef __cplusplus
}
#endif

#endif
