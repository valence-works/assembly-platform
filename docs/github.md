# Connect GitHub

Agents never push. Assembly does, with a token that they do not get.

1. Make a [fine-grained token](https://github.com/settings/personal-access-tokens/new) for only the repositories
   Assembly works on, with read and write access to **Contents** and **Pull requests**. Add **Workflows** when
   agents may change GitHub Actions.
2. Store it: `dotnet user-secrets set GitHub:Token <token> --project src/AssemblyPlatform.Host`. Anywhere else, set
   the environment variable `GitHub__Token`.
3. Add the repository to a project by its address, such as `https://github.com/you/shop`. It needs a first commit.
   When it moves, change its address there. Unfinished outcomes go on at the new one.

Agents work in containers, where that token is not. If you let one run
[without a container](agents.md#without-a-container), it can read the token.

## What happens with a result

When every task passed its review, Assembly pushes the result to a branch `assembly/…` and opens a pull request
with the outcome in your words. In a public repository, everybody can read those.

The rule `merging` says who merges:

| Rule | What happens |
|---|---|
| `ByFounder` | You merge on GitHub. That also accepts the result, when you had not done so in Assembly. |
| `OnAcceptance` | Assembly merges once you accept the result. |
| `AfterReview` | Assembly merges once the result passed its review, without asking you. |

Assembly only merges the exact commit that was reviewed, and only when GitHub says that nothing stands in the way
and no check failed. It leaves a pull request alone for a minute after each change, so that checks can start. When your checks matter,
[require them on the branch](https://docs.github.com/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches/about-protected-branches),
so that GitHub itself refuses a merge without them. The repository has to allow merge commits.

A result that turns out to be in the repository already counts as merged. A pull request that
somebody points at another branch on GitHub counts once its commit reaches the default branch.
A squash or a rebase makes other commits, so on that detour only a merge commit is recognized.

Rejecting a result closes its pull request. An outcome that waits for another starts once that one is merged.

## Other places

A repository that is not on GitHub gets the branch, but no pull request. You merge it yourself, whatever the rule
says, and Assembly notices once the reviewed commit is in the default branch. It does not recognize a squashed or
rebased one. Git uses the access that is set up on your machine.

`Repositories:Folder` is where Assembly keeps its own copy of each repository. `Repositories:CheckInterval` is how
often it looks at a pull request and how long it leaves checks to start, and is a minute when left out.
`Repositories:CheckPatience` is how long checks may take before Assembly asks you to look, and is an hour when left
out.
