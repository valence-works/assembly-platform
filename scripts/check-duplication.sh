#!/usr/bin/env bash
# Fails on 15 or more copied lines within a module. Look-alike code in two modules is allowed.
set -euo pipefail
cd "$(dirname "$0")/.."

for module in src/AssemblyPlatform.* src/Modules/* src/web/src; do
  npx --yes jscpd@5.4.4 "$module" --min-lines 15 --min-tokens 50 --threshold 0 \
    --reporters consoleFull --ignore "**/bin/**,**/obj/**,**/Migrations/**,**/wwwroot/**,**/schema.d.ts"
done
