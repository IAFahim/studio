import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import tempfile
import xml.etree.ElementTree as ET
from collections import Counter
from contextlib import contextmanager

ROOT = Path(__file__).resolve().parents[1]
PROBES = ROOT / "eng/upm"
URP = "com.unity.render-pipelines.universal"
TL = "com.tl.unity"
TARGET = "com.tl.target"
SA = "com.sa.unity"
SA_ANIMATOR = "com.sa.unity.animator"
SA_TL_ANIMATOR = SA + ".tl.animator"
SA_TL_REACTION = SA + ".tl.reactions.gameobject"
SA_REACTION_CASE = "sa-reaction-gameobject"
SA_REACTION_PINS = {"5c1507d21f0870c09a043c6c8f2928c517405522",
                    "32851307a4c18c36b1d44d41e08eca3d59c36a7b"}
TL_REACTION_PINS = {"aea547f13dc5989aebd718aef365cdc2a9dd8dda",
                    "fe0d4ab39226c10af20fc7c74e05b584195abafd",
                    "92195bc3728a8f7664a9078c908bf83e711e3744",
                    "fb42b4e9394d131dad67713746e15cb743c6725f"}
UI = "com.tl.ui"
UNITY_UI = "com.tl.unity.ui"
UI_REPO = "tl.unity.ui"
SV = "com.sv.unity.v4"
INPUT = "com.iafahim.inp"
BODY = "com.iafahim.py"
BOND = "com.bond.unity"
MOTION = "com.sa.motion.unity"
EXPORTER = "com.iafahim.studio.editor"
ENTITIES = "com.unity.entities"
ENTITIES_GRAPHICS = "com.unity.entities.graphics"
PERFORMANCE_TESTING = "com.unity.test-framework.performance"
ECS_ONLY = {ENTITIES: "6.7.0"}
ECS_HOST = {ENTITIES: "6.7.0", ENTITIES_GRAPHICS: "7.0.0"}
KINDS_HOST = {**ECS_HOST, PERFORMANCE_TESTING: "6.7.0"}
NO_ENTITIES = (ENTITIES, ENTITIES_GRAPHICS)
SA_BEFORE_MENU = "60a4e711723cb83513c0a67bc76d367e11c40229"
SA_WITH_MENU = "9bc978d2c8b86c4531537668d64dfa02b47972c4"
SA_FIRST_ANIMATOR = "bcdc690fae5583cf733c180e344dde45ea739c7d"
SA_CURRENT = "c66e3c4c238abe380f6d0454ed75b8c478761521"
SA_WITHOUT_ANIMATOR = {SA_BEFORE_MENU, SA_WITH_MENU}
TL_BEFORE_LIFT = "4a941af2f6945199c00b9a1d1cd52fcecee83600"
TL_WITH_LIFT = "57d2c5187b42225bc68039b4da23a471f44255f0"
TL_SIDECAR = "a895885eacb13124a06a3149f7f6d326c34549df"
INP_BEFORE_CURRENT = "d0c2b38f14a2476019df19cfaff9c98bf1179855"
INP_CURRENT = "479c5dbf6dbaaab40fe95497fd13ccc9fc2f5579"
SA_TL_BINDINGS = "571ae7f9b022797389131437f4eb6cef3567bd53"
TL_CURRENT = "9019815d92bc730d2e3b82992fce344142d84598"
TL_VISIBLE_PLAYBACK = "8f65acb4082bc086df47fc341328442293218ae5"
TL_VISIBLE = "535ebcdb4db1dd6122f995f249c7851b8ffe3ef0"
UI_CURRENT = "46c72a43558309ccb96a0a2e415e3ef846d85f2e"
BOND_CURRENT = "71da4a81693a3576330e322c471b46494de009bc"
BOND_LEGACY_PINS = {
    BOND_CURRENT,
    "2e80fcf16472bd1a15de9d5b6709c25638b7c014",
    "2bc468e783f63d624932d7b5f5e18f724ec52d95",
    "4f975903ffcc6515d9503681b9cedb799e8a1279",
    "8a86848ba10b1658c7253d8a6d92252ac8d682ae",
}
PY_CURRENT = "97c15d9f00ec8cd96f3e0c54b0a10f3b50af4634"
SA_BEFORE_BRIDGE = SA_WITHOUT_ANIMATOR | {SA_FIRST_ANIMATOR, SA_CURRENT}
SA_BEFORE_FOOT_IK = SA_BEFORE_BRIDGE | {SA_TL_BINDINGS, "3071d90ad46192193c96a6271b61a2d7b473acf5"}
EXTRA_PATHS = {name: ("sa", "packages/" + name) for name in (SA_ANIMATOR, SA_TL_ANIMATOR, SA_TL_REACTION)}
LIFT = "Tl.Unity.Lift"
VISIBLE = "Tl.Unity.Visible"
TL_VISIBLE_PREVIEW = "aaef69f033d08df9bd6d3e45dca0ddb6c4f56a89"
TL_BEFORE_VISIBLE = {TL_BEFORE_LIFT, TL_WITH_LIFT, TL_SIDECAR, TL_CURRENT}
TL_LEGACY_PINS = TL_BEFORE_VISIBLE | {TL_VISIBLE, TL_VISIBLE_PLAYBACK, TL_VISIBLE_PREVIEW}
TL_WITHOUT_CLIP_SOURCE = {
    "54d7ee78735850370d950c4c64de76fd33a38867",
    "93e787ed227a0a72b4da00b0088580a73281074b",
}
TL_CLIP_SOURCE = "ef648f0336808d82dfea869757654c6baffb2545"
TL_CLIP_FIXTURE = "Tl.Unity.Tracks.Tests.TlClipSourceTests"
TL_MOTION = "com.tl.pack.motion"
RATE_SCRATCH = "Tl.Unity.Tracks.Tests.TlTimelineTests.ProjectRateScratchReimportsAndRebakesAnExistingPlayable"
RUNTIME = ["SA.Runtime", "Unity.Collections", "Unity.Entities", "Unity.Mathematics", "SA.Animation"]
TRACKS = ["Tl.Core", "Tl.Unity", "Tl.Unity.Bake", "Tl.Unity.Editor", "Tl.Unity.Tracks", "Tl.Unity.Tracks.Editor",
          "Unity.Collections", "Unity.Entities", "Unity.Entities.Hybrid", "Unity.Mathematics",
          "Unity.Scenes", "Unity.Transforms", "Unity.Timeline", "Unity.Timeline.Editor"]
PURE_TRACKS = ["Tl.Core", "Tl.Unity", "Tl.Unity.Tracks", "Tl.Unity.Tracks.Editor",
               "Unity.Timeline", "Unity.Timeline.Editor"]
ANIMATION = ["SA.Tl", "SA.Tl.Editor", "SA.Inbetween.Clips", "SA.Inbetween.Timeline.Gen",
             "SA.Inbetween.Timeline.Editor"]
CASES = {
    "py": ([BODY], ["Py"]),
    "inp": ([INPUT], ["Inp", "Inp.Unity", "Unity.Entities", "Unity.Collections", "Unity.Burst"]),
    "gi": (["com.gi.entities"], ["Gi"]),
    "bond": ([BOND], ["Bond.Unity", "Bond.Core", "Bond.Author", "Unity.Entities", "Unity.Collections", "Unity.Burst"]),
    "sv": (["com.sv.engine", SV, "com.sv.columns", "com.sv.columns.entities"], []),
    "export": ([EXPORTER], []),
    "clips": (["com.humanoid.clips"], []),
    "tl": ([TL, UI, UNITY_UI, "com.tl.pack.inventory", TL_MOTION, "com.tl.pack.stats", TARGET], []),
    "tl-pure": ([TL], []),
    "tl-authoring": ([TL, EXPORTER], []),
    "sa": ([MOTION, SA, SA + ".ik", SA + ".layers", SA + ".reactions",
            "com.sa.inbetween.sa", "com.sa.inbetween.sa.timeline"], RUNTIME),
    "sa-animator": ([SA_ANIMATOR], []),
    "sa-tl": ([MOTION, SA, SA + ".tl", SA_TL_ANIMATOR, TL], RUNTIME),
    "py-tl": ([BODY, BODY + ".timeline", TL], []),
    "py-tl-pure": ([BODY, BODY + ".timeline", TL], []),
    "inp-tl": ([INPUT, INPUT + ".tl", TL], []),
    "bond-tl": ([BOND, TL], []),
    "kinds": ([TL], []),
}
CASES["together"] = tuple(sorted(set().union(*(values for values in column)))
                          for column in zip(*CASES.values()))
