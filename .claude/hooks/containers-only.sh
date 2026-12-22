#!/usr/bin/env bash
# Runs before every shell command of Claude Code. Exit code 2 refuses the command and shows the message to Claude.
# A reminder, not a security boundary: it only looks at the first word of each part of the command.
input=$(tr '\n' ' ')
command=$(printf '%s' "$input" | sed -nE 's/.*"command"[[:space:]]*:[[:space:]]*"(([^"\\]|\\.)*)".*/\1/p')

# Text in quotes and here-documents is data, or runs somewhere else, such as in a container.
bare=$(printf '%s' "$command" | sed -E "s/<<.*//; s/\\\\\"([^\"\\\\]|\\\\[^\"])*\\\\\"//g; s/'[^']*'//g")

if printf '%s' "$bare" | sed -E 's/\\r//g; s/\\n|&&|\|\||[;|&(]/\n/g' |
    grep -qE '^[[:space:]]*([A-Za-z_]+=[^[:space:]]*[[:space:]]+)*(dotnet|node|npm|npx|yarn|pnpm|playwright)(\.exe|\.cmd)?([[:space:]]|$)'; then
    echo "This project runs .NET and Node only in containers. Use scripts/check.sh for tests, or 'docker compose run --rm tests dotnet ...' (see CLAUDE.md)." >&2
    exit 2
fi
exit 0
