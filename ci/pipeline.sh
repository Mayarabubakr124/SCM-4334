#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

NS=scm-4334
TAG=$(git rev-parse --short HEAD)
K="kubectl --context kind-$NS -n $NS"

echo "== 1. Test"
dotnet test tests/Enrolment.Tests -c Release

echo "== 2. Build images ($TAG)"
for svc in enrolment capacity; do
  key=$svc; [ $svc = enrolment ] && key=enrol
  file=$(find . -iname '*dockerfile*' | grep -i "$key" | head -n 1 || true)
  [ -n "$file" ] || { echo "No Dockerfile found for $svc"; exit 1; }
  docker build -f "$file" -t scm-4334-$svc:$TAG .
  kind load docker-image scm-4334-$svc:$TAG --name $NS
done

echo "== 3. Deploy"
for f in k8s/*.yaml k8s/*.yml; do
  [ -f "$f" ] || continue
  # skip the kind cluster config and secret files
  grep -qE 'kind.x-k8s.io|kind: *Secret' "$f" && continue
  $K apply -f "$f"
done
for svc in enrolment capacity; do
  $K set image deployment/$svc "*=scm-4334-$svc:$TAG"
  $K rollout status deployment/$svc --timeout=180s
done

echo "== 4. Smoke test"
$K port-forward deployment/enrolment 18080:8080 > /dev/null &
PF=$!
trap 'kill $PF 2>/dev/null || true' EXIT
curl -fsS --retry 10 --retry-delay 1 --retry-connrefused http://localhost:18080/health
echo
$K get pods
echo "PIPELINE PASSED"
