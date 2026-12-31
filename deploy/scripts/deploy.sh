#!/usr/bin/env bash
# Starts a version and goes back to the previous one if it is not healthy.
# Usage: deploy.sh <image tag>      Settings come from the environment or .env.
#
# Going back changes the programs, not the database. Migrations must therefore
# keep working with the previous version: add columns first, remove them later.
set -euo pipefail
cd "$(dirname "$0")/../.."

new_tag=${1:?image tag missing}
compose=(docker compose -f docker-compose.yml)

start() {
  export IMAGE_TAG=$1
  "${compose[@]}" up -d --no-build --remove-orphans --wait --wait-timeout 240 \
    && "${compose[@]}" exec -T web wget -q --spider http://127.0.0.1:8080/health \
    && "${compose[@]}" exec -T api curl -fsS http://localhost:8080/health/ready
}

old_id=$("${compose[@]}" ps -q api 2>/dev/null || true)
old_tag=""
[ -n "$old_id" ] && old_tag=$(docker inspect -f '{{.Config.Image}}' "$old_id" | sed 's/.*://')
echo "Running now: ${old_tag:-nothing}. Starting: $new_tag"

if [ "${SKIP_PULL:-}" != 1 ]; then
  IMAGE_TAG=$new_tag "${compose[@]}" pull
fi

if start "$new_tag"; then
  echo; echo "Version $new_tag is healthy."
  exit 0
fi

echo "Version $new_tag is not healthy. Its last messages:"
"${compose[@]}" logs --tail 40 api web || true

if [ -n "$old_tag" ] && [ "$old_tag" != "$new_tag" ]; then
  echo "Going back to $old_tag"
  start "$old_tag" && echo && echo "Version $old_tag is running again."
fi
exit 1
