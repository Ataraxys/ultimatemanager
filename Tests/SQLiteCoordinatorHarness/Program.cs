using SQLitePCL;
using System.Text.Json;
using System.IO.Compression;
using UltimateManager.Application.DynamicForms;
using UltimateManager.Application.Backups;
using UltimateManager.Domain.Clients;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;
using UltimateManager.SQLiteCoordinatorHarness;
using UltimateManager.Infrastructure.Persistence.Migrations;
using UltimateManager.Services;

raw.SetProvider(new SQLite3Provider_e_sqlite3());

var tests = new (string Name, Func<Task> Test)[]
{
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
    ("27_CLIENT_CRUD_QUEUES_AUTOMATIC_BACKUP", TestClientCrudQueuesAutomaticBackupAsync),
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
    ("44_WORKSPACE_ISOLATION_AND_CLIENT_CASCADE", TestWorkspaceIsolationAndClientCascadeAsync),
    ("45_LEGACY_CLIENT_SCHEMA_MIGRATION_IDEMPOTENT", TestLegacyClientSchemaMigrationIdempotentAsync),
    ("46_COMPLETE_BACKUP_WORKSPACE_SCOPE_AND_TEMP_CLEANUP", TestCompleteBackupWorkspaceScopeAndTempCleanupAsync),
    ("47_CLIENT_EDIT_SAVE_CREATES_DRAFT_ONCE_AND_LOADS_PERSISTED_TEMPLATE", TestClientEditSaveCreatesDraftOnceAsync),
    ("48_DYNAMIC_BLOCK_FIELD_DELETE_CASCADE", TestDynamicBlockFieldDeleteCascadeAsync),
    ("49_COMPLETE_BACKUP_FAILURE_CLEANS_TEMP", TestCompleteBackupFailureCleansTempAsync),
    ("82_COMPLETE_BACKUP_SNAPSHOT_FAILURE_PREVENTS_ARCHIVE_PUBLICATION", TestCompleteBackupSnapshotFailurePreventsArchivePublicationAsync),
    ("50_MISSING_CLIENT_TEMPLATE_RECOVERY_PRESERVES_DATA", TestMissingClientTemplateRecoveryPreservesDataAsync),
    ("51_CROSS_WORKSPACE_TEMPLATE_REFERENCE_REJECTED", TestCrossWorkspaceTemplateReferenceRejectedAsync),
    ("52_MISSING_CLIENT_RECORD_CREATES_CLIENT_TEMPLATE", TestMissingClientRecordCreatesClientTemplateAsync),
    ("53_CONCURRENT_CLIENT_TEMPLATE_CREATION_SINGLE_RECORD", TestConcurrentClientTemplateCreationSingleRecordAsync),
    ("54_EXISTING_CLIENT_DYNAMIC_RECORD_LOADS_AND_SAVES", TestExistingClientDynamicRecordLoadsAndSavesAsync),
    ("55_CLIENT_DETAILS_MAP_LOCATION_SAVES_TO_CLIENT", TestClientDetailsMapLocationSavesToClientAsync),
    ("56_CLIENT_DETAILS_DYNAMIC_FIELD_TYPES_ROUND_TRIP", TestClientDetailsDynamicFieldTypesRoundTripAsync),
    ("57_CLIENT_DETAILS_COMMENT_TEST_REOPEN", TestClientDetailsCommentTestReopenAsync),
    ("58_CLIENT_ADDED_BLOCK_FIELDS_SAVE_AND_REOPEN", TestClientAddedBlockFieldsSaveAndReopenAsync),
    ("59_CLIENT_STARTER_TEMPLATE_ADDRESS_AND_DELETE", TestClientStarterTemplateAddressAndDeleteAsync),
    ("60_DELETE_BLOCK_REMOVES_FIELD_VALUES_BY_ID", TestDeleteBlockRemovesFieldValuesByIdAsync),
    ("61_SYSTEM_TEMPLATE_AND_BULK_PROPAGATION", TestSystemTemplateAndBulkPropagationAsync),
    ("62_BLOCK_TEMPLATE_ROUND_TRIP_AND_CLONE", TestBlockTemplateRoundTripAndCloneAsync),
    ("63_TEMPLATE_APPLIES_ONLY_TO_SELECTED_CLIENTS", TestTemplateAppliesOnlyToSelectedClientsAsync),
    ("64_CLIENT_IDENTITY_AND_TAGS", TestClientIdentityAndTags),
    ("65_DYNAMIC_FIELD_TYPE_CHANGE_PRESERVES_VALUE", TestDynamicFieldTypeChangePreservesValueAsync),
    ("66_MEETING_CRUD_AND_CONTACT_DETACH", TestMeetingCrudAndContactDetachAsync),
    ("67_MEETING_OBJECT_LOADS_EXISTING_CONTACT_MEETINGS", TestMeetingsObjectLoadsExistingContactMeetingsAsync),
    ("68_BLANK_LABEL_FIELDS_KEEP_VALUES_BY_LOGICAL_ID", TestBlankLabelPropagationUsesStableIdsAsync),
    ("69_LEGACY_FIELD_SCHEMA_MIGRATES_LOGICAL_ID", TestLegacyFieldLogicalIdMigrationAsync),
    ("70_DYNAMIC_FORM_INITIALIZATION_WAITS_FOR_WORKSPACE", TestDynamicFormWaitsForWorkspaceInitializationAsync),
    ("71_DUPLICATE_LEGACY_FIELD_VALUES_DO_NOT_CRASH_LOAD", TestDuplicateLegacyFieldValuesDoNotCrashLoadAsync),
    ("72_AMBIGUOUS_LEGACY_BLANK_FIELDS_BLOCK_DATA_LOSS", TestAmbiguousLegacyBlankFieldsBlockDataLossAsync),
    ("73_CLEAN_ARCHITECTURE_DEPENDENCY_DIRECTION", TestCleanArchitectureDependencyDirection),
    ("74_APPLICATION_DYNAMIC_FORM_COMMANDS_ATOMIC_AND_WORKSPACE_SCOPED", TestApplicationDynamicFormCommandsAsync),
    ("75_APPLICATION_DYNAMIC_RECORD_LIFECYCLE_IDEMPOTENT_AND_WORKSPACE_SCOPED", TestApplicationDynamicRecordLifecycleAsync),
    ("76_APPLICATION_TEMPLATE_DELETE_SAFE_AND_WORKSPACE_SCOPED", TestApplicationTemplateDeleteAsync),
    ("77_APPLICATION_TEMPLATE_PROPAGATION_PRESERVES_VALUES_AND_CREATES_MISSING_RECORDS", TestApplicationTemplatePropagationAsync),
    ("78_APPLICATION_CLIENT_DRAFT_CREATE_ATOMIC_WORKSPACE_REMAP_AND_ROLLBACK", TestApplicationClientDraftCreationAsync),
    ("79_INFRASTRUCTURE_CLIENT_SNAPSHOT_JSON_ROUNDTRIP_ATOMIC_REPLACE_AND_CANCEL", TestClientSnapshotWriterAsync),
    ("80_ZIP_ARCHIVE_WRITER_ATOMIC_PUBLICATION", TestZipBackupArchiveWriterAsync),
    ("81_LOCAL_BACKUP_ATTACHMENT_READER", TestLocalBackupAttachmentReaderAsync),
    ("83_AUTOMATIC_BACKUP_RETRIES_TRANSIENT_FAILURES", TestAutomaticBackupRetriesTransientFailuresAsync),
    ("84_ACTIVE_DYNAMIC_FORM_INITIALIZER_MIGRATES_LEGACY_LOGICAL_ID", TestActiveDynamicFormInitializerMigratesLegacyLogicalIdAsync),
    ("85_ACTIVE_WORKSPACE_INITIALIZER_MIGRATES_DEFAULT_TEMPLATE_ID", TestActiveWorkspaceInitializerMigratesDefaultTemplateIdAsync),
    ("86_ACTIVE_DYNAMIC_FORM_INITIALIZER_MIGRATES_LEGACY_TEMPLATE_OWNERSHIP", ActiveDynamicFormTemplateMigrationTests.LegacyTemplateOwnershipIsPreservedAsync),
    ("87_ACTIVE_MEETING_INITIALIZER_MIGRATES_LEGACY_REMINDER_COLUMNS", ActiveMeetingSchemaMigrationTests.LegacyMeetingsReceiveReminderColumnsAsync),
    ("88_SQLITE_MIGRATION_RUNNER_FAIL_CLOSED_AND_ATOMIC", SqliteMigrationRunnerTests.RunnerIsAtomicAndRejectsUnknownLegacySchemasAsync),
    ("89_RECONSTRUCTED_HISTORICAL_SQLITE_GENERATION_MIGRATES_WITHOUT_DATA_LOSS", HistoricalSqliteSchemaFixtureTests.ReconstructedLegacyGenerationMigratesWithoutLosingDataAsync),
    ("90_PARTIALLY_MIGRATED_CLIENT_SCHEMA_RESUMES_WITHOUT_DATA_LOSS", PartialSqliteInitializationTests.PartiallyMigratedClientSchemaResumesWithoutLosingDataAsync),
    ("91_PARTIALLY_MIGRATED_DYNAMIC_FORM_SCHEMA_RESUMES", PartialSchemaRecoveryTests.PartiallyMigratedDynamicFormSchemaResumesAsync),
    ("92_PARTIALLY_MIGRATED_MEETING_SCHEMA_RESUMES", PartialSchemaRecoveryTests.PartiallyMigratedMeetingSchemaResumesAsync),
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

Console.WriteLine($"RESULT failed={failed}");
return failed == 0 ? 0 : 1;

static async Task TestConcurrentInitializationAsync()
{
    await WithCoordinatorAsync(async coordinator =>
    {
        await Task.WhenAll(
            Enumerable.Range(0, 2).Select(_ => coordinator.InitializeAsync()));
    });
}

static async Task TestActiveWorkspaceInitializerMigratesDefaultTemplateIdAsync()
{
    var root = CreateTemporaryDirectory();
    var databasePath = Path.Combine(root, "workspace-legacy.db3");
    var coordinator = new SQLiteDatabaseCoordinator(databasePath);
    var workspaceId = Guid.NewGuid();
    var settings = new WorkspaceSettingsStub();
    try
    {
        await coordinator.ExecuteWriteAsync(async connection =>
        {
            await connection.ExecuteAsync("CREATE TABLE Workspaces (Id TEXT NOT NULL PRIMARY KEY, Name TEXT NOT NULL, CreatedAt TEXT NOT NULL);");
            await connection.ExecuteAsync("INSERT INTO Workspaces (Id, Name, CreatedAt) VALUES (?, ?, ?);",
                workspaceId.ToString(), "Espace historique", DateTime.UtcNow.ToString("O"));
        });
        settings.ActiveWorkspaceId = workspaceId;
        var context = new LocalWorkspaceContext(coordinator, settings);
        await context.EnsureInitializedAsync();
        await context.EnsureInitializedAsync();
        var columns = await coordinator.ReadAsync(connection => connection.GetTableInfoAsync("Workspaces"));
        Assert(columns.Any(column => column.Name == nameof(Workspace.DefaultTemplateId)),
            "L'initialiseur Workspace actif doit ajouter DefaultTemplateId aux anciennes bases.");
        var persisted = await coordinator.ReadAsync(connection => connection.FindAsync<Workspace>(workspaceId));
        Assert(persisted is not null && persisted.Name == "Espace historique",
            "La migration Workspace doit préserver l'espace historique existant.");
        Assert(context.WorkspaceId == workspaceId && settings.ActiveWorkspaceId == workspaceId,
            "L'initialiseur doit conserver l'identifiant du Workspace actif.");
        var count = await coordinator.ReadAsync(connection => connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Workspaces;"));
        Assert(count == 1, "La migration idempotente ne doit pas créer un Workspace supplémentaire.");
    }
    finally
    {
        await coordinator.DisposeAsync();
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestAutomaticBackupRetriesTransientFailuresAsync()
{
    var backup = new FlakyCompleteBackupService(failuresBeforeSuccess: 2);
    using var service = new AutomaticBackupService(backup, Microsoft.Extensions.Logging.Abstractions.NullLogger<AutomaticBackupService>.Instance);
    await service.SaveAfterChangeAsync();
    await backup.Completed.Task.WaitAsync(TimeSpan.FromSeconds(20));
    Assert(backup.AttemptCount == 3,
        $"La sauvegarde doit réessayer après deux échecs transitoires puis réussir; tentatives observées : {backup.AttemptCount}.");
}

static async Task TestLocalBackupAttachmentReaderAsync()
{
    var root = CreateTemporaryDirectory();
    var sourcePath = Path.Combine(root, "document.bin");
    var content = new byte[] { 0, 1, 2, 128, 255 };
    var reader = new UltimateManager.Infrastructure.Backups.LocalBackupAttachmentReader();
    try
    {
        await File.WriteAllBytesAsync(sourcePath, content);
        await using var destination = new MemoryStream();
        await reader.CopyToAsync(sourcePath, "nom-affiché.pdf", destination);
        Assert(destination.ToArray().SequenceEqual(content),
            "Le lecteur de pièce jointe doit copier exactement le contenu du fichier.");

        var missingPath = Path.Combine(root, "absent.bin");
        var exception = await CaptureExceptionAsync(async () =>
        {
            await using var ignored = new MemoryStream();
            await reader.CopyToAsync(missingPath, "nom historique.pdf", ignored);
        });
        Assert(exception is FileNotFoundException missing &&
               missing.Message.Contains("nom historique.pdf", StringComparison.Ordinal) &&
               missing.FileName == missingPath,
            "Un fichier absent doit remonter son nom métier et son chemin, sans produire de contenu.");
    }
    finally
    {
        DeleteTemporaryDirectory(root);
    }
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

static Task TestCloseFailureInjectionAsync()
{
    throw new NotSupportedException("CloseAsync n'est pas injectable sans seam de test.");
}

static Task TestReleaseFailureInjectionAsync()
{
    throw new NotSupportedException("La libération interne n'est pas injectable sans réflexion ou seam dédié.");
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
    await WithClientServiceAsync(async (_, service, _) =>
    {
        await Task.WhenAll(service.GetAllAsync(), service.GetAllAsync(), service.SearchAsync("client"));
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
    await WithClientServiceAsync(async (_, service, _) =>
    {
        var client = CreateClient("Alan", "Turing");
        await service.CreateAsync(client);
        await service.DeleteAsync(client.Id);
        Assert(await service.GetByIdAsync(client.Id) is null, "Le client supprimé est encore lisible.");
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
    var fields = typeof(SqliteClientService).GetFields(
        System.Reflection.BindingFlags.Instance |
        System.Reflection.BindingFlags.NonPublic |
        System.Reflection.BindingFlags.Public);
    Assert(fields.All(field => field.FieldType != typeof(SQLite.SQLiteAsyncConnection)), "SqliteClientService contient encore une connexion indépendante.");
    var constructor = typeof(SqliteClientService).GetConstructor([typeof(ISqliteDatabase), typeof(IWorkspaceContext), typeof(IAutomaticBackupService)]);
    Assert(constructor is not null, "Le constructeur doit dépendre du port de sauvegarde automatique.");
    return Task.CompletedTask;
}

static async Task TestClientCrudQueuesAutomaticBackupAsync()
{
    await WithClientServiceAsync(async (_, service, backup) =>
    {
        var client = CreateClient("Dorothy", "Vaughan");
        backup.RegenerationException = new IOException("Échec simulé du snapshot secondaire.");
        await service.CreateAsync(client);
        Assert((await service.GetByIdAsync(client.Id)) is not null,
            "La création SQLite doit réussir indépendamment du snapshot JSON.");
        client.City = "Hampton";
        await service.UpdateAsync(client);
        Assert((await service.GetByIdAsync(client.Id))?.City == "Hampton",
            "La modification SQLite doit réussir indépendamment du snapshot JSON.");
        await service.DeleteAsync(client.Id);
        Assert(await service.GetByIdAsync(client.Id) is null,
            "La suppression SQLite doit réussir indépendamment du snapshot JSON.");
        Assert(backup.SaveRequestCount == 3 && backup.RegenerationCount == 0,
            "Chaque mutation doit seulement mettre en file une sauvegarde automatique, sans régénérer le snapshot inline.");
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
        await coordinator.ExecuteWriteAsync(connection => connection.CreateTableAsync<ClientRow>());
        var historical = CreateClient("Hedy", "Lamarr");
        historical.WorkspaceId = Guid.Empty;
        await coordinator.ExecuteWriteAsync(connection => connection.InsertAsync(ClientMapper.ToRow(historical)));
        var service = new SqliteClientService(coordinator, workspace, backup);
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
    SqliteDynamicFormService? service = null;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        service = new SqliteDynamicFormService(coordinator, new WorkspaceContextStub(Guid.NewGuid()));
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
    SqliteDynamicFormService? service = null;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        service = new SqliteDynamicFormService(coordinator, workspace);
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
        async Task<(int Clients, int Templates, int Records, int Blocks, int Fields, int Values)> ReadCountsAsync() =>
            await coordinator.ReadAsync(async connection => (
                await connection.Table<ClientRow>().CountAsync(),
                await connection.Table<EntityTemplate>().CountAsync(),
                await connection.Table<EntityRecord>().CountAsync(),
                await connection.Table<BlockDefinition>().CountAsync(),
                await connection.Table<FieldDefinition>().CountAsync(),
                await connection.Table<FieldValue>().CountAsync()));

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
            Assert(privateTemplate is not null && privateTemplate.OwnerClientId == client.Id && !privateTemplate.IsReusable,
                "La création doit persister un template privé, distinct du catalogue réutilisable.");
        }

        await AssertThrowsAsync<InvalidOperationException>(() => service.CreateClientWithDraftAsync(
            client,
            draft,
            new Dictionary<Guid, string> { [fieldId] = "\"ne pas enregistrer\"" }));
        var countsAfterDuplicate = await ReadCountsAsync();
        var templatesAfterDuplicate = await service.GetTemplatesAsync();
        Assert(templatesAfterDuplicate.Count == templatesAfter.Count, "L'échec d'une création dupliquée a laissé un modèle réutilisable orphelin.");
        var existing = await service.GetRecordForExternalEntityAsync(client.Id)
            ?? throw new InvalidOperationException("Le record initial a disparu après le rejet du doublon.");
        Assert(existing.Record.Id == created.Record.Id, "Le rejet du doublon a modifié le record existant.");
        Assert(countsAfterDuplicate == await ReadCountsAsync(),
            "La répétition avec le même ID de client ne doit créer aucune ligne supplémentaire.");

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var countsBeforeCancellation = await ReadCountsAsync();
        await AssertThrowsAsync<OperationCanceledException>(() => service.CreateClientWithDraftAsync(
            CreateClient("Annulé", "Contact"),
            draft,
            new Dictionary<Guid, string>(),
            cancellation.Token));
        Assert(await ReadCountsAsync() == countsBeforeCancellation,
            "Une annulation avant écriture ne doit modifier aucune table.");

        var rollbackClient = CreateClient("Rollback", "Test");
        var invalidDraft = new TemplateDefinition
        {
            Template = new EntityTemplate { Id = Guid.NewGuid(), Name = "Brouillon invalide", EntityType = "Client" },
            Blocks = [new BlockDefinitionModel { Block = new BlockDefinition { Id = Guid.NewGuid(), Name = null!, DisplayOrder = 0 } }]
        };
        var countsBeforeFailure = await ReadCountsAsync();
        _ = await CaptureExceptionAsync(() => service.CreateClientWithDraftAsync(rollbackClient, invalidDraft, new Dictionary<Guid, string>()));
        var rollbackArtifacts = await coordinator.ReadAsync(async connection =>
            new
            {
                Client = await connection.Table<ClientRow>().Where(item => item.Id == rollbackClient.Id).FirstOrDefaultAsync(),
                TemplateCount = await connection.Table<EntityTemplate>().CountAsync(),
                Record = await connection.Table<EntityRecord>().Where(record => record.ExternalEntityId == rollbackClient.Id).FirstOrDefaultAsync()
            });
        var countsAfterFailure = await ReadCountsAsync();
        Assert(rollbackArtifacts.Client is null, "Le rollback a laissé le client inséré.");
        Assert(rollbackArtifacts.TemplateCount == templatesAfter.Count + 1,
            "Le rollback a laissé le template privé inséré.");
        Assert(rollbackArtifacts.Record is null, "Le rollback a laissé le record inséré.");
        Assert(countsAfterFailure == countsBeforeFailure,
            "L'échec en cours de transaction doit annuler le client, le template, le record et toutes les lignes de structure.");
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
    var applicationForms = new DynamicFormApplicationTestDouble();
    var viewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
        applicationForms,
        applicationForms,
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
    Assert(fieldsB.Single(field => field.Label == " eMaIl ").Value == "qa@example.test", "La valeur compatible ne suit pas le champ renommé par casse/espaces.");
    Assert(fieldsB.Single(field => field.Label == "Nom").Value == "Client A", "La valeur compatible n'a pas été conservée pour le second champ.");

    var ambiguousTemplate = CreateDraftTemplate("C", ("Email", FieldType.Email), (" email ", FieldType.Email));
    await viewModel.LoadDraftAsync(ambiguousTemplate);
    Assert(viewModel.Blocks.SelectMany(block => block.Fields).All(field => string.IsNullOrEmpty(field.Value)),
        "Les champs ambigus du template cible ne doivent pas recevoir une valeur transférée.");
    Assert(service.PersistenceWrites == 0 && service.PersistedTemplates.Count == 0 && service.PersistedRecords.Count == 0,
        "La sélection/changement de template ne doit pas écrire en base.");

    viewModel.ResetDraft();
    Assert(viewModel.Blocks.Count == 0, "L'annulation doit vider le brouillon en mémoire.");
    Assert(service.PersistenceWrites == 0 && service.PersistedTemplates.Count == 0 && service.PersistedRecords.Count == 0,
        "L'annulation d'un brouillon doit laisser les données persistantes intactes.");
}

static async Task TestClientEditSaveCreatesDraftOnceAsync()
{
    var formService = new DynamicFormServiceStub();
    var actualTemplateId = Guid.NewGuid();
    var applicationForms = new DynamicFormApplicationTestDouble { NextCreatedTemplateId = actualTemplateId };
    var recordViewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
        applicationForms,
        applicationForms,
        new DynamicFieldValueSerializer(),
        new MapProviderStub(),
        new AutomaticBackupStub());
    var viewModel = new UltimateManager.ViewModels.ClientEditViewModel(
        new ClientServiceStub(),
        new MapProviderStub(),
        applicationForms,
        applicationForms,
        recordViewModel);
    var template = CreateDraftTemplate("Default", ("Email", FieldType.Email));

    await recordViewModel.LoadDraftAsync(template);
    viewModel.Load(null);
    // Load creates the new client state; the form draft is attached as it is in the page workflow.
    viewModel.Identity = "Test Client";
    viewModel.TagsText = "prospect, test";

    var saved = await viewModel.SaveAsync();

    Assert(saved, "SaveAsync a refusé la création d'un client valide.");
    Assert(applicationForms.DraftCreationCalls == 1, "La commande Application atomique doit être appelée exactement une fois.");
    Assert(applicationForms.GetOrCreateRecordCalls == 1,
        "Le record du template persisté doit être récupéré une seule fois après création.");
    Assert(recordViewModel.TemplateId == actualTemplateId,
        $"Le ViewModel a rechargé {recordViewModel.TemplateId} au lieu du template persisté {actualTemplateId}.");
    Assert(viewModel.IsEditing, "Le ViewModel doit passer en mode édition après la création.");
}

static async Task TestExistingClientDynamicRecordLoadsAndSavesAsync()
{
    var formService = new DynamicFormServiceStub();
    var template = CreateDraftTemplate("Fiche existante", ("Information", FieldType.ShortText));
    formService.TemplateDefinitions.Add(template);
    var blockDefinition = template.Blocks.Single();
    var fieldDefinition = blockDefinition.Fields.Single();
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
    var applicationForms = new DynamicFormApplicationTestDouble();
    applicationForms.Seed(template, record);

    var clientService = new ClientServiceStub();
    var editRecordViewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
        applicationForms,
        applicationForms,
        new DynamicFieldValueSerializer(),
        new MapProviderStub(),
        new AutomaticBackupStub());
    var editViewModel = new UltimateManager.ViewModels.ClientEditViewModel(
        clientService,
        new MapProviderStub(),
        applicationForms,
        applicationForms,
        editRecordViewModel);
    editViewModel.Load(client, structureEditing: true);
    await editViewModel.LoadTemplateSelectionAsync(client.Id);

    Assert(formService.GetOrCreateCalls == 0 && applicationForms.GetOrCreateRecordCalls == 0,
        "Le chargement d’une fiche existante ne doit pas refaire une sélection get-or-create.");
    editRecordViewModel.Blocks.Single().Fields.Single().Value = "modifiée depuis l’édition";
    Assert(await editViewModel.SaveDynamicAsync(), "La fiche existante n’a pas pu être sauvegardée depuis l’édition.");
    Assert(applicationForms.LastSavedRecordId == recordId,
        "L’édition doit sauvegarder le record déjà sélectionné.");
    var savedValueJson = applicationForms.LastSavedFieldValues?.GetValueOrDefault(fieldDefinition.Id);
    Assert(savedValueJson is not null && new DynamicFieldValueSerializer().DeserializeTextValue(savedValueJson) == "modifiée depuis l’édition",
        "La valeur modifiée n’a pas été transmise au stockage.");
}

static async Task TestClientDetailsMapLocationSavesToClientAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteDynamicFormService? formService = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        coordinator = CreateTestCoordinator(root);
        formService = new SqliteDynamicFormService(coordinator, workspace);
        var clientService = new SqliteClientService(coordinator, workspace, new ClientBackupStub());
        var serializer = new DynamicFieldValueSerializer();
        var detailsPersistenceService = new SqliteClientDetailsPersistenceService(
            coordinator,
            workspace,
            new AutomaticBackupStub());
        var (formQueries, formCommands) = CreateDynamicFormPorts(coordinator, workspace);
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
            formQueries, formCommands, serializer, mapProvider, new AutomaticBackupStub());
        var viewModel = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService,
            formQueries,
            formCommands,
            recordViewModel,
            mapProvider,
            detailsPersistenceService);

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

        var reopenedRecordViewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
            formQueries, formCommands, serializer, mapProvider, new AutomaticBackupStub());
        var reopenedViewModel = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService,
            formQueries,
            formCommands,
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

static async Task TestClientDetailsDynamicFieldTypesRoundTripAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteDynamicFormService? formService = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        coordinator = CreateTestCoordinator(root);
        formService = new SqliteDynamicFormService(coordinator, workspace);
        var clientService = new SqliteClientService(coordinator, workspace, new ClientBackupStub());
        var serializer = new DynamicFieldValueSerializer();
        var backup = new ClientBackupStub();
        var automaticBackup = new AutomaticBackupStub();
        var detailsPersistence = new SqliteClientDetailsPersistenceService(coordinator, workspace, automaticBackup);
        var (formQueries, formCommands) = CreateDynamicFormPorts(coordinator, workspace);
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
            formQueries, formCommands, serializer, mapProvider, automaticBackup);
        var initialViewModel = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formQueries, formCommands, initialRecordViewModel, mapProvider, detailsPersistence);
        await initialViewModel.LoadAsync(client.Id);
        await initialViewModel.BeginEditingAsync();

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
            formQueries, formCommands, serializer, mapProvider, automaticBackup);
        var reopenedViewModel = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formQueries, formCommands, reopenedRecordViewModel, mapProvider, detailsPersistence);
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
    SqliteDynamicFormService? formService = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        coordinator = CreateTestCoordinator(root);
        formService = new SqliteDynamicFormService(coordinator, workspace);
        var clientService = new SqliteClientService(coordinator, workspace, new ClientBackupStub());
        var serializer = new DynamicFieldValueSerializer();
        var automaticBackup = new AutomaticBackupStub();
        var detailsPersistence = new SqliteClientDetailsPersistenceService(
            coordinator, workspace, automaticBackup);
        var (formQueries, formCommands) = CreateDynamicFormPorts(coordinator, workspace);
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
            formQueries, formCommands, serializer, mapProvider, automaticBackup);
        var firstVm = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formQueries, formCommands, firstRecordVm, mapProvider, detailsPersistence);
        await firstVm.LoadAsync(client.Id);
        await firstVm.BeginEditingAsync();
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
            formQueries, formCommands, serializer, mapProvider, automaticBackup);
        var reopenedVm = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formQueries, formCommands, reopenedRecordVm, mapProvider, detailsPersistence);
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