UNITY_DEPS = {
    "tl": ECS_HOST,
    "sa-tl": ECS_HOST,
    "py-tl": ECS_HOST,
    "inp-tl": ECS_ONLY,
    "bond-tl": ECS_ONLY,
    "kinds": KINDS_HOST,
    "together": ECS_HOST,
    SA_REACTION_CASE: {"com.unity.mathematics": "1.4.0", "com.unity.modules.physics": "1.0.0"},
}
FORBIDDEN_UNITY = {
    "tl-pure": NO_ENTITIES,
    "py-tl-pure": NO_ENTITIES,
    "tl-authoring": NO_ENTITIES,
    "sa-animator": NO_ENTITIES,
    SA_REACTION_CASE: (*NO_ENTITIES, "com.unity.physics"),
}
MENUS = {"Py": BODY + ".timeline", "SA": SA + ".tl", "Bond": BOND, "Inp": INPUT + ".tl"}
PACKS = {"Inventory": "inventory", "Motion": "motion", "Stats": "stats"}
PROBES_PLAY = {"Py": "Py", "Inp": "Inp", "Gi": "Gi", "Bond.Unity": "Fireball",
               "SA.Runtime": "ArmMoves"}
RIG = "SA.Tests.SharedFamilyJobTests.AClipAddedToARunningRigPlaysOnTheNextUpdate"
HEALTH = "Sv.Unity.Tests.DefaultWorldTests.The_default_play_mode_world_steps_sv_and_frees_destroyed_slots_like_a_hand_stepped_twin"
RECORDER = "Tl.Unity.Record.Tests.TlFrameRecorderTests.RecordsTicksAndPositionsDeterministicallyAndWarnsWithoutGraphics"
TL_BEFORE_ACTOR_SUITES = TL_LEGACY_PINS | TL_WITHOUT_CLIP_SOURCE | {
    TL_CLIP_SOURCE,
    "d6a4d566b9f5b69867023db02df2a73f59c04c84",
    "52f4c7ee8820c4b4d62399695e9f2ef667f95ec6",
}
TL_BEFORE_PACK_PLAY_TESTS = TL_BEFORE_ACTOR_SUITES | {
    "d38a7bf170469fc9664d1b6f19fac93226e1b02c",
    "aea547f13dc5989aebd718aef365cdc2a9dd8dda",
}
INPUT_BEFORE_ACTOR_TESTS = {INP_BEFORE_CURRENT, INP_CURRENT}
PY_TIMELINE_ROOT = f"Packages/{BODY}.timeline"
PY_DRIVING_FIXTURES = tuple(f"{PY_TIMELINE_ROOT}/{folder}/PyDrivingTests.cs"
                            for folder in ("Tests/PlayMode", "Py.Timeline.Tests"))
PY_CHARACTER_READERS = tuple(f"{PY_TIMELINE_ROOT}/{folder}/CharacterTimeline.cs"
                             for folder in ("Runtime/GameObject", "Py.Timeline.GameObject"))
