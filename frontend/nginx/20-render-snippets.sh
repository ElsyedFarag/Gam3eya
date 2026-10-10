#!/bin/sh
# Runs from /docker-entrypoint.d/ before nginx starts. Renders the CSP header
# snippet with only the two variables we own, so nginx's own $variables in
# any future snippet are left untouched.
set -eu
mkdir -p /etc/nginx/snippets
envsubst '${API_ORIGIN} ${CSP_HEADER_NAME} ${SENTRY_ORIGIN} ${ANALYTICS_ORIGIN} ${ROBOTS_TAG}' \
  < /etc/nginx/snippets-templates/security-headers.conf.template \
  > /etc/nginx/snippets/security-headers.conf
