# Inventaire des initialisations et migrations SQLite

Date de l'audit : 13/12/2026  
Branche de référence : `refactor/architecture-foundation`  
HEAD de code audité : `f611087e4cf997355307339e46eff8094c392696`.

## Objectif et règle de sécurité

Préparer un runner de migrations versionnées sans modifier les bases existantes tant que les schémas historiques et leurs données n'ont pas été caractérisés. Aucun `PRAGMA user_version = N` ne doit être écrit sur une base dont le contenu n'a pas été vérifié. L'initialisation actuelle est distribuée entre plusieurs services et n'est pas encore un historique de migrations versionné.

## Points d'entrée vérifiés

| Fichier | Responsabilité actuelle | Opérations de schéma / données observées |
|---|---|---|
| `src/UltimateManager.Infrastructure/Persistence/SQLiteDatabaseCoordinator.cs` | Propriété de la connexion et du verrou | Lit `PRAGMA user_version` lors de l'initialisation, mais ne définit aucune version et n'exécute pas de migrations. |
| `src/UltimateManager.Infrastructure/Persistence/LocalWorkspaceContext.cs` | Création/résolution du Workspace | Crée `Workspaces`, ajoute `DefaultTemplateId` si absent, puis récupère ou crée le workspace actif. |
| `src/UltimateManager.Infrastructure/Persistence/SqliteClientService.cs` | Persistance des clients | Ajoute `WorkspaceId`, `Identity` et `TagsJson` à `Clients` si absents; recalcule les identités vides; crée la table si nécessaire; rattache les clients sans workspace au workspace actif. |
| `src/UltimateManager.Infrastructure/Persistence/DynamicForms/SqliteDynamicFormSchemaInitializer.cs` | Schéma DynamicForms partagé par les adapters Application | Crée les huit tables DynamicForms; ajoute `ExternalEntityId`, `LogicalId`, `OwnerClientId`, `IsReusable`, `IsSystem` si absents; remplit les `LogicalId` vides avec l'ID de champ; restaure la sémantique historique des modèles partagés/privés et rattache les fiches aux contacts depuis `EntityRecords`. |
| `src/UltimateManager.Infrastructure/Persistence/SqliteMeetingService.cs` | Persistance des rendez-vous | Crée `Meetings` à la demande et ajoute transactionnellement les colonnes historiques `ReminderEnabled` et `ReminderMinutesBefore` lorsqu'elles manquent. |
| `src/UltimateManager.Infrastructure/Persistence/SqliteClientDetailsPersistenceService.cs` | Persistance des valeurs de fiche client | Ne possède pas de runner de schéma; s'appuie sur le Workspace et l'initialiseur DynamicForms avant les opérations. |
| `Services/SqliteDynamicFormService.cs` | Ancien adapter DynamicForms non enregistré dans la composition MAUI actuelle | Duplique les ajouts de colonnes DynamicForms et contient aussi des transformations de données historiques et des créations de modèles intégrés. À traiter comme référence historique/tests, pas comme autorité de migration de production. |

## Risques et écarts à résoudre avant le runner

1. **Ordre d'initialisation distribué.** Workspace, Clients, DynamicForms et Meetings sont initialisés par des services distincts. Un runner central devra garantir un ordre stable et être appelé une seule fois avant les adapters.
2. **Migration Clients non transactionnelle par étape.** Les vérifications de colonnes, les `ALTER TABLE` et les `UPDATE` sont aujourd'hui des opérations distinctes. Les migrations versionnées devront grouper chaque version dans une transaction SQLite lorsque les opérations le permettent.
3. **Backfill de Workspace.** Les anciennes lignes Client peuvent recevoir un WorkspaceId par défaut lors de l'initialisation. La migration doit préserver l'affectation d'un workspace déjà existant et ne jamais réattribuer des données entre workspaces.
4. **DynamicForms : identité logique.** Le backfill `LogicalId = Id` est une transformation de données, pas seulement un ajout de colonne. Il doit être couvert par une fixture pré-migration et une assertion de conservation des valeurs.
5. **DynamicForms : sémantique des templates historiques.** Les transformations de propriété/réutilisabilité de l'ancien service ont été reprises dans l'initialiseur actif et couvertes par le scénario 86. Le test a aussi mis en évidence que l'ajout automatique de colonnes peut masquer l'absence initiale de `IsReusable`; l'initialiseur inspecte désormais le schéma avant création et restaure les valeurs historiques dans une transaction.
6. **Meetings.** La migration additive des colonnes de rappel est couverte par le scénario 87 (ancienne table sans colonnes de rappel, conservation des rendez-vous, valeurs par défaut et idempotence). L'intégration au futur runner versionné et les relations vers Client/Workspace restent à caractériser.
7. **Compatibilité des archives.** Les noms de tables/colonnes et le format ZIP v3 sont contractuels pour les sauvegardes historiques. Une migration de base ne doit pas changer silencieusement le format d'archive.
8. **Colonnes legacy `IsRequired`.** Elles sont encore présentes dans les lignes de persistance et peuvent exister dans les bases/archives. Leur retrait n'est pas requis pour retirer l'option UI obligatoire/facultatif; aucune suppression ne doit être faite sans migration dédiée.

