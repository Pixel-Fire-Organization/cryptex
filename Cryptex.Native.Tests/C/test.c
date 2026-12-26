/* Uses the finished library as a C program does. .github/scripts/test-native.sh builds and starts it. */
#include "cryptex.h"

#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static int s_failures;
static char s_text[4096];
static char s_output[4096];

#define CHECK(condition) check((condition) != 0, #condition, __LINE__)
#define IS(status, call) check_status(status, call, #call, __LINE__)

static void check(int is_true, const char *text, int line)
{
    if (is_true)
        return;
    fprintf(stderr, "test.c(%d): %s\n", line, text);
    s_failures++;
}

static void check_status(cryptex_status expected, cryptex_status status, const char *text, int line)
{
    if (status == expected)
        return;
    fprintf(stderr, "test.c(%d): %s returned %d, not %d. Last error: %s\n", line, text, (int)status, (int)expected, s_text);
    s_failures++;
}

static const char *error_of(cryptex_host host, int32_t *code)
{
    int64_t length;
    IS(CRYPTEX_OK, cryptex_get_error(host, code, s_text, sizeof s_text, &length));
    CHECK(length == (int64_t)strlen(s_text));
    return s_text;
}

static cryptex_status load_file(cryptex_host host, const char *path)
{
    static char data[65536];
    size_t length;
    FILE *file = fopen(path, "rb");
    if (file == NULL) {
        fprintf(stderr, "%s cannot be opened.\n", path);
        exit(2);
    }
    length = fread(data, 1, sizeof data, file);
    fclose(file);
    return cryptex_load(host, data, (int64_t)length);
}

static void CRYPTEX_CALL collect(void *user_data, const char *text, int64_t length)
{
    CHECK(text[length] == 0);
    strcat((char *)user_data, text);
    strcat((char *)user_data, "|");
}

static cryptex_status add_hook(cryptex_host host, const char *signature, cryptex_hook hook, void *user_data)
{
    return cryptex_register_hook(host, signature, (int64_t)strlen(signature), hook, user_data);
}

static int32_t CRYPTEX_CALL heal(void *user_data, cryptex_call call)
{
    int32_t count, kind;
    int64_t amount, length;
    char buffer[8];
    CHECK(*(int *)user_data == 75);
    IS(CRYPTEX_OK, cryptex_get_argument_count(call, &count));
    CHECK(count == 1);
    IS(CRYPTEX_OK, cryptex_get_argument_kind(call, 0, CRYPTEX_NO_ELEMENT, &kind));
    CHECK(kind == CRYPTEX_INTEGER);
    IS(CRYPTEX_OK, cryptex_get_argument_integer(call, 0, CRYPTEX_NO_ELEMENT, &amount));
    IS(CRYPTEX_OK, cryptex_get_argument_text(call, 0, CRYPTEX_NO_ELEMENT, buffer, sizeof buffer, &length));
    CHECK(strcmp(buffer, "25") == 0);
    IS(CRYPTEX_INVALID_ARGUMENT, cryptex_get_argument_integer(call, 1, CRYPTEX_NO_ELEMENT, &amount));
    IS(CRYPTEX_WRONG_KIND, cryptex_get_argument_integer(call, 0, 0, &amount));
    IS(CRYPTEX_WRONG_KIND, cryptex_set_result_array(call));
    IS(CRYPTEX_OK, cryptex_set_result_integer(call, *(int *)user_data + amount));
    return 0;
}

static int32_t CRYPTEX_CALL fail(void *user_data, cryptex_call call)
{
    (void)call;
    return *(int *)user_data;
}

/* A hook can stop its own run, but not do anything else with its host. */
static int32_t CRYPTEX_CALL stop(void *user_data, cryptex_call call)
{
    cryptex_host host = *(cryptex_host *)user_data;
    int64_t number;
    (void)call;
    IS(CRYPTEX_BUSY, cryptex_run(host));
    IS(CRYPTEX_BUSY, cryptex_destroy(host));
    IS(CRYPTEX_BUSY, cryptex_get_exit_code(host, &number));
    IS(CRYPTEX_OK, cryptex_cancel(host));
    return 0;
}

