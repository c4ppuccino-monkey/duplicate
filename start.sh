#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"

fail() { echo "$*" >&2; exit 1; }

for tool in docker curl setsid; do
  command -v "$tool" >/dev/null || fail "Missing command: $tool"
done
[[ -x frontend/node_modules/.bin/ng ]] || fail "Run (cd frontend && npm ci --ignore-scripts) first."

# Angular needs no AWS or database environment variables.
ui_env=(env -i HOME="$HOME" TMPDIR="${TMPDIR:-/tmp}" NG_CLI_ANALYTICS=false)
ui_path=$PATH
if [[ -x .build/node24/node_modules/.bin/node ]]; then
  ui_path="$PWD/.build/node24/node_modules/.bin:$PATH"
fi
ui_env+=("PATH=$ui_path")
(cd frontend && "${ui_env[@]}" node_modules/.bin/ng version >/dev/null) ||
  fail "Check your Angular install and Node version."

for port in 5080 4200; do
  if (: </dev/tcp/127.0.0.1/"$port") 2>/dev/null; then
    fail "Port $port is already in use. Stop the existing process before starting the demo."
  fi
done

container=duplicate-finder-demo-sql-1
echo "Checking SQL Server..."
state=$(docker inspect --format '{{.State.Status}}' "$container") ||
  fail "Check that Docker is running and the demo container exists. See the Docker setup in README.md."
case "$state" in
  running) ;;
  exited|created) docker start "$container" >/dev/null ;;
  *) fail "SQL Server container is $state. Check docker ps -a." ;;
esac

deadline=$((SECONDS + 150))
while true; do
  state=$(docker inspect --format '{{.State.Status}} {{.State.Health.Status}}' "$container")
  [[ "$state" == "running healthy" ]] && break
  [[ "$state" == "running starting" && $SECONDS -lt $deadline ]] ||
    fail "SQL Server is $state. Check docker logs --tail 30 $container."
  sleep 2
done

# Each web service gets its own process group, including its child processes.
api_pid=
ui_pid=
stop_web() {
  trap - EXIT INT TERM HUP
  for pid in "$ui_pid" "$api_pid"; do
    if [[ -n "$pid" ]]; then kill -TERM -- "-$pid" 2>/dev/null || true; fi
  done
  wait || true
  echo "Web services stopped. SQL Server stays running."
}
trap stop_web EXIT
trap 'exit 0' INT TERM HUP

wait_for_http() {
  local name=$1 url=$2 end=$((SECONDS + 120)) status
  while (( SECONDS < end )); do
    kill -0 "$api_pid" 2>/dev/null || fail "The API stopped. Check the output above."
    if [[ -n "$ui_pid" ]]; then
      kill -0 "$ui_pid" 2>/dev/null || fail "Angular stopped. Check the output above."
    fi
    if status=$(curl --noproxy '*' -s --max-time 3 -o /dev/null -w '%{http_code}' "$url"); then
      [[ "$status" == 200 ]] && return
      if [[ "$status" == 503 && -z "$ui_pid" ]]; then
        fail "The API could not read Documents. Check the demo login and database migration."
      fi
    fi
    sleep 1
  done
  fail "$name did not become ready within 120 seconds. Check the output above."
}

echo "Starting the .NET API..."
(
  # Read only scan settings, without executing the file or overriding shell exports.
  if [[ -f scripts/.env ]]; then
    while IFS='=' read -r key value || [[ -n "$key" ]]; do
      case "$key" in
        AWS_PROFILE|AWS__Region|Scan__AllowedRoots__0|Scan__AllowedBuckets__0)
          if [[ ! -v "$key" ]]; then export "$key=$value"; fi ;;
      esac
    done < scripts/.env
  fi
  exec setsid bash scripts/demo-db.sh run
) &
api_pid=$!
wait_for_http "The API and SQL connection" 'http://127.0.0.1:5080/api/documents?pageSize=1'

echo "Starting Angular..."
(
  cd frontend
  exec setsid "${ui_env[@]}" npm start
) &
ui_pid=$!
wait_for_http "Angular" http://127.0.0.1:4200/
echo "Open http://127.0.0.1:4200/duplicates  (Ctrl+C to stop the web services)"
wait -n "$api_pid" "$ui_pid" || true
fail "A web service exited unexpectedly."