## Proposition de séquencement

- **D0 — Inventaire** : terminer l'inventaire des tables, colonnes, index, clés et transformations de données; identifier les versions de l'application ayant produit chaque forme historique.
- **D1 — Fixtures** : construire des bases SQLite minimales représentant chaque génération connue : base vide, clients sans WorkspaceId/Identity/TagsJson, workspace sans DefaultTemplateId, DynamicForms sans ExternalEntityId/LogicalId/OwnerClientId/IsReusable/IsSystem, base avec Meetings historiques, et base avec données incohérentes déjà rencontrées.
- **D2 — Runner** : introduire un contrat de migration Infrastructure, un registre ordonné et un runner transactionnel utilisant `PRAGMA user_version`. La version initiale doit être déterminée par inspection du schéma, pas supposée égale à zéro pour toute base existante.
- **D3 — Compatibilité** : tester migration répétée, interruption/rollback, conservation des clients, templates, champs, valeurs, rendez-vous et rattachements Workspace.
- **D4 — Retrait** : seulement après preuves, faire appeler le runner par le composition root et supprimer les initialisateurs ad hoc / le service legacy devenus redondants.

## Hors périmètre de cette tranche

Aucune migration n'a été exécutée sur une base utilisateur. Aucun schéma ni contenu SQLite n'a été modifié. Aucun `user_version` n'a été écrit. Ce document est un inventaire de préparation, pas une validation de compatibilité historique.

## Validation CI de référence

Le workflow #803 sur le HEAD de code indiqué a terminé avec les deux jobs SUCCESS : harness SQLite/DynamicForms et build Android. Le harness a rapporté 81 PASS, 0 FAIL et 2 NOT_TESTED. Ces tests valident le comportement couvert, mais ne remplacent pas les fixtures de migrations historiques à construire.

## Mise à jour des scénarios historiques — 13/12/2026

- Scénario 84 : backfill `LogicalId = Id`, conservation et idempotence — PASS en CI.
- Scénario 85 : ajout de `DefaultTemplateId` au Workspace, conservation et idempotence — PASS en CI.
- Scénario 86 : reprise de la propriété historique des fiches contact et sémantique des modèles partagés — PASS en CI. L'initialiseur inspecte le schéma avant l'appel à `CreateTableAsync` afin de détecter les colonnes qui auraient pu être ajoutées implicitement; le backfill de `IsReusable` restaure la valeur historique des modèles partagés et marque les exceptions comme privées.
- Scénario 87 : ajout des colonnes de rappel sur une table `Meetings` historique — PASS en CI.
- Run #847 / ID `49142777298`, HEAD `f611087e4cf997355307339e46eff8094c392696` : harness SUCCESS, `failed=0`; build Android encore en cours lors de la mise à jour documentaire.
- Le runner versionné, les fixtures historiques intégrales multi-générations et le point d'entrée centralisé restent à construire. Aucun `PRAGMA user_version` n'est écrit et aucune base utilisateur n'a été modifiée.
## Préparation du runner versionné — 13/12/2026

Un premier socle technique est ajouté, sans activation dans le composition root :

- `ISqliteMigration` définit une migration ordonnée avec une méthode `Up(SQLiteConnection)` synchrone, exécutée uniquement dans la transaction fournie par le runner.
- `SqliteMigrationRunner` applique toutes les versions manquantes dans une transaction unique et met à jour `PRAGMA user_version` après chaque migration.
- Le runner refuse explicitement une base contenant déjà des tables applicatives avec `user_version = 0`. Il refuse également une version supérieure à la version connue et une séquence de migrations incomplète.
- Le harness scénario 88 couvre l'application ordonnée/idempotente, le rollback du schéma et de la version après échec, le refus des bases historiques non classifiées, le refus des versions futures et la détection des trous de séquence.

Ce socle n'est volontairement pas enregistré dans `MauiProgram` et ne remplace aucun initialiseur existant. Tant que les schémas historiques n'ont pas un classificateur fiable et des fixtures représentatives, le brancher ferait courir un risque de mauvaise attribution de version aux bases existantes. Aucune base utilisateur n'est touchée par ce changement.

