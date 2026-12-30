#!/bin/bash
# var.sh <name> [KEY=VALUE ...] [repo=<repository>]: the game's sources with other numbers in RoyalMenagerieTimes.Elephants.cs, built as <name>
H="$(cd "$(dirname "$0")" && pwd)"; R=/c/Users/Makebot2/Documents/GitHub/ChessFight; n=$1; shift; S="$H/src_$n/Assets/Scripts/PawnRush"; mkdir -p "$S"
for kv in "$@"; do [ "${kv%%=*}" = repo ] && R=${kv#*=}; done
cp "$R"/Assets/Scripts/PawnRush/RoyalMenagerieTimes.Elephants.cs "$R"/Assets/Scripts/PawnRush/RoyalMenagerieMovers.Elephants.cs "$R"/Assets/Scripts/PawnRush/RoyalMenagerieDressing.Elephant*.cs "$S/"
for kv in "$@"; do k=${kv%%=*}; v=${kv#*=}; [ $k = repo ] && continue
 sed -i -E "/public const float/s/\b$k = -?[0-9.]+f/$k = ${v}f/" "$S/RoyalMenagerieTimes.Elephants.cs"; grep -qE "\b$k = ${v}f" "$S/RoyalMenagerieTimes.Elephants.cs" || echo "no $k"; done
bash "$H/build.sh" $n "$H/src_$n" 2>&1 | grep -v "CS0219\|CS2023\|built"; true
