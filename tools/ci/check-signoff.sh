#!/bin/sh
# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
# Checks that every commit a pull request adds has a "Signed-off-by" line with its author's name and address, as
# `git commit --signoff` writes it. Bots sign off under another address than their commits', so only their names must match.
#
# Usage: check-signoff.sh <base> <head>
set -eu

missing=0
commits=$(git rev-list --no-merges --reverse "$1..$2")
for commit in $commits; do
  name=$(git log -1 --format='%an' "$commit")
  signoffs=$(git log -1 --format='%(trailers:key=Signed-off-by,valueonly)' "$commit")
  if printf '%s\n' "$signoffs" | grep -Fqxi -- "$(git log -1 --format='%an <%ae>' "$commit")"; then
    continue
  fi
  case $name in
    *'[bot]') if printf '%s\n' "$signoffs" | grep -Fqi -- "$name <"; then continue; fi ;;
  esac
  missing=$((missing + 1))
  echo "::error::$(git log -1 --format='%h %s' "$commit") has no sign-off by its author"
done

if [ "$missing" -gt 0 ]; then
  echo "Add the sign-off with: git rebase --signoff origin/main && git push --force-with-lease" >&2
  echo "It certifies that you may contribute the change: https://developercertificate.org/" >&2
  exit 1
fi
echo "Every commit is signed off."
