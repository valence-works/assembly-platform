# 4. Agents work in short sessions that start from the record

Date: 2026-12-26

## Decision

Assembly reads from the database what an outcome needs next and starts a session for it: one agent, one
purpose (plan, assign, build or review), one task. The agent acts only through its session. When the session
ends, Assembly reads the record again.

A step that does this runs after every change. It can run at any time, because it starts nothing twice.

## Why

- Nothing depends on an agent remembering. A restart, a crash or another agent continues from the same record.
- It works for every vendor, because it asks for nothing but "start" and "stop".
- An ended session is refused, so a replaced agent cannot change anything afterwards.

## Consequences

- A new session costs some tokens to read in again.
- What an agent needs to know has to be in the record or in its workspace.
- Tasks of one outcome run one after the other, because each builds on the code of the one before. Different
  outcomes run at the same time.
