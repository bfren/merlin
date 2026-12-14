#!/usr/bin/env bash
# Merlin: Test Apps
# Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

# Packs Merlin, publishes this app with native AOT against the package, with Merlin rooted and warnings
# as errors, then runs the native executable. ILC compiles every method of the rooted assembly, so it
# finds trim and AOT problems the analyzers can miss.
#
#   apps/AotSmoke/run.sh

set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"

rm -rf "$here/packages" "$here/.packages" "$here/bin" "$here/obj" "$here/publish"
dotnet pack "$here/../../src/Merlin/Merlin.csproj" -c Release -o "$here/packages" --nologo -v q
dotnet publish "$here" -c Release -o "$here/publish" --nologo -v q
"$here/publish/AotSmoke"