BOND_ACTOR_TESTS = [
    "Bond.Unity.Timeline.Tests.PlayMode.BondCommandActorTests." + name for name in (
        "StartsApplyOncePerActorAndReplayFromInitialHealth",
        "RebindDisableAndDestroyReleaseOnlyTheBoundActor",
        "SameActorRestartUsesTheAssignedHealthAndVerbSettings",
        "ShieldAbsorbsDamageAndExpiresDuringGaps",
        "LibraryPresetStrikesTheLocalTeamAndPackCommandsReportTheirHost",
        "BackwardSeekReloadsEditedAndReplacedSettings",
        "WarmCommandCrossingAllocatesNothing",
    )
]
INPUT_ACTOR_TESTS = [
    "Inp.Timeline.Tests.InputWindowActorTests." + name for name in (
        "PressChangesTheSceneOnlyOnEligibleTicksAndRewindReconstructsBothGates",
        "DisableDestroyAndRebindLeaveAnotherTargetIndependent",
        "WarmDirectorAndInputChecksAllocateNoManagedMemory",
    )
]
PY_DRIVING_TESTS = [
    "Py.Timeline.PyDrivingTests." + name for name in (
        "CharacterShapeUsesOnlyLiveReceiversAndReusesCookedCapsules",
        "GroundedCarAndRunnerUseTheRealFixedStepControllers",
    )
]
PURE_MENU_TESTS = [
    "EntitiesIsNotLoaded",
    "EveryInstalledTimelineOperationHasAnAuthoringCase",
    "GameObjectLiftMenuCreatesEditablePersistentClipAndDrivesTlDirector",
]
PY_CHARACTER_ONLY = {
    "688164999512d06583fd090d0d02f5c2a8cd88ae",
    "2140dccd3d4c678d3d32c4e6605cdc78789118ae",
    "38f5e4508bbabb6cd6d4717f1643b4d703a1ab87",
}
PY_BEFORE_PRESETS = PY_CHARACTER_ONLY | {
    "85ea52e94c0c0051dfbeea496b98c836bf379482",
    "753c7f77c65e9b86248111f50f4ac33a6785e700",
    "d500c255a135c48cb17d6e3af8a79649b3229187",
    "9bbc36bd11df29b371d0b061d4c2bf35f6580e01",
}
PY_STUDIO_BEFORE_SHAPE_TEST = PY_BEFORE_PRESETS | {"6cb57b3528533de0427dec4e3741e95cf58190fb"}
PY_CHARACTER_TESTS = [
    "ACharacterLandsAndASecondActorDoesNotReceiveTheJump",
    "AFailedBindAndDisplacedOwnerCannotDriveAReplacement",
    "AuthoredCharactersRejectForeignTargetsDuplicateInputsAndUnsupportedClipsBeforeOwnership",
    "AuthoredTracksDriveTwoBoundCharactersAcrossSilenceAndBackwardSeeks(37)",
    "AuthoredTracksDriveTwoBoundCharactersAcrossSilenceAndBackwardSeeks(50)",
    "AuthoredTracksDriveTwoBoundCharactersAcrossSilenceAndBackwardSeeks(60)",
    "AuthoredTracksDriveTwoBoundCharactersAcrossSilenceAndBackwardSeeks(120)",
    "InstalledTlMenuOffersMovementAndJumpWithoutBaking",
    "ManualStepsBlockAtTheWallAndReplayBothCharactersWithoutAllocating(37)",
    "ManualStepsBlockAtTheWallAndReplayBothCharactersWithoutAllocating(50)",
    "ManualStepsBlockAtTheWallAndReplayBothCharactersWithoutAllocating(60)",
    "ManualStepsBlockAtTheWallAndReplayBothCharactersWithoutAllocating(120)",
    "MutingOrLosingAnActorEndsTheReadBeforeAReusedBindingCanMove",
    "TeardownReleasesOnlyOwnedBodiesAndTheNextSessionGetsNewSlots",
    "TheEditorSampleBuildsTwoPyCharactersAndAWall",
]
PY_BODY_TESTS = [
    *(f"AuthoredBodiesMatchManualLoadsPulsesOptionsAndPlatformChannels({hz})" for hz in (37, 50, 60, 120)),
    "WrongRolesAndMissingPresetTablesFailBeforeTheFirstStep",
]
PY_PRESET_TESTS = [
    "SharingTracksUsesEachSceneBodysOwnShapeSlotsAndRetriesBlockedStanding",
    "BoxChannelsSelectLocalSlotsAndRestoreOnEmptyTicks",
    "SceneBodyRowsRoundTripSizeResponseAndBothLayerMasks",
]
PY_BODY_ROLES = ("Static", "Kinematic", "Dynamic", "Character")
PY_ROLE_TEST = "OrdinaryRoleChangeRetiresTheManualOwnerAndRequiresAFreshRole"
PY_SCENE_TESTS = [
    (
        "DirectorOwnershipRejectsASecondWriterAndRetiresInvalidActorsBeforeAnyNewSession",
        "DirectorPlaybackAndSeeksMatchTheCharacterSolverThroughAWallAndSilentTail",
    ),
    (
        "JointEndpointsMustBeDistinctAndRewiringRetiresOnlyTheActiveSession",
        "JointDirectorDrivesTwoIndependentTargetsAndReplaysHeldChannelsBeforeRebinding",
    ),
    (
        "PlatformerRequiresAnOptedInCharacterAndInteractRequiresAnAnchor",
        "PlatformerDirectorAndManualReplayAgreeAcrossRewindsMixedActorsAndSilentTicks",
    ),
    (
        "VehicleControlsRejectOrdinaryBoxesAndInvalidWheelSettings",
        "VehicleDirectorTargetsTwoCarsAndReplaysAfterInputGapsBackwardSeeksAndDisable",
    ),
    (
        "DirectorAndCharacterReaderRetireAnOrdinaryBodyAfterItsRoleChanges",
        *(f"{PY_ROLE_TEST}({old},{new})" for old in PY_BODY_ROLES for new in PY_BODY_ROLES if old != new),
    ),
]
PY_SCENE_GROUPS = {
    "b6948568c318272d7694d15e7f3e363b07b64e20": 0,
    "20faf637283e2cf3dee1712da5d5e219beca561b": 0,
    "8ca96cb15427b3d470ae2430816712d5f58fec47": 0,
    "9f47e57bdab8fd0718cfe13a5efab220c380714d": 0,
    "3284bc45445f2bd07e82b1819ef532569e93b890": 0,
    "4a958caa2db66180cca9e5b47a0983a01e2ca047": 0,
    "b19f111c404573a1d2d83d6021e60c7efaaa40f5": 0,
    "6cb57b3528533de0427dec4e3741e95cf58190fb": 0,
    "3fdda402d711ca857e357c444785b935745e730c": 1,
    "4749121deacc7ad7e72e269960751f85c2f0c8e3": 1,
    "6b551e6c64dba55f84e39d8998b16b195a1012fa": 1,
    "7d5cb5a7ff440da1adb6f4b66649ee1b163a24c6": 1,
    "ab419af1a0dbdd6e9c02a5e4df5d7543f3008657": 1,
    "216c35f123ea72b1f11b3f896b8e39009f3ac9da": 1,
    "5c59efee5c138c761dc1c7c9fb39ec4d1b3d35b7": 2,
    "135879158988a1afe12a804f5d2ba3fdf22687ff": 2,
    "17f653af24176d10da3509d69e73b25e85e487d1": 2,
    "b79ef9112859386c5b0942a90096e8b5d69c9b5c": 2,
    "2bd7f6d6e6bc6d11d1f68aad8db0136d188f3337": 2,
    "bd2fd147924edf7de5363873f5fc4c7c368d260f": 3,
    "791ce81cb9f232fa0a511d5a1fc60d327e28201d": 3,
    "5e667326b9a047ccbe221f4830eaf66ca6a76b08": 3,
    "dacdc27f9fe3ebef90916d650c6772fae851c72b": 3,
    "cfef7d9289494c33d2f878268677941a8efe486f": 3,
    "107f24bd90c8d3fc08584cca97d716d1755b189e": 3,
    "c8504d4cd3d3f18e1be84020a1fa66dc0d2212b6": 4,
}
ANIMATION_TESTS = [
    "PlayClipDeliversTheSelectedAssetToTheCharacterRequestOnce",
    "NativeGenerationTracksKeepTheirSourcesAndCharacterInTheBridgePlan",
    "NativeGenerationStepsHaveEditableSettingsAndAPlanner",
]
SA_ANIMATOR_TESTS = [
    "SA.AnimatorTimeline.Tests.AnimatorTimelineTests." + name for name in (
        "HierarchyMenuOpensTheBoundTimelineTwice",
        "RepeatedSetupPreservesTheAssignedGenericAvatar",
        "UndoNewDirectorWithoutEditingPrefabOrController",
        "ReuseParentDirectorAndUndoOnlyTheAddedBindingAndTrack",
        "ReopenSceneAndScrubARealClipInBothDirections",
        "RebindDisableAndDestroyLeaveIndependentCharacterPlaying",
    )
]
SA_TL_ANIMATOR_METHODS = {
    "SA.Tl.Tests.AnimatorClipContractTests.PlayUsesTheSharedClip": 1,
    "SA.Tl.Tests.AnimatorClipContractTests.ScrubUsesTheSharedClip": 1,
    "SA.Tl.Tests.AnimatorTrackTests.SameTypeTracksResolveDistinctSubclipsAfterReloadSeekPlayAndRelease": 4,
    "SA.Tl.Tests.AnimatorTrackTests.NestedAnimatorKeepsItsOwnRestAcrossBackwardSeekAndStop": 2,
    "SA.Tl.Tests.AnimatorTrackTests.SavingPreviewWritesRestAndPreservesControllerSkinAndMaterial": 1,
    "SA.Tl.Tests.AnimatorTrackTests.ExplicitLocalTargetImportsWhenBindingsAlreadyRouteToAnotherActor": 1,
    "SA.Tl.Tests.AnimatorTrackTests.AnimatorDrawerHintsPreserveZeroWeightAndSkipBlendSeconds": 2,
}
SA_REACTION_TESTS = ["SA.Tl.Reactions.Tests.ReactionDriveTests." + name for name in (
    "ARealReactionOnlyHitsOnLiveTicksAndRebindsToTheSelectedRig",
    "TheLatestSampleIsConsumedOnceAndTheWarmReceiverDoesNotAllocate",
    "AnotherActorsBodyIsRejectedBeforeChangingEitherRig",
    "NestedReceiverTakesTheRigBeforeTheOuterReceiverTicks",
    "NestedReceiverTakesTheRigAfterTheOuterReceiverTicks",
    "RestoringBeforeAnUnrelatedMovePreservesTheAuthoredDriveBaseline",
    "AnOverflowingTorqueDoesNotDeliverEvenTheFinitePartOfTheImpulse",
    "SavedReactionTrackRetainsItsPhysicsTargetAndExportsTheExistingPayload",
)]
EXPORT_METHODS = {
    "Studio.Authoring.Tests.JsonExportCatalogTests.InvalidIdentitiesAreExcluded": 12,
    "Studio.Authoring.Tests.JsonExportCatalogTests.DuplicateIdsDisableEveryClaimantAndKeepIndependentChoicesSorted": 1,
    "Studio.Authoring.Tests.JsonExportCatalogTests.LookupReusesTheWriterAndReadsTheCurrentContextWithoutWriting": 1,
    "Studio.Authoring.Tests.JsonExportCatalogTests.MissingNamesAndChangedIdsCannotPublish": 1,
    "Studio.Authoring.Tests.JsonExportCatalogTests.WarmLookupAndEligibilityChecksAllocateNothing": 1,
    "Studio.Authoring.Tests.JsonExportCatalogTests.CancellingOrLosingTheSelectionNeverCallsWrite": 1,
    "Studio.Authoring.Tests.JsonExportCatalogTests.ExistingFileAndEmptyFolderBothRefusePublication": 1,
    "Studio.Authoring.Tests.JsonExportCatalogTests.OnlyAnExistingAbsoluteParentIsAccepted": 1,
    "Studio.Authoring.Tests.JsonExportCatalogTests.AnEmptyExportIsRemoved": 1,
    "Studio.Authoring.Tests.JsonExportCatalogTests.AFailedWriterLeavesNoPartialExport": 1,
    "Studio.Authoring.Tests.JsonExportCatalogTests.OutputRequiresRealJson": 4,
    "Studio.Authoring.Tests.JsonExportCatalogTests.AValidUtf8PreambleIsPreserved": 1,
    "Studio.Authoring.Tests.JsonExportCatalogTests.InvalidUtf8InStringsOrKeysAndBadPreamblesAreRejected": 4,
    "Studio.Authoring.Tests.JsonExportCatalogTests.OneWrongEncodingRejectsTheEntireBatch": 1,
    "Studio.Authoring.Tests.JsonExportCatalogTests.ACompetingDestinationSurvivesTheFinalMove": 1,
    "Studio.Authoring.Tests.JsonExportCatalogTests.TheWriterGetsAnEmptyAbsoluteFolderAndPublishesOnce": 1,
    "Studio.Authoring.Tests.UnityDiscoveryTests.TypeCacheFindsTheTestWriterAndSharedCatalogRegistersOnlyPublicAdapters": 1,
}
TL_DIRECTOR_EDITOR_METHODS = {
    "DirectorExample.TlDirectorTests.InspectorEditRepairsMissingBindingAndRestoresReplacedTarget": 1,
    "DirectorExample.TlDirectorTests.MarkersWithoutAMixerExplainHowToActivatePlayback": 1,
    "DirectorExample.TlDirectorTests.SettingsThatNeedTheEntityHostExplainTheDirectorClock": 4,
    "DirectorExample.TlDirectorTests.ParameterChainCannotSilentlySampleTheLiteral": 1,
    "DirectorExample.TlDirectorTests.FixedLengthWrapStopsBeforeTheCutEvenWhenAClipContinues": 1,
    "DirectorExample.TlDirectorTests.LoopDeliversTheLastMarkerBeforeResetting": 1,
    "DirectorExample.TlDirectorTests.LongTrackReplaysEveryBoundaryAndMarkerWithoutWarmAllocations": 1,
    "DirectorExample.TlDirectorTests.NativeScrubMatchesTheEcsFadeFixtureAtEveryBoundaryAndAfterRewind": 1,
    "DirectorExample.TlDirectorTests.RebindingAndDestroyingTheOldTargetLeavesOneReceiver": 1,
    "DirectorExample.TlDirectorTests.MissingBindingNamesTheTypeAndHostAndCanBeRepaired": 1,
    "DirectorExample.TlDirectorTests.RootClockAndNativeStopRestoreTheCapturedPose": 1,
    "DirectorExample.TlDirectorTests.TwoObjectsShareAnAssetAndSwitchIndependentlyWithFreshClipFields": 1,
    "DirectorExample.TlDirectorTests.StoppingWithADisabledReceiverClearsItsPreviousPass": 1,
    "DirectorExample.TlDirectorTests.ADisabledBindingMissesMarkersAndAStoppedGraphReplaysFromZero": 1,
    "DirectorExample.TlDirectorTests.WarmForwardAndBackwardDirectorSweeps": 2,
    "DirectorExample.TlDirectorTests.WarmDirector": 1,
}
TL_AUTHORING_TESTS = [
    "DirectorExample.TlDirectorTests.TimelineMenuAndStudioWritePortableClipsAndMarkers",
    "DirectorExample.TlDirectorTests.StudioWritesSelectedHierarchyTimelines",
]
TL_DIRECTOR_PLAY_TESTS = [
    "DirectorExample.TlDirectorPlayTests.UnloadingTheOwnerReleasesAnExternalTargetAndReloadUsesFreshState",
    "DirectorExample.TlDirectorPlayTests.PauseSeekResumeDisableDestroyAndReplayBesideALiveDirector",
]
PACK_PLAY_TESTS = {
    TARGET: ("Tl.Target.Clips.GameObject.Play.Tests", "Tl.Targeting.Clips.Tests.GoesBackTests.", {
        "SetTargetGivesBackWhatWasThere": 1,
        "TwoWhoSetTheTargetOfOneAreUndoneOneByOne": 1,
        "MoveToGoesBackTheWayItCame": 4,
        "MoveToGoesBackInATurnedParent": 1,
    }),
    "com.tl.pack.stats": ("Tl.Unity.Pack.Stats.GameObject.Tests", "TlPacks.Stats.Tests.StatsGameObjectTests.", dict.fromkeys((
        "OneLiteralBuffMatchesAllSixHundredDotNetTicks",
        "AJumpOverAllFourTracksAndARewindRebuildOnlyTheCurrentPass",
        "ConsecutiveAndOneTickBuffsReleaseOnTheLastActiveTick",
        "OneOverlapOnATrackMakesOneWindowAndAnotherTrackAddsItsOwnBuff",
        "StopAndDisableClearOnlyTheBoundContributions",
        "ChangingTargetMidClipLeavesTheSecondDirectorOnItsOwnTrack",
        "WarmPoisonTicksAllocateNothing",
    ), 1)),
    "com.tl.pack.inventory": ("Tl.Unity.Pack.Inventory.GameObject.Tests", "TlPacks.Inventory.Tests.InventoryGameObjectTests.", dict.fromkeys((
        "LootRunReplaysThePortableAndEntityBagAtEveryStep",
        "CraftConsumesOnceAndProducesOnTheLastTickIncludingASingleTickClip",
        "FirstAndLastPickupsReachAMarkerOnlyReceiverExactlyOnce",
        "RebindingAGlobalMarkerLeavesNoItemsOnItsPreviousOwner",
        "ATrackMarkerAndCraftFollowTheirNewBindingAfterARebuild",
        "StoppingOneDirectorDoesNotClearAnotherReceiversItems",
        "ARowOfPickupsAloneExplainsTheMissingPlaybackTrack",
        "WarmCraftTicksAllocateNothing",
    ), 1)),
    UI: ("Tl.Ui.Director.Tests", "TlUi.Tests.TlUiDirectorTests.", dict.fromkeys((
        "RebindingClearsOneScreenAndSkipsHistoricalCommands",
        "TwoActorsOnOneDirectorStayIndependentAtTheEndOfEveryTick",
        "AnUnloadedScreenCanBeReplacedWithoutReplayingItsCommands",
        "AuthoredAndSlotTextRevealWholeSurrogatePairsAndRestoreOnStop",
        "RemovingAnUnrelatedReceiverDoesNotForgetCompletedHeldAnimation",
        "AnimateValueRestoresExactIntegerAfterClipAndStop",
        "WarmTicksThroughTheDirectorAllocateNothing",
        "DirectorMatchesThePortableScreenAndRestoresIt",
    ), 1)),
}
UI_BEFORE_PLAY_TESTS = {
    UI_CURRENT,
    "882f5031404ecd0c6079a29eb830d3df34bd606a",
    "f11118ef1b170a9b665975ea2909977e52d98f5f",
    "444dbb96d11f598c78010666367a140ebdcdcad9",
}
MOTION_PLAY_METHODS = {
    "TlPacks.Motion.Tests.MotionGameObjectTests." + method: count for method, count in (
        ("StepStartsWhereTheObjectStandsAndStaysThereAfterStop", 1),
        ("RebuildingOrRebindingInTheMiddleReplaysThePassInsteadOfAddingItTwice", 4),
        ("RebuildingAPlayingLoopNeverAddsAStepTwice", 2),
        ("ATimelineThatEndsByItselfLeavesTheObjectThereAndTheNextPlayGoesOn", 1),
        ("RewindReturnsToTheStartOfThePassInEitherTrackOrder", 4),
        ("GameMovementBetweenTwoTicksIsKept", 1),
        ("TheHighestPriorityMoveWinsInEitherTrackOrder", 2),
        ("TwoObjectsOnOneTimelineMoveOnTheirOwn", 1),
        ("ADisabledReceiverStaysWhereItIsAndGetsNoClips", 1),
        ("ALoopingStepCarriesOnWhileSpinAndScaleKeepTheirRest", 1),
        ("TintColorsItsOwnRenderersThroughABlockAndRewindClearsIt", 1),
        ("WarmTicksAllocateNothing", 1),
    )
}
TL_PLAIN_PLAY_TESTS = [
    "PlainGame.Tests.PlainPlayTests." + name for name in (
        "SixHundredStepScriptHashesLikeDotNet",
        "EventScriptRaisesTheSameCuesAsTheEcsHost",
        "TwoSessionsInOneDomainGiveTheSameHashAndInstallNoModule",
        "StartStopPauseAndRewindMoveOneRow",
        "ATimelineCueIsReadOnceAfterTheStepThatRaisedIt",
        "CrossScriptStompsTheAimedRowLikeTheEcsHost",
        "AWhistleOnOneRowStartsAStompOnTheNextRowWhichHitsTwoTicksLater",
        "GamePulsesAndClipsWriteTheRowColumns",
        "AStepAfterWarmUpAllocatesNothing",
        "TheRunnerStepsInFixedUpdateMovesATransformAndDisposesOnDestroy",
    )
]


