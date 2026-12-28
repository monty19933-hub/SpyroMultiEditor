#!/usr/bin/env python3
"""Repeatable source-free regression gate; never launches the editor or emulator."""

import argparse
from concurrent.futures import ThreadPoolExecutor
import json
import os
from pathlib import Path
import signal
import subprocess
import sys
import tempfile
import threading
import time
from xml.sax.saxutils import escape


ROOT = Path(__file__).resolve().parent.parent
# Mandatory offline fake-RAM/transport suites, before any .NET build. These
# commands have no source image, emulator connection or input mode. Explicit
# discovery plus its frozen test-count marker must not accept an empty suite.
OBSERVER_PYTHON_CASES = (
    ("python-dragon-tint-r3000", ("tools/Test-DragonStatueTint.py",), "DRAGON_TINT_R3000_OK checks=856"),
    ("python-fresh-chest-observer", ("tools/Observe-SpyroFreshChest.py", "--self-test"),
     "FRESH_CHEST_OBSERVER_OFFLINE_OK tests=13 connections=0 romReads=0 runtime=false"),
    ("python-tiled-family-chest-observer",
     ("-m", "unittest", "discover", "-s", "tools/tests", "-p", "test_tiled_family_chest_observer.py", "-v"),
     "Ran 9 tests"),
    ("python-japanese-object-contracts", ("tools/Test-Inspect-SpyroJapaneseObjects.py", "-v"),
     "Ran 9 tests"),
    ("python-japanese-collectible-contracts", ("tools/test_japanese_collectibles.py", "-v"),
     "Ran 12 tests"),
    ("python-japanese-font-contracts", ("tools/test_japanese_font.py", "-v"),
     "Ran 7 tests"),
    ("python-japanese-sign-reference-verifier", ("tools/Test-Verify-SpyroJapaneseSignReference.py", "-v"),
     "Ran 12 tests"),
    ("python-usa-modal-texture-lifetime", ("tools/test_usa_modal_texture_lifetime.py", "-v"),
     "Ran 9 tests"),
    ("python-usa-save-buffer-ownership", ("tools/test_usa_save_buffer_ownership.py", "-v"),
     "Ran 10 tests"),
    ("python-usa-selected-save-admission", ("tools/test_usa_selected_save_admission.py", "-v"),
     "Ran 12 tests"),
    ("python-usa-card-read-completion", ("tools/test_usa_card_read_completion.py", "-v"),
     "Ran 19 tests"),
    ("python-usa-pete-lifetime", ("tools/test_usa_pete_lifetime.py", "-v"),
     "Ran 11 tests"),
    ("python-japanese-egg-observer", ("-m", "unittest", "discover", "-s", "tools/tests", "-p", "test_japanese_egg_observer.py", "-v"),
     "Ran 10 tests"),
    ("python-japanese-egg-authored-observer", ("-m", "unittest", "discover", "-s", "tools/tests", "-p", "test_japanese_egg_authored_observer.py", "-v"),
     "Ran 16 tests"),
    ("python-collectible-startup-observer", ("-m", "unittest", "discover", "-s", "tools/tests", "-p", "test_collectible_startup_observer.py", "-v"),
     "Ran 8 tests"),
    ("python-collectible-startup-physical", ("-m", "unittest", "discover", "-s", "tools/tests", "-p", "test_collectible_startup_physical.py", "-v"),
     "Ran 14 tests"),
    ("python-collectible-card-fixture", ("-m", "unittest", "discover", "-s", "tools/tests", "-p", "test_collectible_card_fixture.py", "-v"),
     "Ran 8 tests"),
    ("python-collectible-card-load-physical", ("-m", "unittest", "discover", "-s", "tools/tests", "-p", "test_collectible_card_load_physical.py", "-v"),
     "Ran 20 tests"),
    ("python-collectible-card-load-observer", ("-m", "unittest", "discover", "-s", "tools/tests", "-p", "test_collectible_card_load_observer.py", "-v"),
     "Ran 9 tests"),
    ("python-collectible-card-admission-physical", ("-m", "unittest", "discover", "-s", "tools/tests", "-p", "test_collectible_card_admission_physical.py", "-v"),
     "Ran 17 tests"),
    ("python-collectible-card-admission-observer", ("-m", "unittest", "discover", "-s", "tools/tests", "-p", "test_collectible_card_admission_observer.py", "-v"),
     "Ran 9 tests"),
    ("python-admitted-egg-lifecycle-physical", ("-m", "unittest", "discover", "-s", "tools/tests", "-p", "test_japanese_egg_admitted_lifecycle_physical.py", "-v"),
     "Ran 14 tests"),
    ("python-admitted-egg-lifecycle-observer", ("-m", "unittest", "discover", "-s", "tools/tests", "-p", "test_japanese_egg_admitted_lifecycle_observer.py", "-v"),
     "Ran 12 tests"),
    ("python-japanese-egg-physical-verifier", ("-m", "unittest", "discover", "-s", "tools/tests", "-p", "test_japanese_egg_research.py", "-v"),
     "Ran 29 tests"),
    ("python-no-game-text", ("-m", "unittest", "discover", "-s", "tools/tests", "-p", "test_no_game_text.py", "-v"),
     "Ran 3 tests"),
    ("python-no-game-code", ("-m", "unittest", "discover", "-s", "tools/tests", "-p", "test_no_game_code.py", "-v"),
     "Ran 3 tests"),
)
# Each entry was inspected for independence from disc images and local caches.
# Source-disc tests remain opt-in below; the existing broader source suite is
# Run-SpyroEditorOfflineQa.sh. Neither route mode launches the emulator.
CORE_CASES = (
    ("UniversalParticleBoundarySmoke", "PARTICLE_INSERTION_UNIT_OK"),
    ("DragonStatueColorSmoke", "DRAGON_STATUE_COLOUR_SOURCE_FREE_OK"),
    ("DiscImageWorkingCopySmoke", "Disc-image working-copy smoke passed."),
    ("DiscImageWriteIntegritySmoke", "DISC_IMAGE_WRITE_INTEGRITY_SMOKE_OK"),
    ("DiscImageReadBoundsSmoke", "DISC_IMAGE_READ_BOUNDS_SMOKE_OK"),
    ("DiscCueSheetSmoke", "DISC_CUE_SHEET_SMOKE_OK"),
    ("MobyTreasureExportSmoke", "MOBY_TREASURE_EXPORT_SMOKE_OK"),
    ("MobyWadReaderSmoke", "MOBY_WAD_READER_SMOKE_OK"),
    ("MobyPlanTransactionSmoke", "MOBY_PLAN_TRANSACTION_SMOKE_OK"),
    ("NativeMobyDependencyFactsSmoke", "NATIVE_MOBY_DEPENDENCY_FACTS_SMOKE_OK"),
    ("NativeMobyDependencyClosureSmoke", "NATIVE_MOBY_DEPENDENCY_CLOSURE_SMOKE_OK"),
    ("NativeMobyInventorySmoke", "NATIVE_MOBY_PORTABILITY_MATRIX_SMOKE_OK"),
    ("NativeRegionalSourceSmoke", "NATIVE_REGIONAL_SOURCE_FREE_OK"),
    ("JapaneseSignMessageSmoke", "JAPANESE_SIGN_MESSAGE_SOURCE_FREE_OK"),
    ("NativeSimpleMobyGeometrySmoke", "NATIVE_SIMPLE_MOBY_GEOMETRY_SOURCE_FREE_OK"),
    ("NativeJapaneseEggModelAssemblySmoke", "JP_EGG_MODEL_ASSEMBLY_SOURCE_FREE_OK"),
    ("DetachedCollectibleSaveSmoke", "DETACHED_COLLECTIBLE_SAVE_SOURCE_FREE_OK"),
    ("DetachedCollectibleCompletionSmoke", "DETACHED_COLLECTIBLE_COMPLETION_SOURCE_FREE_OK"),
    ("NativeCollectibleSelectedSlotResidenceSmoke", "COLLECTIBLE_SELECTED_SLOT_RESIDENCE_SOURCE_FREE_OK"),
    ("NativeCollectibleCollectionKernelSmoke", "NATIVE_COLLECTIBLE_STATE_QUERY_OK"),
    ("DetachedCollectibleLedgerImageSmoke", "DETACHED_COLLECTIBLE_LEDGER_IMAGE_OK"),
    ("NativeSha256Smoke", "NATIVE_SHA256_OK"),
    ("NativeCollectibleEnvelopeLoadSmoke", "NATIVE_COLLECTIBLE_ENVELOPE_LOAD_OK"),
    ("NativeCollectibleCardLoadSmoke", "NATIVE_COLLECTIBLE_CARD_LOAD_OK"),
    ("NativeCollectibleCardLoadResearchSmoke", "COLLECTIBLE_CARD_LOAD_RESEARCH_SOURCE_FREE_OK"),
    ("NativeCollectibleLiveAdmissionSmoke", "NATIVE_COLLECTIBLE_LIVE_ADMISSION_OK"),
    ("NativeCollectibleCardAdmissionResearchSmoke", "COLLECTIBLE_CARD_ADMISSION_RESEARCH_SOURCE_FREE_OK"),
    ("NativeCollectibleSaveTailSmoke", "NATIVE_COLLECTIBLE_SAVE_TAIL_OK"),
    ("NativeCollectibleSaveControllerSmoke", "NATIVE_COLLECTIBLE_SAVE_CONTROLLER_OK"),
    ("NativeCollectibleSaveWorkspaceSmoke", "COLLECTIBLE_SAVE_WORKSPACE_SOURCE_FREE_OK"),
    ("NativeJapaneseEggWorkspaceLifecycleSmoke", "NATIVE_JAPANESE_EGG_WORKSPACE_LIFECYCLE_OK"),
    ("NativeCollectibleSaveSchedulerSmoke", "NATIVE_COLLECTIBLE_SAVE_SCHEDULER_OK"),
    ("NativeJapaneseEggSchedulingSmoke", "JP_EGG_SCHEDULING_SOURCE_FREE_OK"),
    ("NativeCollectibleReservationMechanicsSmoke", "COLLECTIBLE_RESERVATION_MECHANICS_SOURCE_FREE_OK"),
    ("NativeCollectibleColdBootBootstrapSmoke", "COLLECTIBLE_COLD_BOOT_BOOTSTRAP_SOURCE_FREE_OK"),
    ("NativeCollectibleStartupResearchSmoke", "COLLECTIBLE_STARTUP_RESEARCH_SOURCE_FREE_OK"),
    ("NativeJapaneseEggCollectionAttemptSmoke", "JP_EGG_COLLECTION_ATTEMPT_SOURCE_FREE_OK"),
    ("NativeJapaneseEggLifecycleSmoke", "JP_EGG_LIFECYCLE_SOURCE_FREE_OK"),
    ("NativeJapaneseEggLifecycleOverlaySmoke", "JP_EGG_LIFECYCLE_OVERLAY_SOURCE_FREE_OK"),
    ("NativeJapaneseEggAdmittedLifecycleSmoke", "JP_EGG_ADMITTED_LIFECYCLE_SOURCE_FREE_OK"),
    ("NativeJapaneseEggAdmittedLifecycleResearchSmoke", "JP_EGG_ADMITTED_RESEARCH_SOURCE_FREE_OK"),
    ("NativeJapaneseEggVisualBehaviorSmoke", "JP_EGG_VISUAL_BEHAVIOR_SOURCE_FREE_OK"),
    ("NativeJapaneseEggArtisansIntegrationSmoke", "JP_EGG_ARTISANS_INTEGRATION_SOURCE_FREE_OK"),
    ("NativeJapaneseEggMemorySmoke", "JP_EGG_MEMORY_SOURCE_FREE_OK"),
    ("NativeJapaneseEggRenderAdmissionSmoke", "JP_EGG_RENDER_ADMISSION_SOURCE_FREE_OK"),
    ("NativeJapaneseEggRgbEditSmoke", "JP_EGG_RGB_EDIT_SOURCE_FREE_OK"),
    ("NativeJapaneseEggInstanceRootSmoke", "JP_EGG_INSTANCE_ROOT_SOURCE_FREE_OK"),
    ("NativeJapaneseEggRgbVariantTailSmoke", "JP_EGG_RGB_VARIANT_TAIL_SOURCE_FREE_OK"),
    ("NativeJapaneseEggPickupPredicateSmoke", "JP_EGG_PICKUP_PREDICATE_SOURCE_FREE_OK"),
    ("NativeJapaneseEggAuthoredClassesSmoke", "JP_EGG_AUTHORED_CLASSES_SOURCE_FREE_OK"),
    ("NativeJapaneseEggAuthoredMemorySmoke", "JP_EGG_AUTHORED_MEMORY_SOURCE_FREE_OK"),
    ("NativeJapaneseEggPlacementSmoke", "JP_EGG_PLACEMENT_SOURCE_FREE_OK"),
    ("NativeJapaneseSignFontResidentSmoke", "JP_SIGN_FONT_RESIDENT_SOURCE_FREE_OK"),
    ("NativeJapaneseSignModalHookSmoke", "JAPANESE_SIGN_MODAL_HOOK_SOURCE_FREE_OK"),
    ("NativeJapaneseEggResearchSmoke", "NATIVE_JP_EGG_RESEARCH_SOURCE_FREE_OK"),
    ("NativeJapaneseEggAuthoredResearchSmoke", "NATIVE_JP_EGG_AUTHORED_RESEARCH_SOURCE_FREE_OK"),
    ("NativeMobyPersistentOwnerSmoke", "NATIVE_MOBY_PERSISTENT_OWNER_SOURCE_FREE_OK"),
    ("NativeWizardAppendSmoke", "NATIVE_WIZARD_APPEND_SOURCE_FREE_OK"),
    ("NativeWizardAppendPlacementSmoke", "NATIVE_WIZARD_APPEND_PLACEMENT_FREE_OK"),
    ("NativeWizardCompositionSmoke", "NATIVE_WIZARD_COMPOSITION_FREE_OK"),
    ("NativeWizardFamilyAssetSmoke", "NATIVE_WIZARD_FAMILY_ASSET_FREE_OK"),
    ("NativeId65FreshWizardResourceSmoke", "FRESH_WIZARD_RESOURCE_FREE_OK"),
    ("NativeId65FreshWizardSceneSmoke", "FRESH_WIZARD_SCENE_FREE_OK"),
    ("NativeId65FreshWizardStagingSmoke", "FRESH_WIZARD_STAGING_FREE_OK"),
    ("NativeId65FreshWizardFallbackResourceSmoke", "FRESH_WIZARD_FALLBACK_RESOURCE_FREE_OK"),
    ("NativeId65FreshWizardHostSmoke", "FRESH_WIZARD_HOST_FREE_OK"),
    ("NativeId65FreshWizardBodySmoke", "FRESH_WIZARD_BODY_FREE_OK"),
    ("NativeId65FreshWizardExecutableSmoke", "FRESH_WIZARD_EXECUTABLE_FREE_OK"),
    ("NativeId65FreshWizardDiscSmoke", "FRESH_WIZARD_DISC_FREE_OK"),
    ("NativeId65FreshWizardResearchSmoke", "FRESH_WIZARD_RESEARCH_FREE_OK"),
    ("NativeFreshInitialSpawnClearanceSmoke", "INITIAL_SPAWN_CLEARANCE_FREE_OK"),
    ("NativeFreshWizardAuthoringSmoke", "FRESH_WIZARD_AUTHORING_FREE_OK"),
    ("NativePlayerAnimationSmoke", "NATIVE_PLAYER_ANIMATION_SOURCE_FREE_OK"),
    ("NativeGlobalSoundSmoke", "NATIVE_GLOBAL_SOUND_SOURCE_FREE_OK"),
    ("NativeId65EngineProfileSmoke", "NATIVE_ID65_ENGINE_PROFILE_SOURCE_FREE_OK"),
    ("NativeId65CompanionAssetSmoke", "NATIVE_ID65_COMPANION_ASSET_SOURCE_FREE_OK"),
    ("NativeId65AuthoredSurfaceSmoke", "NATIVE_ID65_AUTHORED_SURFACE_SMOKE_OK"),
    ("NativeId65FreshDocumentSmoke", "NATIVE_ID65_FRESH_DOCUMENT_SMOKE_OK"),
    ("NativeFreshLevelDocumentSmoke", "NATIVE_FRESH_LEVEL_DOCUMENT_SMOKE_OK"),
    ("NativeFreshPlacementArenaSmoke", "NATIVE_FRESH_PLACEMENT_ARENA_OK checks=2086"),
    ("UniversalTreasureSmoke", "UNIVERSAL_TREASURE_SOURCE_FREE_OK checks=3602"),
    ("UiSmoke", "FRESH_NATIVE_DOCUMENT_UI_OK"),
    ("NativeId65NormalResourceSmoke", "NATIVE_ID65_NORMAL_RESOURCE_SMOKE_OK"),
    ("NativeId65NormalBodySmoke", "NATIVE_ID65_NORMAL_BODY_SMOKE_OK"),
    ("NativeId65StaticTerrainTextureSmoke", "NATIVE_ID65_STATIC_TERRAIN_TEXTURE_FREE_OK"),
    ("NativeId65FreshTerrainTextureSmoke", "NATIVE_ID65_FRESH_TERRAIN_TEXTURE_FREE_OK"),
    ("NativeId65TexturedBodySmoke", "NATIVE_ID65_TEXTURED_BODY_FREE_OK"),
    ("NativeId65TexturedDiscSmoke", "NATIVE_ID65_TEXTURED_DISC_FREE_OK"),
    ("NativeId65TexturedResearchSmoke", "NATIVE_ID65_TEXTURED_RESEARCH_BASELINE_FREE_OK"),
    ("NativeFreshSavedMaterialSmoke", "NATIVE_FRESH_SAVED_MATERIAL_FREE_OK"),
    ("NativeFreshSavedLevelResearchSmoke", "NATIVE_FRESH_SAVED_LEVEL_RESEARCH_FREE_OK"),
    ("NativeFreshSavedLevelPublicSmoke", "SAVED_LEVEL_PUBLIC_FREE_OK"),
    ("NativeId65FreshDiscSmoke", "NATIVE_ID65_FRESH_DISC_SMOKE_OK"),
    ("NativeId65FreshDiscStreamSmoke", "NATIVE_ID65_FRESH_DISC_STREAM_SMOKE_OK"),
    ("NativeId65FreshDiscResearchSmoke", "NATIVE_ID65_FRESH_DISC_RESEARCH_SMOKE_OK"),
    ("NativeId65FreshEditedDocumentResearchSmoke", "NATIVE_ID65_FRESH_EDITED_DOCUMENT_RESEARCH_SMOKE_OK"),
    ("NativeId65FreshDocumentResearchSmoke", "NATIVE_ID65_FRESH_DOCUMENT_RESEARCH_SMOKE_OK"),
    ("NativeId65FreshDocumentPublicationSmoke", "NATIVE_ID65_FRESH_DOCUMENT_PUBLICATION_SMOKE_OK"),
    ("NativeWizardPlacementSmoke", "NATIVE_WIZARD_PLACEMENT_SMOKE_OK"),
    ("NativeWizardResearchSmoke", "NATIVE_WIZARD_RESEARCH_SOURCE_FREE_OK"),
    ("NativeTwoWizardResearchSmoke", "NATIVE_TWO_WIZARD_RESEARCH_FREE_OK"),
    ("NativeResourceCompositionSmoke", "NATIVE_RESOURCE_COMPOSITION_SOURCE_FREE_OK"),
    ("NativeFreeFlightSmoke", "NATIVE_FREE_FLIGHT_SOURCE_FREE_OK"),
    ("NativeFreeFlightResearchSmoke", "NATIVE_FREE_FLIGHT_RESEARCH_SOURCE_FREE_OK"),
    ("FreeFlightSettingsSmoke", "FREE_FLIGHT_SETTINGS_SMOKE_OK"),
    ("NativeGreenWizardMoverSmoke", "NATIVE_GREEN_WIZARD_MOVER_SMOKE_OK"),
    ("NativeLevelSlotOwnershipSmoke", "NATIVE_LEVEL_SLOT_OWNERSHIP_SMOKE_OK"),
    ("NativeCollisionIndexSmoke", "NATIVE_COLLISION_INDEX_SMOKE_OK"),
    ("NativeRelocationMapSmoke", "NATIVE_RELOCATION_MAP_SMOKE_OK"),
    ("WadGrowthGapSmoke", "WAD_GROWTH_GAP_SMOKE_OK"),
    ("FixedTailPrivateRecordSmoke", "FIXED_TAIL_IMAGE_PROOF_CASES_OK"),
    ("Id65AuthoringMobyDependencyBundleCompilerSmoke", "NATIVE_SCENE_PROPERTIES_LINKER_SMOKE_OK"),
    ("Id65AuthoringRewardStagingRuntimeCandidatePublisherSmoke", "V3_FIXTURE_LOOKUP_SOURCE_FREE_OK"),
    ("CombinedExportPublicationSmoke", "COMBINED_EXPORT_PUBLICATION_SMOKE_OK"),
    ("DiagnosticsBundleSmoke", "DIAGNOSTICS_BUNDLE_SMOKE_OK"),
    ("UnusedLevel65MusicOwnershipClosureSmoke", "ID65_MUSIC_SELECTION_COMPILER_SMOKE_OK"),
    ("Id65AuthoringMusicBuildInputSmoke", "ID65_AUTHORING_MUSIC_BUILD_INPUT_SMOKE_OK"),
    ("Id65AuthoredCollisionMusicSmoke", "ID65_AUTHORED_COLLISION_MUSIC_SMOKE_OK"),
    ("StructuralCompositionSmoke", "STRUCTURAL_COMPOSITION_SMOKE_OK"),
    ("CrossLevelCandidateFingerprintSmoke", "CROSS_LEVEL_CANDIDATE_FINGERPRINT_SMOKE_OK"),
    ("TextureHistoryWorkspaceSmoke", "TEXTURE_HISTORY_WORKSPACE_SMOKE_OK"),
    ("FarLodTextureCompanionSmoke", "Far-LOD texture companion smoke passed."),
    ("TerrainRelocationStoreSmoke", "Native terrain texture relocation edit store smoke: PASSED"),
    ("PersistenceSmoke", "PASS: external project layout"),
    ("GteProjectionSmoke", "PS1 GTE RTPS/RTPT smoke passed."),
    ("NativeTerrainBaseProjectionSmoke", "Native terrain base-projection smoke passed."),
    ("UpdateSmoke", "PASS: whole-number and incremental prerelease discovery"),
    # Spyro Editor / Spyro Multi-Editor identity: names, folders, SPYRO_EDITOR_* overrides, per-product versions, the
    # guard that keeps each app out of the other's projects, and copying a Spyro Editor project in (temp folders only).
    ("ProductIdentitySmoke", "PRODUCT_IDENTITY_OK checks=89"),
    ("UniversalMobySmoke", "UNIVERSAL_MOBY_SOURCE_FREE_OK"),
    ("UniversalDependencySmoke", "UNIVERSAL_DEPENDENCY_CHECKS_OK"),
    ("UniversalSpawnProducerSmoke", "UNIVERSAL_SPAWN_PRODUCER_CHECKS_OK"),
    ("UniversalGemCollectionSmoke", "UNIVERSAL_GEM_ADAPTER_FREE_OK"),
    ("UniversalHighValueGemSmoke", "HIGH_VALUE_GEM_FREE_OK"),
    ("CrashBoxSmoke", "CRASH_BOX_FREE_OK"),
    ("UniversalDreamWeaversCannonSmoke", "UNIVERSAL_DREAMWEAVERS_CANNON_FREE_OK"),
    ("AuthoredFaceSidesSmoke", "AUTHORED_FACE_SIDES_OK"),
    ("CrashEnemySmoke", "CRASH_ENEMY_FREE_OK"),
    ("CrashLevelSmoke", "CRASH_LEVEL_FREE_OK checks=10"),
    ("RetailDynamicSlotsSmoke", "RETAIL_DYNAMIC_SLOTS_FREE_OK checks=462"),
    ("TerrainImageWriterSmoke", "TERRAIN_IMAGE_FREE_OK"),
    ("UniversalClassOwnershipSmoke", "UNIVERSAL_CLASS_OWNERSHIP_FREE_OK"),
    ("UniversalModelTailSmoke", "UNIVERSAL_MODEL_TAIL_FREE_OK"),
    ("UniversalParticleNoOpSmoke", "UNIVERSAL_PARTICLE_NOOP_SOURCE_FREE_OK"),
    ("UniversalPlayerDamageSmoke", "UNIVERSAL_PLAYER_DAMAGE_SMOKE_OK"),
    ("UniversalPlayerDamageWritesSmoke", "UNIVERSAL_PLAYER_DAMAGE_WRITES_OK"),
    ("UniversalRowRemovalSmoke", "UNIVERSAL_ROW_REMOVAL_CHECKS_OK"),
    ("UniversalCapacityPlanSmoke", "UNIVERSAL_CAPACITY_PLAN_OK"),
    ("UniversalIdentitySmoke", "UNIVERSAL_IDENTITY_OK"),
    ("AddedMobyEditRoundTripSmoke", "ADDED_MOBY_FULL_RETAIL_SAVE_REOPEN_REGRESSION_OK"),
    ("NativeMobySaveMapSmoke", "NATIVE_MOBY_SAVE_MAP_SOURCE_FREE_OK"),
    ("UniversalJumpModelOwnershipSmoke", "UNIVERSAL_JUMP_MODEL_FREE_OK"),
    ("NativePortalRouteRuntimeSmoke", "NATIVE_PORTAL_ROUTE_FREE_OK"),
    ("StartBlankSmoke", "START_BLANK_SOURCE_FREE_OK checks=38"),
    # Start Blank's start-ups in the game's short places (no disc): a level made anew after the two spare slots are taken
    # gets its own short start-up, read by the game's binding reader as nine callbacks (five its own, four shared with the
    # first copy), its own setters changed by its composition, the shared ones refused, a changed or orphaned tail refused.
    ("NativeClearedRetailBindingSmoke", "NATIVE_CLEARED_RETAIL_BINDING_SMOKE_OK 1 source-free checks"),
    ("NativeClearedTitleDemosSmoke", "NATIVE_CLEARED_TITLE_DEMOS_SMOKE_OK"),
    ("NativeAuthoredAggregateOwnershipSmoke", "NATIVE_AUTHORED_AGGREGATE_OWNERSHIP_CHECKS_OK checks=32"),
    ("NativeClearedLevelCompositionSmoke", "NATIVE_CLEARED_LEVEL_COMPOSITION_CHECKS_OK checks="),
    # Year of the Dragon level importer on a synthetic level: decoder, face rules, ground kinds, merging, sectors, start.
    ("YearOfTheDragonImportSmoke", "YOTD_IMPORT_FREE_OK checks=48"),
    # Spyro 2: Ripto's Rage! reader on a synthetic level entry: textures, sectors, ground kinds, collision, sky, start,
    # objects, model registrations, the view-only scene (Create BIN refuses it), the level list and the class catalog.
    ("Spyro2LevelSmoke", "SPYRO2_LEVEL_FREE_OK checks=47"),
    # Spyro 2 Look and Game tabs (Core), no disc: level names (the game's font and widths, the two string pools, the
    # table), songs (the song table, the level bytes), skies (decoder, panorama, a level's sky replaced with its later
    # files and model registrations moved), Spyro's colours (parts of his 24 palettes), the edits file and its refusals.
    ("Spyro2LookSmoke", "SPYRO2_LOOK_FREE_OK checks=133"),
    # Spyro 2 ground on a synthetic level (no disc): the terrain codec byte for byte, the view map (faces, corners, seams),
    # moves (collision and far meshes follow, sectors re-packed, triangles cut and re-filed), paints, water and kinds,
    # brushes, the edits file, refusals, the level writer with ground and objects.
    ("Spyro2TerrainSmoke", "SPYRO2_TERRAIN_FREE_OK checks=113"),
    # Spyro 2 objects from other levels on synthetic overlays and levels (no disc): the class switches read, a class's
    # code followed, the brought code run on a test CPU (each class to its own code once, jump tables, the spawn wrapper,
    # two source levels chained), model faces, texture room, sounds, the edits file, a whole bring loaded as the game would.
    ("Spyro2ObjectSmoke", "SPYRO2_OBJECTS_FREE_OK checks=132"),
    # New Level from Spyro 2 (a Spyro 2 level's ground as a Spyro the Dragon level) on synthetic Spyro 2 levels (no disc):
    # names, ground kinds, moving ranges, a whole import (Spyro 2's collision: drawn-only faces, undrawn walls and their
    # winding, a flat half of a quad; water, lava, deadly sinking ground; start where Spyro 2 starts), a trench start with
    # a landing pad, halves, refusals.
    ("Spyro2LevelImportSmoke", "SPYRO2_IMPORT_FREE_OK checks=51"),
    # Spyro 2 whole ground from a scene (no disc): the drawing tree built and walked as the game walks it, a floor, wall,
    # ramp and liquids compiled into a synthetic level within the game's limits (distant meshes in the header's byte,
    # face numbers, collision with z bit 15, kinds by the swimming rule), objects kept, moved and parked, the write
    # (sector animations stopped, later sub-files moved), the edits file, refusals; what stopped five levels as they
    # started: a new ground lists none of the level's moving sectors (and an old ground's list is taken out when written),
    # its collision an empty list of moving triangles where the level has one, and the executable's fall height of a
    # level given a new ground is lowered under its lowest point.
    ("Spyro2CompilerSmoke", "SPYRO2_COMPILER_FREE_OK checks=187"),
    # Spyro 2 objects in Spyro the Dragon levels on made-up models (no disc): the static-model reader (vertex packing,
    # corners, colours, textures, lit faces), the picture sheet (pictures and palettes beside the donor's own), the
    # converter over a made-up donor (its animations, frame counts, speeds, sounds and collision; frames shared), the gem's
    # shine model in the game's own simple-model grammar, the kinds table, the catalogue and its refusals.
    ("Spyro2IntoSpyro1Smoke", "SPYRO2_INTO1_FREE_OK checks=174"),
    # See-through faces (water, glass, glows of levels from Spyro 2 and Year of the Dragon), no disc: the scene's SeeThrough
    # (JSON, refusals, saves), the compiled see-through bit and order, the texture slot's blend, the pictures' palettes
    # (never drawn, blended, solid; distance rows), the importers' see-through textures and merging, and levels without
    # see-through faces pinned byte for byte to the code before them.
    ("SeeThroughSmoke", "SEE_THROUGH_FREE_OK checks=61"),
    # Spyro 2 orbs and Year of the Dragon eggs as Spyro the Dragon collectibles (no disc): kinds, classes and catalogue
    # entries; their update (collected bit, the egg counted with the game's own six words so a spare place can take it);
    # the inventory's column with both kinds (gold models, the kind shown turning, found/placed per level and for the whole
    # game: select and counter run on a test CPU); the kinds ledger (100% with any mix, bonus kinds above); the end goal
    # (doorway to Gnasty's Loot: whole-game total or percentage) written, read back and saved; totals read from a game;
    # every place Random Game can remake (each start-up form, with and without signs): an orb and an egg collected through
    # the level's save map are counted by the column after swimming, Return Home's route and Spyro's look take over the
    # level's update (the map's head kept in front; without it the column counts none: the Lofty Castle fault, 2026-11-22).
    ("ObjectivesSmoke", "OBJECTIVES_FREE_OK checks=12091"),
    # Spyro the Dragon objects in Spyro 2 on synthetic models and levels (no disc): Spyro 1 models read (deltas, quads,
    # textures, a gem's still model), Spyro 2 models written and read back by the game's decoder, palette stacks, the
    # edits file, a gem, a chest and a prop converted into a synthetic level, the host code run on a test CPU under the
    # new classes (own-class tests renamed, chained after objects from other Spyro 2 levels), refusals.
    ("Spyro2FromSpyro1Smoke", "SPYRO2_FROM_SPYRO1_FREE_OK checks=139"),
    # Spyro 2 as the objectives' host (no disc): Spyro the Dragon's dragons and Year of the Dragon's eggs as Spyro 2
    # collectibles: kinds and classes, the level percentage rule (core kinds exactly 100, at least 1 once anything is
    # found), the executable's code and table written into a release-like executable and read back, refusals; the code
    # run on a test CPU with load and branch delays: counting by level and for the whole game, the Guidebook percentage
    # (the game's own with the objectives counted in, put back after), the rows on the level page and the world page, and
    # the per-frame pass (touch box, collected bit, hidden when collected, sparkles, sound, eggs turning, registers kept),
    # the routine each level's overlay carries (copies the program into place, then on as the update went), texture gaps.
    ("Spyro2ObjectivesSmoke", "SPYRO2_OBJECTIVES_FREE_OK checks=2720"),
    # The fly-in like Spyro the Dragon's in Spyro 2 levels (Spyro2FlyIn; no disc): which levels are offered (ordinary
    # levels only) with words for the others, the switch kept in the project's edits, the update's return sent through
    # the program's routine (whole sectors, chained either way with the objectives' program, both still read back), and
    # the program run on a test CPU: Spyro glides in from behind and above onto the start, the title in the game's
    # lettering, the chest ahead, only the gems found fly into it (each game's with its own model), the count, the gem's
    # sound, everything hidden again; ✕ (fresh, not held) skips; a pause or talk ends it with Spyro on the start; nothing
    # while the level loads or another level's object list is in place.
    ("FlyInSmoke", "FLYIN_FREE_OK checks=131"),
    # Spyro 2 Random objects on a made-up level (no disc): the floor model (walk, jumps onto ledges, glides, walls, water,
    # openness, kinds of place, doorways), creatures' homes and paths in their own data (never small numbers: Crystal
    # Glacier's green bug's object numbers), a whole arrangement (what moves,
    # what stays, where, the gem total, options, seed), the edits it writes and the writer moving a creature's path with it;
    # with both games, Spyro the Dragon's creatures in Spyro 2's groups and a share of the treasure groups its gems and
    # chests holding the same gems (the level still adds up), taken out again by the next arrangement; on a new ground
    # (Random Level Here) everything placed afresh, enemies off the start, Spyro 2's shares along the walk.
    ("Spyro2ScatterSmoke", "SPYRO2_SCATTER_FREE_OK checks=284"),
    # Rebuilt retail slots: the kill height is lowered under the level's lowest face (never raised, never under 64), only
    # in the slot's own word; Start Blank survives in every slot (source-free; --source checks the real table and consumers).
    ("NativeKillHeightSmoke", "NATIVE_KILL_HEIGHT_SOURCE_FREE_OK checks=308"),
    # The frame's draw buffer: the terrain model (a wall seen from chosen cameras, the game's camera matrix), the compile's
    # draw plan (a floor too heavy far away is given simpler distant meshes and a shorter texture distance; terrain over
    # the limit even so is refused) and the runtime guard's stubs run on a test CPU (limit, near distance, retail levels
    # untouched) and its refusals.
    ("DrawLoadSmoke", "DRAW_LOAD_FREE_OK checks=37"),
    # Emulator only (8 MB RAM): the scene-placement check's words and both loader hooks on a test CPU (2 MB mirror and
    # 8 MB), install refusals and recognition of its own patch, the split budget (the 2 MB arithmetic equal to the old
    # checks), the export scope and its sentence, the project setting, and the scene-address features refusing 8 MB.
    ("ExtendedRamSmoke", "EXTENDED_RAM_FREE_OK checks=94"),
    # The level window (world 7, ids 70-74): the shared executable-cave registry has no overlaps; the window's patch on a
    # synthetic executable (hooks, records, inventory, save layout, names), re-install and refusals; its routines run on
    # a test CPU (record swap, save, Load Game, New Game, names, doorway arrival, card offsets, page 7); the card menu.
    ("LevelWindowSmoke", "LEVEL_WINDOW_FREE_OK checks=95"),
    # Ground kinds an original level never had (Tile Type… and the Ground card in Artisans, Stone Hill…): each of the
    # eight kinds every level can use is appended from its canonical record to a table that lacks it and reparses on the
    # assigned triangles; a saved donor resolves only when the donor still holds that exact record; portals and
    # level-linked kinds never travel; the saved edit keeps its donor (the default mode adds all 35 levels x 8 kinds).
    ("SurfaceLayoutSmoke", "SURFACE_LAYOUT_FREE_OK checks=117"),
    # Sky models (OBJ and FBX readers) on fixtures the smoke writes itself: OBJ/MTL (fans, negative indices, map_Kd
    # options and paths, Kd, vertex colours, missing files noted); binary FBX 7400/7500 with zlib and raw arrays and
    # ASCII FBX (transforms and parents, UVs flipped to top-row V, embedded and on-disk textures, up axes); broken,
    # truncated and too-large files refused.
    ("SkyModelSmoke", "SKY_MODEL_OK checks=59"),
    # Panoramas and sky models become native skies within the game's limits, facing the right way (not mirrored).
    ("SkyImportSmoke", "SKY_IMPORT_FREE_OK checks=106"),
    # Doorways (Terrain > Doorways): the six shapes are openings the game can draw (<= 10 points, convex, anticlockwise),
    # their frames are whole-unit faces around them, shaped records hold the shape's opening before the original's sky
    # header and sky, an original doorway's record is written exactly as before, scene editing keeps frames with their
    # doorways, old scenes keep their fingerprint, the new world's doorways are refused by Create BIN in plain words.
    ("DoorwaySmoke", "DOORWAY_FREE_OK checks=548"),
    # The New World's doorway in one of the game's own homeworlds (NativeWorldEntrance): its sky (whole, the part near
    # the horizon within a size, one colour), the ground-kind, view-group and collision writers (entry triangles after
    # the flagged ones, the rest renumbered, every cell kept), the frame as one added sector, the way back's facts, the
    # saved placement (world-entrance.json) and refusals; Fix It For Me's search for what stops Create BIN (in halves, a few
    # Create BINs, not one part after another past an hour) and a built level's refusal naming that level (2026-11-29).
    ("WorldEntranceSmoke", "WORLD_ENTRANCE_FREE_OK checks=81"),
    # The balloonists' route with the project's new world on it (NativeBalloonTravel): the route and its refusals, a
    # balloonist's lines for every price, his decision code written for every place and run instruction by instruction
    # (a small MIPS interpreter) for every state of the game: the page he opens with, the byte he sets, what he leaves alone.
    # How players reach the world: balloon only unless a doorway is chosen (a world saved before reads so), the
    # sentence every window says, the world named after its homeworld, Create BIN's way-in refusals and their repairs,
    # and where a balloonist is stood (open floor near the start, clear of water, doorways, objects and roofs); every
    # balloonist is a balloonist, and Create BIN refuses (with Fix It's repair) a homeworld a balloon lands in that has no
    # balloon, or a balloonist standing without his.
    ("BalloonTravelSmoke", "BALLOON_TRAVEL_FREE_OK checks=2981"),
    # Random levels (no disc): every style, size and look made and compiled as Create BIN compiles it, reachability, the
    # game's limits, determinism, variety, doorways, the games' own scenery; both games' looks (made-up Spyro 2
    # measurements carried in spare texture slots or standing in, brought in on the Spyro 2 tab with their sky, mixes) and
    # levels made without them pinned to their fingerprints from before; swimming (lakes, the swimmable sea); Spyro 2's
    # kinds of level (lagoon, coast, temple town, badlands) against the shares measured in Spyro 2's levels; Random
    # objects against Insomniac's own levels (gem trails and lines, little by the start, the far end rewarded, dragons
    # from the middle on, the way out coming round towards the start but never right by it, every reward reached); the games' own buildings, trees
    # and rocks from all three games, few made shapes, nothing on paths or inside buildings; side branches off the way
    # (nooks up side paths, alcoves, perches: dead ends of the plan, apart, reached and left again, rewarded; a level with
    # none asked for is the level it was, fingerprint for fingerprint) and the games' own arches round a homeworld's
    # doorways (the opening that fits inside, no made frame; made frames and bridges counted); matching textures (the
    # texture coherence measure, mixes only where the rock matches, the look's family of pieces, three levels at most, a
    # clashing piece painted with the level's own textures) and levels without paths (each kind's measured route shares,
    # no trodden faces, plazas and gem lines, every floor still reached; anything goes and always are the old levels).
    # Supercharge tracks (2026-11-22, SuperchargeCases): the measured rules, levels asked for without one as they were,
    # every kind's track downhill, long enough, walked to and back, the metal chest at its foot and the way down clear.
    # Random levels read as the games' own (2026-11-28, TrueSpyroCases): the land between parts low enough to see over
    # and never to jump on, the edge low only where no jump and glide carries Spyro over it (Spyro the Dragon only),
    # cliffs, caves and doorways' banks as before, farther sight, the start at the first room's edge with nothing
    # planted in its view, trees and rocks in clumps, the same level from the same seed, every floor reached.
    # Every texture does its own job (2026-11-29, TextureRoleCases): the role table (the eyes, emblems, windows and trims
    # seen on random hills are one-purpose), measured looks take only textures for each job, a look's texture not for
    # its job gives way, no terrain face of any Spyro the Dragon look or made-up look drawn with a texture not for its
    # job (the old code drew hundreds), another game's level matching each face with its own texture for the job (the
    # old code matched thousands of every look's faces with its eye, window, trim or roof).
    # (Its parts, RANDOM_LEVEL_PARTS, are the other sections: a run without --part makes them all in one go,
    # RANDOM_LEVEL_SMOKE_OK with the sum of the parts' checks.)
    ("RandomLevelSmoke", "RANDOM_LEVEL_PART_OK part=levels checks=783"),
    # Random Game (Create › Random Game…, no disc): the game's places and what each holds (80 dragons, 12 eggs, 12,000
    # treasure and Gnasty's Loot's 2,000), the places that always stay and why, one seed a place (the same game from the
    # same seed; a place's level the same whoever else is chosen; one made again another way alone), the game's choices
    # in every level, each kind's whole-game total (100% exactly, 120 with Gnasty's Loot), orbs and Year of the Dragon
    # eggs spread and capped, the record file, Spyro 2 as the host's seeds, and a few places' levels made twice; every
    # ordinary level made anew (the short start-up places too: 17 by default, 29 with everything that can be).
    ("RandomGameSmoke", "RANDOM_GAME_FREE_OK checks=389"),
    # Progression maps and the checker (Spyro.Editor.Core/Logic, no disc): every need of the format, its words and its
    # JSON both ways, spheres, Moneybags' prices (paid when stuck, gems in hand against gems found), goals, blocks, a
    # deliberately broken random-level plan caught and a working one kept, a homeworld made anew; the shipped maps (Spyro
    # the Dragon, Spyro 2) without problems, the original games finishable to 100%, their gates as the games ask them.
    ("LogicSmoke", "LOGIC_FREE_OK checks=300"),
    # Power-ups and power shrines (Spyro.Editor.Core/Powers, no disc): what each game can do, shrine requirement sets in
    # words and for the checker, Spyro 2's power-up gate settings and Create BIN's numbering of sets, the refusals, the
    # shrine program run instruction by instruction (dark below its set, given at it, powers kept for good), the overlay
    # routine, the checker with shrines, power-ups and metal boxes (only superflame opens them) on Spyro 2's map.
    ("PowersSmoke", "POWERS_FREE_OK checks=189"),
    # Supercharge ground in built levels and in the game's own levels (Tile Type…): which scenes and saved terrain edits
    # need Spyro's supercharge animations 25 and 45, the texture rectangles a face table draws from (every command shape,
    # merged rows and palettes, refusals), the plain refusals (--source compiles a New Level and a rebuilt Tree Tops with
    # and without supercharge ground and tampers with them, gives every original level the records or refuses it, and
    # runs Create BIN's object stage on Artisans and Dark Passage).
    ("SuperchargeSmoke", "SUPERCHARGE_FREE_OK checks=77"),
    ("HoverSmoke", "HOVER_FREE_OK checks=90"),
    # Swimming for levels made for Spyro 2 or Year of the Dragon (NativeSwimming): the swim-water kind, which levels swim,
    # the swim floors Create BIN compiles (off: the water that costs a life, byte for byte), the importer's marking, the
    # controller's code (his stroke and glide through his animation fields, never the game's tables; the camera's pitch,
    # the heading, the jump's lift); --source adds it to every ground level of the USA game (only two binding words change each).
    # Spyro 2's swims on Spyro's own body (NativeSwimAnimations): his frames written and read as the game reads them, Spyro 2's
    # moves carried onto another body, the five free ids, the controller choosing a swim and its late part playing it; --source
    # writes his 22 own animations anew, merges a stream of five into a level that swims and leaves the game's own levels alone.
    ("SwimmingSmoke", "SWIM_FREE_OK checks=672"),
    # New Game starting outside Artisans marks Artisans visited as a level is entered, so Load Game lists its saves.
    ("NewGameVisitSmoke", "NEW_GAME_VISIT_FREE_OK checks=45"),
    # Spyro's look (Spyro 2's Spyro in Spyro's place, his moves in step with Spyro's): the setting, the refusals, the
    # executable's routine, the moves and each level's plan, a level's code; Hunter in all three games (his choice, the bow's
    # program, his arrow, its sound; --hunter-sequels YOTD SPYRO2 by hand: every level of both sequels), and Ripto the same way (his lightning, his orbs, the strong hits; --ripto SPYRO2 and --ripto-sequels YOTD SPYRO2 by hand); --source hooks the USA game's renderer and adds the look to Dark Hollow (Twilight Harbor refused).
    ("SpyroLookSmoke", "SPYRO_LOOK_FREE_OK checks=192"),
    # Spyro's colours (Game Settings): the saved colours, the recolour (parts, shading, transparency, the mouth) and Create
    # BIN's scope; --source recolours the USA game's WAD: 35 levels, the title screen and 3 cutscenes change only in
    # Spyro's palettes, other objects' copies stay, applying again changes nothing, the whole-WAD form matches.
    ("SpyroColoursSmoke", "SPYRO_COLOURS_FREE_OK checks=43"),
    # Egg thieves (2.3): the game's egg totals follow the thieves a game holds (the table per level, the inventory's
    # row, the completion percentage run instruction by instruction for 0-60 eggs, the doorway to Gnasty's Loot, eggs of
    # later worlds counted in a spare place); a thief's run judged as the game runs it (made-up ground: steps, drops,
    # gaps, walls, bridges, points' heights not judged, the game's own steps kept).
    ("EggThiefSmoke", "EGG_THIEF_FREE_OK checks=644"),
    # Dragons in a new world (2.6): the game's dragon totals follow the dragons its levels hold (the table per level,
    # the completion percentage run instruction by instruction for 60-99 dragons, also after the egg thieves' and the
    # dragonfly eggs' routines, the doorway to Gnasty's Loot in both its forms, the limits), on made-up levels.
    ("WorldDragonsSmoke", "WORLD_DRAGONS_FREE_OK checks=494"),
)
# Some source-aware executables expose an explicitly isolated source-free mode.
# Never execute their fixture/materializer path as part of the default gate.
RANDOM_LEVEL_PARTS = (  # section, checks; the longest first
    ("levels", 783),
    ("supercharge", 325),
    ("paths", 201),
    ("variety", 168),
    ("grounding", 50),
    ("branches", 133),  # with them the doorways' looks and platforms, and the objects set out in pieces (DoorwayStyle-, DoorCourt-, SetPieceCases)
    ("kinds", 58),  # with them the level's outer edge (RimCases): no way out over it
    ("texture-roles", 26),
    ("textures-paths", 129),
    ("true-levels", 29),
    ("feel", 107),
    ("insomniac", 69),
    ("swim", 105),
    ("cross-game", 58),
    ("liquids", 24),
    ("three-games", 81),
    ("scenery", 58),
    ("yotd-looks", 22),
    ("paint", 51),
    ("places", 47),  # real places: cut, stored, joined, shared over a Random Game; None = the level as it always was
)
CASE_ARGUMENTS = {
    "RandomLevelSmoke": ["--part", "levels"],
    # This exact mode dispatches before workspace/cache/source initialization.
    # Do not invoke the broad, source-aware UI fixture as a default regression.
    "UiSmoke": ["--fresh-native-document-only"],
    "FixedTailPrivateRecordSmoke": ["--source-free-image-proof"],
    "Id65AuthoringMobyDependencyBundleCompilerSmoke": ["--source-free-properties-linker"],
    # Bind the compiled fixture only. Never invoke the legacy publisher's
    # default mode, which constructs fixtures and mutates retained inputs.
    "Id65AuthoringRewardStagingRuntimeCandidatePublisherSmoke": ["--source-free-fixture-lookup"],
    "UnusedLevel65MusicOwnershipClosureSmoke": ["--source-free-music-selection"],
    "YearOfTheDragonImportSmoke": ["--source-free"],
    "Spyro2LevelSmoke": ["--source-free"],
    "Spyro2LookSmoke": ["--source-free"],
    "Spyro2TerrainSmoke": ["--source-free"],
    "Spyro2ObjectSmoke": ["--source-free"],
    "Spyro2LevelImportSmoke": ["--source-free"],
    "Spyro2CompilerSmoke": ["--source-free"],
    "Spyro2IntoSpyro1Smoke": ["--source-free"],
    "ObjectivesSmoke": ["--source-free"],
    "Spyro2FromSpyro1Smoke": ["--source-free"],
    "Spyro2ObjectivesSmoke": ["--source-free"],
    "FlyInSmoke": ["--source-free"],
    "Spyro2ScatterSmoke": ["--source-free"],
    "SurfaceLayoutSmoke": ["--source-free"],
}
# Additional modes retain their own arguments/markers without replacing the
# established mode of the same executable. Project builds remain deduplicated.
ADDITIONAL_CORE_CASES = (
    ("UiSmoke", "DRAGON_COLOUR_UI_OK checks=", ["--dragon-colour-ui"]),
    ("UiSmoke", "EDITOR_NAVIGATION_UI_OK checks=", ["--editor-navigation-ui-only"]),
    # The Spyro 2 tab with a made-up Spyro 2 game (no disc): layout, levels, markers, Selected, search, shortcuts; the
    # ground drawn in one batch, a cached object picture in the view/list/Selected box, refusals in a window with the
    # nearest level offered, no disc-less object-library read; both games in the random windows (Random Level, Random
    # objects, Random Level Here, Random Objects); Random Level Here is Spyro the Dragon's Random Level window in the
    # Spyro 2 level's place (every choice, greyed-out ones with why, its objects and fill, its map and summary); a kind with no model gets a symbol.
    ("UiSmoke", "SPYRO2_TAB_UI_OK checks=105", ["--spyro2-tab-ui"]),
    # Dragons and Year of the Dragon eggs on the Spyro 2 tab with a made-up game (no disc): a project's objectives listed by
    # name (apart from a talking statue), counted for the level and the whole game, Add Object's Collectibles › Objectives
    # refusing each with the disc it needs, nothing added, Take Away and the saved project.
    ("UiSmoke", "SPYRO2_OBJECTIVES_UI_OK checks=13", ["--spyro2-objectives-ui"]),
    # The Spyro 2 tab's fly-in switch with a made-up game (no disc): on the Look card, off unless chosen, its words and tip,
    # saved in and taken out of the project, greyed out with why in a homeworld; the windows' answers give it only to the
    # levels that can have it.
    ("UiSmoke", "SPYRO2_FLYIN_UI_OK checks=10", ["--spyro2-flyin-ui"]),
    # Power-ups and power shrines on the Spyro 2 tab (made-up game, no disc): the power-ups list with its refusals and notes,
    # no disc refused, a saved project's gates and shrines kept.
    ("UiSmoke", "POWERS_UI_OK checks=19", ["--powers-ui"]),
    # Create › Extra Homeworld… on the Spyro 2 and Year of the Dragon tabs (no disc): the window with the game's homeworlds,
    # doorways and levels, a refusal greying OK, the plan saved in each game's edits file, Random Game's Extra homeworld box.
    ("UiSmoke", "EXTRA_HOMEWORLD_UI_OK checks=25", ["--extra-homeworld-ui"]),
    # The Year of the Dragon tab with a made-up game (no disc): three game tabs, its panel in the shared shell with
    # Save, Add Object, Undo and Create BIN waiting for a disc, homeworlds with their levels and sub-areas, a level and a
    # sub-area opened, markers, Objects list and Selected box, Delete and Cmd+Z, a cached object picture and a symbol,
    # Links' areas, search, shortcuts kept to the shown game, a level that can't be read said in a window, the other tabs untouched.
    ("UiSmoke", "YOTD_TAB_UI_OK checks=57", ["--yotd-tab-ui"]),
    # Editing on the Year of the Dragon tab with a made-up game (no disc): drag (Cmd+S saves to _local/yotd), turn,
    # Delete/Put Back, copies, gem values and the level's gem line, Spyro's start, Add Object (one kind refused in a
    # window), a copy past the memory taken back, Undo, a sub-area's own edits, Create BIN stopped by unbalanced gems and
    # made when balanced, the edits read back when the editor opens again.
    ("UiSmoke", "YOTD_EDIT_UI_OK checks=30", ["--yotd-edit-ui"]),
    # Songs and skies of the other games with a made-up Year of the Dragon game (no disc): Look › Music on the Year of the
    # Dragon tab (all three games under headings, a Spyro the Dragon and a Spyro 2 song kept, Undo, one of its own, greyed
    # songs with why: no disc, no song place left), Look › Sky (a Spyro 2 sky, another Year of the Dragon level's, shown in
    # the view and by a sub-area), Create BIN given the other discs; the Spyro 2 tab's sky list with Year of the Dragon's.
    ("UiSmoke", "SONGS_SKIES_UI_OK checks=25", ["--songs-skies-ui"]),
    # Brand-new songs: Look > Music > Make a new song on the three tabs with made-up games, a player that makes no sound and
    # made-up recordings (no disc): Another One, The One Before, the songs heard so far, a WAV file, used, put back, refusals.
    ("UiSmoke", "NEW_SONGS_UI_OK checks=39", ["--new-songs-ui"]),
    # Metal chests in Add Object (no disc): refused in plain words where the level has no supercharge ground, taken where
    # it has some; called a metal chest, with the chest's picture.
    ("UiSmoke", "SUPERCHARGE_UI_OK checks=5", ["--supercharge-ui"]),
    # Objects of Spyro the Dragon and Spyro 2 on the Year of the Dragon tab with a made-up game (no disc): Add Object brings
    # a Spyro the Dragon gem and a Spyro 2 pot (named after their game, counted in the gem line), drag, turn, gem value, Add a
    # Copy, Take Away, a kind with no donor refused in a window, memory taken back, Undo, a sub-area refusing, read back.
    ("UiSmoke", "YOTD_FOREIGN_UI_OK checks=16", ["--yotd-foreign-ui"]),
    # Spyro the Dragon's dragons and Spyro 2's orbs on the Year of the Dragon tab with a made-up game (no disc): Add Object brings
    # them (collectibles, no gems), the status line says what the game holds, drag, Undo, a sub-area refusing, read back.
    ("UiSmoke", "YOTD_OBJECTIVES_UI_OK checks=13", ["--yotd-objectives-ui"]),
    # Create > Random Level Here on the Year of the Dragon tab with a made-up game (no disc): the Create menu and its refusals
    # in a window, the shared Random Level window in a Year of the Dragon level's place (every choice by the same name, what
    # Year of the Dragon can't do yet greyed out with why, swimming only where the level swims), the options it makes, Put Back.
    ("UiSmoke", "YOTD_RANDOM_UI_OK checks=23", ["--yotd-random-ui"]),
    # Create > Random Objects... and Random Game... on the Year of the Dragon tab with a made-up game (no disc): the Create
    # menu, both refusing without the disc, the Random Game window (the hosts' choices by name, the 16 ordinary levels ticked
    # saying what each gets, the others greyed with why, what isn't randomized, the other games' objects/songs/skies needing
    # their discs, what Make Game and Make It Again ask for), the Random Objects window, Random Level Here's all three games.
    ("UiSmoke", "YOTD_RANDOM_GAME_UI_OK checks=42", ["--yotd-random-game-ui"]),
    # The three game tabs are one shell (MainWindow.GameShell.cs), made-up Spyro 2 and Year of the Dragon games (no disc):
    # the same top bar (the game's name over LEVEL EDITOR, Find any command and its Cmd+K, Create, Save, Create BIN, the
    # export check's badge, the menu), Edit Map | Game Camera in one frame, Your game's frame and folding worlds, the large
    # level name, the Selected box, the five tabs, the status line's Details and the same column widths in every game;
    # each game's commands, levels and objects found by name; what Spyro 2 and Year of the Dragon can't do yet greyed with
    # why; their features in Spyro the Dragon's cards; the badge checking the game as Create BIN would.
    ("UiSmoke", "UNIFIED_SHELL_UI_OK checks=113", ["--unified-shell-ui"]),
    # Create and the menu are one list on the three game tabs (MainWindow.ShellMenus.cs), made-up Spyro 2 and Year of the
    # Dragon games (no disc): the same entries in the same order with the same words, each game greying only what it
    # cannot do (saying why), Random Game... fourth on every tab and a Random Game card on Spyro the Dragon's Game tab; the
    # entries Spyro 2 and Year of the Dragon gained (Random Homeworld, Start Blank, Fill In, Restore Before Clear, Left Out
    # of the Game, New Level from Spyro the Dragon) run and say what they need; the blank ground; levels left out.
    ("UiSmoke", "MENUS_UNIFIED_UI_OK checks=49", ["--menus-unified-ui"]),
    # Dark Mode in the menu of every tab (Appearance.cs), made-up games (no disc): the open window turns dark and back to the
    # brushes it had, every text on every tab reads well on what it stands on, colour samples keep their colour, a window opened
    # or a card put away meanwhile follows, the choice is remembered, a damaged one means light.
    ("UiSmoke", "DARK_MODE_UI_OK checks=29", ["--dark-mode-ui"]),
    # The owner's crash of 2026-11-24 and what came with its fix (no disc: a made-up Year of the Dragon game): background
    # work that fails is logged and said in one plain-words window and the editor keeps running (a task nobody waits for,
    # a second one, a cancelled one saying nothing, a step on the window's thread, a button's async handler, a guarded step);
    # names with a title's full stop ("Sgt. Byrd's Base") kept whole; every tab offers the other two games' objects (21 and
    # 25 on Spyro the Dragon's, 82 and 20 on Spyro 2's, 69 and 16 on Year of the Dragon's, its Add Object window listing
    # them); a list that fails to read says so instead of "Reading…" for ever.
    ("UiSmoke", "OBJECTS_EVERYWHERE_UI_OK checks=19", ["--objects-everywhere-ui"]),
    # The Year of the Dragon tab's reader on a synthetic level entry (no disc): the release's 75 areas and who plays each
    # level, a main area and a sub-area (their own sectors, collision, models and objects; the level's textures, kinds
    # and sky), a sector below height 0, the view-only scene, class names, an object's picture from a static model.
    ("YearOfTheDragonImportSmoke", "YOTD_AREAS_FREE_OK checks=33", ["--areas-free"]),
    # Year of the Dragon write side on a synthetic level (no disc): the edits file, object files (15 blocks, fix-ups, own
    # data) rebuilt byte for byte, moves, turns, gem values, removals, the start, copies from this area, another area and
    # another level, the refusals (model, level code, eggs, 255 objects, memory), the entry re-laid out, memory room, Add Object.
    ("YearOfTheDragonImportSmoke", "YOTD_WRITE_FREE_OK checks=56", ["--write-free"]),
    # Songs and skies of the other games (no disc): Year of the Dragon's song places (entries its code plays kept, shared songs,
    # the Sparx levels' song), interleave positions and channels, the 74-minute CD-R limit, the executable's music tables
    # written after the checksummed code; a level's sky replaced in its ground file (entry re-laid out, areas still read);
    # Spyro 2's look edits taking a Year of the Dragon sky; the edits files.
    ("YearOfTheDragonImportSmoke", "YOTD_SONGS_SKIES_FREE_OK checks=83", ["--songs-skies-free"]),
    # Brand-new songs (no disc): the composer (the same number the same song, every mood's parts, nothing of a source song played
    # over, notes that agree; Speedway 4142 and Ice 4116, 4117 and 4120 note for note and sample for sample), the sound from
    # made-up recordings, the three games' song places.
    ("YearOfTheDragonImportSmoke", "NEW_SONGS_FREE_OK checks=145", ["--new-songs-free"]),
    # Objects of Spyro the Dragon and Spyro 2 in Year of the Dragon (no disc): the kinds offered and refused, the free
    # classes, the edits file's "foreign" list, the record patch and the writer's patched copies (class, home, no model
    # check), the overlay's XORed class table, the plain-colour fallback, the frame radius in eighths.
    ("YearOfTheDragonImportSmoke", "YOTD_FOREIGN_FREE_OK checks=110", ["--foreign-free"]),
    # Spyro the Dragon's dragons and Spyro 2's orbs as Year of the Dragon collectibles (no disc): the kinds and edits, the
    # program at the end of a level's overlay (whole sectors, class table, table read back), the Atlas's seven hooks and
    # trampolines, and the program run on a test CPU: collecting (bit, sparkles, sound, put away; touch box edges), the level and
    # contents percentages against the editor's formula (117% release, exactly 100%, never 100% with one missing), the Atlas's
    # lines (one or two, gold when all found, below the epilogue hint), and the game's own behaviour without the program.
    ("YearOfTheDragonImportSmoke", "YOTD_OBJECTIVES_FREE_OK checks=1208", ["--objectives-free"]),
    # Random levels hosted in Year of the Dragon on a synthetic level (no disc): the ground file split and rebuilt, the
    # refusals, liquids and swimming pieces, a scene compiled (sectors, collision, kinds, fall height, open start), the main
    # area's objects placed afresh, the entry written (sub-areas and models kept), the edits file, limits, read-only discs.
    ("YearOfTheDragonImportSmoke", "YOTD_RANDOM_FREE_OK checks=133", ["--random-free"]),
    # Year of the Dragon as a Random Game host and Random objects (no disc): the levels made anew and what each gets, the seeds,
    # the record file; objects re-laid over a level's own ground; the other games' kinds swapped in keeping the gems (and never
    # the eggs), taken back, fewer roles when the level has no room; songs and skies within the game's limits; a copied
    # creature taking its home along.
    ("YearOfTheDragonImportSmoke", "YOTD_RANDOM_GAME_FREE_OK checks=89", ["--random-game-free"]),
    # Random homeworlds in Year of the Dragon (no disc): the executable's return places (where Spyro walks out to coming back
    # out of each level, by its slot, and back from the boss) read, written and refused as the game keeps them, written only
    # after the checked code; level ids and slots; a homeworld's doorways and boss place carried onto a new ground with the
    # people and gates at them and the return places; objects at one spot kept together; Random Game's "homeworlds too".
    ("YearOfTheDragonImportSmoke", "YOTD_HOMEWORLDS_FREE_OK checks=30", ["--homeworlds-free"]),
    # Random homeworlds in Spyro 2 (no disc): the executable's return places (Exit Level) and load places (Load Game) read,
    # written (16-bit quarters read unsigned, 12-bit headings) and refused as the game keeps them, only those tables changed
    # at Create BIN; level ids, slots, doorway counts, bosses; the doorway table read and rewritten in place; doorways' ways
    # out and the rigid carry of their people and gates; star pads with their doorway objects; a synthetic homeworld compiled
    # with a doorway place: its own kind in the opening, its record rewritten (the table kept where the game's lay), the
    # return and load places on the new floor.
    ("Spyro2CompilerSmoke", "SPYRO2_HOMEWORLDS_FREE_OK checks=73", ["--homeworlds-free"]),
    # People who speak to Spyro as he arrives (no disc): Crystal Islands' people speak when he stands behind the line 256 units
    # in front of them, and a talk during the arrival leaves the level black with no pause menu; the game's test mirrored with
    # the emulator's numbers, a new ground turning them to face the start on every seed, Create BIN turning edited ones (old
    # edits and copies too) and refusing one too near the start. 2026-11-29: Lost Fleet's Crazy Ed walks up to Spyro on his
    # first arrival and Spyro waits for him: a new ground stands him near the start on a clear way (old edits moved at Create
    # BIN), and his treasure spot that hid an egg is left out so the egg lies to pick up.
    ("YearOfTheDragonImportSmoke", "YOTD_ARRIVAL_TALK_FREE_OK checks=132", ["--arrival-talk-free"]),
    # 2026-12-28: new objectives of Year of the Dragon's made levels: the words, the program played on a small processor (asking,
    # counting, a lost life, another visit, creatures the game leaves out by itself), people added to an object file.
    ("YearOfTheDragonImportSmoke", "YOTD_TASKS_FREE_OK checks=110", ["--tasks-free"]),
    # 2026-11-22: randomizer logic stage 2 (Year of the Dragon): sub-area doorways on new grounds, door code, checker.
    ("YearOfTheDragonImportSmoke", "YOTD_LOGIC_STAGE2_FREE_OK checks=64", ["--logic-stage2-free"]),
    # 2026-11-24: "everything new" (Year of the Dragon): task eggs to pick up, groups kept whole, the chase, the checker to 100%.
    ("YearOfTheDragonImportSmoke", "YOTD_ALLNEW_FREE_OK checks=123", ["--allnew-free"]),
    # Objects always stand on the floor (no disc): Spyro 2's tab (made-up hilly levels arranged by Random objects, Spyro the
    # Dragon's objects brought in, a placed talisman) and Year of the Dragon's (made-up grounds compiled into the synthetic
    # Sunny Villa, its gems on the floor, the other games' objects): outside the tolerance before the grounding pass, none after.
    ("Spyro2ScatterSmoke", "SPYRO2_GROUNDING_FREE_OK checks=88", ["--grounding-free"]),
    ("YearOfTheDragonImportSmoke", "YOTD_GROUNDING_FREE_OK checks=60", ["--grounding-free"]),
    # Spyro 2 write side on synthetic level entries (no disc): the edits file, sub-file 3 rebuilt with its fix-up list
    # (moves, turns, gem values, removals that keep every object's number, copies with their own data, the start),
    # loaded as the game's loader would, the gem-total and object-number limits, the memory check, the WAD rebuild.
    ("Spyro2LevelSmoke", "SPYRO2_WRITE_FREE_OK checks=453", ["--write-free"]),
    # Spyro 2's extra homeworld (Spyro2NewWorld, no disc): plans and refusals, the edits file, the cave's code on a small
    # R3000 (films' and the new world's rows), the executable's tables, rows, names and Guidebook world on a synthetic one.
    ("Spyro2LevelSmoke", "SPYRO2_NEW_WORLD_FREE_OK checks=239", ["--new-world-free"]),
    # Year of the Dragon's extra homeworld (YearOfTheDragonNewWorld, no disc): plans, the edits file, ids and WAD rows, the
    # executable's tables and packed names on a synthetic one, nothing in the checked code changed.
    ("YearOfTheDragonImportSmoke", "YOTD_NEW_WORLD_FREE_OK checks=104", ["--new-world-free"]),
    ("UiSmoke", "HIGH_VALUE_GEM_UI_OK checks=", ["--high-value-gems-ui-only"]),
    # What filming the 1.0 tutorial found (no disc): the welcome card's product name, texture-room refusal + Fix It, Spyro 2's
    # full-level note, the export check's fitting additions, a Random Game place short of dragons.
    ("UiSmoke", "RELEASE_FIXES_UI_OK checks=42", ["--release-fixes-ui"]),
    # Create BIN in the window a finished Random Game shows (Spyro the Dragon's and Spyro 2's tabs), Save Created Games To…
    # (project, beside the editor, a folder; the folder gone), the finished game shown, Show Game File after a restart (no disc).
    ("UiSmoke", "CREATED_GAMES_UI_OK checks=30", ["--created-games-ui"]),
    # What filming the 1.0.1 tutorial found (fixedit, no disc): the Edit dialog's Z box typed into as a person does, Return
    # to Entry across a group boundary the floor runs over (Stone Hill), with no floor under the start, stopped by a step
    # or a wall, Spyro 2's start; Look › Sky refusals in plain words; Add Object's words when the texture space is used up.
    ("UiSmoke", "FIXEDIT_UI_OK checks=31", ["--fixedit-ui"]),
    ("UiSmoke", "PORTAL_ROUTE_UI_OK checks=18",
     ["--portal-routes-ui-only"]),
    # File ▾ › Level Links… on a throwaway project with no disc: doorways sent to levels (the way back follows), Return
    # Home set and set back to automatic, a rebuilt homeworld's stale link and its fix, Undo, refusals, the pinned foot,
    # and the world reached by balloon (its sentence, the balloonist it lacks, no doorway back asked for).
    ("UiSmoke", "LEVEL_LINKS_UI_OK checks=41",
     ["--level-links-ui-only"]),
    ("UiSmoke", "START_BLANK_UI_OK checks=28",
     ["--start-blank-ui-only"]),
    ("TownSquareLockedChestSmoke", "LOCKED_CHEST_BEHAVIOR_FREE_OK",
     ["--behavior-free"]),
    ("DragonStatueColorSmoke", "PLANT_SNOW_SOURCE_FREE_OK checks=",
     ["--plant-snow"]),
    ("UiSmoke", "FREE_FLIGHT_UI_OK",
     ["--free-flight-ui-only"]),
    ("UiSmoke", "PLAY_AS_CRASH_UI_OK checks=",
     ["--play-as-crash-ui-only"]),
    ("UiSmoke", "MEMORY_MODE_UI_OK checks=47",
     ["--memory-mode-ui-only"]),
    ("UiSmoke", "SPYRO_COLOURS_UI_OK checks=26",
     ["--spyro-colours-ui-only"]),
    ("UiSmoke", "DOORWAYS_UI_OK checks=54",
     ["--doorways-ui-only"]),
    # Terrain › World Entrance: balloon-only first (no doorway needed, Add a Doorway As Well…, Build It As Well), then the
    # doorway's own tools, Remove (balloon only again), and Fix It For Me's offers.
    ("UiSmoke", "WORLD_ENTRANCE_UI_OK checks=51",
     ["--world-entrance-ui-only"]),
    ("UiSmoke", "CLEAR_PROJECT_UI_OK checks=23",
     ["--clear-project-ui-only"]),
    # ☰ › Copy a Spyro Editor Project In… (Spyro Multi-Editor) on temporary folders: the bar, the dialog, refused
    # names, a failing copy, the copy, Open It Now, the Spyro Editor project never changed.
    ("UiSmoke", "COPY_PROJECT_IN_UI_OK checks=24",
     ["--copy-project-in-ui-only"]),
    # Create › Random Game… on a throwaway project with no disc: the window, its places (ordinary levels ticked, flights
    # and Gnasty's World greyed with why), each kind's whole-game total, the same seed making the planner's plan, the
    # ticks and choices in the plan, Make refused without the disc, a game made before offering one level again.
    ("UiSmoke", "RANDOM_GAME_UI_OK checks=268",
     ["--random-game-ui-only"]),
    ("UiSmoke", "LEVEL_PICKER_AUTOMATION_OK",
     ["--level-picker-automation-only"]),
    ("UiSmoke", "AUTHORED_MESH_CHECKS_OK",
     ["--authored-mesh-only"]),
    ("Id65AuthoringMobyDependencyBundleCompilerSmoke", "NATIVE_ROUTE_SURFACE_SMOKE_OK",
     ["--source-free-route-surfaces"]),
    ("NativeId65FreshDocumentSmoke", "NATIVE_ID65_VARIABLE_DATA_FREE_OK",
     ["--variable-data-free"]),
    ("NativeId65FreshDocumentSmoke", "NATIVE_ID65_TILED_RESOURCE_FREE_OK",
     ["--tiled-resource-free"]),
    ("NativeId65FreshDocumentSmoke", "NATIVE_ID65_TILED_COMPILATION_FREE_OK",
     ["--tiled-compilation-free"]),
    ("NativeId65FreshDocumentSmoke", "NATIVE_ID65_TILED_MATERIAL_FREE_OK",
     ["--tiled-material-free"]),
    ("NativeId65FreshDocumentSmoke", "NATIVE_ID65_TILED_MATERIAL_COMPILATION_FREE_OK",
     ["--tiled-material-compilation-free"]),
    ("NativeId65FreshDocumentSmoke", "NATIVE_ID65_SELECTED_TILED_MATERIAL_FREE_OK",
     ["--selected-tiled-material-free"]),
    ("NativeFreshSavedLevelResearchSmoke", "SELECTED_TILED_MATERIAL_SAVED_FREE_OK",
     ["--selected-tiled-material-saved-free"]),
    ("UiSmoke", "FRESH_LEVEL_DOCUMENT_SESSION_OK",
     ["--fresh-native-level-session-only"]),
    ("UiSmoke", "FRESH_NATIVE_LEVEL_UI_OK",
     ["--fresh-native-level-ui-only"]),
    ("UiSmoke", "FRESH_MATERIAL_PICKER_UI_OK",
     ["--fresh-material-picker-only"]),
    ("UiSmoke", "FRESH_MATERIAL_INSPECTION_WORKER_FREE_OK",
     ["--fresh-material-inspection-worker-only"]),
    ("UiSmoke", "FRESH_MATERIAL_INSPECTION_UI_OK",
     ["--fresh-material-inspection-only"]),
    ("UiSmoke", "FRESH_SAVED_RESEARCH_UI_OK",
     ["--fresh-saved-research-ui"]),
    # Crash Bandicoot: Warped level importer on a synthetic level: scenery/zone/octree decoders, faces, sides, triangle
    # pairs, see-through cards, invisible walls, pit floors, collision-free faces, sectors, start, refusals.
    ("CrashLevelSmoke", "CRASH_LEVEL_IMPORT_FREE_OK checks=40",
     ["--import-free"]),
    # Fill In What the Level Needs on a synthetic built level: walking, ramps, glides over lava, a block too high,
    # dragons spread, Return Home at the far end, the thief's run on the floor, exact gem totals, routes that fit.
    ("YearOfTheDragonImportSmoke", "LEVEL_FILL_FREE_OK checks=",
     ["--level-fill"]),
    *(("RandomLevelSmoke", f"RANDOM_LEVEL_PART_OK part={name} checks={checks}", ["--part", name])
      for name, checks in RANDOM_LEVEL_PARTS if name != "levels"),
    # A look's colours are its level's daylight (2026-12-10, no disc): a made-up level measured as Spyro 2's and Year of
    # the Dragon's looks are; its path lit only in a dark blue grotto (as Sunrise Spring Home's, which made the Random
    # Game's new Sunny Villa dark blue all over) is painted with the level's daylight, the rest keep their own colours,
    # lava its glow, the jobs and areas as before, both look libraries measured again (version 3).
    ("RandomLevelSmoke", "LIT_APART_CASES_OK checks=7", ["--lit-apart-cases"]),
)
SOURCE_QA_CASES = (
    # Every catalogued Crash Bandicoot: Warped level decodes as the prototype found; Toad Village imports whole for Ice
    # Cavern (needs the user's Crash disc: CRASH_DISC or the workspace's configured one; reports a skip without it).
    ("CrashLevelSmoke", "CRASH_LEVEL_IMPORT_DISC_OK", ["--import-disc"]),
    # The draw-buffer guard installed into the retail executable (read only): hooks, both code areas, re-install.
    ("DrawLoadSmoke", "DRAW_LOAD_SOURCE_OK checks=41", ["--source"]),
    # The 8 MB scene placement in the retail executable (read only), every retail level against both layouts, and Tree
    # Tops with imported enemies: refused with 2 MB, composed with 8 MB, named by the export step.
    ("ExtendedRamSmoke", "EXTENDED_RAM_SOURCE_OK checks=110", ["--source"]),
    # The level window installed into the retail executable and card menu (read only): USA preimages and caves, the
    # routines on the real executable, re-install, placement inside WAD.WAD and after the image.
    ("LevelWindowSmoke", "LEVEL_WINDOW_SOURCE_OK checks=134", ["--source"]),
    # Every retail sky drawn as a panorama and rebuilt from it within the game's limits, looking the same.
    ("SkyImportSmoke", "SKY_IMPORT_SOURCE_OK checks=386", ["--source"]),
    # All 29 original homeworld doorways: written byte for byte as before; each shape keeps the original's sky.
    ("DoorwaySmoke", "DOORWAY_SOURCE_OK checks=4405", ["--source"]),
    # The New World's doorway in each of the six homeworlds (read only): record, ground kind, entry triangles, objects,
    # memory in 2 MB (which sky fits) and 8 MB, refusals (second entrance, six doorways, map edge, textures), every shape
    # and size, after another object edit, deterministic bytes.
    ("WorldEntranceSmoke", "WORLD_ENTRANCE_SOURCE_OK checks=236", ["--source"]),
    # The game's own overlays (read only): the two balloonist routines are the same in the six homeworlds and Town
    # Square; changed for each of the six places the new world can take and run for every state of the route (the menu's
    # rows and names, the level each row flies to, the "ready to go" page), every balloonist's decision code in its
    # place, his own lines read back through the changed routine, the executable's part; why a landing level needs a
    # balloon (the take-off keeps only class 0x1A0's model aside, the loader clears what lies below the new level), and
    # each of the six balloonists naming his balloon and placed with it.
    ("BalloonTravelSmoke", "BALLOON_TRAVEL_SOURCE_OK checks=7184", ["--source"]),
    ("DarkParticleHostSmoke", "DARK_PROJECTILE_ALL_HOST_OWNERSHIP_OK", []),
    ("FreshParticleBindingSmoke", "FRESH_OWNED_PARTICLE_BINDING_OK", []),
    # A New Level and an object from another level added to Town Square (its code wraps Town Square's, and the new level
    # starts up through Town Square's start-up): the first Create BIN makes the game (it stopped with "No class switch was
    # found"), the new level on its own callbacks, Town Square keeping its own; an unreachable start callback is refused.
    ("FreshParticleBindingSmoke", "FRESH_TOWN_CALLBACKS_OK checks=14", ["--town-callbacks"]),
    ("CollectionStarSmoke", "COLLECTION_STAR_SOURCE_OWNERSHIP_OK", []),
    ("UniversalTwilightTrooperSmoke", "UNIVERSAL_TWILIGHT_TROOPER_OK", []),
    ("GreenDruidWorldOwnershipSmoke", "GREEN_DRUID_WORLD_OWNERSHIP_OK", []),
    # Full saved/reopened export into a NEW per-run directory, not a report file.
    ("GreenDruidNoTargetWorldSmoke", "GREEN_DRUID_NO_TARGET_WORLD_SAVED_REOPENED_EXPORT_OK", []),
    ("GreenDruidSecondWorldSmoke", "GREEN_DRUID_SECOND_GROUP_SAVED_REOPENED_ORDINARY_EXPORT_READBACK_OK", []),
    ("GreenDruidRampWorldSmoke", "GREEN_DRUID_RAMP_GROUP_SAVED_REOPENED_ORDINARY_EXPORT_READBACK_OK", []),
    ("UniversalSoundStorageSmoke", "UNIVERSAL_SOUND_STORAGE_CHECKS_OK", []),
    ("MagicPairCertificateSmoke", "MAGIC_PAIR_CERTIFICATE_SOURCE_OK", []),
    ("HighCavesWorldInstallerSmoke", "HIGH_CAVES_COMBINED_WORLD_STORAGE_OK", []),
    ("HighCavesParticleSmoke", "HIGH_CAVES_SPELL_PARTICLE5_OK", []),
    ("HighCavesTornadoPlacementSmoke", "HIGH_CAVES_TORNADO_PLACEMENT_OK", []),
    ("HighCavesTornadoReactionSmoke", "HIGH_CAVES_TORNADO_REACTION_OK", []),
    ("MagicOriginalSmoke", "MAGIC_ORIGINAL_SOURCE_OWNERSHIP_OK", []),
    ("MagicChainSmoke", "MAGIC_CHAIN_SOURCE_OWNERSHIP_OK", []),
    ("MagicArtisansPairSmoke", "MAGIC_ARTISANS_PAIR_SOURCE_OK", []),
    ("NativeDragonRescuePrefixSmoke", "NATIVE_DRAGON_RESCUE_PREFIX_SOURCE_WIDE_GUARD_OK", []),
    ("AlpineArtisansChooserSmoke", "ALPINE_ARTISANS_CHOOSER_SOURCE_OK", []),
    ("AlpineArmPair34Smoke", "ALPINE_PAIR34_SOURCE_OK", []),
    ("HauntedDarkHollowSmoke", "HAUNTED_DARKHOLLOW_SOURCE_OK", []),
    ("DarkPassageLanternSmoke", "DARK_PASSAGE_LANTERN_ACTOR_CONTEXT_OK", []),
    ("DarkProjectileParticleSmoke", "DARK_PROJECTILE_PARTICLE_OWNERSHIP_OK", []),
    ("DarkPassageShapeshifterSmoke", "DARK_PASSAGE_DOG_TRANSITION_OWNERSHIP_OK", []),
    ("BeastMisty89OwnershipSmoke", "BEAST_MISTY89_CLASS_SCAN_OWNERSHIP_OK", []),
    ("BeastMisty89PlacementSmoke", "BEAST_MISTY89_PLACEMENT_OWNERSHIP_OK", []),
    ("HauntedWizardOwnershipSmoke", "HAUNTED_PLACEMENT_OWNERSHIP_GUARDS_OK", []),
    ("HauntedWizardIntegrationSmoke", "HAUNTED_INTEGRATED_SOURCE_COMPOSE_OK", []),
    ("TerraceParticleOwnershipSmoke", "TERRACE_NATIVE_LINE77_OWNERSHIP_OK", []),
    ("UniversalFlightChestSmoke", "FLIGHT_CHEST_OWNERSHIP_GUARDS_OK", []),
    ("UniversalFlightGateSmoke", "FLIGHT_GATE_OWNERSHIP_GUARDS_OK", []),
    ("UniversalPlacementVisibilitySmoke", "UNIVERSAL_PLACEMENT_VISIBILITY_OK", []),
    ("UniversalParticleBoundarySmoke", "PARTICLE_SOUND_BOUNDARY_OK", []),
    ("UniversalFlightDependencySmoke", "FLIGHT_COPIED_ROOT_GUARD_OK", []),
    ("UniversalDryCanyonBirdSmoke", "B8_PROOF_OK", []),
    ("DragonStatueColorSmoke", "DRAGON_STATUE_COLOUR_SOURCE_OK", []),
    ("UniversalIndexedRowsSmoke", "UNIVERSAL_INDEXED_ROWS_SOURCE_OK", []),
    # Dream Weavers resize cannon, gunner and fools: row links, group binding, renumbered class reads.
    ("UniversalDreamWeaversCannonSmoke", "UNIVERSAL_DREAMWEAVERS_CANNON_SOURCE_OK", []),
    ("UniversalGnorcCurrentModelReadSmoke", "GNORC_CURRENT_MODEL_READ_OK", []),
    ("UniversalLinkedActorOwnershipSmoke", "UNIVERSAL_LINKED_ACTOR_SOURCE_OK", []),
    ("UniversalNativePlayerDamageCallsSmoke", "NATIVE_PLAYER_DAMAGE_CALLS_OK", []),
    ("UniversalMagicCraftersIndexedRowsSmoke", "Magic Crafters indexed-row checks", []),
    # Every retail level with 49 added copies keeps its spare object slots; report directory only, no image.
    ("RetailDynamicSlotsSmoke", "RETAIL_DYNAMIC_SLOTS_SOURCE_OK", []),
    ("NativeCollectibleCardLoadResearchSmoke", "COLLECTIBLE_CARD_LOAD_RESEARCH_SOURCE_OK", ["--source"]),
    ("NativeCollectibleCardAdmissionResearchSmoke", "COLLECTIBLE_CARD_ADMISSION_RESEARCH_SOURCE_OK", ["--source"]),
    ("NativeCollectibleSaveTailSmoke", "NATIVE_COLLECTIBLE_SAVE_TAIL_SOURCE_OK", ["--source"]),
    ("NativeCollectibleSaveControllerSmoke", "NATIVE_COLLECTIBLE_SAVE_CONTROLLER_SOURCE_OK", ["--source"]),
    ("NativeCollectibleStartupResearchSmoke", "COLLECTIBLE_STARTUP_RESEARCH_SOURCE_OK", ["--source"]),
    ("NativeCollectibleColdBootBootstrapSmoke", "COLLECTIBLE_COLD_BOOT_BOOTSTRAP_SOURCE_OK", ["--source"]),
    ("NativeCollectibleReservationMechanicsSmoke", "COLLECTIBLE_RESERVATION_MECHANICS_SOURCE_OK", ["--source"]),
    ("NativeCollectibleSelectedSlotResidenceSmoke", "COLLECTIBLE_SELECTED_SLOT_RESIDENCE_SOURCE_OK", ["--source"]),
    ("NativeSimpleMobyGeometrySmoke", "NATIVE_SIMPLE_MOBY_GEOMETRY_DISC_OK", ["--source"]),
    # This read-only mode checks both preserved V2 and V3 native closure goldens;
    # publication/fault modes must never be substituted here.
    ("NativeMobyDependencyClosureSmoke", "NATIVE_TOWNSQUARE_V3_OCCUPIED_SITE_REFUSED_AND_COORDINATE_ONLY_SOURCE_OK",
     ["--source-v3"]),
    ("Id65AuthoringMobyDependencyBundleCompilerSmoke", "NATIVE_GREEN_WIZARD_ROUTE_SOURCE_SMOKE_OK",
     ["--source-backed-route-surfaces"]),
    ("NativeMobyInventorySmoke", "NATIVE_MOBY_PORTABILITY_MATRIX_SOURCE_OK",
     ["--source"]),
    ("NativeMobyPersistentOwnerSmoke", "NATIVE_MOBY_PERSISTENT_OWNER_SOURCE_OK", ["--source"]),
    ("NativeWizardAppendSmoke", "NATIVE_WIZARD_APPEND_SOURCE_OK", ["--source"]),
    ("NativeWizardAppendPlacementSmoke", "NATIVE_WIZARD_APPEND_PLACEMENT_SOURCE_OK", ["--source"]),
    ("NativeWizardCompositionSmoke", "NATIVE_WIZARD_COMPOSITION_SOURCE_OK", ["--source"]),
    ("NativeWizardFamilyAssetSmoke", "NATIVE_WIZARD_FAMILY_ASSET_SOURCE_OK", ["--source"]),
    ("NativeId65FreshWizardResourceSmoke", "FRESH_WIZARD_RESOURCE_SOURCE_OK", ["--source"]),
    ("NativeId65FreshWizardSceneSmoke", "FRESH_WIZARD_SCENE_SOURCE_OK", ["--source"]),
    ("NativeId65FreshWizardStagingSmoke", "FRESH_WIZARD_STAGING_SOURCE_OK", ["--source"]),
    ("NativeId65FreshWizardFallbackResourceSmoke", "FRESH_WIZARD_FALLBACK_RESOURCE_SOURCE_OK", ["--source"]),
    ("NativeId65FreshWizardHostSmoke", "FRESH_WIZARD_HOST_SOURCE_OK", ["--source"]),
    ("NativeId65FreshWizardBodySmoke", "FRESH_WIZARD_BODY_SOURCE_OK", ["--source"]),
    ("NativeId65FreshWizardExecutableSmoke", "FRESH_WIZARD_EXECUTABLE_SOURCE_OK", ["--source"]),
    ("NativeId65FreshWizardDiscSmoke", "FRESH_WIZARD_DISC_SOURCE_OK", ["--source"]),
    ("NativeId65FreshWizardResearchSmoke", "FRESH_WIZARD_RESEARCH_SOURCE_OK", ["--source"]),
    ("NativeFreshInitialSpawnClearanceSmoke", "INITIAL_SPAWN_CLEARANCE_SOURCE_OK", ["--source"]),
    ("NativeFreshWizardAuthoringSmoke", "FRESH_WIZARD_AUTHORING_SOURCE_OK", ["--source"]),
    ("NativeGreenWizardMoverSmoke", "NATIVE_GREEN_WIZARD_MOVER_SOURCE_SMOKE_OK", []),
    ("NativeLevelSlotOwnershipSmoke", "NATIVE_LEVEL_SLOT_OWNERSHIP_SOURCE_OK", ["--source"]),
    ("NativePlayerAnimationSmoke", "NATIVE_PLAYER_ANIMATION_SOURCE_OK", ["--source"]),
    ("NativeGlobalSoundSmoke", "NATIVE_GLOBAL_SOUND_SOURCE_OK", ["--source"]),
    ("NativeId65EngineProfileSmoke", "NATIVE_ID65_ENGINE_PROFILE_SOURCE_OK", []),
    ("NativeId65CompanionAssetSmoke", "NATIVE_ID65_COMPANION_ASSET_SOURCE_OK", []),
    ("NativeId65AuthoredSurfaceSmoke", "NATIVE_ID65_AUTHORED_SURFACE_SOURCE_OK", []),
    ("NativeId65NormalResourceSmoke", "NATIVE_ID65_NORMAL_RESOURCE_SOURCE_OK", []),
    ("NativeId65NormalBodySmoke", "NATIVE_ID65_NORMAL_BODY_SOURCE_OK", []),
    ("NativeId65StaticTerrainTextureSmoke", "NATIVE_ID65_STATIC_TERRAIN_TEXTURE_SOURCE_OK", ["--source"]),
    # Explicit read-only App worker; no Window, cache, project or publication.
    ("UiSmoke", "FRESH_MATERIAL_INSPECTION_WORKER_SOURCE_OK", ["--fresh-material-inspection-worker-source"]),
    # Explicit headless UI uses retained tiny projects, never a native window or output.
    ("UiSmoke", "FRESH_MATERIAL_INSPECTION_SOURCE_UI_OK", ["--fresh-material-inspection-source"]),
    ("NativeId65FreshTerrainTextureSmoke", "NATIVE_ID65_FRESH_TERRAIN_TEXTURE_SOURCE_OK", ["--source"]),
    ("NativeId65TexturedBodySmoke", "NATIVE_ID65_TEXTURED_BODY_SOURCE_OK", ["--source"]),
    ("NativeId65TexturedDiscSmoke", "NATIVE_ID65_TEXTURED_DISC_SOURCE_OK", ["--source"]),
    ("NativeId65TexturedResearchSmoke", "NATIVE_ID65_TEXTURED_RESEARCH_BASELINE_SOURCE_OK", ["--source"]),
    ("NativeFreshSavedMaterialSmoke", "NATIVE_FRESH_SAVED_MATERIAL_SOURCE_OK", ["--source"]),
    ("NativeFreshSavedLevelResearchSmoke", "NATIVE_FRESH_SAVED_LEVEL_RESEARCH_SOURCE_OK", ["--source"]),
    # Complete saved-family source/receipt checks only; no physical/fault mode.
    ("NativeFreshSavedLevelResearchSmoke", "NATIVE_FRESH_SAVED_CHEST_SOURCE_FINAL_OK", ["--locked-chest-source"]),
    ("NativeFreshSavedLevelResearchSmoke", "NATIVE_FRESH_SAVED_TILED_FAMILY_CANDIDATE_FINAL_OK", ["--tiled-family-candidate-source"]),
    ("NativeFreshSavedLevelPublicSmoke", "SAVED_LEVEL_PUBLIC_SOURCE_OK", ["--source"]),
    ("NativeId65FreshDiscSmoke", "NATIVE_ID65_FRESH_DISC_SOURCE_OK", []),
    ("NativeId65FreshDiscStreamSmoke", "NATIVE_ID65_FRESH_DISC_STREAM_SOURCE_OK", []),
    # Capture checks only; never stage faults, exercise publication or verify outputs here.
    ("NativeId65FreshDiscResearchSmoke", "NATIVE_ID65_FRESH_DISC_RESEARCH_SOURCE_OK", ["--source"]),
    ("NativeId65FreshEditedDocumentResearchSmoke", "NATIVE_ID65_FRESH_EDITED_DOCUMENT_RESEARCH_SOURCE_OK", ["--source"]),
    ("NativeId65FreshDocumentResearchSmoke", "NATIVE_ID65_FRESH_DOCUMENT_RESEARCH_SOURCE_OK", ["--source"]),
    ("NativeId65FreshDocumentPublicationSmoke", "NATIVE_ID65_FRESH_DOCUMENT_PUBLICATION_SOURCE_OK", ["--source"]),
    ("NativeWizardPlacementSmoke", "NATIVE_WIZARD_PLACEMENT_SOURCE_OK", []),
    # Capture/readback only; never stage, publish or open an emulator here.
    ("NativeWizardResearchSmoke", "NATIVE_WIZARD_RESEARCH_SOURCE_OK", []),
    # Exact two-owner plan/source checks only; never --exercise-staging or publication.
    ("NativeTwoWizardResearchSmoke", "NATIVE_TWO_WIZARD_RESEARCH_SOURCE_OK", ["--source"]),
    ("NativeResourceCompositionSmoke", "NATIVE_RESOURCE_COMPOSITION_SOURCE_OK", ["--source"]),
    ("NativeFreeFlightSmoke", "NATIVE_FREE_FLIGHT_SOURCE_OK", []),
    # Plan capture only: never --exercise-staging, --verify or publication.
    ("NativeFreeFlightResearchSmoke", "NATIVE_FREE_FLIGHT_RESEARCH_SOURCE_OK", []),
    # Every Year of the Dragon level decodes; Lost Fleet imports into Artisans (needs the user's Year of the Dragon disc:
    # YOTD_DISC or the workspace's configured one).
    ("YearOfTheDragonImportSmoke", "YOTD_IMPORT_DISC_OK", ["--disc-qa"]),
    ("NativeKillHeightSmoke", "NATIVE_KILL_HEIGHT_SOURCE_OK checks=172", ["--source"]),
    ("SuperchargeSmoke", "SUPERCHARGE_SOURCE_OK checks=160", ["--source"]),
    ("HoverSmoke", "HOVER_SOURCE_OK checks=69", ["--source"]),
    ("SwimmingSmoke", "SWIM_SOURCE_OK checks=376", ["--source"]),
    # New Game starting outside Artisans marks Artisans visited (Load Game lists its saves); Artisans: the game's own.
    ("NewGameVisitSmoke", "NEW_GAME_VISIT_SOURCE_OK checks=69", ["--source"]),
    ("SpyroLookSmoke", "SPYRO_LOOK_SOURCE_OK checks=21", ["--source"]),
    ("SpyroColoursSmoke", "SPYRO_COLOURS_SOURCE_OK checks=112", ["--source"]),
    # The USA game: its twelve thieves found where it counts them, nothing written for it, its own completion routine
    # equal to the new one for twelve eggs, every level's egg counter, thieves added (Dark Hollow, Beast Makers) and
    # taken out setting every total.
    ("EggThiefSmoke", "EGG_THIEF_SOURCE_OK checks=520", ["--source"]),
    # The USA game: its 79 statues and 80 dragons where it counts them, every statue's rescue scene, nothing written for
    # it, dragons added and taken out with and without egg thieves changed (and back to the game's own bytes), the
    # guests' plan and refusals, a meadow composed with Stone Hill's, High Caves' and Dry Canyon's dragons as a level
    # of a new world, the world's homeworld with Artisans' own dragon and with a Wizard Peak guest.
    ("WorldDragonsSmoke", "WORLD_DRAGONS_SOURCE_OK checks=630", ["--source"]),
)
# These source checks additionally verify the current workspace's catalog against
# native ownership. Resolve it only in the opted-in, deadline-bound command.
SOURCE_QA_WORKSPACE_CASES = frozenset({"ExtendedRamSmoke", "SuperchargeSmoke", "YearOfTheDragonImportSmoke", "CrashLevelSmoke", "RetailDynamicSlotsSmoke", "UniversalDreamWeaversCannonSmoke", "GreenDruidRampWorldSmoke", "GreenDruidNoTargetWorldSmoke", "HauntedDarkHollowSmoke", "GreenDruidSecondWorldSmoke", "AlpineArmPair34Smoke", "HighCavesWorldInstallerSmoke", "MagicOriginalSmoke", "HighCavesParticleSmoke", "HighCavesTornadoPlacementSmoke", "HighCavesTornadoReactionSmoke", "MagicChainSmoke", "FreshParticleBindingSmoke", "MagicArtisansPairSmoke", "NativeDragonRescuePrefixSmoke", "AlpineArtisansChooserSmoke", "DarkParticleHostSmoke", "CollectionStarSmoke", "UniversalTwilightTrooperSmoke", "GreenDruidWorldOwnershipSmoke", "DarkPassageLanternSmoke", "DarkProjectileParticleSmoke", "UniversalSoundStorageSmoke", "MagicPairCertificateSmoke", "DarkPassageShapeshifterSmoke", "BeastMisty89OwnershipSmoke", "BeastMisty89PlacementSmoke", "HauntedWizardOwnershipSmoke", "HauntedWizardIntegrationSmoke", "TerraceParticleOwnershipSmoke", "UniversalFlightGateSmoke", "UniversalFlightChestSmoke", "UniversalPlacementVisibilitySmoke", "UniversalParticleBoundarySmoke", "UniversalFlightDependencySmoke", "UniversalDryCanyonBirdSmoke", "DragonStatueColorSmoke", "UniversalIndexedRowsSmoke", "UniversalGnorcCurrentModelReadSmoke", "UniversalLinkedActorOwnershipSmoke", "UniversalNativePlayerDamageCallsSmoke", "UniversalMagicCraftersIndexedRowsSmoke", "NativeMobyInventorySmoke", "NativeMobyPersistentOwnerSmoke", "NativeWizardAppendSmoke", "NativeWizardAppendPlacementSmoke", "NativeWizardCompositionSmoke", "NativeFreeFlightResearchSmoke", "NativeWizardResearchSmoke", "NativeTwoWizardResearchSmoke"})
# These suites retain new source/readback reports inside this run's isolated log directory.
SOURCE_QA_REPORT_CASES = frozenset({"RetailDynamicSlotsSmoke", "UniversalDreamWeaversCannonSmoke", "GreenDruidRampWorldSmoke", "GreenDruidNoTargetWorldSmoke", "HauntedDarkHollowSmoke", "GreenDruidSecondWorldSmoke", "AlpineArmPair34Smoke", "HighCavesWorldInstallerSmoke", "MagicOriginalSmoke", "HighCavesParticleSmoke", "HighCavesTornadoPlacementSmoke", "HighCavesTornadoReactionSmoke", "MagicChainSmoke", "FreshParticleBindingSmoke", "MagicArtisansPairSmoke", "NativeDragonRescuePrefixSmoke", "AlpineArtisansChooserSmoke", "DarkParticleHostSmoke", "CollectionStarSmoke", "UniversalTwilightTrooperSmoke", "GreenDruidWorldOwnershipSmoke", "DarkPassageLanternSmoke", "DarkProjectileParticleSmoke", "UniversalSoundStorageSmoke", "MagicPairCertificateSmoke", "DarkPassageShapeshifterSmoke", "BeastMisty89OwnershipSmoke", "BeastMisty89PlacementSmoke", "HauntedWizardOwnershipSmoke", "HauntedWizardIntegrationSmoke", "TerraceParticleOwnershipSmoke", "UniversalFlightGateSmoke", "UniversalFlightChestSmoke", "UniversalPlacementVisibilitySmoke", "UniversalParticleBoundarySmoke", "UniversalFlightDependencySmoke", "UniversalDryCanyonBirdSmoke", "DragonStatueColorSmoke", "UniversalIndexedRowsSmoke", "UniversalGnorcCurrentModelReadSmoke", "UniversalNativePlayerDamageCallsSmoke", "UniversalMagicCraftersIndexedRowsSmoke"})
SOURCE_QA_CUE_CASES = frozenset({"NativeCollectibleCardAdmissionResearchSmoke", "NativeCollectibleCardLoadResearchSmoke", "NativeCollectibleStartupResearchSmoke", "NativeFreeFlightResearchSmoke", "NativeWizardResearchSmoke", "NativeId65FreshDiscResearchSmoke", "NativeId65FreshEditedDocumentResearchSmoke", "NativeId65FreshDocumentResearchSmoke", "NativeId65FreshDocumentPublicationSmoke", "NativeTwoWizardResearchSmoke", "NativeId65FreshWizardResearchSmoke", "NativeFreshWizardAuthoringSmoke", "NativeId65TexturedResearchSmoke", "NativeFreshSavedLevelResearchSmoke", "NativeFreshSavedLevelPublicSmoke", "UiSmoke"})
# These raw-source checks have no project/build or default invocation. Each
# accepts only the selected original BIN and shares the source-suite deadline.
SOURCE_PYTHON_CASES = (
    ("fresh-wizard-audio-audit", "src/Spyro.Editor.NativeWizardFamilyAssetSmoke/source_fresh_wizard_audio_audit.py",
     "FRESH_WIZARD_GLOBAL1F_SOURCE_AUDIT_OK"),
    ("fresh-wizard-deferred-damage", "src/Spyro.Editor.NativeWizardFamilyAssetSmoke/source_fresh_wizard_deferred_damage_oracle.py",
     "FRESH_WIZARD_DEFERRED_DAMAGE_ORACLE_OK"),
    ("fresh-wizard-collider-lifetime", "src/Spyro.Editor.NativeWizardFamilyAssetSmoke/source_fresh_wizard_collider_lifetime_oracle.py",
     "NATIVE_COLLIDER_LIFETIME_SLICES_OK"),
    ("fresh-wizard-p1-scene", "src/Spyro.Editor.NativeId65FreshWizardSceneSmoke/source_p1_scene_oracle.py",
     "FRESH_P1_SCENE_NATIVE_SLICES_OK"),
    ("fresh-wizard-staging", "src/Spyro.Editor.NativeId65FreshWizardStagingSmoke/source_fresh_wizard_staging_oracle.py",
     "FRESH_WIZARD_STAGING_RAW_ORACLE_OK"),
    ("fresh-wizard-fallback-resources", "src/Spyro.Editor.NativeId65FreshWizardFallbackResourceSmoke/source_fallback_resource_oracle.py",
     "SOURCE_TOWN_FALLBACK_ASSETS_OK"),
    ("fresh-textured-disc", "src/Spyro.Editor.NativeId65TexturedDiscSmoke/source_textured_disc_oracle.py",
     "NATIVE_ID65_TEXTURED_DISC_RAW_ORACLE_OK"),
)

