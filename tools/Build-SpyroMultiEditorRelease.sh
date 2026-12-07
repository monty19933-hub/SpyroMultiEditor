#!/usr/bin/env bash
# Spyro Multi-Editor's release packages (SpyroMultiEditor-VX.Y-osx-arm64.zip and -win-x64.zip), with the same build,
# signing and checks as Spyro Editor's: see Build-SpyroEditorRelease.sh and ReleaseProduct.sh. The Multi-Editor has
# only the stable channel; its version is MultiEditorReleaseVersion / MultiEditorVersion in Spyro.Editor.App.csproj.
#   SPYRO_EDITOR_MAC_BUILD_MODE=signed-only DIST_DIR=<folder> tools/Build-SpyroMultiEditorRelease.sh SpyroMultiEditor-V1.0.1
set -euo pipefail
export SPYRO_PRODUCT=MultiEditor
export SPYRO_EDITOR_RELEASE_CHANNEL=stable
exec "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/Build-SpyroEditorRelease.sh" "$@"
