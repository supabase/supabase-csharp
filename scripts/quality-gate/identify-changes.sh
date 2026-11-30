#!/usr/bin/env bash
set -euo pipefail

INERT='^(sdk-compliance\.yaml|CHANGELOG\.md|packages/[^/]+/\.gate-baseline\.json)$'
CSHARP='\.cs$'
GATE='^scripts/quality-gate/'

base="${1:-}"
if [[ -z "$base" || "$base" =~ ^0+$ ]] || ! git cat-file -e "$base^{commit}" 2>/dev/null; then
  files=""
else
  files="$(git diff --name-only "$base"...HEAD)"
fi

if [[ -z "$files" ]]; then
  echo "code=true"
  echo "csharp=true"
  echo "gate=true"
  exit 0
fi

grep -qvE "$INERT" <<<"$files" && echo "code=true" || echo "code=false"
grep -qE "$CSHARP" <<<"$files" && echo "csharp=true" || echo "csharp=false"
grep -qE "$GATE" <<<"$files" && echo "gate=true" || echo "gate=false"
