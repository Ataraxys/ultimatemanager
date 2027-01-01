using SQLitePCL;
using UltimateManager.Application.Abstractions;
using System.Text.Json;
using System.IO.Compression;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Models.Backup;
using UltimateManager.Services;
using UltimateManager.Infrastructure.Persistence.Meetings;
using UltimateManager.ViewModels;
using UltimateManager.Views;

raw.SetProvider(new SQLite3Provider_e_sqlite3());

var tests = new (string Name, Func<Task> Test)[]
{
    ("EDIT_01_SHARED_SESSION_SNAPSHOT_LOCKS_ROLLBACK", TestSharedEditingSession),
    ("EDIT_02_DRAFT_VALUES_USE_FIELD_IDS_ONLY", TestDraftValuesUseStableFieldIds),
    ("DRAG_01_BLOCK_TARGET_RULES", TestDragBlockTargetRules),
    ("DRAG_02_FIELD_SIBLING_RULES", TestDragFieldSiblingRules),
    ("DRAG_03_BLOCK_END_RULES", TestDragBlockEndRules),
    ("DRAG_04_END_RESETS_SESSION", TestDragEndResetsSession),
    ("DRAG_05_PAGE_TARGET_RULES", TestDragPageTargetRules),
    ("DRAG_06_CONCURRENT_SESSION_REJECTED", TestDragConcurrentSessionRejected),
    ("MOVE_01_BEFORE_AFTER_END_AND_NO_OP", ExplicitMoveTests.Order),
    ("MOVE_02_ACROSS_CONTAINERS_AND_REJECTIONS", ExplicitMoveTests.Containers),
    ("PASTE_01_FAILED_TRANSACTION_ROLLS_BACK", TestStructureTransactionRollbackAsync),
    ("DRAG_07_PAGE_LAYOUT_MOVE_ORDER", TestDragPageLayoutMoveOrder),
    ("DRAG_08_PAGE_ITEM_INSERTION_ORDER", TestDragPageItemInsertionOrder),
    ("DRAG_09_PAYLOAD_KIND_GUARD", TestDragPayloadKindGuard),
    ("DRAG_10_EMPTY_SOURCE_REJECTED", TestDragEmptySourceRejected),
    ("DRAG_11_LIST_TARGET_RULES", TestDragListTargetRules),
    ("DRAG_12_LIST_PAGE_ITEM_ORDER", TestDragListPageItemOrder),
    ("DRAG_13_LIST_PAYLOAD_PARSER", TestDragListPayloadParser),
    ("DRAG_14_LIST_EMPTY_KEY_REJECTED", TestDragListEmptyKeyRejected),
    ("DRAG_15_EDGE_AUTO_SCROLL", TestDragEdgeAutoScroll),
    ("DRAG_16_PALETTE_PAYLOAD_FALLBACK", TestDragPalettePayloadFallback),
    ("DRAG_17_METADATA_CONSISTENCY", TestDragMetadataConsistency),
    ("DRAG_18_NO_OP_SIBLING_INSERTION_EDGES_REJECTED", TestNoOpSiblingInsertionEdgesRejected),
    ("DRAG_19_ADJACENT_NO_OP_INSERTION_SLOTS_IDENTIFIED", TestAdjacentNoOpInsertionSlotsIdentified),
    ("AGENDA_01_DAY_SELECTION_NOTIFIES_ACCESSIBILITY", TestAgendaDaySelectionNotifiesAccessibility),
    ("01_INIT_CONCURRENT", TestConcurrentInitializationAsync),
    ("02_CONCURRENT_WRITES", TestConcurrentWritesAsync),
    ("03_TRANSACTION_ROLLBACK", TestTransactionRollbackAsync),
    ("04_REUSE_AFTER_EXCEPTION", TestReuseAfterExceptionAsync),
    ("05_NESTED_OPERATION_REJECTED", TestNestedOperationAsync),
    ("06_LOCK_CANCELLATION", TestLockCancellationAsync),
    ("07_CHILD_DURING_PARENT_REJECTED", TestChildDuringParentAsync),
    ("08_CHILD_AFTER_PARENT_RELEASE", TestChildAfterParentReleaseAsync),
    ("09_DISPOSE_DURING_WRITE", TestDisposeDuringWriteAsync),
    ("10_CONCURRENT_DISPOSE", TestConcurrentDisposeAsync),
    ("11_OPERATION_AFTER_DISPOSE", TestOperationAfterDisposeAsync),
    ("12_INITIALIZE_AFTER_DISPOSE", TestInitializeAfterDisposeAsync),
    ("13_INITIALIZATION_FAILURE_STICKY", TestInitializationFailureAsync),
    ("14_DISPOSE_AFTER_INITIALIZATION_FAILURE", TestDisposeAfterInitializationFailureAsync),
    ("15_PARENT_DIRECTORY_CREATION", TestParentDirectoryCreationAsync),
    ("16_CLOSE_FAILURE_INJECTION", TestCloseFailureInjectionAsync),
    ("17_RELEASE_FAILURE_INJECTION", TestReleaseFailureInjectionAsync),
    ("18_CLIENT_TABLE_INITIALIZATION", TestClientTableInitializationAsync),
    ("19_CLIENT_INITIALIZATION_IDEMPOTENT", TestClientInitializationIdempotentAsync),
    ("20_CLIENT_CREATE_READ", TestClientCreateReadAsync),
    ("21_CLIENT_UPDATE", TestClientUpdateAsync),
    ("22_CLIENT_DELETE", TestClientDeleteAsync),
    ("23_CLIENT_SEARCH", TestClientSearchAsync),
    ("24_CLIENT_CONCURRENT_OPERATIONS", TestClientConcurrentOperationsAsync),
    ("25_CLIENT_REUSE_AFTER_EXCEPTION", TestClientReuseAfterExceptionAsync),
    ("26_CLIENT_NO_INDEPENDENT_CONNECTION", TestClientNoIndependentConnectionAsync),
    ("27_CLIENT_BACKUP_REGENERATION", TestClientBackupRegenerationAsync),
    ("28_CLIENT_HISTORICAL_DATA", TestClientHistoricalDataAsync),
    ("29_DYNAMIC_FIELD_BATCH_ROLLBACK", TestDynamicFieldBatchRollbackAsync),
    ("30_BLOCK_ADDED_AFTER_RECORD_CREATION_EDITABLE", TestBlockAddedAfterRecordEditableAsync),
    ("31_TEMPLATE_BLOCK_EDITABLE_AND_RELOAD", TestTemplateBlockEditableAndReloadAsync),
    ("32_EMPTY_AND_DUPLICATE_LABELS", TestEmptyAndDuplicateLabelsAsync),
    ("33_LABEL_RENAME_KEEPS_IDENTITY_AND_VALUES", TestLabelRenameKeepsValuesAsync),
    ("34_CONCURRENT_RECORD_LOADS_NO_DUPLICATE_INSTANCES", TestConcurrentRecordLoadsNoDuplicatesAsync),
    ("35_EXISTING_INSTANCES_PRESERVED_AND_BLOCK_RENAME", TestExistingInstancesPreservedAndBlockRenameAsync),
    ("36_CONCURRENT_GET_OR_CREATE_SINGLE_RECORD", TestConcurrentGetOrCreateSingleRecordAsync),
    ("37_LEGACY_DUPLICATE_AND_ORPHAN_INSTANCES_TOLERATED", TestLegacyDuplicateAndOrphanInstancesAsync),
    ("38_SAVE_AND_RELOAD_AFTER_RESTART", TestSaveAndReloadAfterRestartAsync),
    ("39_TEMPLATE_SWITCH_PRESERVES_EXISTING_DATA", TestTemplateSwitchPreservesExistingDataAsync),
    ("40_USED_TEMPLATES_REMAIN_AVAILABLE_IN_WORKSPACE", TestUsedTemplatesRemainAvailableAsync),
    ("41_COMPLETE_BACKUP_RESTORE_FAILS_CLOSED", TestCompleteBackupRestoreFailsClosedAsync),
    ("42_CLIENT_DRAFT_CREATION_ATOMIC_AND_REMAPS_VALUES", TestClientDraftCreationAtomicAndRemapsValuesAsync),
    ("43_DRAFT_TEMPLATE_SWITCH_AND_CANCEL_NO_WRITES", TestDraftTemplateSwitchAndCancelNoWritesAsync),
    ("44_WORKSPACE_ISOLATION_AND_CLIENT_CASCADE_INCLUDING_STANDALONE_FIELDS", TestWorkspaceIsolationAndClientCascadeAsync),
    ("45_LEGACY_CLIENT_SCHEMA_MIGRATION_IDEMPOTENT", TestLegacyClientSchemaMigrationIdempotentAsync),
    ("45A_WORKSPACE_TAG_MIGRATION_BACKFILLS_STABLE_IDS_AND_PRESERVES_LEGACY_JSON", TestWorkspaceTagMigrationBackfillsStableIdsAsync),
    ("46_COMPLETE_BACKUP_WORKSPACE_SCOPE_AND_TEMP_CLEANUP", TestCompleteBackupWorkspaceScopeAndTempCleanupAsync),
    ("47_CLIENT_EDIT_SAVE_CREATES_DRAFT_ONCE_AND_LOADS_PERSISTED_TEMPLATE", TestClientEditSaveCreatesDraftOnceAsync),
    ("48_DYNAMIC_BLOCK_FIELD_DELETE_CASCADE", TestDynamicBlockFieldDeleteCascadeAsync),
    ("49_COMPLETE_BACKUP_FAILURE_CLEANS_TEMP", TestCompleteBackupFailureCleansTempAsync),
    ("50_MISSING_CLIENT_TEMPLATE_RECOVERY_PRESERVES_DATA", TestMissingClientTemplateRecoveryPreservesDataAsync),
    ("51_CROSS_WORKSPACE_TEMPLATE_REFERENCE_REJECTED", TestCrossWorkspaceTemplateReferenceRejectedAsync),
    ("52_MISSING_CLIENT_RECORD_CREATES_CLIENT_TEMPLATE", TestMissingClientRecordCreatesClientTemplateAsync),
    ("53_CONCURRENT_CLIENT_TEMPLATE_CREATION_SINGLE_RECORD", TestConcurrentClientTemplateCreationSingleRecordAsync),
    ("54_EXISTING_CLIENT_DYNAMIC_RECORD_LOADS_AND_SAVES", TestExistingClientDynamicRecordLoadsAndSavesAsync),
    ("54A_DYNAMIC_RECORD_LOAD_LATEST_REQUEST_WINS", TestDynamicRecordLoadLatestRequestWinsAsync),
    ("54B_CLIENT_DETAILS_LOAD_LATEST_REQUEST_WINS", TestClientDetailsLoadLatestRequestWinsAsync),
    ("55_CLIENT_DETAILS_MAP_LOCATION_SAVES_TO_CLIENT", TestClientDetailsMapLocationSavesToClientAsync),
    ("56_CLIENT_DETAILS_DYNAMIC_FIELD_TYPES_ROUND_TRIP", TestClientDetailsDynamicFieldTypesRoundTripAsync),
    ("57_CLIENT_DETAILS_COMMENT_TEST_REOPEN", TestClientDetailsCommentTestReopenAsync),
    ("57A_CLIENT_DETAILS_EXPLICIT_SAVE_AND_CANCEL", TestClientDetailsAutosaveAndRollbackAsync),
    ("58_CLIENT_ADDED_BLOCK_FIELDS_SAVE_AND_REOPEN", TestClientAddedBlockFieldsSaveAndReopenAsync),
    ("59_CLIENT_STARTER_TEMPLATE_ADDRESS_AND_DELETE", TestClientStarterTemplateAddressAndDeleteAsync),
    ("60_DELETE_BLOCK_REMOVES_FIELD_VALUES_BY_ID", TestDeleteBlockRemovesFieldValuesByIdAsync),
    ("61_DYNAMIC_FORM_MUTATIONS_PRESERVE_FOREIGN_WORKSPACE_REFERENCES", TestDynamicFormMutationsPreserveForeignWorkspaceReferencesAsync),
    ("61_SYSTEM_TEMPLATE_AND_BULK_PROPAGATION", TestSystemTemplateAndBulkPropagationAsync),
    ("63_BLOCK_TEMPLATE_ROUND_TRIP_AND_CLONE", TestBlockTemplateRoundTripAndCloneAsync),
    ("64_TEMPLATE_APPLIES_ONLY_TO_SELECTED_CLIENTS", TestTemplateAppliesOnlyToSelectedClientsAsync),
    ("65A_MOVE_FIELD_BETWEEN_BLOCKS_PRESERVES_VALUE", TestMoveFieldBetweenBlocksPreservesValueAsync),
    ("65_CLIENT_IDENTITY_AND_TAGS", TestClientIdentityAndTags),
    ("66_DYNAMIC_FIELD_TYPE_CHANGE_PRESERVES_VALUE", TestDynamicFieldTypeChangePreservesValueAsync),
    ("67_MEETING_CRUD_AND_CONTACT_DETACH", TestMeetingCrudAndContactDetachAsync),
    ("68_MEETING_OBJECT_LOADS_EXISTING_CONTACT_MEETINGS", TestMeetingsObjectLoadsExistingContactMeetingsAsync),
    ("69_LEGACY_TEMPLATE_OWNER_MIGRATES_TO_GENERIC_REFERENCE", TestLegacyTemplateOwnerMigratesToGenericReferenceAsync),
    ("70_WORKSPACE_CONTEXT_REUSES_EXISTING_SCHEMA", TestWorkspaceContextReusesExistingSchemaAsync),
    ("71_DOMAIN_ENUMS_KEEP_SQLITE_NUMERIC_COMPATIBILITY", TestDomainEnumsKeepSqliteNumericCompatibilityAsync),
    ("72_DOMAIN_MEETING_TIME_RANGE_RULES", TestDomainMeetingTimeRangeRules),
    ("73_CLIENT_BACKUP_PRESERVES_RAW_LEGACY_TAGS_JSON", TestClientBackupPreservesRawLegacyTagsJsonAsync),
    ("74_SQLITE_MIGRATIONS_ARE_VERSIONED_IDEMPOTENT_AND_ATOMIC", TestSqliteMigrationsAreVersionedIdempotentAndAtomicAsync),
    ("75_DYNAMIC_FORMS_MIGRATION_ADOPTS_LEGACY_SCHEMA", TestDynamicFormsMigrationAdoptsLegacySchemaAsync),
    ("76_LEGACY_CONTACT_TEMPLATE_OWNERSHIP_MIGRATION", TestLegacyContactTemplateOwnershipMigrationAsync),
    ("77_DOMAIN_APPLICATION_ARCHITECTURE_BOUNDARIES", ArchitectureBoundaryTests.DomainAndApplicationStayFrameworkIndependentAsync),
    ("134_SYSTEM_TEMPLATE_DEFINITIONS_USE_SEMANTIC_ROLES", TestSystemTemplateDefinitionsUseSemanticRolesAsync),
    ("78_CONTACT_DYNAMIC_FORM_TEMPLATE_REPAIR_IS_WORKSPACE_SCOPED", TestContactDynamicFormTemplateRepairIsWorkspaceScopedAsync),
    ("79_CONTACT_DRAFT_CREATION_IS_ATOMIC_AND_REMAPS_VALUES", TestContactDraftCreationIsAtomicAndRemapsValuesAsync),
    ("80_SYSTEM_TEMPLATE_REJECTS_FIELD_ADDITION", TestSystemTemplateRejectsFieldAdditionAsync),
    ("81_APPLICATION_CONTACT_DETAILS_ACTIVE_WORKSPACE", ContactDetailsUseCaseTests.PersistsForActiveWorkspaceAsync),
    ("82_APPLICATION_CONTACT_DETAILS_REJECTS_CROSS_WORKSPACE", ContactDetailsUseCaseTests.RejectsCrossWorkspaceContactAsync),
    ("83_CONTACT_BACKUP_ORCHESTRATION_PRESERVES_RAW_TAGS_AND_RUNS_AUTOMATIC_BACKUP", TestContactBackupOrchestrationPreservesRawTagsAsync),
    ("84_SYSTEM_TEMPLATE_REJECTS_ALL_STRUCTURE_MUTATIONS", TestSystemTemplateRejectsBlockReorderingAsync),
    ("85_STRUCTURE_REPOSITORY_ENFORCES_WORKSPACE_BOUNDARY", TestStructureRepositoryEnforcesWorkspaceBoundaryAsync),
    ("86_COMPLETE_BACKUP_SNAPSHOT_INCLUDES_CONTACTS_MEETINGS_AND_IS_WORKSPACE_SCOPED", TestCompleteBackupSnapshotIsWorkspaceScopedAsync),
    ("87_WHATSAPP_GROUPS_ARE_WORKSPACE_SCOPED_AND_MANY_TO_MANY", TestWhatsAppGroupsAreWorkspaceScopedAsync),
    ("87_APPLICATION_CONTACT_DIRECTORY_DELEGATES_OPERATIONS", ContactDirectoryTests.DelegatesContactOperationsAfterSchemaInitializationAsync),
    ("88_APPLICATION_CONTACT_DIRECTORY_REJECTS_INVALID_IDS", ContactDirectoryTests.RejectsInvalidIdentifiersBeforePersistenceAsync),
    ("89_CLIENT_BACKUP_SNAPSHOT_PIPELINE_IS_SERIALIZED", TestClientBackupSnapshotPipelineIsSerializedAsync),
    ("90_TEMPLATE_PROPAGATION_HANDLES_AMBIGUOUS_AND_ORPHANED_VALUES", TestTemplatePropagationHandlesAmbiguousAndOrphanedValuesAsync),
    ("90A_TEMPLATE_PROPAGATION_REFUSES_REMOVING_POPULATED_FIELDS", TestTemplatePropagationRefusesRemovingPopulatedFieldsAsync),
    ("90B_TEMPLATE_PROPAGATION_REFUSES_UNSAFE_FIELD_TYPE_CHANGE", TestTemplatePropagationRefusesUnsafeFieldTypeChangeAsync),
    ("91_CONTACT_DETAILS_REJECTS_NON_CLIENT_RECORD", TestContactDetailsRejectsNonClientRecordAsync),
    ("92_CONTACT_TEMPLATE_AND_PROVISIONING_REJECT_NON_CLIENT_RECORD", TestContactTemplateRepairRejectsNonClientRecordAsync),
    ("93_DYNAMIC_RECORDS_ARE_SCOPED_BY_ENTITY_TYPE", TestDynamicRecordsAreScopedByEntityTypeAsync),
    ("94_DYNAMIC_RECORDS_REJECT_TEMPLATE_ENTITY_TYPE_MISMATCH", TestDynamicRecordsRejectTemplateEntityTypeMismatchAsync),
    ("95_STANDALONE_FIELDS_PERSIST_CLONE_AND_DELETE", TestStandaloneFieldsPersistCloneAndDeleteAsync),
    ("96_STRUCTURE_UNDO_REDO_RESTORES_BLOCKS_FIELDS_AND_VALUES", TestStructureUndoRedoRestoresBlocksFieldsAndValuesAsync),
    ("97_STRUCTURE_BATCH_IS_ONE_UNDO_STEP", TestStructureBatchIsOneUndoStepAsync),
    ("98_STANDALONE_FIELD_MIGRATION_PRESERVES_LEGACY_VALUES", TestStandaloneFieldMigrationPreservesLegacyValuesAsync),
    ("99_DYNAMIC_ADDRESS_GPS_COORDINATES_ENFORCE_PAIR_AND_BOUNDS", TestDynamicAddressGpsCoordinatesEnforcePairAndBounds),
    ("100_GOOGLE_PLACES_HTTP_FAILURES_ARE_EXPLICIT", TestGooglePlacesHttpFailuresAreExplicitAsync),
    ("101_GOOGLE_GEOCODING_SERVICE_FAILURES_ARE_EXPLICIT", TestGoogleGeocodingServiceFailuresAreExplicitAsync),
    ("102_GOOGLE_PLACES_FAILURE_CLASSIFICATION", TestGooglePlacesFailureClassification),
    ("103_GOOGLE_PLACES_HTTP_ERROR_BODY_PRESERVES_SERVICE_STATUS", TestGooglePlacesHttpErrorBodyPreservesServiceStatusAsync),
    ("104_COMPLETE_BACKUP_ARCHIVE_VALIDATION_REJECTS_INCOMPLETE_OR_MISMATCHED_ARCHIVES", TestCompleteBackupArchiveValidationAsync),
    ("130_BACKUP_ATTACHMENT_STREAMING_ENFORCES_SIZE_LIMITS", TestBackupAttachmentStreamingEnforcesSizeLimitsAsync),
    ("131_CLIENT_BACKUP_JSON_IMPORT_ENFORCES_BYTE_LIMIT", TestClientBackupJsonImportEnforcesByteLimitAsync),
    ("132_BOUNDED_WRITE_STREAM_REJECTS_OVERSIZED_BACKUP_EXPORTS", TestBoundedWriteStreamRejectsOversizedBackupExportsAsync),
    ("105_CONTACT_BACKUP_MAPPING_PRESERVES_ALL_SNAPSHOT_FIELDS", TestContactBackupMappingPreservesAllSnapshotFields),
    ("106_CLIENT_EDIT_MAPPING_NORMALIZES_CORE_INPUTS", TestClientEditMappingNormalizesCoreInputs),
    ("107_DEBOUNCED_OPERATION_RUNS_ONLY_LATEST", TestDebouncedOperationRunsOnlyLatestAsync),
    ("108_DEBOUNCED_OPERATION_CANCEL_AWAITS_IN_FLIGHT_OPERATION", TestDebouncedOperationCancelAwaitsInFlightOperationAsync),
    ("109_BLOCK_TEMPLATE_DRAFT_CLONE_REGENERATES_IDENTITIES_AND_PRESERVES_ORDER", TestBlockTemplateDraftCloneRegeneratesIdentitiesAndPreservesOrder),
    ("110_DRAFT_TEMPLATE_MAPPING_PRESERVES_CAPTURED_STRUCTURE", TestDraftTemplateMappingPreservesCapturedStructure),
    ("111_STRUCTURE_RESTORE_MAPPING_DETACHES_DEFINITIONS_AND_PRESERVES_VALUES", TestStructureRestoreMappingDetachesDefinitionsAndPreservesValues),
    ("112_DRAFT_LAYOUT_INITIALIZATION_IS_DETERMINISTIC", TestDraftLayoutInitializationIsDeterministic),
    ("113_PAGE_DISPLAY_RESOLUTION_IS_SCOPED_AND_DETERMINISTIC", TestPageDisplayResolutionIsScopedAndDeterministic),
    ("133_LIST_PAGE_ITEM_PERSISTS_AS_FIRST_CLASS_OBJECT", TestListPageItemPersistsAsFirstClassObjectAsync),
    ("114_PAGE_SELECTION_NORMALIZATION_IS_DETERMINISTIC", TestPageSelectionNormalizationIsDeterministic),
    ("115_BACKUP_ARCHIVE_REJECTS_UNREFERENCED_ATTACHMENTS", TestBackupArchiveRejectsUnreferencedAttachmentsAsync),
    ("116_DYNAMIC_RECORD_EDITING_SESSION_SNAPSHOT_IS_DETERMINISTIC", TestDynamicRecordEditingSessionSnapshotIsDeterministic),
    ("117_GOOGLE_PLACES_REQUIRES_API_KEY_BEFORE_NETWORK_ACCESS", TestGooglePlacesRequiresApiKeyBeforeNetworkAccessAsync),
    ("118_TEMPLATE_DELETE_REJECTS_DANGLING_REFERENCES", TestTemplateDeleteRejectsDanglingReferencesAsync),
    ("119_STRUCTURE_REPLACEMENT_REJECTS_FOREIGN_REFERENCES", TestStructureReplacementRejectsForeignReferencesAsync),
    ("120_TEMPLATE_PROPAGATION_PRESERVES_DANGLING_REFERENCES", TestTemplatePropagationPreservesDanglingReferencesAsync),
    ("121_REUSABLE_CONTACT_TEMPLATE_REJECTS_INVALID_STRUCTURE", TestReusableContactTemplateRejectsInvalidStructureAsync),
    ("122_CONTACT_PROPAGATION_REJECTS_CROSS_BLOCK_FIELD_OWNERSHIP", TestContactPropagationRejectsCrossBlockFieldOwnershipAsync),
    ("123_STRUCTURE_DELETE_REJECTS_SAME_WORKSPACE_FOREIGN_RECORD_REFERENCES", TestStructureDeleteRejectsSameWorkspaceForeignRecordReferencesAsync),
    ("124_BACKUP_ATTACHMENT_SIZE_LIMITS", TestBackupAttachmentSizeLimits),
    ("125_RECORD_FIELD_BLOCK_OWNERSHIP_IS_TEMPLATE_SCOPED", TestRecordFieldBlockOwnershipIsTemplateScopedAsync),
    ("126_GOOGLE_PLACES_REJECTS_INVALID_COORDINATES", TestGooglePlacesRejectsInvalidCoordinatesAsync),
    ("127_STANDALONE_FIELD_MIGRATION_REJECTS_CROSS_TEMPLATE_OWNERSHIP", TestStandaloneFieldMigrationRejectsCrossTemplateOwnershipAsync),
    ("128_DOCUMENT_STORAGE_PATH_REJECTS_TRAVERSAL", TestDocumentStoragePathRejectsTraversal),
    ("129_DOCUMENT_STORAGE_ENFORCES_PRIVATE_PATH_AND_SIZE_LIMIT", TestDocumentStorageEnforcesPrivatePathAndSizeLimitAsync),
};

var failed = 0;
foreach (var (name, test) in tests)
{
    try
    {
        await test();
        Console.WriteLine($"PASS {name}");
    }

    catch (NotSupportedException exception)
    {
        Console.WriteLine($"NOT_TESTED {name}: {exception.Message}");
    }
    catch (Exception exception)
    {
        failed++;
        Console.WriteLine($"FAIL {name}: {exception}");
    }
    finally
    {
        await TestCoordinatorRegistry.DisposeAllAsync();
    }
}

static Task TestWorkspaceTagMigrationBackfillsStableIdsAsync() => WithCoordinatorAsync(async coordinator =>
{
    var workspaceId = Guid.NewGuid();
    var otherWorkspaceId = Guid.NewGuid();
    var workspace = new WorkspaceContextStub(workspaceId);
    var preTagMigrations = UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationCatalog
        .Create(workspace)
        .Where(migration => migration.Version <= 13)
        .ToArray();
    await new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
        coordinator, preTagMigrations).EnsureAppliedAsync();

    var firstContactId = Guid.NewGuid();
    var secondContactId = Guid.NewGuid();
    var otherWorkspaceContactId = Guid.NewGuid();
    const string firstLegacyTags = "[\"Alpha\",\"Beta\",\"alpha\",\"\",\"   \"]";
    await coordinator.ExecuteTransactionAsync(connection =>
    {
        connection.Insert(new Client
        {
            Id = firstContactId, WorkspaceId = workspaceId, Identity = "Premier", TagsJson = firstLegacyTags,
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        });
        connection.Insert(new Client
        {
            Id = secondContactId, WorkspaceId = workspaceId, Identity = "Second", TagsJson = "[\"aLPHa\",\"Gamma\"]",
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        });
        connection.Insert(new Client
        {
            Id = otherWorkspaceContactId, WorkspaceId = otherWorkspaceId, Identity = "Autre espace", TagsJson = "[\"Alpha\"]",
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        });
    });

    await new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
        coordinator,
        UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationCatalog.Create(workspace))
        .EnsureAppliedAsync();

    var tagDefinitions = await coordinator.ReadAsync(connection => connection.QueryAsync<WorkspaceTagMigrationProbe>(
        "SELECT Id, WorkspaceId, Name, NormalizedName, ColorIndex FROM WorkspaceTags"));
    var assignments = await coordinator.ReadAsync(connection => connection.QueryAsync<ClientTagMigrationProbe>(
        "SELECT Id, WorkspaceId, ClientId, TagId, DisplayOrder FROM ClientTags"));
    Assert(tagDefinitions.Count == 4,
        "La migration doit créer les trois tags uniques du premier Workspace et une définition indépendante dans le second.");
    Assert(assignments.Count == 5,
        "La migration doit créer une association par tag/contact non vide et dédupliquée.");

    var firstWorkspaceAlpha = tagDefinitions.Single(item => item.WorkspaceId == workspaceId && item.NormalizedName == "ALPHA");
    var secondWorkspaceAlpha = tagDefinitions.Single(item => item.WorkspaceId == otherWorkspaceId && item.NormalizedName == "ALPHA");
    Assert(firstWorkspaceAlpha.Id != secondWorkspaceAlpha.Id,
        "Un tag portant le même nom dans deux Workspaces doit conserver deux identités distinctes.");
    Assert(assignments.Where(item => item.WorkspaceId == workspaceId && item.TagId == firstWorkspaceAlpha.Id).Count() == 2,
        "Deux contacts du même Workspace doivent référencer la même définition par son GUID.");
    Assert(tagDefinitions.All(item => item.ColorIndex is >= 1 and <= 10),
        "Chaque définition migrée doit recevoir une couleur valide de la palette initiale.");

    var unchangedLegacyTags = await coordinator.ReadAsync(connection => connection.FindAsync<Client>(firstContactId));
    Assert(unchangedLegacyTags?.TagsJson == firstLegacyTags,
        "La migration ne doit pas réécrire ni normaliser le JSON historique du contact.");

    await new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
        coordinator,
        UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationCatalog.Create(workspace))
        .EnsureAppliedAsync();
    var tagsAfterRerun = await coordinator.ReadAsync(connection => connection.QueryAsync<WorkspaceTagMigrationProbe>(
        "SELECT Id, WorkspaceId, Name, NormalizedName, ColorIndex FROM WorkspaceTags"));
    var linksAfterRerun = await coordinator.ReadAsync(connection => connection.QueryAsync<ClientTagMigrationProbe>(
        "SELECT Id, WorkspaceId, ClientId, TagId, DisplayOrder FROM ClientTags"));
    Assert(tagsAfterRerun.Count == tagDefinitions.Count && linksAfterRerun.Count == assignments.Count,
        "La migration relancée ne doit ni dupliquer les définitions ni les associations.");
});

Console.WriteLine($"RESULT failed={failed}");
return failed == 0 ? 0 : 1;

static Task TestNoOpSiblingInsertionEdgesRejected()
{
    var engine = new StructureEditorEngine();

    Assert(!engine.TryGetSiblingInsertionIndex(1, 2, 4, insertAfter: false, out _),
        "The slot immediately after a source (before its next sibling) must be rejected as a no-op.");
    Assert(!engine.TryGetSiblingInsertionIndex(1, 1, 4, insertAfter: true, out _),
        "The slot immediately after a source itself must be rejected as a no-op.");
    Assert(!engine.TryGetSiblingInsertionIndex(1, 1, 4, insertAfter: false, out _),
        "The slot immediately before a source itself must be rejected as a no-op.");
    Assert(engine.TryGetSiblingInsertionIndex(1, 3, 4, insertAfter: false, out var moveDown) && moveDown == 2,
        "A real downward move must resolve to the index after source removal.");
    Assert(engine.TryGetSiblingInsertionIndex(3, 1, 4, insertAfter: true, out var moveUp) && moveUp == 2,
        "A real upward move after a sibling must resolve to the index after source removal.");

    return Task.CompletedTask;
}

static Task TestAdjacentNoOpInsertionSlotsIdentified()
{
    var first = StructureEditorEngine.GetNoOpInsertionTargetIndices(0, 4);
    Assert(first.SetEquals([0, 1]),
        "Dragging the first sibling must disable the slot before itself and the slot before its next sibling.");

    var middle = StructureEditorEngine.GetNoOpInsertionTargetIndices(2, 4);
    Assert(middle.SetEquals([2, 3]),
        "Dragging a middle sibling must disable both adjacent insertion slots.");

    var last = StructureEditorEngine.GetNoOpInsertionTargetIndices(3, 4);
    Assert(last.SetEquals([3]),
        "Dragging the last sibling must disable its current slot without inventing a next sibling.");

    Assert(StructureEditorEngine.GetNoOpInsertionTargetIndices(-1, 4).Count == 0 &&
           StructureEditorEngine.GetNoOpInsertionTargetIndices(4, 4).Count == 0,
        "Invalid source indices must not produce disabled insertion targets.");

    return Task.CompletedTask;
}

static Task TestAgendaDaySelectionNotifiesAccessibility()
{
    var day = new CalendarDayItem
    {
        Date = new DateTime(2026, 12, 25),
        DayNumber = "25",
        MeetingCountText = "2",
        IsSelected = false,
        IsCurrentMonth = true,
        IsToday = true
    };
    var notifications = new List<string>();
    day.PropertyChanged += (_, args) =>
    {
        if (args.PropertyName is not null)
            notifications.Add(args.PropertyName);
    };

    var description = day.AccessibilityDescription;
    if (!description.Contains("2 rendez-vous", StringComparison.Ordinal) ||
        !description.Contains("25", StringComparison.Ordinal))
        throw new InvalidOperationException("The agenda day accessibility description must include its date and meeting count.");

    day.IsSelected = true;
    if (!notifications.Contains(nameof(CalendarDayItem.AccessibilityDescription)) ||
        !day.AccessibilityDescription.Contains("jour sélectionné", StringComparison.Ordinal))
        throw new InvalidOperationException("Selecting an agenda day must notify screen readers about the updated selection.");

    return Task.CompletedTask;
}

static Task TestDraftValuesUseStableFieldIds()
{
    var firstFieldId = Guid.NewGuid();
    var secondFieldId = Guid.NewGuid();
    var values = new Dictionary<Guid, string>
    {
        [firstFieldId] = "first value",
        [secondFieldId] = "second value"
    };

    // Labels are intentionally absent from the transfer API: duplicate and empty
    // presentation labels cannot cause values to be merged or reassigned.
    DraftFieldValueTransferOperations.MergeUniqueValues(values,
    [
        new DraftFieldValue(firstFieldId, "updated first value"),
        new DraftFieldValue(secondFieldId, "updated second value")
    ]);

    var targets = DraftFieldValueTransferOperations.GetUniqueTargetIds(
        [firstFieldId, secondFieldId]);
    Assert(targets.Contains(firstFieldId) && targets.Contains(secondFieldId),
        "Distinct field IDs must remain independently addressable.");
    Assert(values[firstFieldId] == "updated first value" &&
           values[secondFieldId] == "updated second value",
        "Draft values must be transferred by exact field ID only.");

    var duplicateIdRejected = false;
    try
    {
        DraftFieldValueTransferOperations.GetUniqueTargetIds([firstFieldId, firstFieldId]);
    }
    catch (InvalidOperationException)
    {
        duplicateIdRejected = true;
    }
    Assert(duplicateIdRejected, "Duplicate field IDs must be rejected regardless of presentation labels.");
    return Task.CompletedTask;
}

static Task TestSharedEditingSession()
{
    var blockId = Guid.NewGuid();
    var summaryId = Guid.NewGuid();
    var commentId = Guid.NewGuid();
    var session = new RecordEditingSession();
    session.Begin(new[]
    {
        new KeyValuePair<Guid, string>(summaryId, "initial summary"),
        new KeyValuePair<Guid, string>(commentId, "initial comment")
    });

    Assert(!session.IsDirty, "A new editing session must start clean.");
    Assert(!session.IsUnlocked(blockId), "A new block must start locked.");
    Assert(!session.IsUnlocked(summaryId), "A new independent field must start locked.");
    Assert(session.SetUnlocked(summaryId, true), "An independent field must unlock separately.");
    Assert(session.IsUnlocked(summaryId), "The independent field lock state must be tracked.");

    var groupFieldIds = new[] { commentId };
    session.SetGroupUnlocked(blockId, groupFieldIds, unlocked: true);
    Assert(session.IsUnlocked(blockId), "A group transition must track the block's stable ID.");
    Assert(session.IsUnlocked(commentId), "A group transition must unlock each field in the block.");
    session.SetGroupUnlocked(blockId, groupFieldIds, unlocked: false);
    Assert(!session.IsUnlocked(blockId), "Relocking a group must clear the block lock state.");
    Assert(!session.IsUnlocked(commentId), "Relocking a group must clear every field lock state.");
    Assert(session.SetUnlocked(summaryId, false), "Relocking an unlocked field must change its state.");
    Assert(!session.SetUnlocked(summaryId, false), "Relocking an already locked field must be a no-op.");
    Assert(!session.SetUnlocked(blockId, false), "Relocking an already locked group must be a no-op.");

    var changed = new Dictionary<Guid, string>
    {
        [summaryId] = "changed summary",
        [commentId] = "initial comment"
    };
    Assert(session.RefreshDirty(changed), "Changing one value must mark the session dirty.");
    var baseline = session.GetValuesToRestore();
    Assert(baseline[summaryId] == "initial summary", "Rollback must return the original summary by stable ID.");
    Assert(baseline[commentId] == "initial comment", "Rollback must preserve the original comment by stable ID.");

    var restored = new Dictionary<Guid, string>();
    session.RestoreValues((id, value) => restored[id] = value);
    Assert(restored[summaryId] == "initial summary" && restored[commentId] == "initial comment",
        "Shared rollback must restore every baseline value by stable ID.");
    Assert(!session.IsDirty, "Shared rollback must clear dirty state without ending the session.");
    Assert(session.IsActive, "Shared rollback must keep the edit session active.");

    var duplicateRejected = false;
    try
    {
        session.RefreshDirty(new[]
        {
            new KeyValuePair<Guid, string>(summaryId, "one"),
            new KeyValuePair<Guid, string>(summaryId, "two")
        });
    }
    catch (ArgumentException) { duplicateRejected = true; }
    Assert(duplicateRejected, "Duplicate element IDs must be rejected instead of silently corrupting dirty tracking.");
    Assert(!session.RefreshDirty(baseline), "Restoring the baseline must clear dirty state.");
    session.Complete();
    Assert(!session.IsActive && !session.IsDirty && session.UnlockedElementIds.Count == 0,
        "Completing a session must clear all editing state.");
    return Task.CompletedTask;
}

static Task TestDragBlockTargetRules()
{
    var source = Guid.NewGuid();
    var target = Guid.NewGuid();
    var coordinator = new UltimateManager.Views.StructureEditorEngine();
    coordinator.Begin(UltimateManager.Views.StructureEditorEngine.DragKind.Block, source);
    Assert(!coordinator.CanTargetBlock(source, Guid.Empty, false), "Un bloc ne peut pas être sa propre cible.");
    Assert(coordinator.CanTargetBlock(target, Guid.Empty, false), "Un autre bloc doit être une cible valide.");
    Assert(coordinator.CanTargetBlock(Guid.Empty, Guid.NewGuid(), true), "Un champ autonome distinct doit être une cible de placement valide.");
    Assert(!coordinator.CanTargetBlock(Guid.Empty, source, true), "Un champ autonome ne peut pas être sa propre cible.");
    Assert(!coordinator.CanTargetBlock(Guid.Empty, Guid.Empty, false), "Un bloc sans identifiant ne peut pas être une cible.");
    Assert(!coordinator.CanTargetBlock(Guid.Empty, Guid.Empty, true), "Un champ autonome sans identifiant ne peut pas être une cible.");
    Assert(coordinator.CanTargetList("agenda-widget"),
        "Un bloc doit pouvoir être déposé avant ou après une liste.");
    return Task.CompletedTask;
}

static Task TestDragFieldSiblingRules()
{
    var source = Guid.NewGuid();
    var sibling = Guid.NewGuid();
    var parent = Guid.NewGuid();
    var otherParent = Guid.NewGuid();
    var coordinator = new UltimateManager.Views.StructureEditorEngine();
    coordinator.Begin(UltimateManager.Views.StructureEditorEngine.DragKind.Field, source, parent);
    Assert(!coordinator.CanTargetField(source, parent), "Un champ ne peut pas se cibler lui-même.");
    Assert(coordinator.CanTargetField(sibling, parent), "Un champ frère doit être une cible valide.");
    Assert(!coordinator.CanTargetField(Guid.NewGuid(), otherParent), "Un champ d'un autre bloc doit être refusé.");
    Assert(!coordinator.CanTargetField(Guid.NewGuid(), Guid.Empty), "Un champ autonome ne peut pas entrer dans un bloc.");
    Assert(!coordinator.CanTargetField(Guid.Empty, parent), "Un champ sans identifiant ne peut pas être une cible.");

    Assert(coordinator.TryGetFieldInsertionIndex(0, 2, 4, out var movingDown) && movingDown == 1,
        "Déplacer un champ vers le bas doit compenser le retrait de la source.");
    Assert(coordinator.TryGetFieldInsertionIndex(3, 1, 4, out var movingUp) && movingUp == 1,
        "Déplacer un champ vers le haut doit utiliser l'index cible.");
    Assert(!coordinator.TryGetFieldInsertionIndex(1, 1, 4, out _),
        "Déposer sur le champ source doit être refusé.");
    Assert(!coordinator.TryGetFieldInsertionIndex(0, 1, 4, out _),
        "Déposer immédiatement après la source ne doit pas créer un déplacement sans effet.");
    Assert(!coordinator.TryGetFieldInsertionIndex(-1, 2, 4, out _),
        "Un index source invalide doit être refusé.");
    Assert(!coordinator.TryGetFieldInsertionIndex(0, 4, 4, out _),
        "Un index cible invalide doit être refusé.");
    return Task.CompletedTask;
}

static Task TestDragBlockEndRules()
{
    var parent = Guid.NewGuid();
    var coordinator = new UltimateManager.Views.StructureEditorEngine();
    coordinator.Begin(UltimateManager.Views.StructureEditorEngine.DragKind.Field, Guid.NewGuid(), parent);
    Assert(coordinator.CanTargetBlockEnd(parent), "La fin du bloc parent doit être valide.");
    Assert(!coordinator.CanTargetBlockEnd(Guid.NewGuid()), "La fin d'un autre bloc doit être refusée.");
    coordinator.End();
    var invalidParentRejected = false;
    try
    {
        coordinator.Begin(UltimateManager.Views.StructureEditorEngine.DragKind.Field, Guid.NewGuid(), Guid.Empty);
    }
    catch (ArgumentException)
    {
        invalidParentRejected = true;
    }

    Assert(invalidParentRejected && !coordinator.IsActive,
        "Un champ sans bloc parent ne peut pas démarrer une session de déplacement.");
    Assert(!coordinator.CanTargetBlockEnd(parent),
        "Une cible de fin de bloc doit être refusée après la fin de la session.");
    return Task.CompletedTask;
}

static Task TestDragEndResetsSession()
{
    var coordinator = new UltimateManager.Views.StructureEditorEngine();
    coordinator.Begin(UltimateManager.Views.StructureEditorEngine.DragKind.Block, Guid.NewGuid());
    coordinator.End();
    Assert(!coordinator.IsActive && coordinator.Kind == UltimateManager.Views.StructureEditorEngine.DragKind.None,
        "La fin du drag doit réinitialiser complètement la session.");
    Assert(!coordinator.CanTargetBlock(Guid.NewGuid(), Guid.NewGuid(), true),
        "Aucune destination ne doit être acceptée après la fin du drag.");
    return Task.CompletedTask;
}

static Task TestDragPageTargetRules()
{
    var source = Guid.NewGuid();
    var target = Guid.NewGuid();
    var coordinator = new UltimateManager.Views.StructureEditorEngine();
    coordinator.Begin(UltimateManager.Views.StructureEditorEngine.DragKind.Page, source);
    Assert(coordinator.IsPageDrag && coordinator.CanTargetPage(target),
        "Un autre onglet doit être une cible valide pour déplacer une page.");
    Assert(!coordinator.CanTargetPage(source),
        "Une page ne peut pas être déposée sur son propre onglet.");
    Assert(!coordinator.CanTargetPage(Guid.Empty),
        "Une cible de page vide doit être refusée.");
    Assert(!coordinator.CanTargetBlock(Guid.NewGuid(), Guid.Empty, false),
        "Un déplacement de page ne doit pas accepter une cible de bloc.");
    return Task.CompletedTask;
}

static Task TestDragConcurrentSessionRejected()
{
    var coordinator = new UltimateManager.Views.StructureEditorEngine();
    coordinator.Begin(UltimateManager.Views.StructureEditorEngine.DragKind.Block, Guid.NewGuid());
    var rejected = false;
    try
    {
        coordinator.Begin(UltimateManager.Views.StructureEditorEngine.DragKind.Field, Guid.NewGuid(), Guid.NewGuid());
    }
    catch (InvalidOperationException)
    {
        rejected = true;
    }

    Assert(rejected, "Une seconde session ne doit pas écraser la source du glisser-déposer en cours.");
    Assert(coordinator.IsBlockDrag, "La session initiale doit rester intacte après le rejet.");
    coordinator.End();
    return Task.CompletedTask;
}

static Task TestDragPageLayoutMoveOrder()
{
    var firstId = Guid.NewGuid();
    var secondId = Guid.NewGuid();
    var thirdId = Guid.NewGuid();
    var pages = new[]
    {
        new DynamicFormTemplatePage(firstId, "A", 0, []),
        new DynamicFormTemplatePage(secondId, "B", 1, []),
        new DynamicFormTemplatePage(thirdId, "C", 2, [])
    };

    var moved = DynamicFormPageLayoutOperations.MovePage(pages, firstId, thirdId);
    var movedPages = moved ?? throw new InvalidOperationException(
        "Le déplacement vers un autre onglet doit produire une disposition.");
    var orderedIds = movedPages.OrderBy(page => page.DisplayOrder).Select(page => page.Id).ToArray();
    Assert(orderedIds.SequenceEqual([secondId, thirdId, firstId]),
        "Déposer la première page sur la troisième doit la placer à la position de la cible.");
    Assert(movedPages.OrderBy(page => page.DisplayOrder).Select(page => page.DisplayOrder).SequenceEqual([0, 1, 2]),
        "Les DisplayOrder des pages doivent être renumérotés sans trou.");
    return Task.CompletedTask;
}

static Task TestDragEdgeAutoScroll()
{
    var top = UltimateManager.Views.StructureEditorEngine.GetEdgeScrollDelta(0, 400);
    var nearTop = UltimateManager.Views.StructureEditorEngine.GetEdgeScrollDelta(18, 400);
    var center = UltimateManager.Views.StructureEditorEngine.GetEdgeScrollDelta(200, 400);
    var nearBottom = UltimateManager.Views.StructureEditorEngine.GetEdgeScrollDelta(382, 400);
    var bottom = UltimateManager.Views.StructureEditorEngine.GetEdgeScrollDelta(400, 400);

    Assert(top < 0 && nearTop < 0 && Math.Abs(nearTop) < Math.Abs(top),
        "Le défilement doit accélérer progressivement en approchant du bord supérieur.");
    Assert(center == 0,
        "Aucun défilement automatique ne doit se produire au centre de la zone.");
    Assert(nearBottom > 0 && bottom > 0 && nearBottom < bottom,
        "Le défilement doit accélérer progressivement en approchant du bord inférieur.");
    Assert(UltimateManager.Views.StructureEditorEngine.GetEdgeScrollDelta(10, 0) == 0 &&
           UltimateManager.Views.StructureEditorEngine.GetEdgeScrollDelta(double.NaN, 400) == 0,
        "Les dimensions ou positions invalides doivent désactiver le défilement automatique.");
    return Task.CompletedTask;
}

static Task TestDragListEmptyKeyRejected()
{
    var coordinator = new UltimateManager.Views.StructureEditorEngine();
    var rejected = false;
    try
    {
        coordinator.Begin(UltimateManager.Views.StructureEditorEngine.DragKind.List, Guid.Empty);
    }
    catch (ArgumentException)
    {
        rejected = true;
    }

    Assert(rejected && !coordinator.IsActive,
        "Une liste sans clé stable ne peut pas démarrer une session de déplacement.");
    coordinator.Begin(UltimateManager.Views.StructureEditorEngine.DragKind.List, Guid.Empty, sourceKey: "agenda");
    Assert(coordinator.IsListDrag && coordinator.SourceKey == "agenda",
        "Une liste doit pouvoir démarrer avec une clé stable et sans identifiant GUID artificiel.");
    coordinator.End();
    return Task.CompletedTask;
}

static Task TestDragListTargetRules()
{
    var coordinator = new UltimateManager.Views.StructureEditorEngine();
    var blockId = Guid.NewGuid();
    var standaloneFieldId = Guid.NewGuid();
    coordinator.Begin(UltimateManager.Views.StructureEditorEngine.DragKind.List, Guid.Empty, sourceKey: "agenda-widget");

    Assert(coordinator.IsListDrag, "Une liste doit avoir son propre type de session.");
    Assert(coordinator.CanTargetBlock(blockId, Guid.Empty, false),
        "Une liste doit pouvoir être déposée avant ou après un bloc.");
    Assert(coordinator.CanTargetBlock(Guid.Empty, standaloneFieldId, true),
        "Une liste doit pouvoir être déposée avant ou après un champ autonome.");
    Assert(coordinator.CanTargetList("agenda"),
        "Une liste doit pouvoir être déposée avant ou après une autre liste.");
    Assert(!coordinator.CanTargetList("agenda-widget"),
        "Une liste ne peut pas être déposée sur elle-même.");
    Assert(!coordinator.CanTargetList(" "),
        "Une clé de liste vide ne peut pas être une cible.");
    coordinator.End();
    return Task.CompletedTask;
}

static Task TestDragListPageItemOrder()
{
    var pageId = Guid.NewGuid();
    var otherPageId = Guid.NewGuid();
    var firstBlockId = Guid.NewGuid();
    var lastBlockId = Guid.NewGuid();
    var page = new DynamicFormTemplatePage(pageId, "Général", 0,
    [
        new DynamicFormTemplatePageItem("Block", firstBlockId, null, 0),
        new DynamicFormTemplatePageItem("List", null, null, 1, null, "agenda-widget"),
        new DynamicFormTemplatePageItem("Block", lastBlockId, null, 2)
    ]);

    var unchangedList = DynamicFormPageLayoutOperations.MoveItemWithinPage(
        [page], pageId, "List", Guid.Empty, "Block", lastBlockId,
        sourceObjectKey: "agenda-widget");
    Assert(unchangedList is null,
        "Déposer une liste juste avant son successeur ne doit pas créer une modification.");

    var listBeforeBlock = DynamicFormPageLayoutOperations.MoveItemWithinPage(
        [page], pageId, "List", Guid.Empty, "Block", firstBlockId,
        sourceObjectKey: "agenda-widget");
    Assert(listBeforeBlock is not null &&
           listBeforeBlock[0].Items.Select(item => item.ObjectKey ?? item.BlockId?.ToString())
               .SequenceEqual(["agenda-widget", firstBlockId.ToString(), lastBlockId.ToString()]),
        "Une liste doit pouvoir être déplacée avant un bloc sans perdre sa clé.");

    var blockAfterList = DynamicFormPageLayoutOperations.MoveItemWithinPage(
        [page], pageId, "Block", firstBlockId, "List", Guid.Empty,
        placeAfter: true, targetObjectKey: "agenda-widget");
    Assert(blockAfterList is not null &&
           blockAfterList[0].Items.Select(item => item.ObjectKey ?? item.BlockId?.ToString())
               .SequenceEqual(["agenda-widget", firstBlockId.ToString(), lastBlockId.ToString()]),
        "Un bloc doit pouvoir être déplacé après une liste.");

    var listAtEnd = DynamicFormPageLayoutOperations.MoveItemToEnd(
        [page], "List", Guid.Empty, "agenda-widget");
    Assert(listAtEnd is not null &&
           listAtEnd[0].Items[^1].ObjectKey == "agenda-widget",
        "Une liste doit pouvoir être déplacée en fin de page.");

    var secondBlockId = Guid.NewGuid();
    var otherPageWithAnchor = new DynamicFormTemplatePage(otherPageId, "Autre", 1,
    [
        new DynamicFormTemplatePageItem("Block", secondBlockId, null, 0)
    ]);
    var movedBeforeAnchor = DynamicFormPageLayoutOperations.MoveItemToPageAt(
        [page, otherPageWithAnchor], "List", Guid.Empty, otherPageId,
        "Block", secondBlockId, objectKey: "agenda-widget");
    Assert(movedBeforeAnchor is not null &&
           movedBeforeAnchor[0].Items.All(item => item.ObjectKey != "agenda-widget") &&
           movedBeforeAnchor[1].Items.Select(item => item.Type == "List" ? item.ObjectKey : item.BlockId?.ToString())
               .SequenceEqual(["agenda-widget", secondBlockId.ToString()]),
        "Un déplacement inter-page avec position doit déplacer l'élément et l'insérer avant l'ancre en une transformation.");
    var cancelledMove = DynamicFormPageLayoutOperations.MoveItemToPageAt(
        [page, otherPageWithAnchor], "List", Guid.Empty, otherPageId,
        "Block", Guid.NewGuid(), objectKey: "agenda-widget");
    Assert(cancelledMove is null &&
           page.Items.Any(item => item.ObjectKey == "agenda-widget") &&
           otherPageWithAnchor.Items.Count == 1,
        "Une destination invalide/annulée ne doit produire aucune mutation.");

    var otherPage = new DynamicFormTemplatePage(otherPageId, "Autre", 1, []);
    var movedToPage = DynamicFormPageLayoutOperations.MoveItemToPage(
        [page, otherPage], "List", Guid.Empty, otherPageId, "agenda-widget");
    Assert(movedToPage is not null &&
           movedToPage[0].Items.All(item => item.ObjectKey != "agenda-widget") &&
           movedToPage[1].Items.Single().ObjectKey == "agenda-widget",
        "Une liste doit pouvoir être déplacée vers une autre page en conservant sa clé.");
    return Task.CompletedTask;
}

static Task TestDragListPayloadParser()
{
    Assert(UltimateManager.Views.DragPayloadParser.TryGetString(
            "UltimateManager|list|agenda-widget", "client-list-key", out var key) &&
           key == "agenda-widget",
        "Le payload texte doit restaurer la clé stable d'une liste.");
    Assert(!UltimateManager.Views.DragPayloadParser.TryGetString(
            "UltimateManager|block|agenda-widget", "client-list-key", out _),
        "Un payload de bloc ne doit pas être interprété comme une clé de liste.");
    Assert(!UltimateManager.Views.DragPayloadParser.TryGetString(
            "UltimateManager|list| ", "client-list-key", out _),
        "Une clé de liste vide doit être rejetée.");
    return Task.CompletedTask;
}

static Task TestDragPalettePayloadFallback()
{
    Assert(UltimateManager.Views.DragPayloadParser.TryGetPalette(
            "UltimateManager|palette|block", out var blockKind, out var blockType, out var blockLabel) &&
           blockKind == "block" && blockType.Length == 0 && blockLabel.Length == 0,
        "Le payload texte doit permettre d'ajouter un bloc sans propriétés personnalisées.");

    var encodedLabel = Uri.EscapeDataString("Téléphone | professionnel");
    Assert(UltimateManager.Views.DragPayloadParser.TryGetPalette(
            $"UltimateManager|palette|field|Phone|{encodedLabel}",
            out var fieldKind, out var fieldType, out var fieldLabel) &&
           fieldKind == "field" && fieldType == "Phone" &&
           fieldLabel == "Téléphone | professionnel",
        "Le payload texte doit préserver le type et le libellé Unicode contenant un séparateur.");

    Assert(UltimateManager.Views.DragPayloadParser.TryGetPalette(
            "UltimateManager|palette|field|Text|", out _, out var emptyLabelType, out var emptyLabel) &&
           emptyLabelType == "Text" && emptyLabel.Length == 0,
        "Un champ de palette doit pouvoir être inséré avec un libellé vide.");

    Assert(!UltimateManager.Views.DragPayloadParser.TryGetPalette(
            "UltimateManager|block|not-a-palette", out _, out _, out _),
        "Un payload de bloc existant ne doit pas être interprété comme un élément de palette.");
    Assert(!UltimateManager.Views.DragPayloadParser.TryGetPalette(
            "UltimateManager|palette|field|", out _, out _, out _),
        "Un payload de champ incomplet doit être rejeté.");
    Assert(!UltimateManager.Views.DragPayloadParser.TryGetPalette(
            "OtherApp|palette|block", out _, out _, out _),
        "Un payload provenant d'une autre application doit être rejeté.");

    var partialPayload = $"UltimateManager|palette|field|Phone|{encodedLabel}";
    Assert(UltimateManager.Views.DragPayloadParser.TryGetPalette(
            partialPayload, true, "field", false, null, false, null,
            out var partialKind, out var partialType, out var partialLabel) &&
           partialKind == "field" && partialType == "Phone" &&
           partialLabel == "Téléphone | professionnel",
        "Les propriétés absentes doivent être complétées par le payload texte validé.");
    Assert(UltimateManager.Views.DragPayloadParser.TryGetPalette(
            partialPayload, true, "field", true, "Phone", false, null,
            out _, out var typeFallback, out var labelFallback) &&
           typeFallback == "Phone" && labelFallback == "Téléphone | professionnel",
        "Un libellé absent doit être restauré sans perdre les autres propriétés présentes.");
    Assert(!UltimateManager.Views.DragPayloadParser.TryGetPalette(
            partialPayload, true, "field", true, "Email", true, "Autre",
            out _, out _, out _),
        "Des propriétés de palette contradictoires avec le payload doivent être rejetées.");
    Assert(UltimateManager.Views.DragPayloadParser.TryGetPalette(
            null, true, "field", true, "Text", true, string.Empty,
            out _, out var propertyOnlyType, out var propertyOnlyLabel) &&
           propertyOnlyType == "Text" && propertyOnlyLabel.Length == 0,
        "Les propriétés seules doivent rester valides, y compris avec un libellé vide.");

    return Task.CompletedTask;
}

static Task TestDragMetadataConsistency()
{
    var blockId = Guid.NewGuid();
    var blockPayload = $"UltimateManager|block|{blockId}";

    Assert(UltimateManager.Views.DragPayloadParser.TryGetGuid(
            blockPayload, "client-block-id", true, blockId.ToString(), out var parsedBlock) &&
           parsedBlock == blockId,
        "Les propriétés et le payload texte cohérents doivent être acceptés.");
    Assert(!UltimateManager.Views.DragPayloadParser.TryGetGuid(
            blockPayload, "client-block-id", true, Guid.NewGuid().ToString(), out _),
        "Un identifiant de propriété différent du payload doit être rejeté.");
    Assert(!UltimateManager.Views.DragPayloadParser.TryGetGuid(
            blockPayload, "client-block-id", true, "not-a-guid", out _),
        "Une propriété d'identifiant mal formée ne doit pas être ignorée au profit du texte.");
    Assert(UltimateManager.Views.DragPayloadParser.TryGetGuid(
            null, "client-block-id", true, blockId.ToString(), out var propertyOnly) &&
           propertyOnly == blockId,
        "Une propriété valide doit rester utilisable lorsque la plateforme omet le texte.");

    const string listPayload = "UltimateManager|list|agenda-widget";
    Assert(UltimateManager.Views.DragPayloadParser.TryGetString(
            listPayload, "client-list-key", true, "agenda-widget", out var listKey) &&
           listKey == "agenda-widget",
        "Une clé de liste identique dans les deux représentations doit être acceptée.");
    Assert(!UltimateManager.Views.DragPayloadParser.TryGetString(
            listPayload, "client-list-key", true, "agenda", out _),
        "Une clé de liste contradictoire doit être rejetée.");
    Assert(!UltimateManager.Views.DragPayloadParser.TryGetString(
            listPayload, "client-list-key", true, " ", out _),
        "Une propriété de clé vide ne doit pas être remplacée silencieusement par le payload.");

    return Task.CompletedTask;
}

static Task TestDragEmptySourceRejected()
{
    var coordinator = new UltimateManager.Views.StructureEditorEngine();
    var rejected = false;
    try
    {
        coordinator.Begin(UltimateManager.Views.StructureEditorEngine.DragKind.Block, Guid.Empty);
    }
    catch (ArgumentException)
    {
        rejected = true;
    }

    Assert(rejected, "Une session ne peut pas démarrer avec une source sans identifiant.");
    Assert(!coordinator.IsActive, "Un démarrage invalide ne doit pas laisser une session active.");
    return Task.CompletedTask;
}

static Task TestDragPayloadKindGuard()
{
    var id = Guid.NewGuid();
    var pagePayload = $"UltimateManager|page|{id}";
    var blockPayload = $"UltimateManager|block|{id}";
    var fieldPayload = $"UltimateManager|field|{id}|{Guid.Empty}";

    Assert(UltimateManager.Views.DragPayloadParser.TryGetGuid(pagePayload, "client-page-id", out var parsedPage) &&
           parsedPage == id,
        "Le secours texte doit reconnaître un identifiant de page.");
    Assert(!UltimateManager.Views.DragPayloadParser.TryGetGuid(pagePayload, "client-block-id", out _),
        "Un identifiant de page ne doit jamais être interprété comme un identifiant de bloc.");
    Assert(!UltimateManager.Views.DragPayloadParser.TryGetGuid(pagePayload, "client-field-id", out _),
        "Un identifiant de page ne doit jamais être interprété comme un identifiant de champ.");
    Assert(UltimateManager.Views.DragPayloadParser.TryGetGuid(blockPayload, "client-block-id", out var parsedBlock) &&
           parsedBlock == id,
        "Le secours texte doit reconnaître un identifiant de bloc.");
    Assert(UltimateManager.Views.DragPayloadParser.TryGetGuid(fieldPayload, "client-field-id", out var parsedField) &&
           parsedField == id,
        "Le secours texte doit reconnaître un identifiant de champ.");
    Assert(UltimateManager.Views.DragPayloadParser.TryGetGuid(fieldPayload, "client-field-block-id", out var parentId) &&
           parentId == Guid.Empty,
        "Le secours texte doit préserver le parent vide d'un champ autonome.");
    Assert(!UltimateManager.Views.DragPayloadParser.TryGetGuid(blockPayload, "client-field-block-id", out _),
        "Un payload de bloc ne doit pas fournir de parent de champ.");
    return Task.CompletedTask;
}

static Task TestDragPageItemInsertionOrder()
{
    var pageId = Guid.NewGuid();
    var first = Guid.NewGuid();
    var second = Guid.NewGuid();
    var third = Guid.NewGuid();
    var page = new DynamicFormTemplatePage(pageId, "Général", 0,
    [
        new DynamicFormTemplatePageItem("Block", first, null, 0),
        new DynamicFormTemplatePageItem("Block", second, null, 1),
        new DynamicFormTemplatePageItem("Block", third, null, 2)
    ]);

    var unchangedBefore = DynamicFormPageLayoutOperations.MoveItemWithinPage(
        [page], pageId, "Block", first, "Block", second);
    Assert(unchangedBefore is null,
        "Déposer un bloc juste avant son successeur ne doit pas créer une modification.");

    var unchangedAfter = DynamicFormPageLayoutOperations.MoveItemWithinPage(
        [page], pageId, "Block", second, "Block", first, placeAfter: true);
    Assert(unchangedAfter is null,
        "Déposer un bloc juste après son prédécesseur ne doit pas créer une modification.");

    var before = DynamicFormPageLayoutOperations.MoveItemWithinPage(
        [page], pageId, "Block", first, "Block", third);
    Assert(before is not null, "Un déplacement avant une cible valide doit être accepté.");
    Assert(before![0].Items.Select(item => item.BlockId).SequenceEqual([second, first, third]),
        "Un dépôt avant la troisième carte doit insérer la source juste avant celle-ci.");

    var after = DynamicFormPageLayoutOperations.MoveItemWithinPage(
        [page], pageId, "Block", first, "Block", third, placeAfter: true);
    Assert(after is not null, "Un déplacement après une cible valide doit être accepté.");
    Assert(after![0].Items.Select(item => item.BlockId).SequenceEqual([second, third, first]),
        "Un dépôt après la troisième carte doit insérer la source juste après celle-ci.");
    return Task.CompletedTask;
}

static Task TestRecordFieldBlockOwnershipIsTemplateScopedAsync() =>
    WithDynamicServiceAndDatabaseAsync(async (service, database) =>
{
    var template = await service.CreateTemplateAsync("Modèle principal");
    var block = await service.AddBlockAsync(template.Template.Id, "Bloc principal");
    var field = await service.AddFieldAsync(block.Id, "Champ principal", FieldType.ShortText);
    var foreignTemplate = await service.CreateTemplateAsync("Modèle étranger");
    var record = await service.GetOrCreateRecordAsync(Guid.NewGuid(), template.Template.Id);
    var foreignFieldId = Guid.NewGuid();

    using (var raw = new SQLite.SQLiteConnection(database.DatabasePath))
    {
        raw.Execute(
            "INSERT INTO FieldDefinitions (Id, BlockDefinitionId, TemplateId, Label, FieldType, DisplayOrder, OptionsJson) VALUES (?, ?, ?, ?, ?, ?, ?)",
            foreignFieldId, block.Id, foreignTemplate.Template.Id, "Champ étranger", (int)FieldType.ShortText, 0, "[]");
        raw.Execute(
            "INSERT INTO FieldValues (Id, EntityRecordId, FieldDefinitionId, ValueJson, UpdatedAt) VALUES (?, ?, ?, ?, ?)",
            Guid.NewGuid(), record.Record.Id, foreignFieldId, "\"valeur étrangère\"", DateTime.UtcNow);
    }

    var loaded = await service.GetRecordAsync(record.Record.Id);
    Assert(loaded is not null, "La fiche valide n'a pas été relue.");
    Assert(loaded!.Blocks.SelectMany(item => item.Values).All(value => value.FieldDefinitionId != foreignFieldId),
        "Une valeur d'un champ rattaché à un autre modèle a été exposée dans la fiche.");
    await AssertThrowsAsync<InvalidOperationException>(() =>
        service.SaveFieldValueAsync(record.Record.Id, foreignFieldId, "\"modification interdite\""));
});

static async Task TestBackupAttachmentSizeLimits()
{
    long total = 0;
    BackupArchiveValidator.ValidateAttachmentSize(BackupArchiveValidator.MaximumExpandedEntryBytes, ref total);
    Assert(total == BackupArchiveValidator.MaximumExpandedEntryBytes,
        "Une pièce jointe à la limite individuelle doit être acceptée.");

    var individualFailure = await CaptureExceptionAsync(() => Task.Run(() =>
        BackupArchiveValidator.ValidateAttachmentSize(BackupArchiveValidator.MaximumExpandedEntryBytes + 1, ref total)));
    Assert(individualFailure is InvalidDataException,
        "Une pièce jointe dépassant la limite individuelle doit être rejetée.");

    total = BackupArchiveValidator.MaximumExpandedArchiveBytes - 10;
    var aggregateFailure = await CaptureExceptionAsync(() => Task.Run(() =>
        BackupArchiveValidator.ValidateAttachmentSize(11, ref total)));
    Assert(aggregateFailure is InvalidDataException && total == BackupArchiveValidator.MaximumExpandedArchiveBytes - 10,
        "Le dépassement du budget global doit être rejeté sans modifier le cumul.");

    total = 0;
    var negativeFailure = await CaptureExceptionAsync(() => Task.Run(() =>
        BackupArchiveValidator.ValidateAttachmentSize(-1, ref total)));
    Assert(negativeFailure is InvalidDataException,
        "Une taille de pièce jointe négative doit être rejetée.");

    total = -1;
    var invalidTotalFailure = await CaptureExceptionAsync(() => Task.Run(() =>
        BackupArchiveValidator.ValidateAttachmentSize(1, ref total)));
    Assert(invalidTotalFailure is InvalidDataException,
        "Un cumul initial négatif doit être rejeté.");

    total = long.MaxValue;
    var overflowFailure = await CaptureExceptionAsync(() => Task.Run(() =>
        BackupArchiveValidator.ValidateAttachmentSize(1, ref total)));
    Assert(overflowFailure is InvalidDataException,
        "Un dépassement arithmétique doit être converti en erreur de données invalide.");
}

static Task TestTemplatePropagationPreservesDanglingReferencesAsync() =>
    WithDynamicServiceAndDatabaseAsync(async (service, database) =>
{
    var source = await service.CreateTemplateAsync("Nouveau modèle réutilisable");
    var sourceBlock = await service.AddBlockAsync(source.Template.Id, "Nouvelles informations");
    await service.AddFieldAsync(sourceBlock.Id, "Note", FieldType.ShortText);

    var previous = await service.CreateTemplateAsync("Ancien modèle privé");
    var previousBlock = await service.AddBlockAsync(previous.Template.Id, "Anciennes informations");
    await service.AddFieldAsync(previousBlock.Id, "Ancienne note", FieldType.ShortText);
    var previousDefinition = await service.GetTemplateAsync(previous.Template.Id)
        ?? throw new InvalidOperationException("L’ancien modèle est introuvable.");
    var client = CreateClient("Contact", "Références");
    await service.CreateClientWithDraftAsync(client, previousDefinition, new Dictionary<Guid, string>());
    var clientRecord = await service.GetRecordForExternalEntityAsync(client.Id)
        ?? throw new InvalidOperationException("La fiche du contact est introuvable.");
    var privateTemplateId = clientRecord.Record.TemplateId;
    var privateTemplate = await service.GetTemplateAsync(privateTemplateId)
        ?? throw new InvalidOperationException("Le modèle privé du contact est introuvable.");
    var privateBlockId = privateTemplate.Blocks.Single().Block.Id;
    var privateFieldId = privateTemplate.Blocks.Single().Fields.Single().Id;

    var unrelatedTemplate = await service.CreateTemplateAsync("Fiche indépendante");
    var unrelatedRecord = await service.CreateRecordAsync(unrelatedTemplate.Template.Id);
    var danglingInstance = new BlockInstance
    {
        Id = Guid.NewGuid(),
        EntityRecordId = unrelatedRecord.Record.Id,
        BlockDefinitionId = privateBlockId,
        Name = "Référence conservée",
        DisplayOrder = 0
    };
    var danglingValue = new FieldValue
    {
        Id = Guid.NewGuid(),
        EntityRecordId = unrelatedRecord.Record.Id,
        FieldDefinitionId = privateFieldId,
        ValueJson = "\"valeur à conserver\"",
        UpdatedAt = DateTime.UtcNow
    };
    await database.ExecuteTransactionAsync(connection =>
    {
        connection.Insert(danglingInstance);
        connection.Insert(danglingValue);
    });

    await service.ApplyTemplateToAllClientsAsync(source.Template.Id);

    var preserved = await database.ReadAsync(async connection => (
        Template: await connection.FindAsync<EntityTemplate>(privateTemplateId),
        Block: await connection.FindAsync<BlockDefinition>(privateBlockId),
        Field: await connection.FindAsync<FieldDefinition>(privateFieldId),
        Instance: await connection.FindAsync<BlockInstance>(danglingInstance.Id),
        Value: await connection.FindAsync<FieldValue>(danglingValue.Id)));
    Assert(preserved.Template is not null && preserved.Block is not null && preserved.Field is not null &&
           preserved.Instance is not null && preserved.Value?.ValueJson == danglingValue.ValueJson,
        "La propagation ne doit pas supprimer les références orphelines encore utilisées par une autre fiche.");
});

static Task TestStructureReplacementRejectsForeignReferencesAsync() =>
    WithDynamicServiceAndDatabaseAsync(async (service, database) =>
{
    var template = await service.CreateTemplateAsync("Modèle protégé");
    var block = await service.AddBlockAsync(template.Template.Id, "Bloc protégé");
    var field = await service.AddFieldAsync(block.Id, "Champ protégé", FieldType.ShortText);
    var foreignRecord = new EntityRecord
    {
        Id = Guid.NewGuid(),
        WorkspaceId = Guid.NewGuid(),
        TemplateId = template.Template.Id,
        ExternalEntityId = Guid.NewGuid(),
        EntityType = "Client",
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };
    var foreignInstance = new BlockInstance
    {
        Id = Guid.NewGuid(),
        EntityRecordId = foreignRecord.Id,
        BlockDefinitionId = block.Id,
        Name = block.Name,
        DisplayOrder = 0
    };
    var foreignValue = new FieldValue
    {
        Id = Guid.NewGuid(),
        EntityRecordId = foreignRecord.Id,
        FieldDefinitionId = field.Id,
        ValueJson = "\"valeur étrangère\"",
        UpdatedAt = DateTime.UtcNow
    };
    await database.ExecuteTransactionAsync(connection =>
    {
        connection.Insert(foreignRecord);
        connection.Insert(foreignInstance);
        connection.Insert(foreignValue);
    });

    var repository = new UltimateManager.Infrastructure.Persistence.SqliteDynamicFormStructureRepository(
        database, new WorkspaceContextStub(template.Template.WorkspaceId));
    await AssertThrowsAsync<InvalidOperationException>(() =>
        repository.ReplaceStructureAsync(
            template.Template.Id,
            Array.Empty<UltimateManager.Application.Abstractions.DynamicFormTemplateBlock>(),
            Array.Empty<UltimateManager.Application.Abstractions.DynamicFormTemplateField>(),
            template.Pages.ToArray()));

    var preserved = await database.ReadAsync(async connection => (
        Block: await connection.FindAsync<BlockDefinition>(block.Id),
        Field: await connection.FindAsync<FieldDefinition>(field.Id),
        Record: await connection.FindAsync<EntityRecord>(foreignRecord.Id),
        Instance: await connection.FindAsync<BlockInstance>(foreignInstance.Id),
        Value: await connection.FindAsync<FieldValue>(foreignValue.Id)));
    Assert(preserved.Block is not null && preserved.Field is not null &&
           preserved.Record is not null && preserved.Instance is not null &&
           preserved.Value?.ValueJson == foreignValue.ValueJson,
        "Le remplacement de structure doit préserver les données d’un autre Workspace.");
});

static Task TestReusableContactTemplateRejectsInvalidStructureAsync() =>
    WithDynamicServiceAndDatabaseAsync(async (service, database) =>
    {
        var repository = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactTemplateRepository(database);
        var workspaceId = Guid.NewGuid();
        var duplicateBlockId = Guid.NewGuid();
        var validBlock = new UltimateManager.Application.Abstractions.ReusableContactTemplateBlock(
            duplicateBlockId, "Coordonnées", 0, Array.Empty<UltimateManager.Application.Abstractions.ReusableContactTemplateField>());
        var duplicateBlocks = new UltimateManager.Application.Abstractions.ReusableContactTemplateDefinition(
            "Client", new[] { validBlock, validBlock });
        await AssertThrowsAsync<InvalidOperationException>(async () =>
            await repository.SaveReusableAsync(workspaceId, "Doublons", duplicateBlocks));

        var validBlockId = Guid.NewGuid();
        var missingFieldId = Guid.NewGuid();
        var invalidPage = new UltimateManager.Application.Abstractions.DynamicFormTemplatePage(
            Guid.NewGuid(), "Général", 0,
            new[]
            {
                new UltimateManager.Application.Abstractions.DynamicFormTemplatePageItem(
                    "Field", null, missingFieldId, 0)
            });
        var invalidLayout = new UltimateManager.Application.Abstractions.ReusableContactTemplateDefinition(
            "Client",
            new[]
            {
                new UltimateManager.Application.Abstractions.ReusableContactTemplateBlock(
                    validBlockId, "Coordonnées", 0,
                    Array.Empty<UltimateManager.Application.Abstractions.ReusableContactTemplateField>())
            },
            Pages: new[] { invalidPage });
        await AssertThrowsAsync<InvalidOperationException>(async () =>
            await repository.SaveReusableAsync(workspaceId, "Page invalide", invalidLayout));

        var duplicatedPageBlock = new UltimateManager.Application.Abstractions.DynamicFormTemplatePage(
            Guid.NewGuid(), "Général", 0,
            new[]
            {
                new UltimateManager.Application.Abstractions.DynamicFormTemplatePageItem(
                    "Block", validBlockId, null, 0),
                new UltimateManager.Application.Abstractions.DynamicFormTemplatePageItem(
                    "Block", validBlockId, null, 1)
            });
        var duplicatedPageLayout = new UltimateManager.Application.Abstractions.ReusableContactTemplateDefinition(
            "Client",
            new[]
            {
                new UltimateManager.Application.Abstractions.ReusableContactTemplateBlock(
                    validBlockId, "Coordonnées", 0,
                    Array.Empty<UltimateManager.Application.Abstractions.ReusableContactTemplateField>())
            },
            Pages: new[] { duplicatedPageBlock });
        await AssertThrowsAsync<InvalidOperationException>(async () =>
            await repository.SaveReusableAsync(workspaceId, "Bloc répété dans les pages", duplicatedPageLayout));

        var duplicatedPageFieldId = Guid.NewGuid();
        var duplicatedPageField = new UltimateManager.Application.Abstractions.ReusableContactTemplateField(
            duplicatedPageFieldId, "Email", FieldType.Email, 0, "[]");
        var duplicatedFieldPage = new UltimateManager.Application.Abstractions.DynamicFormTemplatePage(
            Guid.NewGuid(), "Général", 0,
            new[]
            {
                new UltimateManager.Application.Abstractions.DynamicFormTemplatePageItem(
                    "Field", null, duplicatedPageFieldId, 0),
                new UltimateManager.Application.Abstractions.DynamicFormTemplatePageItem(
                    "Field", null, duplicatedPageFieldId, 1)
            });
        var duplicatedFieldLayout = new UltimateManager.Application.Abstractions.ReusableContactTemplateDefinition(
            "Client",
            new[]
            {
                new UltimateManager.Application.Abstractions.ReusableContactTemplateBlock(
                    Guid.NewGuid(), "Coordonnées", 0, new[] { duplicatedPageField })
            },
            Pages: new[] { duplicatedFieldPage });
        await AssertThrowsAsync<InvalidOperationException>(async () =>
            await repository.SaveReusableAsync(workspaceId, "Champ répété dans les pages", duplicatedFieldLayout));

        var wrongEntityType = new UltimateManager.Application.Abstractions.ReusableContactTemplateDefinition(
            "Supplier", Array.Empty<UltimateManager.Application.Abstractions.ReusableContactTemplateBlock>());
        await AssertThrowsAsync<InvalidOperationException>(async () =>
            await repository.SaveReusableAsync(workspaceId, "Type invalide", wrongEntityType));

        var invalidFieldType = new UltimateManager.Application.Abstractions.ReusableContactTemplateDefinition(
            "Client",
            new[]
            {
                new UltimateManager.Application.Abstractions.ReusableContactTemplateBlock(
                    Guid.NewGuid(), "Coordonnées", 0,
                    new[]
                    {
                        new UltimateManager.Application.Abstractions.ReusableContactTemplateField(
                            Guid.NewGuid(), "Champ invalide", (FieldType)999, 0, "[]")
                    })
            });
        await AssertThrowsAsync<InvalidOperationException>(async () =>
            await repository.SaveReusableAsync(workspaceId, "Type de champ invalide", invalidFieldType));

        var blankSource = await service.CreateTemplateAsync("Source à libellés facultatifs");
        var blankBlock = await service.AddBlockAsync(blankSource.Template.Id, "Coordonnées");
        var blankField = await service.AddFieldAsync(blankBlock.Id, string.Empty, FieldType.ShortText);
        var duplicateBlankField = await service.AddFieldAsync(blankBlock.Id, string.Empty, FieldType.ShortText);
        await database.ExecuteTransactionAsync(connection =>
        {
            var stored = connection.Find<EntityTemplate>(blankSource.Template.Id)
                ?? throw new InvalidOperationException("Le template de test est introuvable.");
            stored.WorkspaceId = workspaceId;
            stored.EntityType = "Client";
            stored.IsReusable = false;
            stored.OwnerEntityId = Guid.NewGuid();
            stored.OwnerEntityType = "Client";
            connection.Update(stored);
        });
        var blankFieldLabels = new UltimateManager.Application.Abstractions.ReusableContactTemplateDefinition(
            "Client",
            new[]
            {
                new UltimateManager.Application.Abstractions.ReusableContactTemplateBlock(
                    blankBlock.Id, string.Empty, 0,
                    new[]
                    {
                        new UltimateManager.Application.Abstractions.ReusableContactTemplateField(
                            blankField.Id, string.Empty, FieldType.ShortText, 0, "[]"),
                        new UltimateManager.Application.Abstractions.ReusableContactTemplateField(
                            duplicateBlankField.Id, string.Empty, FieldType.ShortText, 1, "[]")
                    })
            });
        var savedBlankTemplateId = await repository.SaveReusableAsync(
            workspaceId, "Libellés facultatifs", blankFieldLabels);
        Assert(savedBlankTemplateId != Guid.Empty,
            "Les libellés vides ou dupliqués ne doivent pas empêcher la sauvegarde d'un template réutilisable.");

        var draftRepository = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactDraftRepository(
            database, new WorkspaceContextStub(workspaceId));
        var invalidDraft = new UltimateManager.Application.Abstractions.ContactDraftDefinition(
            "Client",
            Array.Empty<UltimateManager.Application.Abstractions.ContactDraftBlock>(),
            Pages: new[]
            {
                new UltimateManager.Application.Abstractions.DynamicFormTemplatePage(
                    Guid.NewGuid(), "Général", 0,
                    new[]
                    {
                        new UltimateManager.Application.Abstractions.DynamicFormTemplatePageItem(
                            "Block", Guid.NewGuid(), null, 0)
                    })
            });
        await AssertThrowsAsync<InvalidOperationException>(async () =>
            await draftRepository.CreateAsync(
                new UltimateManager.Domain.Entities.Contact { Id = Guid.NewGuid() },
                invalidDraft,
                new Dictionary<Guid, string>()));

        var duplicatedDraftBlockId = Guid.NewGuid();
        var duplicatedDraft = new UltimateManager.Application.Abstractions.ContactDraftDefinition(
            "Client",
            new[]
            {
                new UltimateManager.Application.Abstractions.ContactDraftBlock(
                    duplicatedDraftBlockId, "Coordonnées", 0,
                    Array.Empty<UltimateManager.Application.Abstractions.ContactDraftField>())
            },
            Pages: new[]
            {
                new UltimateManager.Application.Abstractions.DynamicFormTemplatePage(
                    Guid.NewGuid(), "Général", 0,
                    new[]
                    {
                        new UltimateManager.Application.Abstractions.DynamicFormTemplatePageItem(
                            "Block", duplicatedDraftBlockId, null, 0),
                        new UltimateManager.Application.Abstractions.DynamicFormTemplatePageItem(
                            "Block", duplicatedDraftBlockId, null, 1)
                    })
            });
        await AssertThrowsAsync<InvalidOperationException>(async () =>
            await draftRepository.CreateAsync(
                new UltimateManager.Domain.Entities.Contact { Id = Guid.NewGuid() },
                duplicatedDraft,
                new Dictionary<Guid, string>()));

        var provisioningRepository =
            new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactTemplateProvisioningRepository(database);
        var unboundSource = new UltimateManager.Application.Abstractions.ReusableContactTemplateDefinition(
            "Client", Array.Empty<UltimateManager.Application.Abstractions.ReusableContactTemplateBlock>());
        await AssertThrowsAsync<InvalidOperationException>(async () =>
            await provisioningRepository.EnsurePrivateAsync(
                workspaceId, Guid.NewGuid(), Guid.Empty, unboundSource));

        var privateSource = await service.CreateTemplateAsync("Source privée");
        await database.ExecuteTransactionAsync(connection =>
        {
            var stored = connection.Find<EntityTemplate>(privateSource.Template.Id)
                ?? throw new InvalidOperationException("Le template de test est introuvable.");
            stored.WorkspaceId = workspaceId;
            stored.EntityType = "Client";
            stored.IsReusable = false;
            stored.OwnerEntityId = Guid.NewGuid();
            connection.Update(stored);
        });
        var validShape = new UltimateManager.Application.Abstractions.ReusableContactTemplateDefinition(
            "Client", Array.Empty<UltimateManager.Application.Abstractions.ReusableContactTemplateBlock>());
        await AssertThrowsAsync<InvalidOperationException>(async () =>
            await provisioningRepository.EnsurePrivateAsync(
                workspaceId, Guid.NewGuid(), privateSource.Template.Id, validShape));
    });

static Task TestStructureDeleteRejectsSameWorkspaceForeignRecordReferencesAsync() =>
    WithDynamicServiceAndDatabaseAsync(async (service, database) =>
{
    var template = await service.CreateTemplateAsync("Modèle protégé");
    var block = await service.AddBlockAsync(template.Template.Id, "Bloc protégé");
    var field = await service.AddFieldAsync(block.Id, "Champ protégé", FieldType.ShortText);
    var unrelatedTemplate = await service.CreateTemplateAsync("Modèle indépendant");
    var unrelatedRecord = await service.CreateRecordAsync(unrelatedTemplate.Template.Id);
    var foreignInstance = new BlockInstance
    {
        Id = Guid.NewGuid(),
        EntityRecordId = unrelatedRecord.Record.Id,
        BlockDefinitionId = block.Id,
        Name = block.Name,
        DisplayOrder = 0
    };
    var foreignValue = new FieldValue
    {
        Id = Guid.NewGuid(),
        EntityRecordId = unrelatedRecord.Record.Id,
        FieldDefinitionId = field.Id,
        ValueJson = "\"valeur à préserver\"",
        UpdatedAt = DateTime.UtcNow
    };
    await database.ExecuteTransactionAsync(connection =>
    {
        connection.Insert(foreignInstance);
        connection.Insert(foreignValue);
    });

    await AssertThrowsAsync<InvalidOperationException>(() => service.DeleteBlockAsync(block.Id));
    await AssertThrowsAsync<InvalidOperationException>(() => service.DeleteFieldAsync(field.Id));

    var preserved = await database.ReadAsync(async connection => (
        Block: await connection.FindAsync<BlockDefinition>(block.Id),
        Field: await connection.FindAsync<FieldDefinition>(field.Id),
        Instance: await connection.FindAsync<BlockInstance>(foreignInstance.Id),
        Value: await connection.FindAsync<FieldValue>(foreignValue.Id)));
    Assert(preserved.Block is not null && preserved.Field is not null &&
           preserved.Instance is not null && preserved.Value?.ValueJson == foreignValue.ValueJson,
        "La suppression doit aussi préserver les références issues d’une autre fiche du même Workspace.");
});

static Task TestContactPropagationRejectsCrossBlockFieldOwnershipAsync() =>
    WithDynamicServiceAndDatabaseAsync(async (service, database) =>
    {
        var source = await service.CreateTemplateAsync("Modèle source");
        var firstBlock = await service.AddBlockAsync(source.Template.Id, "Bloc A");
        var secondBlock = await service.AddBlockAsync(source.Template.Id, "Bloc B");
        var field = await service.AddFieldAsync(firstBlock.Id, "Champ du bloc A", FieldType.ShortText);

        var invalidDefinition = new UltimateManager.Application.Abstractions.ReusableContactTemplateDefinition(
            "Client",
            new[]
            {
                new UltimateManager.Application.Abstractions.ReusableContactTemplateBlock(
                    secondBlock.Id,
                    secondBlock.Name,
                    0,
                    new[]
                    {
                        new UltimateManager.Application.Abstractions.ReusableContactTemplateField(
                            field.Id, field.Label, field.FieldType, field.DisplayOrder, field.OptionsJson)
                    })
            });

        var repository = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactTemplateDistributionRepository(database);
        await AssertThrowsAsync<InvalidOperationException>(() =>
            repository.ApplyReusableAsync(
                source.Template.WorkspaceId,
                source.Template.Id,
                invalidDefinition,
                null));
    });

static Task TestTemplateDeleteRejectsDanglingReferencesAsync() =>
    WithDynamicServiceAndDatabaseAsync(async (service, database) =>
{
    var source = await service.CreateTemplateAsync("Modèle avec références orphelines");
    var sourceBlock = await service.AddBlockAsync(source.Template.Id, "Bloc source");
    var sourceField = await service.AddFieldAsync(sourceBlock.Id, "Champ source", FieldType.ShortText);
    var otherTemplate = await service.CreateTemplateAsync("Autre modèle");
    var otherRecord = await service.CreateRecordAsync(otherTemplate.Template.Id);
    var foreignInstance = new BlockInstance
    {
        Id = Guid.NewGuid(),
        EntityRecordId = otherRecord.Record.Id,
        BlockDefinitionId = sourceBlock.Id,
        Name = sourceBlock.Name,
        DisplayOrder = 0
    };
    var foreignValue = new FieldValue
    {
        Id = Guid.NewGuid(),
        EntityRecordId = otherRecord.Record.Id,
        FieldDefinitionId = sourceField.Id,
        ValueJson = "\"valeur à préserver\"",
        UpdatedAt = DateTime.UtcNow
    };
    await database.ExecuteTransactionAsync(connection =>
    {
        connection.Insert(foreignInstance);
        connection.Insert(foreignValue);
    });

    await AssertThrowsAsync<InvalidOperationException>(() => service.DeleteTemplateAsync(source.Template.Id));

    var preserved = await database.ReadAsync(async connection => (
        Template: await connection.FindAsync<EntityTemplate>(source.Template.Id),
        Block: await connection.FindAsync<BlockDefinition>(sourceBlock.Id),
        Field: await connection.FindAsync<FieldDefinition>(sourceField.Id),
        Instance: await connection.FindAsync<BlockInstance>(foreignInstance.Id),
        Value: await connection.FindAsync<FieldValue>(foreignValue.Id)));
    Assert(preserved.Template is not null && preserved.Block is not null && preserved.Field is not null &&
           preserved.Instance is not null && preserved.Value?.ValueJson == foreignValue.ValueJson,
        "La suppression d’un modèle doit préserver les définitions et valeurs encore référencées par une autre fiche.");
});

static async Task TestDynamicRecordsAreScopedByEntityTypeAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteDynamicFormService? service = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        service = CreateGenericDynamicFormService(coordinator, workspace);

        var externalId = Guid.NewGuid();
        var clientTemplate = await service.CreateTemplateAsync("Client", "Client");
        var supplierTemplate = await service.CreateTemplateAsync("Supplier", "Supplier");

        var clientRecord = await service.GetOrCreateRecordAsync(externalId, clientTemplate.Template.Id);
        var supplierRecord = await service.GetOrCreateRecordAsync(externalId, supplierTemplate.Template.Id);

        Assert(clientRecord.Record.Id != supplierRecord.Record.Id,
            "Deux types d'entités partageant un identifiant externe doivent avoir des fiches distinctes.");
        Assert(clientRecord.Record.EntityType == "Client", "Le record Client doit conserver son type.");
        Assert(supplierRecord.Record.EntityType == "Supplier", "Le record Supplier doit conserver son type.");

        var loadedClient = await service.GetRecordForExternalEntityAsync(externalId, "Client");
        var loadedSupplier = await service.GetRecordForExternalEntityAsync(externalId, "Supplier");
        Assert(loadedClient?.Record.Id == clientRecord.Record.Id, "La recherche typée Client a retourné une autre fiche.");
        Assert(loadedSupplier?.Record.Id == supplierRecord.Record.Id, "La recherche typée Supplier a retourné une autre fiche.");

        await AssertThrowsAsync<InvalidOperationException>(
            () => service.GetRecordForExternalEntityAsync(externalId));
    }
    finally
    {
        if (service is not null)
            await service.DisposeAsync();
        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }
        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static Task TestMoveFieldBetweenBlocksPreservesValueAsync() =>
    WithDynamicServiceAndDatabaseAsync(async (service, coordinator) =>
    {
        var template = await service.CreateTemplateAsync("Fiche déplacement inter-blocs");
        var sourceBlock = await service.AddBlockAsync(template.Template.Id, "Coordonnées");
        var targetBlock = await service.AddBlockAsync(template.Template.Id, "Informations");
        var field = await service.AddFieldAsync(sourceBlock.Id, "Information à conserver", FieldType.ShortText);
        var record = await service.CreateRecordAsync(template.Template.Id);
        const string savedValue = "\"valeur déjà enregistrée\"";
        await service.SaveFieldValuesAsync(record.Record.Id, new Dictionary<Guid, string>
        {
            [field.Id] = savedValue
        });

        var repository = new UltimateManager.Infrastructure.Persistence.SqliteDynamicFormStructureRepository(
            coordinator,
            new WorkspaceContextStub(template.Template.WorkspaceId));
        await repository.MoveFieldToBlockAsync(sourceBlock.Id, targetBlock.Id, field.Id, 0);

        var reloadedTemplate = await service.GetTemplateAsync(template.Template.Id)
            ?? throw new InvalidOperationException("Le modèle n'a pas pu être rechargé après le déplacement.");
        var movedField = reloadedTemplate.Blocks.Single(item => item.Block.Id == targetBlock.Id)
            .Fields.SingleOrDefault(item => item.Id == field.Id);
        var reloadedRecord = await service.GetRecordAsync(record.Record.Id)
            ?? throw new InvalidOperationException("La fiche n'a pas pu être rechargée après le déplacement.");
        var retainedValue = reloadedRecord.Blocks.SelectMany(item => item.Values)
            .SingleOrDefault(item => item.FieldDefinitionId == field.Id);

        Assert(movedField is not null && movedField.BlockDefinitionId == targetBlock.Id,
            "Le champ doit être transféré dans le bloc cible sans changer son identifiant.");
        Assert(retainedValue?.ValueJson == savedValue,
            "Le déplacement entre blocs doit conserver exactement la valeur déjà enregistrée.");
    });

static Task TestStandaloneFieldsPersistCloneAndDeleteAsync() =>
    WithDynamicServiceAndDatabaseAsync(async (service, _) =>
    {
        var template = await service.CreateTemplateAsync("Fiche multi-page");
        var page = template.Pages.Single();
        var secondPage = new DynamicFormTemplatePage(Guid.NewGuid(), "Coordonnées", 1, []);
        await service.UpdatePageLayoutAsync(template.Template.Id, [page, secondPage]);
        var field = await service.AddStandaloneFieldAsync(
            template.Template.Id, secondPage.Id, "Site internet", FieldType.Url);

        var reloadedTemplate = await service.GetTemplateAsync(template.Template.Id);
        Assert(reloadedTemplate?.StandaloneFields.Count == 1 &&
               reloadedTemplate.Pages.Count == 2 &&
               reloadedTemplate.Pages.Single(item => item.Id == secondPage.Id).Items.Any(item => item.FieldId == field.Id),
            "Le champ autonome ou sa référence de page n'a pas été persisté.");

        var record = await service.CreateRecordAsync(template.Template.Id);
        await service.SaveFieldValuesAsync(record.Record.Id, new Dictionary<Guid, string>
        {
            [field.Id] = "\"https://example.com\""
        });
        var reloadedRecord = await service.GetRecordAsync(record.Record.Id);
        Assert(reloadedRecord?.StandaloneFields.Single().Definition.Id == field.Id &&
               reloadedRecord.StandaloneFields.Single().Value?.ValueJson == "\"https://example.com\"",
            "La valeur du champ autonome n'a pas été sauvegardée et relue.");

        var block = await service.AddBlockAsync(template.Template.Id, "Informations générales");
        var beforeMove = await service.GetTemplateAsync(template.Template.Id)
            ?? throw new InvalidOperationException("Le modèle n'a pas pu être rechargé avant déplacement.");
        var firstPageId = page.Id;
        var secondPageId = secondPage.Id;
        var blockItem = beforeMove.Pages.SelectMany(item => item.Items)
            .Single(item => item.BlockId == block.Id);
        var standaloneItem = beforeMove.Pages.SelectMany(item => item.Items)
            .Single(item => item.FieldId == field.Id);
        var movedPages = beforeMove.Pages.Select(current =>
        {
            var items = current.Items.Where(item =>
                item.BlockId != block.Id && item.FieldId != field.Id).ToList();
            if (current.Id == secondPageId)
                items.Add(blockItem with { DisplayOrder = items.Count });
            if (current.Id == firstPageId)
                items.Add(standaloneItem with { DisplayOrder = items.Count });
            return current with
            {
                Items = items.Select((item, index) => item with { DisplayOrder = index }).ToArray()
            };
        }).ToList();
        await service.UpdatePageLayoutAsync(template.Template.Id, movedPages);

        var afterMove = await service.GetTemplateAsync(template.Template.Id)
            ?? throw new InvalidOperationException("Le modèle n'a pas pu être rechargé après déplacement.");
        Assert(afterMove.Pages.Single(item => item.Id == secondPageId).Items.Any(item => item.BlockId == block.Id) &&
               afterMove.Pages.Single(item => item.Id == firstPageId).Items.Any(item => item.FieldId == field.Id),
            "Le déplacement d'un bloc et d'un champ autonome entre pages n'a pas été persisté.");
        var recordAfterMove = await service.GetRecordAsync(record.Record.Id);
        Assert(recordAfterMove?.StandaloneFields.Single().Value?.ValueJson == "\"https://example.com\"",
            "Le déplacement de la structure a modifié la valeur du champ autonome.");

        var clone = await service.CloneTemplateAsync(template.Template.Id, "Copie");
        Assert(clone.StandaloneFields.Count == 1 &&
               clone.StandaloneFields[0].Id != field.Id &&
               clone.Pages.Count == 2 &&
               clone.Pages.SelectMany(pageItem => pageItem.Items).Any(item => item.FieldId == clone.StandaloneFields[0].Id),
            "Le clonage n'a pas remappé l'identifiant du champ autonome dans la page.");

        await service.DeleteFieldAsync(field.Id);
        var afterDelete = await service.GetTemplateAsync(template.Template.Id);
        Assert(afterDelete?.StandaloneFields.Count == 0 &&
               afterDelete.Pages.SelectMany(pageItem => pageItem.Items).All(item => item.FieldId != field.Id),
            "La suppression du champ autonome n'a pas nettoyé sa référence de page.");
    });

static async Task TestDynamicRecordsRejectTemplateEntityTypeMismatchAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteDynamicFormService? service = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        service = CreateGenericDynamicFormService(coordinator, workspace);

        var template = await service.CreateTemplateAsync("Client", "Client");
        var block = await service.AddBlockAsync(template.Template.Id, "Coordonnées");
        var field = await service.AddFieldAsync(block.Id, "Nom", FieldType.ShortText);
        var record = await service.GetOrCreateRecordAsync(Guid.NewGuid(), template.Template.Id);

        using (var raw = new SQLite.SQLiteConnection(Path.Combine(root, "ultimate-manager.db3")))
            raw.Execute("UPDATE EntityRecords SET EntityType = ? WHERE Id = ?", "Supplier", record.Record.Id);

        await AssertThrowsAsync<InvalidOperationException>(
            () => service.SaveFieldValueAsync(record.Record.Id, field.Id, "nom"));
        await AssertThrowsAsync<InvalidOperationException>(
            () => service.GetRecordAsync(record.Record.Id));
    }
    finally
    {
        if (service is not null)
            await service.DisposeAsync();
        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }
        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static Task TestCompleteBackupSnapshotIsWorkspaceScopedAsync() => WithCoordinatorAsync(async coordinator =>
{
    var firstWorkspaceId = Guid.NewGuid();
    var secondWorkspaceId = Guid.NewGuid();
    var firstWorkspace = new WorkspaceContextStub(firstWorkspaceId);
    var secondWorkspace = new WorkspaceContextStub(secondWorkspaceId);

    await new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactSchemaInitializer(
        coordinator, firstWorkspace).EnsureInitializedAsync();
    await coordinator.ExecuteTransactionAsync(connection =>
    {
        connection.Insert(new UltimateManager.Infrastructure.Persistence.Models.WorkspaceRow
        {
            Id = firstWorkspaceId, Name = "Premier espace", CreatedAt = DateTime.UtcNow
        });
        connection.Insert(new UltimateManager.Infrastructure.Persistence.Models.WorkspaceRow
        {
            Id = secondWorkspaceId, Name = "Second espace", CreatedAt = DateTime.UtcNow
        });
    });
    await new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactSchemaInitializer(
        coordinator, secondWorkspace).EnsureInitializedAsync();

    var firstContacts = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactRepository(coordinator, firstWorkspace);
    var secondContacts = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactRepository(coordinator, secondWorkspace);
    var firstContact = await firstContacts.CreateAsync(new UltimateManager.Domain.Entities.Contact
    {
        Id = Guid.NewGuid(), FirstName = "Alice", LastName = "Premier espace", CreatedAt = DateTime.UtcNow
    });
    await secondContacts.CreateAsync(new UltimateManager.Domain.Entities.Contact
    {
        Id = Guid.NewGuid(), FirstName = "Bob", LastName = "Second espace", CreatedAt = DateTime.UtcNow
    });

    var firstMeetings = new UltimateManager.Infrastructure.Persistence.Meetings.SqliteMeetingRepository(coordinator, firstWorkspace);
    var secondMeetings = new UltimateManager.Infrastructure.Persistence.Meetings.SqliteMeetingRepository(coordinator, secondWorkspace);
    var firstStart = DateTime.UtcNow.AddDays(1);
    var secondStart = DateTime.UtcNow.AddDays(2);
    await firstMeetings.SaveAsync(new UltimateManager.Domain.Entities.Meeting
    {
        ContactId = firstContact.Id, Title = "Rendez-vous du premier espace",
        StartAt = firstStart, EndAt = firstStart.AddHours(1)
    });
    await secondMeetings.SaveAsync(new UltimateManager.Domain.Entities.Meeting
    {
        Title = "Rendez-vous du second espace", StartAt = secondStart, EndAt = secondStart.AddHours(1)
    });

    await new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactDynamicFormBootstrapper(
        coordinator, firstWorkspace).EnsureInitializedAsync();

    var snapshot = await new UltimateManager.Infrastructure.Persistence.SqliteCompleteBackupSnapshotRepository(
        coordinator, firstWorkspace).GetAsync();

    var archiveBlocks = System.Text.Json.JsonSerializer.Deserialize<List<UltimateManager.Models.Backup.BackupArchiveBlockDefinition>>(
        snapshot.BlocksJson, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)) ?? [];
    var archiveFields = System.Text.Json.JsonSerializer.Deserialize<List<UltimateManager.Models.Backup.BackupArchiveFieldDefinition>>(
        snapshot.FieldsJson, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)) ?? [];
    Assert(archiveBlocks.Any(item => item.SystemRole == "contact.details") &&
           archiveFields.Any(item => item.SystemRole == "contact.phone"),
        "L’archive complète doit conserver les rôles sémantiques des définitions système.");

    Assert(snapshot.WorkspaceId == firstWorkspaceId, "Le snapshot doit identifier le workspace demandé.");
    Assert(snapshot.Contacts.Count == 1 && snapshot.Contacts[0].FirstName == "Alice",
        "Le snapshot doit inclure les contacts du workspace courant uniquement.");
    Assert(snapshot.Meetings.Count == 1 && snapshot.Meetings[0].Title == "Rendez-vous du premier espace",
        "Le snapshot doit inclure les rendez-vous du workspace courant uniquement.");
});


static Task TestWhatsAppGroupsAreWorkspaceScopedAsync() => WithCoordinatorAsync(async coordinator =>
{
    var firstWorkspaceId = Guid.NewGuid();
    var secondWorkspaceId = Guid.NewGuid();
    var firstWorkspace = new WorkspaceContextStub(firstWorkspaceId);
    var secondWorkspace = new WorkspaceContextStub(secondWorkspaceId);
    await new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactSchemaInitializer(coordinator, firstWorkspace).EnsureInitializedAsync();
    await new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactSchemaInitializer(coordinator, secondWorkspace).EnsureInitializedAsync();
    await coordinator.ExecuteTransactionAsync(connection =>
    {
        connection.Insert(new UltimateManager.Infrastructure.Persistence.Models.WorkspaceRow { Id = firstWorkspaceId, Name = "Premier", CreatedAt = DateTime.UtcNow });
        connection.Insert(new UltimateManager.Infrastructure.Persistence.Models.WorkspaceRow { Id = secondWorkspaceId, Name = "Second", CreatedAt = DateTime.UtcNow });
    });

    var firstContactRepository = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactRepository(coordinator, firstWorkspace);
    var secondContactRepository = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactRepository(coordinator, secondWorkspace);
    var firstContact = await firstContactRepository.CreateAsync(new UltimateManager.Domain.Entities.Contact
        { Id = Guid.NewGuid(), FirstName = "Alice", CreatedAt = DateTime.UtcNow });
    var secondContact = await secondContactRepository.CreateAsync(new UltimateManager.Domain.Entities.Contact
        { Id = Guid.NewGuid(), FirstName = "Bob", CreatedAt = DateTime.UtcNow });

    var firstGroups = new UltimateManager.Infrastructure.Persistence.WhatsApp.SqliteWhatsAppGroupRepository(coordinator, firstWorkspace);
    var secondGroups = new UltimateManager.Infrastructure.Persistence.WhatsApp.SqliteWhatsAppGroupRepository(coordinator, secondWorkspace);
    var group = await firstGroups.SaveAsync(new UltimateManager.Domain.Entities.WhatsAppGroup
        { Name = "Chantier", InviteUrl = "https://chat.whatsapp.com/AbCdEf", Description = "Équipe" });
    var secondGroup = await secondGroups.SaveAsync(new UltimateManager.Domain.Entities.WhatsAppGroup
        { Name = "Chantier", InviteUrl = "https://chat.whatsapp.com/ZyXwVu" });

    await firstGroups.SetContactsAsync(group.Id, [firstContact.Id]);
    await secondGroups.SetContactsAsync(secondGroup.Id, [secondContact.Id]);

    var thirdContact = await firstContactRepository.CreateAsync(new UltimateManager.Domain.Entities.Contact
        { Id = Guid.NewGuid(), FirstName = "Claire", CreatedAt = DateTime.UtcNow });
    await firstGroups.AddContactAsync(group.Id, thirdContact.Id);
    await firstGroups.AddContactAsync(group.Id, thirdContact.Id); // Idempotent association.
    var thirdResults = await firstGroups.GetForContactAsync(thirdContact.Id);
    Assert(thirdResults.Count == 1 && thirdResults[0].Id == group.Id,
        "L’ajout individuel doit associer un contact sans créer de doublon.");
    await firstGroups.RemoveContactAsync(group.Id, thirdContact.Id);
    Assert((await firstGroups.GetForContactAsync(thirdContact.Id)).Count == 0 &&
           (await firstGroups.GetForContactAsync(firstContact.Id)).Count == 1,
        "Le retrait individuel doit préserver les associations des autres contacts.");
    await AssertThrowsAsync<InvalidOperationException>(() => firstGroups.AddContactAsync(group.Id, secondContact.Id));

    var firstResults = await firstGroups.GetForContactAsync(firstContact.Id);
    var secondResults = await secondGroups.GetForContactAsync(secondContact.Id);
    Assert(firstResults.Count == 1 && firstResults[0].Id == group.Id,
        "Le groupe doit être associé au contact du premier workspace.");
    Assert(secondResults.Count == 1 && secondResults[0].Id == secondGroup.Id,
        "Un autre workspace doit pouvoir utiliser le même nom de groupe sans collision.");
    await AssertThrowsAsync<InvalidOperationException>(() => firstGroups.SetContactsAsync(group.Id, [secondContact.Id]));
    await AssertThrowsAsync<InvalidOperationException>(() => secondGroups.SetContactsAsync(group.Id, [secondContact.Id]));

    var snapshot = await new UltimateManager.Infrastructure.Persistence.SqliteCompleteBackupSnapshotRepository(coordinator, firstWorkspace).GetAsync();
    Assert(snapshot.WhatsAppGroupsJson.Contains(group.Id.ToString(), StringComparison.OrdinalIgnoreCase),
        "Le snapshot doit contenir les groupes du workspace actif.");
    Assert(snapshot.ContactWhatsAppGroupsJson.Contains(firstContact.Id.ToString(), StringComparison.OrdinalIgnoreCase),
        "Le snapshot doit contenir les associations du workspace actif.");
    Assert(!snapshot.ContactWhatsAppGroupsJson.Contains(secondContact.Id.ToString(), StringComparison.OrdinalIgnoreCase),
        "Le snapshot ne doit jamais inclure les associations d’un autre workspace.");
});

static Task TestStructureRepositoryEnforcesWorkspaceBoundaryAsync() => WithDynamicServiceAndDatabaseAsync(async (service, coordinator) =>
{
    var template = await service.CreateTemplateAsync("Template privé");
    var otherWorkspaceRepository = new UltimateManager.Infrastructure.Persistence.SqliteDynamicFormStructureRepository(
        coordinator,
        new WorkspaceContextStub(Guid.NewGuid()));

    await AssertThrowsAsync<InvalidOperationException>(
        () => otherWorkspaceRepository.AddBlockAsync(template.Template.Id, "Bloc interdit"));

    var blocks = await coordinator.ReadAsync(connection => connection.Table<BlockDefinition>()
        .Where(block => block.TemplateId == template.Template.Id)
        .ToListAsync());
    Assert(blocks.Count == 0,
        "Un repository utilisé depuis un autre Workspace ne doit pas créer de bloc.");
});

static Task TestSystemTemplateRejectsBlockReorderingAsync() => WithDynamicServiceAndDatabaseAsync(async (service, coordinator) =>
{
    var template = await service.CreateTemplateAsync("Template système");
    var repository = new UltimateManager.Infrastructure.Persistence.SqliteDynamicFormStructureRepository(
        coordinator,
        new WorkspaceContextStub(template.Template.WorkspaceId));

    var firstBlock = await repository.AddBlockAsync(template.Template.Id, "Premier");
    var secondBlock = await repository.AddBlockAsync(template.Template.Id, "Second");
    var firstField = await repository.AddFieldAsync(firstBlock.Id, "Commentaire", FieldType.Comment);
    var secondField = await repository.AddFieldAsync(firstBlock.Id, "Texte", FieldType.ShortText);

    await coordinator.ExecuteTransactionAsync(connection =>
    {
        var persisted = connection.Find<EntityTemplate>(template.Template.Id)
            ?? throw new InvalidOperationException("Le template de test est introuvable.");
        persisted.IsSystem = true;
        connection.Update(persisted);
    });

    var rejectedMutations = new Func<Task>[]
    {
        () => repository.AddBlockAsync(template.Template.Id, "Bloc interdit"),
        () => repository.AddFieldAsync(firstBlock.Id, "Champ interdit", FieldType.Comment),
        () => repository.UpdateBlockAsync(firstBlock.Id, "Nom modifié", 1),
        () => repository.UpdateFieldAsync(firstField.Id, "Libellé modifié", FieldType.ShortText, 1, "[]"),
        () => repository.DeleteBlockAsync(secondBlock.Id),
        () => repository.DeleteFieldAsync(secondField.Id),
        () => repository.MoveBlockAsync(template.Template.Id, secondBlock.Id, -1),
        () => repository.MoveFieldAsync(firstBlock.Id, secondField.Id, -1)
    };

    foreach (var mutation in rejectedMutations)
        await AssertThrowsAsync<InvalidOperationException>(mutation);

    var blocks = await coordinator.ReadAsync(connection => connection.Table<BlockDefinition>()
        .Where(block => block.TemplateId == template.Template.Id)
        .OrderBy(block => block.DisplayOrder)
        .ToListAsync());
    var fields = await coordinator.ReadAsync(connection => connection.Table<FieldDefinition>()
        .Where(field => field.BlockDefinitionId == firstBlock.Id)
        .OrderBy(field => field.DisplayOrder)
        .ToListAsync());

    Assert(blocks.Count == 2 && blocks[0].Id == firstBlock.Id && blocks[1].Id == secondBlock.Id,
        "Aucune mutation refusée ne doit modifier, supprimer ou réordonner les blocs d'un template système.");
    Assert(fields.Count == 2 && fields[0].Id == firstField.Id && fields[1].Id == secondField.Id,
        "Aucune mutation refusée ne doit modifier, supprimer ou réordonner les champs d'un template système.");
});
 
static Task TestClientEditMappingNormalizesCoreInputs()
{
    var id = Guid.NewGuid();
    var createdAt = new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc);
    var updatedAt = new DateTime(2025, 6, 7, 8, 9, 10, DateTimeKind.Utc);

    var client = ClientEditClientMapper.Map(
        id, createdAt, "  Marie Dupont  ", "Urgent, client; URGENT",
        "  +33123456789 ", "  marie@example.test  ", "  10 rue Exemple  ",
        " 75001 ", " Paris ", " France ", 48.8566, 2.3522,
        "  À rappeler  ", updatedAt);

    Assert(client.Id == id && client.CreatedAt == createdAt && client.UpdatedAt == updatedAt,
        "Les identifiants et dates du contact doivent être conservés.");
    Assert(client.Identity == "Marie Dupont" && client.FirstName == "Marie Dupont" && client.LastName == string.Empty,
        "L'identité doit suivre la convention de stockage actuelle.");
    Assert(client.TagsJson == "[\"Urgent\",\"client\"]",
        "Les tags doivent être normalisés, dédupliqués sans changer leur ordre ni leur casse initiale.");
    Assert(client.PhoneNumber == "+33123456789" && client.Email == "marie@example.test",
        "Le téléphone et l'e-mail doivent être nettoyés.");
    Assert(client.Address == "10 rue Exemple" && client.PostalCode == "75001" &&
           client.City == "Paris" && client.Country == "France",
        "Les champs d'adresse doivent être nettoyés.");
    Assert(client.Latitude == 48.8566 && client.Longitude == 2.3522 && client.Comment == "À rappeler",
        "Les coordonnées GPS et le commentaire doivent être conservés et nettoyés.");
    return Task.CompletedTask;
}

static Task TestContactBackupMappingPreservesAllSnapshotFields()
{
    var id = Guid.NewGuid();
    var workspaceId = Guid.NewGuid();
    var createdAt = new DateTime(2024, 3, 4, 5, 6, 7, DateTimeKind.Utc);
    var updatedAt = new DateTime(2025, 8, 9, 10, 11, 12, DateTimeKind.Utc);
    const string rawTagsJson = " [ \"legacy\" , \"legacy\" ] ";
    var snapshot = new UltimateManager.Application.Abstractions.ContactBackupSnapshot(
        id, workspaceId, "identity", "First", "Last", rawTagsJson, "+321234567",
        "contact@example.test", "Rue Exemple 1", "1000", "Bruxelles", "Belgique",
        50.8503, 4.3517, "memo", createdAt, updatedAt);

    var client = ContactBackupClientMapper.Map(snapshot);

    Assert(client.Id == id && client.WorkspaceId == workspaceId, "Les identifiants du snapshot doivent être conservés.");
    Assert(client.Identity == "identity" && client.FirstName == "First" && client.LastName == "Last",
        "L'identité du contact doit être conservée.");
    Assert(client.TagsJson == rawTagsJson, "Le JSON brut des tags doit être copié sans normalisation.");
    Assert(client.PhoneNumber == "+321234567" && client.Email == "contact@example.test",
        "Les coordonnées téléphoniques et e-mail doivent être conservées.");
    Assert(client.Address == "Rue Exemple 1" && client.PostalCode == "1000" &&
           client.City == "Bruxelles" && client.Country == "Belgique",
        "L'adresse du contact doit être conservée.");
    Assert(client.Latitude == 50.8503 && client.Longitude == 4.3517 && client.Comment == "memo",
        "Les coordonnées GPS et le commentaire doivent être conservés.");
    Assert(client.CreatedAt == createdAt && client.UpdatedAt == updatedAt,
        "Les horodatages du snapshot doivent être conservés exactement.");
    return Task.CompletedTask;
}

static async Task TestContactBackupOrchestrationPreservesRawTagsAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        var initializer = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactSchemaInitializer(coordinator, workspace);
        await initializer.EnsureInitializedAsync();

        var contactRepository = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactRepository(coordinator, workspace);
        var contactId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        await contactRepository.CreateAsync(new UltimateManager.Domain.Entities.Contact
        {
            Id = contactId,
            WorkspaceId = workspace.WorkspaceId,
            Identity = "Backup raw tags",
            FirstName = "Backup",
            LastName = "Tags",
            CreatedAt = now,
            UpdatedAt = now
        });

        const string rawTagsJson = """ [ "legacy" , "legacy" ] """;
        await coordinator.ExecuteWriteAsync(connection => connection.ExecuteAsync(
            "UPDATE Clients SET TagsJson = ? WHERE Id = ?", rawTagsJson, contactId));

        var backup = new ClientBackupStub();
        var automaticBackup = new AutomaticBackupStub();
        var orchestrator = new SqliteClientBackupOrchestrator(
            new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactBackupRepository(coordinator, workspace),
            backup,
            automaticBackup);

        await orchestrator.SaveAfterChangeAsync();

        Assert(backup.LastClients.Count == 1, "La sauvegarde doit contenir le contact du Workspace actif.");
        Assert(backup.LastClients[0].TagsJson == rawTagsJson, "Le JSON historique des tags doit être préservé octet pour octet.");
        Assert(automaticBackup.SaveAfterChangeCount == 1, "La sauvegarde automatique doit suivre la régénération JSON.");
    });
}

static async Task TestClientBackupSnapshotPipelineIsSerializedAsync()
{
    var repository = new ConcurrencyProbeContactBackupRepository();
    var backup = new ClientBackupStub();
    var orchestrator = new SqliteClientBackupOrchestrator(repository, backup);

    await Task.WhenAll(Enumerable.Range(0, 8)
        .Select(_ => orchestrator.SaveAfterChangeAsync()));

    Assert(repository.MaximumConcurrentReads == 1,
        "Deux snapshots de sauvegarde ne doivent jamais être lus en parallèle.");
    Assert(backup.RegenerationCount == 8,
        "Chaque demande de sauvegarde doit publier exactement un snapshot.");
}

static async Task TestSqliteMigrationsAreVersionedIdempotentAndAtomicAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        var runner = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            coordinator,
            [
                new HarnessSqliteMigration(1, "Create migration probe",
                    connection =>
                    {
                        connection.Execute("CREATE TABLE MigrationProbe (Id INTEGER PRIMARY KEY, Value TEXT NOT NULL)");
                        connection.Execute("INSERT INTO MigrationProbe (Id, Value) VALUES (1, 'kept')");
                    }),
                new HarnessSqliteMigration(2, "Add migration probe marker",
                    connection => connection.Execute("ALTER TABLE MigrationProbe ADD COLUMN Marker TEXT NOT NULL DEFAULT 'v2'"))
            ]);

        await runner.EnsureAppliedAsync();
        await runner.EnsureAppliedAsync();

        var historyCount = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM SchemaMigrations"));
        var marker = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<string>("SELECT Marker FROM MigrationProbe WHERE Id = 1"));
        Assert(historyCount == 2, "Les versions de migration ne sont pas enregistrées exactement une fois.");
        Assert(marker == "v2", "La deuxième migration n'a pas été appliquée.");
    });

    await WithCoordinatorAsync(async coordinator =>
    {
        var runner = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            coordinator,
            [
                new HarnessSqliteMigration(1, "Create rollback probe",
                    connection => connection.Execute("CREATE TABLE MigrationRollbackProbe (Id INTEGER PRIMARY KEY)")),
                new HarnessSqliteMigration(2, "Fail intentionally",
                    _ => throw new InvalidOperationException("migration failure"))
            ]);

        await AssertThrowsAsync<InvalidOperationException>(() => runner.EnsureAppliedAsync());
        var schemaHistoryExists = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'SchemaMigrations'"));
        var probeExists = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'MigrationRollbackProbe'"));
        Assert(schemaHistoryExists == 0 && probeExists == 0,
            "Une migration échouée doit annuler aussi bien le schéma que son historique.");
    });

    await AssertThrowsAsync<ArgumentException>(() => Task.Run(() =>
        _ = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            new MigrationValidationDatabaseStub(),
            [
                new HarnessSqliteMigration(1, "Migration one", _ => { }),
                new HarnessSqliteMigration(3, "Migration three", _ => { })
            ])));

    await AssertThrowsAsync<ArgumentException>(() => Task.Run(() =>
        _ = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            new MigrationValidationDatabaseStub(),
            new UltimateManager.Infrastructure.Persistence.Migrations.ISqliteMigration[]
            {
                new HarnessSqliteMigration(1, "Migration one", _ => { }),
                null!
            })));

    await AssertThrowsAsync<ArgumentException>(() => Task.Run(() =>
        _ = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            new MigrationValidationDatabaseStub(),
            [
                new HarnessSqliteMigration(1, "Duplicate name", _ => { }),
                new HarnessSqliteMigration(2, "Duplicate name", _ => { })
            ])));

    await AssertThrowsAsync<ArgumentException>(() => Task.Run(() =>
        _ = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            new MigrationValidationDatabaseStub(),
            [
                new HarnessSqliteMigration(1, "Migration one", _ => { }),
                new HarnessSqliteMigration(1, "Migration two", _ => { })
            ])));

    await WithCoordinatorAsync(async coordinator =>
    {
        await coordinator.ExecuteTransactionAsync(connection =>
        {
            connection.Execute(
                "CREATE TABLE SchemaMigrations (Version INTEGER NOT NULL PRIMARY KEY, Name TEXT NOT NULL, AppliedAtUtc TEXT NOT NULL)");
            connection.Execute(
                "INSERT INTO SchemaMigrations (Version, Name, AppliedAtUtc) VALUES (9, 'Unknown future migration', ?)",
                DateTime.UtcNow);
        });

        var runner = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            coordinator,
            [new HarnessSqliteMigration(1, "Migration one", _ =>
                throw new InvalidOperationException("Une migration future ne doit pas être ignorée."))]);
        await AssertThrowsAsync<InvalidOperationException>(() => runner.EnsureAppliedAsync());
        var probeExists = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'MigrationProbe'"));
        Assert(probeExists == 0, "Une version de schéma future doit être refusée avant toute migration applicative.");
    });

    await WithCoordinatorAsync(async coordinator =>
    {
        await coordinator.ExecuteTransactionAsync(connection =>
        {
            connection.Execute(
                "CREATE TABLE SchemaMigrations (Version INTEGER NOT NULL PRIMARY KEY, Name TEXT NOT NULL, AppliedAtUtc TEXT NOT NULL)");
            connection.Execute(
                "INSERT INTO SchemaMigrations (Version, Name, AppliedAtUtc) VALUES (2, 'Migration two', ?)",
                DateTime.UtcNow);
        });

        var runner = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            coordinator,
            [
                new HarnessSqliteMigration(1, "Migration one", _ =>
                    throw new InvalidOperationException("Une histoire incomplète ne doit pas être réparée automatiquement.")),
                new HarnessSqliteMigration(2, "Migration two", _ => { })
            ]);
        await AssertThrowsAsync<InvalidOperationException>(() => runner.EnsureAppliedAsync());
    });

    await WithCoordinatorAsync(async coordinator =>
    {
        await coordinator.ExecuteTransactionAsync(connection =>
        {
            connection.Execute(
                "CREATE TABLE SchemaMigrations (Version INTEGER NOT NULL PRIMARY KEY, Name TEXT NOT NULL, AppliedAtUtc TEXT NOT NULL)");
            connection.Execute(
                "INSERT INTO SchemaMigrations (Version, Name, AppliedAtUtc) VALUES (1, 'Different migration name', ?)",
                DateTime.UtcNow);
        });

        var runner = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            coordinator,
            [new HarnessSqliteMigration(1, "Expected migration name", _ => { })]);
        await AssertThrowsAsync<InvalidOperationException>(() => runner.EnsureAppliedAsync());
    });
}

static async Task TestDynamicFormsMigrationAdoptsLegacySchemaAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        var templateId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        await coordinator.ExecuteTransactionAsync(connection =>
        {
            connection.CreateTable<LegacyEntityTemplate>();
            connection.CreateTable<LegacyEntityRecord>();
            connection.Insert(new LegacyEntityTemplate
            {
                Id = templateId,
                WorkspaceId = workspace.WorkspaceId,
                OwnerClientId = ownerId,
                Name = "Legacy private template",
                EntityType = "Client",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            connection.Insert(new LegacyEntityRecord
            {
                Id = Guid.NewGuid(),
                WorkspaceId = workspace.WorkspaceId,
                TemplateId = templateId,
                EntityType = "Client",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        });

        var runner = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            coordinator,
            UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationCatalog.Create(workspace));
        await runner.EnsureAppliedAsync();
        await runner.EnsureAppliedAsync();

        var template = await coordinator.ReadAsync(connection => connection.QueryAsync<LegacyTemplateMigrationResult>(
            "SELECT OwnerEntityId, OwnerEntityType, IsReusable, IsSystem, PageLayoutJson FROM EntityTemplates WHERE Id = ?", templateId));
        var recordColumns = await coordinator.ReadAsync(connection => connection.GetTableInfoAsync("EntityRecords"));
        var migrationCount = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM SchemaMigrations"));

        Assert(template.Count == 1 && template[0].OwnerEntityId == ownerId &&
               template[0].OwnerEntityType == "Client" && template[0].IsReusable == 0,
            "La migration doit conserver et convertir le propriétaire legacy du template.");
        Assert(recordColumns.Any(column => column.Name == "ExternalEntityId"),
            "La migration doit ajouter ExternalEntityId aux anciens EntityRecords.");
        Assert(migrationCount == 14, "Les quatorze migrations globales doivent être journalisées une seule fois.");
        Assert(template[0].PageLayoutJson.Contains("Général", StringComparison.Ordinal),
            "La migration doit créer une page par défaut pour chaque template historique.");
    });
}

static async Task TestStandaloneFieldMigrationPreservesLegacyValuesAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        var templateId = Guid.NewGuid();
        var blockId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var recordId = Guid.NewGuid();
        const string expectedValue = "\"valeur historique\"";

        await coordinator.ExecuteTransactionAsync(connection =>
        {
            connection.CreateTable<LegacyEntityTemplate>();
            connection.CreateTable<LegacyEntityRecord>();
            connection.CreateTable<LegacyBlockDefinition>();
            connection.CreateTable<LegacyFieldDefinition>();
            connection.CreateTable<LegacyFieldValue>();
            connection.Insert(new LegacyEntityTemplate
            {
                Id = templateId,
                WorkspaceId = workspace.WorkspaceId,
                Name = "Modèle historique",
                EntityType = "Client",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            connection.Insert(new LegacyEntityRecord
            {
                Id = recordId,
                WorkspaceId = workspace.WorkspaceId,
                TemplateId = templateId,
                EntityType = "Client",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            connection.Insert(new LegacyBlockDefinition
            {
                Id = blockId,
                TemplateId = templateId,
                Name = "Coordonnées",
                DisplayOrder = 0
            });
            connection.Insert(new LegacyFieldDefinition
            {
                Id = fieldId,
                BlockDefinitionId = blockId,
                Label = "Téléphone",
                FieldType = (int)FieldType.Phone,
                DisplayOrder = 0,
                OptionsJson = "[]"
            });
            connection.Insert(new LegacyFieldValue
            {
                Id = Guid.NewGuid(),
                EntityRecordId = recordId,
                FieldDefinitionId = fieldId,
                ValueJson = expectedValue,
                UpdatedAt = DateTime.UtcNow
            });
        });

        var runner = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            coordinator,
            UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationCatalog.Create(workspace));
        await runner.EnsureAppliedAsync();

        var migrated = await coordinator.ReadAsync(async connection => new
        {
            Field = await connection.QueryAsync<LegacyFieldMigrationResult>(
                "SELECT Id, BlockDefinitionId, TemplateId, Label FROM FieldDefinitions WHERE Id = ?", fieldId),
            Value = await connection.ExecuteScalarAsync<string>(
                "SELECT ValueJson FROM FieldValues WHERE EntityRecordId = ? AND FieldDefinitionId = ?",
                recordId, fieldId),
            BlockCount = await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM BlockDefinitions WHERE Id = ? AND TemplateId = ?", blockId, templateId)
        });

        Assert(migrated.Field.Count == 1 &&
               migrated.Field[0].BlockDefinitionId == blockId &&
               migrated.Field[0].TemplateId == templateId &&
               migrated.Field[0].Label == "Téléphone",
            "La migration doit conserver l'identité du champ et déduire son TemplateId depuis son bloc historique.");
        Assert(migrated.Value == expectedValue,
            "La migration de structure ne doit pas perdre les valeurs associées aux champs historiques.");
        Assert(migrated.BlockCount == 1,
            "La migration doit conserver le bloc parent historique.");
    });
}

static async Task TestStandaloneFieldMigrationRejectsCrossTemplateOwnershipAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        var parentTemplateId = Guid.NewGuid();
        var incorrectTemplateId = Guid.NewGuid();
        var blockId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var migrations = UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationCatalog.Create(workspace);

        var legacyRunner = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            coordinator,
            migrations.Where(migration => migration.Version <= 6));
        await legacyRunner.EnsureAppliedAsync();

        await coordinator.ExecuteTransactionAsync(connection =>
        {
            connection.Execute(
                "INSERT INTO EntityTemplates (Id, WorkspaceId, Name, EntityType, CreatedAt, UpdatedAt) VALUES (?, ?, ?, ?, ?, ?)",
                parentTemplateId, workspace.WorkspaceId, "Modèle parent", "Client", now, now);
            connection.Execute(
                "INSERT INTO EntityTemplates (Id, WorkspaceId, Name, EntityType, CreatedAt, UpdatedAt) VALUES (?, ?, ?, ?, ?, ?)",
                incorrectTemplateId, workspace.WorkspaceId, "Mauvais modèle", "Client", now, now);
            connection.Execute(
                "INSERT INTO BlockDefinitions (Id, TemplateId, Name, DisplayOrder) VALUES (?, ?, ?, ?)",
                blockId, parentTemplateId, "Coordonnées", 0);
            connection.Execute(
                "INSERT INTO FieldDefinitions (Id, BlockDefinitionId, TemplateId, Label, FieldType, DisplayOrder, OptionsJson) " +
                "VALUES (?, ?, ?, ?, ?, ?, ?)",
                fieldId, blockId, incorrectTemplateId, "Téléphone", (int)FieldType.Phone, 0, "[]");
        });

        var currentRunner = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            coordinator,
            migrations);
        await AssertThrowsAsync<InvalidOperationException>(() => currentRunner.EnsureAppliedAsync());

        var persisted = await coordinator.ReadAsync(async connection => new
        {
            TemplateId = await connection.ExecuteScalarAsync<string>(
                "SELECT TemplateId FROM FieldDefinitions WHERE Id = ?", fieldId),
            AppliedVersion = await connection.ExecuteScalarAsync<int>(
                "SELECT MAX(Version) FROM SchemaMigrations")
        });

        Assert(Guid.TryParse(persisted.TemplateId, out var actualTemplateId) &&
               actualTemplateId == incorrectTemplateId,
            "Une migration interrompue doit laisser la référence historique intacte plutôt que la réécrire silencieusement.");
        Assert(persisted.AppliedVersion == 6,
            "La migration incohérente doit être annulée sans journaliser les versions suivantes.");
    });
}

static Task TestDocumentStoragePathRejectsTraversal()
{
    var documentsDirectory = Path.Combine(Path.GetTempPath(), "UltimateManager", "documents");
    var maliciousNames = new[]
    {
        @"..\..\outside.txt",
        "../../outside.txt",
        @"C:\Users\Public\..\outside.txt",
        "/../../outside.txt"
    };

    foreach (var name in maliciousNames)
    {
        var destination = DocumentStoragePath.CreateDestinationPath(documentsDirectory, name);
        Assert(string.Equals(
                Path.GetFullPath(Path.GetDirectoryName(destination)!),
                Path.GetFullPath(documentsDirectory),
                StringComparison.OrdinalIgnoreCase),
            "Un nom fourni par le sélecteur ne doit jamais sortir du dossier privé des documents.");
        Assert(!Path.GetFileName(destination).Contains(Path.DirectorySeparatorChar) &&
               !Path.GetFileName(destination).Contains(Path.AltDirectorySeparatorChar),
            "Le nom final du document ne doit contenir aucun séparateur de chemin.");
    }

    var normalName = DocumentStoragePath.CreateDestinationPath(documentsDirectory, "Contrat final.pdf");
    Assert(Path.GetFileName(normalName).EndsWith("_Contrat final.pdf", StringComparison.Ordinal),
        "Le nom lisible du document doit être conservé après sécurisation.");
    return Task.CompletedTask;
}

static async Task TestDocumentStorageEnforcesPrivatePathAndSizeLimitAsync()
{
    var root = Path.Combine(Path.GetTempPath(), "UltimateManager", Guid.NewGuid().ToString("N"));
    var documentsDirectory = Path.Combine(root, "documents");
    var outsidePath = Path.Combine(root, "outside.pdf");
    Directory.CreateDirectory(documentsDirectory);
    try
    {
        var insidePath = Path.Combine(documentsDirectory, "document.pdf");
        Assert(DocumentStoragePath.IsStoredDocumentPath(documentsDirectory, insidePath),
            "Un document dans le dossier privé doit être accepté.");

        var hostilePickerPath = DocumentStoragePath.CreateDestinationPath(
            documentsDirectory, @"..\\..\\outside/evil?:name.pdf");
        Assert(DocumentStoragePath.IsStoredDocumentPath(documentsDirectory, hostilePickerPath),
            "Un nom de fichier fourni par le sélecteur ne doit jamais sortir du dossier privé.");
        Assert(Path.GetFileName(hostilePickerPath).Contains("name.pdf", StringComparison.Ordinal) &&
               !Path.GetFileName(hostilePickerPath).Contains('\\'),
            "Le nom du document doit être réduit à un nom de fichier sûr sans segments de chemin.");
        var longPickerName = DocumentStoragePath.CreateDestinationPath(
            documentsDirectory, new string('a', 500) + ".pdf");
        Assert(Path.GetFileName(longPickerName).Length <= 120 + 33,
            "Le nom final doit rester borné pour éviter les noms de fichier excessifs.");
        Assert(!DocumentStoragePath.IsStoredDocumentPath(documentsDirectory, outsidePath),
            "Un document situé hors du dossier privé doit être refusé.");
        Assert(!DocumentStoragePath.IsStoredDocumentPath(documentsDirectory, Path.Combine(documentsDirectory, "..", "outside.pdf")),
            "Un chemin relatif traversant ne doit pas être accepté.");

        await DocumentStoragePath.CopyToFileAsync(
            new MemoryStream([1, 2, 3, 4]), insidePath, maximumBytes: 4);
        Assert(File.ReadAllBytes(insidePath).SequenceEqual(new byte[] { 1, 2, 3, 4 }),
            "La copie atomique doit préserver le contenu du document.");

        var oversizedPath = Path.Combine(documentsDirectory, "oversized.pdf");
        await AssertThrowsAsync<InvalidDataException>(() =>
            DocumentStoragePath.CopyToFileAsync(
                new MemoryStream([1, 2, 3, 4, 5]), oversizedPath, maximumBytes: 4));
        Assert(!File.Exists(oversizedPath),
            "Un document trop volumineux ne doit jamais laisser de fichier final partiel.");

        var protectedPath = Path.Combine(documentsDirectory, "existing.pdf");
        var previousContent = new byte[] { 9, 8, 7 };
        File.WriteAllBytes(protectedPath, previousContent);
        await AssertThrowsAsync<InvalidDataException>(() =>
            DocumentStoragePath.CopyToFileAsync(
                new MemoryStream([1, 2, 3, 4, 5]), protectedPath, maximumBytes: 4));
        Assert(File.ReadAllBytes(protectedPath).SequenceEqual(previousContent),
            "Un import refusé ne doit jamais tronquer ni remplacer un document déjà enregistré.");

        var cancelledPath = Path.Combine(documentsDirectory, "cancelled.pdf");
        File.WriteAllBytes(cancelledPath, previousContent);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await AssertThrowsAsync<OperationCanceledException>(() =>
            DocumentStoragePath.CopyToFileAsync(
                new MemoryStream([1, 2, 3]), cancelledPath, cancellationToken: cancellation.Token));
        Assert(File.ReadAllBytes(cancelledPath).SequenceEqual(previousContent),
            "Une annulation d’import ne doit pas modifier le document déjà enregistré.");
        Assert(!Directory.EnumerateFiles(documentsDirectory, "*.tmp").Any(),
            "Les fichiers temporaires doivent être supprimés après un refus ou une annulation.");
    }
    finally
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}

static async Task TestLegacyContactTemplateOwnershipMigrationAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        var templateId = Guid.NewGuid();
        var externalEntityId = Guid.NewGuid();
        await coordinator.ExecuteTransactionAsync(connection =>
        {
            connection.CreateTable<LegacyEntityTemplate>();
            connection.CreateTable<LegacyEntityRecordWithExternalEntityId>();
            connection.Insert(new LegacyEntityTemplate
            {
                Id = templateId,
                WorkspaceId = workspace.WorkspaceId,
                Name = $"Fiche de {externalEntityId:N}",
                EntityType = "Client",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            connection.Insert(new LegacyEntityRecordWithExternalEntityId
            {
                Id = Guid.NewGuid(),
                WorkspaceId = workspace.WorkspaceId,
                TemplateId = templateId,
                ExternalEntityId = externalEntityId,
                EntityType = "Client",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        });

        var runner = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            coordinator,
            UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationCatalog.Create(workspace));
        await runner.EnsureAppliedAsync();

        var template = await coordinator.ReadAsync(connection => connection.QueryAsync<LegacyTemplateMigrationResult>(
            "SELECT OwnerEntityId, OwnerEntityType, IsReusable, IsSystem FROM EntityTemplates WHERE Id = ?", templateId));
        Assert(template.Count == 1 && template[0].OwnerEntityId == externalEntityId &&
               template[0].OwnerEntityType == "Client" && template[0].IsReusable == 0,
            "Le template historique nommé depuis l'identifiant externe doit devenir privé et possédé par le contact.");
    });
}

static async Task TestContactDraftCreationIsAtomicAndRemapsValuesAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        var migrations = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            coordinator,
            UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationCatalog.Create(workspace));
        await migrations.EnsureAppliedAsync();

        var contactId = Guid.NewGuid();
        var sourceBlockId = Guid.NewGuid();
        var sourceFieldId = Guid.NewGuid();
        var sourceStandaloneFieldId = Guid.NewGuid();
        var sourcePageId = Guid.NewGuid();
        var contact = new UltimateManager.Domain.Entities.Contact
        {
            Id = contactId,
            Identity = "Contact transaction test",
            Tags = ["test"],
            CreatedAt = DateTime.UtcNow
        };
        var draft = new ContactDraftDefinition(
            "Client",
            [
                new ContactDraftBlock(sourceBlockId, string.Empty, 0,
                [
                    new ContactDraftField(sourceFieldId, string.Empty, FieldType.Phone, 0, "[]")
                ])
            ],
            [
                new ContactDraftField(sourceStandaloneFieldId, string.Empty, FieldType.Url, 0, "[]")
            ],
            [
                new DynamicFormTemplatePage(sourcePageId, "Général", 0,
                [
                    new DynamicFormTemplatePageItem("Block", sourceBlockId, null, 0),
                    new DynamicFormTemplatePageItem("Field", null, sourceStandaloneFieldId, 1)
                ])
            ]);
        var repository = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactDraftRepository(
            coordinator, workspace);
        var recordId = await repository.CreateAsync(contact, draft,
            new Dictionary<Guid, string>
            {
                [sourceFieldId] = "\"+32470000000\"",
                [sourceStandaloneFieldId] = "\"https://example.com\""
            });

        var counts = await coordinator.ReadAsync(async connection => new
        {
            Contacts = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Clients WHERE Id = ?", contactId),
            Templates = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM EntityTemplates WHERE OwnerEntityId = ?", contactId),
            Records = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM EntityRecords WHERE Id = ? AND ExternalEntityId = ?", recordId, contactId),
            Instances = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM BlockInstances WHERE EntityRecordId = ?", recordId),
            Values = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM FieldValues WHERE EntityRecordId = ?", recordId),
            StandaloneCount = await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM FieldDefinitions WHERE TemplateId = (SELECT TemplateId FROM EntityRecords WHERE Id = ?) AND BlockDefinitionId IS NULL",
                recordId),
            StandaloneValue = await connection.ExecuteScalarAsync<string>(
                "SELECT fv.ValueJson FROM FieldValues fv INNER JOIN FieldDefinitions fd ON fd.Id = fv.FieldDefinitionId " +
                "WHERE fv.EntityRecordId = ? AND fd.SourceFieldDefinitionId = ?", recordId, sourceStandaloneFieldId),
            StandaloneSourceId = await connection.ExecuteScalarAsync<Guid>(
                "SELECT SourceFieldDefinitionId FROM FieldDefinitions WHERE TemplateId = (SELECT TemplateId FROM EntityRecords WHERE Id = ?) AND BlockDefinitionId IS NULL",
                recordId),
            BlockSourceId = await connection.ExecuteScalarAsync<Guid>(
                "SELECT SourceFieldDefinitionId FROM FieldDefinitions WHERE TemplateId = (SELECT TemplateId FROM EntityRecords WHERE Id = ?) AND BlockDefinitionId IS NOT NULL",
                recordId),
            PageLayoutJson = await connection.ExecuteScalarAsync<string>(
                "SELECT PageLayoutJson FROM EntityTemplates WHERE OwnerEntityId = ?", contactId),
            Value = await connection.ExecuteScalarAsync<string>(
                "SELECT fv.ValueJson FROM FieldValues fv INNER JOIN FieldDefinitions fd ON fd.Id = fv.FieldDefinitionId " +
                "WHERE fv.EntityRecordId = ? AND fd.SourceFieldDefinitionId = ?",
                recordId, sourceFieldId)
        });
        Assert(counts.Contacts == 1 && counts.Templates == 1 && counts.Records == 1 &&
               counts.Instances == 1 && counts.Values == 2 && counts.StandaloneCount == 1,
            "Le contact et sa fiche dynamique doivent être créés ensemble.");
        Assert(counts.Value == "\"+32470000000\"" &&
               counts.StandaloneValue == "\"https://example.com\"",
            "Les valeurs des champs en bloc et autonomes doivent être liées à leurs nouveaux identifiants.");
        Assert(counts.BlockSourceId == sourceFieldId && counts.StandaloneSourceId == sourceStandaloneFieldId,
            "Les champs en bloc et autonomes doivent conserver leur identité source stable, même avec des libellés vides et dupliqués.");
        Assert(!counts.PageLayoutJson.Contains(sourceStandaloneFieldId.ToString(), StringComparison.Ordinal) &&
               counts.PageLayoutJson.Contains("Field", StringComparison.Ordinal),
            "La composition de page doit référencer les nouveaux identifiants, pas ceux du brouillon.");

        await AssertThrowsAsync<InvalidOperationException>(
            () => repository.CreateAsync(contact, draft, new Dictionary<Guid, string>()));
        var afterDuplicate = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM EntityTemplates WHERE OwnerEntityId = ?", contactId));
        Assert(afterDuplicate == 1, "Un échec de création ne doit laisser aucun template orphelin.");

        var invalidContact = new UltimateManager.Domain.Entities.Contact
        {
            Id = Guid.NewGuid(),
            Identity = "Invalid draft",
            CreatedAt = DateTime.UtcNow
        };
        await AssertThrowsAsync<InvalidOperationException>(() => repository.CreateAsync(
            invalidContact, draft, new Dictionary<Guid, string> { [Guid.NewGuid()] = "\"bad\"" }));
        var invalidContactCount = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Clients WHERE Id = ?", invalidContact.Id));
        Assert(invalidContactCount == 0, "Une structure invalide ne doit pas créer le contact.");
    });
}

static async Task TestContactDynamicFormTemplateRepairIsWorkspaceScopedAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        var recordId = Guid.NewGuid();
        var templateId = Guid.NewGuid();
        var externalEntityId = Guid.NewGuid();
        var createdAt = new DateTime(2024, 5, 6, 7, 8, 9, DateTimeKind.Utc);

        var migrations = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            coordinator,
            UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationCatalog.Create(workspace));
        await migrations.EnsureAppliedAsync();

        await coordinator.ExecuteTransactionAsync(connection =>
            connection.Execute(
                "INSERT INTO EntityRecords (Id, WorkspaceId, TemplateId, ExternalEntityId, EntityType, CreatedAt, UpdatedAt) " +
                "VALUES (?, ?, ?, ?, ?, ?, ?)",
                recordId, workspace.WorkspaceId, templateId, externalEntityId, "Client", createdAt, createdAt));

        var repository = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactDynamicFormRepository(
            coordinator, workspace);
        await repository.EnsureRecordTemplateExistsAsync(recordId);

        var restored = await coordinator.ReadAsync(connection =>
            connection.QueryAsync<LegacyTemplateMigrationResult>(
                "SELECT OwnerEntityId, OwnerEntityType, IsReusable, IsSystem FROM EntityTemplates WHERE Id = ?",
                templateId));
        Assert(restored.Count == 1 && restored[0].OwnerEntityId == externalEntityId &&
               restored[0].OwnerEntityType == "Client" && restored[0].IsReusable == 0,
            "La réparation doit restaurer le template avec l’identifiant et le propriétaire du record.");
        await repository.EnsureRecordTemplateExistsAsync(recordId);
        var count = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM EntityTemplates WHERE Id = ?", templateId));
        Assert(count == 1, "La réparation doit être idempotente.");

        var foreignTemplateId = Guid.NewGuid();
        await coordinator.ExecuteTransactionAsync(connection =>
        {
            connection.Execute(
                "INSERT INTO EntityTemplates (Id, WorkspaceId, OwnerEntityId, OwnerEntityType, IsReusable, IsSystem, Name, EntityType, CreatedAt, UpdatedAt) " +
                "VALUES (?, ?, NULL, '', 1, 0, 'Foreign', 'Client', ?, ?)",
                foreignTemplateId, Guid.NewGuid(), createdAt, createdAt);
            connection.Execute(
                "INSERT INTO EntityRecords (Id, WorkspaceId, TemplateId, ExternalEntityId, EntityType, CreatedAt, UpdatedAt) " +
                "VALUES (?, ?, ?, ?, ?, ?, ?)",
                Guid.NewGuid(), workspace.WorkspaceId, foreignTemplateId, Guid.NewGuid(), "Client", createdAt, createdAt);
        });

        var foreignRecordId = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<Guid>(
                "SELECT Id FROM EntityRecords WHERE TemplateId = ?", foreignTemplateId));
        await AssertThrowsAsync<InvalidOperationException>(
            () => repository.EnsureRecordTemplateExistsAsync(foreignRecordId));
    });
}

static Task TestDomainMeetingTimeRangeRules()
{
    var start = new DateTime(2026, 12, 14, 9, 0, 0, DateTimeKind.Unspecified);
    var first = MeetingTimeRange.Create(start, start.AddHours(1));
    var adjacent = MeetingTimeRange.Create(start.AddHours(1), start.AddHours(2));
    var overlapping = MeetingTimeRange.Create(start.AddMinutes(59), start.AddHours(2));
    var separate = MeetingTimeRange.Create(start.AddHours(2), start.AddHours(3));

    Assert(!first.Overlaps(adjacent), "Deux rendez-vous adjacents ne doivent pas se chevaucher.");
    Assert(first.Overlaps(overlapping), "Un chevauchement d'une minute doit être détecté.");
    Assert(!first.Overlaps(separate), "Deux rendez-vous séparés ne doivent pas se chevaucher.");

    var invalidRejected = false;
    try
    {
        _ = MeetingTimeRange.Create(start, start);
    }
    catch (ArgumentOutOfRangeException)
    {
        invalidRejected = true;
    }

    Assert(invalidRejected, "Un intervalle de durée nulle doit être refusé.");
    return Task.CompletedTask;
}

static async Task TestDomainEnumsKeepSqliteNumericCompatibilityAsync()
{
    var root = CreateTemporaryDirectory();
    var coordinator = new SQLiteDatabaseCoordinator(Path.Combine(root, "domain-enums.db3"));
    try
    {
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        var repository = new UltimateManager.Infrastructure.Persistence.Meetings.SqliteMeetingRepository(coordinator, workspace);
        var meeting = await repository.SaveAsync(new UltimateManager.Domain.Entities.Meeting
        {
            Title = "Enum compatibility",
            StartAt = DateTime.UtcNow,
            EndAt = DateTime.UtcNow.AddHours(1),
            Status = MeetingStatus.Cancelled
        });
        var field = new FieldDefinition
        {
            Id = Guid.NewGuid(),
            BlockDefinitionId = Guid.NewGuid(),
            Label = "Réunions",
            FieldType = FieldType.Meetings
        };
        await coordinator.ExecuteWriteAsync(connection => connection.InsertAsync(field));

        var storedMeetingStatus = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>("SELECT Status FROM Meetings WHERE Id = ?", meeting.Id));
        var historyField = new FieldDefinition
        {
            Id = Guid.NewGuid(),
            BlockDefinitionId = Guid.NewGuid(),
            Label = "Historique agenda",
            FieldType = FieldType.AgendaHistory
        };
        await coordinator.ExecuteWriteAsync(connection => connection.InsertAsync(historyField));

        var storedFieldType = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>("SELECT FieldType FROM FieldDefinitions WHERE Id = ?", field.Id));
        var storedHistoryFieldType = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>("SELECT FieldType FROM FieldDefinitions WHERE Id = ?", historyField.Id));
        Assert(storedMeetingStatus == 2, "MeetingStatus.Cancelled doit rester persisté avec la valeur numérique 2.");
        Assert(storedFieldType == 13, "FieldType.Meetings doit rester persisté avec la valeur numérique 13.");
        Assert(storedHistoryFieldType == 14, "FieldType.AgendaHistory doit être ajouté à la valeur numérique 14.");
    }
    finally
    {
        await coordinator.DisposeAsync();
        DeleteTemporaryDirectory(root);
    }
}


static async Task TestWorkspaceContextReusesExistingSchemaAsync()
{
    var root = CreateTemporaryDirectory();
    var coordinator = new SQLiteDatabaseCoordinator(Path.Combine(root, "workspace.db3"));
    try
    {
        var existingId = Guid.NewGuid();
        var legacyWorkspace = new LegacyWorkspace
        {
            Id = existingId,
            Name = "Workspace historique",
            CreatedAt = DateTime.UtcNow
        };

        await coordinator.ExecuteWriteAsync(async connection =>
        {
            await connection.CreateTableAsync<LegacyWorkspace>();
            await connection.InsertAsync(legacyWorkspace);
        });

        var selectionStore = new WorkspaceSelectionStoreStub(null);
        var context = new SqliteLocalWorkspaceContext(coordinator, selectionStore);
        await context.EnsureInitializedAsync();

        Assert(context.WorkspaceId == existingId,
            "Le contexte n'a pas réutilisé le Workspace déjà présent dans le schéma historique.");
        Assert(selectionStore.SelectedWorkspaceId == existingId,
            "L'identifiant du Workspace actif n'a pas été enregistré dans le store de sélection.");

        var persisted = await coordinator.ReadAsync(connection =>
            connection.FindAsync<Workspace>(existingId));
        Assert(persisted?.Name == "Workspace historique",
            "La ligne historique du Workspace a été modifiée ou perdue.");
        var columns = await coordinator.ReadAsync(connection => connection.GetTableInfoAsync("Workspaces"));
        var migrationVersion = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>("SELECT MAX(Version) FROM SchemaMigrations"));
        Assert(columns.Any(column => column.Name == "DefaultTemplateId") && migrationVersion == 14,
            "La colonne DefaultTemplateId doit être ajoutée par la migration Workspace versionnée.");
    }
    finally
    {
        try { await coordinator.DisposeAsync(); } catch { }
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestConcurrentInitializationAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        await Task.WhenAll(
            Enumerable.Range(0, 2).Select(_ => coordinator.InitializeAsync()));
    });
}

static async Task TestConcurrentWritesAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        await coordinator.ExecuteWriteAsync(connection =>
            connection.ExecuteAsync("CREATE TABLE Items (Id INTEGER PRIMARY KEY, Value INTEGER NOT NULL);"));

        await Task.WhenAll(Enumerable.Range(1, 25).Select(value =>
            coordinator.ExecuteWriteAsync(connection =>
                connection.ExecuteAsync("INSERT INTO Items (Value) VALUES (?);", value))));

        var count = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Items;"));
        Assert(count == 25, $"25 écritures attendues, {count} trouvées.");
    });
}

static async Task TestTransactionRollbackAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        await coordinator.ExecuteWriteAsync(connection =>
            connection.ExecuteAsync("CREATE TABLE Items (Id INTEGER PRIMARY KEY, Value INTEGER NOT NULL);"));

        await coordinator.ExecuteTransactionAsync(transaction =>
        {
            transaction.Execute("INSERT INTO Items (Value) VALUES (?);", 1);
            transaction.Execute("INSERT INTO Items (Value) VALUES (?);", 2);
        });

        try
        {
            await coordinator.ExecuteTransactionAsync(transaction =>
            {
                transaction.Execute("INSERT INTO Items (Value) VALUES (?);", 3);
                throw new InvalidOperationException("rollback attendu");
            });
        }
        catch (InvalidOperationException)
        {
        }

        var count = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Items WHERE Value = 3;"));
        Assert(count == 0, "La ligne de la transaction en échec existe encore.");
    });
}

static async Task TestReuseAfterExceptionAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        try
        {
            await coordinator.ExecuteWriteAsync(_ => throw new InvalidOperationException("erreur attendue"));
        }
        catch (InvalidOperationException)
        {
        }

        await coordinator.ExecuteWriteAsync(connection =>
            connection.ExecuteAsync("CREATE TABLE Reuse (Value INTEGER NOT NULL);"));
    });
}

static async Task TestNestedOperationAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        var rejected = false;
        try
        {
            await coordinator.ExecuteWriteAsync(_ =>
                coordinator.ExecuteWriteAsync(__ => Task.CompletedTask));
        }
        catch (InvalidOperationException)
        {
            rejected = true;
        }

        Assert(rejected, "L'acquisition imbriquée n'a pas été refusée.");
    });
}

static async Task TestLockCancellationAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        var entered = NewSignal();
        var release = NewSignal();
        var holding = coordinator.ExecuteWriteAsync(async _ =>
        {
            entered.SetResult();
            await release.Task;
        });

        await entered.Task;
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var cancelled = false;
        try
        {
            await coordinator.ExecuteWriteAsync(_ => Task.CompletedTask, cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }

        release.SetResult();
        await holding;
        Assert(cancelled, "L'attente du verrou n'a pas été annulée.");
    });
}

static async Task TestChildDuringParentAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        var childRejected = false;
        await coordinator.ExecuteWriteAsync(async _ =>
        {
            var child = Task.Run(async () =>
            {
                try
                {
                    await coordinator.ExecuteWriteAsync(__ => Task.CompletedTask);
                }
                catch (InvalidOperationException)
                {
                    childRejected = true;
                }
            });

            await child;
        });

        Assert(childRejected, "La tâche enfant n'a pas été refusée pendant le verrou parent.");
    });
}

static async Task TestChildAfterParentReleaseAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        var childMayContinue = NewSignal();
        Task child = Task.CompletedTask;

        await coordinator.ExecuteWriteAsync(_ =>
        {
            child = Task.Run(async () =>
            {
                await childMayContinue.Task;
                await coordinator.ExecuteWriteAsync(__ => Task.CompletedTask);
            });
            return Task.CompletedTask;
        });

        childMayContinue.SetResult();
        await child;
    });
}

static async Task TestDisposeDuringWriteAsync()
{
    var root = CreateTemporaryDirectory();
    var coordinator = new SQLiteDatabaseCoordinator(Path.Combine(root, "database.db3"));
    try
    {
        var entered = NewSignal();
        var release = NewSignal();
        var write = coordinator.ExecuteWriteAsync(async _ =>
        {
            entered.SetResult();
            await release.Task;
        });

        await entered.Task;
        var dispose = coordinator.DisposeAsync().AsTask();
        await Task.Delay(50);
        Assert(!dispose.IsCompleted, "DisposeAsync n'a pas attendu l'écriture active.");

        release.SetResult();
        await write;
        await dispose;
    }
    finally
    {
        try { await coordinator.DisposeAsync(); } catch { }
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestConcurrentDisposeAsync()
{
    var root = CreateTemporaryDirectory();
    var coordinator = new SQLiteDatabaseCoordinator(Path.Combine(root, "database.db3"));
    try
    {
        var first = coordinator.DisposeAsync().AsTask();
        var second = coordinator.DisposeAsync().AsTask();
        await Task.WhenAll(first, second);
    }
    finally
    {
        try { await coordinator.DisposeAsync(); } catch { }
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestOperationAfterDisposeAsync()
{
    var root = CreateTemporaryDirectory();
    var coordinator = new SQLiteDatabaseCoordinator(Path.Combine(root, "database.db3"));
    try
    {
        await coordinator.DisposeAsync();
        await AssertThrowsAsync<ObjectDisposedException>(() =>
            coordinator.ExecuteWriteAsync(_ => Task.CompletedTask));
    }
    finally
    {
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestInitializeAfterDisposeAsync()
{
    var root = CreateTemporaryDirectory();
    var coordinator = new SQLiteDatabaseCoordinator(Path.Combine(root, "database.db3"));
    try
    {
        await coordinator.DisposeAsync();
        await AssertThrowsAsync<ObjectDisposedException>(() => coordinator.InitializeAsync());
    }
    finally
    {
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestInitializationFailureAsync()
{
    var root = CreateTemporaryDirectory();
    var coordinator = new SQLiteDatabaseCoordinator(root);
    try
    {
        var first = await CaptureExceptionAsync(() => coordinator.InitializeAsync());
        var second = await CaptureExceptionAsync(() => coordinator.InitializeAsync());
        Assert(first.GetType() == second.GetType(), "L'échec d'initialisation n'est pas stable.");
    }
    finally
    {
        try { await coordinator.DisposeAsync(); } catch { }
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestDisposeAfterInitializationFailureAsync()
{
    var root = CreateTemporaryDirectory();
    var coordinator = new SQLiteDatabaseCoordinator(root);
    try
    {
        try { await coordinator.InitializeAsync(); } catch { }
        await coordinator.DisposeAsync();
    }
    finally
    {
        try { await coordinator.DisposeAsync(); } catch { }
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestParentDirectoryCreationAsync()
{
    var root = Path.Combine(Path.GetTempPath(), "um-parent-" + Guid.NewGuid().ToString("N"));
    var databasePath = Path.Combine(root, "missing", "database.db3");
    var coordinator = new SQLiteDatabaseCoordinator(databasePath);
    try
    {
        await coordinator.InitializeAsync();
        Assert(Directory.Exists(Path.GetDirectoryName(databasePath)!), "Le répertoire parent n'existe pas.");
    }
    finally
    {
        await coordinator.DisposeAsync();
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestCloseFailureInjectionAsync()
{
    var root = CreateTemporaryDirectory();
    var closeWasAttempted = false;
    var coordinator = new SQLiteDatabaseCoordinator(
        Path.Combine(root, "close-failure.db3"),
        async close =>
        {
            await close();
            closeWasAttempted = true;
            throw new IOException("Injected close failure.");
        },
        release => release());
    try
    {
        await coordinator.InitializeAsync();
        await AssertThrowsAsync<IOException>(() => coordinator.DisposeAsync().AsTask());
        Assert(closeWasAttempted, "Le seam doit appeler la fermeture réelle avant de simuler son échec.");
    }
    finally
    {
        try { await coordinator.DisposeAsync(); } catch { }
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestReleaseFailureInjectionAsync()
{
    var root = CreateTemporaryDirectory();
    var releaseCount = 0;
    var coordinator = new SQLiteDatabaseCoordinator(
        Path.Combine(root, "release-failure.db3"),
        close => close(),
        release =>
        {
            if (Interlocked.Increment(ref releaseCount) == 2)
                throw new InvalidOperationException("Injected lock release failure.");

            release();
        });
    try
    {
        await coordinator.InitializeAsync();
        await AssertThrowsAsync<InvalidOperationException>(() => coordinator.DisposeAsync().AsTask());
        Assert(releaseCount == 2, "Le seam doit laisser passer la libération d'initialisation puis simuler celle du Dispose.");
    }
    finally
    {
        try { await coordinator.DisposeAsync(); } catch { }
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestClientTableInitializationAsync()
{
    await WithClientServiceAsync(async (_, service, _) =>
    {
        await service.GetAllAsync();
    });
}

static async Task TestClientInitializationIdempotentAsync()
{
    await WithClientServiceAsync(async (path, service, _) =>
    {
        await Task.WhenAll(service.GetAllAsync(), service.GetAllAsync(), service.SearchAsync("client"));
        using var raw = new SQLite.SQLiteConnection(path);
        var version = raw.ExecuteScalar<int>("SELECT MAX(Version) FROM SchemaMigrations");
        var name = raw.ExecuteScalar<string>("SELECT Name FROM SchemaMigrations WHERE Version = 1");
        var systemTemplates = raw.ExecuteScalar<int>("SELECT COUNT(*) FROM EntityTemplates WHERE IsSystem = 1");
        var systemBlocks = raw.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM BlockDefinitions WHERE TemplateId IN (SELECT Id FROM EntityTemplates WHERE IsSystem = 1)");
        var systemFields = raw.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM FieldDefinitions WHERE BlockDefinitionId IN " +
            "(SELECT Id FROM BlockDefinitions WHERE TemplateId IN (SELECT Id FROM EntityTemplates WHERE IsSystem = 1))");
        var standaloneFields = raw.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM FieldDefinitions WHERE TemplateId IN " +
            "(SELECT Id FROM EntityTemplates WHERE IsSystem = 1) AND BlockDefinitionId IS NULL");
        var pageLayout = raw.ExecuteScalar<string>(
            "SELECT PageLayoutJson FROM EntityTemplates WHERE IsSystem = 1");
        Assert(version == 14 && name == "Initial contact schema compatibility",
            "Les quatorze migrations globales doivent être enregistrées une seule fois.");
        Assert(systemTemplates == 1 && systemBlocks == 4 && systemFields == 5 &&
               standaloneFields == 0 &&
               pageLayout.Contains("agenda-widget", StringComparison.Ordinal) &&
               pageLayout.Contains("agenda", StringComparison.Ordinal) &&
               pageLayout.Contains("Historique agenda", StringComparison.Ordinal),
            "Le bootstrapper doit créer quatre blocs dont Commentaires avec deux champs, l’Agenda en page Contact et son historique en page 2.");
    });
}

static async Task TestClientCreateReadAsync()
{
    await WithClientServiceAsync(async (_, service, _) =>
    {
        var client = CreateClient("Ada", "Lovelace");
        await service.CreateAsync(client);
        var result = await service.GetByIdAsync(client.Id);
        Assert(result?.Id == client.Id && result.FirstName == "Ada", "Le client créé n'est pas relu correctement.");
    });
}

static async Task TestClientUpdateAsync()
{
    await WithClientServiceAsync(async (_, service, _) =>
    {
        var client = CreateClient("Grace", "Hopper");
        await service.CreateAsync(client);
        client.City = "Arlington";
        await service.UpdateAsync(client);
        var result = await service.GetByIdAsync(client.Id);
        Assert(result?.City == "Arlington", "La modification du client n'est pas persistée.");
    });
}

static async Task TestClientDeleteAsync()
{
    await WithClientServiceAsync(async (path, service, _) =>
    {
        var client = await service.CreateAsync(CreateClient("Alan", "Turing"));

        var now = DateTime.UtcNow;
        var template = new EntityTemplate
        {
            Id = Guid.NewGuid(),
            WorkspaceId = client.WorkspaceId,
            OwnerEntityId = client.Id,
            OwnerEntityType = "Client",
            IsReusable = false,
            Name = $"Fiche de {client.Id:N}",
            EntityType = "Client",
            CreatedAt = now,
            UpdatedAt = now
        };
        var block = new BlockDefinition
        {
            Id = Guid.NewGuid(),
            TemplateId = template.Id,
            Name = "Informations",
            DisplayOrder = 0
        };
        var field = new FieldDefinition
        {
            Id = Guid.NewGuid(),
            BlockDefinitionId = block.Id,
            Label = "Note",
            FieldType = FieldType.ShortText,
            DisplayOrder = 0
        };
        var record = new EntityRecord
        {
            Id = Guid.NewGuid(),
            WorkspaceId = client.WorkspaceId,
            TemplateId = template.Id,
            ExternalEntityId = client.Id,
            EntityType = "Client",
            CreatedAt = now,
            UpdatedAt = now
        };
        var instance = new BlockInstance
        {
            Id = Guid.NewGuid(),
            EntityRecordId = record.Id,
            BlockDefinitionId = block.Id,
            Name = block.Name,
            DisplayOrder = 0
        };
        var value = new FieldValue
        {
            Id = Guid.NewGuid(),
            EntityRecordId = record.Id,
            FieldDefinitionId = field.Id,
            ValueJson = "\"value\"",
            UpdatedAt = now
        };
        var meeting = new LegacyMeetingSeedRow
        {
            Id = Guid.NewGuid(),
            WorkspaceId = client.WorkspaceId,
            ContactId = client.Id,
            StartAt = now,
            EndAt = now.AddHours(1),
            Title = "Rendez-vous lié",
            CreatedAt = now,
            UpdatedAt = now
        };
        // Simulate malformed legacy data: a record in another Workspace references
        // this template's field definition. Its value must not be erased by contact cleanup.
        var foreignRecord = new EntityRecord
        {
            Id = Guid.NewGuid(),
            WorkspaceId = Guid.NewGuid(),
            TemplateId = Guid.NewGuid(),
            ExternalEntityId = Guid.NewGuid(),
            EntityType = "Client",
            CreatedAt = now,
            UpdatedAt = now
        };
        var foreignValue = new FieldValue
        {
            Id = Guid.NewGuid(),
            EntityRecordId = foreignRecord.Id,
            FieldDefinitionId = field.Id,
            ValueJson = "\"foreign-value\"",
            UpdatedAt = now
        };
        // A Supplier may legitimately reuse the same external ID in the same workspace.
        // Deleting the Client must never delete that other entity's dynamic-form record.
        var supplierTemplate = new EntityTemplate
        {
            Id = Guid.NewGuid(),
            WorkspaceId = client.WorkspaceId,
            Name = "Fiche fournisseur",
            EntityType = "Supplier",
            CreatedAt = now,
            UpdatedAt = now
        };
        var supplierBlock = new BlockDefinition
        {
            Id = Guid.NewGuid(),
            TemplateId = supplierTemplate.Id,
            Name = "Coordonnées",
            DisplayOrder = 0
        };
        var supplierField = new FieldDefinition
        {
            Id = Guid.NewGuid(),
            BlockDefinitionId = supplierBlock.Id,
            Label = "Référence fournisseur",
            FieldType = FieldType.ShortText,
            DisplayOrder = 0
        };
        var supplierRecord = new EntityRecord
        {
            Id = Guid.NewGuid(),
            WorkspaceId = client.WorkspaceId,
            TemplateId = supplierTemplate.Id,
            ExternalEntityId = client.Id,
            EntityType = "Supplier",
            CreatedAt = now,
            UpdatedAt = now
        };
        var supplierInstance = new BlockInstance
        {
            Id = Guid.NewGuid(),
            EntityRecordId = supplierRecord.Id,
            BlockDefinitionId = supplierBlock.Id,
            Name = supplierBlock.Name,
            DisplayOrder = 0
        };
        var supplierValue = new FieldValue
        {
            Id = Guid.NewGuid(),
            EntityRecordId = supplierRecord.Id,
            FieldDefinitionId = supplierField.Id,
            ValueJson = "\"supplier-value\"",
            UpdatedAt = now
        };

        using (var raw = new SQLite.SQLiteConnection(path))
        {
            raw.CreateTable<LegacyMeetingSeedRow>();
            raw.Insert(template);
            raw.Insert(block);
            raw.Insert(field);
            raw.Insert(record);
            raw.Insert(instance);
            raw.Insert(value);
            raw.Insert(meeting);
            raw.Insert(foreignRecord);
            raw.Insert(foreignValue);
            raw.Insert(supplierTemplate);
            raw.Insert(supplierBlock);
            raw.Insert(supplierField);
            raw.Insert(supplierRecord);
            raw.Insert(supplierInstance);
            raw.Insert(supplierValue);
        }

        await service.DeleteAsync(client.Id);
        Assert(await service.GetByIdAsync(client.Id) is null, "Le client supprimé est encore lisible.");

        using var check = new SQLite.SQLiteConnection(path);
        Assert(check.Find<EntityRecord>(record.Id) is null, "Le record dynamique du contact doit être supprimé.");
        Assert(check.Find<FieldValue>(value.Id) is null, "Les valeurs du record doivent être supprimées.");
        Assert(check.Find<BlockInstance>(instance.Id) is null, "Les instances de blocs doivent être supprimées.");
        Assert(check.Find<EntityTemplate>(template.Id) is not null,
            "Le template privé doit être conservé tant qu'une valeur d'un autre record référence ses champs.");
        Assert(check.Find<BlockDefinition>(block.Id) is not null,
            "Les définitions de blocs doivent être conservées tant qu'une instance externe les référence.");
        Assert(check.Find<FieldDefinition>(field.Id) is not null,
            "Les définitions de champs doivent être conservées tant qu'une valeur externe les référence.");
        Assert(check.Find<FieldValue>(foreignValue.Id) is not null,
            "Une valeur appartenant à un record d'un autre Workspace ne doit pas être supprimée.");
        Assert(check.Find<EntityRecord>(supplierRecord.Id) is not null,
            "La suppression d'un Client ne doit pas supprimer le record Supplier partageant le même ExternalEntityId.");
        Assert(check.Find<FieldValue>(supplierValue.Id) is not null,
            "La suppression d'un Client ne doit pas supprimer les valeurs du record Supplier.");
        Assert(check.Find<BlockInstance>(supplierInstance.Id) is not null,
            "La suppression d'un Client ne doit pas supprimer les instances de blocs du record Supplier.");
        Assert(check.Find<LegacyMeetingSeedRow>(meeting.Id)?.ContactId is null, "Le rendez-vous doit être conservé et détaché du contact.");
    });
}

static async Task TestClientSearchAsync()
{
    await WithClientServiceAsync(async (_, service, _) =>
    {
        await service.CreateAsync(CreateClient("Marie", "Curie", "Paris"));
        await service.CreateAsync(CreateClient("Niels", "Bohr", "Copenhagen"));
        var results = await service.SearchAsync("paris");
        Assert(results.Count == 1 && results[0].LastName == "Curie", "La recherche ne respecte pas le filtre attendu.");

        await service.CreateAsync(CreateClient("Pourcentage", "Litteral", "100% Pure"));
        await service.CreateAsync(CreateClient("Underscore", "Litteral", "A_B"));
        var percentResults = await service.SearchAsync("%");
        var underscoreResults = await service.SearchAsync("_");
        Assert(percentResults.Count == 1 && percentResults[0].City == "100% Pure",
            "Le caractère % doit être recherché littéralement et non interprété comme un joker SQL.");
        Assert(underscoreResults.Count == 1 && underscoreResults[0].City == "A_B",
            "Le caractère _ doit être recherché littéralement et non interprété comme un joker SQL.");
    });
}

static async Task TestClientConcurrentOperationsAsync()
{
    await WithClientServiceAsync(async (_, service, _) =>
    {
        var clients = Enumerable.Range(1, 10).Select(index => CreateClient($"First{index}", $"Last{index}")).ToList();
        await Task.WhenAll(clients.Select(client => service.CreateAsync(client)));
        var stored = await service.GetAllAsync();
        Assert(stored.Count == clients.Count, "Les opérations concurrentes ont perdu des clients.");
    });
}

static async Task TestClientReuseAfterExceptionAsync()
{
    await WithClientServiceAsync(async (_, service, _) =>
    {
        var existing = CreateClient("Existing", "Client");
        await service.CreateAsync(existing);
        try
        {
            await service.CreateAsync(existing);
        }
        catch (Exception)
        {
        }

        var client = CreateClient("Katherine", "Johnson");
        await service.CreateAsync(client);
        Assert(await service.GetByIdAsync(client.Id) is not null, "Le service n'est pas réutilisable après exception.");
    });
}

static Task TestClientNoIndependentConnectionAsync()
{
    const System.Reflection.BindingFlags flags =
        System.Reflection.BindingFlags.Instance |
        System.Reflection.BindingFlags.NonPublic |
        System.Reflection.BindingFlags.Public;

    var serviceFields = typeof(SqliteClientService).GetFields(flags);
    Assert(serviceFields.All(field =>
        field.FieldType != typeof(SQLite.SQLiteAsyncConnection) &&
        field.FieldType != typeof(ISqliteDatabase)),
        "SqliteClientService ne doit posséder aucune connexion ni abstraction SQLite.");

    Assert(typeof(ClientContactMapper).IsAbstract && typeof(ClientContactMapper).IsSealed,
        "Le mapping Client/Contact doit être un composant statique sans responsabilité de persistance.");

    var directoryConstructor = typeof(ContactDirectory).GetConstructors()
        .SingleOrDefault(constructor =>
        {
            var parameters = constructor.GetParameters().Select(parameter => parameter.ParameterType).ToArray();
            return parameters.Contains(typeof(IContactSchemaInitializer)) &&
                   parameters.Contains(typeof(IContactRepository)) &&
                   parameters.Contains(typeof(IContactDeletionRepository));
        });
    Assert(directoryConstructor is not null,
        "ContactDirectory doit recevoir les ports de schéma, de lecture/écriture et de suppression.");

    var serviceConstructor = typeof(SqliteClientService).GetConstructors()
        .SingleOrDefault(constructor =>
        {
            var parameters = constructor.GetParameters().Select(parameter => parameter.ParameterType).ToArray();
            return parameters.Contains(typeof(ContactDirectory)) &&
                   parameters.Contains(typeof(IClientBackupOrchestrator));
        });
    Assert(serviceConstructor is not null,
        "SqliteClientService doit déléguer à ContactDirectory et conserver uniquement l'orchestration de sauvegarde.");

    return Task.CompletedTask;
}

static async Task TestClientBackupRegenerationAsync()
{
    await WithClientServiceAsync(async (_, service, backup) =>
    {
        var client = CreateClient("Dorothy", "Vaughan");
        await service.CreateAsync(client);
        Assert(backup.RegenerationCount == 1 && backup.LastClients.Count == 1, "La sauvegarde JSON n'a pas été régénérée après création.");
        client.City = "Hampton";
        await service.UpdateAsync(client);
        await service.DeleteAsync(client.Id);
        Assert(backup.RegenerationCount == 3 && backup.LastClients.Count == 0, "Les sauvegardes ne suivent pas les modifications CRUD.");
    });
}

static async Task TestClientBackupPreservesRawLegacyTagsJsonAsync()
{
    await WithClientServiceAsync(async (path, service, backup) =>
    {
        var seed = await service.CreateAsync(CreateClient("Seed", "Contact"));
        var legacy = CreateClient("Legacy", "Contact");
        legacy.WorkspaceId = seed.WorkspaceId;
        legacy.TagsJson = "{malformed legacy json";
        using (var raw = new SQLite.SQLiteConnection(path))
        {
            raw.Insert(legacy);
        }

        await service.CreateAsync(CreateClient("New", "Contact"));
        var exported = backup.LastClients.Single(client => client.Id == legacy.Id);
        Assert(exported.TagsJson == legacy.TagsJson,
            "La sauvegarde doit préserver le TagsJson historique brut, même si son JSON est invalide.");
    });
}

static async Task TestClientHistoricalDataAsync()
{
    var root = CreateTemporaryDirectory();
    var path = Path.Combine(root, "historical.db3");
    var coordinator = new SQLiteDatabaseCoordinator(path);
    var workspace = new WorkspaceContextStub(Guid.NewGuid());
    var backup = new ClientBackupStub();
    try
    {
        await coordinator.ExecuteWriteAsync(connection => connection.CreateTableAsync<Client>());
        var historical = CreateClient("Hedy", "Lamarr");
        historical.WorkspaceId = Guid.Empty;
        await coordinator.ExecuteWriteAsync(connection => connection.InsertAsync(historical));
        var service = CreateClientService(coordinator, workspace, backup);
        var result = await service.GetByIdAsync(historical.Id);
        Assert(result?.LastName == "Lamarr", "La donnée historique n'est pas compatible avec le service migré.");
    }
    finally
    {
        try { await coordinator.DisposeAsync(); } catch { }
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestDynamicFieldBatchRollbackAsync()
{
    var root = CreateTemporaryDirectory();
    var previousAppDataDirectory = FileSystem.AppDataDirectory;
    SqliteClientDynamicFormService? service = null;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        service = CreateClientDynamicFormService(coordinator, new WorkspaceContextStub(Guid.NewGuid()));
        var template = await service.CreateTemplateAsync("Test client");
        var block = await service.AddBlockAsync(template.Template.Id, "Coordonnées");
        var field = await service.AddFieldAsync(block.Id, "Téléphone", FieldType.ShortText);
        var record = await service.CreateRecordAsync(template.Template.Id);
        await service.SaveFieldValueAsync(record.Record.Id, field.Id, "\"avant\"");

        await AssertThrowsAsync<InvalidOperationException>(() => service.SaveFieldValuesAsync(
            record.Record.Id,
            new Dictionary<Guid, string>
            {
                [field.Id] = "\"après\"",
                [Guid.NewGuid()] = "\"champ absent\""
            }));

        var reloaded = await service.GetRecordAsync(record.Record.Id)
            ?? throw new InvalidOperationException("Le record de test n’a pas pu être rechargé.");
        var savedValue = reloaded.Blocks.SelectMany(item => item.Values)
            .Single(item => item.FieldDefinitionId == field.Id);
        Assert(savedValue.ValueJson == "\"avant\"", "Le rollback n'a pas conservé la valeur antérieure.");
    }
    finally
    {
        if (service is not null)
        {
            await service.DisposeAsync();
        }

        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }

        FileSystem.AppDataDirectory = previousAppDataDirectory;
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestClientDraftCreationAtomicAndRemapsValuesAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SqliteClientDynamicFormService? service = null;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        service = CreateClientDynamicFormService(coordinator, workspace);
        var client = CreateClient("Brouillon", "Test");
        var blockId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var draft = new TemplateDefinition
        {
            Template = new EntityTemplate { Id = Guid.NewGuid(), Name = "Modèle choisi", EntityType = "Client" },
            Blocks =
            [
                new BlockDefinitionModel
                {
                    Block = new BlockDefinition { Id = blockId, Name = "Informations", DisplayOrder = 0 },
                    Fields = [new FieldDefinition { Id = fieldId, Label = "Courriel", FieldType = FieldType.Email, DisplayOrder = 0 }]
                }
            ]
        };
        var templatesBefore = await service.GetTemplatesAsync();

        var created = await service.CreateClientWithDraftAsync(
            client,
            draft,
            new Dictionary<Guid, string> { [fieldId] = "\"qa@example.test\"" });

        Assert(created.Record.ExternalEntityId == client.Id, "Le record créé ne référence pas le client attendu.");
        Assert(created.Record.WorkspaceId == workspace.WorkspaceId, "Le record n'est pas isolé dans le Workspace courant.");
        Assert(created.Record.TemplateId != draft.Template.Id, "Le template temporaire aurait dû être cloné avec un nouvel identifiant.");
        var persistedField = created.Blocks.SelectMany(item => item.Values).Single();
        Assert(persistedField.FieldDefinitionId != fieldId, "L'identifiant temporaire du champ n'a pas été remappé.");
        Assert(persistedField.ValueJson == "\"qa@example.test\"", "La valeur du brouillon n'a pas été conservée.");
        var templatesAfter = await service.GetTemplatesAsync();
        Assert(templatesAfter.Count == templatesBefore.Count,
            "Un template privé de contact ne doit pas apparaître dans le catalogue des modèles réutilisables.");
        using (var raw = new SQLite.SQLiteConnection(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3")))
        {
            var privateTemplate = raw.Find<EntityTemplate>(created.Record.TemplateId);
            Assert(privateTemplate is not null && privateTemplate.OwnerEntityId == client.Id && !privateTemplate.IsReusable,
                "La création doit persister un template privé, distinct du catalogue réutilisable.");
        }

        await AssertThrowsAsync<InvalidOperationException>(() => service.CreateClientWithDraftAsync(
            client,
            draft,
            new Dictionary<Guid, string> { [fieldId] = "\"ne pas enregistrer\"" }));
        var templatesAfterDuplicate = await service.GetTemplatesAsync();
        Assert(templatesAfterDuplicate.Count == templatesAfter.Count, "L'échec d'une création dupliquée a laissé un modèle réutilisable orphelin.");
        var existing = await service.GetRecordForExternalEntityAsync(client.Id)
            ?? throw new InvalidOperationException("Le record initial a disparu après le rejet du doublon.");
        Assert(existing.Record.Id == created.Record.Id, "Le rejet du doublon a modifié le record existant.");

        var rollbackClient = CreateClient("Rollback", "Test");
        var invalidDraft = new TemplateDefinition
        {
            Template = new EntityTemplate { Id = Guid.NewGuid(), Name = "Brouillon invalide", EntityType = "Client" },
            Blocks = [new BlockDefinitionModel { Block = new BlockDefinition { Id = Guid.NewGuid(), Name = null!, DisplayOrder = 0 } }]
        };
        _ = await CaptureExceptionAsync(() => service.CreateClientWithDraftAsync(rollbackClient, invalidDraft, new Dictionary<Guid, string>()));
        var rollbackArtifacts = await coordinator.ReadAsync(async connection =>
            new
            {
                Client = await connection.Table<Client>().Where(item => item.Id == rollbackClient.Id).FirstOrDefaultAsync(),
                TemplateCount = await connection.Table<EntityTemplate>().CountAsync(),
                Record = await connection.Table<EntityRecord>().Where(record => record.ExternalEntityId == rollbackClient.Id).FirstOrDefaultAsync()
            });
        Assert(rollbackArtifacts.Client is null, "Le rollback a laissé le client inséré.");
        Assert(rollbackArtifacts.TemplateCount == templatesAfter.Count + 1,
            "Le rollback a laissé le template privé inséré.");
        Assert(rollbackArtifacts.Record is null, "Le rollback a laissé le record inséré.");
    }
    finally
    {
        if (service is not null)
        {
            await service.DisposeAsync();
        }

        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }

        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestDraftTemplateSwitchAndCancelNoWritesAsync()
{
    var service = new DynamicFormServiceStub();
    var viewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
        service,
        new DynamicFieldValueSerializer(),
        new MapProviderStub(),
        new AutomaticBackupStub());
    var templateA = CreateDraftTemplate(
        "A",
        ("Email", FieldType.Email),
        ("Nom", FieldType.ShortText));
    var templateB = CreateDraftTemplate(
        "B",
        (" eMaIl ", FieldType.Email),
        ("Nom", FieldType.ShortText));

    await viewModel.LoadDraftAsync(templateA);
    var fieldsA = viewModel.Blocks.SelectMany(block => block.Fields).ToList();
    fieldsA.Single(field => field.Label == "Email").Value = "qa@example.test";
    fieldsA.Single(field => field.Label == "Nom").Value = "Client A";

    await viewModel.LoadDraftAsync(templateB);
    var fieldsB = viewModel.Blocks.SelectMany(block => block.Fields).ToList();
    Assert(fieldsB.Single(field => field.Label == " eMaIl ").Value == string.Empty,
        "Un champ d'un autre template ne doit jamais récupérer une valeur par correspondance de libellé.");
    Assert(fieldsB.Single(field => field.Label == "Nom").Value == string.Empty,
        "Les valeurs d'un autre template ne doivent être transférées que si le FieldDefinitionId est identique.");

    var ambiguousTemplate = CreateDraftTemplate("C", ("Email", FieldType.Email), (" email ", FieldType.Email));
    await viewModel.LoadDraftAsync(ambiguousTemplate);
    Assert(viewModel.Blocks.SelectMany(block => block.Fields).All(field => string.IsNullOrEmpty(field.Value)),
        "Les champs ambigus du template cible ne doivent pas recevoir une valeur transférée.");
    Assert(service.PersistenceWrites == 0 && service.PersistedTemplates.Count == 0 && service.PersistedRecords.Count == 0,
        "La sélection/changement de template ne doit pas écrire en base.");

    using (viewModel.BeginStructureChange())
    {
        // Register a pending structural edit so ResetDraft must clear Undo/Redo state too.
    }
    Assert(viewModel.CanUndoStructure, "Une modification structurelle de brouillon doit créer une entrée Undo.");

    viewModel.ResetDraft();
    Assert(viewModel.Blocks.Count == 0 && viewModel.DisplayBlocks.Count == 0,
        "L'annulation doit vider les blocs et les éléments d'affichage du brouillon.");
    Assert(viewModel.TemplateName.Length == 0 && viewModel.SelectedPageId == Guid.Empty,
        "L'annulation doit réinitialiser le nom du template et la page sélectionnée.");
    Assert(!viewModel.IsDraft && !viewModel.CanUndoStructure && !viewModel.CanRedoStructure,
        "L'annulation doit sortir du mode brouillon et vider l'historique Undo/Redo.");
    Assert(service.PersistenceWrites == 0 && service.PersistedTemplates.Count == 0 && service.PersistedRecords.Count == 0,
        "L'annulation d'un brouillon doit laisser les données persistantes intactes.");
}

static async Task TestClientEditSaveCreatesDraftOnceAsync()
{
    var formService = new DynamicFormServiceStub();
    var actualTemplateId = Guid.NewGuid();
    formService.ActualTemplateId = actualTemplateId;
    var recordViewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
        formService,
        new DynamicFieldValueSerializer(),
        new MapProviderStub(),
        new AutomaticBackupStub());
    var viewModel = new UltimateManager.ViewModels.ClientEditViewModel(
        new ClientServiceStub(),
        new MapProviderStub(),
        formService,
        formService,
        recordViewModel);
    var template = CreateDraftTemplate("Default", ("Email", FieldType.Email));

    await recordViewModel.LoadDraftAsync(template);
    viewModel.Load(null);
    // Load creates the new client state; the form draft is attached as it is in the page workflow.
    viewModel.Identity = "Test Client";
    viewModel.TagsText = "prospect, test";

    var saved = await viewModel.SaveAsync();

    Assert(saved, "SaveAsync a refusé la création d'un client valide.");
    Assert(formService.PersistenceWrites == 1, "La création atomique doit être appelée exactement une fois.");
    Assert(formService.LastLoadedTemplateId == actualTemplateId,
        $"Le ViewModel a rechargé {formService.LastLoadedTemplateId} au lieu du template persisté {actualTemplateId}.");
    Assert(viewModel.IsEditing, "Le ViewModel doit passer en mode édition après la création.");
}

static async Task TestStructureUndoRedoRestoresBlocksFieldsAndValuesAsync()
{
    var service = new DynamicFormServiceStub();
    var viewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
        service, new DynamicFieldValueSerializer(), new MapProviderStub(), new AutomaticBackupStub());
    await viewModel.LoadDraftAsync(CreateDraftTemplate("Historique", ("Nom", FieldType.ShortText)));

    var originalBlockCount = viewModel.Blocks.Count;
    var addedBlock = await viewModel.AddBlockAsync("Bloc ajouté");
    Assert(viewModel.CanUndoStructure, "L'ajout d'un bloc doit activer Annuler.");
    Assert(viewModel.UndoStructure(), "L'ajout du bloc doit pouvoir être annulé.");
    Assert(viewModel.Blocks.Count == originalBlockCount, "Annuler l'ajout doit retirer le bloc.");
    Assert(viewModel.RedoStructure(), "L'ajout du bloc doit pouvoir être rétabli.");
    Assert(viewModel.Blocks.Any(block => block.BlockDefinitionId == addedBlock.BlockDefinitionId),
        "Rétablir doit restaurer le bloc avec son identifiant stable.");

    var currentBlock = viewModel.Blocks.Single(block => block.BlockDefinitionId == addedBlock.BlockDefinitionId);
    await viewModel.AddFieldAsync(currentBlock, FieldType.LongText, "Notes");
    var addedFieldId = currentBlock.Fields.Single().Id;
    currentBlock.Fields.Single().Value = "Valeur à préserver";
    Assert(viewModel.UndoStructure(), "L'ajout du champ doit pouvoir être annulé.");
    Assert(viewModel.Blocks.Single(block => block.BlockDefinitionId == addedBlock.BlockDefinitionId).Fields.Count == 0,
        "Annuler l'ajout du champ doit le retirer sans supprimer le bloc.");
    Assert(viewModel.RedoStructure(), "L'ajout du champ doit pouvoir être rétabli.");
    var restoredField = viewModel.Blocks.Single(block => block.BlockDefinitionId == addedBlock.BlockDefinitionId)
        .Fields.Single(field => field.Id == addedFieldId);
    Assert(restoredField.Value == "Valeur à préserver",
        "Le redo doit restaurer la valeur saisie avant l'annulation.");

    // Deleting and restoring a block must preserve its identity, field order,
    // serialized values and lock state across both Undo and Redo.
    var blockBeforeDelete = viewModel.Blocks.Single(block => block.BlockDefinitionId == addedBlock.BlockDefinitionId);
    await viewModel.AddFieldAsync(blockBeforeDelete, FieldType.ShortText, "Deuxième champ");
    var secondField = blockBeforeDelete.Fields.Single(field => field.Label == "Deuxième champ");
    blockBeforeDelete.IsUnlocked = true;
    blockBeforeDelete.Fields.Single(field => field.Id == secondField.Id).Value = "Deuxième valeur";
    var expectedFieldIds = blockBeforeDelete.Fields.Select(field => field.Id).ToArray();

    await viewModel.DeleteBlockAsync(blockBeforeDelete);
    Assert(viewModel.Blocks.All(block => block.BlockDefinitionId != addedBlock.BlockDefinitionId),
        "La suppression du bloc doit le retirer du brouillon.");
    Assert(viewModel.UndoStructure(), "La suppression du bloc doit pouvoir être annulée.");
    var restoredBlockAfterDelete = viewModel.Blocks.Single(block => block.BlockDefinitionId == addedBlock.BlockDefinitionId);
    Assert(restoredBlockAfterDelete.IsUnlocked,
        "Undo doit restaurer l'état déverrouillé du bloc.");
    Assert(restoredBlockAfterDelete.Fields.Select(field => field.Id).SequenceEqual(expectedFieldIds),
        "Undo doit restaurer les champs dans leur ordre d'origine avec leurs identifiants.");
    Assert(restoredBlockAfterDelete.Fields.Single(field => field.Id == addedFieldId).Value == "Valeur à préserver" &&
           restoredBlockAfterDelete.Fields.Single(field => field.Id == secondField.Id).Value == "Deuxième valeur",
        "Undo doit restaurer toutes les valeurs sérialisées du bloc supprimé.");
    Assert(viewModel.RedoStructure(), "La suppression du bloc doit pouvoir être rétablie.");
    Assert(viewModel.Blocks.All(block => block.BlockDefinitionId != addedBlock.BlockDefinitionId),
        "Redo doit supprimer de nouveau le bloc.");

    // Deleting one field must be undoable without changing sibling order or values.
    var blockForFieldDelete = viewModel.Blocks.First();
    var firstFieldBeforeDelete = blockForFieldDelete.Fields.First();
    firstFieldBeforeDelete.Value = "Valeur du premier champ";
    await viewModel.AddFieldAsync(blockForFieldDelete, FieldType.Email, "Champ conservé");
    var retainedField = blockForFieldDelete.Fields.Single(field => field.Label == "Champ conservé");
    retainedField.Value = "Valeur du champ conservé";
    var expectedFieldOrder = blockForFieldDelete.Fields.Select(field => field.Id).ToArray();

    await viewModel.DeleteFieldAsync(blockForFieldDelete, firstFieldBeforeDelete);
    Assert(blockForFieldDelete.Fields.All(field => field.Id != firstFieldBeforeDelete.Id),
        "La suppression doit retirer le champ du brouillon.");
    Assert(viewModel.UndoStructure(), "La suppression d'un champ doit pouvoir être annulée.");
    var restoredFieldBlock = viewModel.Blocks.Single(block => block.BlockDefinitionId == blockForFieldDelete.BlockDefinitionId);
    Assert(restoredFieldBlock.Fields.Select(field => field.Id).SequenceEqual(expectedFieldOrder),
        "Undo doit restaurer l'ordre et les identifiants des champs.");
    Assert(restoredFieldBlock.Fields.Single(field => field.Id == firstFieldBeforeDelete.Id).Value == "Valeur du premier champ" &&
           restoredFieldBlock.Fields.Single(field => field.Id == retainedField.Id).Value == "Valeur du champ conservé",
        "Undo doit restaurer la valeur du champ supprimé sans altérer les champs voisins.");
    Assert(viewModel.RedoStructure(), "La suppression d'un champ doit pouvoir être rétablie.");
    Assert(viewModel.Blocks.Single(block => block.BlockDefinitionId == blockForFieldDelete.BlockDefinitionId)
            .Fields.All(field => field.Id != firstFieldBeforeDelete.Id),
        "Redo doit supprimer de nouveau uniquement le champ ciblé.");

    // Reordering a field inside its block must preserve identity and value across Undo/Redo.
    var blockForFieldMove = viewModel.Blocks.Single(block => block.BlockDefinitionId == blockForFieldDelete.BlockDefinitionId);
    await viewModel.AddFieldAsync(blockForFieldMove, FieldType.ShortText, "Troisième champ");
    var movedField = blockForFieldMove.Fields.Single(field => field.Label == "Troisième champ");
    movedField.Value = "Valeur déplacée";
    var orderBeforeMove = blockForFieldMove.Fields.Select(field => field.Id).ToArray();
    await viewModel.MoveFieldAsync(blockForFieldMove, movedField, -1);
    var orderAfterMove = blockForFieldMove.Fields.Select(field => field.Id).ToArray();
    Assert(orderAfterMove.SequenceEqual(orderBeforeMove.Reverse()),
        "Le déplacement vers le haut doit modifier uniquement l'ordre des champs du bloc.");
    Assert(blockForFieldMove.Fields.Single(field => field.Id == movedField.Id).Value == "Valeur déplacée",
        "Le déplacement doit conserver la valeur du champ.");

    Assert(viewModel.UndoStructure(), "Le déplacement d'un champ doit pouvoir être annulé.");
    var blockAfterMoveUndo = viewModel.Blocks.Single(block => block.BlockDefinitionId == blockForFieldDelete.BlockDefinitionId);
    Assert(blockAfterMoveUndo.Fields.Select(field => field.Id).SequenceEqual(orderBeforeMove),
        "Undo doit restaurer l'ordre initial des champs.");
    Assert(blockAfterMoveUndo.Fields.Single(field => field.Id == movedField.Id).Value == "Valeur déplacée",
        "Undo doit préserver la valeur du champ déplacé.");

    Assert(viewModel.RedoStructure(), "Le déplacement d'un champ doit pouvoir être rétabli.");
    var blockAfterMoveRedo = viewModel.Blocks.Single(block => block.BlockDefinitionId == blockForFieldDelete.BlockDefinitionId);
    Assert(blockAfterMoveRedo.Fields.Select(field => field.Id).SequenceEqual(orderAfterMove),
        "Redo doit rétablir le nouvel ordre des champs.");
    Assert(blockAfterMoveRedo.Fields.Single(field => field.Id == movedField.Id).Value == "Valeur déplacée",
        "Redo doit préserver la valeur du champ déplacé.");

    // Undo/Redo rebuilds the observable field instances. Resolve the field again
    // by its stable ID before passing it to a subsequent editing operation.
    var sourceBlockBeforeTransfer = viewModel.Blocks.Single(block => block.BlockDefinitionId == blockForFieldDelete.BlockDefinitionId);
    movedField = sourceBlockBeforeTransfer.Fields.Single(field => field.Id == movedField.Id);

    // Moving a field across blocks must preserve its identity and value and be fully undoable.
    var targetBlock = await viewModel.AddBlockAsync("Bloc de destination");
    var sourceOrderBeforeTransfer = sourceBlockBeforeTransfer.Fields.Select(field => field.Id).ToArray();
    await viewModel.MoveFieldToBlockAsync(sourceBlockBeforeTransfer, targetBlock, movedField, 0);
    Assert(sourceBlockBeforeTransfer.Fields.All(field => field.Id != movedField.Id) &&
           targetBlock.Fields.Single().Id == movedField.Id,
        "Le déplacement inter-blocs doit retirer le champ de la source et l'insérer dans la cible.");
    Assert(targetBlock.Fields.Single().Value == "Valeur déplacée",
        "Le déplacement inter-blocs doit conserver la valeur du champ.");

    Assert(viewModel.UndoStructure(), "Le déplacement inter-blocs doit pouvoir être annulé.");
    var sourceBlockAfterTransferUndo = viewModel.Blocks.Single(block => block.BlockDefinitionId == sourceBlockBeforeTransfer.BlockDefinitionId);
    var targetBlockAfterTransferUndo = viewModel.Blocks.Single(block => block.BlockDefinitionId == targetBlock.BlockDefinitionId);
    Assert(sourceBlockAfterTransferUndo.Fields.Select(field => field.Id).SequenceEqual(sourceOrderBeforeTransfer),
        "Undo doit restaurer l'ordre et le contenu du bloc source.");
    Assert(targetBlockAfterTransferUndo.Fields.All(field => field.Id != movedField.Id),
        "Undo doit retirer le champ du bloc cible.");
    Assert(sourceBlockAfterTransferUndo.Fields.Single(field => field.Id == movedField.Id).Value == "Valeur déplacée",
        "Undo doit préserver la valeur du champ revenu dans le bloc source.");

    Assert(viewModel.RedoStructure(), "Le déplacement inter-blocs doit pouvoir être rétabli.");
    var sourceBlockAfterTransferRedo = viewModel.Blocks.Single(block => block.BlockDefinitionId == sourceBlockBeforeTransfer.BlockDefinitionId);
    var targetBlockAfterTransferRedo = viewModel.Blocks.Single(block => block.BlockDefinitionId == targetBlock.BlockDefinitionId);
    Assert(sourceBlockAfterTransferRedo.Fields.All(field => field.Id != movedField.Id) &&
           targetBlockAfterTransferRedo.Fields.Single(field => field.Id == movedField.Id).Value == "Valeur déplacée",
        "Redo doit replacer le champ dans le bloc cible sans perdre sa valeur.");

    await viewModel.AddStandaloneFieldAsync(FieldType.Email, "E-mail secondaire");
    var standaloneId = viewModel.StandaloneFields.Single(field => field.Label == "E-mail secondaire").Id;
    Assert(viewModel.UndoStructure(), "L'ajout d'un champ autonome doit pouvoir être annulé.");
    Assert(viewModel.StandaloneFields.All(field => field.Id != standaloneId),
        "Annuler doit retirer le champ autonome.");
    Assert(viewModel.RedoStructure(), "L'ajout du champ autonome doit pouvoir être rétabli.");
    Assert(viewModel.StandaloneFields.Any(field => field.Id == standaloneId),
        "Redo doit restaurer le champ autonome avec son identifiant.");

    // A page-layout move must be one undoable structural change and retain stable IDs.
    var originalPages = viewModel.Pages.ToList();
    var sourcePage = originalPages.First();
    var movedBlockId = viewModel.Blocks.First().BlockDefinitionId;
    var movedBlockItem = sourcePage.Items.Single(item => item.BlockId == movedBlockId);
    var targetPage = new DynamicFormTemplatePage(Guid.NewGuid(), "Page cible", originalPages.Count, []);
    var movedPages = originalPages
        .Select(page => page.Id == sourcePage.Id
            ? page with { Items = page.Items.Where(item => item.BlockId != movedBlockId)
                .Select((item, index) => item with { DisplayOrder = index }).ToArray() }
            : page)
        .Append(targetPage with { Items = [movedBlockItem with { DisplayOrder = 0 }] })
        .Select((page, index) => page with { DisplayOrder = index })
        .ToArray();

    viewModel.SetPages(movedPages, targetPage.Id);
    Assert(viewModel.Pages.Single(page => page.Id == targetPage.Id).Items.Any(item => item.BlockId == movedBlockId),
        "Le déplacement doit placer le bloc sur la page cible.");
    Assert(viewModel.UndoStructure(), "Le déplacement de page doit pouvoir être annulé.");
    Assert(viewModel.Pages.All(page => page.Id != targetPage.Id),
        "Undo doit retirer la page cible créée avec le déplacement.");
    Assert(viewModel.Pages.Single(page => page.Id == sourcePage.Id).Items.Any(item => item.BlockId == movedBlockId),
        "Undo doit replacer le bloc sur sa page d'origine.");
    Assert(viewModel.RedoStructure(), "Le déplacement de page doit pouvoir être rétabli.");
    Assert(viewModel.Pages.Single(page => page.Id == targetPage.Id).Items.Any(item => item.BlockId == movedBlockId),
        "Redo doit replacer le bloc sur la page cible avec son identifiant stable.");
    viewModel.SelectPage(sourcePage.Id);
    Assert(viewModel.DisplayBlocks.All(block => block.BlockDefinitionId != movedBlockId),
        "Un bloc affecté à une autre page ne doit pas apparaître dans la page source.");
}

static async Task TestStructureBatchIsOneUndoStepAsync()
{
    var service = new DynamicFormServiceStub();
    var viewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
        service, new DynamicFieldValueSerializer(), new MapProviderStub(), new AutomaticBackupStub());
    await viewModel.LoadDraftAsync(CreateDraftTemplate("Copie atomique", ("Nom", FieldType.ShortText)));

    Guid copiedBlockId;
    using (viewModel.BeginStructureChange())
    {
        var copiedBlock = await viewModel.AddBlockAsync("Bloc copié");
        copiedBlockId = copiedBlock.BlockDefinitionId;
        await viewModel.AddFieldAsync(copiedBlock, FieldType.Email, "E-mail");
    }

    Assert(viewModel.Blocks.Single(block => block.BlockDefinitionId == copiedBlockId).Fields.Count == 1,
        "Le lot doit contenir le bloc et son champ.");
    Assert(viewModel.UndoStructure(), "Une copie groupée doit pouvoir être annulée.");
    Assert(viewModel.Blocks.All(block => block.BlockDefinitionId != copiedBlockId),
        "Un seul Undo doit retirer le bloc et tous ses champs.");
    Assert(viewModel.RedoStructure(), "La copie groupée doit pouvoir être rétablie.");
    Assert(viewModel.Blocks.Single(block => block.BlockDefinitionId == copiedBlockId).Fields.Count == 1,
        "Un seul Redo doit restaurer le bloc et ses champs.");
}

static async Task TestStructureTransactionRollbackAsync()
{
    var viewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
        new DynamicFormServiceStub(), new DynamicFieldValueSerializer(), new MapProviderStub(), new AutomaticBackupStub());
    await viewModel.LoadDraftAsync(CreateDraftTemplate("Collage", ("Nom", FieldType.ShortText)));
    var blockCount = viewModel.Blocks.Count;

    var failed = false;
    try
    {
        await viewModel.RunStructureTransactionAsync(async () =>
        {
            await viewModel.AddBlockAsync("Partiel");
            throw new InvalidOperationException("injected");
        });
    }
    catch (InvalidOperationException) { failed = true; }

    Assert(failed && viewModel.Blocks.Count == blockCount, "A failed paste left a partial draft.");
    Assert(!viewModel.CanUndoStructure, "A failed paste left an Undo step.");

    await viewModel.RunStructureTransactionAsync(async () => { await viewModel.AddBlockAsync("Complet"); });
    Assert(viewModel.UndoStructure() && viewModel.Blocks.Count == blockCount && !viewModel.CanUndoStructure,
        "A successful paste must be exactly one Undo step.");
}

static async Task TestExistingClientDynamicRecordLoadsAndSavesAsync()
{
    var formService = new DynamicFormServiceStub();
    var template = CreateDraftTemplate("Fiche existante", ("Information", FieldType.ShortText));
    formService.TemplateDefinitions.Add(template);
    var blockDefinition = template.Blocks.Single();
    var fieldDefinition = blockDefinition.Fields.Single();
    var standaloneDefinition = new FieldDefinition
    {
        Id = Guid.NewGuid(),
        BlockDefinitionId = Guid.Empty,
        Label = "Site internet",
        FieldType = FieldType.Url,
        DisplayOrder = 0
    };
    template.StandaloneFields.Add(standaloneDefinition);
    var client = CreateClient("Client", "Existant");
    var recordId = Guid.NewGuid();
    var record = new EntityRecordModel
    {
        Record = new EntityRecord
        {
            Id = recordId,
            TemplateId = template.Template.Id,
            ExternalEntityId = client.Id
        },
        StandaloneFields =
        [
            new StandaloneFieldValueModel
            {
                Definition = standaloneDefinition,
                Value = new FieldValue
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = recordId,
                    FieldDefinitionId = standaloneDefinition.Id,
                    ValueJson = "\"https://initial.example\""
                }
            }
        ],
        Blocks =
        [
            new BlockInstanceModel
            {
                Block = new BlockInstance
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = recordId,
                    BlockDefinitionId = blockDefinition.Block.Id,
                    Name = blockDefinition.Block.Name
                },
                Values =
                [
                    new FieldValue
                    {
                        Id = Guid.NewGuid(),
                        EntityRecordId = recordId,
                        FieldDefinitionId = fieldDefinition.Id,
                        ValueJson = "\"valeur initiale\""
                    }
                ]
            }
        ]
    };
    formService.ExistingRecord = record;

    var clientService = new ClientServiceStub();
    var editRecordViewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
        formService,
        new DynamicFieldValueSerializer(),
        new MapProviderStub(),
        new AutomaticBackupStub());
    var editViewModel = new UltimateManager.ViewModels.ClientEditViewModel(
        clientService,
        new MapProviderStub(),
        formService,
        formService,
        editRecordViewModel);
    editViewModel.Load(client, structureEditing: true);
    await editViewModel.LoadTemplateSelectionAsync(client.Id);

    Assert(formService.GetOrCreateCalls == 0,
        "Le chargement d’une fiche existante ne doit pas refaire une sélection get-or-create.");
    editRecordViewModel.Blocks.Single().Fields.Single().Value = "modifiée depuis l’édition";
    editRecordViewModel.StandaloneFields.Single().Value = "https://updated.example";
    Assert(await editViewModel.SaveDynamicAsync(), "La fiche existante n’a pas pu être sauvegardée depuis l’édition.");
    Assert(formService.LastSavedRecordId == recordId,
        "L’édition doit sauvegarder le record déjà sélectionné.");
    var savedValueJson = formService.LastSavedFieldValues?.GetValueOrDefault(fieldDefinition.Id);
    Assert(savedValueJson is not null && new DynamicFieldValueSerializer().DeserializeTextValue(savedValueJson) == "modifiée depuis l’édition",
        "La valeur modifiée n’a pas été transmise au stockage.");
    var savedStandaloneJson = formService.LastSavedFieldValues?.GetValueOrDefault(standaloneDefinition.Id);
    Assert(savedStandaloneJson is not null && new DynamicFieldValueSerializer().DeserializeTextValue(savedStandaloneJson) == "https://updated.example",
        "La valeur du champ autonome n’a pas été incluse dans la sauvegarde de la fiche.");
}

static async Task TestClientDetailsMapLocationSavesToClientAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteClientDynamicFormService? formService = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        coordinator = CreateTestCoordinator(root);
        formService = CreateClientDynamicFormService(coordinator, workspace);
        var clientService = CreateClientService(coordinator, workspace, new ClientBackupStub());
        var serializer = new DynamicFieldValueSerializer();
        var detailsPersistenceService = CreateClientDetailsPersistenceService(coordinator, workspace, new ClientBackupStub(), new AutomaticBackupStub());
        var client = CreateClient("Client", "Carte");
        client.Address = "Ancienne adresse";
        client.Latitude = 48.1;
        client.Longitude = 2.1;
        await clientService.CreateAsync(client);

        var template = await formService.CreateTemplateAsync("Localisation client");
        var block = await formService.AddBlockAsync(template.Template.Id, "Adresse");
        var addressDefinition = await formService.AddFieldAsync(block.Id, "Adresse", FieldType.Address);
        var noteDefinition = await formService.AddFieldAsync(block.Id, "Note", FieldType.ShortText);
        var emptyDefinition = await formService.AddFieldAsync(block.Id, "Champ vide", FieldType.ShortText);
        var record = await formService.GetOrCreateRecordAsync(client.Id, template.Template.Id);
        await formService.SaveFieldValueAsync(record.Record.Id, addressDefinition.Id,
            "{\"street\":\"Ancienne adresse dynamique\",\"number\":\"12\",\"postalCode\":\"75001\",\"city\":\"Ancienne ville\",\"country\":\"Ancien pays\",\"location\":{\"latitude\":48.1,\"longitude\":2.1}}");
        await formService.SaveFieldValueAsync(record.Record.Id, noteDefinition.Id, "\"Ancienne note\"");

        var failedUpdate = await clientService.GetByIdAsync(client.Id)
            ?? throw new InvalidOperationException("Le client de test est introuvable.");
        failedUpdate.City = "Ville qui ne doit pas être enregistrée";
        await AssertThrowsAsync<InvalidOperationException>(() => detailsPersistenceService.SaveAsync(
            failedUpdate,
            record.Record.Id,
            new Dictionary<Guid, string> { [Guid.NewGuid()] = "\"champ invalide\"" }));
        var clientAfterRollback = await clientService.GetByIdAsync(client.Id)
            ?? throw new InvalidOperationException("Le client a disparu après le rollback.");
        Assert(clientAfterRollback.City == client.City,
            "L’échec d’un champ dynamique doit annuler aussi la mise à jour du Client.");

        var mapProvider = new MapProviderStub
        {
            Result = new LocationResult(48.2, 2.2, "Nouvelle adresse")
        };
        var recordViewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
            formService,
            serializer,
            mapProvider,
            new AutomaticBackupStub());
        var viewModel = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService,
            formService,
            recordViewModel,
            mapProvider,
            detailsPersistenceService,
            new AgendaHistoryPreviewStub());

        await viewModel.LoadAsync(client.Id);
        Assert(viewModel.Address == "Ancienne adresse" && viewModel.Latitude == "48.1" && viewModel.Longitude == "2.1",
            "Les données de localisation du client n’ont pas été chargées dans la fiche.");
        var initialFields = viewModel.EditableDynamicBlocks.SelectMany(item => item.Fields).ToList();
        var dynamicAddress = initialFields.Single(field => field.Id == addressDefinition.Id);
        var dynamicNote = initialFields.Single(field => field.Id == noteDefinition.Id);
        Assert(dynamicAddress.Address == "12 Ancienne adresse dynamique, 75001, Ancienne ville, Ancien pays",
            "L’adresse du record dynamique n’a pas été chargée dans la fiche.");
        Assert(dynamicNote.Value == "Ancienne note", "La valeur textuelle du record dynamique n’a pas été chargée.");

        await viewModel.BeginEditingAsync();
        await viewModel.ToggleBlockLockAsync(viewModel.EditableDynamicBlocks.Single(item =>
            item.BlockDefinitionId == addressDefinition.BlockDefinitionId));
        await viewModel.PickClientLocationAsync();
        Assert(viewModel.Address == "Nouvelle adresse" && viewModel.Latitude == "48.2" && viewModel.Longitude == "2.2",
            "La sélection cartographique du client doit mettre à jour immédiatement le brouillon affiché.");
        await viewModel.PickLocationAsync(dynamicAddress);
        Assert(dynamicAddress.Address == "Nouvelle adresse" && dynamicAddress.Latitude == "48.2" && dynamicAddress.Longitude == "2.2",
            "La sélection cartographique dynamique doit mettre à jour immédiatement le champ du brouillon.");
        dynamicNote.Value = "Nouvelle note";
        Assert(await viewModel.SaveEditingAsync(), "Les modifications de localisation n’ont pas été enregistrées.");
        var savedFields = viewModel.EditableDynamicBlocks.SelectMany(item => item.Fields).ToList();
        Assert(!viewModel.IsEditing &&
               viewModel.Address == "Nouvelle adresse" &&
               viewModel.Latitude == "48.2" &&
               viewModel.Longitude == "2.2" &&
               savedFields.Single(field => field.Id == addressDefinition.Id).Address == "Nouvelle adresse" &&
               savedFields.Single(field => field.Id == addressDefinition.Id).Latitude == "48.2" &&
               savedFields.Single(field => field.Id == addressDefinition.Id).Longitude == "2.2" &&
               savedFields.Single(field => field.Id == noteDefinition.Id).Value == "Nouvelle note",
            "Après Enregistrer, la fiche doit quitter l’édition tout en conservant les coordonnées du brouillon affiché.");

        var reloadedClient = await clientService.GetByIdAsync(client.Id)
            ?? throw new InvalidOperationException("Le client a disparu après la sauvegarde.");
        Assert(reloadedClient.Address == "Nouvelle adresse" && reloadedClient.Latitude == 48.2 && reloadedClient.Longitude == 2.2,
            "Les coordonnées sélectionnées n’ont pas été conservées dans SQLite.");

        var reloadedRecord = await formService.GetRecordForExternalEntityAsync(client.Id)
            ?? throw new InvalidOperationException("Le record dynamique a disparu après la sauvegarde.");
        var savedAddress = serializer.Deserialize<AddressValue>(
            reloadedRecord.Blocks.SelectMany(item => item.Values)
                .Single(item => item.FieldDefinitionId == addressDefinition.Id).ValueJson);
        Assert(savedAddress is not null && savedAddress.Address == "Nouvelle adresse" &&
               savedAddress.Location?.Latitude == 48.2 && savedAddress.Location.Longitude == 2.2,
            "La nouvelle localisation n’a pas remplacé l’ancienne adresse et ses composants obsolètes dans SQLite.");
        var savedValues = reloadedRecord.Blocks.SelectMany(item => item.Values)
            .ToDictionary(item => item.FieldDefinitionId, item => item.ValueJson);
        Assert(serializer.DeserializeTextValue(savedValues[noteDefinition.Id]) == "Nouvelle note" &&
               serializer.DeserializeTextValue(savedValues[emptyDefinition.Id]) == string.Empty,
            "La sauvegarde n’a pas persisté toutes les valeurs du record chargé.");

        // Une annulation doit restaurer l’instantané initial même sans aucune écriture SQLite préalable.
        await viewModel.BeginEditingAsync();
        viewModel.Identity = "Modification temporaire";
        viewModel.TagsText = "tag temporaire";
        dynamicNote.Value = "valeur temporaire";
        Assert(viewModel.HasPendingChanges, "Le brouillon modifié doit être signalé.");
        Assert((await clientService.GetByIdAsync(client.Id))!.Identity == "Client Carte",
            "Le brouillon ne doit pas être écrit dans SQLite avant Enregistrer.");
        await viewModel.CancelEditingAsync();

        var cancelledClient = await clientService.GetByIdAsync(client.Id)
            ?? throw new InvalidOperationException("Le client annulé n’a pas été relu.");
        var cancelledRecord = await formService.GetRecordAsync(record.Record.Id)
            ?? throw new InvalidOperationException("La fiche annulée n’a pas été relue.");
        var cancelledNote = cancelledRecord.Blocks.SelectMany(item => item.Values)
            .Single(value => value.FieldDefinitionId == noteDefinition.Id);
        var cancelledAddress = serializer.Deserialize<AddressValue>(
            cancelledRecord.Blocks.SelectMany(item => item.Values)
                .Single(value => value.FieldDefinitionId == addressDefinition.Id).ValueJson);
        Assert(cancelledClient.Identity == "Client Carte" &&
               cancelledClient.TagsJson == "[]" &&
               cancelledClient.Address == "Nouvelle adresse" &&
               serializer.DeserializeTextValue(cancelledNote.ValueJson) == "Nouvelle note" &&
               cancelledAddress?.Address == "Nouvelle adresse" &&
               cancelledAddress.Location?.Latitude == 48.2 &&
               cancelledAddress.Location.Longitude == 2.2,
            "Annuler doit restaurer les valeurs du début de session, même après autosauvegarde.");

        var reopenedRecordViewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
            formService,
            serializer,
            mapProvider,
            new AutomaticBackupStub());
        var reopenedViewModel = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService,
            formService,
            reopenedRecordViewModel,
            mapProvider,
            detailsPersistenceService);
        await reopenedViewModel.LoadAsync(client.Id);
        var reopenedFields = reopenedViewModel.EditableDynamicBlocks.SelectMany(item => item.Fields).ToList();
        var reopenedAddress = reopenedFields.Single(field => field.Id == addressDefinition.Id);
        var reopenedNote = reopenedFields.Single(field => field.Id == noteDefinition.Id);
        Assert(reopenedViewModel.Address == "Nouvelle adresse" && reopenedAddress.Address == "Nouvelle adresse" &&
               reopenedAddress.Latitude == "48.2" && reopenedAddress.Longitude == "2.2" &&
               reopenedNote.Value == "Nouvelle note",
            "Les données sauvegardées ne sont pas réapparues après réouverture de la fiche.");

        mapProvider.Result = new LocationResult(48.3, 2.3, string.Empty);
        await reopenedViewModel.BeginEditingAsync();
        await reopenedViewModel.PickLocationAsync(reopenedAddress);
        Assert(reopenedAddress.Address == "Nouvelle adresse" &&
               reopenedAddress.Latitude == "48.3" && reopenedAddress.Longitude == "2.3",
            "Une adresse de géocodage vide ne doit pas effacer l’adresse dynamique existante.");
        Assert(await reopenedViewModel.SaveEditingAsync(), "La localisation dynamique sans adresse géocodée n’a pas été enregistrée.");

        await reopenedViewModel.BeginEditingAsync();
        await reopenedViewModel.PickClientLocationAsync();
        Assert(reopenedViewModel.Address == "Nouvelle adresse" &&
               reopenedViewModel.Latitude == "48.3" && reopenedViewModel.Longitude == "2.3" &&
               reloadedClient.Latitude == 48.2 && reloadedClient.Longitude == 2.2,
            "Une adresse de géocodage vide ne doit pas effacer l’adresse, et la sélection doit mettre à jour les coordonnées affichées.");
        Assert(await reopenedViewModel.SaveEditingAsync(), "La localisation sans adresse géocodée n’a pas été enregistrée.");
        var clientAfterEmptyAddressResult = await clientService.GetByIdAsync(client.Id)
            ?? throw new InvalidOperationException("Le client a disparu après la seconde sauvegarde.");
        Assert(clientAfterEmptyAddressResult.Address == "Nouvelle adresse" &&
               clientAfterEmptyAddressResult.Latitude == 48.3 && clientAfterEmptyAddressResult.Longitude == 2.3,
            "La sélection carte sans résultat d’adresse n’a pas conservé les coordonnées après relecture SQLite.");
    }
    finally
    {
        if (formService is not null)
        {
            await formService.DisposeAsync();
        }

        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }

        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static Task TestSystemTemplateDefinitionsUseSemanticRolesAsync() => WithCoordinatorAsync(async coordinator =>
{
    var workspaceId = Guid.NewGuid();
    var workspace = new WorkspaceContextStub(workspaceId);
    var migrations = UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationCatalog
        .Create(workspace).Where(item => item.Version <= 12).ToArray();
    await new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
        coordinator, migrations).EnsureAppliedAsync();

    var templateId = Guid.NewGuid();
    var blockId = Guid.NewGuid();
    var fieldId = Guid.NewGuid();
    await coordinator.ExecuteTransactionAsync(connection =>
    {
        connection.Execute(
            "INSERT INTO EntityTemplates (Id, WorkspaceId, OwnerEntityId, OwnerEntityType, IsReusable, IsSystem, Name, EntityType, PageLayoutJson, CreatedAt, UpdatedAt) VALUES (?, ?, NULL, '', 1, 1, 'Contact', 'Client', '{}', ?, ?)",
            templateId, workspaceId, DateTime.UtcNow, DateTime.UtcNow);
        connection.Execute(
            "INSERT INTO BlockDefinitions (Id, TemplateId, Name, DisplayOrder) VALUES (?, ?, 'Coordonnées', 0)",
            blockId, templateId);
        connection.Execute(
            "INSERT INTO FieldDefinitions (Id, BlockDefinitionId, TemplateId, SourceFieldDefinitionId, Label, FieldType, DisplayOrder, OptionsJson) VALUES (?, ?, ?, NULL, 'Téléphone', ?, 0, '[]')",
            fieldId, blockId, templateId, (int)FieldType.Phone);
    });

    await new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
        coordinator,
        UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationCatalog.Create(workspace))
        .EnsureAppliedAsync();

    await coordinator.ExecuteTransactionAsync(connection =>
    {
        connection.Execute("UPDATE BlockDefinitions SET Name = 'Libellé modifié' WHERE Id = ?", blockId);
        connection.Execute("UPDATE FieldDefinitions SET Label = 'Libellé modifié' WHERE Id = ?", fieldId);
    });

    await new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactDynamicFormBootstrapper(
        coordinator, workspace).EnsureInitializedAsync();

    var identity = await coordinator.ReadAsync(async connection => new
    {
        Block = await connection.ExecuteScalarAsync<string>("SELECT SystemRole FROM BlockDefinitions WHERE Id = ?", blockId),
        Field = await connection.ExecuteScalarAsync<string>("SELECT SystemRole FROM FieldDefinitions WHERE Id = ?", fieldId),
        BlockCount = await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM BlockDefinitions WHERE TemplateId = ? AND SystemRole = 'contact.details'", templateId),
        FieldCount = await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM FieldDefinitions WHERE TemplateId = ? AND SystemRole = 'contact.phone'", templateId),
        RestoredBlockName = await connection.ExecuteScalarAsync<string>("SELECT Name FROM BlockDefinitions WHERE Id = ?", blockId),
        RestoredFieldLabel = await connection.ExecuteScalarAsync<string>("SELECT Label FROM FieldDefinitions WHERE Id = ?", fieldId)
    });

    Assert(identity.Block == "contact.details" && identity.Field == "contact.phone",
        "La migration doit attribuer des rôles sémantiques aux définitions système historiques.");
    Assert(identity.BlockCount == 1 && identity.FieldCount == 1,
        "Le bootstrapper doit réutiliser les définitions par rôle, sans créer de doublons.");
    Assert(identity.RestoredBlockName == "Coordonnées" && identity.RestoredFieldLabel == "Téléphone",
        "Le bootstrapper doit restaurer les libellés de présentation sans changer les identités.");
});

static async Task TestContactTemplateRepairRejectsNonClientRecordAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        var migrations = new UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationRunner(
            coordinator,
            UltimateManager.Infrastructure.Persistence.Migrations.SqliteMigrationCatalog.Create(workspace));
        await migrations.EnsureAppliedAsync();

        var now = DateTime.UtcNow;
        var repairRecordId = Guid.NewGuid();
        var repairTemplateId = Guid.NewGuid();
        var repairContactId = Guid.NewGuid();
        await coordinator.ExecuteTransactionAsync(connection =>
            connection.Execute(
                "INSERT INTO EntityRecords (Id, WorkspaceId, TemplateId, ExternalEntityId, EntityType, CreatedAt, UpdatedAt) " +
                "VALUES (?, ?, ?, ?, ?, ?, ?)",
                repairRecordId, workspace.WorkspaceId, repairTemplateId, repairContactId, "Supplier", now, now));

        var dynamicRepository = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactDynamicFormRepository(
            coordinator, workspace);
        await AssertThrowsAsync<InvalidOperationException>(
            () => dynamicRepository.EnsureRecordTemplateExistsAsync(repairRecordId));

        var repairedTemplateCount = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM EntityTemplates WHERE Id = ?", repairTemplateId));
        Assert(repairedTemplateCount == 0,
            "La réparation d’une fiche Supplier ne doit pas créer un template Contact.");

        var contactId = Guid.NewGuid();
        var supplierRecordId = Guid.NewGuid();
        await coordinator.ExecuteTransactionAsync(connection =>
            connection.Execute(
                "INSERT INTO EntityRecords (Id, WorkspaceId, TemplateId, ExternalEntityId, EntityType, CreatedAt, UpdatedAt) " +
                "VALUES (?, ?, ?, ?, ?, ?, ?)",
                supplierRecordId, workspace.WorkspaceId, Guid.NewGuid(), contactId, "Supplier", now, now));

        var provisioningRepository = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactTemplateProvisioningRepository(
            coordinator);
        var result = await provisioningRepository.EnsurePrivateAsync(
            workspace.WorkspaceId, contactId, Guid.Empty, null);

        var supplierCount = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM EntityRecords WHERE Id = ? AND EntityType = 'Supplier' AND ExternalEntityId = ?",
                supplierRecordId, contactId));
        var clientCount = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM EntityRecords WHERE Id = ? AND EntityType = 'Client' AND ExternalEntityId = ?",
                result.RecordId, contactId));
        Assert(result.WasCreated && result.RecordId != supplierRecordId && supplierCount == 1 && clientCount == 1,
            "Le provisionnement doit conserver le Supplier et créer un record Client distinct.");
    });
}

static async Task TestContactDetailsRejectsNonClientRecordAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteClientDynamicFormService? formService = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        coordinator = CreateTestCoordinator(root);
        formService = CreateClientDynamicFormService(coordinator, workspace);
        var clientService = CreateClientService(coordinator, workspace, new ClientBackupStub());
        var client = CreateClient("Type", "Isolation");
        await clientService.CreateAsync(client);

        var template = await formService.CreateTemplateAsync("Fiche client");
        var record = await formService.GetOrCreateRecordAsync(client.Id, template.Template.Id);

        using (var raw = new SQLite.SQLiteConnection(Path.Combine(root, "ultimate-manager.db3")))
        {
            raw.Execute("UPDATE EntityRecords SET EntityType = ? WHERE Id = ?", "Supplier", record.Record.Id);
        }

        var repository = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactDetailsRepository(
            coordinator, workspace);
        var domainContact = new UltimateManager.Domain.Entities.Contact
        {
            Id = client.Id,
            WorkspaceId = workspace.WorkspaceId,
            Identity = client.Identity,
            FirstName = client.FirstName,
            LastName = client.LastName
        };

        await AssertThrowsAsync<InvalidOperationException>(() =>
            repository.SaveAsync(domainContact, record.Record.Id, new Dictionary<Guid, string>()));

        using var verify = new SQLite.SQLiteConnection(Path.Combine(root, "ultimate-manager.db3"));
        Assert(verify.ExecuteScalar<int>(
                   "SELECT COUNT(*) FROM EntityRecords WHERE Id = ? AND EntityType = 'Supplier'",
                   record.Record.Id) == 1,
            "Le record Supplier ne doit pas être modifié ou converti par la sauvegarde Contact.");
    }
    finally
    {
        if (formService is not null)
        {
            try { await formService.DisposeAsync(); } catch { }
        }
        if (coordinator is not null)
        {
            try { await coordinator.DisposeAsync(); } catch { }
            TestCoordinatorRegistry.Remove(coordinator);
        }
        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestClientDetailsDynamicFieldTypesRoundTripAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteClientDynamicFormService? formService = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        coordinator = CreateTestCoordinator(root);
        formService = CreateClientDynamicFormService(coordinator, workspace);
        var clientService = CreateClientService(coordinator, workspace, new ClientBackupStub());
        var serializer = new DynamicFieldValueSerializer();
        var backup = new ClientBackupStub();
        var automaticBackup = new AutomaticBackupStub();
        var detailsPersistence = CreateClientDetailsPersistenceService(coordinator, workspace, backup, automaticBackup);
        var client = CreateClient("Client", "Informations");
        await clientService.CreateAsync(client);

        var template = await formService.CreateTemplateAsync("Types dynamiques");
        var block = await formService.AddBlockAsync(template.Template.Id, "Compléments");
        var geoBlock = await formService.AddBlockAsync(template.Template.Id, "Coordonnées GPS");
        var definitions = new Dictionary<FieldType, FieldDefinition>();
        foreach (var type in new[]
                 {
                     FieldType.ShortText, FieldType.LongText, FieldType.Number, FieldType.Date,
                     FieldType.Phone, FieldType.Address, FieldType.Checkbox, FieldType.Dropdown,
                     FieldType.Comment, FieldType.Document, FieldType.Email, FieldType.Url
                 })
        {
            definitions[type] = await formService.AddFieldAsync(block.Id, type.ToString(), type);
        }
        definitions[FieldType.GeoPoint] = await formService.AddFieldAsync(geoBlock.Id, FieldType.GeoPoint.ToString(), FieldType.GeoPoint);

        definitions[FieldType.Dropdown].OptionsJson = "[\"Particulier\",\"Professionnel\"]";
        await formService.UpdateFieldAsync(definitions[FieldType.Dropdown]);

        var legacyShortTextField = new UltimateManager.ViewModels.DynamicRecordFieldItem(
            definitions[FieldType.ShortText],
            new FieldValue { ValueJson = "\"ancienne chaîne JSON\"" },
            serializer);
        var legacyLongTextField = new UltimateManager.ViewModels.DynamicRecordFieldItem(
            definitions[FieldType.LongText],
            new FieldValue { ValueJson = "ancien texte brut" },
            serializer);
        Assert(legacyShortTextField.Value == "ancienne chaîne JSON" && legacyLongTextField.Value == "ancien texte brut",
            "Les valeurs texte historiques doivent rester lisibles sans migration destructive.");

        var record = await formService.GetOrCreateRecordAsync(client.Id, template.Template.Id);
        var mapProvider = new MapProviderStub();
        var initialRecordViewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
            formService, serializer, mapProvider, automaticBackup);
        var initialViewModel = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formService, initialRecordViewModel, mapProvider, detailsPersistence);
        await initialViewModel.LoadAsync(client.Id);
        await initialViewModel.BeginEditingAsync();
        foreach (var editableBlock in initialViewModel.EditableDynamicBlocks)
            await initialViewModel.ToggleBlockLockAsync(editableBlock);

        var fields = initialViewModel.EditableDynamicBlocks.SelectMany(item => item.Fields).ToDictionary(field => field.FieldType);
        Assert(fields[FieldType.ShortText].IsSimpleEditing &&
               !fields[FieldType.ShortText].IsLongTextEditing &&
               fields[FieldType.LongText].IsLongTextEditing &&
               !fields[FieldType.LongText].IsSimpleEditing,
            "En mode édition, ShortText doit sélectionner Entry et LongText doit sélectionner Editor.");
        fields[FieldType.ShortText].UpdateTextValue("texte");
        fields[FieldType.LongText].UpdateTextValue("texte long");
        fields[FieldType.Number].UpdateTextValue("123.45");
        fields[FieldType.Date].DateValue = new DateTime(2024, 5, 6);
        fields[FieldType.Dropdown].DropdownValue = "Professionnel";
        fields[FieldType.Phone].CountryCode = "+33";
        fields[FieldType.Phone].PhoneNumber = "612345678";
        fields[FieldType.Phone].IsPrimaryPhone = true;
        fields[FieldType.Address].Address = "1 rue du Test";
        fields[FieldType.Address].Latitude = "48.8566";
        fields[FieldType.Address].Longitude = "2.3522";
        fields[FieldType.GeoPoint].Latitude = "48.8566";
        fields[FieldType.GeoPoint].Longitude = "2.3522";
        fields[FieldType.Checkbox].BooleanValue = true;
        fields[FieldType.Comment].UpdateTextValue("commentaire");
        fields[FieldType.Document].DocumentPath = Path.Combine(root, "document.pdf");
        fields[FieldType.Email].UpdateTextValue("test@example.com");
        fields[FieldType.Url].UpdateTextValue("https://example.com");

        Assert(await initialViewModel.SaveEditingAsync(), "La sauvegarde des champs dynamiques typés a échoué.");
        var persistedRecord = await formService.GetRecordAsync(record.Record.Id)
            ?? throw new InvalidOperationException("La fiche dynamique n’a pas été relue.");
        var persistedValues = persistedRecord.Blocks.SelectMany(item => item.Values)
            .ToDictionary(item => item.FieldDefinitionId, item => item.ValueJson);
        using (var persistedAddressDocument = JsonDocument.Parse(persistedValues[definitions[FieldType.Address].Id]))
        {
            var persistedAddress = persistedAddressDocument.RootElement;
            var persistedLocation = persistedAddress.GetProperty("location");
            Assert(persistedAddress.GetProperty("address").GetString() == "1 rue du Test" &&
                   persistedLocation.ValueKind == JsonValueKind.Object &&
                   persistedLocation.GetProperty("latitude").GetDouble() == 48.8566d &&
                   persistedLocation.GetProperty("longitude").GetDouble() == 2.3522d,
                "La sauvegarde SQLite d'une adresse doit conserver le libellé et le point GPS dans le même objet structuré.");
        }
        Assert(definitions.Values.All(definition => persistedValues.ContainsKey(definition.Id)),
            "Tous les IDs de champs complémentaires doivent avoir une valeur SQLite.");
        foreach (var (type, expectedText) in new Dictionary<FieldType, string>
                 {
                     [FieldType.ShortText] = "texte",
                     [FieldType.LongText] = "texte long",
                     [FieldType.Email] = "test@example.com",
                     [FieldType.Url] = "https://example.com"
                 })
        {
            Assert(serializer.Deserialize<TextValue>(persistedValues[definitions[type].Id])?.Text == expectedText,
                $"Le champ {type} doit être stocké sous forme d’objet TextValue.");
        }

        var reopenedRecordViewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
            formService, serializer, mapProvider, automaticBackup);
        var reopenedViewModel = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formService, reopenedRecordViewModel, mapProvider, detailsPersistence);
        await reopenedViewModel.LoadAsync(client.Id);
        var reopened = reopenedViewModel.EditableDynamicBlocks.SelectMany(item => item.Fields).ToDictionary(field => field.FieldType);
        Assert(reopened[FieldType.ShortText].Value == "texte" &&
               reopened[FieldType.LongText].Value == "texte long" &&
               reopened[FieldType.Number].Value == "123.45" &&
               reopened[FieldType.Date].DateValue == new DateTime(2024, 5, 6) &&
               reopened[FieldType.Phone].CountryCode == "+33" &&
               reopened[FieldType.Phone].PhoneNumber == "612345678" &&
               reopened[FieldType.Phone].IsPrimaryPhone &&
               reopened[FieldType.Address].Address == "1 rue du Test" &&
               reopened[FieldType.Address].Latitude == "48.8566" &&
               reopened[FieldType.Address].Longitude == "2.3522" &&
               reopened[FieldType.GeoPoint].Latitude == "48.8566" &&
               reopened[FieldType.GeoPoint].Longitude == "2.3522" &&
               reopened[FieldType.Checkbox].BooleanValue &&
               reopened[FieldType.Comment].Value == "commentaire" &&
               reopened[FieldType.Document].DocumentPath == Path.Combine(root, "document.pdf") &&
               reopened[FieldType.Email].Value == "test@example.com" &&
               reopened[FieldType.Url].Value == "https://example.com" &&
               reopened[FieldType.Dropdown].DropdownValue == "Professionnel" &&
               reopened[FieldType.Dropdown].Options.SequenceEqual(new[] { "Particulier", "Professionnel" }),
            "Au moins un type de champ complémentaire n’a pas résisté au cycle sauvegarde/réouverture.");
        Assert(reopened[FieldType.LongText].DisplayValue == "texte long" &&
               reopened[FieldType.LongText].IsValueReadOnly &&
               reopened[FieldType.ShortText].IsValueReadOnly &&
               !reopened[FieldType.ShortText].IsSimpleEditing &&
               !reopened[FieldType.LongText].IsLongTextEditing &&
               reopened[FieldType.Address].DisplayValue == "1 rue du Test, GPS : 48.8566, 2.3522" &&
               reopened[FieldType.Address].IsValueReadOnly,
            "ShortText, LongText et Adresse doivent partager le même rendu de lecture basé sur leur valeur associée.");
        Assert(reopened.Values.Where(field => !field.IsDocument).All(field => field.HasDisplayValue && field.IsValueReadOnly) &&
               reopened[FieldType.Document].IsDocumentReadOnly &&
               reopened[FieldType.Phone].DisplayValue == "+33 612345678" &&
               reopened[FieldType.GeoPoint].DisplayValue == "48.8566, 2.3522" &&
               reopened[FieldType.Checkbox].DisplayValue == "Oui" &&
               reopened[FieldType.Comment].DisplayValue == "commentaire" &&
               reopened[FieldType.Document].DisplayValue == "document.pdf",
            "Chaque type de champ renseigné doit exposer sa valeur dans le rendu commun en lecture seule.");
    }
    finally
    {
        if (formService is not null)
        {
            await formService.DisposeAsync();
        }

        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }

        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestClientDetailsCommentTestReopenAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteClientDynamicFormService? formService = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        coordinator = CreateTestCoordinator(root);
        formService = CreateClientDynamicFormService(coordinator, workspace);
        var clientService = CreateClientService(coordinator, workspace, new ClientBackupStub());
        var serializer = new DynamicFieldValueSerializer();
        var automaticBackup = new AutomaticBackupStub();
        var detailsPersistence = CreateClientDetailsPersistenceService(coordinator, workspace, new ClientBackupStub(), automaticBackup);
        var client = CreateClient("Client", "Commentaire");
        await clientService.CreateAsync(client);

        var template = await formService.CreateTemplateAsync("Commentaire complémentaire");
        var block = await formService.AddBlockAsync(template.Template.Id, "Informations");
        var commentDefinition = await formService.AddFieldAsync(block.Id, "Commentaire", FieldType.Comment);
        var record = await formService.GetOrCreateRecordAsync(client.Id, template.Template.Id);
        var oldCommentJson = serializer.Serialize(new CommentValue { Text = "ancien" });
        await formService.SaveFieldValueAsync(record.Record.Id, commentDefinition.Id, oldCommentJson);
        var originalFieldValue = (await formService.GetRecordAsync(record.Record.Id))!
            .Blocks.SelectMany(item => item.Values)
            .Single(value => value.FieldDefinitionId == commentDefinition.Id);
        var originalFieldValueId = originalFieldValue.Id;
        Assert(originalFieldValue.EntityRecordId == record.Record.Id,
            "La ligne initiale du commentaire ne référence pas le RecordId chargé.");

        var mapProvider = new MapProviderStub();
        var firstRecordVm = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
            formService, serializer, mapProvider, automaticBackup);
        var firstVm = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formService, firstRecordVm, mapProvider, detailsPersistence);
        await firstVm.LoadAsync(client.Id);
        await firstVm.BeginEditingAsync();
        await firstVm.ToggleBlockLockAsync(firstVm.EditableDynamicBlocks.Single(item =>
            item.BlockDefinitionId == commentDefinition.BlockDefinitionId));
        var commentField = firstVm.EditableDynamicBlocks.SelectMany(item => item.Fields)
            .Single(field => field.Id == commentDefinition.Id);
        Assert(firstRecordVm.RecordId == record.Record.Id && commentField.Id == commentDefinition.Id,
            "Les IDs chargés dans l’écran ne correspondent pas au record/champ préexistants.");
        Assert(commentField.Value == "ancien", "La valeur initiale du commentaire n’a pas été chargée.");
        commentField.Value = "test";

        var captured = firstRecordVm.CaptureFieldValues();
        Assert(captured.TryGetValue(commentDefinition.Id, out var capturedJson),
            "CaptureFieldValues n’a pas inclus l’identifiant du champ Commentaire.");
        var capturedComment = serializer.Deserialize<CommentValue>(capturedJson);
        Assert(capturedComment?.Text == "test", $"Le JSON capturé n’est pas le texte attendu : {capturedJson}");

        Assert(await firstVm.SaveEditingAsync(), "SaveEditingAsync a refusé la sauvegarde du commentaire.");
        var savedRecord = await formService.GetRecordAsync(record.Record.Id)
            ?? throw new InvalidOperationException("La fiche n’a pas pu être relue après sauvegarde.");
        var savedFieldValue = savedRecord.Blocks.SelectMany(item => item.Values)
            .Single(value => value.FieldDefinitionId == commentDefinition.Id);
        Assert(savedFieldValue.Id == originalFieldValueId &&
               savedFieldValue.EntityRecordId == record.Record.Id &&
               savedFieldValue.FieldDefinitionId == commentDefinition.Id,
            "La sauvegarde n’a pas modifié la ligne FieldValue existante avec les mêmes IDs.");
        var savedJson = savedFieldValue.ValueJson;
        var savedComment = serializer.Deserialize<CommentValue>(savedJson);
        Assert(savedComment?.Text == "test", $"SQLite contient un JSON commentaire inattendu : {savedJson}");

        var reopenedRecordVm = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
            formService, serializer, mapProvider, automaticBackup);
        var reopenedVm = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formService, reopenedRecordVm, mapProvider, detailsPersistence);
        await reopenedVm.LoadAsync(client.Id);
        Assert(reopenedRecordVm.RecordId == record.Record.Id,
            "La réouverture n’a pas sélectionné le même RecordId que la sauvegarde.");
        var reopenedCommentField = reopenedVm.EditableDynamicBlocks.SelectMany(item => item.Fields)
            .Single(field => field.Id == commentDefinition.Id);
        Assert(reopenedCommentField.Value == "test",
            $"Le texte commentaire a disparu à la réouverture : '{reopenedCommentField.Value}'.");
    }
    finally
    {
        if (formService is not null)
        {
            await formService.DisposeAsync();
        }

        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }

        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}


static async Task TestClientDetailsAutosaveAndRollbackAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        coordinator = CreateTestCoordinator(root);
        var formService = CreateClientDynamicFormService(coordinator, workspace);
        var clientService = CreateClientService(coordinator, workspace, new ClientBackupStub());
        var serializer = new DynamicFieldValueSerializer();
        var automaticBackup = new AutomaticBackupStub();
        var detailsPersistence = CreateClientDetailsPersistenceService(
            coordinator, workspace, new ClientBackupStub(), automaticBackup);
        var client = CreateClient("Client", "Autosave");
        await clientService.CreateAsync(client);

        var template = await formService.CreateTemplateAsync("Autosave");
        var block = await formService.AddBlockAsync(template.Template.Id, "Informations");
        var fieldDefinition = await formService.AddFieldAsync(block.Id, "Note", FieldType.ShortText);
        var record = await formService.GetOrCreateRecordAsync(client.Id, template.Template.Id);
        await formService.SaveFieldValueAsync(record.Record.Id, fieldDefinition.Id, "\"initial\"");

        var mapProvider = new MapProviderStub();
        var recordViewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
            formService, serializer, mapProvider, automaticBackup);
        var viewModel = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formService, recordViewModel, mapProvider, detailsPersistence);
        await viewModel.LoadAsync(client.Id);
        await viewModel.BeginEditingAsync();
        var editableBlock = viewModel.EditableDynamicBlocks.Single(item => item.BlockDefinitionId == block.Id);
        await viewModel.ToggleBlockLockAsync(editableBlock);
        var field = editableBlock.Fields.Single(item => item.Id == fieldDefinition.Id);

		async Task<string> ReadStoredNoteAsync()
		{
			var stored = await formService.GetRecordAsync(record.Record.Id)
				?? throw new InvalidOperationException("The record could not be reloaded.");
			return serializer.DeserializeTextValue(stored.Blocks.SelectMany(item => item.Values)
				.Single(item => item.FieldDefinitionId == fieldDefinition.Id).ValueJson);
		}

		field.UpdateTextValue("draft");
		await Task.Delay(TimeSpan.FromMilliseconds(1100));
		Assert(viewModel.HasPendingChanges && await ReadStoredNoteAsync() == "initial",
			"A changed field must stay in the draft until Save.");

		field.UpdateTextValue("initial");
		Assert(!viewModel.RefreshPendingChangesState(),
			"Reverting to the session baseline must clear the pending state.");

		field.UpdateTextValue("draft again");
		var originalAddress = viewModel.Address;
		viewModel.Address = "Adresse temporaire";
		await viewModel.CancelEditingAsync();
		Assert(viewModel.Address == originalAddress && !viewModel.IsEditing && await ReadStoredNoteAsync() == "initial",
			"Cancel must restore the address and field baseline without writing.");
		Assert(((await clientService.GetByIdAsync(client.Id))!.Address ?? string.Empty) == originalAddress,
			"A cancelled address must never reach SQLite.");

		await viewModel.BeginEditingAsync();
		editableBlock = viewModel.EditableDynamicBlocks.Single(item => item.BlockDefinitionId == block.Id);
		await viewModel.ToggleBlockLockAsync(editableBlock);
		field = editableBlock.Fields.Single(item => item.Id == fieldDefinition.Id);
		field.UpdateTextValue("saved");
		viewModel.Address = "Nouvelle adresse";
		Assert(await viewModel.SaveEditingAsync(), "Explicit Save must succeed.");
		Assert(await ReadStoredNoteAsync() == "saved" &&
			   (await clientService.GetByIdAsync(client.Id))!.Address == "Nouvelle adresse",
			"Explicit Save must persist the field and the address.");
    }
    finally
    {
        if (coordinator is not null)
            await coordinator.DisposeAsync();
        FileSystem.AppDataDirectory = previous;
        Directory.Delete(root, recursive: true);
    }
}

static async Task TestClientAddedBlockFieldsSaveAndReopenAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteClientDynamicFormService? formService = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        coordinator = CreateTestCoordinator(root);
        formService = CreateClientDynamicFormService(coordinator, workspace);
        var clientService = CreateClientService(coordinator, workspace, new ClientBackupStub());
        var serializer = new DynamicFieldValueSerializer();
        var backup = new ClientBackupStub();
        var automaticBackup = new AutomaticBackupStub();
        var detailsPersistence = CreateClientDetailsPersistenceService(coordinator, workspace, backup, automaticBackup);
        var client = CreateClient("Client", "Blocs");
        await clientService.CreateAsync(client);

        var defaultTemplate = await formService.CreateTemplateAsync("Modèle par défaut");
        var defaultBlock = await formService.AddBlockAsync(defaultTemplate.Template.Id, "Bloc du modèle");
        _ = await formService.AddFieldAsync(defaultBlock.Id, "Valeur du modèle", FieldType.ShortText);
        var clientTemplate = await formService.EnsureClientTemplateAsync(client.Id, defaultTemplate.Template.Id);
        var record = await formService.GetRecordForExternalEntityAsync(client.Id)
            ?? throw new InvalidOperationException("Le record client n’a pas été créé.");
        var clientTemplateId = record.Record.TemplateId;
        Assert(clientTemplate.Template.Id == clientTemplateId && clientTemplateId != defaultTemplate.Template.Id,
            "Le client doit posséder son template isolé, distinct du modèle par défaut.");
        var clientDefaultBlock = clientTemplate.Blocks.Single();
        var clientDefaultField = clientDefaultBlock.Fields.Single();
        var sourceTemplate = await formService.GetTemplateAsync(defaultTemplate.Template.Id)
            ?? throw new InvalidOperationException("Le template source n’a pas été relu.");
        var sourceDefaultField = sourceTemplate.Blocks.Single().Fields.Single();
        Assert(clientDefaultBlock.Block.Id != defaultBlock.Id && clientDefaultField.Id != sourceDefaultField.Id,
            "Le template client doit utiliser ses propres IDs de bloc et de champ, pas ceux du modèle source.");

        var structureRecordVm = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
            formService, serializer, new MapProviderStub(), automaticBackup);
        var structureVm = new UltimateManager.ViewModels.ClientEditViewModel(
            clientService, new MapProviderStub(), formService, formService, structureRecordVm);
        structureVm.Load(client, structureEditing: true);
        await structureVm.LoadTemplateSelectionAsync(client.Id);
        Assert(structureRecordVm.RecordId == record.Record.Id && structureRecordVm.TemplateId == clientTemplateId,
            "L’éditeur de structure a chargé un record ou template différent de celui du client.");

        var addedBlock = await structureRecordVm.AddBlockAsync("Bloc ajouté après création");
        await structureRecordVm.AddFieldAsync(addedBlock, FieldType.Comment, "Commentaire ajouté");
        await structureRecordVm.AddFieldAsync(addedBlock, FieldType.LongText, string.Empty);
        var addedField = addedBlock.Fields.Single(field => field.FieldType == FieldType.Comment);
        var addedLongTextField = addedBlock.Fields.Single(field => field.FieldType == FieldType.LongText);
        Assert(addedLongTextField.Label == string.Empty,
            "Un libellé facultatif vide doit rester vide et ne pas être remplacé par le type du champ.");
        await structureVm.SaveStructureAsync();
        Assert(addedBlock.BlockDefinitionId != clientDefaultBlock.Block.Id,
            "Le bloc ajouté réutilise l’ID du bloc du modèle par défaut.");
        Assert(addedField.Id != clientDefaultField.Id && addedField.Definition.BlockDefinitionId == addedBlock.BlockDefinitionId,
            "Le champ ajouté n’est pas lié à sa nouvelle définition de bloc.");

        var persistedTemplate = await formService.GetTemplateAsync(clientTemplateId)
            ?? throw new InvalidOperationException("Le template propre au client n’a pas été relu.");
        var persistedAddedBlock = persistedTemplate.Blocks.SingleOrDefault(item => item.Block.Id == addedBlock.BlockDefinitionId);
        Assert(persistedAddedBlock is not null && persistedAddedBlock.Fields.Any(field => field.Id == addedField.Id),
            "Le bloc/champ ajouté n’est pas dans le template du record en SQLite.");
        Assert(!persistedTemplate.Blocks.Any(item => item.Block.Id == defaultBlock.Id),
            "L’ID de bloc source du template global ne doit pas être réutilisé dans le template client isolé.");

        addedLongTextField.Value = "texte long enregistré depuis l’éditeur de structure";
        Assert(await structureVm.SaveDynamicAsync(),
            "L’enregistrement de la valeur texte long depuis l’éditeur de structure a échoué.");
        var savedFromStructureEditor = await formService.GetRecordAsync(record.Record.Id)
            ?? throw new InvalidOperationException("Le record n’a pas été relu après l’éditeur de structure.");
        var longTextValueFromStructureEditor = savedFromStructureEditor.Blocks.SelectMany(item => item.Values)
            .SingleOrDefault(value => value.FieldDefinitionId == addedLongTextField.Id);
        Assert(savedFromStructureEditor.Record.Id == record.Record.Id &&
               savedFromStructureEditor.Record.TemplateId == clientTemplateId &&
               longTextValueFromStructureEditor is not null &&
               serializer.DeserializeTextValue(longTextValueFromStructureEditor.ValueJson) == "texte long enregistré depuis l’éditeur de structure",
            "La valeur du champ ajouté doit être persistée sous le même FieldDefinitionId et RecordId.");

        var detailsRecordVm = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
            formService, serializer, new MapProviderStub(), automaticBackup);
        var detailsVm = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formService, detailsRecordVm, new MapProviderStub(), detailsPersistence);
        await detailsVm.LoadAsync(client.Id);
        Assert(detailsRecordVm.RecordId == record.Record.Id && detailsRecordVm.TemplateId == clientTemplateId,
            "La fiche après retour de l’éditeur ne charge pas les mêmes IDs de record/template.");
        var longTextFieldAfterFirstDetailsSave = detailsVm.EditableDynamicBlocks.SelectMany(item => item.Fields)
            .Single(field => field.Id == addedLongTextField.Id);
        Assert(longTextFieldAfterFirstDetailsSave.Value == "texte long enregistré depuis l’éditeur de structure",
            "La fiche détail doit charger la valeur LongText depuis le FieldValue avant toute édition.");
        await detailsVm.BeginEditingAsync();
        foreach (var editableBlock in detailsVm.EditableDynamicBlocks)
            await detailsVm.ToggleBlockLockAsync(editableBlock);
        longTextFieldAfterFirstDetailsSave.Value = "texte long modifié avec le binding du champ";
        Assert(await detailsVm.SaveEditingAsync(),
            "La fiche détail doit sauvegarder la valeur du LongText issue du modèle lié.");
        var recordAfterDetailsEdit = await formService.GetRecordAsync(record.Record.Id)
            ?? throw new InvalidOperationException("Le record n’a pas été relu après l’édition détail.");
        var valueAfterDetailsEdit = recordAfterDetailsEdit.Blocks.SelectMany(item => item.Values)
            .Single(value => value.FieldDefinitionId == addedLongTextField.Id);
        Assert(serializer.DeserializeTextValue(valueAfterDetailsEdit.ValueJson) == "texte long modifié avec le binding du champ",
            "La sauvegarde détail ne doit pas remplacer Value par une lecture indépendante du contrôle UI.");

        await detailsVm.LoadAsync(client.Id);
        var loadedAddedField = detailsVm.EditableDynamicBlocks.SelectMany(item => item.Fields)
            .SingleOrDefault(field => field.Id == addedField.Id);
        Assert(loadedAddedField is not null,
            $"Le champ ajouté {addedField.Id} n’est pas affiché après rechargement du template client.");

        var loadedLongTextField = detailsVm.EditableDynamicBlocks.SelectMany(item => item.Fields)
            .Single(field => field.Id == addedLongTextField.Id);
        Assert(loadedLongTextField.Value == "texte long modifié avec le binding du champ",
            "La fiche détail doit recharger la dernière valeur modifiée via Value.");
        Assert(loadedLongTextField.IsValueReadOnly &&
               !loadedLongTextField.IsLongTextEditing,
            "À l’ouverture, le LongText chargé doit exposer sa valeur dans le rendu commun en lecture seule.");
        Assert(loadedLongTextField.DisplayValue == "texte long modifié avec le binding du champ",
            "La valeur affichée du LongText doit être celle liée à son FieldDefinitionId.");

        await detailsVm.BeginEditingAsync();
        foreach (var editableBlock in detailsVm.EditableDynamicBlocks)
            await detailsVm.ToggleBlockLockAsync(editableBlock);
        Assert(loadedLongTextField.IsLongTextEditing && !loadedLongTextField.IsValueReadOnly,
            "Le LongText doit exposer l’état de rendu éditeur pendant l’édition.");
        detailsVm.EditableDynamicBlocks.SelectMany(item => item.Fields)
            .Single(field => field.Id == clientDefaultField.Id).Value = "valeur modèle modifiée";
        loadedAddedField!.Value = "valeur bloc ajouté";
        loadedLongTextField.Value = "texte long modifié depuis la fiche";
        var capturedValues = detailsRecordVm.CaptureFieldValues();
        Assert(capturedValues.ContainsKey(clientDefaultField.Id) && capturedValues.ContainsKey(addedField.Id),
            "La capture omet le champ du bloc par défaut ou le nouveau champ.");
        Assert(await detailsVm.SaveEditingAsync(), "L’enregistrement des champs des deux blocs a échoué.");
        Assert(loadedLongTextField.IsValueReadOnly && !loadedLongTextField.IsLongTextEditing,
            "Après sauvegarde, le LongText doit revenir au rendu commun en lecture seule.");

        await detailsVm.LoadAsync(client.Id);
        Assert(detailsRecordVm.RecordId == record.Record.Id &&
               detailsRecordVm.TemplateId == clientTemplateId &&
               detailsVm.EditableDynamicBlocks.SelectMany(item => item.Fields)
                   .Single(field => field.Id == addedLongTextField.Id).Value == "texte long modifié depuis la fiche",
            "Le rechargement du même ViewModel après fermeture/réouverture doit relire la valeur persistée du LongText.");

        var secondUpdateLongTextField = detailsVm.EditableDynamicBlocks.SelectMany(item => item.Fields)
            .Single(field => field.Id == addedLongTextField.Id);
        await detailsVm.BeginEditingAsync();
        foreach (var editableBlock in detailsVm.EditableDynamicBlocks)
            await detailsVm.ToggleBlockLockAsync(editableBlock);
        secondUpdateLongTextField.Value = "texte long mis à jour une seconde fois";
        Assert(await detailsVm.SaveEditingAsync(), "La seconde mise à jour SQL du LongText a échoué.");
        var afterSecondUpdate = await formService.GetRecordAsync(record.Record.Id)
            ?? throw new InvalidOperationException("Le record n’a pas été relu après la seconde mise à jour.");
        var secondUpdateValue = afterSecondUpdate.Blocks.SelectMany(item => item.Values)
            .SingleOrDefault(value => value.FieldDefinitionId == addedLongTextField.Id);
        Assert(secondUpdateValue is not null &&
               serializer.DeserializeTextValue(secondUpdateValue.ValueJson) == "texte long mis à jour une seconde fois" &&
               afterSecondUpdate.Blocks.SelectMany(item => item.Values)
                   .Count(value => value.FieldDefinitionId == addedLongTextField.Id) == 1,
            "L’UPDATE SQL doit remplacer l’unique FieldValue existante pour le même RecordId et FieldDefinitionId.");

        var savedRecord = await formService.GetRecordAsync(record.Record.Id)
            ?? throw new InvalidOperationException("Le record n’a pas été relu après sauvegarde.");
        var savedByFieldId = savedRecord.Blocks.SelectMany(item => item.Values)
            .ToDictionary(item => item.FieldDefinitionId, item => item.ValueJson);
        Assert(serializer.DeserializeTextValue(savedByFieldId[clientDefaultField.Id]) == "valeur modèle modifiée" &&
               serializer.Deserialize<CommentValue>(savedByFieldId[addedField.Id])?.Text == "valeur bloc ajouté" &&
               serializer.DeserializeTextValue(savedByFieldId[addedLongTextField.Id]) == "texte long mis à jour une seconde fois",
            "Les valeurs finales attendues (dont LongText après seconde mise à jour) ne sont pas dans les FieldValues du même record.");

        var reopenedRecordVm = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
            formService, serializer, new MapProviderStub(), automaticBackup);
        var reopenedDetailsVm = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formService, reopenedRecordVm, new MapProviderStub(), detailsPersistence);
        await reopenedDetailsVm.LoadAsync(client.Id);
        Assert(reopenedRecordVm.RecordId == record.Record.Id &&
               reopenedRecordVm.TemplateId == clientTemplateId &&
               reopenedDetailsVm.EditableDynamicBlocks.SelectMany(item => item.Fields)
                   .Single(field => field.Id == clientDefaultField.Id).Value == "valeur modèle modifiée" &&
               reopenedDetailsVm.EditableDynamicBlocks.SelectMany(item => item.Fields)
                    .Single(field => field.Id == addedField.Id).Value == "valeur bloc ajouté" &&
               reopenedDetailsVm.EditableDynamicBlocks.SelectMany(item => item.Fields)
                     .Single(field => field.Id == addedLongTextField.Id).Value == "texte long mis à jour une seconde fois" &&
               reopenedDetailsVm.EditableDynamicBlocks.SelectMany(item => item.Fields)
                    .Single(field => field.Id == addedLongTextField.Id).Label == string.Empty,
            "Le rechargement n’a pas restauré les valeurs des deux blocs depuis le même record/template.");

        await structureRecordVm.DeleteBlockAsync(addedBlock);
        await structureVm.SaveStructureAsync();
        var templateAfterDelete = await formService.GetTemplateAsync(clientTemplateId)
            ?? throw new InvalidOperationException("Le template client a disparu après suppression d’un bloc.");
        var recordAfterDelete = await formService.GetRecordAsync(record.Record.Id)
            ?? throw new InvalidOperationException("Le record client a disparu après suppression d’un bloc.");
        Assert(templateAfterDelete.Template.Id == clientTemplateId && templateAfterDelete.Blocks.Count == 1 &&
               templateAfterDelete.Blocks.Single().Fields.Single().Id == clientDefaultField.Id,
            "La suppression doit modifier uniquement le template privé du client.");
        Assert(recordAfterDelete.Record.Id == record.Record.Id &&
               recordAfterDelete.Record.TemplateId == clientTemplateId &&
               recordAfterDelete.Blocks.SelectMany(item => item.Values)
                   .All(value => value.FieldDefinitionId != addedField.Id) &&
               serializer.DeserializeTextValue(recordAfterDelete.Blocks.SelectMany(item => item.Values)
                   .Single(value => value.FieldDefinitionId == clientDefaultField.Id).ValueJson) == "valeur modèle modifiée",
            "La suppression du bloc doit retirer ses valeurs et préserver le record, son template et les autres données.");
        var reopenedAfterDeleteVm = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
            formService, serializer, new MapProviderStub(), automaticBackup);
        var reopenedAfterDeleteDetailsVm = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formService, reopenedAfterDeleteVm, new MapProviderStub(), detailsPersistence);
        await reopenedAfterDeleteDetailsVm.LoadAsync(client.Id);
        Assert(reopenedAfterDeleteVm.RecordId == record.Record.Id &&
               reopenedAfterDeleteVm.TemplateId == clientTemplateId &&
               reopenedAfterDeleteDetailsVm.EditableDynamicBlocks.Count == 1 &&
               reopenedAfterDeleteDetailsVm.EditableDynamicBlocks.Single().Fields.Single().Id == clientDefaultField.Id,
            "Après réouverture, l’affichage doit refléter la structure modifiée du template associé au même record.");
        var sourceTemplateAfterDelete = await formService.GetTemplateAsync(defaultTemplate.Template.Id)
            ?? throw new InvalidOperationException("Le template source a disparu après la suppression client.");
        Assert(sourceTemplateAfterDelete.Blocks.Single().Block.Id == defaultBlock.Id &&
               sourceTemplateAfterDelete.Blocks.Single().Fields.Single().Id == sourceDefaultField.Id,
            "La suppression d’un bloc privé ne doit pas modifier le modèle source partagé.");

        var clientDefaultBlockItem = structureRecordVm.Blocks.Single();
        await structureRecordVm.DeleteBlockAsync(clientDefaultBlockItem);
        await structureVm.SaveStructureAsync();
        var emptyClientTemplate = await formService.GetTemplateAsync(clientTemplateId)
            ?? throw new InvalidOperationException("Le template client a disparu après suppression de son dernier bloc.");
        var emptyClientRecord = await formService.GetRecordAsync(record.Record.Id)
            ?? throw new InvalidOperationException("Le record client a disparu après suppression de son dernier bloc.");
        Assert(emptyClientTemplate.Template.Id == clientTemplateId && emptyClientTemplate.Blocks.Count == 0 &&
               emptyClientRecord.Record.Id == record.Record.Id && emptyClientRecord.Record.TemplateId == clientTemplateId &&
               emptyClientRecord.Blocks.Count == 0 && emptyClientRecord.Blocks.SelectMany(item => item.Values).Count() == 0,
            "La suppression du dernier bloc doit laisser un template et un record valides, sans contenu résiduel.");

        var reopenedEmptyRecordVm = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
            formService, serializer, new MapProviderStub(), automaticBackup);
        var reopenedEmptyDetailsVm = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formService, reopenedEmptyRecordVm, new MapProviderStub(), detailsPersistence);
        await reopenedEmptyDetailsVm.LoadAsync(client.Id);
        Assert(reopenedEmptyRecordVm.RecordId == record.Record.Id &&
               reopenedEmptyRecordVm.TemplateId == clientTemplateId &&
               reopenedEmptyDetailsVm.EditableDynamicBlocks.Count == 0 &&
               !reopenedEmptyDetailsVm.HasDynamicBlocks,
            "À la réouverture, aucun bloc ne doit être affiché si le template associé n’en contient plus.");
    }
    finally
    {
        if (formService is not null)
        {
            await formService.DisposeAsync();
        }

        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }

        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static Task TestDynamicBlockFieldDeleteCascadeAsync() => WithDynamicServiceAsync(async service =>
{
    var template = await service.CreateTemplateAsync("Suppression");
    var block = await service.AddBlockAsync(template.Template.Id, "Bloc principal");
    var fieldToDelete = await service.AddFieldAsync(block.Id, "À supprimer", FieldType.ShortText);
    var retainedField = await service.AddFieldAsync(block.Id, "À garder", FieldType.ShortText);
    var record = await service.CreateRecordAsync(template.Template.Id);
    await service.SaveFieldValuesAsync(record.Record.Id, new Dictionary<Guid, string>
    {
        [fieldToDelete.Id] = "\"supprimé\"",
        [retainedField.Id] = "\"gardé\""
    });

    await service.DeleteFieldAsync(fieldToDelete.Id);
    var afterFieldDelete = await service.GetRecordAsync(record.Record.Id)
        ?? throw new InvalidOperationException("Record absent après suppression du champ.");
    Assert(afterFieldDelete.Blocks.SelectMany(item => item.Values).All(value => value.FieldDefinitionId != fieldToDelete.Id),
        "La suppression du champ a laissé une valeur orpheline.");
    Assert(ValueOf(afterFieldDelete, retainedField.Id) == "\"gardé\"", "La valeur voisine a été supprimée avec le champ.");

    await service.DeleteBlockAsync(block.Id);
    var afterBlockDelete = await service.GetRecordAsync(record.Record.Id)
        ?? throw new InvalidOperationException("Record absent après suppression du bloc.");
    Assert(afterBlockDelete.Blocks.Count == 0, "L'instance du bloc supprimé reste présente.");
    Assert(afterBlockDelete.Blocks.SelectMany(item => item.Values).All(value => value.FieldDefinitionId != retainedField.Id),
        "La suppression du bloc a laissé des valeurs orphelines.");
});

static Task TestDeleteBlockRemovesFieldValuesByIdAsync() => WithDynamicServiceAndDatabaseAsync(async (service, database) =>
{
    var template = await service.CreateTemplateAsync("Suppression de bloc");
    var blockToDelete = await service.AddBlockAsync(template.Template.Id, "À supprimer");
    var longTextField = await service.AddFieldAsync(blockToDelete.Id, "Note longue", FieldType.LongText);
    var fieldToDelete = await service.AddFieldAsync(blockToDelete.Id, "Objet supprimé", FieldType.ShortText);
    var retainedBlock = await service.AddBlockAsync(template.Template.Id, "À conserver");
    var retainedField = await service.AddFieldAsync(retainedBlock.Id, "Note conservée", FieldType.LongText);
    var record = await service.CreateRecordAsync(template.Template.Id);
    await service.SaveFieldValuesAsync(record.Record.Id, new Dictionary<Guid, string>
    {
        [longTextField.Id] = "\"texte long du bloc\"",
        [fieldToDelete.Id] = "\"objet du bloc\"",
        [retainedField.Id] = "\"texte du bloc conservé\""
    });

    await service.DeleteFieldAsync(fieldToDelete.Id);
    var afterFieldDelete = await database.ReadAsync(connection => connection.Table<FieldValue>()
        .Where(value => value.EntityRecordId == record.Record.Id)
        .ToListAsync());
    Assert(afterFieldDelete.All(value => value.FieldDefinitionId != fieldToDelete.Id) &&
           afterFieldDelete.Any(value => value.FieldDefinitionId == longTextField.Id) &&
           afterFieldDelete.Any(value => value.FieldDefinitionId == retainedField.Id),
        "La suppression d’un champ doit supprimer uniquement sa valeur associée par ID.");

    await service.DeleteBlockAsync(blockToDelete.Id);
    var remainingValues = await database.ReadAsync(connection => connection.Table<FieldValue>()
        .Where(value => value.EntityRecordId == record.Record.Id)
        .ToListAsync());
    var remainingFields = await database.ReadAsync(connection => connection.Table<FieldDefinition>().ToListAsync());
    var remainingBlocks = await database.ReadAsync(connection => connection.Table<BlockDefinition>().ToListAsync());
    Assert(remainingValues.Count == 1 && remainingValues[0].FieldDefinitionId == retainedField.Id &&
           remainingFields.All(field => field.Id != longTextField.Id && field.Id != fieldToDelete.Id) &&
           remainingFields.Any(field => field.Id == retainedField.Id) &&
           remainingBlocks.All(block => block.Id != blockToDelete.Id) &&
           remainingBlocks.Any(block => block.Id == retainedBlock.Id),
        "La suppression du bloc doit effacer ses valeurs et IDs tout en conservant ceux des autres blocs.");
});

static Task TestDynamicFormMutationsPreserveForeignWorkspaceReferencesAsync() =>
    WithDynamicServiceAndDatabaseAsync(async (service, database) =>
{
    var template = await service.CreateTemplateAsync("Isolation des modifications");
    var block = await service.AddBlockAsync(template.Template.Id, "Informations");
    var field = await service.AddFieldAsync(block.Id, "Commentaire", FieldType.Comment);
    var localRecord = await service.CreateRecordAsync(template.Template.Id);
    await service.SaveFieldValueAsync(localRecord.Record.Id, field.Id, "{\"text\":\"local\"}");

    var now = DateTime.UtcNow;
    var foreignRecord = new EntityRecord
    {
        Id = Guid.NewGuid(),
        WorkspaceId = Guid.NewGuid(),
        TemplateId = Guid.NewGuid(),
        ExternalEntityId = Guid.NewGuid(),
        EntityType = "Client",
        CreatedAt = now,
        UpdatedAt = now
    };
    var foreignInstance = new BlockInstance
    {
        Id = Guid.NewGuid(),
        EntityRecordId = foreignRecord.Id,
        BlockDefinitionId = block.Id,
        Name = block.Name,
        DisplayOrder = 0
    };
    var foreignValue = new FieldValue
    {
        Id = Guid.NewGuid(),
        EntityRecordId = foreignRecord.Id,
        FieldDefinitionId = field.Id,
        ValueJson = "{\"text\":\"foreign\"}",
        UpdatedAt = now
    };
    await database.ExecuteTransactionAsync(connection =>
    {
        connection.Insert(foreignRecord);
        connection.Insert(foreignInstance);
        connection.Insert(foreignValue);
    });

    var definition = (await service.GetTemplateAsync(template.Template.Id))!
        .Blocks.Single().Fields.Single(item => item.Id == field.Id);
    definition.FieldType = FieldType.ShortText;
    await service.UpdateFieldAsync(definition);

    var localValue = await database.ReadAsync(connection =>
        connection.Table<FieldValue>().FirstAsync(item => item.EntityRecordId == localRecord.Record.Id));
    var unchangedForeignValue = await database.ReadAsync(connection =>
        connection.FindAsync<FieldValue>(foreignValue.Id));
    Assert(localValue.ValueJson == "\"local\"", "La conversion locale du type de champ n'a pas été appliquée.");
    Assert(unchangedForeignValue?.ValueJson == foreignValue.ValueJson,
        "La conversion du champ a modifié une valeur d'un autre Workspace.");

    await AssertThrowsAsync<InvalidOperationException>(() => service.DeleteFieldAsync(field.Id));
    await AssertThrowsAsync<InvalidOperationException>(() => service.DeleteBlockAsync(block.Id));

    var remaining = await database.ReadAsync(async connection => (
        Field: await connection.FindAsync<FieldDefinition>(field.Id),
        Block: await connection.FindAsync<BlockDefinition>(block.Id),
        Instance: await connection.FindAsync<BlockInstance>(foreignInstance.Id),
        Value: await connection.FindAsync<FieldValue>(foreignValue.Id)));
    Assert(remaining.Field is not null && remaining.Block is not null &&
           remaining.Instance is not null && remaining.Value?.ValueJson == foreignValue.ValueJson,
        "Une suppression refusée doit préserver l'ensemble des données étrangères.");
});

static Task TestClientStarterTemplateAddressAndDeleteAsync() => WithDynamicServiceAsync(async service =>
{
    var clientId = Guid.NewGuid();
    var starterTemplate = await service.EnsureClientTemplateAsync(clientId, Guid.Empty);
    var record = await service.GetRecordForExternalEntityAsync(clientId)
        ?? throw new InvalidOperationException("Le record du nouveau contact n’a pas été créé.");

    Assert(starterTemplate.Template.OwnerEntityId == clientId &&
           !starterTemplate.Template.IsReusable &&
           record.Record.TemplateId == starterTemplate.Template.Id,
        "La structure de départ doit être privée au contact et référencée par son record.");

    var contactBlock = starterTemplate.Blocks.Single(block => block.Block.Name == "Coordonnées");
    var addressBlock = starterTemplate.Blocks.Single(block => block.Block.Name == "Adresse");
    var commentsBlock = starterTemplate.Blocks.Single(block => block.Block.Name == "Commentaires");
    var documentsBlock = starterTemplate.Blocks.Single(block => block.Block.Name == "Documents");
    Assert(contactBlock.Fields.Select(field => field.Label).SequenceEqual(["Téléphone", "E-mail"]) &&
           addressBlock.Fields.Single(field => field.FieldType == FieldType.Address).Label == "Adresse" &&
           commentsBlock.Fields.Select(field => field.Label).SequenceEqual(["Commentaire"]) &&
           commentsBlock.Fields[0].FieldType == FieldType.Comment &&
           documentsBlock.Fields.Select(field => field.Label).SequenceEqual(["Document"]) &&
           documentsBlock.Fields[0].FieldType == FieldType.Document &&
           starterTemplate.StandaloneFields.Count == 0,
        "Le template de départ doit séparer Coordonnées, Adresse, Commentaires et Documents, sans champ autonome.");

    var contactPage = starterTemplate.Pages.Single(page => page.DisplayOrder == 0);
    var historyPage = starterTemplate.Pages.Single(page => page.DisplayOrder == 1);
    Assert(contactPage.Title == "Contact" &&
           contactPage.Items.Count == 5 &&
           contactPage.Items[0].Type == "Block" && contactPage.Items[0].BlockId == contactBlock.Block.Id &&
           contactPage.Items[1].Type == "Block" && contactPage.Items[1].BlockId == addressBlock.Block.Id &&
           contactPage.Items[2].Type == "List" && contactPage.Items[2].ObjectKey == "agenda-widget" &&
           contactPage.Items[3].Type == "Block" && contactPage.Items[3].BlockId == commentsBlock.Block.Id &&
           contactPage.Items[4].Type == "Block" && contactPage.Items[4].BlockId == documentsBlock.Block.Id &&
           historyPage.Title == "Historique agenda" &&
           historyPage.Items.Count == 1 &&
           historyPage.Items[0].Type == "List" && historyPage.Items[0].ObjectKey == "agenda" &&
           !starterTemplate.Blocks.SelectMany(block => block.Fields)
               .Concat(starterTemplate.StandaloneFields)
               .Any(field => field.FieldType is FieldType.Meetings or FieldType.AgendaHistory),
        "Agenda doit être une Liste sur la page Contact et Historique agenda une Liste sur la page 2, jamais des champs.");

    var catalogAfterStarter = await service.GetTemplatesAsync();
    Assert(catalogAfterStarter.Count == 1 && catalogAfterStarter[0].Template.IsSystem,
        "Seul le modèle système doit apparaître avant publication explicite d’un modèle privé.");

    var savedTemplate = await service.SaveClientTemplateAsync(starterTemplate.Template.Id, "Contact standard réutilisable");
    Assert(savedTemplate.Template.IsReusable && savedTemplate.Template.OwnerEntityId is null &&
           savedTemplate.Blocks.Count == 4 &&
           savedTemplate.Pages.Count == 2 &&
           savedTemplate.Pages[0].Items.Any(item => item.Type == "List" && item.ObjectKey == "agenda-widget") &&
           savedTemplate.Pages[1].Items.Any(item => item.Type == "List" && item.ObjectKey == "agenda") &&
           (await service.GetTemplatesAsync()).Any(item => item.Template.Id == savedTemplate.Template.Id),
        "La publication d’un modèle doit conserver les deux listes Agenda et Historique agenda.");

    await service.DeleteBlockAsync(addressBlock.Block.Id);
    var afterDelete = await service.GetRecordForExternalEntityAsync(clientId)
        ?? throw new InvalidOperationException("Le record a disparu après suppression de son bloc Adresse.");
    var privateTemplateAfterDelete = await service.GetTemplateAsync(starterTemplate.Template.Id)
        ?? throw new InvalidOperationException("Le template privé a disparu après suppression de son bloc.");
    Assert(afterDelete.Record.Id == record.Record.Id &&
           afterDelete.Record.TemplateId == starterTemplate.Template.Id &&
           afterDelete.Blocks.Count == 3 && privateTemplateAfterDelete.Blocks.Count == 3 &&
           privateTemplateAfterDelete.Blocks.All(block => block.Block.Name != "Adresse"),
        "La suppression du bloc Adresse doit mettre à jour uniquement le template privé du contact.");
    Assert((await service.GetTemplateAsync(savedTemplate.Template.Id))?.Blocks.Count == 4,
        "La suppression d’un bloc du contact ne doit pas affecter la copie publiée.");
});

static async Task TestCompleteBackupFailureCleansTempAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    CompleteBackupService? service = null;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        var databasePath = Path.Combine(root, "ultimate-manager.db3");
        var workspaceId = Guid.NewGuid();
        using (var seed = new SQLite.SQLiteConnection(databasePath))
        {
            seed.CreateTable<Workspace>();
            seed.CreateTable<Client>();
            seed.CreateTable<EntityTemplate>();
            seed.CreateTable<BlockDefinition>();
            seed.CreateTable<FieldDefinition>();
            seed.CreateTable<EntityRecord>();
            seed.CreateTable<BlockInstance>();
            seed.CreateTable<FieldValue>();
            var now = DateTime.UtcNow;
            seed.Insert(new Workspace { Id = workspaceId, Name = "Backup incomplet", CreatedAt = now });
            var client = CreateClient("Sans", "Pièce jointe");
            client.WorkspaceId = workspaceId;
            var template = new EntityTemplate { Id = Guid.NewGuid(), WorkspaceId = workspaceId, Name = "Docs", CreatedAt = now, UpdatedAt = now };
            var block = new BlockDefinition { Id = Guid.NewGuid(), TemplateId = template.Id, Name = "Documents" };
            var field = new FieldDefinition { Id = Guid.NewGuid(), BlockDefinitionId = block.Id, Label = "Fichier", FieldType = FieldType.Document };
            var record = new EntityRecord { Id = Guid.NewGuid(), WorkspaceId = workspaceId, TemplateId = template.Id, ExternalEntityId = client.Id, CreatedAt = now, UpdatedAt = now };
            seed.Insert(client);
            seed.Insert(template);
            seed.Insert(block);
            seed.Insert(field);
            seed.Insert(record);
            seed.Insert(new FieldValue
            {
                Id = Guid.NewGuid(), EntityRecordId = record.Id, FieldDefinitionId = field.Id,
                ValueJson = new DynamicFieldValueSerializer().Serialize(new DocumentValue { FileName = "outside.pdf", FilePath = Path.Combine(root, "outside.pdf") }),
                UpdatedAt = now
            });
        }

        coordinator = CreateTestCoordinator(root);
        service = new CompleteBackupService(
            new UltimateManager.Infrastructure.Persistence.SqliteCompleteBackupSnapshotRepository(coordinator, new WorkspaceContextStub(workspaceId)),
            new ClientBackupStub(),
            new DynamicFieldValueSerializer());
        var previousBackup = new byte[] { 0x55, 0x4D, 0x2D, 0x4F, 0x4B };
        File.WriteAllBytes(service.BackupFilePath, previousBackup);
        File.WriteAllBytes(Path.Combine(root, "outside.pdf"), new byte[] { 0x25, 0x50, 0x44, 0x46 });
        await AssertThrowsAsync<InvalidDataException>(() => service.CreateAsync());
        Assert(!File.Exists(service.BackupFilePath + ".tmp"), "Un échec de backup a laissé un ZIP temporaire.");
        Assert(File.Exists(service.BackupFilePath) &&
               File.ReadAllBytes(service.BackupFilePath).SequenceEqual(previousBackup),
            "Un backup incomplet ne doit jamais remplacer le dernier fichier de sauvegarde publié.");
    }
    finally
    {
        if (service is not null) await service.DisposeAsync();
        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }

        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestDynamicRecordLoadLatestRequestWinsAsync()
{
    var firstTemplate = CreateDraftTemplate("Ancien contact", ("Nom", FieldType.ShortText));
    var secondTemplate = CreateDraftTemplate("Contact actuel", ("Email", FieldType.Email));
    var firstRecord = new EntityRecordModel
    {
        Record = new EntityRecord
        {
            Id = Guid.NewGuid(),
            TemplateId = firstTemplate.Template.Id,
            ExternalEntityId = Guid.NewGuid(),
            EntityType = "Client"
        }
    };
    var secondRecord = new EntityRecordModel
    {
        Record = new EntityRecord
        {
            Id = Guid.NewGuid(),
            TemplateId = secondTemplate.Template.Id,
            ExternalEntityId = Guid.NewGuid(),
            EntityType = "Client"
        }
    };

    var firstTemplateRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var service = new DynamicFormServiceStub
    {
        TemplateResolver = async (templateId, _) =>
        {
            if (templateId == firstTemplate.Template.Id)
            {
                firstTemplateRequested.SetResult();
                // Simulate an underlying service that completes despite cancellation.
                await Task.Delay(100);
                return firstTemplate;
            }

            await Task.Delay(5);
            return secondTemplate;
        }
    };
    var viewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
        service,
        new DynamicFieldValueSerializer(),
        new MapProviderStub(),
        new AutomaticBackupStub());

    var firstLoad = viewModel.LoadAsync(firstRecord);
    await firstTemplateRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
    var secondLoad = viewModel.LoadAsync(secondRecord);
    await secondLoad.WaitAsync(TimeSpan.FromSeconds(5));
    await firstLoad.WaitAsync(TimeSpan.FromSeconds(5));

    Assert(viewModel.RecordId == secondRecord.Record.Id,
        "Un chargement ancien qui termine après le plus récent ne doit pas remplacer l'identifiant de la fiche affichée.");
    Assert(viewModel.TemplateName == secondTemplate.Template.Name,
        "Un chargement ancien ne doit pas remplacer le modèle du contact actuellement affiché.");
    Assert(viewModel.Blocks.SelectMany(block => block.Fields).Single().Label == "Email",
        "Les collections de champs doivent provenir uniquement du dernier chargement demandé.");
}

static async Task TestClientDetailsLoadLatestRequestWinsAsync()
{
    var firstClient = new Client { Id = Guid.NewGuid(), Identity = "Ancien contact" };
    var secondClient = new Client { Id = Guid.NewGuid(), Identity = "Contact actuel" };
    var firstRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var clientService = new ClientServiceStub
    {
        ClientResolver = async (id, _) =>
        {
            if (id == firstClient.Id)
            {
                firstRequested.SetResult();
                // Simulate a repository call that completes even after its token is cancelled.
                await Task.Delay(100);
                return firstClient;
            }

            await Task.Delay(5);
            return secondClient;
        }
    };
    var formService = new DynamicFormServiceStub();
    var mapProvider = new MapProviderStub();
    var dynamicRecordViewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
        formService,
        new DynamicFieldValueSerializer(),
        mapProvider,
        new AutomaticBackupStub());
    var persistence = new NoopClientDetailsPersistenceService();
    var viewModel = new UltimateManager.ViewModels.ClientDetailsViewModel(
        clientService,
        formService,
        dynamicRecordViewModel,
        mapProvider,
        persistence);

    var firstLoad = viewModel.LoadAsync(firstClient.Id);
    await firstRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
    var secondLoad = viewModel.LoadAsync(secondClient.Id);
    await secondLoad.WaitAsync(TimeSpan.FromSeconds(5));
    await firstLoad.WaitAsync(TimeSpan.FromSeconds(5));

    Assert(viewModel.CurrentClient?.Id == secondClient.Id,
        "Un ancien chargement de détail ne doit pas remplacer le contact demandé le plus récemment.");
    Assert(viewModel.Identity == secondClient.Identity,
        "Les champs d’identité affichés doivent provenir du dernier contact demandé.");
    Assert(!viewModel.IsLoading,
        "Le chargement remplacé ne doit pas réactiver IsLoading après la fin du chargement courant.");

    await viewModel.BeginEditingAsync();
    Assert(!viewModel.RefreshPendingChangesState(),
        "Ouvrir une session d’édition sans toucher aux valeurs ne doit pas créer de modifications.");
    viewModel.EndEditingWithoutChanges();
    Assert(!viewModel.IsEditing && !viewModel.HasPendingChanges,
        "Une session propre doit se fermer sans confirmation ni état de modification en attente.");
    Assert(persistence.SaveCallCount == 0,
        "Fermer une session propre ne doit déclencher aucune écriture SQLite.");
}

static TemplateDefinition CreateDraftTemplate(string name, params (string Label, FieldType Type)[] fields)
{
    var block = new BlockDefinition { Id = Guid.NewGuid(), Name = "Informations", DisplayOrder = 0 };
    return new TemplateDefinition
    {
        Template = new EntityTemplate { Id = Guid.NewGuid(), Name = name, EntityType = "Client" },
        Blocks =
        [
            new BlockDefinitionModel
            {
                Block = block,
                Fields = fields.Select((field, index) => new FieldDefinition
                {
                    Id = Guid.NewGuid(),
                    BlockDefinitionId = block.Id,
                    Label = field.Label,
                    FieldType = field.Type,
                    DisplayOrder = index
                }).ToList()
            }
        ]
    };
}

static async Task TestWorkspaceIsolationAndClientCascadeAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteClientDynamicFormService? dynamicA = null;
    SqliteClientDynamicFormService? dynamicB = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        var workspaceA = new WorkspaceContextStub(Guid.NewGuid());
        var workspaceB = new WorkspaceContextStub(Guid.NewGuid());
        var backupA = new ClientBackupStub();
        var backupB = new ClientBackupStub();
        var clientsA = CreateClientService(coordinator, workspaceA, backupA);
        var clientsB = CreateClientService(coordinator, workspaceB, backupB);
        dynamicA = CreateClientDynamicFormService(coordinator, workspaceA);
        dynamicB = CreateClientDynamicFormService(coordinator, workspaceB);

        var source = await dynamicA.CreateTemplateAsync("Source partagé");
        var sharedBlock = await dynamicA.AddBlockAsync(source.Template.Id, "Données");
        var sharedField = await dynamicA.AddFieldAsync(sharedBlock.Id, "Valeur", FieldType.ShortText);
        var clientA = CreateClient("Client", "Alpha");
        var clientB = CreateClient("Client", "Beta");
        await clientsA.CreateAsync(clientA);
        await clientsA.CreateAsync(clientB);
        var privateA = await dynamicA.EnsureClientTemplateAsync(clientA.Id, source.Template.Id);
        var privateB = await dynamicA.EnsureClientTemplateAsync(clientB.Id, source.Template.Id);
        var recordA = await dynamicA.GetRecordForExternalEntityAsync(clientA.Id)
            ?? throw new InvalidOperationException("Record A manquant.");
        var recordB = await dynamicA.GetRecordForExternalEntityAsync(clientB.Id)
            ?? throw new InvalidOperationException("Record B manquant.");
        var fieldA = privateA.Blocks.SelectMany(block => block.Fields).Single().Id;
        var fieldB = privateB.Blocks.SelectMany(block => block.Fields).Single().Id;
        var standaloneField = await dynamicA.AddStandaloneFieldAsync(
            privateA.Template.Id, privateA.Pages.Single().Id, "Note autonome", FieldType.ShortText);
        await dynamicA.SaveFieldValueAsync(recordA.Record.Id, standaloneField.Id, "\"Valeur autonome\"");
        await dynamicA.SaveFieldValueAsync(recordA.Record.Id, fieldA, "\"A\"");
        await dynamicA.SaveFieldValueAsync(recordB.Record.Id, fieldB, "\"B\"");

        Assert((await clientsA.GetAllAsync()).Count == 2, "Workspace A ne voit pas ses clients.");
        Assert((await clientsB.GetAllAsync()).Count == 0, "Workspace B voit des clients de Workspace A.");
        Assert(await clientsB.GetByIdAsync(clientA.Id) is null, "GetById expose un client d'un autre Workspace.");
        Assert((await clientsB.SearchAsync("Alpha")).Count == 0, "La recherche expose un client d'un autre Workspace.");
        clientA.City = "Modification interdite";
        await AssertThrowsAsync<InvalidOperationException>(() => clientsB.UpdateAsync(clientA));
        await clientsB.DeleteAsync(clientA.Id);
        Assert(await clientsA.GetByIdAsync(clientA.Id) is not null, "Une suppression inter-Workspace a supprimé le client.");

        await clientsA.DeleteAsync(clientA.Id);
        Assert(await clientsA.GetByIdAsync(clientA.Id) is null, "Le client supprimé reste présent.");
        Assert(await dynamicA.GetRecordAsync(recordA.Record.Id) is null, "Le record du client supprimé reste présent.");
        Assert(await dynamicA.GetRecordAsync(recordB.Record.Id) is not null, "Le record de l'autre client a été supprimé.");
        using (var raw = new SQLite.SQLiteConnection(Path.Combine(root, "ultimate-manager.db3")))
        {
            var orphanedStandaloneFields = raw.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM FieldDefinitions WHERE TemplateId = ?", privateA.Template.Id);
            Assert(orphanedStandaloneFields == 0,
                "La suppression du contact a laissé des champs autonomes orphelins dans son template privé.");
        }
        Assert(await dynamicA.GetTemplateAsync(source.Template.Id) is not null, "Le template source partagé a été supprimé.");
        Assert(await dynamicA.GetTemplateAsync(privateB.Template.Id) is not null, "Le template privé du second client a été supprimé.");
        var retained = await dynamicA.GetRecordAsync(recordB.Record.Id)
            ?? throw new InvalidOperationException("Le record du second client a disparu.");
        Assert(retained.Blocks.SelectMany(block => block.Values).Single(value => value.FieldDefinitionId == fieldB).ValueJson == "\"B\"",
            "La valeur dynamique du second client a été modifiée.");

        var workspaceBClient = CreateClient("Autre", "Espace");
        await clientsB.CreateAsync(workspaceBClient);
        Assert((await clientsB.GetAllAsync()).Select(client => client.Id).SequenceEqual([workspaceBClient.Id]),
            "Workspace B ne voit pas uniquement son propre client.");
        Assert(backupA.LastClients.All(client => client.WorkspaceId == workspaceA.WorkspaceId), "Le backup client A contient un autre Workspace.");
        Assert(backupB.LastClients.All(client => client.WorkspaceId == workspaceB.WorkspaceId), "Le backup client B contient un autre Workspace.");
    }
    finally
    {
        if (dynamicA is not null) await dynamicA.DisposeAsync();
        if (dynamicB is not null) await dynamicB.DisposeAsync();
        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }

        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestLegacyClientSchemaMigrationIdempotentAsync()
{
    var root = CreateTemporaryDirectory();
    var path = Path.Combine(root, "legacy-clients.db3");
    var workspaceId = Guid.NewGuid();
    var legacyClient = CreateClient("Client historique", "Conservé");
    try
    {
        using (var legacyConnection = new SQLite.SQLiteConnection(path))
        {
            legacyConnection.CreateTable<LegacyClient>();
            legacyConnection.Insert(new LegacyClient
            {
                Id = legacyClient.Id,
                FirstName = legacyClient.FirstName,
                LastName = legacyClient.LastName,
                PhoneNumber = legacyClient.PhoneNumber,
                Email = legacyClient.Email,
                Address = legacyClient.Address,
                PostalCode = legacyClient.PostalCode,
                City = legacyClient.City,
                Country = legacyClient.Country,
                Latitude = legacyClient.Latitude,
                Longitude = legacyClient.Longitude,
                Comment = legacyClient.Comment,
                CreatedAt = legacyClient.CreatedAt,
                UpdatedAt = legacyClient.UpdatedAt
            });
        }

        var coordinator = new SQLiteDatabaseCoordinator(path);
        TestCoordinatorRegistry.Add(coordinator);
        var backup = new ClientBackupStub();
        var service = CreateClientService(coordinator, new WorkspaceContextStub(workspaceId), backup);
        var migrated = await service.GetByIdAsync(legacyClient.Id);
        Assert(migrated?.LastName == legacyClient.LastName && migrated.WorkspaceId == workspaceId,
            "La migration n'a pas conservé les données historiques ou affecté le Workspace courant.");
        await service.GetAllAsync();
        var columns = await coordinator.ReadAsync(connection => connection.GetTableInfoAsync("Clients"));
        Assert(columns.Any(column => column.Name == nameof(Client.WorkspaceId)), "La colonne WorkspaceId n'a pas été ajoutée.");
        var stored = await coordinator.ReadAsync(connection => connection.FindAsync<Client>(legacyClient.Id));
        Assert(stored?.WorkspaceId == workspaceId, "Le rattachement historique n'a pas persisté.");

        var secondCoordinator = new SQLiteDatabaseCoordinator(path);
        TestCoordinatorRegistry.Add(secondCoordinator);
        var secondService = CreateClientService(secondCoordinator, new WorkspaceContextStub(workspaceId), new ClientBackupStub());
        var reloaded = await secondService.GetByIdAsync(legacyClient.Id);
        Assert(reloaded?.WorkspaceId == workspaceId, "La migration répétée n'a pas conservé le Workspace.");
        await secondCoordinator.DisposeAsync();
        TestCoordinatorRegistry.Remove(secondCoordinator);
        await coordinator.DisposeAsync();
        TestCoordinatorRegistry.Remove(coordinator);
    }
    finally
    {
        await TestCoordinatorRegistry.DisposeAllAsync();
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestLegacyTemplateOwnerMigratesToGenericReferenceAsync()
{
    var root = CreateTemporaryDirectory();
    var path = Path.Combine(root, "ultimate-manager.db3");
    var workspaceId = Guid.NewGuid();
    var clientId = Guid.NewGuid();
    var templateId = Guid.NewGuid();
    var now = DateTime.UtcNow;
    try
    {
        using (var legacy = new SQLite.SQLiteConnection(path))
        {
            legacy.Execute(
                "CREATE TABLE EntityTemplates (" +
                "Id TEXT NOT NULL PRIMARY KEY, WorkspaceId TEXT NOT NULL, OwnerClientId TEXT NULL, " +
                "IsReusable INTEGER NOT NULL DEFAULT 1, IsSystem INTEGER NOT NULL DEFAULT 0, " +
                "Name TEXT NOT NULL, EntityType TEXT NOT NULL, CreatedAt TEXT NOT NULL, UpdatedAt TEXT NOT NULL)");
            legacy.Execute(
                "INSERT INTO EntityTemplates (Id, WorkspaceId, OwnerClientId, IsReusable, IsSystem, Name, EntityType, CreatedAt, UpdatedAt) " +
                "VALUES (?, ?, ?, 0, 0, ?, 'Client', ?, ?)",
                templateId.ToString(), workspaceId.ToString(), clientId.ToString(),
                $"Fiche de {clientId:N}", now.ToString("O"), now.ToString("O"));
        }

        var coordinator = CreateTestCoordinator(root);
        var service = CreateGenericDynamicFormService(coordinator, new WorkspaceContextStub(workspaceId));
        try
        {
            _ = await service.GetTemplatesAsync();
            var migrated = await coordinator.ReadAsync(connection => connection.FindAsync<EntityTemplate>(templateId));
            Assert(migrated is not null, "Le template historique a disparu pendant la migration.");
            Assert(migrated!.OwnerEntityId == clientId && migrated.OwnerEntityType == "Client",
                "L'ancien OwnerClientId n'a pas été migré vers la référence générique.");
            var columns = await coordinator.ReadAsync(connection => connection.GetTableInfoAsync("EntityTemplates"));
            Assert(columns.Any(column => column.Name == "OwnerClientId"),
                "La colonne historique doit être conservée pendant la transition.");
            Assert(columns.Any(column => column.Name == nameof(EntityTemplate.OwnerEntityId)) &&
                   columns.Any(column => column.Name == nameof(EntityTemplate.OwnerEntityType)),
                "Les nouvelles colonnes génériques ne sont pas présentes.");

            await service.GetTemplatesAsync();
            var migratedAgain = await coordinator.ReadAsync(connection => connection.FindAsync<EntityTemplate>(templateId));
            Assert(migratedAgain?.OwnerEntityId == clientId && migratedAgain.OwnerEntityType == "Client",
                "La migration répétée a altéré la référence du propriétaire.");
        }
        finally
        {
            await service.DisposeAsync();
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }
    }
    finally
    {
        await TestCoordinatorRegistry.DisposeAllAsync();
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestCompleteBackupWorkspaceScopeAndTempCleanupAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    CompleteBackupService? service = null;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        var databasePath = Path.Combine(root, "ultimate-manager.db3");
        var activeWorkspaceId = Guid.NewGuid();
        var otherWorkspaceId = Guid.NewGuid();
        using (var seed = new SQLite.SQLiteConnection(databasePath))
        {
            foreach (var table in new Action[]
                 {
                     () => seed.CreateTable<Client>(), () => seed.CreateTable<Workspace>(),
                     () => seed.CreateTable<EntityTemplate>(), () => seed.CreateTable<BlockDefinition>(),
                     () => seed.CreateTable<FieldDefinition>(), () => seed.CreateTable<EntityRecord>(),
                     () => seed.CreateTable<BlockInstance>(), () => seed.CreateTable<FieldValue>(),
                     () => seed.CreateTable<LegacyMeetingSeedRow>()
                 })
            {
                table();
            }

            var now = DateTime.UtcNow;
            seed.Insert(new Workspace { Id = activeWorkspaceId, Name = "Actif", CreatedAt = now });
            seed.Insert(new Workspace { Id = otherWorkspaceId, Name = "Autre", CreatedAt = now });
            InsertBackupWorkspaceData(seed, activeWorkspaceId, "A");
            InsertBackupWorkspaceData(seed, otherWorkspaceId, "B");
        }

        coordinator = CreateTestCoordinator(root);
        service = new CompleteBackupService(
            new UltimateManager.Infrastructure.Persistence.SqliteCompleteBackupSnapshotRepository(coordinator, new WorkspaceContextStub(activeWorkspaceId)),
            new ClientBackupStub(),
            new DynamicFieldValueSerializer());
        await service.CreateAsync();

        Assert(File.Exists(service.BackupFilePath), "L'archive ZIP n'a pas été créée.");
        Assert(!File.Exists(service.BackupFilePath + ".tmp"), "Le fichier temporaire n'a pas été déplacé/nettoyé.");
        using var archive = ZipFile.OpenRead(service.BackupFilePath);
        var clients = await ReadJsonEntryAsync<List<Client>>(archive, "clients.json");
        var records = await ReadJsonEntryAsync<List<BackupArchiveEntityRecord>>(archive, "records.json");
        var templates = await ReadJsonEntryAsync<List<BackupArchiveEntityTemplate>>(archive, "templates.json");
        var meetings = await ReadJsonEntryAsync<List<Meeting>>(archive, "meetings.json");
        var workspace = await ReadJsonEntryAsync<BackupArchiveWorkspace>(archive, "workspace.json");
        var blocks = await ReadJsonEntryAsync<List<BackupArchiveBlockDefinition>>(archive, "blocks.json");
        var fields = await ReadJsonEntryAsync<List<BackupArchiveFieldDefinition>>(archive, "fields.json");
        var recordBlocks = await ReadJsonEntryAsync<List<BackupArchiveBlockInstance>>(archive, "record-blocks.json");
        var values = await ReadJsonEntryAsync<List<BackupArchiveFieldValue>>(archive, "values.json");
        var blockTemplates = await ReadJsonEntryAsync<List<BackupArchiveBlockTemplate>>(archive, "block-templates.json");
        var blockTemplateFields = await ReadJsonEntryAsync<List<BackupArchiveBlockTemplateField>>(archive, "block-template-fields.json");
        Assert(workspace.Id == activeWorkspaceId && workspace.Name == "Actif",
            "Le DTO d'archive workspace ne respecte pas le contrat JSON historique.");
        Assert(blocks.Count == 1 && blocks[0].Name == "Données",
            "Le DTO d'archive block ne respecte pas le contrat JSON historique.");
        Assert(fields.Count == 1 && fields[0].FieldType == (int)FieldType.ShortText,
            "Le type de champ doit rester un entier compatible avec le format d'archive historique.");
        Assert(fields[0].SourceFieldDefinitionId == Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            "Le backup doit conserver l'identité canonique SourceFieldDefinitionId des champs.");
        Assert(recordBlocks.Count == 1 && recordBlocks[0].Name == "Données" &&
               values.Count == 1 && values[0].ValueJson == "\"A\"" &&
               blockTemplates.Count == 0 && blockTemplateFields.Count == 0,
            "Les sections de valeurs et blocs d’enregistrement doivent conserver leurs données, et les sections de modèles de blocs vides doivent rester désérialisables.");
        Assert(clients.Count == 1 && clients[0].FirstName == "A" && clients[0].TagsJson == "{legacy malformed",
            $"Le backup complet inclut les clients d'un Workspace étranger. Count={clients.Count}; items={string.Join(';', clients.Select(client => $"{client.FirstName}:{client.WorkspaceId}"))}; expectedWorkspace={activeWorkspaceId}.");
        Assert(records.Count == 1 && records[0].WorkspaceId == activeWorkspaceId, "Le backup complet inclut les records d'un Workspace étranger.");
        Assert(templates.All(template => template.WorkspaceId == activeWorkspaceId), "Le backup complet inclut les templates d'un Workspace étranger.");
        Assert(meetings.Count == 1 && meetings[0].WorkspaceId == activeWorkspaceId,
            "Le backup complet doit inclure les rendez-vous du Workspace actif uniquement.");
    }
    finally
    {
        if (service is not null) await service.DisposeAsync();
        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }

        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}


static Task TestDynamicRecordEditingSessionSnapshotIsDeterministic()
{
    var firstId = Guid.NewGuid();
    var secondId = Guid.NewGuid();
    var fields = new[]
    {
        new DynamicRecordEditingField(firstId, false, "value-1"),
        new DynamicRecordEditingField(secondId, true, string.Empty)
    };

    var fullSession = DynamicRecordEditingSessionOperations.Create(fields);
    Assert(fullSession.InitialValues.Count == 2 &&
           fullSession.InitialValues[firstId] == "value-1" &&
           fullSession.EditableFieldIds.SetEquals([firstId, secondId]),
        "Une édition complète doit capturer toutes les valeurs et rendre tous les champs éditables.");

    var singleSession = DynamicRecordEditingSessionOperations.Create(fields, secondId);
    Assert(singleSession.InitialValues.Count == 2 &&
           singleSession.EditableFieldIds.SetEquals([secondId]),
        "Une édition ciblée doit conserver le snapshot complet tout en n'ouvrant que le champ sélectionné.");

    var rejectedMissingSelection = false;
    try
    {
        DynamicRecordEditingSessionOperations.Create(fields, Guid.NewGuid());
    }
    catch (InvalidOperationException)
    {
        rejectedMissingSelection = true;
    }
    Assert(rejectedMissingSelection, "Une sélection hors session doit être rejetée.");

    var rejectedDuplicateIds = false;
    try
    {
        DynamicRecordEditingSessionOperations.Create([fields[0], fields[0]]);
    }
    catch (ArgumentException)
    {
        rejectedDuplicateIds = true;
    }
    Assert(rejectedDuplicateIds, "Un snapshot ne doit jamais masquer des identifiants de champ dupliqués.");

    return Task.CompletedTask;
}

static async Task TestBackupArchiveRejectsUnreferencedAttachmentsAsync()
{
    var workspaceId = Guid.NewGuid();
    using var stream = new MemoryStream();
    using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
    {
        var templateId = Guid.NewGuid();
        var recordId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var clientId = Guid.NewGuid();
        WriteArchiveJson(archive, "manifest.json", new { formatVersion = 3, workspaceId });
        WriteArchiveJson(archive, "workspace.json", new { id = workspaceId, defaultTemplateId = templateId });
        WriteArchiveJson(archive, "meetings.json", Array.Empty<object>());
        WriteArchiveJson(archive, "whatsapp-groups.json", Array.Empty<object>());
        WriteArchiveJson(archive, "contact-whatsapp-groups.json", Array.Empty<object>());
        WriteArchiveJson(archive, "clients.json", new object[] { new { id = clientId, workspaceId } });
        WriteArchiveJson(archive, "templates.json", new object[] { new { id = templateId, workspaceId, entityType = "Client" } });
        WriteArchiveJson(archive, "blocks.json", Array.Empty<object>());
        WriteArchiveJson(archive, "block-templates.json", Array.Empty<object>());
        WriteArchiveJson(archive, "block-template-fields.json", Array.Empty<object>());
        WriteArchiveJson(archive, "fields.json", new object[] { new { id = fieldId, templateId, blockDefinitionId = (Guid?)null, fieldType = 0 } });
        WriteArchiveJson(archive, "records.json", new object[] { new { id = recordId, workspaceId, templateId, entityType = "Client", externalEntityId = clientId } });
        WriteArchiveJson(archive, "record-blocks.json", Array.Empty<object>());
        WriteArchiveJson(archive, "values.json", new object[] { new { id = Guid.NewGuid(), entityRecordId = recordId, fieldDefinitionId = fieldId, valueJson = "\"ordinary text\"" } });
        var orphan = archive.CreateEntry("attachments/orphan.pdf");
        await using var target = orphan.Open();
        await target.WriteAsync(new byte[] { 0x25, 0x50, 0x44, 0x46 });
    }

    stream.Position = 0;
    using var readArchive = new ZipArchive(stream, ZipArchiveMode.Read, true);
    var failure = await CaptureExceptionAsync(() =>
    {
        BackupArchiveValidator.Validate(readArchive, workspaceId);
        return Task.CompletedTask;
    });
    Assert(failure is InvalidDataException,
        "Une archive ne doit pas transporter de pièces jointes qui ne sont référencées par aucune valeur.");
}

static async Task TestCompleteBackupArchiveValidationAsync()
{
    static void AddPayload(ZipArchive archive, Guid workspaceId, bool mismatchedManifest = false, string? serializedValue = null, bool includeAttachment = false, bool orphanRecord = false, bool malformedValue = false, bool orphanDefaultTemplate = false, bool duplicateMeetingIds = false, bool orphanClientReference = false, int fieldType = 0, bool malformedBlockReference = false, bool malformedDefaultTemplate = false, string templateEntityType = "Client", string recordEntityType = "Client")
    {
        var templateId = Guid.NewGuid();
        var recordId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var clientId = Guid.NewGuid();
        WriteArchiveJson(archive, "manifest.json", new { formatVersion = 3, workspaceId = mismatchedManifest ? Guid.NewGuid() : workspaceId });
        WriteArchiveJson(archive, "workspace.json", new { id = workspaceId, defaultTemplateId = malformedDefaultTemplate ? (object)"not-a-guid" : orphanDefaultTemplate ? Guid.NewGuid() : templateId });
        var meetingId = Guid.NewGuid();
        WriteArchiveJson(archive, "meetings.json", duplicateMeetingIds
            ? new object[] { new { id = meetingId, workspaceId }, new { id = meetingId, workspaceId } }
            : Array.Empty<object>());
        WriteArchiveJson(archive, "whatsapp-groups.json", Array.Empty<object>());
        WriteArchiveJson(archive, "contact-whatsapp-groups.json", Array.Empty<object>());
        WriteArchiveJson(archive, "clients.json", new object[] { new { id = clientId, workspaceId } });
        WriteArchiveJson(archive, "templates.json", new object[] { new { id = templateId, workspaceId, entityType = templateEntityType } });
        WriteArchiveJson(archive, "blocks.json", Array.Empty<object>());
        WriteArchiveJson(archive, "block-templates.json", Array.Empty<object>());
        WriteArchiveJson(archive, "block-template-fields.json", Array.Empty<object>());
        WriteArchiveJson(archive, "fields.json", new object[] { new { id = fieldId, templateId, blockDefinitionId = malformedBlockReference ? (object)"not-a-guid" : (Guid?)null, fieldType = includeAttachment || malformedValue ? 12 : fieldType } });
        WriteArchiveJson(archive, "records.json", new object[]
        {
            new { id = recordId, workspaceId, templateId = orphanRecord ? Guid.NewGuid() : templateId,
                entityType = recordEntityType, externalEntityId = orphanClientReference ? Guid.NewGuid() : clientId }
        });
        WriteArchiveJson(archive, "record-blocks.json", Array.Empty<object>());
        object[] exportedValues = malformedValue
            ? [new { id = Guid.NewGuid(), entityRecordId = recordId, fieldDefinitionId = fieldId, unexpected = "missing valueJson" }]
            : [new { id = Guid.NewGuid(), entityRecordId = recordId, fieldDefinitionId = fieldId, valueJson = serializedValue ?? (includeAttachment ? "{\"filePath\":\"attachments/paper.pdf\"}" : "\"ok\"") }];
        WriteArchiveJson(archive, "values.json", exportedValues);
        if (includeAttachment)
        {
            var attachment = archive.CreateEntry("attachments/paper.pdf");
            using var attachmentStream = attachment.Open();
            attachmentStream.WriteByte(0x25);
            attachmentStream.WriteByte(0x50);
            attachmentStream.WriteByte(0x44);
            attachmentStream.WriteByte(0x46);
        }
    }

    var workspaceId = Guid.NewGuid();
    using var validStream = new MemoryStream();
    using (var archive = new ZipArchive(validStream, ZipArchiveMode.Create, true))
        AddPayload(archive, workspaceId, includeAttachment: true);
    validStream.Position = 0;
    using (var archive = new ZipArchive(validStream, ZipArchiveMode.Read, true))
        BackupArchiveValidator.Validate(archive, workspaceId);

    using var incompleteStream = new MemoryStream();
    using (var archive = new ZipArchive(incompleteStream, ZipArchiveMode.Create, true))
        WriteArchiveJson(archive, "manifest.json", new { formatVersion = 3, workspaceId });
    incompleteStream.Position = 0;
    using (var archive = new ZipArchive(incompleteStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Une archive incomplète doit être rejetée.");
    }

    using var missingAttachmentStream = new MemoryStream();
    using (var archive = new ZipArchive(missingAttachmentStream, ZipArchiveMode.Create, true))
        AddPayload(archive, workspaceId, serializedValue: "{\"filePath\":\"attachments/missing.pdf\"}", fieldType: 12);
    missingAttachmentStream.Position = 0;
    using (var archive = new ZipArchive(missingAttachmentStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Une pièce jointe référencée mais absente doit être rejetée.");
    }

    using var traversalStream = new MemoryStream();
    using (var archive = new ZipArchive(traversalStream, ZipArchiveMode.Create, true))
        AddPayload(archive, workspaceId, serializedValue: "{\"filePath\":\"attachments/../escape.pdf\"}", fieldType: 12);
    traversalStream.Position = 0;
    using (var archive = new ZipArchive(traversalStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Un chemin de pièce jointe avec traversal doit être rejeté.");
    }

    using var malformedDocumentStream = new MemoryStream();
    using (var archive = new ZipArchive(malformedDocumentStream, ZipArchiveMode.Create, true))
        AddPayload(archive, workspaceId, serializedValue: "not-json", fieldType: 12);
    malformedDocumentStream.Position = 0;
    using (var archive = new ZipArchive(malformedDocumentStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Une valeur de document non JSON doit être rejetée.");
    }

    using var malformedValueStream = new MemoryStream();
    using (var archive = new ZipArchive(malformedValueStream, ZipArchiveMode.Create, true))
        AddPayload(archive, workspaceId, malformedValue: true);
    malformedValueStream.Position = 0;
    using (var archive = new ZipArchive(malformedValueStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Une valeur de champ mal formée doit être rejetée.");
    }

    using var malformedBlockReferenceStream = new MemoryStream();
    using (var archive = new ZipArchive(malformedBlockReferenceStream, ZipArchiveMode.Create, true))
        AddPayload(archive, workspaceId, malformedBlockReference: true);
    malformedBlockReferenceStream.Position = 0;
    using (var archive = new ZipArchive(malformedBlockReferenceStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Une référence de bloc non GUID doit être rejetée au lieu d'être traitée comme un champ autonome.");
    }

    using var unsupportedFieldTypeStream = new MemoryStream();
    using (var archive = new ZipArchive(unsupportedFieldTypeStream, ZipArchiveMode.Create, true))
        AddPayload(archive, workspaceId, fieldType: 999);
    unsupportedFieldTypeStream.Position = 0;
    using (var archive = new ZipArchive(unsupportedFieldTypeStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Un type de champ inconnu doit être rejeté avant toute utilisation de l'archive.");
    }

    using var malformedDefaultTemplateStream = new MemoryStream();
    using (var archive = new ZipArchive(malformedDefaultTemplateStream, ZipArchiveMode.Create, true))
        AddPayload(archive, workspaceId, malformedDefaultTemplate: true);
    malformedDefaultTemplateStream.Position = 0;
    using (var archive = new ZipArchive(malformedDefaultTemplateStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Un identifiant de modèle par défaut mal formé doit être rejeté.");
    }

    using var duplicateEntryStream = new MemoryStream();
    using (var archive = new ZipArchive(duplicateEntryStream, ZipArchiveMode.Create, true))
    {
        AddPayload(archive, workspaceId);
        WriteArchiveJson(archive, "manifest.json", new { formatVersion = 3, workspaceId });
    }
    duplicateEntryStream.Position = 0;
    using (var archive = new ZipArchive(duplicateEntryStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Une archive contenant une entrée ZIP dupliquée doit être rejetée.");
    }

    using var unsafeEntryStream = new MemoryStream();
    using (var archive = new ZipArchive(unsafeEntryStream, ZipArchiveMode.Create, true))
    {
        AddPayload(archive, workspaceId);
        var unsafeEntry = archive.CreateEntry("../outside.json");
        using var unsafeEntryContent = unsafeEntry.Open();
        unsafeEntryContent.WriteByte((byte)'{');
    }
    unsafeEntryStream.Position = 0;
    using (var archive = new ZipArchive(unsafeEntryStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Une entrée ZIP hors du répertoire d’archive doit être rejetée.");
    }

    using var orphanRecordStream = new MemoryStream();
    using (var archive = new ZipArchive(orphanRecordStream, ZipArchiveMode.Create, true))
        AddPayload(archive, workspaceId, orphanRecord: true);
    orphanRecordStream.Position = 0;
    using (var archive = new ZipArchive(orphanRecordStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Une fiche qui référence un modèle absent doit être rejetée avant toute restauration.");
    }

    using var mismatchedEntityTypeStream = new MemoryStream();
    using (var archive = new ZipArchive(mismatchedEntityTypeStream, ZipArchiveMode.Create, true))
        AddPayload(archive, workspaceId, templateEntityType: "Supplier", recordEntityType: "Client");
    mismatchedEntityTypeStream.Position = 0;
    using (var archive = new ZipArchive(mismatchedEntityTypeStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Une fiche dont le type d’entité ne correspond pas à son modèle doit être rejetée.");
    }

    using var orphanDefaultTemplateStream = new MemoryStream();
    using (var archive = new ZipArchive(orphanDefaultTemplateStream, ZipArchiveMode.Create, true))
        AddPayload(archive, workspaceId, orphanDefaultTemplate: true);
    orphanDefaultTemplateStream.Position = 0;
    using (var archive = new ZipArchive(orphanDefaultTemplateStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Un workspace ne peut pas référencer un modèle par défaut absent de l’archive.");
    }

    using var duplicateMeetingsStream = new MemoryStream();
    using (var archive = new ZipArchive(duplicateMeetingsStream, ZipArchiveMode.Create, true))
        AddPayload(archive, workspaceId, duplicateMeetingIds: true);
    duplicateMeetingsStream.Position = 0;
    using (var archive = new ZipArchive(duplicateMeetingsStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Deux rendez-vous ne peuvent pas partager le même identifiant.");
    }

    using var unknownEntryStream = new MemoryStream();
    using (var archive = new ZipArchive(unknownEntryStream, ZipArchiveMode.Create, true))
    {
        AddPayload(archive, workspaceId);
        var unknown = archive.CreateEntry("unexpected/payload.json");
        using var content = unknown.Open();
        content.WriteByte((byte)'{');
    }
    unknownEntryStream.Position = 0;
    using (var archive = new ZipArchive(unknownEntryStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Une archive ne doit contenir que les sections connues et les pièces jointes.");
    }

    using var orphanClientReferenceStream = new MemoryStream();
    using (var archive = new ZipArchive(orphanClientReferenceStream, ZipArchiveMode.Create, true))
        AddPayload(archive, workspaceId, orphanClientReference: true);
    orphanClientReferenceStream.Position = 0;
    using (var archive = new ZipArchive(orphanClientReferenceStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Une fiche Client ne peut pas référencer un contact absent.");
    }

    using var mismatchedStream = new MemoryStream();
    using (var archive = new ZipArchive(mismatchedStream, ZipArchiveMode.Create, true))
        AddPayload(archive, workspaceId, mismatchedManifest: true);
    mismatchedStream.Position = 0;
    using (var archive = new ZipArchive(mismatchedStream, ZipArchiveMode.Read, true))
    {
        var failure = await CaptureExceptionAsync(() => { BackupArchiveValidator.Validate(archive, workspaceId); return Task.CompletedTask; });
        Assert(failure is InvalidDataException, "Une archive d’un autre workspace doit être rejetée.");
    }
}

static void WriteArchiveJson<T>(ZipArchive archive, string name, T value)
{
    var entry = archive.CreateEntry(name);
    using var stream = entry.Open();
    JsonSerializer.Serialize(stream, value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
}

static void InsertBackupWorkspaceData(SQLite.SQLiteConnection connection, Guid workspaceId, string name)
{
    var now = DateTime.UtcNow;
    var client = CreateClient(name, "Client");
    client.WorkspaceId = workspaceId;
    client.TagsJson = name == "A" ? "{legacy malformed" : "[\"B\"]";
    var template = new EntityTemplate { Id = Guid.NewGuid(), WorkspaceId = workspaceId, Name = name, EntityType = "Client", CreatedAt = now, UpdatedAt = now };
    var block = new BlockDefinition { Id = Guid.NewGuid(), TemplateId = template.Id, Name = "Données", DisplayOrder = 0 };
    var field = new FieldDefinition
    {
        Id = Guid.NewGuid(),
        BlockDefinitionId = block.Id,
        SourceFieldDefinitionId = name == "A" ? Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa") : null,
        Label = "Valeur",
        FieldType = FieldType.ShortText
    };
    var record = new EntityRecord { Id = Guid.NewGuid(), WorkspaceId = workspaceId, TemplateId = template.Id, ExternalEntityId = client.Id, CreatedAt = now, UpdatedAt = now };
    connection.Insert(client);
    connection.Insert(new LegacyMeetingSeedRow
    {
        Id = Guid.NewGuid(),
        WorkspaceId = workspaceId,
        ContactId = client.Id,
        Title = name,
        StartAt = now.AddHours(1),
        EndAt = now.AddHours(2),
        CreatedAt = now,
        UpdatedAt = now
    });
    connection.Insert(template);
    connection.Insert(block);
    connection.Insert(field);
    connection.Insert(record);
    connection.Insert(new BlockInstance { Id = Guid.NewGuid(), EntityRecordId = record.Id, BlockDefinitionId = block.Id, Name = block.Name });
    connection.Insert(new FieldValue { Id = Guid.NewGuid(), EntityRecordId = record.Id, FieldDefinitionId = field.Id, ValueJson = "\"" + name + "\"", UpdatedAt = now });
}

static async Task<T> ReadJsonEntryAsync<T>(ZipArchive archive, string entryName)
{
    var entry = archive.GetEntry(entryName) ?? throw new InvalidDataException($"Entrée {entryName} absente de l'archive.");
    await using var stream = entry.Open();
    return await JsonSerializer.DeserializeAsync<T>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        ?? throw new InvalidDataException($"Entrée {entryName} illisible.");
}

static Task TestSystemTemplateRejectsFieldAdditionAsync() => WithDynamicServiceAndDatabaseAsync(async (service, coordinator) =>
{
    var template = await service.CreateTemplateAsync("Template système");
    var block = await service.AddBlockAsync(template.Template.Id, "Bloc");

    await coordinator.ExecuteTransactionAsync(connection =>
    {
        var persisted = connection.Find<EntityTemplate>(template.Template.Id)
            ?? throw new InvalidOperationException("Le template de test est introuvable.");
        persisted.IsSystem = true;
        connection.Update(persisted);
    });

    await AssertThrowsAsync<InvalidOperationException>(
        () => service.AddFieldAsync(block.Id, "Champ interdit", FieldType.ShortText));

    var fields = await coordinator.ReadAsync(connection => connection.Table<FieldDefinition>()
        .Where(field => field.BlockDefinitionId == block.Id)
        .ToListAsync());
    Assert(fields.Count == 0, "L'ajout refusé ne doit créer aucun champ.");
});

static async Task WithDynamicServiceAndWorkspaceAsync(Func<SqliteClientDynamicFormService, WorkspaceContextStub, Task> test)
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SqliteClientDynamicFormService? service = null;
    SQLiteDatabaseCoordinator? coordinator = null;
    var workspace = new WorkspaceContextStub(Guid.NewGuid());
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        service = CreateClientDynamicFormService(coordinator, workspace);
        await test(service, workspace);
    }
    finally
    {
        if (service is not null)
            await service.DisposeAsync();

        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }

        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static async Task WithDynamicServiceAsync(Func<SqliteClientDynamicFormService, Task> test)
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SqliteClientDynamicFormService? service = null;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        service = CreateClientDynamicFormService(coordinator, new WorkspaceContextStub(Guid.NewGuid()));
        await test(service);
    }
    finally
    {
        if (service is not null)
        {
            await service.DisposeAsync();
        }

        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }

        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static async Task WithDynamicServiceAndDatabaseAsync(
    Func<SqliteClientDynamicFormService, SQLiteDatabaseCoordinator, Task> test)
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SqliteClientDynamicFormService? service = null;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        service = CreateClientDynamicFormService(coordinator, new WorkspaceContextStub(Guid.NewGuid()));
        await test(service, coordinator);
    }
    finally
    {
        if (service is not null)
        {
            await service.DisposeAsync();
        }

        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }

        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static string ValueOf(EntityRecordModel record, Guid fieldId) =>
    record.Blocks.SelectMany(item => item.Values).Single(item => item.FieldDefinitionId == fieldId).ValueJson;

static Task TestBlockAddedAfterRecordEditableAsync() => WithDynamicServiceAsync(async service =>
{
    var template = await service.CreateTemplateAsync("Fiche");
    var oldBlock = await service.AddBlockAsync(template.Template.Id, "Ancien");
    var oldField = await service.AddFieldAsync(oldBlock.Id, "A", FieldType.ShortText);
    var externalId = Guid.NewGuid();
    var record = await service.GetOrCreateRecordAsync(externalId, template.Template.Id);
    var newBlock = await service.AddBlockAsync(template.Template.Id, "Recent");
    var newField = await service.AddFieldAsync(newBlock.Id, "B", FieldType.LongText);
    var otherField = await service.AddFieldAsync(newBlock.Id, "C", FieldType.Checkbox);
    await service.SaveFieldValuesAsync(record.Record.Id, new Dictionary<Guid, string>
    {
        [oldField.Id] = "\"ancien\"",
        [newField.Id] = "\"recent\""
    });

    var reloaded = await service.GetOrCreateRecordAsync(externalId, template.Template.Id);
    Assert(reloaded.Blocks.Count == 2, "Le bloc ajouté après la création de la fiche n'a pas d'instance.");
    Assert(ValueOf(reloaded, oldField.Id) == "\"ancien\"", "Valeur de l'ancien bloc perdue.");
    Assert(ValueOf(reloaded, newField.Id) == "\"recent\"", "Valeur du bloc récent non relue.");
    Assert(reloaded.Blocks.SelectMany(item => item.Values).All(item => item.FieldDefinitionId != otherField.Id), "Champ sans valeur : aucune valeur attendue.");
    var again = await service.GetRecordAsync(record.Record.Id);
    Assert(again!.Blocks.Count == 2, "La réconciliation doit être idempotente.");
});

static Task TestTemplateBlockEditableAndReloadAsync() => WithDynamicServiceAsync(async service =>
{
    var source = await service.CreateTemplateAsync("Modèle");
    var block = await service.AddBlockAsync(source.Template.Id, "Bloc modèle");
    await service.AddFieldAsync(block.Id, "Un", FieldType.ShortText);
    await service.AddFieldAsync(block.Id, "Deux", FieldType.Phone);
    var client = await service.CloneTemplateAsync(source.Template.Id, "Fiche cliente");
    var externalId = Guid.NewGuid();
    var record = await service.GetOrCreateRecordAsync(externalId, client.Template.Id);
    var fields = client.Blocks.Single().Fields;
    await service.SaveFieldValuesAsync(record.Record.Id, fields.ToDictionary(field => field.Id, field => $"\"{field.Label}\""));
    var reloaded = await service.GetOrCreateRecordAsync(externalId, client.Template.Id);
    foreach (var field in fields)
    {
        Assert(ValueOf(reloaded, field.Id) == $"\"{field.Label}\"", $"Valeur du champ {field.Label} non rechargée.");
    }
});

static Task TestEmptyAndDuplicateLabelsAsync() => WithDynamicServiceAsync(async service =>
{
    var template = await service.CreateTemplateAsync("Fiche");
    var block = await service.AddBlockAsync(template.Template.Id, "   ");
    var empty = await service.AddFieldAsync(block.Id, "", FieldType.ShortText);
    var first = await service.AddFieldAsync(block.Id, "Doublon", FieldType.ShortText);
    var second = await service.AddFieldAsync(block.Id, "Doublon", FieldType.ShortText);
    var loaded = await service.GetTemplateAsync(template.Template.Id);
    var fields = loaded!.Blocks.Single().Fields;
    Assert(fields.Count == 3, "Un champ à label vide ou dupliqué a été perdu.");
    Assert(fields.Select(field => field.Id).Distinct().Count() == 3, "Collision d'identifiants.");
    Assert(first.Id != second.Id && empty.Id != first.Id, "Les identifiants doivent être indépendants des labels.");
    Assert(fields.Single(field => field.Id == empty.Id).Label.Length == 0, "Le label vide doit être conservé tel quel.");
    var record = await service.CreateRecordAsync(template.Template.Id);
    await service.SaveFieldValuesAsync(record.Record.Id, new Dictionary<Guid, string>
    {
        [first.Id] = "\"1\"",
        [second.Id] = "\"2\""
    });
    var reloaded = await service.GetRecordAsync(record.Record.Id);
    Assert(ValueOf(reloaded!, first.Id) == "\"1\"" && ValueOf(reloaded!, second.Id) == "\"2\"", "Valeurs mélangées entre labels identiques.");

    var blockTemplate = await service.SaveBlockTemplateAsync(
        "Modèle de bloc sans libellé",
        string.Empty,
        fields.ToList());
    Assert(blockTemplate.Template.BlockName == string.Empty,
        "Un libellé de bloc vide doit rester valide lors de la sauvegarde d'un modèle de bloc.");
});

static Task TestLabelRenameKeepsValuesAsync() => WithDynamicServiceAsync(async service =>
{
    var template = await service.CreateTemplateAsync("Fiche");
    var block = await service.AddBlockAsync(template.Template.Id, "Bloc");
    var target = await service.AddFieldAsync(block.Id, "Ancien label", FieldType.ShortText);
    var neighbour = await service.AddFieldAsync(block.Id, "Voisin", FieldType.ShortText);
    var externalId = Guid.NewGuid();
    var record = await service.GetOrCreateRecordAsync(externalId, template.Template.Id);
    await service.SaveFieldValuesAsync(record.Record.Id, new Dictionary<Guid, string>
    {
        [target.Id] = "\"valeur cible\"",
        [neighbour.Id] = "\"valeur voisin\""
    });

    var definition = (await service.GetTemplateAsync(template.Template.Id))!.Blocks.Single().Fields.Single(field => field.Id == target.Id);
    definition.Label = "  Nouveau label ";
    await service.UpdateFieldAsync(definition);

    var fields = (await service.GetTemplateAsync(template.Template.Id))!.Blocks.Single().Fields;
    var renamed = fields.Single(field => field.Id == target.Id);
    Assert(renamed.Label == "Nouveau label", "Le label n'a pas été modifié.");
    Assert(renamed.FieldType == FieldType.ShortText && renamed.DisplayOrder == target.DisplayOrder, "Type/ordre modifiés par le renommage.");
    Assert(fields.Single(field => field.Id == neighbour.Id).Label == "Voisin", "Un autre champ a été affecté.");
    var reloaded = await service.GetOrCreateRecordAsync(externalId, template.Template.Id);
    Assert(ValueOf(reloaded, target.Id) == "\"valeur cible\"", "Valeur du champ renommé perdue.");
    Assert(ValueOf(reloaded, neighbour.Id) == "\"valeur voisin\"", "Valeur du voisin affectée.");
    Assert(reloaded.Record.Id == record.Record.Id, "La fiche a été recréée.");
});

static Task TestTemplateSwitchPreservesExistingDataAsync() => WithDynamicServiceAsync(async service =>
{
    var originalTemplate = await service.CreateTemplateAsync("Modèle d'origine");
    var originalBlock = await service.AddBlockAsync(originalTemplate.Template.Id, "Bloc d'origine");
    var originalField = await service.AddFieldAsync(originalBlock.Id, "Information", FieldType.ShortText);
    var replacementTemplate = await service.CreateTemplateAsync("Nouveau modèle");
    var externalId = Guid.NewGuid();
    var originalRecord = await service.GetOrCreateRecordAsync(externalId, originalTemplate.Template.Id);
    await service.SaveFieldValueAsync(originalRecord.Record.Id, originalField.Id, "\"à conserver\"");

    var rejected = false;
    try
    {
        await service.GetOrCreateRecordAsync(externalId, replacementTemplate.Template.Id);
    }
    catch (InvalidOperationException exception) when (exception.Message.Contains("autre modèle", StringComparison.OrdinalIgnoreCase))
    {
        rejected = true;
    }

    Assert(rejected, "Le changement de modèle doit être refusé sans migration de données.");
    var preserved = await service.GetOrCreateRecordAsync(externalId, originalTemplate.Template.Id);
    Assert(preserved.Record.Id == originalRecord.Record.Id, "L'identifiant de la fiche existante doit rester inchangé.");
    Assert(ValueOf(preserved, originalField.Id) == "\"à conserver\"", "La valeur existante doit rester inchangée après le refus.");
});

static async Task TestUsedTemplatesRemainAvailableAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SqliteClientDynamicFormService? service = null;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        var workspaceId = Guid.NewGuid();
        coordinator = CreateTestCoordinator(root);
        service = CreateClientDynamicFormService(coordinator, new WorkspaceContextStub(workspaceId));
        var usedTemplate = await service.CreateTemplateAsync("Modèle utilisé");
        var unusedTemplate = await service.CreateTemplateAsync("Modèle disponible");
        var externalId = Guid.NewGuid();
        var record = await service.GetOrCreateRecordAsync(externalId, usedTemplate.Template.Id);

        var available = await service.GetTemplatesAsync();
        Assert(available.Count == 3 && available.Count(item => item.Template.IsSystem) == 1, $"Le catalogue doit contenir 2 modèles utilisateur et 1 modèle système, obtenu {available.Count}.");
        Assert(available.Any(item => item.Template.Id == usedTemplate.Template.Id), "Le template associé à une fiche doit rester visible.");
        Assert(available.Any(item => item.Template.Id == unusedTemplate.Template.Id), "Le template non utilisé doit rester visible.");
        var selectedAgain = available.Single(item => item.Template.Id == usedTemplate.Template.Id);
        var reused = await service.GetOrCreateRecordAsync(externalId, selectedAgain.Template.Id);
        Assert(reused.Record.Id == record.Record.Id, "Le template utilisé doit rester réutilisable pour la fiche existante.");

        await service.DisposeAsync();
        await coordinator.DisposeAsync();
        TestCoordinatorRegistry.Remove(coordinator);
        coordinator = CreateTestCoordinator(root);
        service = CreateClientDynamicFormService(coordinator, new WorkspaceContextStub(Guid.NewGuid()));
        var otherWorkspaceTemplate = await service.CreateTemplateAsync("Autre Workspace");
        var otherWorkspaceTemplates = await service.GetTemplatesAsync();
        Assert(otherWorkspaceTemplates.Count == 2 && otherWorkspaceTemplates.Any(item => item.Template.IsSystem) && otherWorkspaceTemplates.Any(item => item.Template.Id == otherWorkspaceTemplate.Template.Id),
            "Les templates d'un autre Workspace ne doivent pas être exposés.");
    }
    finally
    {
        if (service is not null)
        {
            await service.DisposeAsync();
        }

        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }

        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static Task TestSystemTemplateAndBulkPropagationAsync() => WithDynamicServiceAndWorkspaceAsync(async (service, workspace) =>
{
    var catalog = await service.GetTemplatesAsync();
    var system = catalog.Single(item => item.Template.IsSystem);
    var orderedPages = system.Pages.OrderBy(page => page.DisplayOrder).ToArray();
    var pageOneItems = orderedPages[0].Items.OrderBy(item => item.DisplayOrder).ToArray();
    var pageTwoItems = orderedPages[1].Items.OrderBy(item => item.DisplayOrder).ToArray();
    var visibleBlockIds = pageOneItems
        .Where(item => string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase))
        .Select(item => item.BlockId)
        .ToHashSet();
    var visibleFields = system.Blocks
        .Where(block => visibleBlockIds.Contains(block.Block.Id))
        .SelectMany(block => block.Fields)
        .ToArray();

    Assert(system.Template.Name == "Contact" &&
           orderedPages.Length == 2 &&
           orderedPages[0].Title == "Contact" &&
           orderedPages[1].Title == "Historique agenda" &&
           pageOneItems.Length == 5 &&
           visibleFields.Any(field => field.FieldType == FieldType.Phone) &&
           visibleFields.Any(field => field.FieldType == FieldType.Email) &&
           visibleFields.Any(field => field.FieldType == FieldType.Address) &&
           visibleFields.Any(field => field.FieldType == FieldType.Comment) &&
           visibleFields.Any(field => field.FieldType == FieldType.Document) &&
           pageOneItems[2].Type == "List" &&
           pageOneItems[2].ObjectKey == "agenda-widget" &&
           pageOneItems[3].BlockId == system.Blocks.Single(block => block.Block.Name == "Commentaires").Block.Id &&
           pageOneItems[4].BlockId == system.Blocks.Single(block => block.Block.Name == "Documents").Block.Id &&
           pageTwoItems.Length == 1 &&
           pageTwoItems[0].Type == "List" &&
           pageTwoItems[0].ObjectKey == "agenda" &&
           !system.Blocks.SelectMany(block => block.Fields)
               .Any(field => field.FieldType is FieldType.Meetings or FieldType.AgendaHistory),
        "Le template par défaut doit rester minimal : identité native du contact, coordonnées, adresse/GPS, Agenda en page 1, commentaires en bas et historique en page 2.");
    await AssertThrowsAsync<InvalidOperationException>(() => service.DeleteTemplateAsync(system.Template.Id));
    await AssertThrowsAsync<InvalidOperationException>(() => service.AddBlockAsync(system.Template.Id, "Interdit"));

    var reusable = await service.CreateTemplateAsync("Modèle propagation");
    var block = await service.AddBlockAsync(reusable.Template.Id, "Coordonnées");
    var field = await service.AddFieldAsync(block.Id, "Email", FieldType.Email);
    var draft = await service.GetTemplateAsync(reusable.Template.Id)
        ?? throw new InvalidOperationException("Le modèle de propagation est introuvable.");
    var first = CreateClient("Premier", "Propagation");
    var second = CreateClient("Second", "Propagation");
    var third = CreateClient("Troisième", "Propagation");
    var legacyClient = CreateClient("Ancien", "SansFiche");
    await service.CreateClientWithDraftAsync(first, draft, new Dictionary<Guid, string> { [field.Id] = "\"first@example.test\"" });
    await service.CreateClientWithDraftAsync(second, draft, new Dictionary<Guid, string> { [field.Id] = "\"second@example.test\"" });

    // Regression invariant: a dynamic record must reference a persisted Contact in the same Workspace.
    // The test inserts the third contact as a legacy row before creating its shared record.
    third.WorkspaceId = workspace.WorkspaceId;
    legacyClient.WorkspaceId = workspace.WorkspaceId;
    legacyClient.Email = "legacy@example.test";
    using (var raw = new SQLite.SQLiteConnection(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3")))
    {
        raw.Insert(third);
        raw.Insert(legacyClient);
    }

    var sharedRecord = await service.GetOrCreateRecordAsync(third.Id, reusable.Template.Id);
    await service.SaveFieldValueAsync(sharedRecord.Record.Id, field.Id, "\"third@example.test\"");

    // A different entity type may legitimately reuse the same external identifier.
    // It must not block creation of the Client record during contact-template propagation.
    var now = DateTime.UtcNow;
    using (var raw = new SQLite.SQLiteConnection(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3")))
    {
        raw.Insert(new LegacyEntityRecordWithExternalEntityId
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspace.WorkspaceId,
            TemplateId = reusable.Template.Id,
            ExternalEntityId = legacyClient.Id,
            EntityType = "Supplier",
            CreatedAt = now,
            UpdatedAt = now
        });
    }

    var preview = await service.PreviewTemplateToAllClientsAsync(reusable.Template.Id);
    Assert(preview.CanApply && preview.TargetContactCount == 4 &&
           preview.ContactsWithExistingValues == 3 && preview.ValuesToPreserve == 3,
        "L’aperçu doit identifier les quatre contacts et les trois valeurs dynamiques transférables sans mutation.");
    var updated = await service.ApplyTemplateToAllClientsAsync(reusable.Template.Id);
    Assert(updated == 4, $"Quatre fiches devaient être propagées, obtenu {updated}.");
    using (var raw = new SQLite.SQLiteConnection(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3")))
    {
        var sameExternalIdRecords = raw.Table<LegacyEntityRecordWithExternalEntityId>()
            .Where(item => item.ExternalEntityId == legacyClient.Id).ToList();
        Assert(sameExternalIdRecords.Count(item => item.EntityType == "Supplier") == 1,
            "La fiche d’un autre type d’entité ne doit pas être supprimée ou remplacée.");
        Assert(sameExternalIdRecords.Count(item => item.EntityType == "Client") == 1,
            "La propagation doit créer la fiche Client même si un autre type partage son identifiant externe.");
    }
    foreach (var (client, expected) in new[] { (first, "\"first@example.test\""), (second, "\"second@example.test\""), (third, "\"third@example.test\"") })
    {
        var record = await service.GetRecordForExternalEntityAsync(client.Id)
            ?? throw new InvalidOperationException("Le record client a disparu après propagation.");
        var appliedTemplate = await service.GetTemplateAsync(record.Record.TemplateId)
            ?? throw new InvalidOperationException("Le nouveau template privé est introuvable.");
        Assert(appliedTemplate.Template.OwnerEntityId == client.Id && !appliedTemplate.Template.IsSystem,
            "La propagation doit conserver un template privé par client.");
        Assert(record.Blocks.SelectMany(item => item.Values).Single().ValueJson == expected,
            "La valeur correspondant au même FieldDefinitionId source doit être conservée.");
    }
    var legacyRecord = await service.GetRecordForExternalEntityAsync(legacyClient.Id)
        ?? throw new InvalidOperationException("La fiche dynamique du client historique n’a pas été créée.");
    Assert(legacyRecord.Blocks.SelectMany(item => item.Values).Single().ValueJson.Contains("legacy@example.test"),
        "L’email historique du client doit être migré dans le nouveau champ dynamique.");

    // Saving a reusable template from a private clone must preserve the original
    // canonical field identity, not replace it with this contact's private FieldId.
    var firstRecordForLineage = await service.GetRecordForExternalEntityAsync(first.Id)
        ?? throw new InvalidOperationException("La fiche source de provenance est introuvable.");
    var lineageTemplate = await service.SaveClientTemplateAsync(
        firstRecordForLineage.Record.TemplateId, "Modèle propagation avec provenance");
    var lineageField = lineageTemplate.Blocks.SelectMany(item => item.Fields).Single();
    using (var raw = new SQLite.SQLiteConnection(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3")))
    {
        var canonicalSourceId = raw.ExecuteScalar<Guid>(
            "SELECT SourceFieldDefinitionId FROM FieldDefinitions WHERE Id = ?", lineageField.Id);
        Assert(canonicalSourceId == field.Id,
            "La publication d'un template privé doit conserver l'identité source canonique du champ.");
    }

    var lineagePreview = await service.PreviewTemplateToAllClientsAsync(lineageTemplate.Template.Id);
    Assert(lineagePreview.CanApply && lineagePreview.TargetContactCount == 4 &&
           lineagePreview.ValuesToPreserve == 4,
        "L’aperçu doit préserver la provenance canonique lors d’une seconde génération de template.");
    var lineageUpdated = await service.ApplyTemplateToAllClientsAsync(lineageTemplate.Template.Id);
    Assert(lineageUpdated == 4,
        $"La seconde propagation depuis un template dérivé devait mettre à jour quatre contacts, obtenu {lineageUpdated}.");
    foreach (var (client, expected) in new[]
    {
        (first, "\"first@example.test\""),
        (second, "\"second@example.test\""),
        (third, "\"third@example.test\""),
        // Legacy Email is stored using the typed TextValue JSON contract.
        (legacyClient, "{\"text\":\"legacy@example.test\"}")
    })
    {
        var record = await service.GetRecordForExternalEntityAsync(client.Id)
            ?? throw new InvalidOperationException("Une fiche a disparu après propagation du template dérivé.");
        var actual = record.Blocks.SelectMany(item => item.Values).Single().ValueJson;
        Assert(actual == expected,
            $"La provenance canonique doit préserver les valeurs entre plusieurs générations de templates. Contact={client.FirstName}, attendu={expected}, obtenu={actual}.");
    }

    // A contact provisioned later from a reusable template must inherit its
    // canonical source identity, not the reusable template's generated FieldId.
    var lateClient = CreateClient("Nouveau", "Contact dérivé");
    lateClient.WorkspaceId = workspace.WorkspaceId;
    using (var raw = new SQLite.SQLiteConnection(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3")))
        raw.Insert(lateClient);
    var lateTemplate = await service.EnsureClientTemplateAsync(lateClient.Id, lineageTemplate.Template.Id);
    var lateField = lateTemplate.Blocks.SelectMany(item => item.Fields).Single();
    Assert(lateField.SourceFieldDefinitionId == field.Id,
        "La création tardive d'une fiche depuis un modèle réutilisable doit préserver l'identité source canonique.");

});

static Task TestDynamicFieldTypeChangePreservesValueAsync() => WithDynamicServiceAsync(async service =>
{
    var template = await service.CreateTemplateAsync("Conversion types");
    var block = await service.AddBlockAsync(template.Template.Id, "Données");
    var sourceField = await service.AddFieldAsync(block.Id, "Valeur", FieldType.ShortText);
    var draft = await service.GetTemplateAsync(template.Template.Id)
        ?? throw new InvalidOperationException("Le modèle de conversion est introuvable.");
    var client = CreateClient("Test", "Conversion");
    await service.CreateClientWithDraftAsync(client, draft,
        new Dictionary<Guid, string> { [sourceField.Id] = "\"123456789\"" });

    var record = await service.GetRecordForExternalEntityAsync(client.Id)
        ?? throw new InvalidOperationException("La fiche de conversion est introuvable.");
    var privateTemplate = await service.GetTemplateAsync(record.Record.TemplateId)
        ?? throw new InvalidOperationException("Le modèle privé est introuvable.");
    var field = privateTemplate.Blocks.SelectMany(item => item.Fields).Single();

    field.FieldType = FieldType.Dropdown;
    field.OptionsJson = "[\"123456789\",\"Autre\"]";
    await service.UpdateFieldAsync(field);
    var dropdownRecord = await service.GetRecordForExternalEntityAsync(client.Id)
        ?? throw new InvalidOperationException("La fiche liste déroulante est introuvable.");
    var dropdownValue = dropdownRecord.Blocks.SelectMany(item => item.Values).Single();
    var dropdownItem = new UltimateManager.ViewModels.DynamicRecordFieldItem(
        field, dropdownValue, new DynamicFieldValueSerializer());
    Assert(dropdownItem.DropdownValue == "123456789" &&
           dropdownItem.Options.Contains("123456789"),
        "Le passage de texte vers liste déroulante doit préserver la valeur existante.");

    field.FieldType = FieldType.Phone;
    await service.UpdateFieldAsync(field);
    var phoneRecord = await service.GetRecordForExternalEntityAsync(client.Id)
        ?? throw new InvalidOperationException("La fiche téléphone est introuvable.");
    var phoneValue = phoneRecord.Blocks.SelectMany(item => item.Values).Single();
    var phoneItem = new UltimateManager.ViewModels.DynamicRecordFieldItem(
        field, phoneValue, new DynamicFieldValueSerializer());
    Assert(phoneItem.PhoneNumber == "123456789",
        "Le passage de liste déroulante vers téléphone doit préserver le texte dans le numéro.");
});

static async Task TestMeetingCrudAndContactDetachAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteClientDynamicFormService? formService = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        formService = CreateClientDynamicFormService(coordinator, workspace);
        await formService.GetTemplatesAsync();
        var clients = CreateClientService(coordinator, workspace, new ClientBackupStub());
        var client = await clients.CreateAsync(CreateClient("Agenda", "Contact"));
        var meetings = new SqliteMeetingService(new SqliteMeetingRepository(coordinator, workspace));
        var start = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Unspecified);
        var linked = await meetings.SaveAsync(new Meeting
        {
            Title = "Visite client",
            StartAt = start,
            EndAt = start.AddHours(1),
            ContactId = client.Id
        });
        var independent = await meetings.SaveAsync(new Meeting
        {
            Title = "Travail administratif",
            StartAt = start.AddHours(2),
            EndAt = start.AddHours(3)
        });

        var contactMeetings = await meetings.GetForContactAsync(client.Id);
        var domainRepository = new UltimateManager.Infrastructure.Persistence.Meetings.SqliteMeetingRepository(coordinator, workspace);
        var domainMeeting = await domainRepository.GetByIdAsync(linked.Id);
        Assert(domainMeeting is not null && domainMeeting.Title == "Visite client" &&
               domainMeeting.GetType().FullName == "UltimateManager.Domain.Entities.Meeting",
            "Le repository doit retourner l'entité Domain et non le modèle de présentation MAUI.");
        var dayMeetings = await meetings.GetBetweenAsync(start.Date, start.Date.AddDays(1));
        var conflicts = await meetings.GetConflictsAsync(start.AddMinutes(30), start.AddHours(1).AddMinutes(30));
        Assert(contactMeetings.Count == 1 && contactMeetings[0].Id == linked.Id,
            "Le rendez-vous associé doit apparaître dans le contact.");
        Assert(dayMeetings.Count == 2 && dayMeetings.Any(item => item.Id == independent.Id),
            "L’agenda doit conserver les rendez-vous sans contact associé.");
        Assert(conflicts.Count == 1 && conflicts[0].Id == linked.Id,
            "Les chevauchements de rendez-vous doivent être détectés.");

        await clients.DeleteAsync(client.Id);
        var preserved = await meetings.GetByIdAsync(linked.Id);
        Assert(preserved is not null && preserved.ContactId is null,
            "La suppression d’un contact doit détacher ses rendez-vous sans les supprimer.");
    }
    finally
    {
        if (formService is not null) await formService.DisposeAsync();
        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }
        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestMeetingsObjectLoadsExistingContactMeetingsAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteClientDynamicFormService? formService = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        formService = CreateClientDynamicFormService(coordinator, workspace);
        await formService.GetTemplatesAsync();
        var client = CreateClient("Contact", "Sans agenda");
        var source = await formService.CreateTemplateAsync("Sans objet agenda");
        var block = await formService.AddBlockAsync(source.Template.Id, "Informations");
        await formService.AddFieldAsync(block.Id, "Note", FieldType.ShortText);
        var draft = await formService.GetTemplateAsync(source.Template.Id)
            ?? throw new InvalidOperationException("Le modèle sans agenda est introuvable.");
        await formService.CreateClientWithDraftAsync(client, draft, new Dictionary<Guid, string>());

        var meetingService = new SqliteMeetingService(new SqliteMeetingRepository(coordinator, workspace));
        var start = new DateTime(2026, 12, 1, 14, 0, 0, DateTimeKind.Unspecified);
        var meeting = await meetingService.SaveAsync(new Meeting
        {
            Title = "Rendez-vous créé depuis l’agenda",
            StartAt = start,
            EndAt = start.AddMinutes(45),
            ContactId = client.Id
        });

        var record = await formService.GetRecordForExternalEntityAsync(client.Id)
            ?? throw new InvalidOperationException("La fiche contact est introuvable.");
        var viewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
            formService,
            new DynamicFieldValueSerializer(),
            new MapProviderStub(),
            new AutomaticBackupStub(),
            meetingService);
        await viewModel.LoadAsync(record);
        Assert(!viewModel.Blocks.SelectMany(item => item.Fields).Any(field => field.IsMeetings),
            "Un contact sans objet agenda ne doit pas recevoir artificiellement un champ d’affichage.");
        Assert((await meetingService.GetForContactAsync(client.Id)).Single().Id == meeting.Id,
            "Le rendez-vous doit exister même si le contact n’a pas encore d’objet agenda.");

        await viewModel.AddFieldAsync(viewModel.Blocks.Single(), FieldType.Meetings, "Agenda");
        var meetingsField = viewModel.Blocks.SelectMany(item => item.Fields).Single(field => field.IsMeetings);
        Assert(meetingsField.Meetings.Count == 1 && meetingsField.Meetings[0].Id == meeting.Id,
            "L’ajout ultérieur de l’objet agenda doit afficher les rendez-vous déjà associés au contact.");
        Assert(!viewModel.CaptureFieldValues().ContainsKey(meetingsField.Id),
            "Les rendez-vous doivent rester des entités indépendantes et ne pas être sérialisés comme une valeur de champ.");
    }
    finally
    {
        if (formService is not null) await formService.DisposeAsync();
        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }
        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static Task TestBlockTemplateRoundTripAndCloneAsync() => WithDynamicServiceAsync(async service =>
{
    var source = await service.CreateTemplateAsync("Source");
    var block = await service.AddBlockAsync(source.Template.Id, "Coordonnées");
    var field = await service.AddFieldAsync(block.Id, "Téléphone", FieldType.Phone);
    field.OptionsJson = JsonSerializer.Serialize(new[] { "mobile" });

    var saved = await service.SaveBlockTemplateAsync("Bloc coordonnées", block.Name, [field]);
    var reopened = await service.GetBlockTemplateAsync(saved.Template.Id)
        ?? throw new InvalidOperationException("Le modèle de bloc sauvegardé est introuvable.");
    Assert(reopened.Fields.Count == 1 && reopened.Fields[0].FieldType == FieldType.Phone &&
           reopened.Fields[0].OptionsJson == JsonSerializer.Serialize(new[] { "mobile" }),
        "Le modèle de bloc n’a pas conservé la configuration de ses champs.");

    var target = await service.CreateTemplateAsync("Target");
    var cloned = await service.AddBlockFromTemplateAsync(target.Template.Id, saved.Template.Id);
    Assert(cloned.Block.Name == "Coordonnées" && cloned.Fields.Count == 1 &&
           cloned.Fields[0].FieldType == FieldType.Phone && cloned.Fields[0].Id != field.Id,
        "Le bloc réutilisé doit être cloné avec de nouveaux identifiants et sa structure.");
});

static Task TestTemplateAppliesOnlyToSelectedClientsAsync() => WithDynamicServiceAsync(async service =>
{
    var source = await service.CreateTemplateAsync("Modèle ciblé");
    var sourceBlock = await service.AddBlockAsync(source.Template.Id, "Informations");
    var sourceField = await service.AddFieldAsync(sourceBlock.Id, "Email", FieldType.Email);
    var sourceDefinition = await service.GetTemplateAsync(source.Template.Id)
        ?? throw new InvalidOperationException("Le modèle cible est introuvable.");

    var first = CreateClient("Premier", "Ciblé");
    var second = CreateClient("Deuxième", "Ciblé");
    var third = CreateClient("Troisième", "Ciblé");
    var clientEmails = new Dictionary<Guid, string>
    {
        [first.Id] = "first@example.test",
        [second.Id] = "second@example.test",
        [third.Id] = "third@example.test"
    };
    foreach (var client in new[] { first, second, third })
    {
        var value = JsonSerializer.Serialize(new { text = clientEmails[client.Id] });
        await service.CreateClientWithDraftAsync(client, sourceDefinition,
            new Dictionary<Guid, string> { [sourceField.Id] = value });
    }

    var secondOriginalRecord = await service.GetRecordForExternalEntityAsync(second.Id)
        ?? throw new InvalidOperationException("La fiche initiale du deuxième contact est introuvable.");
    var firstOriginalRecord = await service.GetRecordForExternalEntityAsync(first.Id)
        ?? throw new InvalidOperationException("La fiche initiale du premier contact est introuvable.");
    var thirdOriginalRecord = await service.GetRecordForExternalEntityAsync(third.Id)
        ?? throw new InvalidOperationException("La fiche initiale du troisième contact est introuvable.");

    var updated = await service.ApplyTemplateToClientsAsync(source.Template.Id, [first.Id, third.Id]);
    Assert(updated == 2, $"Deux contacts sélectionnés devaient être modifiés, obtenu {updated}.");

    var firstRecord = await service.GetRecordForExternalEntityAsync(first.Id)
        ?? throw new InvalidOperationException("La première fiche est introuvable.");
    var secondRecord = await service.GetRecordForExternalEntityAsync(second.Id)
        ?? throw new InvalidOperationException("La deuxième fiche est introuvable.");
    var thirdRecord = await service.GetRecordForExternalEntityAsync(third.Id)
        ?? throw new InvalidOperationException("La troisième fiche est introuvable.");
    Assert(firstRecord.Record.TemplateId != firstOriginalRecord.Record.TemplateId &&
           thirdRecord.Record.TemplateId != thirdOriginalRecord.Record.TemplateId,
        "Les contacts sélectionnés doivent recevoir une nouvelle structure privée dérivée du modèle.");
    Assert(secondRecord.Record.TemplateId == secondOriginalRecord.Record.TemplateId,
        "Un contact non sélectionné ne doit pas être modifié.");
    Assert(firstRecord.Blocks.SelectMany(item => item.Values).Single().ValueJson.Contains("first@example.test") &&
           thirdRecord.Blocks.SelectMany(item => item.Values).Single().ValueJson.Contains("third@example.test") &&
           secondRecord.Blocks.SelectMany(item => item.Values).Single().ValueJson.Contains("second@example.test"),
        "Les valeurs des contacts sélectionnés et non sélectionnés doivent rester liées à leur identité source.");
});

static Task TestTemplatePropagationHandlesAmbiguousAndOrphanedValuesAsync() =>
    WithDynamicServiceAndDatabaseAsync(async (service, database) =>
{
    var source = await service.CreateTemplateAsync("Nouveau modèle");
    var sourceBlock = await service.AddBlockAsync(source.Template.Id, "Informations");
    await service.AddFieldAsync(sourceBlock.Id, "Note", FieldType.ShortText);
    await service.AddStandaloneFieldAsync(
        source.Template.Id, source.Pages.Single().Id, "Téléphone", FieldType.Phone);

    var previous = await service.CreateTemplateAsync("Ancien modèle");
    var previousBlock = await service.AddBlockAsync(previous.Template.Id, "Anciennes données");
    var previousField = await service.AddFieldAsync(previousBlock.Id, "Note", FieldType.ShortText);
    var previousDefinition = await service.GetTemplateAsync(previous.Template.Id)
        ?? throw new InvalidOperationException("L’ancien modèle est introuvable.");

    var client = CreateClient("Contact", "Ambigu");
    client.PhoneNumber = "+33123456789";
    await service.CreateClientWithDraftAsync(client, previousDefinition,
        new Dictionary<Guid, string> { [previousField.Id] = "\"première valeur\"" });

    var record = await service.GetRecordForExternalEntityAsync(client.Id)
        ?? throw new InvalidOperationException("La fiche du contact est introuvable.");
    var privateTemplateId = record.Record.TemplateId;
    var privateTemplate = await service.GetTemplateAsync(privateTemplateId)
        ?? throw new InvalidOperationException("Le modèle privé du contact est introuvable.");
    var privateField = privateTemplate.Blocks.SelectMany(item => item.Fields).Single();
    var orphanFieldId = Guid.NewGuid();
    var now = DateTime.UtcNow;
    var duplicateValue = new FieldValue
    {
        Id = Guid.NewGuid(), EntityRecordId = record.Record.Id,
        FieldDefinitionId = privateField.Id, ValueJson = "\"deuxième valeur historique\"",
        UpdatedAt = now
    };
    var orphanValue = new FieldValue
    {
        Id = Guid.NewGuid(), EntityRecordId = record.Record.Id,
        FieldDefinitionId = orphanFieldId, ValueJson = "\"valeur orpheline\"",
        UpdatedAt = now
    };

    await database.ExecuteTransactionAsync(connection =>
    {
        connection.Insert(duplicateValue);
        connection.Insert(orphanValue);
    });

    var failure = await CaptureExceptionAsync(() => service.ApplyTemplateToAllClientsAsync(source.Template.Id));
    Assert(failure is InvalidOperationException,
        "La propagation doit refuser les valeurs ambiguës ou orphelines au lieu de les supprimer.");

    var unchanged = await database.ReadAsync(async connection => (
        Record: await connection.FindAsync<EntityRecord>(record.Record.Id),
        Values: await connection.Table<FieldValue>()
            .Where(value => value.EntityRecordId == record.Record.Id).ToListAsync(),
        Template: await connection.FindAsync<EntityTemplate>(privateTemplateId)));
    Assert(unchanged.Record?.TemplateId == privateTemplateId && unchanged.Template is not null,
        "Une propagation refusée doit conserver le template et la fiche d’origine.");
    Assert(unchanged.Values.Count == 3 &&
           unchanged.Values.Any(value => value.Id == duplicateValue.Id) &&
           unchanged.Values.Any(value => value.Id == orphanValue.Id),
        "Toutes les valeurs historiques doivent rester intactes lorsque la migration est ambiguë.");
});
static Task TestTemplatePropagationRefusesRemovingPopulatedFieldsAsync() =>
    WithDynamicServiceAndDatabaseAsync(async (service, database) =>
{
    var target = await service.CreateTemplateAsync("Nouveau modèle");
    var targetBlock = await service.AddBlockAsync(target.Template.Id, "Informations");
    await service.AddFieldAsync(targetBlock.Id, "Note", FieldType.ShortText);

    var previous = await service.CreateTemplateAsync("Ancien modèle");
    var previousBlock = await service.AddBlockAsync(previous.Template.Id, "Informations");
    var previousField = await service.AddFieldAsync(previousBlock.Id, "Note", FieldType.ShortText);
    var previousDefinition = await service.GetTemplateAsync(previous.Template.Id)
        ?? throw new InvalidOperationException("L’ancien modèle est introuvable.");

    var client = CreateClient("Valeur", "À préserver");
    await service.CreateClientWithDraftAsync(client, previousDefinition,
        new Dictionary<Guid, string> { [previousField.Id] = "\"valeur à préserver\"" });
    var before = await service.GetRecordForExternalEntityAsync(client.Id)
        ?? throw new InvalidOperationException("La fiche source est introuvable.");
    var previousPrivateTemplateId = before.Record.TemplateId;

    var preview = await service.PreviewTemplateToAllClientsAsync(target.Template.Id);
    Assert(!preview.CanApply && preview.TargetContactCount == 1 &&
           preview.ContactsWithExistingValues == 1 && preview.ContactsBlocked == 1 &&
           preview.ValuesToPreserve == 0,
        "L’aperçu doit bloquer avant mutation un champ renseigné absent du modèle cible.");
    var afterPreview = await service.GetRecordForExternalEntityAsync(client.Id)
        ?? throw new InvalidOperationException("La fiche source a disparu après l’aperçu.");
    Assert(afterPreview.Record.TemplateId == before.Record.TemplateId &&
           afterPreview.Blocks.SelectMany(item => item.Values).Single().ValueJson == "\"valeur à préserver\"",
        "L’aperçu doit être strictement en lecture seule et préserver le record et ses valeurs.");

    var failure = await CaptureExceptionAsync(() =>
        service.ApplyTemplateToAllClientsAsync(target.Template.Id));
    Assert(failure is InvalidOperationException,
        "La propagation doit refuser de supprimer une valeur dont le champ source n'existe pas dans le nouveau modèle, même si les libellés sont identiques.");

    var after = await service.GetRecordForExternalEntityAsync(client.Id)
        ?? throw new InvalidOperationException("La fiche a disparu après le refus de propagation.");
    Assert(after.Record.TemplateId == previousPrivateTemplateId,
        "Une propagation qui supprimerait une valeur doit conserver le template privé d’origine.");
    Assert(after.Blocks.SelectMany(block => block.Values).Single().ValueJson == "\"valeur à préserver\"",
        "Une propagation refusée doit conserver intégralement la valeur du champ retiré.");
});

static Task TestTemplatePropagationRefusesUnsafeFieldTypeChangeAsync() =>
    WithDynamicServiceAndDatabaseAsync(async (service, database) =>
{
    var source = await service.CreateTemplateAsync("Modèle type source");
    var block = await service.AddBlockAsync(source.Template.Id, "Informations");
    var field = await service.AddFieldAsync(block.Id, "Valeur", FieldType.ShortText);
    var client = CreateClient("Type", "À convertir");
    var definition = await service.GetTemplateAsync(source.Template.Id)
        ?? throw new InvalidOperationException("Le modèle source est introuvable.");
    await service.CreateClientWithDraftAsync(client, definition,
        new Dictionary<Guid, string> { [field.Id] = "\"valeur texte\"" });

    var before = await service.GetRecordForExternalEntityAsync(client.Id)
        ?? throw new InvalidOperationException("La fiche source est introuvable.");
    var previousTemplateId = before.Record.TemplateId;

    using (var raw = new SQLite.SQLiteConnection(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3")))
    {
        var sourceField = raw.Find<FieldDefinition>(field.Id)
            ?? throw new InvalidOperationException("Le champ réutilisable est introuvable.");
        sourceField.FieldType = FieldType.Email;
        raw.Update(sourceField);
    }

    var preview = await service.PreviewTemplateToAllClientsAsync(source.Template.Id);
    Assert(!preview.CanApply && preview.ContactsBlocked == 1 &&
           preview.ContactsWithExistingValues == 1,
        "L’aperçu doit détecter un changement de type non converti avant toute mutation.");

    var failure = await CaptureExceptionAsync(() =>
        service.ApplyTemplateToAllClientsAsync(source.Template.Id));
    Assert(failure is InvalidOperationException,
        "La propagation doit refuser de réutiliser une valeur lorsque le type du champ source a changé sans conversion explicite.");

    var after = await service.GetRecordForExternalEntityAsync(client.Id)
        ?? throw new InvalidOperationException("La fiche a disparu après le refus de conversion.");
    Assert(after.Record.TemplateId == previousTemplateId &&
           after.Blocks.SelectMany(item => item.Values).Single().ValueJson == "\"valeur texte\"",
        "Un changement de type non converti doit préserver le template et la valeur d’origine.");
});

static Task TestClientIdentityAndTags()
{
    var client = new Client
    {
        Identity = "Élevage du Val",
        FirstName = "Ancien prénom",
        LastName = "Ancien nom",
        TagsJson = "[\"client régulier\",\"à rappeler\"]"
    };
    Assert(client.FullName == "Élevage du Val", "L’identité doit primer sur les anciens champs nom/prénom.");
    Assert(client.TagsDisplay == "client régulier · à rappeler", "Les tags doivent être exposés pour l’affichage.");
    return Task.CompletedTask;
}

static Task TestMissingClientTemplateRecoveryPreservesDataAsync() => WithDynamicServiceAsync(async service =>
{
    var template = await service.CreateTemplateAsync("Modèle utilisé");
    var block = await service.AddBlockAsync(template.Template.Id, "Informations");
    var field = await service.AddFieldAsync(block.Id, "Note", FieldType.ShortText);
    var externalId = Guid.NewGuid();
    var record = await service.GetOrCreateRecordAsync(externalId, template.Template.Id);
    await service.SaveFieldValueAsync(record.Record.Id, field.Id, "\"valeur conservée\"");

    using (var raw = new SQLite.SQLiteConnection(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3")))
    {
        raw.Delete<EntityTemplate>(template.Template.Id);
    }

    var restoredTemplate = await service.EnsureClientTemplateAsync(externalId, Guid.Empty);
    Assert(restoredTemplate.Template.Id == template.Template.Id, "L’identifiant du template doit rester inchangé.");
    Assert(restoredTemplate.Blocks.SelectMany(item => item.Fields).Any(item => item.Id == field.Id),
        "La définition du champ doit rester associée au template restauré.");

    var restoredRecord = await service.GetRecordForExternalEntityAsync(externalId);
    Assert(restoredRecord is not null && restoredRecord.Record.Id == record.Record.Id, "La fiche existante doit rester accessible.");
    Assert(ValueOf(restoredRecord!, field.Id) == "\"valeur conservée\"", "La valeur existante doit être préservée.");
});

static Task TestCrossWorkspaceTemplateReferenceRejectedAsync() => WithDynamicServiceAsync(async service =>
{
    var template = await service.CreateTemplateAsync("Modèle utilisé");
    var externalId = Guid.NewGuid();
    await service.GetOrCreateRecordAsync(externalId, template.Template.Id);
    var otherWorkspaceId = Guid.NewGuid();

    using (var raw = new SQLite.SQLiteConnection(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3")))
    {
        var storedTemplate = raw.Find<EntityTemplate>(template.Template.Id)
            ?? throw new InvalidOperationException("Le template de test est absent.");
        storedTemplate.WorkspaceId = otherWorkspaceId;
        raw.Update(storedTemplate);
    }

    var failure = await CaptureExceptionAsync(() => service.EnsureClientTemplateAsync(externalId, Guid.Empty));
    Assert(failure is InvalidOperationException &&
           failure.Message.Contains("autre espace de travail", StringComparison.OrdinalIgnoreCase),
        "Une référence vers un autre workspace doit être refusée explicitement.");
});

static Task TestMissingClientRecordCreatesClientTemplateAsync() => WithDynamicServiceAsync(async service =>
{
    var sourceTemplate = await service.CreateTemplateAsync("Modèle source");
    await service.AddBlockAsync(sourceTemplate.Template.Id, "Informations");
    var clientId = Guid.NewGuid();

    var clientTemplate = await service.EnsureClientTemplateAsync(clientId, sourceTemplate.Template.Id);
    var record = await service.GetRecordForExternalEntityAsync(clientId);

    Assert(clientTemplate.Template.OwnerEntityId == clientId,
        "Le template créé doit être propre au client.");
    Assert(record is not null && record.Record.TemplateId == clientTemplate.Template.Id,
        "L’enregistrement client doit pointer vers le template créé.");
});

static Task TestConcurrentClientTemplateCreationSingleRecordAsync() => WithDynamicServiceAsync(async service =>
{
    var sourceTemplate = await service.CreateTemplateAsync("Modèle source");
    await service.AddBlockAsync(sourceTemplate.Template.Id, "Informations");
    var clientId = Guid.NewGuid();

    var templates = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ =>
        service.EnsureClientTemplateAsync(clientId, sourceTemplate.Template.Id)));

    Assert(templates.Select(template => template.Template.Id).Distinct().Count() == 1,
        "Les appels concurrents doivent retourner le même template client.");
    var record = await service.GetRecordForExternalEntityAsync(clientId);
    Assert(record is not null && record.Record.TemplateId == templates[0].Template.Id,
        "Le record client doit pointer vers le template retourné.");

    using var raw = new SQLite.SQLiteConnection(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3"));
    Assert(raw.Table<EntityRecord>().Count(item => item.ExternalEntityId == clientId) == 1,
        "Les appels concurrents ont créé plusieurs records pour le même client.");
    Assert(raw.Table<EntityTemplate>().Count(item => item.OwnerEntityId == clientId) == 1,
        "Les appels concurrents ont créé plusieurs templates privés pour le même client.");
});

static async Task TestBoundedWriteStreamRejectsOversizedBackupExportsAsync()
{
    using var destination = new MemoryStream();
    await using (var bounded = new BoundedWriteStream(destination, maximumBytes: 4, leaveOpen: true))
    {
        await bounded.WriteAsync(new byte[] { 1, 2, 3, 4 });
        var failure = await CaptureExceptionAsync(async () =>
            await bounded.WriteAsync(new byte[] { 5 }));
        Assert(failure is InvalidDataException,
            "Une sauvegarde JSON qui dépasse le quota doit être interrompue pendant l'écriture.");
        Assert(destination.ToArray().SequenceEqual(new byte[] { 1, 2, 3, 4 }),
            "Le flux ne doit jamais écrire les octets qui dépassent le quota.");
    }

    Assert(destination.CanWrite,
        "Le flux de destination doit rester ouvert lorsque leaveOpen est activé.");
}

static async Task TestClientBackupJsonImportEnforcesByteLimitAsync()
{
    var options = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
    using var validSource = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("[\"one\",\"two\"]"));
    var values = await BoundedJsonStreamReader.DeserializeAsync<List<string>>(
        validSource, options, maximumBytes: 32);
    Assert(values is { Count: 2 } && values[0] == "one" && values[1] == "two",
        "Une sauvegarde JSON dans la limite doit être désérialisée correctement.");

    using var oversizedSource = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("[\"one\",\"two\"]"));
    var oversizedFailure = await CaptureExceptionAsync(async () =>
        await BoundedJsonStreamReader.DeserializeAsync<List<string>>(
            oversizedSource, options, maximumBytes: 8));
    Assert(oversizedFailure is InvalidDataException,
        "Un fichier JSON dépassant le quota doit être rejeté avant sa désérialisation.");

    using var cancelledSource = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("[]"));
    using var cancellation = new CancellationTokenSource();
    cancellation.Cancel();
    var cancelledFailure = await CaptureExceptionAsync(async () =>
        await BoundedJsonStreamReader.DeserializeAsync<List<string>>(
            cancelledSource, options, maximumBytes: 8, cancellationToken: cancellation.Token));
    Assert(cancelledFailure is OperationCanceledException,
        "La lecture d'une sauvegarde doit respecter l'annulation.");

    using var emptySource = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("null"));
    var empty = await BoundedJsonStreamReader.DeserializeAsync<List<string>>(
        emptySource, options, maximumBytes: 8);
    Assert(empty is null,
        "Un document JSON null doit être retourné comme contenu absent pour le traitement existant.");

    var firstId = Guid.NewGuid();
    var secondId = Guid.NewGuid();
    var validItems = BoundedJsonStreamReader.ValidateRecords(
        new List<string?> { firstId.ToString(), secondId.ToString() },
        item => Guid.Parse(item));
    Assert(validItems.Count == 2,
        "Une liste de contacts sans entrée nulle ni identifiant dupliqué doit être acceptée.");
    var legacyItems = BoundedJsonStreamReader.ValidateRecords(
        new List<string?> { Guid.Empty.ToString(), Guid.Empty.ToString() },
        item => Guid.Parse(item));
    Assert(legacyItems.Count == 2,
        "Les anciens contacts sans identifiant doivent rester importables et recevoir un nouvel identifiant à l'import.");

    var nullItemFailure = await CaptureExceptionAsync(() =>
    {
        BoundedJsonStreamReader.ValidateRecords(
            new List<string?> { firstId.ToString(), null },
            item => Guid.Parse(item));
        return Task.CompletedTask;
    });
    Assert(nullItemFailure is InvalidDataException,
        "Une entrée nulle dans une sauvegarde doit être rejetée avant le traitement des contacts.");

    var duplicateIdFailure = await CaptureExceptionAsync(() =>
    {
        BoundedJsonStreamReader.ValidateRecords(
            new List<string?> { firstId.ToString(), firstId.ToString() },
            item => Guid.Parse(item));
        return Task.CompletedTask;
    });
    Assert(duplicateIdFailure is InvalidDataException,
        "Des contacts partageant le même identifiant doivent être rejetés avant toute écriture.");
}

static async Task TestBackupAttachmentStreamingEnforcesSizeLimitsAsync()
{
    using var source = new MemoryStream(new byte[] { 1, 2, 3, 4, 5 });
    using var destination = new MemoryStream();
    var copied = await CompleteBackupService.CopyAttachmentPayloadAsync(source, destination, maximumBytes: 5);
    Assert(copied == 5 && destination.ToArray().SequenceEqual(new byte[] { 1, 2, 3, 4, 5 }),
        "La copie bornée doit conserver exactement les octets autorisés.");

    using var oversizedSource = new MemoryStream(new byte[] { 1, 2, 3, 4, 5, 6 });
    using var rejectedDestination = new MemoryStream();
    var failure = await CaptureExceptionAsync(async () =>
        await CompleteBackupService.CopyAttachmentPayloadAsync(
            oversizedSource, rejectedDestination, maximumBytes: 5));
    Assert(failure is InvalidDataException,
        "Un flux qui dépasse sa limite doit être rejeté pendant la copie, avant de remplir l’archive.");
    Assert(rejectedDestination.Length <= 5,
        "La copie doit s’arrêter à la limite au lieu d’écrire le bloc qui la dépasse.");

    using var emptySource = new MemoryStream(Array.Empty<byte>());
    using var emptyDestination = new MemoryStream();
    Assert(await CompleteBackupService.CopyAttachmentPayloadAsync(
            emptySource, emptyDestination, maximumBytes: 0) == 0,
        "Une pièce jointe vide doit rester valide même lorsque le quota restant est nul.");

    long cumulativeBytes = 0;
    BackupArchiveValidator.ValidateAttachmentSize(
        BackupArchiveValidator.MaximumExpandedEntryBytes, ref cumulativeBytes);
    BackupArchiveValidator.ValidateAttachmentSize(
        BackupArchiveValidator.MaximumExpandedEntryBytes, ref cumulativeBytes);
    Assert(cumulativeBytes == BackupArchiveValidator.MaximumExpandedArchiveBytes,
        "Le cumul doit accepter exactement la limite globale de l’archive.");

    var cumulativeFailure = await CaptureExceptionAsync(() =>
    {
        BackupArchiveValidator.ValidateAttachmentSize(1, ref cumulativeBytes);
        return Task.CompletedTask;
    });
    Assert(cumulativeFailure is InvalidDataException,
        "Le cumul des pièces jointes ne doit jamais dépasser la limite globale.");

    long overflowBytes = long.MaxValue;
    var overflowFailure = await CaptureExceptionAsync(() =>
    {
        BackupArchiveValidator.ValidateAttachmentSize(1, ref overflowBytes);
        return Task.CompletedTask;
    });
    Assert(overflowFailure is InvalidDataException,
        "Un dépassement arithmétique du cumul doit être rejeté explicitement.");
}

static async Task TestCompleteBackupRestoreFailsClosedAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    CompleteBackupService? service = null;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        var databasePath = Path.Combine(root, "ultimate-manager.db3");
        SeedBackupDatabase(databasePath);
        var before = CaptureBackupDatabase(databasePath);
        coordinator = CreateTestCoordinator(root);
        service = new CompleteBackupService(
            new UltimateManager.Infrastructure.Persistence.SqliteCompleteBackupSnapshotRepository(coordinator, new WorkspaceContextStub(Guid.NewGuid())),
            new ClientBackupStub(),
            new DynamicFieldValueSerializer());

        var failure = await CaptureExceptionAsync(async () => { _ = await service.PickAndRestoreAsync(); });
        Assert(failure is NotSupportedException, $"NotSupportedException attendue, obtenu {failure.GetType().Name}.");
        Assert(failure.Message == ICompleteBackupService.RestoreUnavailableMessage, "Le refus doit expliquer que la restauration est indisponible.");
        await service.DisposeAsync();
        service = null;

        var after = CaptureBackupDatabase(databasePath);
        Assert(before == after, "Une tentative de restauration refusée ne doit modifier aucune ligne préexistante.");
    }
    finally
    {
        if (service is not null)
        {
            await service.DisposeAsync();
        }

        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }

        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static void SeedBackupDatabase(string path)
{
    using var connection = new SQLite.SQLiteConnection(path);
    connection.CreateTable<Client>();
    connection.CreateTable<Workspace>();
    connection.CreateTable<EntityTemplate>();
    connection.CreateTable<BlockDefinition>();
    connection.CreateTable<FieldDefinition>();
    connection.CreateTable<EntityRecord>();
    connection.CreateTable<BlockInstance>();
    connection.CreateTable<FieldValue>();
    var now = DateTime.UtcNow;
    var workspace = new Workspace { Id = Guid.NewGuid(), Name = "Préexistant", CreatedAt = now };
    var template = new EntityTemplate { Id = Guid.NewGuid(), WorkspaceId = workspace.Id, Name = "Préexistant", CreatedAt = now, UpdatedAt = now };
    var block = new BlockDefinition { Id = Guid.NewGuid(), TemplateId = template.Id, Name = "Bloc", DisplayOrder = 0 };
    var field = new FieldDefinition { Id = Guid.NewGuid(), BlockDefinitionId = block.Id, Label = "Champ", FieldType = FieldType.ShortText };
    var client = new Client { Id = Guid.NewGuid(), FirstName = "Alice", LastName = "Test", City = "Paris", CreatedAt = now, UpdatedAt = now };
    var record = new EntityRecord { Id = Guid.NewGuid(), WorkspaceId = workspace.Id, TemplateId = template.Id, ExternalEntityId = client.Id, CreatedAt = now, UpdatedAt = now };
    var instance = new BlockInstance { Id = Guid.NewGuid(), EntityRecordId = record.Id, BlockDefinitionId = block.Id, Name = block.Name };
    var value = new FieldValue { Id = Guid.NewGuid(), EntityRecordId = record.Id, FieldDefinitionId = field.Id, ValueJson = "\"à conserver\"", UpdatedAt = now };
    connection.Insert(workspace);
    connection.Insert(template);
    connection.Insert(block);
    connection.Insert(field);
    connection.Insert(client);
    connection.Insert(record);
    connection.Insert(instance);
    connection.Insert(value);
}

static string CaptureBackupDatabase(string path)
{
    using var connection = new SQLite.SQLiteConnection(path);
    return JsonSerializer.Serialize(new
    {
        Clients = connection.Table<Client>().ToList().OrderBy(item => item.Id).ToArray(),
        Workspaces = connection.Table<Workspace>().ToList().OrderBy(item => item.Id).ToArray(),
        Templates = connection.Table<EntityTemplate>().ToList().OrderBy(item => item.Id).ToArray(),
        Blocks = connection.Table<BlockDefinition>().ToList().OrderBy(item => item.Id).ToArray(),
        Fields = connection.Table<FieldDefinition>().ToList().OrderBy(item => item.Id).ToArray(),
        Records = connection.Table<EntityRecord>().ToList().OrderBy(item => item.Id).ToArray(),
        Instances = connection.Table<BlockInstance>().ToList().OrderBy(item => item.Id).ToArray(),
        Values = connection.Table<FieldValue>().ToList().OrderBy(item => item.Id).ToArray()
    });
}
static Task TestConcurrentRecordLoadsNoDuplicatesAsync() => WithDynamicServiceAsync(async service =>
{
    var template = await service.CreateTemplateAsync("Fiche");
    var first = await service.AddBlockAsync(template.Template.Id, "Premier");
    await service.AddFieldAsync(first.Id, "A", FieldType.ShortText);
    var externalId = Guid.NewGuid();
    var record = await service.GetOrCreateRecordAsync(externalId, template.Template.Id);
    for (var index = 0; index < 4; index++)
    {
        await service.AddBlockAsync(template.Template.Id, $"Ajout {index}");
    }

    var loads = await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => service.GetRecordAsync(record.Record.Id)));
    Assert(loads.All(item => item is not null), "Un chargement concurrent a échoué.");
    var final = await service.GetRecordAsync(record.Record.Id);
    var definitionIds = final!.Blocks.Select(block => block.Block.BlockDefinitionId).ToList();
    Assert(definitionIds.Count == 5, $"5 instances attendues, obtenu {definitionIds.Count}.");
    Assert(definitionIds.Distinct().Count() == 5, "Doublons d'instances après chargements concurrents.");
    var viaGetOrCreate = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => service.GetOrCreateRecordAsync(externalId, template.Template.Id)));
    Assert(viaGetOrCreate.All(item => item.Record.Id == record.Record.Id && item.Blocks.Count == 5), "GetOrCreateRecordAsync concurrent a recréé ou dupliqué.");
});

static Task TestExistingInstancesPreservedAndBlockRenameAsync() => WithDynamicServiceAsync(async service =>
{
    var template = await service.CreateTemplateAsync("Fiche");
    var block = await service.AddBlockAsync(template.Template.Id, "Bloc");
    var field = await service.AddFieldAsync(block.Id, "Champ", FieldType.ShortText);
    var externalId = Guid.NewGuid();
    var record = await service.GetOrCreateRecordAsync(externalId, template.Template.Id);
    await service.SaveFieldValueAsync(record.Record.Id, field.Id, "\"valeur\"");
    var instanceBefore = record.Blocks.Single().Block.Id;

    var definition = (await service.GetTemplateAsync(template.Template.Id))!.Blocks.Single().Block;
    definition.Name = "Bloc renommé";
    await service.UpdateBlockAsync(definition);
    await service.AddBlockAsync(template.Template.Id, "Nouveau");

    var reloaded = await service.GetOrCreateRecordAsync(externalId, template.Template.Id);
    Assert(reloaded.Blocks.Count == 2, "Instance manquante non créée.");
    Assert(reloaded.Blocks.Any(item => item.Block.Id == instanceBefore), "L'instance existante a été remplacée.");
    Assert(ValueOf(reloaded, field.Id) == "\"valeur\"", "Valeur perdue après renommage du bloc.");
    var template2 = await service.GetTemplateAsync(template.Template.Id);
    Assert(template2!.Blocks.Any(item => item.Block.Id == block.Id && item.Block.Name == "Bloc renommé"), "Nom de bloc non modifié ou identité changée.");
});

static Task TestConcurrentGetOrCreateSingleRecordAsync() => WithDynamicServiceAsync(async service =>
{
    var template = await service.CreateTemplateAsync("Fiche");
    await service.AddBlockAsync(template.Template.Id, "A");
    await service.AddBlockAsync(template.Template.Id, "B");
    var externalId = Guid.NewGuid();
    var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => service.GetOrCreateRecordAsync(externalId, template.Template.Id)));
    Assert(results.Select(item => item.Record.Id).Distinct().Count() == 1, "Plusieurs fiches créées pour la même entité.");
    Assert(results.All(item => item.Blocks.Count == 2), "Nombre de blocs incorrect après création concurrente.");
    using var raw = new SQLite.SQLiteConnection(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3"));
    Assert(raw.Table<EntityRecord>().Count(item => item.ExternalEntityId == externalId) == 1, "Doublon d'EntityRecord en base.");
    Assert(raw.Table<BlockInstance>().Count() == 2, "Doublon de BlockInstance en base.");
});

static Task TestLegacyDuplicateAndOrphanInstancesAsync() => WithDynamicServiceAsync(async service =>
{
    var template = await service.CreateTemplateAsync("Fiche");
    var block = await service.AddBlockAsync(template.Template.Id, "Bloc");
    var field = await service.AddFieldAsync(block.Id, "Champ", FieldType.ShortText);
    var record = await service.CreateRecordAsync(template.Template.Id);
    await service.SaveFieldValueAsync(record.Record.Id, field.Id, "\"v\"");
    using (var raw = new SQLite.SQLiteConnection(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3")))
    {
        raw.Insert(new BlockInstance { Id = Guid.NewGuid(), EntityRecordId = record.Record.Id, BlockDefinitionId = block.Id, Name = "Doublon", DisplayOrder = 0 });
        raw.Insert(new BlockInstance { Id = Guid.NewGuid(), EntityRecordId = record.Record.Id, BlockDefinitionId = Guid.NewGuid(), Name = "Orphelin", DisplayOrder = 5 });
    }

    var loaded = await service.GetRecordAsync(record.Record.Id);
    Assert(loaded!.Blocks.Count == 1, $"Une seule instance attendue par définition, obtenu {loaded.Blocks.Count}.");
    Assert(ValueOf(loaded, field.Id) == "\"v\"", "Valeur perdue avec doublon historique.");
    using var check = new SQLite.SQLiteConnection(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3"));
    Assert(check.Table<BlockInstance>().Count() == 3, "La lecture ne doit rien supprimer.");
    Assert(check.Table<FieldValue>().Count() == 1, "Valeur supprimée.");
});

static async Task TestSaveAndReloadAfterRestartAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    var workspace = new WorkspaceContextStub(Guid.NewGuid());
    try
    {
        FileSystem.AppDataDirectory = root;
        var externalId = Guid.NewGuid();
        Guid templateId, fieldId, recordId;
        var firstCoordinator = CreateTestCoordinator(root);
        var first = CreateClientDynamicFormService(firstCoordinator, workspace);
        try
        {
            var template = await first.CreateTemplateAsync("Fiche");
            templateId = template.Template.Id;
            var block = await first.AddBlockAsync(templateId, "Ancien");
            fieldId = (await first.AddFieldAsync(block.Id, "Champ", FieldType.ShortText)).Id;
            var record = await first.GetOrCreateRecordAsync(externalId, templateId);
            recordId = record.Record.Id;
            await first.SaveFieldValueAsync(recordId, fieldId, "\"persisté\"");
            await first.AddBlockAsync(templateId, "Ajouté après");
        }
        finally
        {
            await first.DisposeAsync();
            await firstCoordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(firstCoordinator);
        }

        var secondCoordinator = CreateTestCoordinator(root);
        var second = CreateClientDynamicFormService(secondCoordinator, workspace);
        try
        {
            var reloaded = await second.GetOrCreateRecordAsync(externalId, templateId);
            Assert(reloaded.Record.Id == recordId, "Fiche recréée après redémarrage.");
            Assert(reloaded.Blocks.Count == 2, "Bloc ajouté après la fiche absent après redémarrage.");
            Assert(ValueOf(reloaded, fieldId) == "\"persisté\"", "Valeur non relû après redémarrage.");
        }
        finally
        {
            await second.DisposeAsync();
            await secondCoordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(secondCoordinator);
        }
    }
    finally
    {
        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static SqliteDynamicFormService CreateGenericDynamicFormService(
    ISqliteDatabase database,
    IWorkspaceContext workspace)
{
    var catalog = new UltimateManager.Infrastructure.Persistence.SqliteDynamicFormTemplateCatalog(database, workspace);
    var templateRepository = new UltimateManager.Infrastructure.Persistence.SqliteDynamicFormTemplateRepository(database, workspace, catalog);
    return new SqliteDynamicFormService(
        new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactSchemaInitializer(database, workspace),
        catalog,
        templateRepository,
        new UltimateManager.Infrastructure.Persistence.SqliteDynamicFormStructureRepository(database, workspace),
        new UltimateManager.Infrastructure.Persistence.SqliteDynamicFormBlockTemplateRepository(database, workspace),
        new UltimateManager.Infrastructure.Persistence.SqliteDynamicFormRecordRepository(database, workspace, catalog));
}

static SqliteClientDynamicFormService CreateClientDynamicFormService(
    ISqliteDatabase database,
    IWorkspaceContext workspace)
{
    var generic = CreateGenericDynamicFormService(database, workspace);
    var templateCatalog = new UltimateManager.Infrastructure.Persistence.SqliteDynamicFormTemplateCatalog(database, workspace);
    var templateRepository = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactTemplateRepository(database);
    var distributionRepository = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactTemplateDistributionRepository(database);
    return new SqliteClientDynamicFormService(
        generic,
        workspace,
        new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactDynamicFormBootstrapper(database, workspace),
        new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactDynamicFormRepository(database, workspace),
        new UltimateManager.Application.UseCases.CreateContactWithDraft(workspace,
            new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactDraftRepository(database, workspace)),
        new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactTemplateProvisioningRepository(database),
        new UltimateManager.Application.UseCases.SaveReusableContactTemplate(templateCatalog, templateRepository),
        new UltimateManager.Application.UseCases.ApplyReusableContactTemplate(templateCatalog, distributionRepository));
}

static SqliteClientService CreateClientService(
    ISqliteDatabase database,
    IWorkspaceContext workspace,
    IClientBackupService backup)
{
    var initializer = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactSchemaInitializer(database, workspace);
    var contacts = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactRepository(database, workspace);
    var deletion = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactDeletionRepository(database, workspace);
    var directory = new UltimateManager.Application.UseCases.ContactDirectory(initializer, contacts, deletion);
    var snapshots = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactBackupRepository(database, workspace);
    var backupOrchestrator = new SqliteClientBackupOrchestrator(snapshots, backup);
    return new SqliteClientService(directory, backupOrchestrator);
}

static SqliteClientDetailsPersistenceService CreateClientDetailsPersistenceService(
    ISqliteDatabase database,
    IWorkspaceContext workspace,
    IClientBackupService backup,
    IAutomaticBackupService automaticBackup)
{
    var contactDetailsRepository = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactDetailsRepository(database, workspace);
    var backupRepository = new UltimateManager.Infrastructure.Persistence.Contacts.SqliteContactBackupRepository(database, workspace);
    var useCase = new UltimateManager.Application.UseCases.SaveContactDetails(contactDetailsRepository, workspace);
    var orchestrator = new SqliteClientBackupOrchestrator(backupRepository, backup, automaticBackup);
    return new SqliteClientDetailsPersistenceService(useCase, orchestrator);
}

static async Task WithClientServiceAsync(Func<string, SqliteClientService, ClientBackupStub, Task> test)
{
    var root = CreateTemporaryDirectory();
    var path = Path.Combine(root, "clients.db3");
    var coordinator = new SQLiteDatabaseCoordinator(path);
    var workspace = new WorkspaceContextStub(Guid.NewGuid());
    var backup = new ClientBackupStub();
    var service = CreateClientService(coordinator, workspace, backup);
    var dynamicService = CreateClientDynamicFormService(coordinator, workspace);
    try
    {
        await dynamicService.GetTemplatesAsync();
        await test(path, service, backup);
    }
    finally
    {
        await dynamicService.DisposeAsync();
        try { await coordinator.DisposeAsync(); } catch { }
        DeleteTemporaryDirectory(root);
    }
}

static Client CreateClient(string firstName, string lastName, string city = "")
{
    var now = DateTime.UtcNow;
    return new Client
    {
        Id = Guid.NewGuid(),
        FirstName = firstName,
        LastName = lastName,
        City = city,
        CreatedAt = now,
        UpdatedAt = now
    };
}

static async Task WithCoordinatorAsync(Func<SQLiteDatabaseCoordinator, Task> test)
{
    var root = CreateTemporaryDirectory();
    var coordinator = new SQLiteDatabaseCoordinator(Path.Combine(root, "database.db3"));
    try
    {
        await test(coordinator);
    }
    finally
    {
        try { await coordinator.DisposeAsync(); } catch { }
        DeleteTemporaryDirectory(root);
    }
}

static async Task<Exception> CaptureExceptionAsync(Func<Task> operation)
{
    try
    {
        await operation();
    }
    catch (Exception exception)
    {
        return exception;
    }

    throw new InvalidOperationException("Une exception était attendue.");
}

static async Task AssertThrowsAsync<TException>(Func<Task> operation)
    where TException : Exception
{
    var exception = await CaptureExceptionAsync(operation);
    Assert(exception is TException, $"Exception attendue : {typeof(TException).Name}, obtenue : {exception.GetType().Name}.");
}

static TaskCompletionSource NewSignal()
{
    return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
}

static string CreateTemporaryDirectory()
{
    var path = Path.Combine(Path.GetTempPath(), "um-coordinator-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(path);
    return path;
}

static SQLiteDatabaseCoordinator CreateTestCoordinator(string root)
{
    var coordinator = new SQLiteDatabaseCoordinator(Path.Combine(root, "ultimate-manager.db3"));
    TestCoordinatorRegistry.Add(coordinator);
    return coordinator;
}

static void DeleteTemporaryDirectory(string path)
{
    if (Directory.Exists(path))
    {
        Directory.Delete(path, recursive: true);
    }
}

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

static Task TestDynamicAddressGpsCoordinatesEnforcePairAndBounds()
{
    var definition = new FieldDefinition
    {
        Id = Guid.NewGuid(),
        Label = "Adresse",
        FieldType = FieldType.Address
    };
    var serializer = new DynamicFieldValueSerializer();
    var field = new DynamicRecordFieldItem(definition, null, serializer)
    {
        Address = "Bruxelles, Belgique",
        Latitude = "50.8466",
        Longitude = "4.3517"
    };

    Assert(field.TryGetCoordinates(out var latitude, out var longitude) &&
        latitude == 50.8466d && longitude == 4.3517d,
        "Une paire GPS valide d'adresse doit être exposée.");

    var serialized = field.SerializeValue();
    using (var document = JsonDocument.Parse(serialized))
    {
        var root = document.RootElement;
        Assert(root.GetProperty("address").GetString() == "Bruxelles, Belgique",
            "La sérialisation d'une adresse doit conserver son libellé.");
        var location = root.GetProperty("location");
        Assert(location.ValueKind == JsonValueKind.Object &&
            location.GetProperty("latitude").GetDouble() == 50.8466d &&
            location.GetProperty("longitude").GetDouble() == 4.3517d,
            "La sérialisation d'une adresse doit conserver la paire GPS valide.");
    }

    var restored = new DynamicRecordFieldItem(
        definition,
        new FieldValue { FieldDefinitionId = definition.Id, ValueJson = serialized },
        serializer);
    Assert(restored.Address == "Bruxelles, Belgique" &&
        restored.Latitude == "50.8466" && restored.Longitude == "4.3517",
        "La réouverture d'une adresse doit restaurer le libellé et les deux coordonnées GPS.");

    const string legacyAddressJson = """
        {"Street":"Rue de la Loi","Number":"16","PostalCode":"1000","City":"Bruxelles","Country":"Belgique","Location":{"Latitude":50.8466,"Longitude":4.3517}}
        """;
    var restoredLegacy = new DynamicRecordFieldItem(
        definition,
        new FieldValue { FieldDefinitionId = definition.Id, ValueJson = legacyAddressJson },
        serializer);
    Assert(restoredLegacy.Address == "16 Rue de la Loi, 1000, Bruxelles, Belgique" &&
        restoredLegacy.Latitude == "50.8466" && restoredLegacy.Longitude == "4.3517",
        "La lecture d'une ancienne adresse structurée doit préserver son adresse recomposée et son point GPS.");

    field.Latitude = "50.8466";
    field.Longitude = "";
    Assert(!field.TryGetCoordinates(out _, out _) &&
        HasNoSerializedLocation(field.SerializeValue()),
        "Une adresse ne doit pas sérialiser une paire GPS incomplète.");

    field.Latitude = "90.0001";
    field.Longitude = "4.3517";
    Assert(!field.TryGetCoordinates(out _, out _) &&
        HasNoSerializedLocation(field.SerializeValue()),
        "Une adresse ne doit pas sérialiser une latitude hors limites.");

    field.Latitude = "50.8466";
    field.Longitude = "180.0001";
    Assert(!field.TryGetCoordinates(out _, out _) &&
        HasNoSerializedLocation(field.SerializeValue()),
        "Une adresse ne doit pas sérialiser une longitude hors limites.");

    field.Latitude = "";
    field.Longitude = "";
    Assert(!field.TryGetCoordinates(out _, out _) &&
        HasNoSerializedLocation(field.SerializeValue()),
        "Une adresse sans coordonnées ne doit pas être considérée comme ayant un point GPS.");

    return Task.CompletedTask;

    static bool HasNoSerializedLocation(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("location").ValueKind == JsonValueKind.Null;
    }
}

static Task TestGooglePlacesFailureClassification()
{
    Assert(GooglePlacesFailureClassifier.Classify(new InvalidOperationException("missing key")) == GooglePlacesFailureKind.Configuration,
        "Une configuration absente doit être identifiée explicitement.");
    Assert(GooglePlacesFailureClassifier.Classify(new GooglePlacesApiException("Places", System.Net.HttpStatusCode.Forbidden, "REQUEST_DENIED")) == GooglePlacesFailureKind.AccessDenied,
        "REQUEST_DENIED doit être classé comme un refus d'accès.");
    Assert(GooglePlacesFailureClassifier.Classify(new GooglePlacesApiException("Geocoding", System.Net.HttpStatusCode.OK, "PERMISSION_DENIED")) == GooglePlacesFailureKind.AccessDenied,
        "PERMISSION_DENIED doit être classé comme un refus d'accès.");
    Assert(GooglePlacesFailureClassifier.Classify(new GooglePlacesApiException("Places", System.Net.HttpStatusCode.OK, "OVER_QUERY_LIMIT")) == GooglePlacesFailureKind.QuotaExceeded,
        "OVER_QUERY_LIMIT doit être classé comme un dépassement de quota.");
    Assert(GooglePlacesFailureClassifier.Classify(new GooglePlacesApiException("Places", System.Net.HttpStatusCode.TooManyRequests, "RESOURCE_EXHAUSTED")) == GooglePlacesFailureKind.QuotaExceeded,
        "RESOURCE_EXHAUSTED doit être classé comme un dépassement de quota.");
    Assert(GooglePlacesFailureClassifier.Classify(new GooglePlacesApiException("Places", System.Net.HttpStatusCode.Unauthorized, "UNAUTHENTICATED")) == GooglePlacesFailureKind.AccessDenied,
        "UNAUTHENTICATED doit être classé comme un refus d'accès.");
    Assert(GooglePlacesFailureClassifier.Classify(new GooglePlacesApiException("Places", System.Net.HttpStatusCode.ServiceUnavailable, "UNAVAILABLE")) == GooglePlacesFailureKind.ServiceUnavailable,
        "UNAVAILABLE doit être classé comme une indisponibilité du service.");
    Assert(GooglePlacesFailureClassifier.Classify(new GooglePlacesApiException("Places", System.Net.HttpStatusCode.InternalServerError, "INTERNAL")) == GooglePlacesFailureKind.ServiceUnavailable,
        "INTERNAL doit être classé comme une indisponibilité du service.");
    Assert(GooglePlacesFailureClassifier.Classify(new GooglePlacesApiException("Places", System.Net.HttpStatusCode.BadRequest, "INVALID_ARGUMENT")) == GooglePlacesFailureKind.Configuration,
        "INVALID_ARGUMENT doit être classé comme un problème de configuration ou de requête.");
    Assert(GooglePlacesFailureClassifier.Classify(new GooglePlacesApiException("Places", System.Net.HttpStatusCode.GatewayTimeout, "DEADLINE_EXCEEDED")) == GooglePlacesFailureKind.ServiceUnavailable,
        "DEADLINE_EXCEEDED doit être classé comme une indisponibilité du service.");
    Assert(GooglePlacesFailureClassifier.Classify(new TaskCanceledException("request timed out", new TimeoutException())) == GooglePlacesFailureKind.NetworkUnavailable,
        "Un délai d’attente HTTP dépassé doit être présenté comme un problème de connexion.");
    Assert(GooglePlacesFailureClassifier.Classify(new HttpRequestException("rate limited", null, System.Net.HttpStatusCode.TooManyRequests)) == GooglePlacesFailureKind.QuotaExceeded,
        "HTTP 429 doit être classé comme un dépassement de quota.");
    Assert(GooglePlacesFailureClassifier.Classify(new HttpRequestException("forbidden", null, System.Net.HttpStatusCode.Forbidden)) == GooglePlacesFailureKind.AccessDenied,
        "HTTP 403 doit être classé comme un refus d'accès.");
    Assert(GooglePlacesFailureClassifier.Classify(new HttpRequestException("unauthorized", null, System.Net.HttpStatusCode.Unauthorized)) == GooglePlacesFailureKind.AccessDenied,
        "HTTP 401 doit être classé comme un refus d'accès.");
    Assert(GooglePlacesFailureClassifier.Classify(new HttpRequestException("network unavailable")) == GooglePlacesFailureKind.NetworkUnavailable,
        "Une erreur réseau sans statut HTTP doit être classée comme indisponibilité réseau.");
    Assert(GooglePlacesFailureClassifier.Classify(new HttpRequestException("upstream unavailable", null, System.Net.HttpStatusCode.BadGateway)) == GooglePlacesFailureKind.ServiceUnavailable,
        "Une réponse HTTP 5xx doit être classée comme indisponibilité du service.");
    Assert(GooglePlacesFailureClassifier.Classify(new HttpRequestException("not found", null, System.Net.HttpStatusCode.NotFound)) == GooglePlacesFailureKind.Unknown,
        "Une erreur HTTP non classée doit conserver le message de repli.");
    return Task.CompletedTask;
}

static async Task TestGooglePlacesRequiresApiKeyBeforeNetworkAccessAsync()
{
    using var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.OK)
    {
        Content = new StringContent("{\"suggestions\":[]}")
    });
    using var client = new HttpClient(handler);
    var provider = new GooglePlaceSearchProvider(client, string.Empty);
    var failure = await CaptureExceptionAsync(() => provider.SearchAsync("Bruxelles"));
    Assert(failure is InvalidOperationException &&
           GooglePlacesFailureClassifier.Classify(failure) == GooglePlacesFailureKind.Configuration,
        "Une clé Google absente doit produire une erreur de configuration explicite avant tout appel réseau.");
}

static async Task TestGooglePlacesRejectsInvalidCoordinatesAsync()
{
    var requestCount = 0;
    using (var handler = new StubHttpMessageHandler(_ =>
    {
        requestCount++;
        return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent("{\"id\":\"place-1\",\"location\":{\"latitude\":91,\"longitude\":4}}")
        };
    }))
    using (var client = new HttpClient(handler))
    {
        var provider = new GooglePlaceSearchProvider(client, "test-key-not-a-real-secret");
        var invalidResponse = await CaptureExceptionAsync(() => provider.GetLocationAsync("place-1"));
        Assert(invalidResponse is InvalidDataException,
            "Une réponse Places contenant une latitude hors limites doit être rejetée.");
    }

    using (var handler = new StubHttpMessageHandler(_ =>
    {
        requestCount++;
        return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent("{\"status\":\"ZERO_RESULTS\",\"results\":[]}")
        };
    }))
    using (var client = new HttpClient(handler))
    {
        var provider = new GooglePlaceSearchProvider(client, "test-key-not-a-real-secret");
        var invalidInput = await CaptureExceptionAsync(() => provider.ResolveAddressAsync(double.NaN, 4.0));
        Assert(invalidInput is ArgumentOutOfRangeException,
            "Une coordonnée NaN doit être rejetée avant l’appel réseau.");
        Assert(requestCount == 1, "Une coordonnée invalide ne doit déclencher aucune requête réseau.");
    }
}

static async Task TestGooglePlacesHttpFailuresAreExplicitAsync()
{
    using var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.Forbidden));
    using var client = new HttpClient(handler);
    var provider = new GooglePlaceSearchProvider(client, "test-key-not-a-real-secret");
    var exception = await CaptureExceptionAsync(() => provider.SearchAsync("Bruxelles"));
    Assert(exception is GooglePlacesApiException apiException &&
           apiException.StatusCode == System.Net.HttpStatusCode.Forbidden &&
           apiException.Operation == "Places autocomplete",
        "Un refus HTTP Places doit être exposé avec son statut et son opération, pas transformé en liste vide.");
}

static async Task TestGooglePlacesHttpErrorBodyPreservesServiceStatusAsync()
{
    using var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.Forbidden)
    {
        Content = new StringContent("{\"error\":{\"status\":\"PERMISSION_DENIED\"}}")
    });
    using var client = new HttpClient(handler);
    var provider = new GooglePlaceSearchProvider(client, "test-key-not-a-real-secret");
    var exception = await CaptureExceptionAsync(() => provider.SearchAsync("Bruxelles"));
    Assert(exception is GooglePlacesApiException apiException &&
           apiException.ServiceStatus == "PERMISSION_DENIED" &&
           GooglePlacesFailureClassifier.Classify(apiException) == GooglePlacesFailureKind.AccessDenied,
        "Le statut métier Google doit être conservé pour distinguer une clé refusée d’une panne HTTP générique.");
}

static async Task TestGoogleGeocodingServiceFailuresAreExplicitAsync()
{
    using var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.OK)
    {
        Content = new StringContent("{\"status\":\"REQUEST_DENIED\",\"results\":[]}")
    });
    using var client = new HttpClient(handler);
    var provider = new GooglePlaceSearchProvider(client, "test-key-not-a-real-secret");
    var exception = await CaptureExceptionAsync(() => provider.ResolveAddressAsync(50.8466, 4.3517));
    Assert(exception is GooglePlacesApiException apiException &&
           apiException.StatusCode == System.Net.HttpStatusCode.OK &&
           apiException.ServiceStatus == "REQUEST_DENIED",
        "Un refus métier du service Geocoding doit être distingué d'une recherche sans résultat.");
}

static async Task TestDebouncedOperationRunsOnlyLatestAsync()
{
    var scheduler = new DebouncedAsyncOperation();
    var calls = new List<string>();
    var first = scheduler.ScheduleAsync(
        _ =>
        {
            calls.Add("first");
            return Task.CompletedTask;
        },
        TimeSpan.FromMilliseconds(150));
    var second = scheduler.ScheduleAsync(
        _ =>
        {
            calls.Add("second");
            return Task.CompletedTask;
        },
        TimeSpan.FromMilliseconds(10));

    await Task.WhenAll(first, second);
    Assert(calls.SequenceEqual(["second"]),
        "Une nouvelle modification doit annuler l'opération en attente précédente.");

    var cancelled = scheduler.ScheduleAsync(
        _ =>
        {
            calls.Add("cancelled");
            return Task.CompletedTask;
        },
        TimeSpan.FromMilliseconds(100));
    scheduler.Cancel();
    await cancelled;
    Assert(calls.SequenceEqual(["second"]),
        "Une opération annulée explicitement ne doit pas être exécutée.");

    var concurrentSchedules = Enumerable.Range(0, 64)
        .Select(_ => Task.Run(async () =>
            await scheduler.ScheduleAsync(_ => Task.CompletedTask, TimeSpan.Zero)))
        .ToArray();
    await Task.WhenAll(concurrentSchedules);
}

static Task TestBlockTemplateDraftCloneRegeneratesIdentitiesAndPreservesOrder()
{
    var firstFieldId = Guid.NewGuid();
    var secondFieldId = Guid.NewGuid();
    var source = new BlockTemplateDefinition
    {
        Template = new BlockTemplate { Id = Guid.NewGuid(), BlockName = "Coordonnées" },
        Fields =
        [
            new BlockTemplateField
            {
                Id = secondFieldId,
                BlockTemplateId = Guid.NewGuid(),
                Label = "Téléphone",
                FieldType = FieldType.Phone,
                DisplayOrder = 20,
                OptionsJson = JsonSerializer.Serialize(new[] { "mobile" })
            },
            new BlockTemplateField
            {
                Id = firstFieldId,
                BlockTemplateId = Guid.NewGuid(),
                Label = "Nom",
                FieldType = FieldType.ShortText,
                DisplayOrder = 10,
                OptionsJson = "[]"
            }
        ]
    };
    var generatedIds = new Queue<Guid>(
        [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()]);
    var targetTemplateId = Guid.NewGuid();

    var clone = DynamicRecordBlockTemplateOperations.CreateDraftBlock(
        source, targetTemplateId, 3, () => generatedIds.Dequeue());

    Assert(clone.Block.Id != source.Template.Id && clone.Block.TemplateId == targetTemplateId,
        "La copie doit recevoir une nouvelle identité et appartenir au template cible.");
    Assert(clone.Block.Name == "Coordonnées" && clone.Block.DisplayOrder == 3,
        "Le nom du bloc source et l'ordre cible doivent être conservés.");
    Assert(clone.Fields.Select(field => field.Label).SequenceEqual(["Nom", "Téléphone"]),
        "Les champs doivent être copiés dans leur ordre d'affichage.");
    Assert(clone.Fields.All(field => field.BlockDefinitionId == clone.Block.Id) &&
           clone.Fields.Select(field => field.Id).Distinct().Count() == 2 &&
           !clone.Fields.Any(field => field.Id == firstFieldId || field.Id == secondFieldId),
        "Les champs copiés doivent avoir des identifiants neufs rattachés au nouveau bloc.");
    Assert(clone.Fields[0].FieldType == FieldType.ShortText &&
           clone.Fields[1].FieldType == FieldType.Phone &&
           clone.Fields[1].OptionsJson == JsonSerializer.Serialize(new[] { "mobile" }),
        "Le type et les options des champs doivent être conservés.");
    Assert(source.Fields.Select(field => field.Id).SequenceEqual([secondFieldId, firstFieldId]) &&
           source.Fields[0].DisplayOrder == 20,
        "La source réutilisable ne doit pas être modifiée par la copie.");

    return Task.CompletedTask;
}

static Task TestDraftTemplateMappingPreservesCapturedStructure()
{
    var templateId = Guid.NewGuid();
    var pageId = Guid.NewGuid();
    var blockId = Guid.NewGuid();
    var fieldId = Guid.NewGuid();
    var standaloneId = Guid.NewGuid();
    var optionsJson = JsonSerializer.Serialize(new[] { "mobile" });
    var plan = new DynamicRecordSnapshotCapturePlan(
        [
            new DynamicRecordSnapshotCaptureBlock(blockId, "Coordonnées", 2,
                [new DynamicRecordSnapshotCaptureField(fieldId, blockId, "Téléphone", nameof(FieldType.Phone), 1, optionsJson)])
        ],
        [
            new DynamicRecordSnapshotCaptureField(standaloneId, Guid.Empty, "Note", nameof(FieldType.Comment), 0, "[]")
        ]);
    var pages = new List<DynamicFormTemplatePage>
    {
        new(pageId, "Principal", 0, [])
    };

    var mapped = DynamicRecordDraftTemplateMapper.Create(templateId, "Brouillon", "Client", pages, plan);

    Assert(mapped.Template.Id == templateId && mapped.Template.Name == "Brouillon" &&
           mapped.Template.EntityType == "Client", "Les métadonnées du template doivent être conservées.");
    Assert(mapped.Pages.Count == 1 && mapped.Pages[0].Id == pageId,
        "Les pages du brouillon doivent être conservées.");
    Assert(mapped.Blocks.Count == 1 && mapped.Blocks[0].Block.Id == blockId &&
           mapped.Blocks[0].Block.Name == "Coordonnées" && mapped.Blocks[0].Block.DisplayOrder == 2,
        "La définition et l'ordre du bloc doivent être conservés.");
    Assert(mapped.Blocks[0].Fields.Single().Id == fieldId &&
           mapped.Blocks[0].Fields.Single().FieldType == FieldType.Phone &&
           mapped.Blocks[0].Fields.Single().OptionsJson == optionsJson,
        "Le mapping des champs de bloc doit conserver identité, type et options.");
    Assert(mapped.StandaloneFields.Single().Id == standaloneId &&
           mapped.StandaloneFields.Single().BlockDefinitionId == Guid.Empty &&
           mapped.StandaloneFields.Single().FieldType == FieldType.Comment,
        "Les champs autonomes doivent rester sans bloc et conserver leur type.");

    return Task.CompletedTask;
}

static Task TestDraftLayoutInitializationIsDeterministic()
{
    var blockId = Guid.NewGuid();
    var standaloneId = Guid.NewGuid();
    var pageId = Guid.NewGuid();
    var generatedPageId = Guid.NewGuid();

    var empty = DynamicRecordDraftLayoutOperations.CreateInitialPages(
        [], [blockId], [standaloneId], () => generatedPageId);
    Assert(empty.Count == 1 && empty[0].Id == generatedPageId && empty[0].Title == "Général",
        "Un brouillon sans page doit recevoir une page générale avec une identité déterministe.");
    Assert(empty[0].Items.Select(item => item.Type).SequenceEqual(["Block", "Field"]) &&
           empty[0].Items[0].BlockId == blockId && empty[0].Items[1].FieldId == standaloneId &&
           empty[0].Items.Select(item => item.DisplayOrder).SequenceEqual([0, 1]),
        "Les définitions doivent être placées une seule fois dans l'ordre bloc puis champ autonome.");

    var configured = new DynamicFormTemplatePage(pageId, "Personnalisée", 0,
        [new DynamicFormTemplatePageItem("Field", null, standaloneId, 0)]);
    var preserved = DynamicRecordDraftLayoutOperations.CreateInitialPages(
        [configured], [blockId], [standaloneId], () => generatedPageId);
    Assert(preserved.Count == 1 && preserved[0].Id == pageId &&
           preserved[0].Title == "Personnalisée" && preserved[0].Items.SequenceEqual(configured.Items),
        "Une disposition déjà configurée ne doit pas être reconstruite ni recevoir de définitions implicites.");

    var blank = new DynamicFormTemplatePage(pageId, "Vide", 0, []);
    var initialized = DynamicRecordDraftLayoutOperations.CreateInitialPages(
        [blank], [blockId], [standaloneId], () => generatedPageId);
    Assert(initialized[0].Items.Count == 2 &&
           initialized[0].Items[0].BlockId == blockId &&
           initialized[0].Items[1].FieldId == standaloneId,
        "Une disposition existante mais entièrement vide doit être initialisée avec toutes les définitions.");

    return Task.CompletedTask;
}

static Task TestListPageItemPersistsAsFirstClassObjectAsync() =>
    WithDynamicServiceAsync(async service =>
    {
        var created = await service.CreateTemplateAsync("Modèle avec liste Agenda");
        var page = created.Pages.Single();
        var configuredPage = page with
        {
            Items = [new DynamicFormTemplatePageItem("List", null, null, 0, null, "agenda")]
        };

        await service.UpdatePageLayoutAsync(created.Template.Id, [configuredPage]);
        var reloaded = await service.GetTemplateAsync(created.Template.Id)
            ?? throw new InvalidOperationException("Le modèle avec liste n’a pas pu être relu.");
        var item = reloaded.Pages.Single().Items.Single();

        Assert(item.Type == "List" && item.ObjectKey == "agenda" &&
               item.BlockId is null && item.FieldId is null,
            "Une liste Agenda doit être persistée comme élément de page autonome, jamais comme champ.");
    });

static Task TestPageDisplayResolutionIsScopedAndDeterministic()
{
    var pageOneId = Guid.NewGuid();
    var pageTwoId = Guid.NewGuid();
    var firstBlockId = Guid.NewGuid();
    var secondBlockId = Guid.NewGuid();
    var unplacedBlockId = Guid.NewGuid();
    var firstFieldId = Guid.NewGuid();
    var secondFieldId = Guid.NewGuid();
    var unplacedFieldId = Guid.NewGuid();

    var pages = new[]
    {
        new DynamicFormTemplatePage(pageOneId, "Principale", 0,
        [
            new DynamicFormTemplatePageItem("Field", null, firstFieldId, 2),
            new DynamicFormTemplatePageItem("Block", secondBlockId, null, 1),
            new DynamicFormTemplatePageItem("Block", firstBlockId, null, 0),
            // Duplicate and stale references must not produce duplicate or phantom UI items.
            new DynamicFormTemplatePageItem("Block", firstBlockId, null, 3),
            new DynamicFormTemplatePageItem("Block", Guid.NewGuid(), null, 4)
        ]),
        new DynamicFormTemplatePage(pageTwoId, "Secondaire", 1,
        [
            new DynamicFormTemplatePageItem("Field", null, secondFieldId, 0)
        ])
    };

    var visible = DynamicFormPageDisplayOperations.Resolve(
        pages, pageOneId,
        [firstBlockId, secondBlockId, unplacedBlockId],
        [firstFieldId, secondFieldId, unplacedFieldId]);

    Assert(visible.Select(item => $"{item.Type}:{item.DefinitionId}").SequenceEqual(
        [
            $"Block:{firstBlockId}",
            $"Block:{secondBlockId}",
            $"Field:{firstFieldId}",
            $"Block:{unplacedBlockId}",
            $"Field:{unplacedFieldId}"
        ]),
        "La page doit respecter son ordre, ignorer les doublons/références obsolètes et ajouter uniquement les définitions non affectées.");
    Assert(!visible.Any(item => item.DefinitionId == secondFieldId),
        "Un champ affecté à une autre page ne doit pas apparaître dans la page sélectionnée.");

    var agendaItem = new DynamicFormTemplatePageItem("List", null, null, 5, null, "agenda");
    var pagesWithList = new[]
    {
        pages[0] with { Items = pages[0].Items.Append(agendaItem).ToArray() },
        pages[1]
    };
    var withAgenda = DynamicFormPageDisplayOperations.Resolve(
        pagesWithList, pageOneId,
        [firstBlockId, secondBlockId, unplacedBlockId],
        [firstFieldId, secondFieldId, unplacedFieldId]);
    Assert(withAgenda.Any(item => item.Type == "List" && item.ObjectKey == "agenda"),
        "Une liste Agenda doit être résolue comme un élément de page autonome, sans être convertie en champ.");

    var withoutSelection = DynamicFormPageDisplayOperations.Resolve(
        pages, Guid.Empty, [firstBlockId, secondBlockId], [firstFieldId, secondFieldId]);
    Assert(withoutSelection.Select(item => item.DefinitionId).SequenceEqual(
        [firstBlockId, secondBlockId, firstFieldId, secondFieldId]),
        "Sans page sélectionnée, tous les blocs puis les champs autonomes doivent rester visibles.");

    return Task.CompletedTask;
}

static Task TestStructureRestoreMappingDetachesDefinitionsAndPreservesValues()
{
    var pageId = Guid.NewGuid();
    var blockId = Guid.NewGuid();
    var fieldId = Guid.NewGuid();
    var standaloneId = Guid.NewGuid();
    var sourceField = new FieldDefinition
    {
        Id = fieldId,
        BlockDefinitionId = blockId,
        Label = "Téléphone",
        FieldType = FieldType.Phone,
        DisplayOrder = 0,
        OptionsJson = JsonSerializer.Serialize(new[] { "mobile" })
    };
    var sourceStandalone = new FieldDefinition
    {
        Id = standaloneId,
        BlockDefinitionId = Guid.Empty,
        Label = "Note",
        FieldType = FieldType.Comment,
        DisplayOrder = 0,
        OptionsJson = "[]"
    };
    var template = new TemplateDefinition
    {
        Template = new EntityTemplate { Id = Guid.NewGuid(), Name = "Fiche", EntityType = "Client" },
        Pages = [new DynamicFormTemplatePage(pageId, "Principal", 0, [])],
        Blocks =
        [
            new BlockDefinitionModel
            {
                Block = new BlockDefinition { Id = blockId, Name = "Coordonnées", DisplayOrder = 0 },
                Fields = [sourceField]
            }
        ],
        StandaloneFields = [sourceStandalone]
    };
    var data = new DynamicRecordStructureSnapshotData(
        new DynamicRecordSnapshotCapturePlan(
            [
                new DynamicRecordSnapshotCaptureBlock(blockId, "Coordonnées", 0,
                    [new DynamicRecordSnapshotCaptureField(fieldId, blockId, "Téléphone", nameof(FieldType.Phone), 0, sourceField.OptionsJson)])
            ],
            [
                new DynamicRecordSnapshotCaptureField(standaloneId, Guid.Empty, "Note", nameof(FieldType.Comment), 0, "[]")
            ]),
        new Dictionary<Guid, string>
        {
            [fieldId] = JsonSerializer.Serialize("0123456789"),
            [standaloneId] = JsonSerializer.Serialize("À rappeler")
        },
        new HashSet<Guid> { blockId },
        Guid.NewGuid());

    var plan = DynamicRecordStructureRestoreMapper.Create(template, data);

    Assert(plan.Blocks.Count == 1 && plan.Blocks[0].IsUnlocked,
        "Le mapping doit conserver l'état déverrouillé du bloc.");
    Assert(plan.Blocks[0].Fields.Single().Definition.Id == fieldId &&
           plan.Blocks[0].Fields.Single().SerializedValue == JsonSerializer.Serialize("0123456789"),
        "Le champ de bloc doit retrouver sa définition et sa valeur sérialisée.");
    Assert(!ReferenceEquals(plan.Blocks[0].Fields.Single().Definition, sourceField),
        "La définition restaurée doit être détachée de la définition source de l'historique.");
    Assert(plan.StandaloneFields.Single().Definition.Id == standaloneId &&
           plan.StandaloneFields.Single().SerializedValue == JsonSerializer.Serialize("À rappeler") &&
           !ReferenceEquals(plan.StandaloneFields.Single().Definition, sourceStandalone),
        "Le champ autonome doit conserver sa valeur et recevoir une définition détachée.");
    Assert(plan.SelectedPageId == pageId,
        "Une page sélectionnée absente doit être remplacée par la première page disponible.");

    var lockedPlan = DynamicRecordStructureRestoreMapper.Create(template,
        new DynamicRecordStructureSnapshotData(
            new DynamicRecordSnapshotCapturePlan(
                [
                    new DynamicRecordSnapshotCaptureBlock(blockId, "Coordonnées", 0,
                        [new DynamicRecordSnapshotCaptureField(fieldId, blockId, "Téléphone", nameof(FieldType.Phone), 0, sourceField.OptionsJson)])
                ],
                [
                    new DynamicRecordSnapshotCaptureField(standaloneId, Guid.Empty, "Note", nameof(FieldType.Comment), 0, "[]")
                ]),
            new Dictionary<Guid, string>(),
            new HashSet<Guid>(),
            Guid.Empty));

    Assert(!lockedPlan.Blocks.Single().IsUnlocked,
        "Un bloc absent de l'ensemble des blocs déverrouillés doit être restauré verrouillé.");
    Assert(lockedPlan.Blocks.Single().Fields.Single().SerializedValue is null &&
           lockedPlan.StandaloneFields.Single().SerializedValue is null,
        "Une valeur absente du snapshot doit rester nulle, sans réutiliser une valeur de la fiche courante.");
    Assert(lockedPlan.SelectedPageId == pageId,
        "Un identifiant de page vide doit retomber sur la première page disponible.");

    return Task.CompletedTask;
}

static async Task TestDebouncedOperationCancelAwaitsInFlightOperationAsync()
{
    var scheduler = new DebouncedAsyncOperation();
    var started = NewSignal();
    var release = NewSignal();
    var execution = scheduler.ScheduleAsync(
        async _ =>
        {
            started.SetResult();
            await release.Task;
        },
        TimeSpan.Zero);

    await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
    var replacement = scheduler.ScheduleAsync(
        _ => Task.CompletedTask,
        TimeSpan.FromSeconds(30));
    var cancellation = scheduler.CancelAsync();
    Assert(!cancellation.IsCompleted,
        "Le flush doit attendre une sauvegarde déjà commencée, même si une nouvelle modification l'a remplacée.");

    release.SetResult();
    await cancellation.WaitAsync(TimeSpan.FromSeconds(5));
    await Task.WhenAll(execution, replacement);
}

static Task TestPageSelectionNormalizationIsDeterministic()
{
    var firstId = Guid.NewGuid();
    var secondId = Guid.NewGuid();
    var pages = new[]
    {
        new DynamicFormTemplatePage(secondId, "Deuxième", 8, []),
        new DynamicFormTemplatePage(firstId, "Première", 2, [])
    };

    var selected = DynamicFormPageSelectionOperations.Normalize(pages, secondId);
    Assert(selected.Pages.Select(page => page.Id).SequenceEqual(new[] { firstId, secondId }),
        "Les pages doivent être normalisées dans l'ordre d'affichage.");
    Assert(selected.Pages.Select(page => page.DisplayOrder).SequenceEqual(new[] { 0, 1 }),
        "Les positions des pages doivent être contiguës après normalisation.");
    Assert(selected.SelectedPageId == secondId,
        "Une page sélectionnée encore présente doit être conservée.");

    var fallback = DynamicFormPageSelectionOperations.Normalize(pages, Guid.NewGuid());
    Assert(fallback.SelectedPageId == firstId,
        "Une sélection obsolète doit retomber sur la première page normalisée.");

    var empty = DynamicFormPageSelectionOperations.Normalize([], Guid.NewGuid());
    Assert(empty.Pages.Count == 0 && empty.SelectedPageId == Guid.Empty,
        "Une liste vide doit produire une sélection vide.");

    return Task.CompletedTask;
}

sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => Task.FromResult(respond(request));
}


[SQLite.Table("Meetings")]
sealed class LegacyMeetingSeedRow
{
    public LegacyMeetingSeedRow() { }
    [SQLite.PrimaryKey] public Guid Id { get; set; }
    [SQLite.Indexed] public Guid WorkspaceId { get; set; }
    [SQLite.Indexed] public Guid? ContactId { get; set; }
    [SQLite.Indexed] public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool IsAllDay { get; set; }
    public string Location { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public MeetingStatus Status { get; set; } = MeetingStatus.Planned;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[SQLite.Table("Workspaces")]
sealed class LegacyWorkspace
{
    public LegacyWorkspace() { }
    [SQLite.PrimaryKey] public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

[SQLite.Table("EntityTemplates")]
sealed class LegacyEntityTemplate
{
    public LegacyEntityTemplate() { }
    [SQLite.PrimaryKey] public Guid Id { get; set; }
    [SQLite.Indexed] public Guid WorkspaceId { get; set; }
    public Guid? OwnerClientId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string EntityType { get; set; } = "Client";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[SQLite.Table("BlockDefinitions")]
sealed class LegacyBlockDefinition
{
    public LegacyBlockDefinition() { }
    [SQLite.PrimaryKey] public Guid Id { get; set; }
    [SQLite.Indexed] public Guid TemplateId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
}

[SQLite.Table("FieldDefinitions")]
sealed class LegacyFieldDefinition
{
    public LegacyFieldDefinition() { }
    [SQLite.PrimaryKey] public Guid Id { get; set; }
    [SQLite.Indexed] public Guid BlockDefinitionId { get; set; }
    public string Label { get; set; } = string.Empty;
    public int FieldType { get; set; }
    public int DisplayOrder { get; set; }
    public string OptionsJson { get; set; } = "[]";
}

[SQLite.Table("FieldValues")]
sealed class LegacyFieldValue
{
    public LegacyFieldValue() { }
    [SQLite.PrimaryKey] public Guid Id { get; set; }
    [SQLite.Indexed] public Guid EntityRecordId { get; set; }
    [SQLite.Indexed] public Guid FieldDefinitionId { get; set; }
    public string ValueJson { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
}

sealed class LegacyFieldMigrationResult
{
    public LegacyFieldMigrationResult() { }
    public Guid Id { get; set; }
    public Guid? BlockDefinitionId { get; set; }
    public Guid TemplateId { get; set; }
    public string Label { get; set; } = string.Empty;
}

[SQLite.Table("EntityRecords")]
sealed class LegacyEntityRecordWithExternalEntityId
{
    public LegacyEntityRecordWithExternalEntityId() { }
    [SQLite.PrimaryKey] public Guid Id { get; set; }
    [SQLite.Indexed] public Guid WorkspaceId { get; set; }
    [SQLite.Indexed] public Guid TemplateId { get; set; }
    [SQLite.Indexed] public Guid ExternalEntityId { get; set; }
    public string EntityType { get; set; } = "Client";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[SQLite.Table("EntityRecords")]
sealed class LegacyEntityRecord
{
    public LegacyEntityRecord() { }
    [SQLite.PrimaryKey] public Guid Id { get; set; }
    [SQLite.Indexed] public Guid WorkspaceId { get; set; }
    [SQLite.Indexed] public Guid TemplateId { get; set; }
    public string EntityType { get; set; } = "Client";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

sealed class LegacyTemplateMigrationResult
{
    public LegacyTemplateMigrationResult() { }
    public Guid? OwnerEntityId { get; set; }
    public string OwnerEntityType { get; set; } = string.Empty;
    public int IsReusable { get; set; }
    public int IsSystem { get; set; }
    public string PageLayoutJson { get; set; } = string.Empty;
}

sealed class MigrationValidationDatabaseStub : ISqliteDatabase
{
    public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task<T> ReadAsync<T>(Func<SQLite.SQLiteAsyncConnection, Task<T>> operation, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
    public Task ExecuteWriteAsync(Func<SQLite.SQLiteAsyncConnection, Task> operation, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
    public Task<T> ExecuteWriteAsync<T>(Func<SQLite.SQLiteAsyncConnection, Task<T>> operation, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
    public Task ExecuteTransactionAsync(Action<SQLite.SQLiteConnection> operation, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}

sealed class HarnessSqliteMigration(
    int version,
    string name,
    Action<SQLite.SQLiteConnection> apply) : UltimateManager.Infrastructure.Persistence.Migrations.ISqliteMigration
{
    public int Version { get; } = version;
    public string Name { get; } = name;
    public void Apply(SQLite.SQLiteConnection connection) => apply(connection);
}

sealed class ConcurrencyProbeContactBackupRepository : IContactBackupRepository
{
    private int _activeReads;
    private int _maximumConcurrentReads;

    public int MaximumConcurrentReads => Volatile.Read(ref _maximumConcurrentReads);

    public async Task<IReadOnlyList<UltimateManager.Application.Abstractions.ContactBackupSnapshot>>
        GetWorkspaceContactsAsync(CancellationToken cancellationToken = default)
    {
        var active = Interlocked.Increment(ref _activeReads);
        UpdateMaximum(active);
        try
        {
            await Task.Delay(30, cancellationToken);
            return [];
        }
        finally
        {
            Interlocked.Decrement(ref _activeReads);
        }
    }

    private void UpdateMaximum(int active)
    {
        while (true)
        {
            var current = Volatile.Read(ref _maximumConcurrentReads);
            if (active <= current)
                return;
            if (Interlocked.CompareExchange(ref _maximumConcurrentReads, active, current) == current)
                return;
        }
    }
}

sealed class WorkspaceSelectionStoreStub(Guid? selectedWorkspaceId) : IWorkspaceSelectionStore
{
    public Guid? SelectedWorkspaceId { get; private set; } = selectedWorkspaceId;

    public Guid? GetSelectedWorkspaceId() => SelectedWorkspaceId;

    public void SetSelectedWorkspaceId(Guid workspaceId) => SelectedWorkspaceId = workspaceId;
}

sealed class WorkspaceContextStub(Guid workspaceId) : IWorkspaceContext
{
    public Guid WorkspaceId { get; } = workspaceId;

    public Task EnsureInitializedAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}

[SQLite.Table("WorkspaceTags")]
sealed class WorkspaceTagMigrationProbe
{
    [SQLite.PrimaryKey]
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public int ColorIndex { get; set; }
}

[SQLite.Table("ClientTags")]
sealed class ClientTagMigrationProbe
{
    [SQLite.PrimaryKey]
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid ClientId { get; set; }
    public Guid TagId { get; set; }
    public int DisplayOrder { get; set; }
}

[SQLite.Table("Clients")]
sealed class LegacyClient
{
    [SQLite.PrimaryKey]
    public Guid Id { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string Address { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string Comment { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

static class TestCoordinatorRegistry
{
    private static readonly List<SQLiteDatabaseCoordinator> Coordinators = [];

    public static void Add(SQLiteDatabaseCoordinator coordinator) => Coordinators.Add(coordinator);

    public static void Remove(SQLiteDatabaseCoordinator coordinator) => Coordinators.Remove(coordinator);

    public static async Task DisposeAllAsync()
    {
        foreach (var coordinator in Coordinators)
        {
            try { await coordinator.DisposeAsync(); } catch { }
        }

        Coordinators.Clear();
    }
}
