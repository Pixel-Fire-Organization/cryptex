# Version 2

Two concepts are [Planned] for version 2 and are deliberately left out of version 1. Design sections 12 and 15. Little is decided, so this page collects thoughts for later. Points without another label are [Suggested].

## Threading

**Until then:** an application may run several executors at the same time, each with its own memory. Scripts do not share data.

What version 1 should avoid making harder:

- State belongs to an executor or a host instance, never to a static field. `PrintingDelegates` is static today.
- Memory has no locks. If threads share slots, every instruction is affected. Threads with their own memory that exchange messages would keep the rule "one memory unit, one owner".
- Limits must count for the whole script. Otherwise a script escapes its budget by starting threads.

Open: how threads start and end, whether they share memory, and how they exchange data.

## Networking

[Proposed]: the application must opt in, so that no script gets network access by accident.

- By the rule for [hooks](Hooks.md), an application can already offer network access through its own narrow functions. Built-in networking needs a reason beyond that.
- An opt-in should name the allowed targets. General access would let a script reach services inside the network of the machine that runs it.
- Network calls wait. They need timeouts and [cancellation](Execution.md).

Open: protocols, blocking or not, and which errors are recoverable.
