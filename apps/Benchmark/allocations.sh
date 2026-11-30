#!/usr/bin/env bash
# Merlin Test Applications
# Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

# Bytes allocated per request, two ways:
#   1. under load: every byte the app allocates while serving a run, divided by the requests served,
#      for Merlin, ASP.NET Core Minimal APIs and a single app.Run delegate (ASP.NET Core hosting with no
#      routing: the floor every app pays, Kestrel and the host's diagnostics included)
#   2. Benchmark.Allocations: each step of Merlin's request path in a loop, to show where the bytes go
#
#   apps/Benchmark/allocations.sh
#
# Settings (environment variables), as well as those in common.sh:
#   RUNS          runs per endpoint                     default: 3
#   DURATION      seconds per run                       default: 5

source "$(dirname "$0")/common.sh"
RUNS=${RUNS:-3}
DURATION=${DURATION:-5}
paths="/plaintext /json /hello/bob /posts/42 /nope"

build Benchmark.Merlin
build Benchmark.AspNet

# bytes per request while serving one path: measure <label> <path>
measure() {
	local label=$1 path=$2 before after requests
	load 3 16 "$path" >/dev/null
	for _ in $(seq "$RUNS"); do
		before=$(curl -s "$url/__alloc")
		requests=$(load "$DURATION" 16 "$path" | awk '/requests in/ { print $1 }')
		after=$(curl -s "$url/__alloc")
		echo "$label  $path  $(( (after - before) / requests )) B/request  ($requests requests)"
	done
}

echo "-- under load"
for b in $BUILDS; do
	start Benchmark.Merlin "$b"
	for path in $paths; do measure "merlin  $b" "$path"; done
	stop

	start Benchmark.AspNet "$b"
	for path in $paths; do measure "aspnet  $b" "$path"; done
	stop

	RAW=1 start Benchmark.AspNet "$b"
	measure "hosting $b" /plaintext
	stop
done

echo
dotnet run --project "$here/Benchmark.Allocations" -c Release --nologo -v q
