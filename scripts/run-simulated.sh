#!/usr/bin/env bash
# Runs Assembly with agents that follow a script, to look around without an account at a vendor. It has its own
# settings and database, so it never starts a real agent. Build first, with scripts/build.sh.
set -euo pipefail
cd "$(dirname "$0")/.."

export ASPNETCORE_ENVIRONMENT=Simulation
export Agents__Programs__0__Arguments__0="$PWD/tools/AssemblyPlatform.SimulatedAgent/bin/Debug/net10.0/AssemblyPlatform.SimulatedAgent.dll"
run=(dotnet run --no-build --no-launch-profile --project src/AssemblyPlatform.Host --)

"${run[@]}" migrate
"${run[@]}" --urls http://localhost:5080
