#!/usr/bin/env bash
# Creates/updates the Sentry issue-alert rules in ops/sentry/alert-rules.json, so alerting
# is reviewed in Git instead of clicked together in the Sentry UI. Safe to re-run: rules
# are matched BY NAME - existing ones are updated, missing ones created. Never deletes.
#
#   export SENTRY_AUTH_TOKEN=...   # Internal Integration token with scope  alerts:write  (project:read)
#   export SENTRY_ORG=my-org
#   export SENTRY_PROJECTS="gam3eya-api gam3eya-frontend"   # the project slugs to apply to
#   # optional: SENTRY_URL (default https://sentry.io; EU orgs use https://de.sentry.io)
#   # optional: SENTRY_ENVIRONMENT=production   (only alert for that environment; omit = all)
#   # optional: DRY_RUN=1   prints what it would do and changes nothing
#   ./ops/sentry/apply-alerts.sh
#
# Needs: curl, jq. Uses Sentry's "projects/{org}/{project}/rules/" API.
# Not verified against a live Sentry from the sandbox that wrote it: run with DRY_RUN=1 first,
# and if Sentry rejects a rule it prints the API's own error message (usually a missing field).
set -euo pipefail

: "${SENTRY_AUTH_TOKEN:?set SENTRY_AUTH_TOKEN}"
: "${SENTRY_ORG:?set SENTRY_ORG}"
: "${SENTRY_PROJECTS:?set SENTRY_PROJECTS (space-separated project slugs)}"
BASE="${SENTRY_URL:-https://sentry.io}/api/0"
RULES_FILE="$(dirname "$0")/alert-rules.json"
AUTH=(-H "Authorization: Bearer ${SENTRY_AUTH_TOKEN}" -H "Content-Type: application/json")

api() { # method url [json-body]  -> prints body; fails with Sentry's message on HTTP >= 400
  local method=$1 url=$2 body=${3:-}
  local out status
  out=$(mktemp)
  if [[ -n $body ]]; then
    status=$(curl -sS -o "$out" -w '%{http_code}' -X "$method" "${AUTH[@]}" --data "$body" "$url")
  else
    status=$(curl -sS -o "$out" -w '%{http_code}' -X "$method" "${AUTH[@]}" "$url")
  fi
  if (( status >= 400 )); then
    echo "  ! $method $url -> HTTP $status: $(cat "$out")" >&2
    rm -f "$out"; return 1
  fi
  cat "$out"; rm -f "$out"
}

for project in $SENTRY_PROJECTS; do
  echo "== $SENTRY_ORG/$project"
  existing=$(api GET "$BASE/projects/$SENTRY_ORG/$project/rules/")

  jq -c '.[]' "$RULES_FILE" | while read -r rule; do
    # Optional environment scoping, injected here so the JSON file stays environment-agnostic.
    if [[ -n ${SENTRY_ENVIRONMENT:-} ]]; then
      rule=$(jq -c --arg env "$SENTRY_ENVIRONMENT" '. + {environment: $env}' <<<"$rule")
    fi
    name=$(jq -r '.name' <<<"$rule")
    id=$(jq -r --arg n "$name" '[.[] | select(.name == $n)][0].id // empty' <<<"$existing")

    if [[ -n $id ]]; then
      echo "  update  $name (id $id)"
      [[ ${DRY_RUN:-0} == 1 ]] || api PUT "$BASE/projects/$SENTRY_ORG/$project/rules/$id/" "$rule" >/dev/null
    else
      echo "  create  $name"
      [[ ${DRY_RUN:-0} == 1 ]] || api POST "$BASE/projects/$SENTRY_ORG/$project/rules/" "$rule" >/dev/null
    fi
  done
done
echo "done."