def exact(names):
    return {"mode": "exact", "names": sorted(names)}


def required(fullnames):
    return {"mode": "required", "fullnames": sorted(fullnames)}


def required_methods(counts):
    return {"mode": "required_methods", "counts": dict(counts)}


def targeted_play_mode(assembly_name, tests):
    return "PlayMode", [assembly_name], [f"^{re.escape(name)}$" for name in tests], exact(tests)


def studio_tree_paths(revision, candidates):
    tree = subprocess.run(["git", "--no-replace-objects", "ls-tree", "-z", "--full-tree", revision, "--", *candidates],
                          cwd=ROOT, capture_output=True, encoding="utf-8", env={**os.environ, "GIT_NO_LAZY_FETCH": "1"})
    if tree.returncode:
        return None
    paths = []
    for entry in filter(None, tree.stdout.split("\0")):
        header, path = entry.split("\t", 1)
        mode, kind, _ = header.split()
        if kind != "blob" or mode not in {"100644", "100755"}:
            raise ValueError(f"Studio {revision} has no regular source file at {path}")
        paths.append(path)
    return paths


def studio_lacks_py_test(revision, method):
    search = subprocess.run(["git", "--no-replace-objects", "grep", "-qwF", method, revision, "--", PY_TIMELINE_ROOT],
                            cwd=ROOT, capture_output=True, env={**os.environ, "GIT_NO_LAZY_FETCH": "1"})
    return search.returncode == 1


