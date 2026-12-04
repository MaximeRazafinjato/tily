#!/usr/bin/env bash
set -euo pipefail

previous="$1"
target="$2"
stable="${3:-}"

features=()
improvements=()
fixes=()

classify() {
  local subject="$1"
  local suffix="$2"
  local text="${subject#* }$suffix"
  case "$subject" in
    ✨*) features+=("- $text") ;;
    ⚡*|💄*) improvements+=("- $text") ;;
    🐛*|🚑*|🔒*) fixes+=("- $text") ;;
  esac
}

walk() {
  local suffix="$1"
  local tip="$2"
  shift 2
  local commit parents subject inner
  while read -r commit; do
    parents=$(git rev-list --parents -n 1 "$commit" | wc -w)
    subject=$(git log -1 --format='%s' "$commit")
    if [ "$parents" -gt 2 ]; then
      inner="$suffix"
      if [[ "$subject" =~ ^Merge\ pull\ request\ \#([0-9]+)\ from\ [^/]+/(.+)$ ]] && [ "${BASH_REMATCH[2]}" != develop ]; then
        inner=" (#${BASH_REMATCH[1]})"
      fi
      walk "$inner" "$commit^2" "^$commit^1" "$@"
    else
      classify "$subject" "$suffix"
    fi
  done < <(git log --first-parent --reverse --format='%H' "$tip" "$@")
}

walk "" "$target" "^$previous"

section() {
  local title="$1"
  shift
  if [ "$#" -gt 0 ]; then
    printf '\n## %s\n' "$title"
    printf '%s\n' "$@"
  fi
}

if [ -n "$stable" ]; then
  echo "Bêta pour Tily Beta uniquement ; Tily stable reste en $stable."
fi
if [ "${#features[@]}" -eq 0 ] && [ "${#improvements[@]}" -eq 0 ] && [ "${#fixes[@]}" -eq 0 ]; then
  section "Améliorations" "- Corrections internes sans effet visible."
  exit 0
fi
section "Nouveautés" "${features[@]}"
section "Améliorations" "${improvements[@]}"
section "Corrections" "${fixes[@]}"
