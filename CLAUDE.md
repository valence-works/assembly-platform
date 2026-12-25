# Working on Assembly

People must be able to maintain this code without an agent's help. That outranks cleverness and speed.

Run `scripts/check.sh` before you push. It enforces size, complexity, duplication, formatting and
module boundaries. What follows is what it cannot check.

## Code

- Use the product's words: organization, outcome, task, submission, finding, decision.
- Take the simplest thing that works. Add an interface only for a module boundary or a test fake,
  and an option only when something uses it.
- Write each business rule once. Code that merely looks alike may stay separate, above all across modules.
- Do not split a clear file or method just to satisfy a limit. If a limit is wrong for a case, suppress
  it there and say why.
- Comments explain why. Names explain what.

## Data

- Changes that belong together go through `DatabaseTransaction`, across modules too.
- A queue step runs inside a transaction. It may start an agent but never wait for one.
- Anything a caller can repeat takes the caller's id and changes nothing the second time.
- Add migrations with `dotnet ef migrations add <Name> --project <module> --startup-project
  src/AssemblyPlatform.Host --context <Context>`, and read the SQL they produce.
- Watch for queries in loops and for loading more than you use.

## Endpoints and front end

- Mark every module service in an endpoint with `[FromServices]`. The API description is built outside
  the module's container and would otherwise treat the service as a request body.
- The front end holds no business rules. It shows what the API says.
- Each new package needs a reason in the pull request.

## Pull requests

- One purpose each, reviewed by an agent that did not write it.
- The agent leading the work merges once the checks pass and that review covers the exact commit. A new
  commit needs a new review.
- This repository is public. Never commit keys, private content or logs of agent runs.
- Record decisions that are hard to reverse in `docs/decisions`.
