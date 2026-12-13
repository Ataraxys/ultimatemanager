# État d’implémentation — UltimateManager

## Légende

- **Présent** : vérifié dans le code actuel.
- **Partiel** : mécanisme présent mais incomplet ou non conforme à la cible.
- **Planifié** : décrit dans la documentation, mais pas implémenté.
- **Bloqué** : nécessite une décision ou un prérequis non disponible.

## Présentation

| Fonction | État |
|---|---|
| Application .NET MAUI .NET 10 | Présent |
| MVVM avec CommunityToolkit.Mvvm | Présent |
| Navigation Shell | Présent |
| Injection DI dans MauiProgram | Présent |
| Projets Domain/Application/Infrastructure dans la solution | Présent (frontières créées) |
| Extraction effective des responsabilités vers Domain/Application/Infrastructure | Partiel |
| Projet Presentation séparé | Planifié |
| Composition dans un projet App dédié | Planifié |
| Résolution de services sans Service Locator dans toutes les pages | Partiel |
| Harness SQLite exécutable | Présent : 79 scénarios exécutés en CI sur le HEAD `4bd9b31`, 79 PASS, 0 FAIL; deux scénarios explicitement NOT_TESTED |
| Suite de tests standard intégrée à la solution | Planifié |

## Domaine et contacts

| Fonction | État |
|---|---|
| Value Objects purs extraits dans Domain | Présent |
| Modèle Client séparé de son modèle de persistance | Présent |
| Création, modification et suppression des clients | Présent |
| Import depuis les contacts de l’appareil | Présent |
| Champs personnalisés | Partiel |
| Relations entre contacts | Planifié |
| WorkspaceId sur Client | Présent |
| Contacts utilisables en Workspace local SQLite | Présent |
| Adaptateur Contacts backend pour Workspace partagé | Planifié |
| Liaison explicite identité Contact locale/distante | Planifié |
| Filtrage des clients par Workspace dans le service SQLite | Présent |
| Isolation Workspace couverte par tests de non-régression complets | Partiel |
| Validation métier centralisée dans Domain/Application | Planifié |

## Templates et objets dynamiques

| Fonction | État |
|---|---|
| Templates | Présent |
| Blocs et champs | Présent |
| Valeurs en JSON par champ | Présent |
| Configuration distincte en ConfigJson | Planifié; le code utilise principalement OptionsJson |
| Versionnement des structures | Planifié |
| Relations entre objets | Planifié |
| Vues configurables | Planifié |
| Création de types d’objets utilisateur | Partiel; EntityType est une chaîne libre |
| Conservation des valeurs lors d’un changement de structure | Partiel; mécanismes existants à formaliser et tester |

## Persistance

| Fonction | État |
|---|---|
| SQLite local | Présent |
| Identifiants Guid | Présent |
| Coordinateur SQLite centralisé | Présent |
| Chemin SQLite injectable par constructeur | Présent |
| Initialisation et migrations entièrement centralisées | Partiel |
| Sérialisation des accès/écritures via coordinateur | Présent |
| Migrations versionnées et journalisées | Planifié |
| Transactions multi-écritures | Partiel; plusieurs opérations critiques les utilisent |
| Clés étrangères explicites et contraintes d'intégrité | Planifié |
| Suppression logique | Planifié |
| Politique de conservation avant suppression | Partiel; principe documenté, application à généraliser |
| Métadonnées de synchronisation | Planifié |
| Sauvegarde JSON legacy | Présent |
| Sauvegarde ZIP complète | Présent |
| Partage ZIP séparé de l'adaptateur de sauvegarde | Partiel; `ToolsPage` partage après `CreateAsync`, l'assemblage ZIP reste dans `CompleteBackupService` |
| Restauration complète sûre et réversible | Partiel; restauration indisponible/protégée dans le parcours actuel |
| Adaptateur de persistance distante | Planifié |
| Mode local-only conservé | Présent |
| Mode connecté offline-first et synchronisation | Planifié |

## Tests et validation

| Fonction | État |
|---|---|
| Harness SQLite avec base temporaire | Présent |
| Tests unitaires via framework standard | Planifié |
| Tests d'intégration SQLite reproductibles | Présent : 79 scénarios du harness exécutés avec succès en CI sur `4bd9b31`; revalidation requise sur HEAD courant après migration ViewModel |
| Tests de restauration | Partiel; couverture et restauration à finaliser |
| Tests d'isolation dynamique | Partiel |
| Tests d'isolation des contacts | Partiel |
| Validation des dépendances entre projets | Planifié |
| Builds MAUI automatisés après refactorisation | Planifié |

## Collaboration