# Every child this runner starts (builds, smokes, observers, offline QA) gets
# its own editor folders under the run's log folder: <logs>/isolated/<case number>.
# Without SPYRO_EDITOR_DIAGNOSTICS_DIR an editor window opened by a smoke writes
# its session log into the owner's real log folder, replaces the owner's
# active-session marker and crash report, and prunes the owner's older session
# logs (the editor keeps only the newest 20 there).
DIAGNOSTICS_VARIABLE = "SPYRO_EDITOR_DIAGNOSTICS_DIR"
USER_DATA_VARIABLES = (("SPYRO_EDITOR_DATA_ROOT", "data"), ("SPYRO_EDITOR_PROJECTS_ROOT", "projects"))
GUARD_RESULT_NAME = "real-editor-logs-untouched"


def real_editor_folders(home=None):
    """The owner's real log, data and projects folders, as the editor picks them with no overrides."""
    home = Path(home) if home is not None else Path.home()
    if sys.platform == "darwin":
        return (home / "Library/Logs/Spyro Editor",
                home / "Library/Application Support/Spyro Editor",
                home / "Documents/Spyro Editor")
    data = Path(os.environ.get("XDG_DATA_HOME") or home / ".local/share")
    return (data / "Spyro Editor/Logs", data / "spyro-editor", home / "Documents/Spyro Editor")