def verify_py_driving_fixture(revision):
    paths = studio_tree_paths(revision, PY_DRIVING_FIXTURES)
    if paths is None or len(paths) != 1:
        raise ValueError(f"Could not verify Py Driving tests at Studio {revision}. "
                         f"Expected exactly one supported fixture in the selected Studio commit, "
                         f"found {', '.join(paths) if paths else 'none available'}.")
    fixture = subprocess.run(["git", "--no-replace-objects", "cat-file", "blob", f"{revision}:{paths[0]}"],
                             cwd=ROOT, capture_output=True, encoding="utf-8", env={**os.environ, "GIT_NO_LAZY_FETCH": "1"})
    if fixture.returncode:
        raise ValueError(f"Could not verify Py Driving tests at Studio {revision}. "
                         f"Read {paths[0]} from the selected Studio commit. {fixture.stderr.strip()}")
    methods = [test.rpartition(".")[2] for test in PY_DRIVING_TESTS]
    missing = [method for method in methods if not re.search(rf"\bpublic\s+(?:\w+\s+)*{method}\s*\(", fixture.stdout)]
    if missing:
        raise ValueError(f"Could not verify Py Driving tests at Studio {revision}. Missing methods: {', '.join(missing)}")


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def write(path, data):
    path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")


def pins():
    tree = subprocess.check_output(["git", "ls-tree", "HEAD:libs"], cwd=ROOT, text=True)
    revisions = {name: entry.split()[2] for entry, name in
                 (line.split("\t") for line in tree.splitlines() if line.startswith("160000 "))}
    revisions["studio"] = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    return revisions


def consumer_pins(recorded, overrides, negative_sa):
    revisions = recorded.copy()
    revisions.update(overrides)
    if "tl" in overrides and revisions["tl"] not in TL_LEGACY_PINS:
        revisions.setdefault(UI_REPO, UI_CURRENT)
    elif "tl" in overrides and UI_REPO not in overrides:
        revisions.pop(UI_REPO, None)
    if negative_sa:
        revisions["sa"] = SA_BEFORE_MENU
    return revisions


def require_reaction(case, revisions, enabled):
    if case == SA_REACTION_CASE and not enabled:
        raise ValueError("Reaction GameObject requires --sa-reaction-gameobject")
    if enabled and case not in {"matrix", "sa-tl", "together", SA_REACTION_CASE}:
        raise ValueError("--sa-reaction-gameobject requires matrix, sa-tl, together or sa-reaction-gameobject")
    if enabled and (revisions["sa"] not in SA_REACTION_PINS or revisions["tl"] not in TL_REACTION_PINS):
        raise ValueError("Reaction GameObject requires a verified SA and Tl revision")


def consumer_cases(case, revisions, reaction_gameobject=False):
    require_reaction(case, revisions, reaction_gameobject)
    if case != "matrix":
        return [case]
    supported = list(CASES)
    if reaction_gameobject:
        supported.append(SA_REACTION_CASE)
    if revisions["tl"] == TL_BEFORE_LIFT:
        supported.remove("tl-pure")
    if revisions["sa"] in SA_WITHOUT_ANIMATOR:
        supported.remove("sa-animator")
    if revisions["tl"] in TL_LEGACY_PINS:
        supported.remove("tl-authoring")
        supported.remove("py-tl-pure")
        return supported
    studio = revisions["studio"]
    readers = studio_tree_paths(studio, PY_CHARACTER_READERS)
    if readers and len(readers) != 1:
        raise ValueError(f"Expected exactly one CharacterTimeline reader at Studio {studio}, found {', '.join(readers)}.")
    if readers == [] or (readers is None and studio == pins()["studio"]):
        supported.remove("py-tl-pure")
    return supported


def case_packages(case, revisions, animator_bridge=False, reaction_gameobject=False):
    require_reaction(case, revisions, reaction_gameobject)
    if case == SA_REACTION_CASE:
        return [TL, SA + ".tl", SA_TL_REACTION]
    names = list(CASES[case][0])
    if reaction_gameobject and case in {"sa-tl", "together"}:
        names.append(SA_TL_REACTION)
    if case == "tl-pure" and revisions["tl"] == TL_BEFORE_LIFT:
        raise ValueError(
            f"Case tl-pure requires a Tl revision with optional Entities and GameObject playback; {TL_BEFORE_LIFT} requires Entities"
        )
    if case == "py-tl-pure" and revisions["tl"] in TL_LEGACY_PINS:
        raise ValueError("Case py-tl-pure requires Tl GameObject track targets and a Studio revision with Py scene playback")
    if case == "tl-authoring" and revisions["tl"] in TL_LEGACY_PINS:
        raise ValueError("Case tl-authoring requires the Studio JSON tests introduced in Tl f9a94afd")
    if case == "sa-animator" and revisions["sa"] in SA_WITHOUT_ANIMATOR:
        raise ValueError(
            f"Case sa-animator requires an SA revision containing {SA_ANIMATOR}; {revisions['sa']} predates it"
        )
    if case == "together" and revisions["sa"] in SA_WITHOUT_ANIMATOR:
        names = [name for name in names if name != SA_ANIMATOR]
    if animator_bridge and revisions["sa"] in SA_WITHOUT_ANIMATOR:
        raise ValueError(f"SA {revisions['sa']} predates {SA_TL_ANIMATOR}")
    if not animator_bridge and revisions["sa"] in SA_BEFORE_BRIDGE and SA_TL_ANIMATOR in names:
        names.remove(SA_TL_ANIMATOR)
    if TARGET in names and revisions["tl"] in TL_BEFORE_ACTOR_SUITES:
        names.remove(TARGET)
    return names


def addresses(names, revisions):
    paths = read(ROOT / "Packages/manifest.json")["dependencies"]
    bundled_ui = UI_REPO not in revisions and revisions["tl"] in TL_LEGACY_PINS
    urls = {}
    for name in names:
        if name in {BODY + ".timeline", EXPORTER}:
            repo, path = "studio", "Packages/" + name
        elif name in {UI, UNITY_UI} and bundled_ui:
            repo, path = "tl", "unity/" + name
        elif name in paths:
            repo, _, path = paths[name].removeprefix("file:../libs/").partition("/")
        else:
            repo, path = EXTRA_PATHS[name]
        revision = revisions[repo]
        subfolder = f"?path=/{path}" if path else ""
        urls[name] = f"https://github.com/IAFahim/{repo}.git{subfolder}#{revision}"
    return urls


def has_foot_ik(urls):
    if TL not in urls or SA + ".tl" not in urls or SA + ".reactions" not in urls:
        return False
    revision = urls[SA + ".tl"].rpartition("#")[2]
    if not revision or revision != urls[SA + ".reactions"].rpartition("#")[2]:
        raise ValueError("SA Timeline and Reactions must use the same SA revision")
    return revision not in SA_BEFORE_FOOT_IK


def menu_entries(urls, visible=False):
    if TL not in urls:
        return []
    installed = []
    for row in read(PROBES / "menus.json"):
        operation = row[0]
        if operation == LIFT and before_lift(urls):
            continue
        if operation == VISIBLE and not (visible or has_visible(urls)):
            continue
        if operation == "SA.Tl.TimelineFootIKClip" and not has_foot_ik(urls):
            continue
        if operation.startswith("Tl.Pack.Influence."):
            if BOND not in urls or urls[BOND].rpartition("#")[2] in BOND_LEGACY_PINS:
                continue
            package = BOND
        elif operation.startswith("Tl.Pack."):
            package = "com.tl.pack." + PACKS[operation.split(".")[2]]
        elif operation.startswith("Tl.Ui."):
            package = UI
        elif operation.startswith("Tl.Targeting."):
            package = TARGET
        elif operation.startswith("Tl.Unity."):
            package = TL
        else:
            package = MENUS[operation.split(".")[0]]
        if package in urls:
            installed.append(row)
    return installed


def has_visible(urls):
    return urls[TL].split("#")[-1] not in TL_BEFORE_VISIBLE


def before_lift(urls):
    return urls[TL].endswith("#" + TL_BEFORE_LIFT)


