# 6. Assembly delivers results, and keeps no record of its own steps

Date: 2026-12-26

## Decision

A module `Repositories` holds everything that touches git and GitHub. It pushes a reviewed result, opens a pull
request and, when the founder's rules say so, merges it. It uses a token from the configuration and asks GitHub
once a minute how things stand.

## Why

- The token stays out of the module that runs agents, and out of workspaces, clones and the database.
- Asking works on a machine that GitHub cannot reach. Webhooks would need a public address.
- Every look starts from what git and GitHub say, so a restart halfway can neither open a second pull request nor
  merge twice.
- Merging names the reviewed commit, so GitHub refuses when anything was added.

## What we left out

- **A GitHub App.** It gives access per repository that expires by itself and is the better choice for a hosted
  Assembly. For one founder on one machine it is more to set up than a token. Only the class `GitHub` would change.
- **Taking over commits that people push to a result's branch.** Assembly says so and does not merge. The founder
  can take the commit out or merge it.
- **Squashing.** A merge commit keeps the reviewed commit in the history, which is how Assembly recognizes it.
