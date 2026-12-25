# 2. PostgreSQL for records and for the queue

25 December 2026 · Accepted

Each module has its own EF Core context and PostgreSQL schema. All of them share one connection per
operation, so a permission check and the change it allows can commit together.

Waiting steps sit in a table in the same database. A step is saved with the change that caused it and
removed with the change it makes, so a crash can neither lose it nor apply it twice. A message broker
would need extra machinery for the same promise.

That promise covers our own records only. A step that calls GitHub or starts an agent can still be
repeated after a crash, so those calls need their own identifier.