static async Task TestClientAddedBlockFieldsSaveAndReopenAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteDynamicFormService? formService = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        coordinator = CreateTestCoordinator(root);
        formService = new SqliteDynamicFormService(coordinator, workspace);
        var clientService = new SqliteClientService(coordinator, workspace, new ClientBackupStub());
        var serializer = new DynamicFieldValueSerializer();
        var backup = new ClientBackupStub();
        var automaticBackup = new AutomaticBackupStub();
        var detailsPersistence = new SqliteClientDetailsPersistenceService(coordinator, workspace, automaticBackup);
        var (formQueries, formCommands) = CreateDynamicFormPorts(coordinator, workspace);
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
            formQueries, formCommands, serializer, new MapProviderStub(), automaticBackup);
        var structureVm = new UltimateManager.ViewModels.ClientEditViewModel(
            clientService, new MapProviderStub(), formQueries, formCommands, structureRecordVm);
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
            formQueries, formCommands, serializer, new MapProviderStub(), automaticBackup);
        var detailsVm = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formQueries, formCommands, detailsRecordVm, new MapProviderStub(), detailsPersistence);
        await detailsVm.LoadAsync(client.Id);
        Assert(detailsRecordVm.RecordId == record.Record.Id && detailsRecordVm.TemplateId == clientTemplateId,
            "La fiche après retour de l’éditeur ne charge pas les mêmes IDs de record/template.");
        var longTextFieldAfterFirstDetailsSave = detailsVm.EditableDynamicBlocks.SelectMany(item => item.Fields)
            .Single(field => field.Id == addedLongTextField.Id);
        Assert(longTextFieldAfterFirstDetailsSave.Value == "texte long enregistré depuis l’éditeur de structure",
            "La fiche détail doit charger la valeur LongText depuis le FieldValue avant toute édition.");
        await detailsVm.BeginEditingAsync();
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
            formQueries, formCommands, serializer, new MapProviderStub(), automaticBackup);
        var reopenedDetailsVm = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formQueries, formCommands, reopenedRecordVm, new MapProviderStub(), detailsPersistence);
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
            formQueries, formCommands, serializer, new MapProviderStub(), automaticBackup);
        var reopenedAfterDeleteDetailsVm = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formQueries, formCommands, reopenedAfterDeleteVm, new MapProviderStub(), detailsPersistence);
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
            formQueries, formCommands, serializer, new MapProviderStub(), automaticBackup);
        var reopenedEmptyDetailsVm = new UltimateManager.ViewModels.ClientDetailsViewModel(
            clientService, formQueries, formCommands, reopenedEmptyRecordVm, new MapProviderStub(), detailsPersistence);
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

