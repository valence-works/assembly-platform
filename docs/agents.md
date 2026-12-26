# Set up agents

Assembly runs any program that speaks the [Agent Client Protocol](https://agentclientprotocol.com) and can use
MCP servers over HTTP. Without one, you can state outcomes but no agent starts.

Each agent works in a container of its own. It sees its copy of the code and the key for its vendor, and nothing
else of your machine: not the token for GitHub, not your files, not Docker.

## Build an image

Install [Docker](https://docs.docker.com/get-started/get-docker/), pick an agent and build an image with it:

```bash
docker build --build-arg AGENT=@agentclientprotocol/claude-agent-acp --tag assembly-claude containers/agent
```

| Agent | `AGENT` | Command and arguments | Key |
|---|---|---|---|
| Claude | `@agentclientprotocol/claude-agent-acp` | `claude-agent-acp` | `ANTHROPIC_API_KEY` |
| Codex | `@agentclientprotocol/codex-acp` | `codex-acp` | `OPENAI_API_KEY` |
| Gemini | `@google/gemini-cli` | `gemini --acp` | `GEMINI_API_KEY` |
| Copilot | `@github/copilot` | `copilot --acp --stdio` | `COPILOT_GITHUB_TOKEN`, with only the permission **Copilot Requests** |
| OpenCode | `opencode-ai` | `opencode acp` | the one of your model's vendor |

The image has git, the .NET SDK and Node.js. Agents build and test your project in it, so add what else that takes
to `containers/agent/Dockerfile`, or use an image of your own that has git too. Assembly never downloads an image by itself.

On 26 December 2026 all five started in this image and spoke Assembly's protocol, and all but Copilot opened a session.
Copilot first wants a real account. None has done real work for Assembly yet, because that takes an account.

## Tell Assembly

Programs are configuration. For your own machine, write a file outside this repository, such as
`~/assembly.json`, and store it as [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets):

```json
{
  "Agents": {
    "Programs": [
      {
        "Name": "Claude",
        "Image": "assembly-claude",
        "Command": "claude-agent-acp",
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
file of this repository. The first program is the default. The founder can pick another one for each agent.

**On Linux,** containers do not reach what listens on `localhost`. Let Assembly also listen on Docker's own address,
which is usually this one:

```bash
dotnet run --project src/AssemblyPlatform.Host -- --urls "http://localhost:5080;http://172.17.0.1:5080"
```

## Try it without an account

`scripts/run-simulated.sh` starts Assembly with an agent that follows a script, on a database of its own. There
is no model behind it: its commits are real, its work is not. The team that Assembly offers for a new organization
works. A team of your own needs a lead, a role with "Builder" in its name, and another agent that may review.

## Settings

| Setting of a program | Meaning |
|---|---|
| `Image` | The image of its container. |
| `Command`, `Arguments` | What to run in it. Leave them out when the image says so itself. |
| `Environment` | Names of variables it gets. |
| `DollarsPerMinute` | What a minute counts for when the program does not say what it costs. 0.25 when left out. |
| `WithoutContainer` | See below. |

`Agents:WorkspaceFolder` is where agents get their copies of the code.

## What a container does not stop

- **The network is open.** An agent needs its vendor and your packages, so it can also send your code and its
  vendor's key anywhere. Give that key a spending limit.
- **It reaches what listens on your machine and in your network.** Assembly's own database asks for a password, and
  Assembly refuses to start an agent when it does not. Other services are up to you.
- **It can use all memory and processors** that Docker may use.
- **Do not run or open its workspace as if it were yours.** Review the pull request instead.

### Protect the database

Assembly says that everybody can get into its database when either is the case:

- **The password is the one an older README gave.** Make another one, as the [README](../README.md#run-it) shows.
- **PostgreSQL does not ask for it,** as with Homebrew and Postgres.app. Give every role that can log in a password
  first. Then change `trust` to `scram-sha-256` on the lines that start with `host` in the file that
  `psql postgres -c "SHOW hba_file"` names, and run `psql postgres -c "SELECT pg_reload_conf()"`.

## Without a container

**An agent that runs directly on your machine can do everything you can.** It runs commands without asking, text in a
repository can mislead it, and it can read the token for GitHub, push with it and change Assembly's database. If you
still want that, for a repository you trust, set `"WithoutContainer": true` instead of an `Image`. The log and the
list of programs then say so. `Command` runs on your machine, such as `npx` with the arguments
`-y @agentclientprotocol/claude-agent-acp`, and an earlier sign-in of that program works too. On Windows, write
`npx.cmd`.