| Fonction | État |
|---|---|
| Utilisateurs | Planifié |
| Membres de Workspace | Planifié |
| Groupes personnels locaux SQLite | Bloqué (portée locale ou exclusivement partagée à arbitrer) |
| Groupes collaboratifs backend | Planifié (backend requis, non implémenté) |
| Rôles et permissions | Planifié |
| API distante | Planifié |
| Adaptateurs local/distant sélectionnés par Workspace | Planifié |
| Synchronisation cloud | Planifié |

## Prochaines étapes prioritaires — ordre actif

L'ordre ci-dessous est aligné sur `docs/02-roadmap/ARCHITECTURE-ISOLATION-PLAN.md`. Il remplace l'ancienne liste générique d'extraction des couches, dont plusieurs éléments sont déjà présents ou engagés dans le code. L'état de chaque point doit être confirmé dans le code et par la CI avant de le déclarer terminé.

1. **Valider le harness SQLite (priorité immédiate).**
   - Adaptation locale faite des 13 appels historiques : 3 `ClientEditViewModel`, 10 `ClientDetailsViewModel`.
   - Utiliser des doubles Application fidèles pour les scénarios mémoire et les véritables ports/adaptateurs SQLite pour les scénarios d'intégration.
   - Injecter `IClientDetailsPersistenceService` là où requis.
   - Préserver les assertions métier ; ne pas réintroduire de constructeur legacy dans les ViewModels de production.
	  - Un nouveau scénario Application pour `CreateClientWithDraftAsync` couvre succès, Workspace, remapping et valeur, rollback, répétition rejetée et annulation avant écriture.
   - **Validation manquante** : relancer le harness et CI et attendre l'exécution effective des scénarios. Ne pas migrer le dernier ViewModel avant le feu vert documenté.

2. **Terminer l'isolation du dernier ViewModel DynamicForms — fait dans le code, validation CI en cours.**
   - `ClientDynamicRecordViewModel` dépend maintenant obligatoirement de `IDynamicFormQueries` et `IDynamicFormCommands`.
   - Les fallbacks vers `IDynamicFormService` ont été retirés de ce ViewModel.
   - L'enregistrement DI `IDynamicFormService -> SqliteDynamicFormService` a été retiré de `MauiProgram`.
   - Les anciens ViewModels/pages de production ciblés ne référencent plus `IDynamicFormService`; le service historique et son contrat restent dans le dépôt pour les scénarios/historique, sans enregistrement dans la composition MAUI.

3. **Retirer le service historique uniquement après preuve.**
   - Retrait de l'enregistrement DI effectué après vérification des consommateurs de production ; suppression des fichiers legacy différée, car le harness conserve encore des scénarios qui testent le comportement historique.
   - Le scénario Application `CreateClientWithDraftAsync` et le test du writer JSON ont passé dans le run `49055171345` (79 PASS, 0 FAIL).

4. **Isoler les sauvegardes et les fichiers (Phase B du plan directeur).**
   - Clarifier les ports de sauvegarde/snapshot, l'assemblage indépendant de la plateforme et les adaptateurs fichiers/MAUI.
   - Valider cohérence Workspace, erreurs, nettoyage et restauration sûre.

5. **Stabiliser la composition et Presentation (Phase C).**
   - Inventorier et réduire les Service Locators dans les parcours métier.
   - Centraliser la composition DI et extraire Presentation uniquement lorsque ses dépendances le permettent.
   - Ajouter les contrôles de frontières entre projets.

6. **Centraliser les migrations SQLite versionnées (Phase D).**
   - Inventorier les initialisations/migrations existantes, définir le versionnement et le journal.
   - Tester installation neuve et mise à niveau de bases historiques sans perte de données.

7. **Valider l'ensemble avant Groupes (Phase E).**
   - Harness, tests de régression, build solution et Android Release.
   - Vérifier les types d'objets dynamiques, contacts, agenda, Workspace, sauvegardes et migrations.
   - Réaliser les validations manuelles sur appareil et mesures de performance prévues ; marquer NOT RUN si non exécutées.

8. **Seulement après les critères de sortie A à E : arbitrer la portée du module Groupes.**
   - Le backend est requis pour les groupes collaboratifs.
   - La présence supplémentaire de groupes personnels locaux SQLite reste à décider.
   - Ne pas commencer les tables, écrans ou règles métier Groupes avant cet arbitrage et une mission dédiée.

Les détails, critères de sortie et preuves attendues sont maintenus dans `ARCHITECTURE-ISOLATION-PLAN.md`.

Aucune fonctionnalité marquée Planifié ou Bloqué ne doit être présentée comme disponible.