static Task TestClientStarterTemplateAddressAndDeleteAsync() => WithDynamicServiceAsync(async service =>
{
    var clientId = Guid.NewGuid();
    var starterTemplate = await service.EnsureClientTemplateAsync(clientId, Guid.Empty);
    var record = await service.GetRecordForExternalEntityAsync(clientId)
        ?? throw new InvalidOperationException("Le record du nouveau contact n’a pas été créé.");

    Assert(starterTemplate.Template.OwnerClientId == clientId &&
           !starterTemplate.Template.IsReusable &&
           record.Record.TemplateId == starterTemplate.Template.Id,
        "La structure de départ doit être privée au contact et référencée par son record.");
    var addressBlock = starterTemplate.Blocks.Single(block => block.Block.Name == "Coordonnées");
    var addressField = addressBlock.Fields.Single(field => field.FieldType == FieldType.Address);
    var meetingsBlock = starterTemplate.Blocks.Single(block => block.Block.Name == "Rendez-vous");
    Assert(addressField.Label == "Adresse" && addressField.FieldType == FieldType.Address &&
           meetingsBlock.Fields.Single().FieldType == FieldType.Meetings,
        "La structure initiale doit contenir l’adresse et l’objet agenda.");
    var catalogAfterStarter = await service.GetTemplatesAsync();
    Assert(catalogAfterStarter.Count == 1 && catalogAfterStarter[0].Template.IsSystem,
        "Seul le modèle système doit apparaître avant publication explicite d’un modèle privé.");

    var savedTemplate = await service.SaveClientTemplateAsync(starterTemplate.Template.Id, "Adresse réutilisable");
    Assert(savedTemplate.Template.IsReusable && savedTemplate.Template.OwnerClientId is null &&
           (await service.GetTemplatesAsync()).Single(item => item.Template.Id == savedTemplate.Template.Id).Template.Id == savedTemplate.Template.Id,
        "Seule l’action explicite Sauvegarder comme modèle doit publier une copie indépendante.");

    await service.DeleteBlockAsync(addressBlock.Block.Id);
    var afterDelete = await service.GetRecordForExternalEntityAsync(clientId)
        ?? throw new InvalidOperationException("Le record a disparu après suppression de son bloc Adresse.");
    var privateTemplateAfterDelete = await service.GetTemplateAsync(starterTemplate.Template.Id)
        ?? throw new InvalidOperationException("Le template privé a disparu après suppression de son bloc.");
    Assert(afterDelete.Record.Id == record.Record.Id &&
           afterDelete.Record.TemplateId == starterTemplate.Template.Id &&
           afterDelete.Blocks.Count == 2 && privateTemplateAfterDelete.Blocks.Count == 2 &&
           afterDelete.Blocks.Any(item => item.Block.Name == "Rendez-vous") &&
           afterDelete.Blocks.Any(item => item.Block.Name == "Notes"),
        "La suppression du bloc Adresse doit mettre à jour le template privé sans changer le record.");
    Assert((await service.GetTemplateAsync(savedTemplate.Template.Id))?.Blocks.Count == 3,
        "La suppression du bloc du contact ne doit pas affecter la copie publiée.");
});

static async Task TestCompleteBackupSnapshotFailurePreventsArchivePublicationAsync()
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
            seed.CreateTable<ClientRow>();
            seed.CreateTable<EntityTemplate>();
            seed.CreateTable<BlockDefinition>();
            seed.CreateTable<FieldDefinition>();
            seed.CreateTable<EntityRecord>();
            seed.CreateTable<BlockInstance>();
            seed.CreateTable<FieldValue>();
            var now = DateTime.UtcNow;
            seed.Insert(new Workspace { Id = workspaceId, Name = "Snapshot en échec", CreatedAt = now });
            var client = CreateClient("Snapshot", "En échec");
            client.WorkspaceId = workspaceId;
            seed.Insert(ClientMapper.ToRow(client));
        }

        coordinator = CreateTestCoordinator(root);
        var backup = new ClientBackupStub
        {
            RegenerationException = new IOException("Échec simulé de régénération du snapshot.")
        };
        var backupPath = Path.Combine(root, "UltimateManager-backup.zip");
        service = CreateCompleteBackupService(coordinator, workspaceId, backupPath, backup);

        await AssertThrowsAsync<IOException>(() => service.CreateAsync());
        Assert(!File.Exists(backupPath),
            "L'archive ZIP ne doit pas être publiée si la préparation du snapshot échoue.");
        Assert(!File.Exists(backupPath + ".tmp"),
            "Un échec de snapshot ne doit laisser aucun ZIP temporaire.");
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
            seed.CreateTable<ClientRow>();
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
            seed.Insert(ClientMapper.ToRow(client));
            seed.Insert(template);
            seed.Insert(block);
            seed.Insert(field);
            seed.Insert(record);
            seed.Insert(new FieldValue
            {
                Id = Guid.NewGuid(), EntityRecordId = record.Id, FieldDefinitionId = field.Id,
                ValueJson = new DynamicFieldValueSerializer().Serialize(new DocumentValue { FileName = "missing.pdf", FilePath = Path.Combine(root, "missing.pdf") }),
                UpdatedAt = now
            });
        }

        coordinator = CreateTestCoordinator(root);
        service = CreateCompleteBackupService(coordinator, workspaceId, Path.Combine(root, "UltimateManager-backup.zip"));
        await AssertThrowsAsync<FileNotFoundException>(() => service.CreateAsync());
        Assert(!File.Exists(service.BackupFilePath + ".tmp"), "Un échec de backup a laissé un ZIP temporaire.");
        Assert(!File.Exists(service.BackupFilePath), "Un backup final ne doit pas être publié après échec.");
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
    SqliteDynamicFormService? dynamicA = null;
    SqliteDynamicFormService? dynamicB = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        var workspaceA = new WorkspaceContextStub(Guid.NewGuid());
        var workspaceB = new WorkspaceContextStub(Guid.NewGuid());
        var backupA = new ClientBackupStub();
        var backupB = new ClientBackupStub();
        var clientsA = new SqliteClientService(coordinator, workspaceA, backupA);
        var clientsB = new SqliteClientService(coordinator, workspaceB, backupB);
        dynamicA = new SqliteDynamicFormService(coordinator, workspaceA);
        dynamicB = new SqliteDynamicFormService(coordinator, workspaceB);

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
        Assert(backupA.SaveRequestCount == 3, "Les deux créations et la suppression du Workspace A doivent mettre trois sauvegardes en file.");
        Assert(backupB.SaveRequestCount == 1, "La mutation du Workspace B doit mettre une sauvegarde en file.");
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
        var service = new SqliteClientService(coordinator, new WorkspaceContextStub(workspaceId), backup);
        var migrated = await service.GetByIdAsync(legacyClient.Id);
        Assert(migrated?.LastName == legacyClient.LastName && migrated.WorkspaceId == workspaceId,
            "La migration n'a pas conservé les données historiques ou affecté le Workspace courant.");
        await service.GetAllAsync();
        var columns = await coordinator.ReadAsync(connection => connection.GetTableInfoAsync("Clients"));
        Assert(columns.Any(column => column.Name == nameof(ClientRow.WorkspaceId)), "La colonne WorkspaceId n'a pas été ajoutée.");
        Assert(columns.Any(column => column.Name == nameof(ClientRow.Identity)), "La colonne Identity n'a pas été ajoutée.");
        Assert(columns.Any(column => column.Name == nameof(ClientRow.TagsJson)), "La colonne TagsJson n'a pas été ajoutée.");
        var stored = await coordinator.ReadAsync(connection => connection.FindAsync<ClientRow>(legacyClient.Id));
        Assert(stored?.WorkspaceId == workspaceId, "Le rattachement historique n'a pas persisté.");
        Assert(stored?.Identity == $"{legacyClient.FirstName} {legacyClient.LastName}",
            "La migration doit reconstruire Identity depuis les champs historiques sans perdre le nom.");
        Assert(stored?.TagsJson == "[]", "La migration doit initialiser les tags historiques avec une collection vide.");

        var secondCoordinator = new SQLiteDatabaseCoordinator(path);
        TestCoordinatorRegistry.Add(secondCoordinator);
        var secondService = new SqliteClientService(secondCoordinator, new WorkspaceContextStub(workspaceId), new ClientBackupStub());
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

static async Task TestCompleteBackupWorkspaceScopeAndTempCleanupAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    var activeAttachmentPath = Path.Combine(root, "active-document.bin");
    var foreignAttachmentPath = Path.Combine(root, "foreign-document.bin");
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
                     () => seed.CreateTable<ClientRow>(), () => seed.CreateTable<Workspace>(),
                     () => seed.CreateTable<EntityTemplate>(), () => seed.CreateTable<BlockDefinition>(),
                     () => seed.CreateTable<FieldDefinition>(), () => seed.CreateTable<EntityRecord>(),
                     () => seed.CreateTable<BlockInstance>(), () => seed.CreateTable<FieldValue>(),
                     () => seed.CreateTable<MeetingRow>()
                 })
            {
                table();
            }

            var now = DateTime.UtcNow;
            seed.Insert(new Workspace { Id = activeWorkspaceId, Name = "Actif", CreatedAt = now });
            seed.Insert(new Workspace { Id = otherWorkspaceId, Name = "Autre", CreatedAt = now });
            InsertBackupWorkspaceData(seed, activeWorkspaceId, "A");
            InsertBackupWorkspaceData(seed, otherWorkspaceId, "B");
            InsertBackupDocumentData(seed, activeWorkspaceId, activeAttachmentPath, "actif.pdf");
            InsertBackupDocumentData(seed, otherWorkspaceId, foreignAttachmentPath, "étranger.pdf");
        }

        var activeAttachmentContent = new byte[] { 4, 9, 16, 25, 36, 49 };
        var foreignAttachmentContent = new byte[] { 1, 3, 5, 7 };
        await File.WriteAllBytesAsync(activeAttachmentPath, activeAttachmentContent);
        await File.WriteAllBytesAsync(foreignAttachmentPath, foreignAttachmentContent);

        coordinator = CreateTestCoordinator(root);
        service = CreateCompleteBackupService(coordinator, activeWorkspaceId, Path.Combine(root, "UltimateManager-backup.zip"));
        await service.CreateAsync();

        Assert(File.Exists(service.BackupFilePath), "L'archive ZIP n'a pas été créée.");
        Assert(!File.Exists(service.BackupFilePath + ".tmp"), "Le fichier temporaire n'a pas été déplacé/nettoyé.");
        using var archive = ZipFile.OpenRead(service.BackupFilePath);
        var archiveEntryNames = archive.Entries.Select(entry => entry.FullName).ToHashSet(StringComparer.Ordinal);
        Assert(archiveEntryNames.Contains("manifest.json") && archiveEntryNames.Contains("workspace.json") &&
               archiveEntryNames.Contains("meetings.json") && archiveEntryNames.Contains("clients.json") &&
               archiveEntryNames.Contains("templates.json") && archiveEntryNames.Contains("blocks.json") &&
               archiveEntryNames.Contains("block-templates.json") && archiveEntryNames.Contains("block-template-fields.json") &&
               archiveEntryNames.Contains("fields.json") && archiveEntryNames.Contains("records.json") &&
               archiveEntryNames.Contains("record-blocks.json") && archiveEntryNames.Contains("values.json"),
            "L'archive ZIP v3 doit conserver toutes les entrées JSON historiques.");
        var manifest = await ReadJsonEntryAsync<JsonElement>(archive, "manifest.json");
        Assert(manifest.GetProperty("formatVersion").GetInt32() == 3 &&
               manifest.GetProperty("workspaceId").GetGuid() == activeWorkspaceId,
            "Le manifest doit conserver la version 3 et l'identité du Workspace actif.");
        var clients = await ReadJsonEntryAsync<List<Client>>(archive, "clients.json");
        var records = await ReadJsonEntryAsync<List<EntityRecord>>(archive, "records.json");
        var templates = await ReadJsonEntryAsync<List<EntityTemplate>>(archive, "templates.json");
        var fields = await ReadJsonEntryAsync<List<FieldDefinition>>(archive, "fields.json");
        var meetings = await ReadJsonEntryAsync<List<Meeting>>(archive, "meetings.json");
        Assert(clients.Count == 2 &&
               clients.Select(client => client.FirstName).ToHashSet(StringComparer.Ordinal).SetEquals(["A", "Document"]) &&
               clients.All(client => client.WorkspaceId == activeWorkspaceId),
            $"Le backup complet doit inclure tous les clients du Workspace actif et aucun client étranger. Count={clients.Count}; items={string.Join(';', clients.Select(client => $"{client.FirstName}:{client.WorkspaceId}"))}; expectedWorkspace={activeWorkspaceId}.");
        Assert(records.Count == 2 && records.All(record => record.WorkspaceId == activeWorkspaceId) &&
               records.All(record => clients.Any(client => client.Id == record.ExternalEntityId)),
            "Le backup complet doit inclure les fiches de tous les clients actifs et aucune fiche étrangère.");
        Assert(meetings.Count == 1 && meetings[0].WorkspaceId == activeWorkspaceId,
            "Le backup complet doit inclure les rendez-vous du Workspace actif uniquement.");
        var exportedValues = await ReadJsonEntryAsync<List<FieldValue>>(archive, "values.json");
        var documentFieldIds = fields
            .Where(field => field.FieldType == FieldType.Document)
            .Select(field => field.Id)
            .ToHashSet();
        var documentValue = exportedValues
            .Where(value => documentFieldIds.Contains(value.FieldDefinitionId))
            .Select(value => new DynamicFieldValueSerializer().Deserialize<DocumentValue>(value.ValueJson))
            .Single(value => value is not null);
        Assert(documentValue is not null && documentValue.FileName == "actif.pdf" &&
               archiveEntryNames.Contains(documentValue.FilePath) &&
               !archiveEntryNames.Any(name => name.Contains("étranger", StringComparison.OrdinalIgnoreCase)),
            "L'archive doit contenir l'attachement du Workspace actif sans inclure celui du Workspace étranger.");
        await using var attachmentStream = archive.GetEntry(documentValue!.FilePath)!.Open();
        using var attachmentBuffer = new MemoryStream();
        await attachmentStream.CopyToAsync(attachmentBuffer);
        Assert(attachmentBuffer.ToArray().SequenceEqual(activeAttachmentContent),
            "Le contenu binaire de l'attachement doit rester identique dans l'archive.");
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

