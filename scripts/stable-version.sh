#!/usr/bin/env bash
set -euo pipefail

requested="${1:-}"

stable=$(git tag --list 'v*' | grep -E '^v[0-9]+\.[0-9]+\.[0-9]+$' | sort -V | tail -n 1 || true)
if [ -z "$stable" ]; then
  echo "Aucun tag de version stable (vX.Y.Z) n'a été trouvé." >&2
  exit 1
fi

if [ -n "$requested" ]; then
  if ! [[ "$requested" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
    echo "La version « $requested » est invalide : format attendu x.y.z." >&2
    exit 1
  fi
  version="$requested"
else
  IFS=. read -r major minor _ <<< "${stable#v}"
  version="$major.$((minor + 1)).0"
fi

if git rev-parse -q --verify "refs/tags/v$version" > /dev/null; then
  echo "Le tag v$version existe déjà." >&2
  exit 1
fi

echo "version=$version"
echo "previous=$stable"
