# An agent with git, the .NET SDK and Node.js. Add what your own projects build with. See docs/agents.md.
FROM node:24-bookworm-slim AS node

FROM mcr.microsoft.com/dotnet/sdk:10.0
COPY --from=node /usr/local/bin/node /usr/local/bin/
COPY --from=node /usr/local/lib/node_modules /usr/local/lib/node_modules
RUN ln -s ../lib/node_modules/npm/bin/npm-cli.js /usr/local/bin/npm \
 && ln -s ../lib/node_modules/npm/bin/npx-cli.js /usr/local/bin/npx

# The npm package of the agent.
ARG AGENT
RUN npm install --global "$AGENT"

# Assembly runs it as the user who runs Assembly, whom this image does not know.
RUN mkdir --mode 1777 /home/agent
ENV HOME=/home/agent

# For Codex: sign in with the key it gets, and do without its own sandbox, which cannot start in this one.
ENV DEFAULT_AUTH_REQUEST='{"methodId":"api-key"}' INITIAL_AGENT_MODE=agent-full-access
