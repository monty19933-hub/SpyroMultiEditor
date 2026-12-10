#!/usr/bin/env bash
# Verifies Spyro Multi-Editor's release packages with Spyro Editor's verifier (Verify-SpyroEditorRelease.sh), for the
# Multi-Editor's names, bundle id, launcher, docs and changelog (ReleaseProduct.sh).
#   SPYRO_EDITOR_ALLOW_UNNOTARIZED=1 DIST_DIR=<folder> tools/Verify-SpyroMultiEditorRelease.sh SpyroMultiEditor-V1.0.2
set -euo pipefail
export SPYRO_PRODUCT=MultiEditor
export SPYRO_EDITOR_RELEASE_CHANNEL=stable
exec "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/Verify-SpyroEditorRelease.sh" "$@"