static void test_scripts(int argc, char **argv)
{
    int health = 75, i;
    int32_t code;
    int64_t exit_code;
    cryptex_host host;
    IS(CRYPTEX_OK, cryptex_create(&host));
    IS(CRYPTEX_LOAD_FAILED, load_file(host, argv[3])); /* No debug scripts without permission. */
    IS(CRYPTEX_OK, cryptex_allow_debug_scripts(host, 1));
    IS(CRYPTEX_OK, cryptex_set_output(host, collect, s_output));
    IS(CRYPTEX_OK, load_file(host, argv[3]));

    IS(CRYPTEX_ATTACH_FAILED, cryptex_attach(host));
    CHECK(strstr(error_of(host, &code), "Player::Heal") != NULL);
    CHECK(code == 0);
    IS(CRYPTEX_RUN_FAILED, cryptex_run(host));
    error_of(host, &code);
    CHECK(code == 2039);

    IS(CRYPTEX_OK, add_hook(host, "Player::Heal(int) -> int", heal, &health));
    IS(CRYPTEX_INVALID_ARGUMENT, add_hook(host, "Player::Heal(int) -> int", heal, &health));
    IS(CRYPTEX_INVALID_ARGUMENT, add_hook(host, "Player::Heal(", heal, &health));
    IS(CRYPTEX_INVALID_ARGUMENT, add_hook(host, "Player::Hurt(int)", NULL, NULL));

    for (i = 3; i < argc; i++) { /* One of each language, twice. */
        IS(CRYPTEX_OK, load_file(host, argv[i]));
        IS(CRYPTEX_OK, cryptex_attach(host));
        s_output[0] = 0;
        IS(CRYPTEX_OK, cryptex_run(host));
        IS(CRYPTEX_OK, cryptex_run(host));
        CHECK(strcmp(s_output, "100|100|") == 0);
        IS(CRYPTEX_OK, cryptex_get_exit_code(host, &exit_code));
        CHECK(exit_code == 7);
    }

    IS(CRYPTEX_OK, cryptex_set_limit(host, CRYPTEX_MAX_INSTRUCTIONS, 1));
    IS(CRYPTEX_INVALID_ARGUMENT, cryptex_set_limit(host, CRYPTEX_MAX_MEMORY, -1));
    IS(CRYPTEX_INVALID_ARGUMENT, cryptex_set_limit(host, 99, 1));
    IS(CRYPTEX_OK, load_file(host, argv[3]));
    IS(CRYPTEX_OK, cryptex_attach(host));
    IS(CRYPTEX_RUN_FAILED, cryptex_run(host));
    error_of(host, &code);
    CHECK(code == 2025);

    IS(CRYPTEX_LOAD_FAILED, cryptex_load(host, "no script", 9));
    CHECK(strstr(error_of(host, &code), "CRXB") != NULL);
    IS(CRYPTEX_NO_SCRIPT, cryptex_run(host));
    IS(CRYPTEX_NO_SCRIPT, cryptex_attach(host));
    IS(CRYPTEX_OK, cryptex_destroy(host));
}

static void test_failing_hooks(const char *script)
{
    int seven = 7;
    int32_t code;
    cryptex_host host;
    IS(CRYPTEX_OK, cryptex_create(&host));
    IS(CRYPTEX_OK, cryptex_allow_debug_scripts(host, 1));
    IS(CRYPTEX_OK, add_hook(host, "Player::Heal(int) -> int", fail, &seven));
    IS(CRYPTEX_OK, load_file(host, script));
    IS(CRYPTEX_OK, cryptex_attach(host));
    IS(CRYPTEX_RUN_FAILED, cryptex_run(host));
    CHECK(strstr(error_of(host, &code), "returned 7.") != NULL);
    CHECK(code == 2035);
    IS(CRYPTEX_OK, cryptex_destroy(host));

    IS(CRYPTEX_OK, cryptex_create(&host));
    IS(CRYPTEX_OK, cryptex_allow_debug_scripts(host, 1));
    IS(CRYPTEX_OK, add_hook(host, "Player::Heal(int) -> int", stop, &host));
    IS(CRYPTEX_OK, load_file(host, script));
    IS(CRYPTEX_OK, cryptex_attach(host));
    IS(CRYPTEX_NOT_RUNNING, cryptex_cancel(host));
    IS(CRYPTEX_RUN_FAILED, cryptex_run(host));
    error_of(host, &code);
    CHECK(code == 2034 || code == 2026); /* It gave no result either. */
    IS(CRYPTEX_NOT_RUNNING, cryptex_cancel(host));
    IS(CRYPTEX_OK, cryptex_destroy(host));
}