## Mise à jour locale — extraction du writer ZIP

- Application expose `IBackupArchiveWriter` et `BackupArchiveEntry`, sans dépendance au conteneur ZIP.
- Infrastructure fournit `ZipBackupArchiveWriter`, qui écrit dans `.tmp`, puis remplace l'archive publiée uniquement lorsque toutes les entrées sont écrites; un échec supprime le temporaire et conserve l'archive précédente.
- `CompleteBackupService` prépare toujours le snapshot SQLite et les entrées sérialisées, mais délègue l'assemblage ZIP/publication à l'adaptateur.
- Application expose également `IBackupAttachmentReader`; Infrastructure fournit `LocalBackupAttachmentReader` pour copier le contenu binaire et refuser explicitement un fichier absent. Le nom métier du document est conservé dans le message d'erreur.
- Le scénario 80 vérifie les noms/ordre, le JSON, la conservation de l'archive précédente sur échec et annulation. Le scénario 81 vise la copie binaire et le fichier absent; ils compilent, mais n'ont pas été exécutés via Test Explorer (0 tests découverts).
- Le scénario 46 vérifie maintenant le manifest ZIP v3 et la présence de toutes les entrées JSON historiques en plus du Workspace scope.
- Le contrôle architectural vérifie l'enregistrement des deux adaptateurs de sauvegarde et l'absence du service DynamicForms historique dans le composition root.
- Build ciblé du harness : PASS (« Génération réussie »). Build de la solution : PASS (« Génération réussie »).
- Le Test Explorer a été relancé après ces builds; 0 tests découverts et 0 scénario exécuté.
- Phase B reste partielle; les phases C/D/E et les validations CI, Android Release et appareil ne sont pas déclarées terminées.


## Mise à jour locale de reprise — 13/12/2026

- Les pages `AgendaPage`, `ClientDetailsPage` et `ClientEditPage` reçoivent une fabrique typée `Func<MeetingEditorViewModel>` au lieu de résoudre le ViewModel via `IServiceProvider`; `TemplatesPage` reçoit explicitement ses ports/services. `App` reçoit directement `AppShell`, et la propriété `AppShell.Services` a été supprimée.
- Le scénario d'architecture `TestCleanArchitectureDependencyDirection` vérifie maintenant aussi statiquement l'absence de `IServiceProvider` et `GetRequiredService` dans `App`, `AppShell` et les pages principales ciblées. Cela ne couvre pas toutes les pages et n'a pas été exécuté.
- `MauiProgram` déclare le delegate factory transient. La résolution/navigation Shell n'a pas été validée à l'exécution.
- Les initialisations SQLite ont été inventoriées : tables/colonnes et backfills Client, Workspace, DynamicForms et Meeting sont répartis entre leurs services/initialiseurs; le service legacy DynamicForms applique aussi des changements de données et initialise le template système et les blocs Meeting. Aucun runner versionné n'a été introduit, faute de fixtures historiques représentatives et de résultats de tests.
- Le harness déclare 79 scénarios, dont le round-trip des 13 types dynamiques non-Meeting et des scénarios séparés Meeting, Workspace, sauvegardes et migrations historiques Client/LogicalId. **Nombre réellement exécuté : 0 observé.**
- Build de la solution en Debug via VS : **PASS**, logs observés : 4 projets réussis, 0 échec; MAUI compilé pour Android, iOS, Mac Catalyst et Windows. Avertissements `MVVMTK0045` présents dans plusieurs ViewModels/pages concernant l'AOT WinRT. Ce build ne comprend pas le harness absent de la solution et ne valide pas Android Release.
- Harness : **BLOCKED / NOT RUN**. `run_build` sur `Tests/SQLiteCoordinatorHarness/SQLiteCoordinatorHarness.csproj` a renvoyé que le projet n'était pas dans la solution. `run_tests(Project=SQLiteCoordinatorHarness)` a rapporté « Les tests à exécuter sont introuvables » et 0 test exécuté. La solution `UltimateManager.slnx` ne référence que Domain, Application, Infrastructure et MAUI.
- Tests framework standard, CI, validation manuelle appareil et benchmarks : **NOT RUN / non vérifiés**. Les réponses sans erreur de `get_errors` ne sont pas assimilées à un test ou un build.
- Les phases A, B, C, D et E restent incomplètes ; ne pas migrer le dernier ViewModel ni retirer le service historique avant le feu vert du harness/CI. Aucun début de Groupes.
- Complément Phase B : `CreateAndShareAsync` a été retiré de `ICompleteBackupService`/`CompleteBackupService`; `ToolsPage` exécute `CreateAsync()` puis `Share.Default.RequestAsync`. Le partage interactif est donc dans MAUI, mais l'assemblage de l'archive reste dans le service historique. Build Debug de la solution réussi, mais harness non inclus et aucun scénario fonctionnel exécuté.