def kinds_expected(urls, visible=False):
    inventory = read(PROBES / "kinds.json")
    if before_lift(urls):
        return required(inventory["legacy"])
    if urls[TL].endswith("#" + TL_WITH_LIFT):
        return required(inventory["legacy"] + inventory["fixed_length"])
    names = inventory["legacy"] + inventory["fixed_length"] + inventory["export_sidecar"]
    if visible or has_visible(urls):
        fixture = "Tl.Unity.Tracks.Tests.TlTimelineTests."
        if not urls[TL].endswith(("#" + TL_VISIBLE_PLAYBACK, "#" + TL_VISIBLE_PREVIEW)):
            names.append(fixture + "VisibleReportsTheGraphicsRequirementOnlyForEntities")
        if not urls[TL].endswith("#" + TL_VISIBLE_PREVIEW):
            names.append(fixture + "VisibleFollowsItsOwnSlotWhenAnEarlierTimelineFailsToBake")
        names += [fixture + method for method in (
            "VisibleScrubbingRestoresAfterThePreviewSessionEnds",
            "VisibleBakesIndependentWindowsAndCombinesOverlappingTracksOnTheBoundActor",
        )]
    revision = urls[TL].split("#")[-1]
    if revision not in TL_LEGACY_PINS:
        names.remove("Tl.Unity.Tracks.Tests.TlTimelineTests.UnityAuthoringStaysAtSixtyTicksPerSecond")
        names += inventory["project_clock"]
        if revision not in TL_WITHOUT_CLIP_SOURCE:
            names += inventory["clip_source"]
            if revision != TL_CLIP_SOURCE:
                names += inventory["actor_selection"]
    return required(names)


def pack_play_tests(urls):
    if TL not in urls or urls[TL].rpartition("#")[2] in TL_BEFORE_PACK_PLAY_TESTS:
        return {}
    return {name: tests for name, tests in PACK_PLAY_TESTS.items() if name in urls
            and not (name == UI and urls[UI].rpartition("#")[2] in UI_BEFORE_PLAY_TESTS)}


def assembly(project, name, references, editor, *sources):
    folder = project / "Assets" / name
    folder.mkdir()
    defines = []
    if name in ("Menus", "PureMenus"):
        defines.append(dict(name="Unity", expression="7000.0.0a23", define="STUDIO_COMPILATION_PROJECTS"))
    if name == "Menus":
        defines.extend(dict(name="com.tl.pack." + pack, expression="", define="HAS_" + pack.upper())
                       for pack in ("motion", "inventory"))
    write(folder / (name + ".asmdef"), dict(name=name,
          references=references + ["UnityEngine.TestRunner", "UnityEditor.TestRunner"],
          includePlatforms=["Editor"] if editor else [], allowUnsafeCode=True,
          overrideReferences=True, precompiledReferences=["nunit.framework.dll"],
          autoReferenced=False, defineConstraints=["UNITY_INCLUDE_TESTS"],
          versionDefines=defines))
    for probe in sources:
        source = PROBES / (probe + ".cs")
        (folder / source.name).write_bytes(source.read_bytes())


def prepare(project, case, urls, references, visible=False):
    manifest = project / "Packages/manifest.json"
    data = read(manifest)
    dependencies = data["dependencies"]
    if URP not in dependencies:
        raise ValueError(f"Expected Universal 3D template in {project}")
    dependencies.setdefault("com.unity.test-framework", "1.9.0")
    dependencies.update(UNITY_DEPS.get(case, {}))
    dependencies.update(urls)
    for forbidden in FORBIDDEN_UNITY.get(case, ()):
        if forbidden in dependencies:
            raise ValueError(f"Case {case} must not depend on {forbidden}")
    for name, value in dependencies.items():
        if (not name.startswith("com.unity.") and name not in urls) or value.startswith("file:"):
            raise ValueError(f"Unexpected template dependency {name}={value}")
    (project / "expected-packages.txt").write_text("\n".join(urls), encoding="utf-8")
    editor = project / "Assets/Editor"
    editor.mkdir(exist_ok=True)
    (editor / "ImportCheck.cs").write_bytes((PROBES / "ImportCheck.cs").read_bytes())
    suites = []
    data["testables"] = []
    if case == "kinds":
        data["testables"].append(TL)
        suites.append(("EditMode", ["Tl.Unity.Tracks.Tests", "Tl.Unity.Record.Tests"],
                       ["Tl.Unity.Tracks.Tests.TlTimelineTests",
                        "Tl.Unity.Tracks.Tests.TlTimelineSnapshotTests", RECORDER],
                       kinds_expected(urls, visible)))
        if urls[TL].split("#")[-1] not in TL_LEGACY_PINS | TL_WITHOUT_CLIP_SOURCE:
            suites[0][2].append(TL_CLIP_FIXTURE)
    if TL in urls and case != "kinds":
        entries = menu_entries(urls, visible)
        write(project / "menus.json", entries)
    if case in {"tl-pure", "tl-authoring", "py-tl-pure"}:
        names = [*PURE_MENU_TESTS, *(row[0] for row in entries if row[0] != LIFT)]
        assembly(project, "PureMenus", PURE_TRACKS, True, "PureTimelineTests", "MenuInventory")
        suites.append(("EditMode", ["PureMenus"], [], exact(names)))
        if case == "py-tl-pure":
            data["testables"].append(BODY + ".timeline")
            revision = urls[BODY + ".timeline"].split("#")[-1]
            tests = list(PY_CHARACTER_TESTS)
            if revision not in PY_CHARACTER_ONLY:
                tests.extend(PY_BODY_TESTS)
            if revision not in PY_BEFORE_PRESETS:
                tests.extend(PY_PRESET_TESTS)
                groups = PY_SCENE_GROUPS.get(revision, len(PY_SCENE_TESTS) - studio_lacks_py_test(revision, PY_ROLE_TEST))
                for group in PY_SCENE_TESTS[:groups]:
                    tests.extend(group)
            suites.append(("PlayMode", ["Py.Timeline.GameObject.Tests"], [], exact(tests)))
        else:
            data["testables"].append(TL)
    if case in {"tl-pure", "tl-authoring"}:
        director = ["Tl.Unity.Director.Editor.Tests"]
        authoring = [f"^{re.escape(name)}$" for name in TL_AUTHORING_TESTS] if urls[TL].split("#")[-1] not in TL_LEGACY_PINS else []
        if case == "tl-authoring":
            suites.append(("EditMode", director, authoring, exact(TL_AUTHORING_TESTS)))
        else:
            editor_methods = TL_DIRECTOR_EDITOR_METHODS.copy()
            play_tests = list(TL_DIRECTOR_PLAY_TESTS)
            if VISIBLE in names:
                editor_methods["DirectorExample.TlDirectorTests.VisibleSerializedWindowsScrubReversiblyWithoutWarmAllocations"] = 1
                play_tests.append("DirectorExample.TlDirectorPlayTests.VisibleLoopsSixTimesAndRestoresTheBoundHierarchy")
            if authoring:
                editor_methods.update({
                    "DirectorExample.TlDirectorTests.AReopenedPrefabResolvesItsOwnTargetOnEachInstance": 1,
                    "DirectorExample.TlDirectorTests.BoundVisibilityRewindsWithFractionalPresentationAndRestoresOnStop": 1,
                    "DirectorExample.TlDirectorTests.ExplicitTargetSkipsDisabledAndDestroyedActorsAndClearRestoresLocalBinding": 1,
                    "DirectorExample.TlDirectorTests.FractionalPresentationResolvesEachReceiverAndOverlappingWindow": 1,
                    "DirectorExample.TlDirectorTests.NativeBindingsSeparateTwoHeightTracksAndRestoreOnRebuildAndStop": 1,
                    "DirectorExample.TlDirectorTests.ProjectRateBareReimportKeepsNestedTracksAndMarkersOnTheirOwnClocks": 1,
                    "DirectorExample.TlDirectorTests.ProjectRateRefreshesAnAlreadyBoundDirectorAfterEdits": 1,
                    "DirectorExample.TlDirectorTests.ProjectRateReplaysMarkersOnceOnSeekPauseAndRewind": 3,
                    "DirectorExample.TlDirectorTests.SkippedReceiverRebasesWithoutRedeliveringGameplay": 2,
                    "DirectorExample.TlDirectorTests.WarmForwardAndBackwardDirectorSweeps": 4,
                    "DirectorExample.TlDirectorTests.WarmOptedInSeekAllocatesNothing": 1,
                })
                play_tests.extend([
                    "DirectorExample.TlDirectorPlayTests.LogicalApplyUsesTheDeliveringSequenceRateOnSharedAndReboundActors",
                    "DirectorExample.TlDirectorPlayTests.IndependentDirectorsDriveSharedTracksAcrossSeekRebindAndStop",
                ])
                revision = urls[TL].split("#")[-1]
                if revision not in TL_WITHOUT_CLIP_SOURCE:
                    editor_methods["DirectorExample.TlDirectorTests.ATrackNamesTheComponentThatReceivesItsClips"] = 1
                    if revision != TL_CLIP_SOURCE:
                        editor_methods["DirectorExample.TlDirectorTests.ATrackThatPicksItsObjectReachesTheReceiverOnIt"] = 1
            suites.append(("EditMode", director, ["!" + name for name in authoring], required_methods(editor_methods)))
            suites.append(("PlayMode", ["Tl.Unity.Director.Tests"], [], required(play_tests)))
            suites.append(("PlayMode", ["Tl.Unity.Plain.Tests"], [], required(TL_PLAIN_PLAY_TESTS)))
    if EXPORTER in urls:
        data["testables"].append(EXPORTER)
        suites.append(("EditMode", ["Studio.Authoring.Editor.Tests"], [], required_methods(EXPORT_METHODS)))
    if SA in urls:
        data["testables"].append(SA)
    if SA_ANIMATOR in urls:
        data["testables"].append(SA_ANIMATOR)
        suites.append(("EditMode", ["SA.AnimatorTimeline.Tests"], [], required(SA_ANIMATOR_TESTS)))
    if SV in urls:
        data["testables"].append(SV)
        suites.append(("EditMode", ["Sv.Unity.V4.Tests"], [HEALTH], exact([HEALTH])))
    if "com.humanoid.clips" in urls:
        assembly(project, "Models", ["HumanoidClips.Editor"], True, "Models")
        suites.append(("EditMode", ["Models"], [], exact(["ImportedMotion"])))
    if TL in urls and case not in {"kinds", "tl-pure", "tl-authoring", "py-tl-pure", SA_REACTION_CASE}:
        expected = ["EveryInstalledTimelineOperationHasAnAuthoringCase", *(row[0] for row in entries)]
        if "com.tl.pack.motion" in urls:
            expected.append("ExportAndReplayFollowTheReopenedMoveAfterRebinding")
        if "com.tl.pack.inventory" in urls:
            expected.append("InventoryPickupPersistsAsAMarker")
        assembly(project, "Menus", TRACKS, True, "TimelineMenuTests", "MenuInventory")
        suites.append(("EditMode", ["Menus"], [], exact(expected)))
        if SA + ".tl" in urls and "com.sa.inbetween.sa.timeline" in urls:
            assembly(project, "Animation", ["Menus", *TRACKS, *ANIMATION], True, "AnimationTimelineTests")
            suites.append(("EditMode", ["Animation"], [], exact(ANIMATION_TESTS)))
    if SA_TL_REACTION in urls:
        data["testables"].append(SA_TL_REACTION)
        suites.append(("EditMode", ["SA.Tl.Reactions.GameObject.Tests"], [], required(SA_REACTION_TESTS)))
    if TL_MOTION in urls:
        data["testables"].append(TL_MOTION)
        suites.append(("PlayMode", ["Tl.Unity.Pack.Motion.GameObject.Tests"], [], required_methods(MOTION_PLAY_METHODS)))
    played = pack_play_tests(urls)
    if played:
        data["testables"].extend(played)
        suites.append(("PlayMode", [assembly for assembly, _, _ in played.values()], [], required_methods(
            {prefix + method: count for _, prefix, counts in played.values() for method, count in counts.items()})))
    if SA_TL_ANIMATOR in urls:
        data["testables"].append(SA_TL_ANIMATOR)
        suites.append(("EditMode", ["SA.Tl.Animator.Tests"], [], required_methods(SA_TL_ANIMATOR_METHODS)))
    if TL in urls and urls[TL].rpartition("#")[2] not in TL_BEFORE_ACTOR_SUITES:
        if case in {"bond-tl", "together"} and urls[BOND].rpartition("#")[2] not in BOND_LEGACY_PINS:
            data["testables"].append(BOND)
            suites.append(targeted_play_mode("Bond.Unity.Timeline.GameObject.Tests", BOND_ACTOR_TESTS))
        if case in {"inp-tl", "together"} and urls[INPUT + ".tl"].rpartition("#")[2] not in INPUT_BEFORE_ACTOR_TESTS:
            data["testables"].append(INPUT + ".tl")
            suites.append(targeted_play_mode("Inp.Timeline.Director.Tests", INPUT_ACTOR_TESTS))
        if case in {"py-tl", "together"} and urls[BODY].rpartition("#")[2] != PY_CURRENT:
            studio_revision = urls[BODY + ".timeline"].rpartition("#")[2]
            if studio_revision not in PY_STUDIO_BEFORE_SHAPE_TEST:
                verify_py_driving_fixture(studio_revision)
                data["testables"].append(BODY + ".timeline")
                suites.append(targeted_play_mode("Py.Timeline.Tests", PY_DRIVING_TESTS))
    if SA in urls:
        suites.append(("EditMode", ["SA.Tests"], [RIG], exact([RIG])))
    probes = sorted(PROBES_PLAY.keys() & set(references))
    if probes:
        assembly(project, "Consumer", references, False, *probes)
        suites.append(("PlayMode", ["Consumer"], [], exact([PROBES_PLAY[p] for p in probes])))
    if not suites:
        raise ValueError(f"No effect contract for {case}")
    write(manifest, data)
    return suites


