# Assembly

Run an organization with people and AI agents. State an outcome in your own words, and a team of
agents plans it, builds it and reviews it, coming to you only for decisions that are yours.

**Early development.** Agents of any vendor plan, build and review an outcome by themselves, in their own copy
of your code, and Assembly opens the pull request. So far they have only done so in tests, with a scripted agent
instead of a model.

## Run it

You need the .NET 10 SDK, Node.js 22 and PostgreSQL 16 or newer. In an older PostgreSQL, whoever knows the
[account for tests](#run-the-checks) can take over every other one.

```bash
password=$(openssl rand -hex 16)
psql postgres --command "CREATE ROLE assembly LOGIN PASSWORD '$password'"
createdb --owner assembly assembly
dotnet user-secrets set ConnectionStrings:Assembly --project src/AssemblyPlatform.Host \
  "Host=localhost;Database=assembly;Username=assembly;Password=$password"

scripts/build.sh
dotnet run --project src/AssemblyPlatform.Host -- migrate
dotnet run --project src/AssemblyPlatform.Host
```

The password matters: it keeps [agents](docs/agents.md#what-a-container-does-not-stop) out of the database.

Then open the sign-in link that it prints. Every start has a new key, unless you
[set one](#keep-one-key).

**To look around first,** run `scripts/run-simulated.sh` after `scripts/build.sh` instead. It needs no account and no
GitHub: agents follow a script, on a database of its own. It uses the [account for tests](#run-the-checks). Give it a repository on your disk, such as
`file:///home/you/some-repository`.

**To let real agents work,** [set them up](docs/agents.md) and [connect GitHub](docs/github.md). Start with a private
repository that may break, a small outcome and a low spending cap.

For front-end work, also run `npm --prefix src/web run dev`.

### Run the checks

```bash
psql postgres --command "CREATE ROLE assembly_test LOGIN CREATEDB CREATEROLE PASSWORD 'assembly_test'"
scripts/check.sh
```

This is what a pull request must pass. Tests create and drop their own databases. Set `ASSEMBLY_TEST_SERVER` to use
a server other than `localhost`. Tests of containers need Docker, and are skipped without it.

### Keep one key

```bash
dotnet user-secrets set SignIn:Key "$(openssl rand -hex 32)" --project src/AssemblyPlatform.Host
```

Open `http://localhost:5080` and paste it once. Elsewhere than on your own machine, set the environment variable
`SignIn__Key`. [This is what the key protects](docs/decisions/0007-one-founder-signs-in-with-a-key.md).

## Find your way around

| Folder | What it holds |
|---|---|
| `src/AssemblyPlatform.Host` | The web server, the background worker and one-off commands |
| `src/AssemblyPlatform.Data` | The shared connection, transaction and queue |
| `src/Modules` | One project per module, plus a `Contracts` project for what others may call |
| `containers` | The image that agents work in |
| `tools` | An agent that follows a script, for tests and for trying Assembly |
| `src/web/src` | The React front end: `chat`, `outcomes`, `organization`, the `frame` around them, `ui` parts and the `api` client |
| `docs/agents.md` | How to set up agents |
| `docs/github.md` | How to connect GitHub, and who merges |
| `docs/decisions` | Why things are the way they are |

## License

[MIT](LICENSE)
