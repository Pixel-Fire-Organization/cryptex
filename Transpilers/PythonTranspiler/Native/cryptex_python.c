/* Everything that PythonTranspiler needs from tree-sitter, in one file, so that the build has a single thing to compile. */

#include "tree-sitter/lib/src/lib.c"

/* The parser and the scanner of the grammar are separate objects, because their headers differ from those above. */
const TSLanguage *tree_sitter_python(void);

#ifdef _WIN32
#define EXPORT __declspec(dllexport)
#else
#define EXPORT __attribute__((visibility("default")))
#endif

/* The same as NativeNode in C#. Positions count UTF-16 code units. */
typedef struct {
  int32_t kind;
  int32_t field;
  int32_t start;
  int32_t end;
  int32_t depth;
  int32_t flags;
} Node;

enum { NODE_IS_NAMED = 1, NODE_IS_MISSING = 2, NODE_IS_ERROR = 4 };

/* The same as NativeResult in C#. */
typedef struct {
  /* The tree from top to bottom and left to right, or NULL if there is an error. */
  Node *nodes;
  int32_t count;
  /* Where the last token that fits ends, if there is an error. Both start at 0. */
  int32_t error_row;
  int32_t error_column;
  /* Whether a ':' would fit there. */
  int32_t colon_fits;
} Result;

enum { STATUS_OK = 0, STATUS_ERROR = 1, STATUS_FAILED = 2 };

typedef struct {
  unsigned state, row, column;
  unsigned error_state, error_row, error_column;
  bool has_error;
  bool is_done;
} Search;

/*
 * tree-sitter repairs wrong code and only marks a large part of it as wrong. Its log tells more: a way to read the code
 * is given up at "detect_error", and only if no other one is left, "resume" starts the repair.
 */
static void read_log(void *payload, TSLogType type, const char *message) {
  Search *search = payload;
  if (type != TSLogTypeParse || search->is_done) return;

  unsigned version, count, state, row, column;
  if (sscanf(message, "process version:%u, version_count:%u, state:%u, row:%u, col:%u", &version, &count, &state, &row, &column) == 5) {
    search->state = state;
    search->row = row;
    search->column = column;
  } else if (strncmp(message, "detect_error", 12) == 0) {
    /* The one that came furthest, if several fail. */
    if (!search->has_error || search->row > search->error_row ||
        (search->row == search->error_row && search->column >= search->error_column)) {
      search->error_state = search->state;
      search->error_row = search->row;
      search->error_column = search->column;
    }
    search->has_error = true;
  } else if (strncmp(message, "resume version", 14) == 0) {
    search->is_done = true;
  }
}

/* Repairing wrong code can take very long, so the parser has to stop at the first error, or when it works far too long. */
typedef struct {
  const TSParser *parser;
  Search *search;
  int64_t steps_left;
  bool has_error;
} Watch;

/* Whether no way to read the code without an error is left. The parser itself reports it much later. */
static bool has_failed(const TSParser *parser) {
  uint32_t count = ts_stack_version_count(parser->stack);
  if (count == 0 || parser->finished_tree.ptr) return false;
  for (StackVersion version = 0; version < count; version++) {
    if (ts_stack_error_cost(parser->stack, version) == 0) return false;
  }
  return true;
}

/* Each step is 100 operations. Usual code needs 2 or 3 steps for 100 characters. */
static int64_t most_steps(int32_t length) { return 1000 + (int64_t)length / 4; }

static bool has_to_stop(TSParseState *state) {
  Watch *watch = state->payload;
  watch->has_error = has_failed(watch->parser);
  return watch->has_error || (watch->search && watch->search->is_done) || --watch->steps_left < 0;
}

typedef struct {
  const char *source;
  uint32_t size;
} Input;

static const char *read_input(void *payload, uint32_t offset, TSPoint position, uint32_t *size) {
  (void)position;
  const Input *input = payload;
  *size = offset < input->size ? input->size - offset : 0;
  return input->source + (offset < input->size ? offset : input->size);
}

static bool fits(const TSLanguage *language, unsigned state, const char *token) {
  TSLookaheadIterator *iterator = ts_lookahead_iterator_new(language, (TSStateId)state);
  if (!iterator) return false;
  bool found = false;
  while (!found && ts_lookahead_iterator_next(iterator)) {
    found = strcmp(ts_lookahead_iterator_current_symbol_name(iterator), token) == 0;
  }
  ts_lookahead_iterator_delete(iterator);
  return found;
}