def check_lock(packages, urls, required_unity=(), forbidden_unity=()):
    for name, url in urls.items():
        item = packages.get(name, {})
        if (item.get("source") != "git" or item.get("version") != url
                or item.get("hash") != url.split("#")[1]):
            raise ValueError(f"Expected {name} from {url}, got {item}")
    for name in required_unity:
        if name not in packages:
            raise ValueError(f"Missing required Unity package {name} in lock file")
    for name in forbidden_unity:
        if name in packages:
            raise ValueError(f"Forbidden Unity package {name} resolved in lock file: {packages[name]}")
    for name, item in packages.items():
        if item.get("source") in {"local", "local-tarball", "embedded"} or (
                not name.startswith("com.unity.") and name not in urls):
            raise ValueError(f"Unexpected dependency {name}: {item}")


def check_nunit_summary(suite, path):
    outcomes = Counter(test.get("result") for test in suite.iter("test-case"))
    result = suite.get("result")
    if result != "Passed" and (outcomes or result not in ("Skipped", "Skipped:Ignored")):
        raise ValueError(f"Failed NUnit test suites in {path}: {suite.attrib}")
    for key in ("total", "passed", "failed", "skipped", "inconclusive"):
        if suite.tag == "test-suite" and key not in suite.attrib:
            continue
        value = suite.get(key, "")
        if not re.fullmatch("[0-9]+", value):
            raise ValueError(f"Missing or invalid NUnit summary counts in {path}: {key}={value!r}")
        count = outcomes.total() if key == "total" else outcomes[key.capitalize()]
        if int(value) != count:
            raise ValueError(f"NUnit summary and test cases disagree in {path}: {key}={value}, found {count}")


def results(path, expected):
    report = ET.parse(path).getroot()
    if report.tag != "test-run":
        raise ValueError(f"Expected an NUnit test-run in {path}, found {report.tag}")
    if report.get("result") != "Passed":
        raise ValueError(f"Unsuccessful suite in {path}: {report.attrib} {report.findtext('.//failure/message')}")
    for node in report.iter():
        if node is report or node.tag == "test-suite":
            check_nunit_summary(node, path)
        elif node.tag == "failure":
            raise ValueError(f"Unexpected NUnit failure in {path}: {node.findtext('message')}")
        elif node.tag == "test-run" or any(child.tag in ("test-case", "test-suite") for child in node):
            raise ValueError(f"Invalid NUnit test hierarchy at {node.tag} in {path}")
    tests = report.findall(".//test-case")
    if any(not test.get("name", "").strip() or not test.get("fullname", "").strip() for test in tests):
        raise ValueError(f"NUnit test case missing name or fullname in {path}")
    failed = [t.get("fullname") for t in tests if t.get("result") != "Passed"]
    names = sorted(t.get("name") for t in tests)
    actual = sorted(t.get("fullname") for t in tests)
    if not tests or failed or len(set(actual)) != len(tests):
        raise ValueError(f"Expected {expected}, found {names}, failed or skipped {failed}: {path}")
    if not isinstance(expected, dict):
        raise ValueError(f"Expected structured test expectation, got {expected!r}")
    mode = expected.get("mode")
    if mode == "exact":
        wanted = sorted(expected["names"])
        if names != wanted and actual != wanted:
            raise ValueError(f"Expected {wanted}, found {names}: {path}")
    elif mode == "required":
        missing = sorted(set(expected["fullnames"]) - set(actual))
        if missing:
            raise ValueError(f"Missing required tests {missing} in {path}; found {actual}")
    elif mode == "required_methods":
        counts = {}
        for test in tests:
            classname = test.get("classname", "")
            methodname = test.get("methodname", "")
            if not classname.strip() or not methodname.strip():
                raise ValueError(f"Test case missing classname or methodname in {path}: {test.attrib}")
            key = classname + "." + methodname
            counts[key] = counts.get(key, 0) + 1
        short = {
            method: (counts.get(method, 0), minimum)
            for method, minimum in expected["counts"].items()
            if counts.get(method, 0) < minimum
        }
        if short:
            raise ValueError(f"Missing or short required test methods {short} in {path}; found {counts}")
    else:
        raise ValueError(f"Unknown expectation mode {mode!r}")
    print(f"{len(names)} passed, 0 skipped: {names}")