## Classification structurelle — état des preuves

L'inspection des initialiseurs actifs permet d'identifier les marqueurs suivants. Ils décrivent des évolutions observées dans le code; ils ne constituent pas encore, à eux seuls, une correspondance fiable entre une base et une version de migration.

| Famille | Marqueurs historiques observés | Transformation actuelle |
|---|---|---|
| Workspace | Table `Workspaces`; colonne `DefaultTemplateId` absente sur les anciennes bases | Ajout de `DefaultTemplateId TEXT NOT NULL DEFAULT ''`; sélection/création du workspace actif |
| Clients | Table `Clients`; colonnes `WorkspaceId`, `Identity`, `TagsJson` potentiellement absentes | Ajout des trois colonnes; recalcul des identités vides; rattachement des clients sans workspace au workspace actif |
| DynamicForms | Tables `EntityTemplates`, `BlockDefinitions`, `FieldDefinitions`, `EntityRecords`, `BlockInstances`, `FieldValues`, `BlockTemplates`, `BlockTemplateFields` | Ajout des marqueurs `OwnerClientId`, `IsReusable`, `IsSystem`, `LogicalId`, `ExternalEntityId`; backfill de `LogicalId`; restauration de la propriété/réutilisabilité des fiches |
| Meetings | Table `Meetings`; colonnes `ReminderEnabled` et `ReminderMinutesBefore` absentes sur le schéma historique | Ajout des colonnes avec valeurs par défaut 1 et 15 |

### Règles de classification à retenir

1. **Base réellement vide** : aucune table applicative et `user_version = 0`. C'est le seul cas dans lequel une installation neuve peut démarrer directement sur la première version du registre.
2. **Base déjà versionnée** : `user_version > 0`. Le runner devra vérifier que la version est connue et que le schéma correspond aux invariants attendus pour cette version; la valeur seule ne suffit pas.
3. **Base historique non versionnée** : `user_version = 0` avec au moins une table applicative. Elle ne doit jamais être assimilée à une base neuve. Elle ne sera reconnue que si une fixture reproductible confirme une signature complète et non ambiguë.
4. **Base partiellement initialisée ou mixte** : combinaison de marqueurs incompatible avec une signature connue, table manquante, colonne partiellement ajoutée ou données incohérentes. Elle doit rester non classifiée et être refusée sans écriture.
5. Les colonnes et tables ne suffisent pas toujours : les migrations DynamicForms incluent des backfills et une sémantique métier. Les fixtures doivent donc comparer les données et relations avant/après, pas seulement les noms de colonnes.
6. Les initialiseurs actifs exécutent encore plusieurs étapes en transactions distinctes (notamment Clients et DynamicForms). Une interruption peut produire un état intermédiaire. Ces états doivent être testés explicitement et ne doivent pas être « réparés » automatiquement par une simple attribution de version.

### Décision de sécurité

À ce stade, aucune génération historique ne reçoit encore de numéro de migration. Les marqueurs ci-dessus sont un inventaire de signatures candidates, pas un classificateur de production. Il manque les fixtures issues de chaque schéma réellement publié (ou des bases anonymisées représentatives), ainsi que les signatures exactes des états intermédiaires. Le runner reste donc hors DI et hors chemin d'ouverture des bases utilisateur.

## Fixture historique composite — scénario 89

Le harness contient désormais `HistoricalSqliteSchemaFixtureTests`, enregistré sous le scénario :

`89_RECONSTRUCTED_HISTORICAL_SQLITE_GENERATION_MIGRATES_WITHOUT_DATA_LOSS`

Cette fixture reconstruit un schéma antérieur aux initialiseurs centralisés à partir des contrats de persistance et des migrations additives présentes dans les premières révisions du dépôt. Elle contient des lignes réelles liées entre elles dans `Workspaces`, `Clients` et les six tables DynamicForms historiques. Les colonnes plus récentes (`DefaultTemplateId`, `Identity`, `TagsJson`, `OwnerClientId`, `IsReusable`, `IsSystem`, `LogicalId`, ainsi que les préférences de rappel) sont absentes au départ.

Le scénario fait passer cette base par les initialiseurs actifs et vérifie :
- la conservation du contact, du modèle, du bloc, du champ, de la fiche, de l'instance et de la valeur ;
- le rattachement au workspace actif et le recalcul d'`Identity` ;
- la restauration de la propriété du modèle privé ;
- le backfill `LogicalId = Id` ;
- la création du schéma Meetings avec ses préférences de rappel ;
- l'idempotence d'un second passage.

