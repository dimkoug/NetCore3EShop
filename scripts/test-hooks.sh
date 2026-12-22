#!/usr/bin/env bash
# Checks which commands the hook containers-only.sh lets an agent run.
cd "$(dirname "$0")/.." || exit 1
failed=0

expect() {
    local wanted=$1 command=$2 json
    json=$(printf '%s' "$command" | sed 's/\\/\\\\/g; s/"/\\"/g' | awk 'NR > 1 { printf "\\n" } { printf "%s", $0 }')
    printf '{"tool_name":"Bash","tool_input":{"command":"%s","description":"npm test"}}' "$json" |
        bash .claude/hooks/containers-only.sh 2> /dev/null
    local got=$?
    [ "$got" = "$wanted" ] || { echo "expected $wanted, got $got: $command"; failed=1; }
}

expect 2 'dotnet test'
expect 2 'cd backend && dotnet build'
expect 2 'cd frontend; npm ci'
expect 2 'CI=1 npx vitest'
expect 2 $'cd frontend\nnode x.js'
expect 2 'echo "a b" | node'
expect 2 'docker compose build && dotnet test'
expect 2 'dotnet.exe --info'
expect 0 'scripts/check.sh'
expect 0 'docker compose run --rm tests dotnet test --no-build'
expect 0 'docker compose run --rm tests sh -c "cd x && dotnet test"'
expect 0 "docker compose exec web sh -c 'ls; dotnet --info'"
expect 0 'git commit -m "Stop calling; npm is gone"'
expect 0 'grep -rn dotnet README.md'
expect 0 $'cat > notes.md <<\'E\'\nnpm test\nE'
expect 0 'ls node_modules'

[ $failed = 0 ] && echo "passed  hooks"
exit $failed
