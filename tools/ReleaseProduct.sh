#!/usr/bin/env bash
# Sourced by the release build and verifier (after ROOT_DIR is set): which app is packaged. SPYRO_PRODUCT is
# SpyroEditor (the default: every value below is what these scripts always used) or MultiEditor (Spyro Multi-Editor,
# the three-game editor; tools/Build-SpyroMultiEditorRelease.sh and tools/Verify-SpyroMultiEditorRelease.sh set it).
# The same values live in src/Spyro.Editor.Core/Product/ProductIdentity.cs; the MSBuild switch is -p:SpyroProduct.
SPYRO_PRODUCT="${SPYRO_PRODUCT:-SpyroEditor}"
case "$SPYRO_PRODUCT" in
    SpyroEditor)
        PRODUCT_NAME="Spyro Editor"
        PRODUCT_SLUG="SpyroEditor"
        PRODUCT_MAC_APP="Spyro Editor.app"
        PRODUCT_MAC_BUNDLE_ID="local.spyro.editor"
        PRODUCT_WIN_LAUNCHER="Launch Spyro Editor.bat"
        PRODUCT_FOLDER="Spyro Editor"
        PRODUCT_REPOSITORY="monty19933-hub/Spyro1Editor"
        PRODUCT_README="$ROOT_DIR/README.md"
        PRODUCT_CHANGELOG="$ROOT_DIR/CHANGELOG.md"
        PRODUCT_PUBLIC_GUIDE="$ROOT_DIR/docs/public-user-guide.md"
        PRODUCT_PUBLIC_LIMITATIONS="$ROOT_DIR/docs/public-known-limitations.md"
        PRODUCT_VERSIONED_DOCS=("$ROOT_DIR/README.md" "$ROOT_DIR/docs/release-user-guide.md" "$ROOT_DIR/docs/known-limitations.md" "$ROOT_DIR/CHANGELOG.md")
        PRODUCT_VERSIONED_GUIDE="$ROOT_DIR/docs/release-user-guide.md"
        PRODUCT_IDENTITY_PREFIX="stable:"
        PRODUCT_PUBLISH_PROPERTIES=()
        ;;
    MultiEditor)
        PRODUCT_NAME="Spyro Multi-Editor"
        PRODUCT_SLUG="SpyroMultiEditor"
        PRODUCT_MAC_APP="Spyro Multi-Editor.app"
        PRODUCT_MAC_BUNDLE_ID="local.spyro.multieditor"
        PRODUCT_WIN_LAUNCHER="Launch Spyro Multi-Editor.bat"
        PRODUCT_FOLDER="Spyro Multi-Editor"
        PRODUCT_REPOSITORY="monty19933-hub/SpyroMultiEditor"
        # The SpyroMultiEditor repository's front page (GitHub shows .github/README.md before README.md).
        PRODUCT_README="$ROOT_DIR/.github/README.md"
        PRODUCT_CHANGELOG="$ROOT_DIR/docs/multi-editor/CHANGELOG.md"
        # Made from docs/public-*.md by tools/Make-SpyroMultiEditorDocs.py (the build refuses stale copies).
        PRODUCT_PUBLIC_GUIDE="$ROOT_DIR/docs/multi-editor/release-user-guide.md"
        PRODUCT_PUBLIC_LIMITATIONS="$ROOT_DIR/docs/multi-editor/known-limitations.md"
        PRODUCT_VERSIONED_DOCS=("$PRODUCT_README" "$PRODUCT_PUBLIC_GUIDE" "$PRODUCT_PUBLIC_LIMITATIONS" "$PRODUCT_CHANGELOG")
        PRODUCT_VERSIONED_GUIDE="$PRODUCT_PUBLIC_GUIDE"
        PRODUCT_IDENTITY_PREFIX="stable:MultiEditor:"
        PRODUCT_PUBLISH_PROPERTIES=("-p:SpyroProduct=MultiEditor")
        ;;
    *)
        echo "SPYRO_PRODUCT must be SpyroEditor (the default) or MultiEditor." >&2
        exit 1
        ;;
esac
