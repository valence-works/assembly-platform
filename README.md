# Assembly

Run an organization with people and AI agents. State an outcome in your own words, and a team of
agents plans it, builds it and reviews it, coming to you only for decisions that are yours.

**Early development.** Today you can create an organization and state an outcome, which then waits
for a plan. Through the API only, you can add projects, and teams with roles,
permissions and agents. The rules for planning, handing out, submitting
and reviewing work are in place, but no agent runs yet to use them.
There is no sign-in either, so only run it on your own machine.

## Run it

You need the .NET 10 SDK, Node.js 22 and PostgreSQL 16.

```bash
createuser --createdb --pwprompt assembly   # password: assembly
createdb --owner assembly assembly

scripts/build.sh
dotnet run --project src/AssemblyPlatform.Host -- migrate
dotnet run --project src/AssemblyPlatform.Host
```

Then open <http://localhost:5080>. For front-end work, also run `npm --prefix src/web run dev`.

`scripts/check.sh` runs what a pull request must pass. Tests create and drop their own databases.
Set `ASSEMBLY_TEST_SERVER` to use a server other than `localhost`.

## Find your way around

| Folder | What it holds |
|---|---|
| `src/AssemblyPlatform.Host` | The web server, the background worker and one-off commands |
| `src/AssemblyPlatform.Data` | The shared connection, transaction and queue |
| `src/Modules` | One project per module, plus a `Contracts` project for what others may call |
| `src/web` | The React front end |
| `docs/decisions` | Why things are the way they are |

## License

[MIT](LICENSE)
