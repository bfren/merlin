#!/usr/bin/env bash
# Merlin Test Applications
# Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

# Requests per second and p99 latency for Merlin and ASP.NET Core Minimal APIs serving the same routes,
# as JIT and Native AOT builds. Both use server GC, which turns DATAS on, unless GC=workstation (see common.sh).
#
#   apps/Benchmark/throughput.sh
#
# Each endpoint gets a warm-up, then RUNS runs, and the table shows the median requests per second.
# Run to run variation on a shared or busy machine can be 20-30%, so compare medians over several runs.
#
# Settings (environment variables), as well as those in common.sh:
#   RUNS          runs per endpoint                     default: 3
#   DURATION      seconds per run                       default: 10
#   WARMUP        seconds of warm-up per endpoint       default: 5
#   CONNECTIONS   open connections                      default: 64

source "$(dirname "$0")/common.sh"
RUNS=${RUNS:-3}
DURATION=${DURATION:-10}
WARMUP=${WARMUP:-5}
CONNECTIONS=${CONNECTIONS:-64}
paths="/plaintext /json /hello/bob /posts/42 /nope"
results="$here/bin/throughput-$(date +%Y%m%d-%H%M%S).txt"

build Benchmark.Merlin
build Benchmark.AspNet

for b in $BUILDS; do
	for project in Benchmark.Merlin Benchmark.AspNet; do
		label="${project#Benchmark.} $b"
		start $project "$b"
		for path in $paths; do
			load "$WARMUP" "$CONNECTIONS" "$path" >/dev/null
			rps=""; p99=""
			for _ in $(seq "$RUNS"); do
				output=$(load "$DURATION" "$CONNECTIONS" "$path" --latency)
				rps="$rps $(echo "$output" | awk '/Requests\/sec/ { print $2 }')"
				p99="$p99 $(echo "$output" | awk '$1 == "99%" { print $2 }')"
			done
			echo "$label|$path|$rps|$p99" | tee -a "$results" >&2
		done
		echo "$label|memory|$(( $(ps -o rss= -p $pid) / 1024 )) MB|" | tee -a "$results" >&2
		stop
	done
done

# table: one row per endpoint, one column per app and build, median requests per second
echo
awk -F'|' '
	function median(list,   n, v, i, j, t) {
		n = split(list, v, " ")
		for (i = 1; i <= n; i++) for (j = i + 1; j <= n; j++) if (v[j] + 0 < v[i] + 0) { t = v[i]; v[i] = v[j]; v[j] = t }
		return v[int((n + 1) / 2)]
	}
	!($1 in seen) { seen[$1]; cols[++nc] = $1 }
	!($2 in seenp) { seenp[$2]; rows[++nr] = $2 }
	{ cell[$1, $2] = ($2 == "memory") ? $3 : sprintf("%.0fk", median($3) / 1000) }
	END {
		printf "| Endpoint |"; for (c = 1; c <= nc; c++) printf " %s |", cols[c]; print ""
		printf "|---|"; for (c = 1; c <= nc; c++) printf "---|"; print ""
		for (r = 1; r <= nr; r++) {
			printf "| %s |", rows[r]; for (c = 1; c <= nc; c++) printf " %s |", cell[cols[c], rows[r]]; print ""
		}
	}' "$results"
echo
echo "raw results: $results"