def real_multi_editor_folders(home=None):
    """The owner's real Spyro Multi-Editor log, data and projects folders (the beta keeps its own)."""
    home = Path(home) if home is not None else Path.home()
    if sys.platform == "darwin":
        return (home / "Library/Logs/Spyro Multi-Editor",
                home / "Library/Application Support/Spyro Multi-Editor",
                home / "Documents/Spyro Multi-Editor")
    data = Path(os.environ.get("XDG_DATA_HOME") or home / ".local/share")
    return (data / "Spyro Multi-Editor/Logs", data / "spyro-multi-editor", home / "Documents/Spyro Multi-Editor")


def _inside(path, folder):
    return Path(os.path.realpath(path)).is_relative_to(os.path.realpath(folder))


def isolated_child_environment(folder, base=None, protected=None):
    """A copy of the environment that keeps one child out of the owner's editor folders.

    Diagnostics always go to the child's own folder. A data or projects root the
    caller already set is kept, unless it points into one of the real folders."""
    environment = dict(os.environ if base is None else base)
    protected = (*real_editor_folders(), *real_multi_editor_folders()) if protected is None else protected
    folder = Path(folder)
    environment[DIAGNOSTICS_VARIABLE] = str(folder / "logs")
    for name, leaf in USER_DATA_VARIABLES:
        value = environment.get(name, "")
        if not value.strip() or any(_inside(value, real) for real in protected):
            environment[name] = str(folder / leaf)
    return environment


