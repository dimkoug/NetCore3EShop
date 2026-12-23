#!/usr/bin/env bash
# Runs the test suites side by side and prints the output of those that fail. Used inside the test container.
cd "$(dirname "$0")/.." || exit 1

logs=$(mktemp -d)
declare -A jobs

start() {
    local name=$1; shift
    "$@" > "$logs/$name" 2>&1 &
    jobs[$name]=$!
}

start domain dotnet test --no-build --project tests/ShopProject.Domain.Tests
start application dotnet test --no-build --project tests/ShopProject.Application.Tests
start frontend node --test tests/frontend/*.test.mjs
# One process, so that all of them share one database: see ShopFixture.
start integration dotnet test --no-build --project tests/ShopProject.IntegrationTests

failed=0
for name in domain application frontend integration; do
    if wait "${jobs[$name]}"; then
        echo "passed  $name ($(grep -E '^ +total:|^(#|ℹ) tests ' "$logs/$name" | grep -oE '[0-9]+' | tail -1) tests)"
    else
        failed=1
        echo "FAILED  $name"
        cat "$logs/$name"
    fi
done
exit $failed
