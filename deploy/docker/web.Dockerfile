FROM node:24-alpine AS build
WORKDIR /ui
COPY frontend/network-management-ui/package*.json ./
RUN npm ci --no-audit --no-fund
COPY frontend/network-management-ui .
RUN npx ng build

# Runs without root and listens on 8080 (http, only redirects) and 8443 (https).
FROM nginxinc/nginx-unprivileged:1.29-alpine
USER root
RUN apk add --no-cache openssl && mkdir /certs && chown 101:101 /certs
COPY --chmod=755 deploy/docker/certificate.sh /docker-entrypoint.d/05-certificate.sh
USER 101
COPY deploy/docker/nginx.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /ui/dist/network-management-ui/browser /usr/share/nginx/html
ENV HTTPS_PORT=8443 NGINX_ENVSUBST_FILTER=^HTTPS_PORT$
HEALTHCHECK --interval=10s --timeout=3s --retries=5 CMD wget -qO /dev/null http://127.0.0.1:8080/health || exit 1