def commit_stamp():
    """'+<HEAD>' as builds of this checkout stamp it into each session log's app version."""
    try:
        head = subprocess.run(["git", "-C", str(ROOT), "rev-parse", "HEAD"], capture_output=True,
                              text=True, timeout=30, check=False).stdout.strip()
    except (OSError, subprocess.SubprocessError):
        return ""
    return "+" + head if len(head) == 40 else ""


def pinned_stamp():
    """'+<SourceRevisionId>' when the caller set that: MSBuild then stamps it instead of <HEAD>, so that a commit alone
    does not make it compile every project again."""
    pinned = os.environ.get("SourceRevisionId", "").strip()
    return "+" + pinned if len(pinned) == 40 else ""


def snapshot_folder(folder):
    """Read-only listing of a folder: relative path -> (size, modified ns). Never writes."""
    found = {}
    if not os.path.isdir(folder):
        return found
    for parent, _, names in os.walk(folder):
        for name in names:
            path = os.path.join(parent, name)
            try:
                status = os.stat(path, follow_symlinks=False)
            except OSError:
                continue
            found[os.path.relpath(path, folder)] = (status.st_size, status.st_mtime_ns)
    return found


def files_left_by_this_run(folder, before, after, marks):
    """Split what changed in the real log folder into (this run's, others', removed); read only.

    Another gate or the owner's own editor may write there during a long run, so
    a new or changed file counts as this run's only when it names one of the
    marks (this checkout, this run's folder, this checkout's commit stamp) or
    names a session that does (the active-session marker, the crash report)."""
    changed = sorted(name for name, status in after.items() if before.get(name) != status)
    removed = sorted(set(before) - set(after))
    texts = {}
    for name in changed:
        try:
            with open(os.path.join(folder, name), "rb") as stream:
                texts[name] = stream.read(4 << 20).decode("utf-8", "replace")
        except OSError:
            texts[name] = ""
    marks = [mark for mark in marks if mark]
    ours = {name for name, text in texts.items() if any(mark in text for mark in marks)}
    prefix = "SpyroEditor-session-"
    sessions = [Path(name).stem[len(prefix):] for name in ours if Path(name).name.startswith(prefix)]
    ours |= {name for name, text in texts.items() if any(session in text for session in sessions)}
    return sorted(ours), sorted(set(changed) - ours), removed


