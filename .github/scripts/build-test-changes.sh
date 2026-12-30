#!/usr/bin/env bash
# Decide whether this event needs the Build & Test steps and the deploy; writes
# relevant=true|false and deploy=true|false.
# The job runs on every pull request so its check can be required, and skips the
# build when the PR touches nothing that affects it. Pull requests are checked out
# at their merge commit (fetch-depth: 2), so HEAD^1..HEAD is the PR diff; for a
# push it is the pushed commit's diff.
set -euo pipefail

pattern='^((src|infra|\.github/scripts)/|AzVmStartStop\.sln$|global\.json$|\.github/workflows/ci-cd\.yml$)'
# Paths that only change how tests run, never the deployed package. A push to
# main that changes nothing else builds and tests but skips the deploy.
test_only='^global\.json$'

changes=$(mktemp)
trap 'rm -f "${changes}"' EXIT

relevant=true
deploy=true
# Anything other than a pull request merge commit builds everything (fail closed).
if [[ ${GITHUB_EVENT_NAME:-} == "pull_request" ]] && git rev-parse --verify --quiet HEAD^2 >/dev/null; then
    # --no-renames lists both sides of a move; -z keeps unusual names unquoted.
    git diff --name-only --no-renames -z HEAD^1 HEAD >"${changes}"
    relevant=false
    while IFS= read -r -d '' path; do
        if [[ ${path} =~ ${pattern} ]]; then
            relevant=true
            break
        fi
    done <"${changes}"
# A push deploys unless every changed path is test-only (fail closed: no parent
# or an empty diff deploys). Manual runs always deploy.
elif [[ ${GITHUB_EVENT_NAME:-} == "push" ]] && git rev-parse --verify --quiet HEAD^1 >/dev/null; then
    git diff --name-only --no-renames -z HEAD^1 HEAD >"${changes}"
    if [[ -s ${changes} ]]; then
        deploy=false
        while IFS= read -r -d '' path; do
            if [[ ! ${path} =~ ${test_only} ]]; then
                deploy=true
                break
            fi
        done <"${changes}"
    fi
fi
{
    echo "relevant=${relevant}"
    echo "deploy=${deploy}"
} | tee -a "${GITHUB_OUTPUT:-/dev/null}"
