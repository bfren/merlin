#!/usr/bin/env bash
# Merlin: Test Apps
# Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

# Packs Merlin, publishes this app with native AOT against the package, with Merlin rooted and
# warnings as errors, then runs the native executable's xUnit tests. ILC compiles every method of a rooted
# assembly, so it finds trim and AOT problems the analyzers can miss. Last, checks that a route whose handler and
# template disagree doesn't build, so the package has the route analyzer in it.
#
#   apps/AotSmoke/run.sh

set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"

rm -rf "$here/packages" "$here/.packages" "$here/bin" "$here/obj" "$here/publish"
dotnet pack "$here/../../src/Merlin/Merlin.csproj" -c Release -o "$here/packages" --nologo -v q
dotnet publish "$here" -c Release -o "$here/publish" --nologo -v q
# xUnit exits 0 when it finds no tests, so fail unless the summary counts at least one
"$here/publish/AotSmoke" | awk '{ print } /Total: [1-9]/ { ran = 1 } END { exit !ran }'

if bad="$(dotnet build "$here" -c Release --nologo -v q -p:BadRoute=true 2>&1)" || ! grep -q 'error MERLIN001' <<< "$bad"; then
    echo "$bad"
    echo "BadRoute.cs should fail to build with MERLIN001"
    exit 1
fi
echo "BadRoute.cs fails to build with MERLIN001, as it should"
