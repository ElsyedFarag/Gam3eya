# Build context is ./frontend (see docker-compose.yml).

# ---- build ----
FROM node:20-alpine AS build
WORKDIR /app

COPY package*.json ./
RUN npm ci

COPY . .

# VITE_API_BASE_URL (see src/lib/api.ts) is baked into the JS bundle at
# build time, not read at container start - Vite inlines
# import.meta.env.* values during `vite build`. That means changing it
# requires rebuilding this image, not just restarting the container;
# there's no way around that with a client-side SPA build without adding
# a runtime env-substitution step this project doesn't currently have.
ARG VITE_API_BASE_URL=http://localhost:8080/api
ENV VITE_API_BASE_URL=$VITE_API_BASE_URL

# Optional browser error monitoring (see src/lib/monitoring.ts). Both are
# build-time like the API URL above; empty DSN = SDK never initialised.
ARG VITE_SENTRY_DSN=
ARG VITE_APP_RELEASE=
ENV VITE_SENTRY_DSN=$VITE_SENTRY_DSN \
    VITE_APP_RELEASE=$VITE_APP_RELEASE

# Optional consent-gated analytics (see src/lib/analytics.ts). Build-time too;
# empty token = no banner, no tracking. API host: https://api-eu.mixpanel.com for EU projects.
ARG VITE_MIXPANEL_TOKEN=
ARG VITE_MIXPANEL_API_HOST=
ENV VITE_MIXPANEL_TOKEN=$VITE_MIXPANEL_TOKEN \
    VITE_MIXPANEL_API_HOST=$VITE_MIXPANEL_API_HOST

RUN npm run build

# ---- runtime ----
FROM nginx:1.27-alpine AS final

# The official nginx image runs envsubst over /etc/nginx/templates/*.template
# at container start and writes the result to /etc/nginx/conf.d/. The CSP
# snippet is rendered to /etc/nginx/snippets/ by the small entrypoint script
# below (the image only auto-renders into conf.d), so API_ORIGIN can change
# per deployment WITHOUT rebuilding the image.
ENV API_ORIGIN=http://localhost:8080 \
    CSP_HEADER_NAME=Content-Security-Policy-Report-Only \
    SENTRY_ORIGIN= \
    ANALYTICS_ORIGIN= \
    ROBOTS_TAG=all

COPY nginx/default.conf.template /etc/nginx/templates/default.conf.template
COPY nginx/security-headers.conf.template /etc/nginx/snippets-templates/security-headers.conf.template
COPY nginx/20-render-snippets.sh /docker-entrypoint.d/20-render-snippets.sh
RUN chmod +x /docker-entrypoint.d/20-render-snippets.sh
COPY --from=build /app/dist /usr/share/nginx/html

EXPOSE 80

HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
    CMD wget -q --spider http://localhost/ || exit 1
