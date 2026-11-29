#!/usr/bin/env bash
# End-to-end check against a running system: health, login, upload the sample, wait for the result.
# Usage: scripts/smoke.sh [base-url]   (default http://localhost:8080; http://localhost:3000 goes through nginx)
set -euo pipefail

BASE="${1:-http://localhost:8080}"
USERNAME="${SMOKE_USERNAME:-operator}"
PASSWORD="${SMOKE_PASSWORD:-${SEED_OPERATOR_PASSWORD:?set SEED_OPERATOR_PASSWORD}}"
SAMPLE="${SMOKE_SAMPLE:-samples/customers-10k.csv}"

for _ in $(seq 1 60); do
  curl -fsS "$BASE/health/ready" >/dev/null 2>&1 && break
  sleep 2
done
curl -fsS "$BASE/health/ready" >/dev/null

TOKEN=$(curl -fsS "$BASE/api/v1/auth/login" -H 'Content-Type: application/json' \
  -d "{\"username\":\"$USERNAME\",\"password\":\"$PASSWORD\"}" | jq -r .accessToken)

ID=$(curl -fsS "$BASE/api/v1/imports" -H "Authorization: Bearer $TOKEN" -F "file=@$SAMPLE" | jq -r .id)
echo "uploaded: $ID"

for _ in $(seq 1 120); do
  JOB=$(curl -fsS "$BASE/api/v1/imports/$ID" -H "Authorization: Bearer $TOKEN")
  STATUS=$(jq -r .status <<<"$JOB")
  [[ "$STATUS" == "Pending" || "$STATUS" == "Processing" ]] || break
  sleep 1
done

jq '{status, totalRows, successRows, invalidRows, duplicateRows, progressPercent}' <<<"$JOB"
# Any final status is fine (uploading the sample twice makes every row a duplicate, so the second
# run ends Failed); what must hold is that every row was accounted for.
[[ "$STATUS" == "Completed" || "$STATUS" == "PartiallyCompleted" || "$STATUS" == "Failed" ]]
jq -e '.successRows + .invalidRows + .duplicateRows == .totalRows' <<<"$JOB" >/dev/null
curl -fsS "$BASE/api/v1/imports/$ID/summary" -H "Authorization: Bearer $TOKEN" | jq -c '.errorBreakdown[:3]'
curl -fsS "$BASE/api/v1/imports/$ID/errors/export" -H "Authorization: Bearer $TOKEN" -o /dev/null -w 'export: %{http_code} %{size_download} bytes\n'
echo "smoke test passed"
