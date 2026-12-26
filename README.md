# Assembly

Run an organization with people and AI agents. State an outcome in your own words, and a team of
agents plans it, builds it and reviews it, coming to you only for decisions that are yours.

**Early development.** Agents of any vendor plan, build and review an outcome by themselves, in their own copy
of your code, and Assembly opens the pull request. So far you follow them through the API, because the screens are
not there yet. There is no sign-in either, so only run it on your own machine.

## Run it

You need the .NET 10 SDK, Node.js 22 and PostgreSQL 16.

```bash
createuser --createdb --pwprompt assembly   # password: assembly
createdb --owner assembly assembly

scripts/build.sh
dotnet run --project src/AssemblyPlatform.Host -- migrate
dotnet run --project src/AssemblyPlatform.Host
```

Then open <http://localhost:5080>. To let agents work, [set them up](docs/agents.md) and
[connect GitHub](docs/github.md), or run `scripts/run-simulated.sh` to look around without an account. For front-end work, also run `npm --prefix src/web run dev`.

`scripts/check.sh` runs what a pull request must pass. Tests create and drop their own databases.
Set `ASSEMBLY_TEST_SERVER` to use a server other than `localhost`.

## Find your way around

| Folder | What it holds |
|---|---|
| `src/AssemblyPlatform.Host` | The web server, the background worker and one-off commands |
| `src/AssemblyPlatform.Data` | The shared connection, transaction and queue |
| `src/Modules` | One project per module, plus a `Contracts` project for what others may call |
| `tools` | An agent that follows a script, for tests and for trying Assembly |
| `src/web` | The React front end |
| `docs/agents.md` | How to set up agents |
| `docs/github.md` | How to connect GitHub, and who merges |
| `docs/decisions` | Why things are the way they are |

## License

[MIT](LICENSE)