def diagnostics(log, urls):
    failures = set()
    external = set()
    for line in log.read_text(errors="replace").splitlines():
        if re.search(r"\berror (?:[A-Z]+\d+|:)|Scripts have compiler errors|Compilation failed", line):
            failures.add(line)
        elif re.search(r"\bwarning [A-Z]+\d+:", line):
            package = re.search(r"(?:^|/)(?:Library/PackageCache|Packages)/(com\.unity\.[^/@(]+)"
                                r"|^/?(com\.unity\.[^/@(]+)@[^/]+/",
                                line.replace("\\", "/"))
            if package and (package[1] or package[2]) not in urls:
                external.add(line)
            else:
                failures.add(line)
    if external:
        print(f"{len(external)} external Unity package warnings in {log}", flush=True)
        for line in sorted(external):
            print(line, flush=True)
    return sorted(failures)


def run(editor, root, case, revisions, visible=False, animator_bridge=False, reaction_gameobject=False):
    names = case_packages(case, revisions, animator_bridge, reaction_gameobject)
    references = [] if case == SA_REACTION_CASE else CASES[case][1]
    urls = addresses(names, revisions)
    required_unity = UNITY_DEPS.get(case, {})
    forbidden_unity = FORBIDDEN_UNITY.get(case, ())
    print(json.dumps(urls, indent=2), flush=True)
    project = root / case
    project.mkdir()
    templates = editor.parent / "Data/Resources/PackageManager/ProjectTemplates"
    candidates = list(templates.glob("com.unity.template.urp-blank*.tgz"))
    if not candidates:
        raise ValueError(f"Missing Universal 3D template under {templates}")
    template = max(candidates, key=lambda path: tuple(map(int, re.findall(r"\d+", path.name))))

    def unity(stage, *args):
        log = root / f"{case}-{stage}.log"
        print(stage, log, flush=True)
        command = [editor, "-batchmode", "-nographics", "-logFile", log, *args]
        code = subprocess.run(command, timeout=1800, stdin=subprocess.DEVNULL).returncode
        errors = diagnostics(log, urls)
        if code or errors:
            raise ValueError(f"{stage} exited {code}: {errors[:8]} in {log}")
        if "-runTests" in args and "Csc Tl.Generated.Menus.Editor.dll" in log.read_text(errors="replace"):
            raise ValueError(f"Generated Timeline menus compiled during {stage} instead of import: {log}")

    unity("create", "-quit", "-createProject", project, "-cloneFromTemplate", template)
    suites = prepare(project, case, urls, references, visible)
    unity("import", "-projectPath", project, "-executeMethod", "ImportCheck.Run")
    import_log = (root / f"{case}-import.log").read_text(errors="replace")
    if "Editor settled after " not in import_log or "Consumer imports verified" not in import_log:
        raise ValueError(f"No settled package import receipt for {case}")
    check_lock(read(project / "Packages/packages-lock.json")["dependencies"], urls, required_unity, forbidden_unity)
    def verify(stage, platform, assemblies, filters, expected, *options):
        xml = root / f"{case}-{stage}.xml"
        selectors = ["-testFilter", ";".join(filters)] if filters else []
        unity(stage, "-projectPath", project, "-runTests", "-testPlatform", platform,
              "-assemblyNames", ";".join(assemblies), "-testResults", xml, *selectors, *options)
        check_lock(read(project / "Packages/packages-lock.json")["dependencies"], urls, required_unity, forbidden_unity)
        results(xml, expected)

    for platform, assemblies, filters, expected in suites:
        if case == "kinds" and RATE_SCRATCH in expected["fullnames"]:
            settings = project / "ProjectSettings/TlSettings.asset"
            assets = project / "Assets"
            if settings.exists() or any(path.suffix.lower() == ".playable" for path in assets.rglob("*")):
                raise ValueError(f"Refusing -tlRateScratch in a project with existing Tl settings or timelines: {project}")
            selector = f"^{re.escape(RATE_SCRATCH)}$"
            verify("ProjectRateScratch", platform, assemblies, [selector], exact([RATE_SCRATCH]), "-tlRateScratch")
            filters = [*filters, "!" + selector]
            expected = required(name for name in expected["fullnames"] if name != RATE_SCRATCH)
        verify(assemblies[0], platform, assemblies, filters, expected)


@contextmanager
def unity_lock(directory):
    lock = ROOT / (directory or os.environ.get("STUDIO_UNITY_LOCK") or "Logs/s/unity.lock")
    try:
        lock.parent.mkdir(parents=True, exist_ok=True)
        lock.mkdir()
    except FileExistsError:
        raise SystemExit(f"Unity lock already in use at {lock}. Check for active Studio commands and Unity processes.") from None
    owner = Path(tempfile.mkdtemp(prefix="upm-", dir=lock))
    try:
        yield
    finally:
        try:
            owner.rmdir()
            lock.rmdir()
        except OSError as error:
            raise SystemExit(f"Could not release the Unity lock at {lock}: {error}") from None


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("case", choices=[*CASES, SA_REACTION_CASE, "matrix"])
    parser.add_argument("--editor", required=True, type=Path)
    parser.add_argument("--lock", type=Path,
                        help="Unity lock directory (default: STUDIO_UNITY_LOCK or Logs/s/unity.lock, relative to Studio)")
    parser.add_argument("--output", type=Path)
    parser.add_argument("--pin", action="append", default=[], metavar="REPO=SHA")
    parser.add_argument("--visible", action="store_true", help="Require Object/Visible even for a legacy Tl pin")
    parser.add_argument("--sa-tl-animator", action="store_true", help="Require SA Tl Animator even for a legacy SA pin")
    parser.add_argument("--sa-reaction-gameobject", action="store_true")
    parser.add_argument("--negative-sa", action="store_true")
    args = parser.parse_args()
    if args.negative_sa and args.sa_tl_animator:
        parser.error("The SA negative control predates the Animator bridge")
    if args.negative_sa and args.case != "sa-tl":
        parser.error("--negative-sa requires sa-tl")
    recorded = pins()
    overrides = {}
    for pin in args.pin:
        repo, _, revision = pin.partition("=")
        if (repo not in recorded and repo != UI_REPO) or not re.fullmatch("[0-9a-f]{40}", revision):
            parser.error(f"Expected repository name and full commit ID: {pin}")
        if repo in overrides and overrides[repo] != revision:
            parser.error(f"Conflicting pin revisions for {repo}: {overrides[repo]} and {revision}")
        overrides[repo] = revision
    revisions = consumer_pins(recorded, overrides, args.negative_sa)
    selected = consumer_cases(args.case, revisions, args.sa_reaction_gameobject)
    with unity_lock(args.lock):
        root = Path(tempfile.mkdtemp(prefix="consumer-", dir=args.output)).resolve()
        print(root, flush=True)
        print(f"Studio checkout {recorded['studio']}", flush=True)
        for repo, revision in revisions.items():
            if revision != recorded.get(repo):
                print(f"{repo} recorded {recorded.get(repo, 'unrecorded')}, installing {revision}", flush=True)
        if args.negative_sa:
            print(f"SA negative control at {revisions['sa']}", flush=True)
        for case in selected:
            if args.sa_reaction_gameobject and case in {"sa-tl", "together", SA_REACTION_CASE}:
                run(args.editor.resolve(), root, case, revisions, args.visible, args.sa_tl_animator, reaction_gameobject=True)
            else:
                run(args.editor.resolve(), root, case, revisions, args.visible, args.sa_tl_animator)
            print(f"PASS {case}", flush=True)


if __name__ == "__main__":
    main()
