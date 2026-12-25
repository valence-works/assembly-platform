#!/usr/bin/env bash
# Builds everything in order: the .NET API, the client generated from it, then the front end.
set -euo pipefail
cd "$(dirname "$0")/.."

dotnet build
mkdir -p artifacts
ASPNETCORE_ENVIRONMENT=Development dotnet run --no-build --no-launch-profile \
  --project src/AssemblyPlatform.Host -- describe-api "$PWD/artifacts/api.json"

cd src/web
# npm writes this file on every install, so an older one means the dependencies changed since.
[ node_modules/.package-lock.json -nt package-lock.json ] || npm ci
npm run api
npm run build
