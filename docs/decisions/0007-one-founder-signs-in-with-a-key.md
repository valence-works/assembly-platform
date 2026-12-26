# 7. One founder signs in with a key

Date: 2026-12-26

## Decision

An Assembly has one founder. They sign in with a key and get a cookie. Without a configured key, Assembly makes one
up at every start and shows a link that signs in. Everything needs that cookie except the page itself and the
address where agents report, which has its own key per session.

## Why

- Agents run on the same machine and can reach the same port. Without sign-in, one that is misled by text in a
  repository could approve its own work through the founder's API.
- A new endpoint needs the cookie unless its code says otherwise, so forgetting cannot open it.
- Nothing has to be set up to look around.

## What it does not do

- **Stop an agent that runs outside a container.** It can read what you can read, such as a configured key. Use a
  [container](../agents.md#use-a-container).
- **Several people.** That needs accounts, and a hosted Assembly would take those from an identity provider. Only
  the module `SignIn` would change.
- **Encrypt.** Assembly speaks HTTP. Put a server with HTTPS in front of it before others can reach it.