static void test_signed_script(const char *script, const char *key_path)
{
    char key[256];
    size_t length;
    cryptex_host host;
    FILE *file = fopen(key_path, "rb");
    if (file == NULL) {
        fprintf(stderr, "%s cannot be opened.\n", key_path);
        exit(2);
    }
    length = fread(key, 1, sizeof key, file);
    fclose(file);

    IS(CRYPTEX_OK, cryptex_create(&host));
    IS(CRYPTEX_LOAD_FAILED, load_file(host, script));
    IS(CRYPTEX_INVALID_ARGUMENT, cryptex_add_public_key(host, key, 10));
    IS(CRYPTEX_OK, cryptex_add_public_key(host, key, (int64_t)length));
    IS(CRYPTEX_OK, load_file(host, script));
    IS(CRYPTEX_OK, cryptex_destroy(host));
}

static void test_handles_and_buffers(void)
{
    char small[4] = "abc";
    int32_t major, minor;
    int64_t length = 0, needed;
    cryptex_host host, other;
    IS(CRYPTEX_OK, cryptex_get_version(&major, &minor));
    printf("VM version %d.%d\n", (int)major, (int)minor);
    IS(CRYPTEX_INVALID_ARGUMENT, cryptex_get_version(NULL, &minor));
    IS(CRYPTEX_INVALID_ARGUMENT, cryptex_create(NULL));

    IS(CRYPTEX_OK, cryptex_create(&host));
    IS(CRYPTEX_OK, cryptex_create(&other));
    CHECK(host != 0 && other != 0 && host != other);
    IS(CRYPTEX_NO_SCRIPT, cryptex_run(host));

    IS(CRYPTEX_BUFFER_TOO_SMALL, cryptex_get_error(host, NULL, NULL, 0, &needed));
    CHECK(needed > 4);
    IS(CRYPTEX_BUFFER_TOO_SMALL, cryptex_get_error(host, NULL, small, sizeof small, &length));
    CHECK(length == needed && strcmp(small, "abc") == 0);
    IS(CRYPTEX_BUFFER_TOO_SMALL, cryptex_get_error(host, NULL, s_text, needed, &length));
    IS(CRYPTEX_OK, cryptex_get_error(host, NULL, s_text, needed + 1, &length));
    CHECK((int64_t)strlen(s_text) == needed);
    IS(CRYPTEX_INVALID_ARGUMENT, cryptex_get_error(host, NULL, NULL, 10, &length));
    IS(CRYPTEX_INVALID_ARGUMENT, cryptex_get_error(host, NULL, s_text, -1, &length));
    IS(CRYPTEX_INVALID_ARGUMENT, cryptex_get_error(host, NULL, s_text, 10, NULL));

    IS(CRYPTEX_INVALID_ARGUMENT, cryptex_load(host, NULL, 5));
    IS(CRYPTEX_INVALID_ARGUMENT, cryptex_load(host, "a", -1));
    IS(CRYPTEX_LOAD_FAILED, cryptex_load(host, "a", INT64_MAX));
    IS(CRYPTEX_INVALID_HANDLE, cryptex_set_result_integer(host, 1)); /* A host is not a call. */

    IS(CRYPTEX_OK, cryptex_destroy(host));
    IS(CRYPTEX_INVALID_HANDLE, cryptex_destroy(host));
    IS(CRYPTEX_INVALID_HANDLE, cryptex_run(host));
    IS(CRYPTEX_INVALID_HANDLE, cryptex_cancel(host));
    IS(CRYPTEX_INVALID_HANDLE, cryptex_get_error(host, NULL, s_text, sizeof s_text, &length));
    IS(CRYPTEX_INVALID_HANDLE, cryptex_run(0));
    IS(CRYPTEX_OK, cryptex_destroy(other));
}

/* test <signed script> <public key> <debug script> ... */
int main(int argc, char **argv)
{
    if (argc < 4)
        return 2;

    test_handles_and_buffers();
    test_scripts(argc, argv);
    test_failing_hooks(argv[3]);
    test_signed_script(argv[1], argv[2]);
    if (s_failures == 0)
        puts("All checks passed.");
    return s_failures == 0 ? 0 : 1;
}
