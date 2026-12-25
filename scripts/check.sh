#!/usr/bin/env bash
# Every check a pull request must pass, except the secret scan. Needs a running PostgreSQL.
set -euo pipefail
cd "$(dirname "$0")/.."

scripts/build.sh
dotnet format --verify-no-changes --no-restore
dotnet test --no-build
npm --prefix src/web run lint
npm --prefix src/web test
scripts/check-duplication.sh