def configured_source_image():
    """Read the same local source selection as offline QA, only when opted in."""
    return configured_source_path("imagePath", "BIN")


def configured_source_cue():
    """Use the explicitly selected CUE; never infer a sibling or track layout."""
    return configured_source_path("cuePath", "CUE")


def configured_source_path(key, label):
    settings = ROOT / "_local/settings/source-disc.json"
    data = json.loads(settings.read_text(encoding="utf-8"))
    image = data.get(key) if isinstance(data, dict) else None
    if not isinstance(image, str) or not image.strip():
        raise ValueError(f"{settings} does not contain a non-empty {key}.")
    path = Path(image)
    if not path.is_absolute():
        path = ROOT / path
    if not path.is_file():
        raise FileNotFoundError(f"Configured source {label} is missing: {path}")
    return str(path)


def run_owned_command(command, *, cwd, stdout, timeout, termination_grace=1.0, env=None):
    """Run one POSIX command in an owned, timeout-controlled process group.

    A timeout remains a failure even if TERM allows a clean child exit. Forced
    termination cannot promise .NET finally blocks or shell cleanup completed;
    interrupted exports/backup directories may require manual recovery. This
    helper never deletes output artifacts. Windows tree termination is not yet
    implemented or tested, and is rejected explicitly rather than orphaning work.
    """
    if os.name != "posix":
        raise OSError("The regression runner requires POSIX process-group termination; Windows is not supported yet.")
    if timeout <= 0 or termination_grace < 0:
        raise ValueError("Timeout must be positive and termination grace nonnegative.")
    process = subprocess.Popen(command, cwd=cwd, stdout=stdout, stderr=subprocess.STDOUT,
                               start_new_session=True, env=env)
    try:
        returncode = process.wait(timeout=timeout)
    except subprocess.TimeoutExpired as expired:
        try:
            _stop_owned_process_group(process, termination_grace)
        except OSError as cleanup:
            # A denied final signal can otherwise hide the deadline failure and
            # accidentally imply that all descendants stopped. Retain both facts.
            raise OSError(f"timeout={timeout}s; owned process group {process.pid} termination unverified: "
                          f"{cleanup}; retain interrupted artifacts and inspect the process group") from expired
        raise
    except KeyboardInterrupt as interrupted:
        if process.returncode is None:
            try:
                _stop_owned_process_group(process, termination_grace)
            except OSError as cleanup:
                interrupted.add_note(f"Owned process group {process.pid} termination unverified: {cleanup}")
        raise
    return subprocess.CompletedProcess(command, returncode)


