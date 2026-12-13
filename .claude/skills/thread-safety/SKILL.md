---
name: thread-safety
description: Mandatory project rules for locks and thread safety in C#. Use before writing, changing, or reviewing code that uses lock, Interlocked, Volatile, or other synchronization, or that shares state between threads.
---

# Locks and Thread Safety

- A lock exists only to make several operations atomic together. Before taking one, name the invariant it protects: the operations that must not interleave with another thread. If there is none, do not lock.
- A value that can be updated on its own, such as a counter, a flag, or a reference, does not need a lock. Update it with `Interlocked` or `Volatile` instead, even when it sits next to state that is locked.
- Do not put unrelated state under one lock for convenience, such as a single `gate` that guards everything in a class. Each lock guards one invariant. State with a different invariant gets its own lock, or none.
- A thread that takes a lock waits for all the work anyone else does under it. Lumping unrelated work under one lock makes threads wait for work they do not depend on, which defeats the point of using threads. This is worst when the waiting thread is the main thread on a hot path, for example a property setter called on every pointer event or every frame.
- Keep only the work that must be atomic inside the lock. Do expensive work, such as many native calls or long scans, outside it when correctness allows, or hand it to the thread that owns it instead of making the caller wait.
- When the same field is written both inside and outside a lock, every write must be atomic (`Interlocked`). A plain `field++` under the lock can lose an update made outside it.
- Write down what each lock protects next to its declaration.
