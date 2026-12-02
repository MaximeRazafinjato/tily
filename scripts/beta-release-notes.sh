#!/usr/bin/env bash
set -euo pipefail

previous="$1"
target="$2"
stable="$3"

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

while read -r commit; do
  parents=$(git rev-list --parents -n 1 "$commit" | wc -w)
  subject=$(git log -1 --format='%s' "$commit")
  if [ "$parents" -gt 2 ]; then
    suffix=""
    if [[ "$subject" =~ ^Merge\ pull\ request\ \#([0-9]+) ]]; then
      suffix=" (#${BASH_REMATCH[1]})"
    fi
    while read -r inner; do
      classify "$inner" "$suffix"
    done < <(git log --no-merges --reverse --format='%s' "$commit^1..$commit^2")
  else
    classify "$subject" ""
  fi
done < <(git log --first-parent --reverse --format='%H' "$previous..$target")

section() {
  local title="$1"
  shift
  if [ "$#" -gt 0 ]; then
    printf '\n## %s\n' "$title"
    printf '%s\n' "$@"
  fi
}

echo "Bêta pour Tily Beta uniquement ; Tily stable reste en $stable."
if [ "${#features[@]}" -eq 0 ] && [ "${#improvements[@]}" -eq 0 ] && [ "${#fixes[@]}" -eq 0 ]; then
  section "Améliorations" "- Corrections internes sans effet visible."
  exit 0
fi
section "Nouveautés" "${features[@]}"
section "Améliorations" "${improvements[@]}"
section "Corrections" "${fixes[@]}"