def _stop_owned_process_group(process, termination_grace):
    # Do not reap the group leader before the final signal. Its reserved PID
    # prevents accidental reuse of this owned PGID while descendants shut down.
    failures = []

    def signal_group(value):
        try:
            os.killpg(process.pid, value)
        except ProcessLookupError:
            pass
        except OSError as error:
            failures.append(f"{value.name}: {error}")

    try:
        signal_group(signal.SIGTERM)
        time.sleep(termination_grace)
    finally:
        signal_group(signal.SIGKILL)
        try:
            # Never wait forever when signaling was denied. The still-reserved
            # leader PID protects the final signal from PGID reuse as before.
            process.wait(timeout=max(1.0, termination_grace))
        except subprocess.TimeoutExpired:
            failures.append("leader did not exit within the bounded cleanup wait")
        if failures:
            raise OSError("; ".join(failures))


def parse_options(arguments=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--build-all", action="store_true",
                        help="Build every project, including research tools, before regressions.")
    parser.add_argument("--with-source-qa", action="store_true",
                        help="Also run source-aware offline QA and native discovery/route audits using this checkout's configured disc/cache; offline QA creates disposable readbacks and local reports.")
    parser.add_argument("--configuration", choices=("Debug", "Release"), default="Release")
    parser.add_argument("--timeout", type=int, default=600,
                        help="Maximum seconds for each build or source-free test (default: 600).")
    parser.add_argument("--source-qa-timeout", type=int, default=1800,
                        help="Maximum seconds for the entire optional source-aware QA suite, not each nested test (default: 1800).")
    parser.add_argument("--jobs", type=int, default=1,
                        help="Run up to this many source-free cases side by side, and build all projects in one parallel build (default: 1, one at a time). A case that fails beside others is run again alone, and that result counts.")
    parser.add_argument("--list", action="store_true", help="List selected cases without building.")
    options = parser.parse_args(arguments)
    if options.timeout <= 0:
        parser.error("--timeout must be positive")
    if options.source_qa_timeout <= 0:
        parser.error("--source-qa-timeout must be positive")
    if options.jobs <= 0:
        parser.error("--jobs must be positive")
    return options


