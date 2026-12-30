#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
executable=$(mktemp ./race.XXXXXXXX)
trap 'rm -- "$executable"' EXIT
g++ -std=c++17 -O2 -Wall -Wextra -Werror -pedantic bot.cpp -o "$executable"

"$executable" <<'INPUT' | awk '
    NF != 3 || $1 !~ /^-?[0-9]+$/ || $2 !~ /^-?[0-9]+$/ { invalid = 1 }
    $3 == "BOOST" { boosts++ }
    $3 != "BOOST" && $3 != "SHIELD" && ($3 !~ /^[0-9]+$/ || $3 > 100) { invalid = 1 }
    END { exit (invalid || NR != 4 || boosts > 1) }
'
3
3
2000 4500
13000 4500
8000 8000
2000 4000 0 0 -1 1
2000 6000 0 0 -1 1
2000 5000 0 0 -1 1
2000 3000 0 0 -1 1
2650 4000 552 0 0 1
2100 6000 85 0 0 1
2100 5000 85 0 0 1
2100 3000 85 0 0 1
INPUT
echo "Mad Pod Racing OK"