**Limite de preuve :** il s'agit d'une génération reconstruite depuis l'historique du code, pas d'une copie vérifiée d'une base issue d'une version publiée et installée chez un utilisateur. Elle renforce la couverture de compatibilité, mais ne suffit pas à autoriser l'attribution automatique d'un numéro de migration aux bases historiques inconnues.



## Mise à jour CI et registre complet — 13/12/2026

- Le scénario 89 a été exécuté avec succès dans le job harness du run push #903 (HEAD `fee5cc0024fd52ecaec290bec95ad6a7925b5ff4`), avec les scénarios 84 à 89 et `failed=0`.
- Le runner valide désormais la continuité du registre complet dès sa construction, y compris lorsque la base annonce déjà une version antérieure. Le test vérifie qu'un registre commençant à la version 3 est refusé pour une base à `user_version=2`, avant toute écriture.
- Sur ce même HEAD, le harness est SUCCESS, mais le job Android échoue pendant le téléchargement des packs du workload MAUI avec des réponses HTTP 500 du service NuGet. L'échec intervient dans `dotnet workload install`, avant la compilation Android.
- Le workflow a été ajusté pour réessayer jusqu'à trois fois l'installation complète du workload, avec temporisation progressive. Chaque tentative échouée est annulée par le gestionnaire de workloads avant la suivante. La CI de ce correctif doit encore confirmer si le retry absorbe l'incident réseau.
- Aucun tag ou artefact de publication n'a encore été établi comme source d'une base SQLite réellement distribuée. La fixture 89 reste donc une reconstruction historique de code, et non une preuve d'une génération effectivement publiée. Le runner reste hors DI et aucune base utilisateur n'est automatiquement classifiée.


## États intermédiaires d'initialisation — scénario 90

Le scénario `90_PARTIALLY_MIGRATED_CLIENT_SCHEMA_RESUMES_WITHOUT_DATA_LOSS` simule une interruption après l'ajout de `WorkspaceId` et `TagsJson`, mais avant l'ajout et le backfill de `Identity`. Il vérifie que la reprise :
- ajoute uniquement la colonne manquante ;
- conserve le `WorkspaceId` déjà attribué ;
- conserve les tags et les autres données historiques ;
- reconstruit l'identité à partir du prénom et du nom ;
- reste idempotente au second passage.

Validation : harness SUCCESS sur le commit `bcf1af38f2e6c1cdab11a6c1dc904a9f76ba29fb`, scénarios 84 à 90 PASS, `failed=0`. Cette couverture traite un état intermédiaire représentatif de l'initialiseur Clients ; elle ne constitue pas encore une couverture exhaustive de toutes les interruptions possibles dans Workspace, DynamicForms et Meetings.


## États intermédiaires d'initialisation — scénarios 91 et 92

Les scénarios suivants couvrent les reprises après interruption au milieu d'une initialisation additive :

- `91_PARTIALLY_MIGRATED_DYNAMIC_FORM_SCHEMA_RESUMES` : les colonnes `OwnerClientId` et `IsReusable` existent déjà, mais `IsSystem` et le reste de l'initialisation ne sont pas encore terminés. La reprise conserve les valeurs de réutilisabilité des modèles privé et partagé et ajoute la colonne manquante.
- `92_PARTIALLY_MIGRATED_MEETING_SCHEMA_RESUMES` : `ReminderEnabled` existe déjà, mais `ReminderMinutesBefore` manque. Ce test a révélé que sqlite-net pouvait ajouter une colonne mappée avec une valeur technique à zéro au lieu de la valeur métier attendue.

Correction de l'initialiseur Meetings : il capture désormais les colonnes présentes avant `CreateTableAsync`, puis applique dans une transaction les valeurs par défaut métier aux anciennes lignes pour chaque préférence qui était absente. Les valeurs existantes ne sont pas écrasées.

Validation harness sur le commit `df171412cee97bcb1dcc1b63eeed2ac9d8d0e141` : scénarios 84 à 92 PASS, `failed=0`. La compilation Android de ce commit est encore en cours de validation séparément.


### Durcissement transactionnel de Meetings — 13/12/2026

Le correctif initial du scénario 92 a été renforcé : pour une table `Meetings` déjà existante, l'initialiseur ne passe plus par `CreateTableAsync` avant la migration des préférences. Il ajoute les deux colonnes manquantes dans une seule transaction SQLite, avec leurs clauses `NOT NULL DEFAULT`. Une interruption ne peut donc plus laisser une colonne ajoutée sans ses valeurs historiques par défaut. Pour une base neuve, la création complète de la table reste assurée par sqlite-net.

Validation harness sur le commit `842ad2c29199bee1d853a80303d07e0125b26c80` : scénarios 84 à 92 PASS, `failed=0`. La compilation Android de ce commit reste en cours.