## Dernier contrôle CI consigné — branche `refactor/architecture-foundation` (13/12/2026)

- Référence historique du contrôle : le run mentionné ci-dessous a été observé sur le code/documentation de décembre 2026 ; ce SHA n'est pas le HEAD courant. Toujours vérifier la branche et le run le plus récent avant d'intervenir.
- Workflow `49040106516` : **FAILURE**.
- Dernier run ayant compilé l'application : build Android **SUCCESS**.
- Harness : **FAILURE à la compilation**, avec appels de constructeurs obsolètes dans `Tests/SQLiteCoordinatorHarness/Program.cs` (3 appels ClientEditViewModel, 10 appels ClientDetailsViewModel).
- Les scénarios du harness n'ont pas été exécutés dans ce run. Les résultats précédents ne constituent donc pas une validation des changements récents.
- Mise à jour locale non validée : les 13 appels ont été réadressés aux signatures Application actuelles ; les scénarios SQLite utilisent les adaptateurs réels partageant le coordinator/Workspace, et les scénarios mémoire un double Application. Un test dédié de `CreateClientWithDraftAsync` est ajouté au harness, mais n'a pas été exécuté. Aucun build ou run CI postérieur n'a été observé ; le harness reste donc **à valider**.
- Prochaine action bloquante : exécuter le harness et CI, traiter les erreurs réelles sans réduire les assertions, et ne migrer `ClientDynamicRecordViewModel` qu'après succès.
- Aucun feu vert pour démarrer Groupes. `develop` n'a pas été modifiée et la PR #9 n'a pas été mergée.


## Alignement des décisions Groupes — 13/12/2026

Les formulations antérieures qui marquaient comme validée la coexistence de groupes locaux SQLite et de groupes partagés backend ont été corrigées. Le besoin d'un backend pour les groupes collaboratifs est confirmé ; l'existence d'un mode supplémentaire de groupes personnels locaux reste à arbitrer. Aucun des deux modes n'est encore implémenté.


## Mise à jour de l'ordre opérationnel — 13/12/2026

L'audit de l'architecte a correctement signalé que l'ancienne liste des prochaines étapes ne reflétait plus l'avancement : elle demandait encore l'extraction des entités, la définition initiale des ports et le déplacement du coordinateur, alors que ces éléments sont déjà présents au moins partiellement. La liste a été remplacée par l'ordre actif du plan directeur : adapter le harness, terminer `ClientDynamicRecordViewModel`, supprimer le service historique après preuve, puis sauvegardes/fichiers, composition/Presentation, migrations versionnées et validation complète. Groupes reste après les critères A à E.


## Mise à jour vérifiée — 13/12/2026, reprise d'isolation

- Branche : `refactor/architecture-foundation`; HEAD observé au moment de la mise à jour : `2bc708f58367a48ea2379457e9a95ca1e30cba8f`.
- Harness CI `49055171345`, commit `4bd9b3118a80d164775c18e1dc5210956f26efc7` : **SUCCESS**, 79 PASS, 0 FAIL. Les cas 16 et 17 restent `NOT_TESTED` (injection de défaillance de fermeture et de libération du verrou non disponible).
- Un test supplémentaire a validé le writer de snapshot JSON : round-trip, remplacement atomique et annulation.
- `ClientDynamicRecordViewModel` a été migré vers des ports Application obligatoires ; ses chemins legacy ont été retirés. `MauiProgram` n'enregistre plus `IDynamicFormService`/`SqliteDynamicFormService`.
- Le contrat et l'implémentation de snapshot JSON sont maintenant dans Application et Infrastructure.
- Les commandes d'ajout de champ acceptent un libellé vide ; la validation UI n'impose plus le champ obligatoire/facultatif.
- Une nouvelle CI sur le HEAD `2bc708f` est en cours au moment de cette note : harness et build Android doivent tous deux terminer avec succès avant de considérer cette tranche validée.
- Aucun code Groupes, backend, synchronisation ou migration destructive n'a été commencé.



## Reprise vérifiée — 13/12/2026, HEAD `09c48c3f3e7407619d36007ba79cfd72ad076446`

Cette section remplace les statuts CI historiques ci-dessus lorsqu'ils se contredisent.

