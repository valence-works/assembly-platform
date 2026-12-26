# Set up agents

Assembly runs any program that speaks the [Agent Client Protocol](https://agentclientprotocol.com) and can use
MCP servers over HTTP. Without one, you can state outcomes but no agent starts.

Programs are configuration. For your own machine, write a file outside this repository, such as
`~/assembly.json`, and store it as [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets):

```json
{
  "Agents": {
    "Programs": [
      {
        "Name": "Claude",
        "Command": "npx",
        "Arguments": ["-y", "@agentclientprotocol/claude-agent-acp"],
        "Environment": ["ANTHROPIC_API_KEY"]
      }
    ]
  }
}
```

```bash
cat ~/assembly.json | dotnet user-secrets set --project src/AssemblyPlatform.Host
```

`Environment` lists the *names* of variables to pass on. Set their values where you start Assembly, never in a
file of this repository. On Windows, write `npx.cmd`.

| Agent | Command and arguments | Signs in with |
|---|---|---|
| Claude | `npx -y @agentclientprotocol/claude-agent-acp` | `ANTHROPIC_API_KEY`, or an earlier `claude` sign-in |
| Codex | `npx -y @agentclientprotocol/codex-acp` | `OPENAI_API_KEY`, or an earlier `codex login` |
| Gemini | `npx -y @google/gemini-cli --acp` | `GEMINI_API_KEY` |
| Copilot | `npx -y @github/copilot --acp --stdio` | an earlier `copilot login` |
| OpenCode | `npx -y opencode-ai acp` | an earlier `opencode auth login` |

On 26 December 2026 all five accepted the messages Assembly starts with. None has done real work for Assembly
yet, because that takes an account.

The first program is the default. The founder can pick another one for each agent.

## Try it without an account

`scripts/run-simulated.sh` starts Assembly with an agent that follows a script, on a database of its own. There
is no model behind it: its commits are real, its work is not. The team that Assembly offers for a new organization
works. A team of your own needs a lead, a role with "Builder" in its name, and another agent that may review.

## Settings of a program

| Setting | Meaning |
|---|---|
| `DollarsPerMinute` | What a minute counts for when the program does not say what it costs. 0.25 when left out. |
| `WorkspaceInside` | Where a program in a container sees its workspace. |
| `AssemblyUrl` | Where a program in a container reaches Assembly. |

`Agents:WorkspaceFolder` is where agents get their copies of the code.

## Use a container

**An agent that runs directly on your machine can do everything you can.** It runs commands without asking, and
text in a repository can mislead it. Use a container for anything but a repository you trust:

```json
{
  "Name": "Claude",
  "Command": "docker",
  "Arguments": [
    "run", "--rm", "--interactive", "--volume", "{workspace}:/workspace", "--workdir", "/workspace",
    "--env", "ANTHROPIC_API_KEY", "your-image-with-the-agent", "claude-agent-acp"
  ],
  "Environment": ["ANTHROPIC_API_KEY"],
  "WorkspaceInside": "/workspace",
  "AssemblyUrl": "http://host.docker.internal:5080"
}
```

Assembly replaces `{workspace}`. The image is yours: it needs the agent, git and whatever your project builds
with. With Docker Desktop, `host.docker.internal` reaches Assembly on your machine. On Linux you also have to let
Assembly listen on an address the container can reach. This example has not been tried yet.
