#!/usr/bin/env bash
# Measures one import end to end against a running API and reports time and the API's peak memory.
# Usage: scripts/benchmark.sh <rows> <api-pid | docker-container-name> [base-url]
# Peak memory is the process's VmHWM (peak resident set) or, for a container, cgroup v2 memory.peak.
set -euo pipefail

ROWS="$1"
TARGET="$2"
BASE="${3:-http://localhost:8080}"
PASSWORD="${SEED_OPERATOR_PASSWORD:?set SEED_OPERATOR_PASSWORD}"
FILE="$(mktemp --suffix .csv)"
trap 'rm -f "$FILE"' EXIT

dotnet run --project tools/CustomerImport.CsvGenerator -c Release -- \
  --rows "$ROWS" --invalid-rate 0.05 --duplicate-rate 0.03 --seed "$ROWS" -o "$FILE" 2>&1 | tail -n 1
SIZE=$(du -h "$FILE" | cut -f1)

TOKEN=$(curl -fsS "$BASE/api/v1/auth/login" -H 'Content-Type: application/json' \
  -d "{\"username\":\"operator\",\"password\":\"$PASSWORD\"}" | jq -r .accessToken)

peak_mb() {
  if [[ -r "/proc/$TARGET/status" ]]; then
    awk '/VmHWM/ {printf "%.0f", $2/1024}' "/proc/$TARGET/status"
  else
    docker exec "$TARGET" cat /sys/fs/cgroup/memory.peak | awk '{printf "%.0f", $1/1048576}'
  fi
}

START=$(date +%s.%N)
ACCEPTED=$(curl -fsS "$BASE/api/v1/imports" -H "Authorization: Bearer $TOKEN" -F "file=@$FILE" \
  -w '\n%{time_total}')
UPLOAD_SECONDS=$(tail -n 1 <<<"$ACCEPTED")
ID=$(head -n 1 <<<"$ACCEPTED" | jq -r .id)

while true; do
  JOB=$(curl -fsS "$BASE/api/v1/imports/$ID" -H "Authorization: Bearer $TOKEN")
  STATUS=$(jq -r .status <<<"$JOB")
  [[ "$STATUS" == "Pending" || "$STATUS" == "Processing" ]] || break
  sleep 1
done
END=$(date +%s.%N)

SUMMARY=$(curl -fsS "$BASE/api/v1/imports/$ID/summary" -H "Authorization: Bearer $TOKEN")
echo "rows=$ROWS file=$SIZE status=$STATUS"
echo "upload_response_s=$UPLOAD_SECONDS end_to_end_s=$(echo "$END - $START" | bc)"
jq -r '"processing_s=\(.durationSeconds) rows_per_s=\(.rowsPerSecond) success=\(.successRows) invalid=\(.invalidRows) duplicate=\(.duplicateRows)"' <<<"$SUMMARY"
echo "peak_memory_mb=$(peak_mb)"
