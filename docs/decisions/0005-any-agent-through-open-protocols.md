# 5. Any vendor's agent works through two open protocols

Date: 2026-12-26

## Decision

Assembly starts an agent as a separate program and talks to it in the Agent Client Protocol (ACP). The agent
talks back through the Model Context Protocol (MCP), where Assembly offers its actions as tools. Which programs
there are is configuration. The code knows no vendor.

## Why

- Claude, Codex, Gemini, Copilot and OpenCode all speak both protocols, so none needs code of its own here.
- Those programs already know how to read, change and run code. Building that again with a model's API or with
  an agent framework would be most of the work, for a worse result.
- Every rule is enforced where Assembly handles a tool call, so it holds for every agent.

## What we looked at and left out

- **Microsoft Agent Framework:** good for agents we write ourselves. It would fit behind ACP as one more program
  when we need one, for example to use a model that has no program.
- **Semantic Kernel:** the Agent Framework replaces it.
- **GitHub Copilot SDK, Claude Managed Agents:** each ties a runner to one vendor.

## Consequences

- A program can do whatever the account it runs under can do, so Assembly runs each agent in a container of its own,
  with its copy of the code and the environment variables it is configured to get. It starts that container itself,
  because a command line to copy is easy to get wrong. Running without one has to be asked for: see
  [agents.md](../agents.md).
- Not every program says what it costs. Then Assembly counts an amount per minute, so that a spending cap always
  ends the work.
- A session that lost its program in a restart starts again in the same workspace, with a new briefing.