static void InsertBackupDocumentData(
    SQLite.SQLiteConnection connection,
    Guid workspaceId,
    string filePath,
    string fileName)
{
    var now = DateTime.UtcNow;
    var client = CreateClient("Document", fileName);
    client.WorkspaceId = workspaceId;
    var template = new EntityTemplate { Id = Guid.NewGuid(), WorkspaceId = workspaceId, Name = "Documents " + fileName, CreatedAt = now, UpdatedAt = now };
    var block = new BlockDefinition { Id = Guid.NewGuid(), TemplateId = template.Id, Name = "Pièces jointes" };
    var field = new FieldDefinition { Id = Guid.NewGuid(), BlockDefinitionId = block.Id, Label = "Fichier", FieldType = FieldType.Document };
    var record = new EntityRecord { Id = Guid.NewGuid(), WorkspaceId = workspaceId, TemplateId = template.Id, ExternalEntityId = client.Id, CreatedAt = now, UpdatedAt = now };

    connection.Insert(ClientMapper.ToRow(client));
    connection.Insert(template);
    connection.Insert(block);
    connection.Insert(field);
    connection.Insert(record);
    connection.Insert(new BlockInstance { Id = Guid.NewGuid(), EntityRecordId = record.Id, BlockDefinitionId = block.Id, Name = block.Name });
    connection.Insert(new FieldValue
    {
        Id = Guid.NewGuid(),
        EntityRecordId = record.Id,
        FieldDefinitionId = field.Id,
        ValueJson = new DynamicFieldValueSerializer().Serialize(new DocumentValue
        {
            FileName = fileName,
            ContentType = "application/pdf",
            FilePath = filePath
        }),
        UpdatedAt = now
    });
}

static void InsertBackupWorkspaceData(SQLite.SQLiteConnection connection, Guid workspaceId, string name)
{
    var now = DateTime.UtcNow;
    var client = CreateClient(name, "Client");
    client.WorkspaceId = workspaceId;
    var template = new EntityTemplate { Id = Guid.NewGuid(), WorkspaceId = workspaceId, Name = name, CreatedAt = now, UpdatedAt = now };
    var block = new BlockDefinition { Id = Guid.NewGuid(), TemplateId = template.Id, Name = "Données", DisplayOrder = 0 };
    var field = new FieldDefinition { Id = Guid.NewGuid(), BlockDefinitionId = block.Id, Label = "Valeur", FieldType = FieldType.ShortText };
    var record = new EntityRecord { Id = Guid.NewGuid(), WorkspaceId = workspaceId, TemplateId = template.Id, ExternalEntityId = client.Id, CreatedAt = now, UpdatedAt = now };
    connection.Insert(ClientMapper.ToRow(client));
    connection.Insert(MeetingMapper.ToRow(new Meeting
    {
        Id = Guid.NewGuid(),
        WorkspaceId = workspaceId,
        ContactId = client.Id,
        Title = name,
        StartAt = now.AddHours(1),
        EndAt = now.AddHours(2),
        CreatedAt = now,
        UpdatedAt = now
    }));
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

static (IDynamicFormQueries Queries, IDynamicFormCommands Commands) CreateDynamicFormPorts(
    SQLiteDatabaseCoordinator database,
    UltimateManager.Application.Workspaces.IWorkspaceContext workspace)
{
    var initializer = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormSchemaInitializer(
        database,
        workspace);
    return (
        new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormQueries(database, workspace, initializer),
        new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormCommands(database, workspace, initializer));
}

static async Task WithDynamicServiceAndPortsAsync(
    Func<SqliteDynamicFormService, IDynamicFormQueries, IDynamicFormCommands, Task> test)
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SqliteDynamicFormService? service = null;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        service = new SqliteDynamicFormService(coordinator, workspace);
        var (queries, commands) = CreateDynamicFormPorts(coordinator, workspace);
        await test(service, queries, commands);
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

static async Task WithDynamicServiceAsync(Func<SqliteDynamicFormService, Task> test)
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SqliteDynamicFormService? service = null;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        service = new SqliteDynamicFormService(coordinator, new WorkspaceContextStub(Guid.NewGuid()));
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
    Func<SqliteDynamicFormService, SQLiteDatabaseCoordinator, Task> test)
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SqliteDynamicFormService? service = null;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        service = new SqliteDynamicFormService(coordinator, new WorkspaceContextStub(Guid.NewGuid()));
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

static async Task WithDynamicServiceAndDatabaseAndWorkspaceAsync(
    Func<SqliteDynamicFormService, SQLiteDatabaseCoordinator, WorkspaceContextStub, Task> test)
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SqliteDynamicFormService? service = null;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        service = new SqliteDynamicFormService(coordinator, workspace);
        await test(service, coordinator, workspace);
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

static Task TestApplicationDynamicFormCommandsAsync() =>
    WithDynamicServiceAndDatabaseAndWorkspaceAsync(async (service, database, workspace) =>
    {
        var template = await service.CreateTemplateAsync("Commande Application");
        var block = await service.AddBlockAsync(template.Template.Id, "Coordonnées");
        var field = await service.AddFieldAsync(block.Id, "Téléphone", FieldType.ShortText);
        var record = await service.CreateRecordAsync(template.Template.Id);

        var schemaInitializer = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormSchemaInitializer(
            database, workspace);
        var queries = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormQueries(
            database, workspace, schemaInitializer);
        var commands = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormCommands(
            database, workspace, schemaInitializer);

        await commands.SaveFieldValuesAsync(record.Record.Id, new Dictionary<Guid, string>
        {
            [field.Id] = "\"première valeur\""
        });
        await commands.SaveFieldValuesAsync(record.Record.Id, new Dictionary<Guid, string>
        {
            [field.Id] = "\"valeur mise à jour\""
        });

        var persisted = await service.GetRecordAsync(record.Record.Id)
            ?? throw new InvalidOperationException("La fiche n'a pas été relue après la commande Application.");
        Assert(ValueOf(persisted, field.Id) == "\"valeur mise à jour\"",
            "La commande Application n'a pas créé puis mis à jour la valeur.");

        var foreignTemplate = await service.CreateTemplateAsync("Autre fiche");
        var foreignBlock = await service.AddBlockAsync(foreignTemplate.Template.Id, "Autre bloc");
        var foreignField = await service.AddFieldAsync(foreignBlock.Id, "Champ étranger", FieldType.ShortText);
        var rejected = false;
        try
        {
            await commands.SaveFieldValuesAsync(record.Record.Id, new Dictionary<Guid, string>
            {
                [field.Id] = "\"ne doit pas être écrit\"",
                [foreignField.Id] = "\"interdit\""
            });
        }
        catch (InvalidOperationException)
        {
            rejected = true;
        }

        Assert(rejected, "Une écriture utilisant un champ d'un autre template a été acceptée.");
        var afterRejectedBatch = await service.GetRecordAsync(record.Record.Id)
            ?? throw new InvalidOperationException("La fiche a disparu après le rejet transactionnel.");
        Assert(ValueOf(afterRejectedBatch, field.Id) == "\"valeur mise à jour\"",
            "Le lot invalide n'a pas été annulé intégralement.");

        var foreignWorkspace = new WorkspaceContextStub(Guid.NewGuid());
        var foreignSchemaInitializer = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormSchemaInitializer(
            database, foreignWorkspace);
        var foreignCommands = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormCommands(
            database, foreignWorkspace, foreignSchemaInitializer);
        var crossWorkspaceRejected = false;
        try
        {
            await foreignCommands.SaveFieldValuesAsync(record.Record.Id, new Dictionary<Guid, string>
            {
                [field.Id] = "\"écriture inter-workspace interdite\""
            });
        }
        catch (InvalidOperationException)
        {
            crossWorkspaceRejected = true;
        }

        Assert(crossWorkspaceRejected, "La commande a accepté une fiche appartenant à un autre Workspace.");

        var structureTemplate = await service.CreateTemplateAsync("Création structurelle Application");
        var createdBlock = await commands.AddBlockAsync(structureTemplate.Template.Id, "Nouveau bloc");
        var createdField = await commands.AddFieldAsync(
            createdBlock.Id, "Nouveau champ", FieldType.Dropdown, "[\"A\",\"B\"]");
        var reloadedTemplate = await queries.GetTemplateAsync(structureTemplate.Template.Id)
            ?? throw new InvalidOperationException("Le template créé par les commandes est introuvable.");
        Assert(reloadedTemplate.Blocks.Count == 1, "Le bloc créé par le port Application n'a pas été persisté.");
        Assert(reloadedTemplate.Blocks[0].Fields.Count == 1, "Le champ créé par le port Application n'a pas été persisté.");
        Assert(reloadedTemplate.Blocks[0].Fields[0].Id == createdField.Id &&
               reloadedTemplate.Blocks[0].Fields[0].LogicalId != Guid.Empty,
            "Le champ créé n'a pas conservé son identité logique stable.");
        Assert(reloadedTemplate.Blocks[0].Fields[0].OptionsJson == "[\"A\",\"B\"]",
            "Les options du champ n'ont pas été persistées.");

        var secondField = await commands.AddFieldAsync(
            createdBlock.Id, "Deuxième champ", FieldType.ShortText);
        var secondBlock = await commands.AddBlockAsync(structureTemplate.Template.Id, "Deuxième bloc");
        await commands.UpdateBlockAsync(createdBlock.Id, "Bloc renommé", 0);
        await commands.UpdateFieldAsync(
            createdField.Id, "Liste modifiée", FieldType.Dropdown, 0, "[\"X\",\"Y\",\"Z\"]");
        await commands.MoveFieldAsync(createdBlock.Id, secondField.Id, -1);
        await commands.MoveBlockAsync(structureTemplate.Template.Id, secondBlock.Id, -1);

        var structurallyUpdated = await queries.GetTemplateAsync(structureTemplate.Template.Id)
            ?? throw new InvalidOperationException("Le template modifié est introuvable.");
        Assert(structurallyUpdated.Blocks[0].Id == secondBlock.Id &&
               structurallyUpdated.Blocks[1].Id == createdBlock.Id,
            "La réorganisation des blocs n'a pas été persistée.");
        var editedBlock = structurallyUpdated.Blocks.Single(item => item.Id == createdBlock.Id);
        Assert(editedBlock.Name == "Bloc renommé", "Le renommage du bloc n'a pas été persisté.");
        Assert(editedBlock.Fields[0].Id == secondField.Id &&
               editedBlock.Fields[1].Id == createdField.Id,
            "La réorganisation des champs n'a pas été persistée.");
        Assert(editedBlock.Fields[1].Label == "Liste modifiée" &&
               editedBlock.Fields[1].OptionsJson == "[\"X\",\"Y\",\"Z\"]",
            "La modification du champ ou de ses options n'a pas été persistée.");

        await commands.DeleteFieldAsync(secondField.Id);
        await commands.DeleteBlockAsync(secondBlock.Id);
        var afterDeletes = await queries.GetTemplateAsync(structureTemplate.Template.Id)
            ?? throw new InvalidOperationException("Le template après suppressions est introuvable.");
        Assert(afterDeletes.Blocks.Count == 1 && afterDeletes.Blocks[0].Fields.Count == 1,
            "La suppression transactionnelle du bloc/champ n'a pas été persistée.");

        var savedBlockTemplate = await commands.SaveBlockTemplateAsync(
            "Coordonnées",
            "Localisation",
            new[]
            {
                new UltimateManager.Application.DynamicForms.DynamicBlockTemplateFieldInput(
                    "Adresse", FieldType.Address, 0, "[]"),
                new UltimateManager.Application.DynamicForms.DynamicBlockTemplateFieldInput(
                    "Téléphone", FieldType.Phone, 1, "[]")
            });
        var listedBlockTemplates = await queries.GetBlockTemplatesAsync();
        Assert(listedBlockTemplates.Any(item => item.Id == savedBlockTemplate.Id && item.Fields.Count == 2),
            "Le modèle de bloc sauvegardé n'est pas visible dans les lectures Application.");
        var appliedBlock = await commands.AddBlockFromTemplateAsync(
            structureTemplate.Template.Id, savedBlockTemplate.Id);
        Assert(appliedBlock.Name == "Localisation" && appliedBlock.Fields.Count == 2,
            "L'ajout d'un bloc depuis un modèle n'a pas recopié sa structure.");
        Assert(appliedBlock.Fields.All(field => field.LogicalId != Guid.Empty),
            "Les champs créés depuis un modèle n'ont pas d'identité logique stable.");
        var foreignBlockTemplateRejected = false;
        try
        {
            await foreignCommands.AddBlockFromTemplateAsync(
                structureTemplate.Template.Id, savedBlockTemplate.Id);
        }
        catch (InvalidOperationException)
        {
            foreignBlockTemplateRejected = true;
        }
        Assert(foreignBlockTemplateRejected,
            "Un Workspace étranger a pu appliquer un modèle de bloc.");

        var clonedTemplate = await commands.CloneTemplateAsync(
            structureTemplate.Template.Id, "Copie Application");
        Assert(clonedTemplate.WorkspaceId == workspace.WorkspaceId &&
               clonedTemplate.OwnerClientId is null && clonedTemplate.IsReusable,
            "Le clonage n'a pas conservé le Workspace ou le statut réutilisable attendu.");
        Assert(clonedTemplate.Blocks.Count == 2 &&
               clonedTemplate.Blocks.Single(item => item.Name == "Localisation").Fields.Count == 2,
            "Le clonage n'a pas reproduit toute la structure des blocs et champs.");
        var privateSourceCloneRejected = false;
        try
        {
            await commands.CloneTemplateAsync(
                structureTemplate.Template.Id, "Copie privée interdite", requireClientOwnedSource: true);
        }
        catch (InvalidOperationException)
        {
            privateSourceCloneRejected = true;
        }
        Assert(privateSourceCloneRejected,
            "La sauvegarde en modèle réutilisable a accepté une source qui n'est pas privée à un contact.");

        var valueRecord = await service.GetOrCreateRecordAsync(Guid.NewGuid(), structureTemplate.Template.Id);
        await service.SaveFieldValuesAsync(valueRecord.Record.Id, new Dictionary<Guid, string>
        {
            [createdField.Id] = "\"42\""
        });
        await service.GetOrCreateRecordAsync(Guid.NewGuid(), structureTemplate.Template.Id);
        var sharedTemplateDeleteRejected = false;
        try
        {
            await commands.DeleteFieldAsync(createdField.Id);
        }
        catch (InvalidOperationException)
        {
            sharedTemplateDeleteRejected = true;
        }
        Assert(sharedTemplateDeleteRejected,
            "La suppression d'un champ partagé par plusieurs fiches n'a pas été refusée.");
        await commands.UpdateFieldAsync(createdField.Id, "Nombre", FieldType.Number, 0, "[]");
        var convertedRecord = await queries.GetRecordAsync(valueRecord.Record.Id)
            ?? throw new InvalidOperationException("La fiche après conversion est introuvable.");
        var convertedValue = convertedRecord.Blocks.SelectMany(item => item.Values)
            .Single(item => item.FieldDefinitionId == createdField.Id);
        Assert(convertedValue.ValueJson == "\"42\"",
            "La conversion de valeur lors du changement de type n'a pas préservé le contenu.");

        var systemTemplate = await service.CreateTemplateAsync("Template système test");
        await database.ExecuteTransactionAsync(connection =>
        {
            var row = connection.Find<UltimateManager.Infrastructure.Persistence.Entities.DynamicForms.DynamicTemplateRow>(
                systemTemplate.Template.Id)!;
            row.IsSystem = true;
            connection.Update(row);
        });
        var systemTemplateRejected = false;
        try
        {
            await commands.AddBlockAsync(systemTemplate.Template.Id, "Interdit");
        }
        catch (InvalidOperationException)
        {
            systemTemplateRejected = true;
        }

        Assert(systemTemplateRejected, "Une modification d'un template système a été acceptée.");
    });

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
    Assert(fields.Select(field => field.Id).Distinct().Count() == 3, "Collision d'identifiants SQLite.");
    Assert(fields.Select(field => field.LogicalId).Distinct().Count() == 3, "Chaque champ doit posséder une identité logique indépendante du label.");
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
});