static TSTree *parse(TSParser *parser, Input *input, Watch *watch) {
  TSInput reader = {input, read_input, TSInputEncodingUTF16LE, NULL};
  return ts_parser_parse_with_options(parser, NULL, reader, (TSParseOptions){watch, has_to_stop});
}

/* Without a result, the parser worked too long before it knew the place. */
static bool find_error(TSParser *parser, const TSLanguage *language, Input *input, int64_t steps, Result *result) {
  Search search = {0};
  Watch watch = {parser, &search, steps, false};
  ts_parser_reset(parser);
  ts_parser_set_logger(parser, (TSLogger){&search, read_log});
  TSTree *tree = parse(parser, input, &watch);
  if (tree) ts_tree_delete(tree);

  if (!search.has_error) return false;
  result->error_row = (int32_t)search.error_row;
  result->error_column = (int32_t)(search.error_column / 2);
  result->colon_fits = fits(language, search.error_state, ":");
  return true;
}

/* A list, so that C# needs one call for the whole tree. */
static bool list_nodes(TSTree *tree, Result *result) {
  size_t capacity = 1024;
  Node *nodes = malloc(capacity * sizeof(Node));
  TSTreeCursor cursor = ts_tree_cursor_new(ts_tree_root_node(tree));
  int32_t depth = 0;
  bool has_more = true;

  while (nodes && has_more) {
    if ((size_t)result->count == capacity) {
      capacity *= 2;
      Node *larger = capacity > INT32_MAX ? NULL : realloc(nodes, capacity * sizeof(Node));
      if (!larger) free(nodes);
      nodes = larger;
      if (!nodes) break;
    }

    TSNode node = ts_tree_cursor_current_node(&cursor);
    nodes[result->count++] = (Node){
        .kind = ts_node_symbol(node),
        .field = ts_tree_cursor_current_field_id(&cursor),
        .start = (int32_t)(ts_node_start_byte(node) / 2),
        .end = (int32_t)(ts_node_end_byte(node) / 2),
        .depth = depth,
        .flags = (ts_node_is_named(node) ? NODE_IS_NAMED : 0) | (ts_node_is_missing(node) ? NODE_IS_MISSING : 0) |
                 (ts_node_is_error(node) ? NODE_IS_ERROR : 0),
    };

    if (ts_tree_cursor_goto_first_child(&cursor)) {
      depth++;
      continue;
    }
    while (!(has_more = ts_tree_cursor_goto_next_sibling(&cursor)) && ts_tree_cursor_goto_parent(&cursor)) depth--;
  }

  ts_tree_cursor_delete(&cursor);
  result->nodes = nodes;
  return nodes != NULL;
}

/* The source has UTF-16 code units. The nodes of the result have to be freed. */
EXPORT int32_t cryptex_python_parse(const uint16_t *source, int32_t length, Result *result) {
  *result = (Result){0};
  if (length < 0 || length > INT32_MAX / 2) return STATUS_FAILED;

  const TSLanguage *language = tree_sitter_python();
  TSParser *parser = ts_parser_new();
  int32_t status = STATUS_FAILED;
  if (ts_parser_set_language(parser, language)) {
    Input input = {(const char *)source, (uint32_t)length * 2};
    Watch watch = {parser, NULL, most_steps(length), false};
    TSTree *tree = parse(parser, &input, &watch);
    if (watch.has_error || (tree && ts_node_has_error(ts_tree_root_node(tree)))) {
      if (find_error(parser, language, &input, most_steps(length), result)) status = STATUS_ERROR;
    } else if (tree && list_nodes(tree, result)) {
      status = STATUS_OK;
    }
    if (tree) ts_tree_delete(tree);
  }
  ts_parser_delete(parser);
  return status;
}

EXPORT void cryptex_python_free(Node *nodes) { free(nodes); }

EXPORT int32_t cryptex_python_kind_count(void) { return (int32_t)ts_language_symbol_count(tree_sitter_python()); }

EXPORT const char *cryptex_python_kind_name(int32_t kind) {
  return ts_language_symbol_name(tree_sitter_python(), (TSSymbol)kind);
}

EXPORT int32_t cryptex_python_field_count(void) { return (int32_t)ts_language_field_count(tree_sitter_python()); }

EXPORT const char *cryptex_python_field_name(int32_t field) {
  return ts_language_field_name_for_id(tree_sitter_python(), (TSFieldId)field);
}