def main():
    options = parse_options()
    cases = [(ROOT / "src" / ("Spyro.Editor." + name) /
              ("Spyro.Editor." + name + ".csproj"), marker, CASE_ARGUMENTS.get(name, []))
             for name, marker in CORE_CASES]
    cases.extend((ROOT / "src" / ("Spyro.Editor." + name) /
                  ("Spyro.Editor." + name + ".csproj"), marker, arguments)
                 for name, marker, arguments in ADDITIONAL_CORE_CASES)
    if options.list:
        for project, marker, arguments in cases:
            print(f"{project.relative_to(ROOT)} {' '.join(arguments)} | {marker}")
        return 0

    # Per-run logs are preserved outside the checkout, including on a failure.
    output = Path(tempfile.mkdtemp(prefix="spyro-regression-"))
    print(f"Regression logs: {output}", flush=True)
    # Read only: the owner's real log folder is listed now and at the end, never written.
    real_logs = Path(real_editor_folders()[0])
    real_logs_before = snapshot_folder(real_logs)
    run_marks = [str(ROOT), os.path.realpath(ROOT), str(output), os.path.realpath(output), commit_stamp(),
                 pinned_stamp()]
    results = []
    started_checks = 0
    results_lock = threading.Lock()

    def write_summary():
        (output / "summary.json").write_text(
            json.dumps(results, indent=2) + "\n", encoding="utf-8")

    def execute(name, command, marker=None, timeout=None, deadline=None, keep_failure=True):
        """Runs one check in its own process, log and isolated folders (so checks can run side by side). With
        keep_failure=False a failure is returned but not recorded: the caller runs the check again, alone."""
        nonlocal started_checks
        command_timeout = options.timeout if timeout is None else timeout
        started = time.monotonic()
        with results_lock:
            index = started_checks
            started_checks += 1
        environment = isolated_child_environment(output / "isolated" / f"{index:03d}")
        log = output / f"{index:03d}-{name}.log"
        passed = False
        detail = ""
        resolved_command = None
        with log.open("w", encoding="utf-8") as stream:
            try:
                # Deferred source arguments are resolved inside the logged
                # failure boundary, never during a default or --list run.
                if deadline is not None and time.monotonic() >= deadline:
                    raise TimeoutError("Source QA deadline exhausted; no command was started.")
                resolved_command = command() if callable(command) else command
                stream.write(json.dumps(resolved_command) + "\n")
                stream.flush()
                if deadline is not None:
                    command_timeout = min(command_timeout, max(0, deadline - time.monotonic()))
                if command_timeout <= 0:
                    raise TimeoutError("Source QA deadline exhausted; no command was started.")
                process = run_owned_command(resolved_command, cwd=ROOT, stdout=stream,
                                            timeout=command_timeout, env=environment)
                passed = process.returncode == 0
                detail = f"exit={process.returncode}"
            except subprocess.TimeoutExpired:
                detail = f"timeout={command_timeout}s; owned process group stopped; interrupted output cleanup may require recovery"
            except (OSError, ValueError) as error:
                detail = str(error)
                stream.write(detail + "\n")
        contents = log.read_text(encoding="utf-8", errors="replace")
        if passed and marker is not None and marker not in contents:
            passed = False
            detail = "missing success marker"
        elapsed = round(time.monotonic() - started, 2)
        with results_lock:
            if not passed and not keep_failure:
                print(f"AGAIN {name} ({elapsed}s; {detail}): failed beside other checks, runs again alone at the end; {log}", flush=True)
                return False
            results.append(dict(name=name, passed=passed, detail=detail, seconds=elapsed,
                                log=str(log), command=resolved_command))
            print(f"{'PASS' if passed else 'FAIL'} {name} ({elapsed}s; {detail})", flush=True)
            if not passed:
                print("\n".join(contents.splitlines()[-20:]), flush=True)
            write_summary()
        return passed

    def build_together(projects):
        """One MSBuild run for every project: MSBuild itself builds a shared project once, so nothing races. True only
        when the whole build succeeded; otherwise each project is built (and reported) on its own as usual."""
        solution = output / "all-projects.slnx"
        solution.write_text("<Solution>\n" + "".join(f'  <Project Path="{escape(str(project), {chr(34): "&quot;"})}" />\n'
                            for project in projects) + "</Solution>\n", encoding="utf-8")
        log = output / "build-together.log"
        started = time.monotonic()
        with log.open("w", encoding="utf-8") as stream:
            try:
                process = run_owned_command(["dotnet", "build", str(solution), "--configuration", options.configuration,
                                             "--nologo", "--verbosity", "minimal", f"-m:{options.jobs}", "-nodeReuse:false"],
                                            cwd=ROOT, stdout=stream, timeout=max(options.timeout, 3600),
                                            env=isolated_child_environment(output / "isolated" / "build"))
                passed = process.returncode == 0
            except (OSError, ValueError, subprocess.TimeoutExpired) as error:
                stream.write(str(error) + "\n")
                passed = False
        elapsed = round(time.monotonic() - started, 2)
        print(f"{'PASS' if passed else 'AGAIN'} build of {len(projects)} projects together ({elapsed}s; {log})", flush=True)
        if passed:
            for project in projects:
                results.append(dict(name="build-" + project.stem, passed=True, detail="built together", seconds=0.0,
                                    log=str(log), command=None))
            write_summary()
        return passed

    if not execute("python-runner-tests",
                   [sys.executable, "-m", "unittest", "discover", "-s",
                    str(ROOT / "tools/tests"), "-p", "test_spyro_regression_runner.py", "-v"]):
        print("Process-runner regression failed; no project builds were started.", flush=True)
        return 1

    for name, arguments, marker in OBSERVER_PYTHON_CASES:
        if not execute(name, [sys.executable, "-B", *arguments], marker):
            print("Offline observer regression failed; no project builds were started.", flush=True)
            return 1

    app = ROOT / "src/Spyro.Editor.App/Spyro.Editor.App.csproj"
    required_projects = [app] + [project for project, _, _ in cases]
    if options.with_source_qa:
        required_projects.extend(ROOT / "src" / ("Spyro.Editor." + name) /
                                 ("Spyro.Editor." + name + ".csproj")
                                 for name, _, _ in SOURCE_QA_CASES)
    # Registered regressions remain mandatory when their project was deleted or
    # renamed. A filesystem-only glob would silently skip them and report green.
    projects = (sorted(set(ROOT.glob("src/**/*.csproj")) | set(required_projects))
                if options.build_all else required_projects)
    # Never race MSBuild writers against the shared Core/App output directories.
    build_results = {}
    projects = list(dict.fromkeys(projects))
    if options.jobs > 1 and build_together(projects):
        build_results = {project: True for project in projects}
    for project in projects:
        if project in build_results:
            continue
        build_results[project] = execute(
            "build-" + project.stem,
            ["dotnet", "build", str(project), "--configuration", options.configuration,
             "--nologo", "--verbosity", "minimal"])
    runs = []
    for project, marker, arguments in cases:
        if not build_results.get(project, False):
            print(f"SKIP {project.stem}: build failed", flush=True)
            continue
        suffix = {
            ("--behavior-free",): "-behavior",
            ("--plant-snow",): "-plant-snow",
            ("--dragon-colour-ui",): "-dragon-colour-ui",
            ("--editor-navigation-ui-only",): "-editor-navigation-ui",
            ("--spyro2-tab-ui",): "-spyro2-tab-ui",
            ("--yotd-tab-ui",): "-yotd-tab-ui",
            ("--yotd-edit-ui",): "-yotd-edit-ui",
            ("--yotd-foreign-ui",): "-yotd-foreign-ui",
            ("--foreign-free",): "-foreign-free",
            ("--objectives-free",): "-objectives-free",
            ("--yotd-objectives-ui",): "-yotd-objectives-ui",
            ("--yotd-random-ui",): "-yotd-random-ui",
            ("--random-free",): "-random-free",
            ("--yotd-random-game-ui",): "-yotd-random-game-ui",
            ("--unified-shell-ui",): "-unified-shell-ui",
            ("--menus-unified-ui",): "-menus-unified-ui",
            ("--dark-mode-ui",): "-dark-mode-ui",
            ("--objects-everywhere-ui",): "-objects-everywhere-ui",
            ("--random-game-free",): "-random-game-free",
            ("--arrival-talk-free",): "-arrival-talk-free",
            ("--tasks-free",): "-tasks-free",
            ("--logic-stage2-free",): "-logic-stage2-free",
            ("--allnew-free",): "-allnew-free",
            ("--grounding-free",): "-grounding-free",
            ("--areas-free",): "-areas-free",
            ("--portal-routes-ui-only",): "-portal-routes-ui",
            ("--level-links-ui-only",): "-level-links-ui",
            ("--high-value-gems-ui-only",): "-high-value-gems-ui",
            ("--release-fixes-ui",): "-release-fixes-ui",
            ("--created-games-ui",): "-created-games-ui",
            ("--fixedit-ui",): "-fixedit-ui",
            ("--start-blank-ui-only",): "-start-blank-ui",
            ("--free-flight-ui-only",): "-free-flight-ui",
            ("--memory-mode-ui-only",): "-memory-mode-ui",
            ("--doorways-ui-only",): "-doorways-ui",
            ("--world-entrance-ui-only",): "-world-entrance-ui",
            ("--level-picker-automation-only",): "-level-picker-automation",
            ("--copy-project-in-ui-only",): "-copy-project-in-ui",
            ("--random-game-ui-only",): "-random-game-ui",
            ("--new-songs-ui",): "-new-songs-ui",
            ("--new-songs-free",): "-new-songs-free",
            ("--authored-mesh-only",): "-authored-mesh",
            ("--source-free-route-surfaces",): "-route-surfaces",
            ("--variable-data-free",): "-variable-data",
            ("--tiled-resource-free",): "-tiled-resource",
            ("--tiled-compilation-free",): "-tiled-compilation",
            ("--tiled-material-free",): "-tiled-material",
            ("--tiled-material-compilation-free",): "-tiled-material-compilation",
            ("--selected-tiled-material-free",): "-selected-tiled-material",
            ("--selected-tiled-material-saved-free",): "-selected-tiled-material-saved",
            ("--fresh-native-level-session-only",): "-fresh-level-session",
            ("--fresh-native-level-ui-only",): "-fresh-level-ui",
            ("--fresh-material-picker-only",): "-fresh-material-picker",
            ("--fresh-material-inspection-worker-only",): "-fresh-material-inspection-worker",
            ("--fresh-material-inspection-only",): "-fresh-material-inspection",
            ("--fresh-saved-research-ui",): "-fresh-saved-research",
        }.get(tuple(arguments), "-" + arguments[1] if arguments[:1] == ["--part"] else "")
        run = ("run-" + project.stem + suffix,
               ["dotnet", "run", "--project", str(project), "--configuration",
                options.configuration, "--no-build", "--no-restore"] +
               (["--"] + arguments if arguments else []), marker)
        if options.jobs == 1:
            execute(*run)
        else:
            runs.append(run)
    if runs:
        # The long ones first, so none is left running alone at the end.
        runs.sort(key=lambda run: "RandomLevelSmoke" not in run[0])
        with ThreadPoolExecutor(max_workers=options.jobs) as pool:
            passed = list(pool.map(lambda run: execute(*run, keep_failure=False), runs))
        # The one-at-a-time run is the rule: a check that failed beside others counts as it does alone.
        for run, ok in zip(runs, passed):
            if not ok and execute(*run):
                print(f"NOTE {run[0]} failed beside other checks and passed alone.", flush=True)
    identity_project = ROOT / "src/Spyro.Editor.UniversalIdentitySmoke/Spyro.Editor.UniversalIdentitySmoke.csproj"
    if identity_project in build_results:
        if build_results[identity_project]:
            execute("python-required-egg-native-words", [sys.executable, "-B",
                str(ROOT / "tools/Test-UniversalEggProgress.py"), "--dll",
                str(identity_project.parent / "bin" / options.configuration / "net10.0" / "Spyro.Editor.UniversalIdentitySmoke.dll")],
                "NATIVE_REQUIRED_EGG_PERCENT_SCALAR_OK")

    if build_results.get(identity_project, False):
        execute("universal-egg-update-scalar", [sys.executable,
                str(ROOT / "tools/Test-UniversalEggUpdate.py"), "--dll",
                str(ROOT / "src/Spyro.Editor.UniversalIdentitySmoke/bin" / options.configuration /
                    "net10.0/Spyro.Editor.UniversalIdentitySmoke.dll")],
                "UNIVERSAL_EGG_UPDATE_SCALAR_OK")

    map_project = ROOT / "src/Spyro.Editor.NativeMobySaveMapSmoke/Spyro.Editor.NativeMobySaveMapSmoke.csproj"
    if build_results.get(map_project, False):
        execute("native-moby-save-map-scalar", [sys.executable, "-B",
                str(ROOT / "tools/Test-NativeMobySaveMap.py"), "--dll",
                str(map_project.parent / "bin" / options.configuration / "net10.0" /
                    "Spyro.Editor.NativeMobySaveMapSmoke.dll")],
                "NATIVE_MOBY_SAVE_MAP_SCALAR_OK")

    flight_project = ROOT / "src/Spyro.Editor.NativeFreeFlightSmoke/Spyro.Editor.NativeFreeFlightSmoke.csproj"
    if any(project == flight_project for project, _, _ in cases) and build_results.get(flight_project, False):
        execute("native-free-flight-loader-scalar", [sys.executable, "-B",
                str(ROOT / "tools/Test-NativeFreeFlightLoader.py"), "--source-free", "--dll",
                str(flight_project.parent / "bin" / options.configuration / "net10.0" /
                    "Spyro.Editor.NativeFreeFlightSmoke.dll")],
                "NATIVE_FREE_FLIGHT_LOADER_SOURCE_FREE_OK")

    def source_image_before(deadline):
        image = configured_source_image()
        if time.monotonic() >= deadline:
            raise TimeoutError("Source QA deadline exhausted; no command was started.")
        return image

    if options.with_source_qa and all(result["passed"] for result in results):
        # All opted-in source checks share the existing aggregate deadline.
        source_deadline = time.monotonic() + options.source_qa_timeout
        offline_passed = execute("source-offline-qa",
                ["env", "CONFIGURATION=" + options.configuration, "bash",
                 str(ROOT / "tools/Run-SpyroEditorOfflineQa.sh")], "Offline QA passed.",
                timeout=options.source_qa_timeout)
        if offline_passed:
            for name, marker, arguments in SOURCE_QA_CASES:
                project = ROOT / "src" / ("Spyro.Editor." + name) / ("Spyro.Editor." + name + ".csproj")
                suffix = {
                    ("--source-backed-route-surfaces",): "-route-surfaces",
                    ("--fresh-material-inspection-source",): "-fresh-material-inspection",
                    ("--locked-chest-source",): "-locked-chest",
                    ("--town-callbacks",): "-town-callbacks",
                    ("--tiled-family-candidate-source",): "-tiled-family-candidate",
                }.get(tuple(arguments), "")
                if not execute("source-" + name + suffix,
                        lambda project=project, arguments=arguments, name=name: [
                            "dotnet", "run", "--project", str(project), "--configuration",
                            options.configuration, "--no-build", "--no-restore", "--",
                            *arguments, source_image_before(source_deadline),
                            *([configured_source_cue()] if name in SOURCE_QA_CUE_CASES else []),
                            *([str(ROOT)] if name in SOURCE_QA_WORKSPACE_CASES else []),
                            *([str(output / (name if name in {"RetailDynamicSlotsSmoke", "DragonStatueColorSmoke", "HauntedWizardIntegrationSmoke", "AlpineArmPair34Smoke", "GreenDruidSecondWorldSmoke", "GreenDruidRampWorldSmoke", "HauntedDarkHollowSmoke", "GreenDruidNoTargetWorldSmoke"} else name + ".json"))]
                              if name in SOURCE_QA_REPORT_CASES else []),
                            *(["--compose"] if name == "UniversalNativePlayerDamageCallsSmoke" else [])], marker,
                        timeout=options.source_qa_timeout, deadline=source_deadline):
                    break
            if all(result["passed"] for result in results):
                for name, relative_path, marker in SOURCE_PYTHON_CASES:
                    if not execute("source-" + name,
                            lambda relative_path=relative_path: [sys.executable, "-B",
                                str(ROOT / relative_path), source_image_before(source_deadline)], marker,
                            timeout=options.source_qa_timeout, deadline=source_deadline):
                        break

    # The early returns above stop before any .NET build, so no editor window
    # has opened by then. A clean run adds no result row (the count is kept).
    ours, others, removed = files_left_by_this_run(
        real_logs, real_logs_before, snapshot_folder(real_logs), run_marks)
    if others:
        print(f"NOTE {len(others)} file(s) in {real_logs} changed during the run without naming this run "
              f"(another gate or the owner's own editor; left alone): {', '.join(others)}", flush=True)
    if ours:
        log = output / f"{len(results):03d}-{GUARD_RESULT_NAME}.log"
        lines = [f"This run wrote into the owner's real log folder {real_logs} (nothing there was changed back):",
                 *("  new or changed: " + name for name in ours),
                 *("  gone since the run started (the editor keeps only 20 session logs): " + name
                   for name in removed)]
        log.write_text("\n".join(lines) + "\n", encoding="utf-8")
        detail = f"{len(ours)} file(s) written into {real_logs}"
        results.append(dict(name=GUARD_RESULT_NAME, passed=False, detail=detail, seconds=0.0,
                            log=str(log), command=None))
        print(f"FAIL {GUARD_RESULT_NAME} ({detail})", flush=True)
        print("\n".join(lines), flush=True)
        (output / "summary.json").write_text(json.dumps(results, indent=2) + "\n", encoding="utf-8")
    else:
        print(f"Real editor log folder untouched by this run: {real_logs}", flush=True)
    failed = sum(not result["passed"] for result in results)
    print(f"{len(results)} checks; {failed} failed. Report: {output / 'summary.json'}", flush=True)
    return 1 if failed else 0


if __name__ == "__main__":
    raise SystemExit(main())
