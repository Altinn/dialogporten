#!/usr/bin/env bash
# Compares a release rolled out to at23 with the LATEST_DEPLOYED_SHA watermark of the test environment.
# The watermark only moves forward: Flux can report the same release again, or an older release after a
# newer one, and those must not label anything or move it back.
#
# Inputs (env):
#   GH_TOKEN      token that can read and write the variables of the test environment
#   REPOSITORY    owner/repo
#   APP_COMMIT    full commit of the release that was rolled out
#   STORE         when "true", write APP_COMMIT to the watermark if it moves it forward
#   LABELLED_FROM with STORE: the watermark the labels were made from, empty when nothing was labelled
# Outputs (GITHUB_OUTPUT, when set):
#   advance       true when APP_COMMIT is ahead of the watermark, or there is no watermark yet
#   from_sha      the watermark to label from, empty when there is none
#   moved         true when STORE wrote APP_COMMIT to the watermark

set -euo pipefail

ENVIRONMENT="test"
VARIABLE="LATEST_DEPLOYED_SHA"
output="${GITHUB_OUTPUT:-/dev/null}"

# Only a 404 means there is no watermark yet. Any other error stops the run, so a failed read cannot skip
# the labels or move the watermark without the check below.
if ! stored=$(gh api "repos/$REPOSITORY/environments/$ENVIRONMENT/variables/$VARIABLE" --jq .value 2>"${TMPDIR:-/tmp}/watermark-error"); then
  if grep -q "(HTTP 404)" "${TMPDIR:-/tmp}/watermark-error"; then
    stored=""
  else
    cat "${TMPDIR:-/tmp}/watermark-error" >&2
    echo "::error::Could not read $VARIABLE in the $ENVIRONMENT environment"
    exit 1
  fi
fi

if [[ -z "$stored" ]]; then
  echo "No watermark yet: nothing to label, $APP_COMMIT becomes the watermark"
  advance=true
else
  # ahead: APP_COMMIT descends from the watermark. identical, behind or diverged: nothing new.
  status=$(gh api "repos/$REPOSITORY/compare/$stored...$APP_COMMIT" --jq .status)
  echo "Release $APP_COMMIT is $status compared with the watermark $stored"
  if [[ "$status" == "ahead" ]]; then
    advance=true
  else
    advance=false
  fi
fi

echo "advance=$advance" >> "$output"
echo "from_sha=$stored" >> "$output"

# A release that labelled nothing, because there was no watermark, must not move a watermark that another
# run has set since: the PRs between the two would never be labelled. A release that labelled from a
# watermark covers any newer one, since the watermark only moves forward.
if [[ "${STORE:-}" == "true" && "$advance" == "true" && -z "${LABELLED_FROM:-}" && -n "$stored" ]]; then
  echo "Nothing was labelled, and the watermark $stored was set since: leaving it for the next release"
  advance=false
fi

if [[ "${STORE:-}" == "true" && "$advance" == "true" ]]; then
  gh variable set "$VARIABLE" --body "$APP_COMMIT" --env "$ENVIRONMENT" --repo "$REPOSITORY"
  echo "Moved the watermark to $APP_COMMIT"
  echo "moved=true" >> "$output"
fi
