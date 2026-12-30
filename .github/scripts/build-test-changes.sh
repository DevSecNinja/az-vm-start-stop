#!/usr/bin/env bash
# Decide whether this event needs the Build & Test steps; writes relevant=true|false.
# The job runs on every pull request so its check can be required, and skips the
# build when the PR touches nothing that affects it. Pull requests are checked out
# at their merge commit (fetch-depth: 2), so HEAD^1..HEAD is the PR diff.
set -euo pipefail

pattern='^((src|infra|\.github/scripts)/|AzVmStartStop\.sln$|global\.json$|\.github/workflows/ci-cd\.yml$)'

relevant=true
# Anything other than a pull request merge commit builds everything (fail closed).
if [[ ${GITHUB_EVENT_NAME:-} == "pull_request" ]] && git rev-parse --verify --quiet HEAD^2 >/dev/null; then
    changes=$(mktemp)
    trap 'rm -f "${changes}"' EXIT
    # --no-renames lists both sides of a move; -z keeps unusual names unquoted.
    git diff --name-only --no-renames -z HEAD^1 HEAD >"${changes}"
    relevant=false
    while IFS= read -r -d '' path; do
        if [[ ${path} =~ ${pattern} ]]; then
            relevant=true
            break
        fi
    done <"${changes}"
fi
echo "relevant=${relevant}" | tee -a "${GITHUB_OUTPUT:-/dev/null}"
