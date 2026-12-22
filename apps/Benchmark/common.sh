#!/usr/bin/env bash
# Merlin Test Applications
# Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

# Shared by throughput.sh and allocations.sh: builds the apps and starts and stops them.
#
# Settings (environment variables):
#   BUILDS        builds to test                        default: "jit aot"
#   SERVER_CPUS   CPUs for the app (taskset, Linux)     default: 0,1
#   CLIENT_CPUS   CPUs for wrk (taskset, Linux)         default: 2,3
#   PORT          port the app listens on               default: 3000
#   GC            server or workstation, for both apps  default: server
#   HOSTING_LOG   level of ASP.NET Core's request log,  default: None
#                 for both apps (Warning measures what
#                 ASP.NET Core does by default)
# Without taskset (e.g. macOS) nothing is pinned, so the app and wrk share every core.

set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
out="$here/bin/out"
BUILDS=${BUILDS:-jit aot}
SERVER_CPUS=${SERVER_CPUS:-0,1}
CLIENT_CPUS=${CLIENT_CPUS:-2,3}
PORT=${PORT:-3000}
GC=${GC:-server}
HOSTING_LOG=${HOSTING_LOG:-None}
case $GC in
	server) gc_server=true ;;
	workstation) gc_server=false ;;
	*) echo "GC must be server or workstation, not $GC" >&2; exit 1 ;;
esac
url="http://127.0.0.1:$PORT"
export Logging__LogLevel__Default=Warning ASPNETCORE_URLS=$url DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

for tool in dotnet wrk curl; do
	command -v $tool >/dev/null || { echo "$tool is required" >&2; exit 1; }
done

# run a command on the given CPUs, where taskset exists (not for background commands: see start)
pin() {
	local cpus=$1; shift
	if command -v taskset >/dev/null; then taskset -c "$cpus" "$@"; else "$@"; fi
}

# publish an app as each build in $BUILDS: build <project>
build() {
	local project=$1 b
	for b in $BUILDS; do
		local aot=false; [ "$b" = aot ] && aot=true
		echo "building $project ($b, $GC GC)" >&2
		# set directly, not with MerlinGcDefaults, so the ASP.NET app (Microsoft.NET.Sdk.Web) changes too
		# -f because apps/Directory.Build.props sets TargetFrameworks, and publish needs one
		dotnet publish "$here/$project" -f net11.0 -c Release -p:BenchmarkAot=$aot -p:ServerGarbageCollection=$gc_server -o "$out/$project-$b" --nologo -v q >&2
	done
}

# stop the app if the script fails or is interrupted, or it keeps the port
pid=
trap '[ -z "$pid" ] || kill "$pid" 2>/dev/null' EXIT

# start an app and wait until it answers: start <project> <build> (sets $pid)
start() {
	if curl -s -o /dev/null "$url/__gc"; then
		echo "something is already listening on $url" >&2; exit 1
	fi

	# an array, so a path with a space stays one argument
	local cmd=(dotnet "$out/$1-$2/$1.dll")
	[ "$2" != aot ] || cmd=("$out/$1-$2/$1")
	# Merlin turns this log off and ASP.NET Core doesn't, so set it for both, or the scripts would compare settings (#205)
	cmd+=("--Logging:LogLevel:Microsoft.AspNetCore.Hosting.Diagnostics=$HOSTING_LOG")
	if command -v taskset >/dev/null; then cmd=(taskset -c "$SERVER_CPUS" "${cmd[@]}"); fi
	# a simple command, not a function, so $! is the app itself (taskset execs it) and stop can kill it
	"${cmd[@]}" >/dev/null 2>&1 &
	pid=$!

	until curl -s -o /dev/null "$url/__gc"; do
		kill -0 $pid 2>/dev/null || { echo "$1 ($2) did not start" >&2; exit 1; }
		sleep 0.1
	done
}

stop() {
	kill $pid
	wait $pid 2>/dev/null || true
	pid=
}

# run wrk against the app: load <seconds> <connections> <path> [wrk options]
load() {
	local seconds=$1 connections=$2 path=$3; shift 3
	pin "$CLIENT_CPUS" wrk -t2 -c"$connections" -d"${seconds}s" "$@" "$url$path"
}
