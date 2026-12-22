#!/usr/bin/env bash
# Runs the tests in containers and prints only what matters. The complete output is in TestResults/.
#   scripts/check.sh                       everything, side by side
#   scripts/check.sh backend | frontend    one of the two
#   scripts/check.sh CategoryClosureTests  one test class of the .NET solution
cd "$(dirname "$0")/.." || exit 1
mkdir -p TestResults
what=${1:-all}

backend() {
    docker compose run --rm --build tests "$@" > TestResults/backend.log 2>&1
    local code=$?
    grep -E '^(passed|FAILED) |^ +(total|failed): ' TestResults/backend.log
    if [ $code != 0 ]; then
        grep -E ' error [A-Z]+[0-9]+' TestResults/backend.log | sort -u | head -20
        grep -E '^failed ' -A6 TestResults/backend.log | cut -c1-250 | head -80
        echo "FAILED  backend, see TestResults/backend.log"
    fi
    return $code
}

frontend() {
    docker compose run --rm --build frontend-tests > TestResults/frontend.log 2>&1
    local code=$?
    sed -i 's/\x1b\[[0-9;]*m//g' TestResults/frontend.log
    if [ $code = 0 ]; then
        echo "passed  react ($(grep -E '^ +Tests ' TestResults/frontend.log | grep -oE '[0-9]+ passed'))"
    else
        grep -E '×|FAIL|error TS|Error:' TestResults/frontend.log | cut -c1-250 | head -40
        echo "FAILED  react, see TestResults/frontend.log"
    fi
    return $code
}

case $what in
    backend) backend ;;
    frontend) frontend ;;
    all)
        bash scripts/test-hooks.sh; hooks=$?
        backend & a=$!
        frontend & b=$!
        wait $a; a=$?
        wait $b; b=$?
        [ $((hooks + a + b)) = 0 ]
        ;;
    *)
        file=$(ls backend/tests/*/"$what".cs 2> /dev/null | head -1)
        [ -n "$file" ] || { echo "There is no test class $what in backend/tests"; exit 1; }
        project=$(basename "$(dirname "$file")")
        backend dotnet test --no-build --project "tests/$project" --filter-class "*.$what"
        ;;
esac