- Branche contrôlée : `refactor/architecture-foundation`.
- Harness SQLite/dynamic forms : workflow `49060345981`, **SUCCESS**. Résultat détaillé du harness : **79 PASS, 0 FAIL, 2 NOT_TESTED**. Les deux cas non testés restent les injections d'échec à la fermeture SQLite et à la libération du verrou.
- Build MAUI Android : même workflow `49060345981`, **SUCCESS**.
- Un second workflow `49060348935` sur le même SHA a également terminé **SUCCESS**.
- PR #9 reste ouverte et en brouillon ; base `develop`. Aucun merge effectué et aucune modification de `develop`.

### État opérationnel des phases d'isolation

| Phase | État vérifié | Travail restant |
|---|---|---|
| A — DynamicForms | Migration des ViewModels de production vers les ports Application faite ; harness CI vert sur le HEAD contrôlé. | Retirer le service et les modèles historiques seulement après migration de leurs consommateurs de test/sauvegarde et preuve de compatibilité. |
| B — Sauvegardes/fichiers | Writer ZIP et lecteur de pièces jointes isolés dans Infrastructure ; tests de publication atomique, annulation, doublons et traversal couverts par le harness vert. | `CompleteBackupService` reste dans MAUI et lit encore directement les anciennes entités `Models.DynamicForms`. Extraire d'abord la lecture du snapshot et son mapping, sans casser le format ZIP v3. |
| C — Composition | Plusieurs résolutions Service Locator ont été supprimées et la dépendance de sauvegarde a été réduite à `IClientBackupSnapshotService`. | Audit exhaustif des pages/services restants et contrôles de frontières plus complets ; navigation runtime non validée. |
| D — Migrations SQLite | Coordinateur et initialiseurs existants présents. | Pas encore de runner versionné/journalisé ; inventorier et couvrir les schémas historiques avant toute migration. |
| E — Validation finale | Harness et build Android Release verts sur le HEAD contrôlé. | Scénarios NOT_TESTED, tests sur appareil, historique réel des bases et mesures de performance restent à traiter. |

### Audit ciblé des entités DynamicForms historiques

- `Models/DynamicForms/DynamicFormModels.cs` porte encore les attributs SQLite et les noms de tables historiques (`EntityTemplates`, `BlockDefinitions`, `FieldDefinitions`, `BlockTemplates`, `BlockTemplateFields`, `EntityRecords`, `BlockInstances`, `FieldValues`).
- `Services/CompleteBackupService.cs` interroge directement ces types et les sérialise dans les entrées historiques du ZIP. Il est donc incorrect de déplacer simplement ce service dans Infrastructure : cela ferait dépendre cette couche des modèles MAUI.
- `Services/SqliteDynamicFormService.cs` et son contrat legacy restent présents pour l'historique/harness ; ils ne sont plus enregistrés dans la composition MAUI.
- Infrastructure possède déjà des lignes de persistance distinctes dans `src/UltimateManager.Infrastructure/Persistence/Entities/DynamicForms/DynamicFormRows.cs`, utilisées par les nouvelles queries/commands.
- Prochaine tranche Phase B : définir un snapshot de sauvegarde indépendant des modèles MAUI, puis implémenter dans Infrastructure la lecture SQLite et le mapping des lignes historiques vers ce snapshot. Préserver strictement les noms de tables/colonnes existants et le format d'archive v3 ; ajouter des tests de round-trip/compatibilité avant de retirer les anciens modèles.
- Les propriétés historiques `IsRequired` ne doivent pas être supprimées à l'aveugle : l'option obligatoire/facultatif a disparu de l'interface, mais les colonnes peuvent encore exister dans les bases et les archives anciennes. Leur retrait éventuel relève d'une migration explicite et rétrocompatible.

**Règle inchangée : aucun développement Groupes avant validation des critères de sortie A à E.**


## Reprise vérifiée — extraction sauvegardes (13/12/2026)