static Task TestLabelRenameKeepsValuesAsync() => WithDynamicServiceAsync(async service =>
{
    var template = await service.CreateTemplateAsync("Fiche");
    var block = await service.AddBlockAsync(template.Template.Id, "Bloc");
    var target = await service.AddFieldAsync(block.Id, "Ancien label", FieldType.ShortText);
    var targetLogicalId = target.LogicalId;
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
    Assert(renamed.LogicalId == targetLogicalId, "Le renommage ne doit pas modifier l'identité logique du champ.");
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
    SqliteDynamicFormService? service = null;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        var workspaceId = Guid.NewGuid();
        coordinator = CreateTestCoordinator(root);
        service = new SqliteDynamicFormService(coordinator, new WorkspaceContextStub(workspaceId));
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
        service = new SqliteDynamicFormService(coordinator, new WorkspaceContextStub(Guid.NewGuid()));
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

static Task TestSystemTemplateAndBulkPropagationAsync() => WithDynamicServiceAsync(async service =>
{
    var catalog = await service.GetTemplatesAsync();
    var system = catalog.Single(item => item.Template.IsSystem);
    Assert(system.Template.Name == "Contact téléphone" &&
           system.Blocks.SelectMany(block => block.Fields).Any(field => field.FieldType == FieldType.Phone) &&
           system.Blocks.SelectMany(block => block.Fields).Any(field => field.FieldType == FieldType.Meetings),
        "Le modèle système de contact doit être présent avec un champ téléphone.");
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
    var sharedRecord = await service.GetOrCreateRecordAsync(third.Id, reusable.Template.Id);
    await service.SaveFieldValueAsync(sharedRecord.Record.Id, field.Id, "\"third@example.test\"");
    legacyClient.WorkspaceId = first.WorkspaceId;
    legacyClient.Email = "legacy@example.test";
    using (var raw = new SQLite.SQLiteConnection(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3")))
        raw.Insert(ClientMapper.ToRow(legacyClient));

    var updated = await service.ApplyTemplateToAllClientsAsync(reusable.Template.Id);
    Assert(updated == 4, $"Quatre fiches devaient être propagées, obtenu {updated}.");
    foreach (var (client, expected) in new[] { (first, "\"first@example.test\""), (second, "\"second@example.test\""), (third, "\"third@example.test\"") })
    {
        var record = await service.GetRecordForExternalEntityAsync(client.Id)
            ?? throw new InvalidOperationException("Le record client a disparu après propagation.");
        var appliedTemplate = await service.GetTemplateAsync(record.Record.TemplateId)
            ?? throw new InvalidOperationException("Le nouveau template privé est introuvable.");
        Assert(appliedTemplate.Template.OwnerClientId == client.Id && !appliedTemplate.Template.IsSystem,
            "La propagation doit conserver un template privé par client.");
        Assert(record.Blocks.SelectMany(item => item.Values).Single().ValueJson == expected,
            "La valeur correspondant au même type et libellé doit être conservée.");
    }
    var legacyRecord = await service.GetRecordForExternalEntityAsync(legacyClient.Id)
        ?? throw new InvalidOperationException("La fiche dynamique du client historique n’a pas été créée.");
    Assert(legacyRecord.Blocks.SelectMany(item => item.Values).Single().ValueJson.Contains("legacy@example.test"),
        "L’email historique du client doit être migré dans le nouveau champ dynamique.");
});

static async Task TestDynamicFormWaitsForWorkspaceInitializationAsync()
{
    var root = CreateTemporaryDirectory();
    var databasePath = Path.Combine(root, "delayed-workspace.db3");
    var workspace = new DelayedWorkspaceContextStub();
    var coordinator = new SQLiteDatabaseCoordinator(databasePath);
    var service = new SqliteDynamicFormService(coordinator, workspace);
    try
    {
        var loadTask = service.GetTemplatesAsync();
        Assert(!loadTask.IsCompleted, "Le service dynamique ne doit pas initialiser son schéma avant l'espace de travail.");
        var workspaceId = Guid.NewGuid();
        workspace.Initialize(workspaceId);
        var templates = await loadTask;
        Assert(templates.Count(item => item.Template.IsSystem) == 1,
            "Le modèle système doit être créé après l'initialisation de l'espace de travail.");
        Assert(templates.All(item => item.Template.WorkspaceId == workspaceId),
            "Aucun modèle ne doit être créé avec WorkspaceId vide ou prématuré.");
    }
    finally
    {
        await service.DisposeAsync();
        await coordinator.DisposeAsync();
        DeleteTemporaryDirectory(root);
    }
}

static Task TestDuplicateLegacyFieldValuesDoNotCrashLoadAsync() => WithDynamicServiceAndPortsAsync(async (service, queries, commands) =>
{
    var template = await service.CreateTemplateAsync("Valeurs historiques dupliquées");
    var block = await service.AddBlockAsync(template.Template.Id, "Notes");
    var field = await service.AddFieldAsync(block.Id, "Commentaire", FieldType.Comment);
    var record = await service.CreateRecordAsync(template.Template.Id);
    await service.SaveFieldValueAsync(record.Record.Id, field.Id, JsonSerializer.Serialize(new { text = "ancienne valeur" }));

    using (var raw = new SQLite.SQLiteConnection(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3")))
    {
        raw.Insert(new FieldValue
        {
            Id = Guid.NewGuid(),
            EntityRecordId = record.Record.Id,
            FieldDefinitionId = field.Id,
            ValueJson = JsonSerializer.Serialize(new { text = "valeur la plus récente" }),
            UpdatedAt = DateTime.UtcNow.AddMinutes(1)
        });
    }

    var reloaded = await service.GetRecordAsync(record.Record.Id)
        ?? throw new InvalidOperationException("La fiche avec une valeur historique dupliquée est introuvable.");
    var viewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
        queries, commands, new DynamicFieldValueSerializer(), new MapProviderStub(), new AutomaticBackupStub());
    await viewModel.LoadAsync(reloaded);
    var loadedField = viewModel.Blocks.SelectMany(item => item.Fields).Single();
    Assert(loadedField.Value == "valeur la plus récente",
        "Le chargement doit sélectionner la valeur la plus récente au lieu de lever une exception sur les doublons.");
});

static Task TestCleanArchitectureDependencyDirection()
{
    var root = FindRepositoryRoot();
    var domainProject = File.ReadAllText(Path.Combine(root, "src", "UltimateManager.Domain", "UltimateManager.Domain.csproj"));
    var applicationProject = File.ReadAllText(Path.Combine(root, "src", "UltimateManager.Application", "UltimateManager.Application.csproj"));
    var infrastructureProject = File.ReadAllText(Path.Combine(root, "src", "UltimateManager.Infrastructure", "UltimateManager.Infrastructure.csproj"));
    var appProject = File.ReadAllText(Path.Combine(root, "UltimateManager.csproj"));

    Assert(!domainProject.Contains("<ProjectReference", StringComparison.Ordinal),
        "Domain ne doit dépendre d'aucun autre projet.");
    Assert(!domainProject.Contains("PackageReference", StringComparison.Ordinal),
        "Domain ne doit pas référencer de dépendance technique.");
    Assert(applicationProject.Contains("UltimateManager.Domain.csproj", StringComparison.Ordinal),
        "Application doit dépendre de Domain.");
    Assert(!applicationProject.Contains("UltimateManager.Infrastructure", StringComparison.Ordinal) &&
           !applicationProject.Contains("Microsoft.Maui", StringComparison.Ordinal) &&
           !applicationProject.Contains("sqlite-net-pcl", StringComparison.Ordinal),
        "Application ne doit dépendre ni d'Infrastructure, ni de MAUI, ni de SQLite.");
    Assert(infrastructureProject.Contains("UltimateManager.Domain.csproj", StringComparison.Ordinal) &&
           infrastructureProject.Contains("UltimateManager.Application.csproj", StringComparison.Ordinal),
        "Infrastructure doit implémenter les contrats d'Application et dépendre du domaine.");
    Assert(!infrastructureProject.Contains("Microsoft.Maui", StringComparison.Ordinal),
        "Infrastructure ne doit pas dépendre de MAUI.");
    Assert(appProject.Contains("UltimateManager.Domain.csproj", StringComparison.Ordinal) &&
           appProject.Contains("UltimateManager.Application.csproj", StringComparison.Ordinal) &&
           appProject.Contains("UltimateManager.Infrastructure.csproj", StringComparison.Ordinal),
        "L'hôte MAUI doit composer les trois couches.");
    var compositionRoot = File.ReadAllText(Path.Combine(root, "MauiProgram.cs"));
    Assert(compositionRoot.Contains("AddSingleton<IBackupArchiveWriter, ZipBackupArchiveWriter>", StringComparison.Ordinal) &&
           compositionRoot.Contains("AddSingleton<IBackupAttachmentReader, LocalBackupAttachmentReader>", StringComparison.Ordinal),
        "La composition MAUI doit enregistrer les adaptateurs ZIP et pièces jointes locaux.");
    Assert(!compositionRoot.Contains("IDynamicFormService", StringComparison.Ordinal) &&
           !compositionRoot.Contains("SqliteDynamicFormService", StringComparison.Ordinal),
        "La composition MAUI ne doit plus enregistrer le service DynamicForms historique.");
    Assert(compositionRoot.Contains("AddSingleton<IClientBackupSnapshotService, JsonClientBackupSnapshotService>", StringComparison.Ordinal),
        "La composition doit enregistrer l'adaptateur JSON de snapshot dans Infrastructure.");
    var platformBackupContract = File.ReadAllText(Path.Combine(root, "Services", "IClientBackupService.cs"));
    var platformBackupService = File.ReadAllText(Path.Combine(root, "Services", "ClientBackupService.cs"));
    Assert(!platformBackupContract.Contains("RegenerateAsync", StringComparison.Ordinal) &&
           !platformBackupService.Contains("IClientBackupSnapshotService", StringComparison.Ordinal) &&
           !platformBackupService.Contains("IClientBackupSnapshotWriter", StringComparison.Ordinal),
        "Le service MAUI de partage/import ne doit plus porter la responsabilité du snapshot JSON.");

    var domainFiles = Directory.GetFiles(Path.Combine(root, "src", "UltimateManager.Domain"), "*.cs", SearchOption.AllDirectories);
    var applicationFiles = Directory.GetFiles(Path.Combine(root, "src", "UltimateManager.Application"), "*.cs", SearchOption.AllDirectories);
    var infrastructureFiles = Directory.GetFiles(Path.Combine(root, "src", "UltimateManager.Infrastructure"), "*.cs", SearchOption.AllDirectories);
    var presentationFiles = Directory.GetFiles(Path.Combine(root, "Views"), "*.cs", SearchOption.AllDirectories)
        .Concat(Directory.GetFiles(Path.Combine(root, "ViewModels"), "*.cs", SearchOption.AllDirectories))
        .ToArray();
    Assert(domainFiles.All(path => !File.ReadAllText(path).Contains("using SQLite", StringComparison.Ordinal) &&
                                   !File.ReadAllText(path).Contains("Microsoft.Maui", StringComparison.Ordinal)),
        "Domain contient une dépendance SQLite ou MAUI.");
    Assert(applicationFiles.All(path => !File.ReadAllText(path).Contains("using SQLite", StringComparison.Ordinal) &&
                                        !File.ReadAllText(path).Contains("Microsoft.Maui", StringComparison.Ordinal)),
        "Application contient une dépendance SQLite ou MAUI.");
    Assert(infrastructureFiles.All(path => !File.ReadAllText(path).Contains("Microsoft.Maui", StringComparison.Ordinal)),
        "Infrastructure contient une dépendance MAUI.");
    Assert(presentationFiles.All(path => !File.ReadAllText(path).Contains("UltimateManager.Infrastructure", StringComparison.Ordinal) &&
                                         !File.ReadAllText(path).Contains("using SQLite", StringComparison.Ordinal)),
        "Views/ViewModels ne doivent pas dépendre directement d'Infrastructure ou de SQLite.");
    Assert(presentationFiles.All(path =>
    {
        var source = File.ReadAllText(path);
        return !source.Contains("IServiceProvider", StringComparison.Ordinal) &&
               !source.Contains("GetRequiredService", StringComparison.Ordinal) &&
               !source.Contains("App.Services", StringComparison.Ordinal);
    }), "Views/ViewModels ne doivent pas résoudre des services indirectement via un Service Locator.");
    var completeBackupService = File.ReadAllText(Path.Combine(root, "src", "UltimateManager.Application", "Backups", "CompleteBackupService.cs"));
    Assert(completeBackupService.Contains("IClientBackupSnapshotService", StringComparison.Ordinal) &&
           !completeBackupService.Contains("IClientBackupService", StringComparison.Ordinal),
        "La sauvegarde complète doit dépendre du port Application étroit de snapshot, pas du service MAUI historique.");
    Assert(!completeBackupService.Contains("FileSystem.AppDataDirectory", StringComparison.Ordinal),
        "L'adaptateur de sauvegarde ZIP ne doit pas dépendre directement du chemin MAUI.");
    var compositionFiles = new[]
    {
        Path.Combine(root, "App.xaml.cs"),
        Path.Combine(root, "AppShell.xaml.cs"),
        Path.Combine(root, "Views", "AgendaPage.xaml.cs"),
        Path.Combine(root, "Views", "ClientDetailsPage.xaml.cs"),
        Path.Combine(root, "Views", "ClientEditPage.xaml.cs"),
        Path.Combine(root, "Views", "TemplatesPage.xaml.cs")
    };
    Assert(compositionFiles.All(path => !File.ReadAllText(path).Contains("IServiceProvider", StringComparison.Ordinal) &&
                                        !File.ReadAllText(path).Contains("GetRequiredService", StringComparison.Ordinal)),
        "Les parcours principaux de composition et de navigation ne doivent pas résoudre des services indirectement.");
    var requiredPortViewModel = File.ReadAllText(Path.Combine(root, "ViewModels", "ClientDynamicRecordViewModel.cs"));
    Assert(requiredPortViewModel.Contains("IDynamicFormQueries formQueries", StringComparison.Ordinal) &&
           requiredPortViewModel.Contains("IDynamicFormCommands formCommands", StringComparison.Ordinal) &&
           !requiredPortViewModel.Contains("IDynamicFormService", StringComparison.Ordinal),
        "ClientDynamicRecordViewModel doit dépendre des ports Application obligatoires sans fallback legacy.");
    return Task.CompletedTask;
}

static string FindRepositoryRoot()
{
    var directory = new DirectoryInfo(Environment.CurrentDirectory);
    while (directory is not null)
    {
        if (File.Exists(Path.Combine(directory.FullName, "UltimateManager.csproj")) &&
            Directory.Exists(Path.Combine(directory.FullName, "src", "UltimateManager.Domain")))
        {
            return directory.FullName;
        }

        directory = directory.Parent;
    }

    throw new DirectoryNotFoundException("Racine du dépôt UltimateManager introuvable pour les tests d’architecture.");
}

static Task TestAmbiguousLegacyBlankFieldsBlockDataLossAsync() => WithDynamicServiceAsync(async service =>
{
    var template = await service.CreateTemplateAsync("Modèle source sans libellé");
    var block = await service.AddBlockAsync(template.Template.Id, "Bloc");
    await service.AddFieldAsync(block.Id, "", FieldType.ShortText);
    await service.AddFieldAsync(block.Id, "", FieldType.ShortText);
    var draft = await service.GetTemplateAsync(template.Template.Id)
        ?? throw new InvalidOperationException("Le modèle source est introuvable.");
    var client = CreateClient("Test", "Ancienne fiche ambiguë");
    var sourceFields = draft.Blocks.SelectMany(item => item.Fields).ToList();
    var values = new Dictionary<Guid, string>
    {
        [sourceFields[0].Id] = "\"ancienne valeur A\"",
        [sourceFields[1].Id] = "\"ancienne valeur B\"",
    };
    await service.CreateClientWithDraftAsync(client, draft, values);

    var before = await service.GetRecordForExternalEntityAsync(client.Id)
        ?? throw new InvalidOperationException("La fiche initiale est introuvable.");
    var beforeTemplate = await service.GetTemplateAsync(before.Record.TemplateId)
        ?? throw new InvalidOperationException("Le modèle privé initial est introuvable.");
    var privateFields = beforeTemplate.Blocks.SelectMany(item => item.Fields).ToList();

    // Simule une ancienne fiche dont les champs avaient des identifiants de ligne
    // différents de ceux du modèle source, avant l'introduction de LogicalId.
    using (var raw = new SQLite.SQLiteConnection(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3")))
    {
        foreach (var field in privateFields)
        {
            raw.Execute("UPDATE FieldDefinitions SET LogicalId = ? WHERE Id = ?", Guid.NewGuid(), field.Id);
        }
    }

    var propagationRejected = false;
    try
    {
        await service.ApplyTemplateToClientsAsync(template.Template.Id, [client.Id]);
    }
    catch (InvalidOperationException exception) when (exception.Message.Contains("Propagation interrompue", StringComparison.Ordinal))
    {
        propagationRejected = true;
    }

    Assert(propagationRejected,
        "La propagation doit être interrompue lorsqu'elle ne peut pas associer sans ambiguïté des valeurs historiques.");
    var after = await service.GetRecordForExternalEntityAsync(client.Id)
        ?? throw new InvalidOperationException("La fiche doit rester accessible après le refus de propagation.");
    Assert(after.Record.TemplateId == before.Record.TemplateId,
        "Le refus de propagation doit conserver le modèle original.");
    var persistedValues = after.Blocks.SelectMany(item => item.Values)
        .ToDictionary(value => value.FieldDefinitionId, value => value.ValueJson);
    Assert(persistedValues[privateFields[0].Id] == values[sourceFields[0].Id] &&
           persistedValues[privateFields[1].Id] == values[sourceFields[1].Id],
        "Les valeurs historiques ne doivent jamais être supprimées lors d'une propagation ambiguë.");
});

static async Task TestLegacyFieldLogicalIdMigrationAsync()
{
    var root = CreateTemporaryDirectory();
    var databasePath = Path.Combine(root, "legacy-fields.db3");
    var workspace = new WorkspaceContextStub(Guid.NewGuid());
    var fieldId = Guid.NewGuid();
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteDynamicFormService? service = null;
    try
    {
        using (var legacy = new SQLite.SQLiteConnection(databasePath))
        {
            legacy.CreateTable<LegacyFieldDefinition>();
            legacy.Insert(new LegacyFieldDefinition
            {
                Id = fieldId,
                BlockDefinitionId = Guid.NewGuid(),
                Label = string.Empty,
                FieldType = (int)FieldType.Comment,
                DisplayOrder = 0,
                IsRequired = false,
                OptionsJson = "[]"
            });
        }

        coordinator = new SQLiteDatabaseCoordinator(databasePath);
        service = new SqliteDynamicFormService(coordinator, workspace);
        await service.GetTemplatesAsync();

        var logicalIdText = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<string>(
                "SELECT LogicalId FROM FieldDefinitions WHERE Id = ?", fieldId));
        Assert(Guid.TryParse(logicalIdText, out var logicalId) && logicalId == fieldId,
            "La migration doit initialiser LogicalId à partir de l'identifiant historique, sans dépendre du libellé.");
    }
    finally
    {
        if (service is not null) await service.DisposeAsync();
        if (coordinator is not null) await coordinator.DisposeAsync();
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestActiveDynamicFormInitializerMigratesLegacyLogicalIdAsync()
{
    var root = CreateTemporaryDirectory();
    var databasePath = Path.Combine(root, "legacy-active-dynamic-forms.db3");
    var workspace = new WorkspaceContextStub(Guid.NewGuid());
    var fieldId = Guid.NewGuid();
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        // This is the pre-LogicalId table shape found in historical databases.
        using (var legacy = new SQLite.SQLiteConnection(databasePath))
        {
            legacy.CreateTable<LegacyFieldDefinition>();
            legacy.Insert(new LegacyFieldDefinition
            {
                Id = fieldId,
                BlockDefinitionId = Guid.NewGuid(),
                Label = string.Empty,
                FieldType = (int)FieldType.Comment,
                DisplayOrder = 0,
                IsRequired = false,
                OptionsJson = "[]"
            });
        }

        coordinator = new SQLiteDatabaseCoordinator(databasePath);
        var initializer = new SqliteDynamicFormSchemaInitializer(coordinator, workspace);
        await initializer.EnsureInitializedAsync();
        await initializer.EnsureInitializedAsync();

        var columns = await coordinator.ReadAsync(connection => connection.GetTableInfoAsync("FieldDefinitions"));
        Assert(columns.Any(column => column.Name == nameof(DynamicFieldRow.LogicalId)),
            "L'initialiseur DynamicForms actif doit ajouter LogicalId à une base historique.");

        var logicalIdText = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<string>(
                "SELECT LogicalId FROM FieldDefinitions WHERE Id = ?", fieldId));
        Assert(Guid.TryParse(logicalIdText, out var logicalId) && logicalId == fieldId,
            "L'initialiseur actif doit reprendre l'identité historique sans dépendre du libellé.");

        var fieldCount = await coordinator.ReadAsync(connection =>
            connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM FieldDefinitions"));
        Assert(fieldCount == 1, "La migration répétée ne doit ni supprimer ni dupliquer les champs.");
    }
    finally
    {
        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
        }
        DeleteTemporaryDirectory(root);
    }
}

static Task TestBlankLabelPropagationUsesStableIdsAsync() => WithDynamicServiceAsync(async service =>
{
    var template = await service.CreateTemplateAsync("Modèle champs sans libellé");
    var block = await service.AddBlockAsync(template.Template.Id, "Bloc");
    var first = await service.AddFieldAsync(block.Id, "", FieldType.ShortText);
    var second = await service.AddFieldAsync(block.Id, "", FieldType.ShortText);
    var comment = await service.AddFieldAsync(block.Id, "", FieldType.Comment);
    var draft = await service.GetTemplateAsync(template.Template.Id)
        ?? throw new InvalidOperationException("Le modèle source est introuvable.");
    var client = CreateClient("Test", "Identité stable");
    var values = new Dictionary<Guid, string>
    {
        [first.Id] = "\"première valeur\"",
        [second.Id] = "\"deuxième valeur\"",
        [comment.Id] = JsonSerializer.Serialize(new { text = "commentaire indépendant du libellé" })
    };

    await service.CreateClientWithDraftAsync(client, draft, values);
    var before = await service.GetRecordForExternalEntityAsync(client.Id)
        ?? throw new InvalidOperationException("La fiche initiale est introuvable.");
    var beforeTemplate = await service.GetTemplateAsync(before.Record.TemplateId)
        ?? throw new InvalidOperationException("Le modèle privé initial est introuvable.");
    var beforeIds = beforeTemplate.Blocks.SelectMany(item => item.Fields)
        .Select(field => field.LogicalId).ToList();
    Assert(beforeIds.Distinct().Count() == 3, "Chaque champ sans libellé doit avoir une identité logique indépendante.");

    var updated = await service.ApplyTemplateToClientsAsync(template.Template.Id, [client.Id]);
    Assert(updated == 1, "La propagation ciblée doit traiter exactement le contact demandé.");

    var after = await service.GetRecordForExternalEntityAsync(client.Id)
        ?? throw new InvalidOperationException("La fiche après propagation est introuvable.");
    var afterTemplate = await service.GetTemplateAsync(after.Record.TemplateId)
        ?? throw new InvalidOperationException("Le modèle privé après propagation est introuvable.");
    var valuesByLogicalId = afterTemplate.Blocks.SelectMany(item => item.Fields)
        .Join(after.Blocks.SelectMany(item => item.Values),
            field => field.Id,
            value => value.FieldDefinitionId,
            (field, value) => new { field.LogicalId, value.ValueJson })
        .ToDictionary(item => item.LogicalId, item => item.ValueJson);

    Assert(valuesByLogicalId[first.LogicalId] == values[first.Id],
        "La première valeur sans libellé doit rester associée à son identité logique.");
    Assert(valuesByLogicalId[second.LogicalId] == values[second.Id],
        "La deuxième valeur sans libellé ne doit pas être mélangée avec la première.");
    Assert(valuesByLogicalId[comment.LogicalId] == values[comment.Id],
        "La valeur du commentaire sans libellé doit être conservée.");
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
    SqliteDynamicFormService? formService = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        formService = new SqliteDynamicFormService(coordinator, workspace);
        await formService.GetTemplatesAsync();
        var clients = new SqliteClientService(coordinator, workspace, new ClientBackupStub());
        var client = await clients.CreateAsync(CreateClient("Agenda", "Contact"));
        var meetings = new SqliteMeetingService(coordinator, workspace);
        var start = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Unspecified);
        var linked = await meetings.SaveAsync(new Meeting
        {
            Title = "Visite client",
            StartAt = start,
            EndAt = start.AddHours(1),
            ContactId = client.Id,
            ReminderEnabled = true,
            ReminderMinutesBefore = 30
        });
        var independent = await meetings.SaveAsync(new Meeting
        {
            Title = "Travail administratif",
            StartAt = start.AddHours(2),
            EndAt = start.AddHours(3)
        });

        var contactMeetings = await meetings.GetForContactAsync(client.Id);
        var dayMeetings = await meetings.GetBetweenAsync(start.Date, start.Date.AddDays(1));
        var conflicts = await meetings.GetConflictsAsync(start.AddMinutes(30), start.AddHours(1).AddMinutes(30));
        Assert(contactMeetings.Count == 1 && contactMeetings[0].Id == linked.Id,
            "Le rendez-vous associé doit apparaître dans le contact.");
        Assert(contactMeetings[0].ReminderEnabled && contactMeetings[0].ReminderMinutesBefore == 30,
            "Les préférences de rappel doivent être persistées avec le rendez-vous.");
        Assert(new Meeting().ReminderEnabled && new Meeting().ReminderMinutesBefore == 15,
            "Un nouveau rendez-vous doit proposer un rappel de 15 minutes par défaut.");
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
    SqliteDynamicFormService? formService = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        formService = new SqliteDynamicFormService(coordinator, workspace);
        await formService.GetTemplatesAsync();
        var client = CreateClient("Contact", "Sans agenda");
        var source = await formService.CreateTemplateAsync("Sans objet agenda");
        var block = await formService.AddBlockAsync(source.Template.Id, "Informations");
        await formService.AddFieldAsync(block.Id, "Note", FieldType.ShortText);
        var draft = await formService.GetTemplateAsync(source.Template.Id)
            ?? throw new InvalidOperationException("Le modèle sans agenda est introuvable.");
        await formService.CreateClientWithDraftAsync(client, draft, new Dictionary<Guid, string>());

        var meetingService = new SqliteMeetingService(coordinator, workspace);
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
        var (formQueries, formCommands) = CreateDynamicFormPorts(coordinator, workspace);
        var viewModel = new UltimateManager.ViewModels.ClientDynamicRecordViewModel(
            formQueries, formCommands, new DynamicFieldValueSerializer(),
            new MapProviderStub(), new AutomaticBackupStub(), meetingService);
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
    field.OptionsJson = "[\"mobile\"]";

    var saved = await service.SaveBlockTemplateAsync("Bloc coordonnées", block.Name, [field]);
    var reopened = await service.GetBlockTemplateAsync(saved.Template.Id)
        ?? throw new InvalidOperationException("Le modèle de bloc sauvegardé est introuvable.");
    Assert(reopened.Fields.Count == 1 && reopened.Fields[0].FieldType == FieldType.Phone &&
           reopened.Fields[0].OptionsJson == "[\"mobile\"]",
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
    await service.AddFieldAsync(sourceBlock.Id, "Email", FieldType.Email);

    var previous = await service.CreateTemplateAsync("Ancien modèle");
    var previousBlock = await service.AddBlockAsync(previous.Template.Id, "Anciennes données");
    var previousField = await service.AddFieldAsync(previousBlock.Id, "Note", FieldType.ShortText);
    var previousDefinition = await service.GetTemplateAsync(previous.Template.Id)
        ?? throw new InvalidOperationException("L’ancien modèle est introuvable.");

    var first = CreateClient("Premier", "Ciblé");
    var second = CreateClient("Deuxième", "Ciblé");
    var third = CreateClient("Troisième", "Ciblé");
    foreach (var client in new[] { first, second, third })
        await service.CreateClientWithDraftAsync(client, previousDefinition,
            new Dictionary<Guid, string> { [previousField.Id] = "\"valeur\"" });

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

    Assert(clientTemplate.Template.OwnerClientId == clientId,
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
    Assert(raw.Table<EntityTemplate>().Count(item => item.OwnerClientId == clientId) == 1,
        "Les appels concurrents ont créé plusieurs templates privés pour le même client.");
});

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
        service = CreateCompleteBackupService(coordinator, Guid.NewGuid(), Path.Combine(root, "UltimateManager-backup.zip"));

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
    connection.CreateTable<ClientRow>();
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
    connection.Insert(ClientMapper.ToRow(client));
    connection.Insert(record);
    connection.Insert(instance);
    connection.Insert(value);
}

static string CaptureBackupDatabase(string path)
{
    using var connection = new SQLite.SQLiteConnection(path);
    return JsonSerializer.Serialize(new
    {
        Clients = connection.Table<ClientRow>().ToList().OrderBy(item => item.Id).ToArray(),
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
        var first = new SqliteDynamicFormService(firstCoordinator, workspace);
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
        var second = new SqliteDynamicFormService(secondCoordinator, workspace);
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

static async Task WithClientServiceAsync(Func<string, SqliteClientService, ClientBackupStub, Task> test)
{
    var root = CreateTemporaryDirectory();
    var path = Path.Combine(root, "clients.db3");
    var coordinator = new SQLiteDatabaseCoordinator(path);
    var workspace = new WorkspaceContextStub(Guid.NewGuid());
    var backup = new ClientBackupStub();
    var service = new SqliteClientService(coordinator, workspace, backup);
    var dynamicService = new SqliteDynamicFormService(coordinator, workspace);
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

static CompleteBackupService CreateCompleteBackupService(
    SQLiteDatabaseCoordinator coordinator,
    Guid workspaceId,
    string backupFilePath,
    ClientBackupStub? clientBackup = null)
{
    var workspaceContext = new WorkspaceContextStub(workspaceId);
    var snapshotReader = new UltimateManager.Infrastructure.Backups.SqliteCompleteBackupSnapshotReader(
        coordinator,
        workspaceContext,
        new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormSchemaInitializer(
            coordinator,
            workspaceContext));
    return new CompleteBackupService(
        snapshotReader,
        clientBackup ?? new ClientBackupStub(),
        new DynamicFieldValueSerializer(),
        new UltimateManager.Infrastructure.Backups.ZipBackupArchiveWriter(),
        new UltimateManager.Infrastructure.Backups.LocalBackupAttachmentReader(),
        backupFilePath);
}

static void DeleteTemporaryDirectory(string path)
{
    if (Directory.Exists(path))
    {
        Directory.Delete(path, recursive: true);
    }
}

static async Task TestZipBackupArchiveWriterAsync()
{
    var root = CreateTemporaryDirectory();
    var archivePath = Path.Combine(root, "archive.zip");
    var writer = new UltimateManager.Infrastructure.Backups.ZipBackupArchiveWriter();
    try
    {
        var firstContent = "premier contenu";
        await writer.WriteAsync(archivePath,
        [
            new("manifest.json", async (stream, token) =>
                await JsonSerializer.SerializeAsync(stream, new { version = 3 }, cancellationToken: token)),
            new("payload.txt", async (stream, token) =>
                await StreamWriterForTestAsync(stream, firstContent, token))
        ]);

        Assert(File.Exists(archivePath), "L'adaptateur doit publier l'archive après écriture complète.");
        Assert(!File.Exists(archivePath + ".tmp"), "La publication a laissé le fichier temporaire.");
        using (var archive = ZipFile.OpenRead(archivePath))
        {
            Assert(archive.Entries.Select(entry => entry.FullName).SequenceEqual(["manifest.json", "payload.txt"]),
                "Les noms et l'ordre des entrées doivent correspondre à l'ordre fourni.");
            await using var manifestStream = archive.GetEntry("manifest.json")!.Open();
            using var manifest = await JsonDocument.ParseAsync(manifestStream);
            Assert(manifest.RootElement.GetProperty("version").GetInt32() == 3,
                "Le writer doit conserver sans transformation le JSON fourni pour une entrée.");
        }

        var publishedBytes = await File.ReadAllBytesAsync(archivePath);
        await AssertThrowsAsync<InvalidOperationException>(() => writer.WriteAsync(archivePath,
        [
            new("partial.txt", (stream, _) => stream.WriteAsync("partiel"u8.ToArray()).AsTask()),
            new("failure.txt", (_, _) => throw new InvalidOperationException("Échec simulé de génération."))
        ]));
        Assert((await File.ReadAllBytesAsync(archivePath)).SequenceEqual(publishedBytes),
            "Un échec d'écriture ne doit pas remplacer l'archive précédemment publiée.");
        Assert(!File.Exists(archivePath + ".tmp"), "Un échec d'écriture doit supprimer l'archive temporaire.");

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await AssertThrowsAsync<OperationCanceledException>(() => writer.WriteAsync(archivePath,
        [new("cancelled.txt", (stream, token) => stream.WriteAsync("annulé"u8.ToArray(), token).AsTask())], cancellation.Token));
        Assert((await File.ReadAllBytesAsync(archivePath)).SequenceEqual(publishedBytes),
            "Une annulation doit préserver l'archive déjà publiée.");
        Assert(!File.Exists(archivePath + ".tmp"), "Une annulation doit supprimer le fichier temporaire.");

        await AssertThrowsAsync<InvalidDataException>(() => writer.WriteAsync(archivePath,
        [
            new("duplicate.txt", (stream, _) => stream.WriteAsync("A"u8.ToArray()).AsTask()),
            new("DUPLICATE.txt", (stream, _) => stream.WriteAsync("B"u8.ToArray()).AsTask())
        ]));
        Assert((await File.ReadAllBytesAsync(archivePath)).SequenceEqual(publishedBytes),
            "Des entrées ZIP dupliquées ne doivent pas remplacer la sauvegarde publiée.");
        Assert(!File.Exists(archivePath + ".tmp"), "Une entrée dupliquée doit nettoyer le temporaire.");

        await AssertThrowsAsync<InvalidDataException>(() => writer.WriteAsync(archivePath,
        [new("../escape.txt", (stream, _) => stream.WriteAsync("interdit"u8.ToArray()).AsTask())]));
        Assert((await File.ReadAllBytesAsync(archivePath)).SequenceEqual(publishedBytes),
            "Un chemin ZIP sortant du dossier ne doit pas remplacer la sauvegarde publiée.");
        Assert(!File.Exists(archivePath + ".tmp"), "Un chemin ZIP invalide doit nettoyer le temporaire.");
    }
    finally
    {
        DeleteTemporaryDirectory(root);
    }
}

static async Task StreamWriterForTestAsync(Stream stream, string content, CancellationToken cancellationToken)
{
    var bytes = System.Text.Encoding.UTF8.GetBytes(content);
    await stream.WriteAsync(bytes, cancellationToken);
}

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

static async Task TestClientSnapshotWriterAsync()
{
    var root = CreateTemporaryDirectory();
    var backupPath = Path.Combine(root, "clients-backup.json");
    try
    {
        var writer = new UltimateManager.Infrastructure.Backups.JsonClientBackupSnapshotWriter(backupPath);
        var workspaceId = Guid.NewGuid();
        var firstClient = new Client
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            Identity = "Snapshot initial",
            FirstName = "Initial",
            LastName = "Snapshot",
            Email = "initial@example.test",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await writer.RegenerateAsync([firstClient]);
        Assert(File.Exists(backupPath), "L'adaptateur doit publier le snapshot à son chemin injecté.");
        var initialBytes = await File.ReadAllBytesAsync(backupPath);
        var restored = JsonSerializer.Deserialize<List<Client>>(initialBytes, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert(restored is { Count: 1 } && restored[0].Id == firstClient.Id &&
               restored[0].WorkspaceId == workspaceId && restored[0].Email == firstClient.Email,
            "Le snapshot JSON doit préserver le format et les données de contact historiques.");

        var replacementClient = new Client
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            Identity = "Snapshot remplacé",
            FirstName = "Remplacé",
            LastName = "Snapshot",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await writer.RegenerateAsync([replacementClient]);
        var replacement = JsonSerializer.Deserialize<List<Client>>(
            await File.ReadAllBytesAsync(backupPath), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert(replacement is { Count: 1 } && replacement[0].Id == replacementClient.Id,
            "La publication atomique doit remplacer le snapshot précédent sans concaténer son contenu.");

        var beforeCancellation = await File.ReadAllBytesAsync(backupPath);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await AssertThrowsAsync<OperationCanceledException>(() => writer.RegenerateAsync([firstClient], cancellation.Token));
        Assert((await File.ReadAllBytesAsync(backupPath)).SequenceEqual(beforeCancellation) &&
               !File.Exists(backupPath + ".tmp"),
            "Une annulation avant écriture doit préserver le snapshot publié et ne laisser aucun temporaire.");
    }
    finally
    {
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestApplicationDynamicRecordLifecycleAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteDynamicFormService? legacyService = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        var workspaceId = Guid.NewGuid();
        var workspace = new WorkspaceContextStub(workspaceId);
        legacyService = new SqliteDynamicFormService(coordinator, workspace);
        await legacyService.GetTemplatesAsync();

        var template = await legacyService.CreateTemplateAsync("Cycle de vie Application");
        var block = await legacyService.AddBlockAsync(template.Template.Id, "Informations");
        var field = await legacyService.AddFieldAsync(block.Id, "Note", FieldType.ShortText);
        var initializer = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormSchemaInitializer(coordinator, workspace);
        var commands = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormCommands(coordinator, workspace, initializer);
        var queries = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormQueries(coordinator, workspace, initializer);

        var externalId = Guid.NewGuid();
        var recordId = await commands.GetOrCreateRecordAsync(externalId, template.Template.Id);
        var initial = await queries.GetRecordAsync(recordId)
            ?? throw new InvalidOperationException("La fiche créée via Application est introuvable.");
        Assert(initial.Blocks.Count == 1, "La création doit créer une instance pour chaque bloc du modèle.");
        await commands.SaveFieldValuesAsync(recordId, new Dictionary<Guid, string> { [field.Id] = "\"valeur conservée\"" });

        var repeatedId = await commands.GetOrCreateRecordAsync(externalId, template.Template.Id);
        Assert(repeatedId == recordId, "GetOrCreate doit être idempotent et retourner la même fiche.");

        var secondBlock = await commands.AddBlockAsync(template.Template.Id, "Ajouté après création");
        var afterStructureChangeId = await commands.GetOrCreateRecordAsync(externalId, template.Template.Id);
        var afterStructureChange = await queries.GetRecordAsync(afterStructureChangeId)
            ?? throw new InvalidOperationException("La fiche après évolution du modèle est introuvable.");
        Assert(afterStructureChange.Blocks.Count == 2 && afterStructureChange.Blocks.Any(item => item.DefinitionId == secondBlock.Id),
            "GetOrCreate doit créer uniquement les instances de blocs manquantes.");
        var savedValue = afterStructureChange.Blocks.SelectMany(item => item.Values)
            .Single(item => item.FieldDefinitionId == field.Id).ValueJson;
        Assert(savedValue == "\"valeur conservée\"", "La complétion des instances ne doit pas modifier les valeurs existantes.");

        var otherTemplate = await legacyService.CreateTemplateAsync("Autre modèle");
        var mismatch = await CaptureExceptionAsync(() => commands.GetOrCreateRecordAsync(externalId, otherTemplate.Template.Id));
        Assert(mismatch is InvalidOperationException, "Un changement implicite de modèle doit être refusé.");
        var stillPresent = await queries.GetRecordAsync(recordId);
        Assert(stillPresent is not null && stillPresent.Blocks.SelectMany(item => item.Values).Single().ValueJson == "\"valeur conservée\"",
            "Le refus de changement de modèle doit préserver la fiche et ses valeurs.");

        var standaloneRecordId = await commands.CreateRecordAsync(template.Template.Id);
        var standalone = await queries.GetRecordAsync(standaloneRecordId);
        Assert(standalone is not null && standalone.ExternalEntityId == Guid.Empty && standalone.Blocks.Count == 2,
            "CreateRecord doit créer une fiche autonome avec toutes ses instances.");

        var otherWorkspace = new WorkspaceContextStub(Guid.NewGuid());
        var otherInitializer = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormSchemaInitializer(coordinator, otherWorkspace);
        var otherCommands = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormCommands(coordinator, otherWorkspace, otherInitializer);
        var crossWorkspace = await CaptureExceptionAsync(() => otherCommands.GetOrCreateRecordAsync(Guid.NewGuid(), template.Template.Id));
        Assert(crossWorkspace is InvalidOperationException, "Un modèle d’un autre Workspace doit être refusé.");
    }
    finally
    {
        if (legacyService is not null) await legacyService.DisposeAsync();
        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }
        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}


static async Task TestApplicationTemplatePropagationAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteDynamicFormService? legacyService = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        legacyService = new SqliteDynamicFormService(coordinator, workspace);
        await legacyService.GetTemplatesAsync();

        var source = await legacyService.CreateTemplateAsync("Modèle de propagation Application");
        var block = await legacyService.AddBlockAsync(source.Template.Id, "Coordonnées");
        var email = await legacyService.AddFieldAsync(block.Id, "Email", FieldType.Email);
        var sourceDefinition = await legacyService.GetTemplateAsync(source.Template.Id)
            ?? throw new InvalidOperationException("Le modèle source est introuvable.");

        var firstClient = CreateClient("Premier", "Avec fiche");
        const string expectedEmail = "{\"text\":\"conservé@example.test\"}";
        await legacyService.CreateClientWithDraftAsync(firstClient, sourceDefinition,
            new Dictionary<Guid, string> { [email.Id] = expectedEmail });

        // Establish that the fixture really contains a persisted value before testing propagation.
        var beforePropagation = await legacyService.GetRecordForExternalEntityAsync(firstClient.Id)
            ?? throw new InvalidOperationException("La fiche source est introuvable avant propagation.");
        var beforeValues = beforePropagation.Blocks.SelectMany(item => item.Values).ToList();
        Assert(beforeValues.Count == 1,
            $"Le jeu de test doit contenir exactement une valeur avant propagation ; {beforeValues.Count} trouvée(s).");
        Assert(beforeValues[0].ValueJson == expectedEmail,
            "La valeur source doit être persistée avant le démarrage de la propagation.");

        var initializer = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormSchemaInitializer(coordinator, workspace);
        var queries = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormQueries(coordinator, workspace, initializer);
        var applicationReadBeforePropagation = await queries.GetRecordForExternalEntityAsync(firstClient.Id);
        Assert(applicationReadBeforePropagation is not null,
            "Le port de lecture Application doit retrouver la fiche créée par le service historique.");
        var applicationValuesBeforePropagation = applicationReadBeforePropagation!.Blocks.SelectMany(item => item.Values).ToList();
        var applicationFieldsBeforePropagation = applicationReadBeforePropagation.Blocks.SelectMany(item => item.Fields).ToList();
        Assert(applicationReadBeforePropagation.Id == beforePropagation.Record.Id,
            "Les ports historique et Application doivent lire exactement la même fiche avant propagation.");
        // The legacy record model contains block instances and values only;
        // field definitions belong to the associated template definition.
        var historicalFieldsBeforePropagation = sourceDefinition.Blocks.SelectMany(item => item.Fields).ToList();
        Assert(historicalFieldsBeforePropagation.Count == 1,
            "Le template historique doit exposer exactement un champ avant propagation.");
        Assert(historicalFieldsBeforePropagation[0].LogicalId != Guid.Empty,
            "Tout champ créé doit posséder une identité logique persistée.");
        Assert(applicationFieldsBeforePropagation.Count == 1 &&
               applicationFieldsBeforePropagation[0].LogicalId == historicalFieldsBeforePropagation[0].LogicalId,
            "Le champ privé de la fiche doit conserver l’identité logique du champ du modèle réutilisable.");
        Assert(applicationValuesBeforePropagation.Count == 1 &&
               applicationValuesBeforePropagation[0].FieldDefinitionId == applicationFieldsBeforePropagation[0].Id,
            "La valeur lue par Application doit référencer l’identifiant du champ privé de la fiche.");
        Assert(applicationValuesBeforePropagation.Count == 1 &&
               applicationValuesBeforePropagation[0].ValueJson == expectedEmail,
            $"Le port de lecture Application doit retrouver la valeur historique ; {applicationValuesBeforePropagation.Count} valeur(s) trouvée(s).");

        var clientService = new SqliteClientService(coordinator, workspace, new ClientBackupStub());
        var secondClient = await clientService.CreateAsync(CreateClient("Second", "Sans fiche"));

        var commands = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormCommands(coordinator, workspace, initializer);
        var updated = await commands.ApplyTemplateToClientsAsync(source.Template.Id, [firstClient.Id, secondClient.Id]);
        Assert(updated == 2, $"Deux contacts devaient être propagés, obtenu {updated}.");

        var firstRecord = await legacyService.GetRecordForExternalEntityAsync(firstClient.Id)
            ?? throw new InvalidOperationException("La fiche existante n'a pas été conservée.");
        var firstTemplate = await legacyService.GetTemplateAsync(firstRecord.Record.TemplateId)
            ?? throw new InvalidOperationException("Le nouveau modèle privé du premier contact est introuvable.");
        var firstField = firstTemplate.Blocks.SelectMany(item => item.Fields).Single();
        Assert(firstTemplate.Template.OwnerClientId == firstClient.Id && firstField.LogicalId == email.LogicalId,
            "La propagation doit créer un modèle privé et conserver l'identité logique.");
        var firstValues = firstRecord.Blocks.SelectMany(item => item.Values).ToList();
        Assert(firstValues.Count == 1,
            $"Une valeur devait être recopiée dans la fiche du premier contact ; {firstValues.Count} trouvée(s).");
        Assert(firstValues[0].ValueJson == expectedEmail,
            "La valeur existante doit être conservée par LogicalId.");

        var secondRecord = await legacyService.GetRecordForExternalEntityAsync(secondClient.Id)
            ?? throw new InvalidOperationException("La fiche du contact sans record n'a pas été créée.");
        var secondTemplate = await legacyService.GetTemplateAsync(secondRecord.Record.TemplateId)
            ?? throw new InvalidOperationException("Le modèle privé du deuxième contact est introuvable.");
        Assert(secondTemplate.Template.OwnerClientId == secondClient.Id,
            "Le contact sans fiche doit recevoir un modèle privé.");
        Assert(secondRecord.Blocks.Count == 1,
            "Les instances de blocs doivent être créées pour le contact sans fiche.");
        Assert(!secondRecord.Blocks.SelectMany(item => item.Values).Any(),
            "Un contact sans fiche ne doit pas recevoir de valeurs dynamiques inventées.");

        var otherWorkspace = new WorkspaceContextStub(Guid.NewGuid());
        var otherInitializer = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormSchemaInitializer(coordinator, otherWorkspace);
        var otherCommands = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormCommands(coordinator, otherWorkspace, otherInitializer);
        var crossWorkspace = await CaptureExceptionAsync(() =>
            otherCommands.ApplyTemplateToClientsAsync(source.Template.Id, [firstClient.Id]));
        Assert(crossWorkspace is InvalidOperationException,
            "La propagation d'un modèle appartenant à un autre Workspace doit être refusée.");
    }
    finally
    {
        if (legacyService is not null) await legacyService.DisposeAsync();
        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }
        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestApplicationClientDraftCreationAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        coordinator = CreateTestCoordinator(root);
        var initializer = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormSchemaInitializer(
            coordinator, workspace);
        var commands = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormCommands(
            coordinator, workspace, initializer);
        var queries = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormQueries(
            coordinator, workspace, initializer);
        var clients = new SqliteClientService(coordinator, workspace, new ClientBackupStub());

        var client = CreateClient("Draft", "Atomic");
        var draftFieldId = Guid.NewGuid();
        var logicalId = Guid.NewGuid();
        var blocks = new[]
        {
            new DynamicDraftBlockInput("Coordonnées", 0,
            [
                new DynamicDraftFieldInput(
                    draftFieldId, logicalId, "Adresse e-mail", FieldType.Email, 0, "[]")
            ])
        };
        var values = new Dictionary<Guid, string> { [draftFieldId] = "\"draft@example.test\"" };

        var templateId = await commands.CreateClientWithDraftAsync(client, blocks, values);
        var persistedClient = await clients.GetByIdAsync(client.Id);
        var template = await queries.GetTemplateAsync(templateId);
        var record = await queries.GetRecordForExternalEntityAsync(client.Id);

        Assert(persistedClient is not null && persistedClient.WorkspaceId == workspace.WorkspaceId,
            "Le contact du brouillon n'a pas été créé dans le Workspace actif.");
        Assert(template is not null && template.OwnerClientId == client.Id && !template.IsReusable &&
               template.Blocks.Count == 1 && template.Blocks[0].Fields.Count == 1,
            "Le brouillon doit créer un template privé avec sa structure.");
        Assert(record is not null && record.TemplateId == templateId && record.ExternalEntityId == client.Id,
            "Le record dynamique du brouillon n'est pas associé au contact et au template privés.");
        var persistedField = template!.Blocks[0].Fields[0];
        Assert(persistedField.Id != draftFieldId && persistedField.LogicalId == logicalId,
            "L'ID technique du champ doit être remappé, tout en conservant son identité logique.");
        Assert(record!.Blocks.SelectMany(block => block.Values).Single().FieldDefinitionId == persistedField.Id &&
               record.Blocks.SelectMany(block => block.Values).Single().ValueJson == values[draftFieldId],
            "La valeur du brouillon n'a pas été remappée vers le champ persistant.");

        var rollbackClient = CreateClient("Draft", "Rollback");
        var invalidBlocks = new[]
        {
            new DynamicDraftBlockInput("   ", 0, Array.Empty<DynamicDraftFieldInput>())
        };
        await AssertThrowsAsync<InvalidOperationException>(() =>
            commands.CreateClientWithDraftAsync(rollbackClient, invalidBlocks, new Dictionary<Guid, string>()));
        Assert(await clients.GetByIdAsync(rollbackClient.Id) is null,
            "Un brouillon invalide doit annuler aussi la création du contact.");
        Assert(await queries.GetRecordForExternalEntityAsync(rollbackClient.Id) is null,
            "Un brouillon invalide ne doit laisser aucun record orphelin.");
    }
    finally
    {
        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }
        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

static async Task TestApplicationTemplateDeleteAsync()
{
    var root = CreateTemporaryDirectory();
    var previous = FileSystem.AppDataDirectory;
    SQLiteDatabaseCoordinator? coordinator = null;
    SqliteDynamicFormService? legacyService = null;
    try
    {
        FileSystem.AppDataDirectory = root;
        coordinator = CreateTestCoordinator(root);
        var workspace = new WorkspaceContextStub(Guid.NewGuid());
        legacyService = new SqliteDynamicFormService(coordinator, workspace);
        await legacyService.GetTemplatesAsync();
        var initializer = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormSchemaInitializer(coordinator, workspace);
        var commands = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormCommands(coordinator, workspace, initializer);
        var queries = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormQueries(coordinator, workspace, initializer);

        var removable = await commands.CreateTemplateAsync("À supprimer");
        Assert(removable.WorkspaceId == workspace.WorkspaceId && removable.IsReusable && !removable.IsSystem,
            "La création Application doit produire un template réutilisable dans le Workspace actif.");
        Assert((await queries.GetTemplateAsync(removable.Id))?.Name == "À supprimer",
            "Le template créé par la commande Application doit être relisible via le port de lecture.");
        var block = await legacyService.AddBlockAsync(removable.Id, "Bloc");
        await legacyService.AddFieldAsync(block.Id, "Champ", FieldType.ShortText);
        await commands.DeleteTemplateAsync(removable.Id);
        Assert(await queries.GetTemplateAsync(removable.Id) is null,
            "La suppression doit retirer le template et sa structure.");

        var used = await legacyService.CreateTemplateAsync("Modèle utilisé");
        await commands.CreateRecordAsync(used.Template.Id);
        var usedDelete = await CaptureExceptionAsync(() => commands.DeleteTemplateAsync(used.Template.Id));
        Assert(usedDelete is InvalidOperationException,
            "Un template référencé par une fiche ne doit pas pouvoir être supprimé.");
        Assert(await queries.GetTemplateAsync(used.Template.Id) is not null,
            "Le refus de suppression doit préserver le template utilisé.");

        var system = (await queries.GetTemplatesAsync()).FirstOrDefault(item => item.IsSystem);
        if (system is not null)
        {
            var systemDelete = await CaptureExceptionAsync(() => commands.DeleteTemplateAsync(system.Id));
            Assert(systemDelete is InvalidOperationException,
                "Un template système ne doit jamais pouvoir être supprimé.");
        }

        var otherWorkspace = new WorkspaceContextStub(Guid.NewGuid());
        var otherInitializer = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormSchemaInitializer(coordinator, otherWorkspace);
        var otherCommands = new UltimateManager.Infrastructure.Persistence.DynamicForms.SqliteDynamicFormCommands(coordinator, otherWorkspace, otherInitializer);
        var crossWorkspace = await CaptureExceptionAsync(() => otherCommands.DeleteTemplateAsync(used.Template.Id));
        Assert(crossWorkspace is InvalidOperationException,
            "La suppression d’un template d’un autre Workspace doit être refusée.");
    }
    finally
    {
        if (legacyService is not null) await legacyService.DisposeAsync();
        if (coordinator is not null)
        {
            await coordinator.DisposeAsync();
            TestCoordinatorRegistry.Remove(coordinator);
        }
        FileSystem.AppDataDirectory = previous;
        DeleteTemporaryDirectory(root);
    }
}

sealed class FlakyCompleteBackupService(int failuresBeforeSuccess) : ICompleteBackupService
{
    private int _attemptCount;
    public string BackupFilePath => Path.Combine(Path.GetTempPath(), "unused-complete-backup.zip");
    public int AttemptCount => Volatile.Read(ref _attemptCount);
    public TaskCompletionSource Completed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task CreateAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var attempt = Interlocked.Increment(ref _attemptCount);
        if (attempt <= failuresBeforeSuccess)
            throw new IOException($"Échec transitoire simulé {attempt}.");
        Completed.TrySetResult();
        return Task.CompletedTask;
    }

    public Task<bool> PickAndRestoreAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(false);
}

sealed class WorkspaceSettingsStub : IWorkspaceSettings
{
    public Guid? ActiveWorkspaceId { get; set; }
    public Guid? GetActiveWorkspaceId() => ActiveWorkspaceId;
    public void SetActiveWorkspaceId(Guid workspaceId) => ActiveWorkspaceId = workspaceId;
}

sealed class DelayedWorkspaceContextStub : IWorkspaceContext
{
    private readonly TaskCompletionSource _initialized = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Guid _workspaceId;

    public Guid WorkspaceId => _workspaceId;

    public void Initialize(Guid workspaceId)
    {
        _workspaceId = workspaceId;
        _initialized.TrySetResult();
    }

    public Task EnsureInitializedAsync(CancellationToken cancellationToken = default) =>
        _initialized.Task.WaitAsync(cancellationToken);
}

sealed class WorkspaceContextStub(Guid workspaceId) : IWorkspaceContext
{
    public Guid WorkspaceId { get; } = workspaceId;

    public Task EnsureInitializedAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}

[SQLite.Table("FieldDefinitions")]
sealed class LegacyFieldDefinition
{
    [SQLite.PrimaryKey]
    public Guid Id { get; set; }
    public Guid BlockDefinitionId { get; set; }
    public string Label { get; set; } = string.Empty;
    public int FieldType { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsRequired { get; set; }
    public string OptionsJson { get; set; } = "[]";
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