- Branche refactor/architecture-foundation; HEAD observé : 81e75dbf8e5d49dee2a08bf25bdfde6243c8dc5e.
- Phase B : ICompleteBackupSnapshotReader et les DTO de snapshot ZIP v3 sont dans Application; SqliteCompleteBackupSnapshotReader est dans Infrastructure et lit les tables historiques sans dépendre de Models.DynamicForms.
- CompleteBackupService et ICompleteBackupService ont été déplacés dans Application. La logique MAUI restante se limite à l'enregistrement DI et au partage interactif dans ToolsPage; l'accès SQLite et la lecture des pièces jointes restent dans Infrastructure.
- Les noms des entrées ZIP v3 et les propriétés sérialisées historiques sont préservés. Le scénario 46 vérifie le scope Workspace, les entrées, les clients, rendez-vous et pièces jointes; les scénarios 80/81 couvrent l'écriture ZIP atomique et le lecteur de pièces jointes.
- CI sur le HEAD 81e75db, workflow 49062165518 : harness SUCCESS, RESULT failed=0; les scénarios 16 et 17 restent explicitement NOT_TESTED (injection d'échec fermeture/libération). Build Android Release encore IN_PROGRESS au dernier contrôle.
- Phase B reste partielle : restauration complète toujours désactivée; les contrôles de compatibilité supplémentaires et le découplage des derniers effets secondaires de snapshot restent à examiner.
- Phases C, D et E non terminées. Aucun code Groupes, aucun changement sur develop, PR #9 non mergée.

## Rapport de progression — 13/12/2026

Référence de suivi : branche `refactor/architecture-foundation`, HEAD `1f99a760f7ff9918d7dfdc24aeb2489b5f57e256`.
Les pourcentages ci-dessous sont des estimations d'avancement du chantier d'isolation avant Groupes, calculées sur les livrables et critères de sortie (et non sur le nombre de commits).

| Phase | Avancement estimé | État |
|---|---:|---|
| A — Isolation DynamicForms | 95 % | Implémentation migrée; CI précédente verte, confirmation sur le HEAD courant en cours |
| B — Sauvegardes et fichiers | 60 % | Extraction des ports/adaptateurs et écriture atomique; restauration complète et découplage final à traiter |
| C — Composition et Presentation | 35 % | Plusieurs Service Locators retirés; inventaire/extraction Presentation incomplets |
| D — Migrations SQLite versionnées | 15 % | Inventaire des migrations effectué; runner versionné et fixtures historiques à construire |
| E — Validation globale | 25 % | Harness et CI actifs; validations appareil, scénarios non testés et audits finaux manquants |
| **Global — phases A à E** | **46 %** | Moyenne indicative des cinq phases, sans pondération |

### Dernière tranche réalisée
- Réordonnancement de `CompleteBackupService.CreateAsync` : la régénération du snapshot JSON précède désormais la publication atomique du ZIP.
- Le stub `ClientBackupStub` permet de simuler une exception pendant la régénération.
- Ajout du scénario `82_COMPLETE_BACKUP_SNAPSHOT_FAILURE_PREVENTS_ARCHIVE_PUBLICATION`, qui vérifie qu'aucune archive finale ni temporaire n'est publiée si le snapshot échoue.
- Commits de la tranche : `1794c82`, `399c081`, `1f99a76`.

### Validation
- Run #763 : harness SQLite/DynamicForms SUCCESS et build Android SUCCESS sur le commit précédent.
- Run #764 (push) et #765 (pull request), sur le HEAD indiqué : en cours au dernier contrôle. Le nouveau scénario 82 n'est donc pas encore déclaré validé.
- Aucun test sur appareil réel n'est déclaré effectué dans cette tranche.

### Prochaines priorités
1. Faire passer le run CI du nouveau scénario 82 et corriger toute régression.
2. Découpler proprement la régénération du snapshot JSON des opérations CRUD SQLite : aucune erreur secondaire ne doit faire annoncer un échec après commit.
3. Couvrir les échecs et la reprise des snapshots sans masquer les erreurs.
4. Terminer l'isolation des services fichiers/partage et traiter la restauration complète.
5. Reprendre C, D et E; ne pas démarrer Groupes avant les critères de sortie.

## Rapport de progression — mise à jour après découplage CRUD (13/12/2026)

HEAD de code : `b1279c2191b8165abff7e7a3fc657ccf6e72024a` sur `refactor/architecture-foundation`.
Avancement estimé selon les livrables et critères de sortie :

| Phase | Avancement | État |
|---|---:|---|
| A — Isolation DynamicForms | 95 % | Implémentation migrée; CI précédente verte, vérification continue |
| B — Sauvegardes et fichiers | 65 % | CRUD découplé du snapshot inline; restauration complète et audit restant |
| C — Composition / Presentation | 35 % | Injection améliorée, extraction incomplète |
| D — Migrations versionnées | 15 % | Inventaire fait, runner et fixtures historiques manquants |
| E — Validation globale | 25 % | CI automatisée, appareil et validations complémentaires manquants |
| **Global A à E** | **47 %** | Moyenne indicative, phases pondérées également |

### Tranche ajoutée
- `SqliteClientService` dépend maintenant de `IAutomaticBackupService`, et non de `IClientBackupSnapshotService`.
- Après Create/Update/Delete, le service SQLite ne régénère plus le JSON inline : il met une sauvegarde automatique coalescée en file.
- La génération du snapshot JSON reste exécutée par le traitement de sauvegarde complet; ses erreurs sont journalisées par `AutomaticBackupService`, sans transformer une mutation SQLite déjà validée en faux échec.
- Le harness vérifie qu'une erreur configurée sur le snapshot n'empêche pas Create/Update/Delete, et que chaque mutation demande une sauvegarde automatique.
- Les assertions Workspace du harness vérifient désormais le nombre de demandes de sauvegarde; le périmètre des archives par Workspace reste couvert par les scénarios de snapshot/ZIP.
- Commits de la tranche : `47f5743`, `841a31c`, `4113112`, `b1279c2`.

### Validation
- Run #764 : harness **80 PASS, 0 FAIL**, scénarios 16 et 17 **NOT_TESTED**; scénario 82 PASS. Build Android Release **SUCCESS**, 0 warning, 0 error.
- Run #771 : lancé sur le commit `4113112`, donc antérieur au dernier petit correctif qui remplace aussi les appels de Update/Delete. Ne pas l'utiliser comme preuve de validation du HEAD `b1279c2`.
- Validation CI du HEAD `b1279c2` : à obtenir. Pas de test appareil réel déclaré.

### Prochaines priorités
1. Obtenir une CI sur le HEAD contenant le découplage des trois opérations CRUD.
2. Examiner et fiabiliser la coalescence / annulation / cycle de vie de `AutomaticBackupService`.
3. Finir l'isolation des adaptateurs de fichiers et définir une stratégie sûre de restauration.
4. Poursuivre C et D, puis effectuer l'audit E. Groupes restent bloqués jusque-là.

## Rapport de progression — découplage des sauvegardes (13/12/2026)

HEAD de code : `54eb67c3cc57d0d246d7fd0befbae81e22c5b3e5`, branche `refactor/architecture-foundation`.

| Phase | Avancement estimé | État |
|---|---:|---|
| A — Isolation DynamicForms | 95 % | Implémentation migrée; CI précédente verte, confirmation finale toujours requise |
| B — Sauvegardes et fichiers | 70 % | Snapshot séparé de MAUI et CRUD découplé; restauration/compatibilité restent à traiter |
| C — Composition / Presentation | 35 % | Plusieurs Service Locators retirés; extraction Presentation incomplète |
| D — Migrations SQLite versionnées | 15 % | Inventaire effectué; runner et fixtures historiques manquants |
| E — Validation globale | 25 % | Harness et CI actifs; appareil réel et audit complet manquants |
| **Global A à E** | **48 %** | Moyenne indicative des cinq phases |

### Modifications supplémentaires
- `SqliteClientService` utilise désormais `IAutomaticBackupService` après Create/Update/Delete. La génération JSON n'est plus exécutée dans le chemin synchrone de la mutation SQLite.
- Une suppression sans contact correspondant ne programme plus de sauvegarde inutile.
- `SqliteClientDetailsPersistenceService` ne transmet plus le token d'annulation à la demande de sauvegarde après commit : une annulation arrivée après la transaction ne transforme pas une sauvegarde métier réussie en échec apparent.
- Le service MAUI `ClientBackupService` ne gère plus l'écriture du snapshot JSON. Il conserve uniquement le partage et la sélection/import de fichiers.
- Nouveau `JsonClientBackupSnapshotService` dans Infrastructure, branché sur le port Application `IClientBackupSnapshotService`.
- Le contrat MAUI `IClientBackupService` ne porte plus `RegenerateAsync`.
- Le test d'architecture vérifie maintenant la présence de l'adaptateur JSON et l'absence de responsabilité snapshot dans le service MAUI.
- Le harness vérifie que les opérations CRUD n'appellent que la mise en file de la sauvegarde et qu'une suppression sans effet ne la programme pas.

### Validation connue
- Run #764 : **80 PASS, 0 FAIL**, deux scénarios explicitement `NOT_TESTED` (injection d'échec fermeture/libération SQLite); Android Release SUCCESS.
- Runs intermédiaires #771 et #777/#787 ont révélé respectivement des appels CRUD non encore tous migrés et des assertions de comptage incorrectes; les corrections correspondantes ont été poussées.
- Run #790, lancé sur le code avec le correctif de suppression sans effet : **en cours** au dernier contrôle. Ne pas déclarer ce HEAD validé avant la conclusion de ses jobs.
- Aucun test sur appareil Android réel déclaré.

### Prochaines priorités
1. Confirmer le run #790 sur le HEAD contenant le découplage CRUD et l'adaptateur JSON.
2. Ajouter/valider une stratégie de reprise observable des sauvegardes automatiques après échec.
3. Définir les règles de compatibilité et de restauration sûre; la restauration complète reste volontairement indisponible.
4. Continuer l'audit C (composition) et D (migrations versionnées), puis lancer la validation E.
5. Aucun développement Groupes avant les critères de sortie A à E.



## Validation vérifiée — reprise du 13/12/2026, HEAD `1147b3d2bf61eab2059f916faa1a19593710eeae`

- Branche : `refactor/architecture-foundation`.
- Workflow GitHub Actions #803 (run ID `49129660145`) : **SUCCESS** pour les deux jobs.
  - Harness SQLite / DynamicForms : **SUCCESS**.
  - Build MAUI Android : **SUCCESS**.
- Résultat détaillé du harness : **81 PASS, 0 FAIL, 2 NOT_TESTED**.
  - Le scénario `83_AUTOMATIC_BACKUP_RETRIES_TRANSIENT_FAILURES` est **PASS** : deux échecs transitoires simulés, puis réussite à la troisième tentative.
  - Les scénarios 16 et 17 restent explicitement **NOT_TESTED** : injection d'échec de fermeture SQLite et de libération interne du verrou non disponible.
  - Le scénario 82 relatif à l'absence de publication ZIP après échec du snapshot est **PASS**.
- Le build Android valide la compilation MAUI Android sur ce SHA. Aucun test sur appareil physique n'est déclaré.
- Le retry automatique est donc couvert par un test de régression exécuté en CI, et non seulement compilé.
- PR #9 reste ouverte en brouillon. Aucun merge et aucune modification de `develop`.

### Prochaine tranche — Phase D, préparation non destructive

Avant d'introduire `PRAGMA user_version` ou un runner de migrations, inventorier toutes les initialisations de schéma sur le HEAD courant, identifier les bases historiques réellement supportées et construire des fixtures représentatives. Ne pas modifier les schémas utilisateurs ni marquer une version tant que cette cartographie n'est pas établie.


## Rapport de progression — migrations historiques DynamicForms et Meetings (13/12/2026)

HEAD de code : `f611087e4cf997355307339e46eff8094c392696` sur `refactor/architecture-foundation`.

- Scénario 86 ajouté et validé : les anciens modèles partagés restent réutilisables, le modèle historique « Fiche client » est privé et les fiches contact sont rattachées à leur propriétaire depuis les enregistrements existants.
- Correctif de migration : l'initialiseur inspecte EntityTemplates avant CreateTableAsync, car l'ajout automatique de colonnes peut masquer l'absence initiale de IsReusable. Lorsque cette colonne était absente, le backfill restaure les valeurs historiques (IsReusable=1 pour les modèles partagés, sauf exceptions privées), puis rattache les fiches aux contacts dans une transaction.
- Scénario 87 ajouté et validé : migration d'une table Meetings historique sans ReminderEnabled ni ReminderMinutesBefore, conservation des rendez-vous, valeurs par défaut et idempotence.
- Scénarios 84, 85, 86 et 87 : PASS dans le harness sur le HEAD f611087; résultat `failed=0`.
- Run #847 / ID `49142777298` : harness SUCCESS. Build Android encore en cours lors de la rédaction de cette entrée; ne pas le considérer comme validé avant la conclusion du job.
- Aucun runner versionné ni PRAGMA user_version n'a été introduit. Aucune base utilisateur n'a été modifiée.

### Prochaines priorités
1. Confirmer le build Android et la CI du HEAD documentaire/code le plus récent.
2. Compléter les fixtures historiques Clients/Workspace/Meetings et vérifier les relations inter-Workspace.
3. Préparer le runner versionné uniquement après détermination fiable de la version initiale à partir du schéma.
4. Continuer l'extraction Presentation et l'audit de composition avant d'ouvrir le chantier Groupes.

## Complément — socle du runner SQLite (13/12/2026)

- Ajout du contrat `ISqliteMigration` et du runner `SqliteMigrationRunner` dans Infrastructure.
- Le runner applique les migrations manquantes dans une transaction unique; chaque `PRAGMA user_version` est écrit après l'application de la version correspondante.
- Protection fail-closed : refus d'une base déjà peuplée mais encore en `user_version = 0`, d'une version future inconnue et d'une séquence de migrations avec un trou.
- Scénario 88 `SQLITE_MIGRATION_RUNNER_FAIL_CLOSED_AND_ATOMIC` : PASS dans le harness sur le commit `d4b4e9cee63f64b3b11f9d2fbea0dca533cdc322`, avec `failed=0`.
- Le runner n'est pas encore enregistré dans `MauiProgram` et ne remplace aucun initialiseur existant. Cette retenue est intentionnelle tant que le classificateur des bases historiques et les fixtures multi-générations ne sont pas établis.
- CI du commit `d4b4e9c` : harness PASS; build Android encore en cours au moment de cette entrée.