# UltimateManager — état de session courant

Dernière mise à jour : 13/12/2026

> Ce fichier remplace les anciennes autorisations de mission historiques. Les missions de novembre 2026 et leurs branches/PR ne sont plus des autorisations actives.

## Mission active — isolation architecturale avant Groupes

- Branche autorisée : `refactor/architecture-foundation`.
- HEAD : ne pas figer un SHA dans ce document ; récupérer le HEAD réel de `refactor/architecture-foundation` au début de chaque mission.
- PR #9 : https://github.com/Ataraxys/ultimatemanager/pull/9 — brouillon, ne pas merger sans autorisation explicite.
- `develop` ne doit pas être modifiée.
- Objectif : terminer l'isolation des services et ViewModels, stabiliser les contrats Application, les adaptateurs et le harness, puis seulement réévaluer l'entrée dans le module Groupes.
- Lire `docs/02-roadmap/ARCHITECTURE-ISOLATION-PLAN.md`, `IMPLEMENTATION_STATUS.md`, `docs/01-architecture/ARCHITECTURE_TARGET.md` et `DECISIONS.md` avant tout travail transversal.

## État de la migration DynamicForms

ViewModels déjà migrés vers les ports Application :
- `TemplatesViewModel` : `IDynamicFormQueries`, `IDynamicFormCommands`, sauvegarde.
- `TemplateEditorViewModel` : ports Application.
- `ClientsViewModel` : `IClientService`, dépendance DynamicForms inutilisée retirée.
- `ClientDetailsViewModel` : ports queries/commands.
- `ClientEditViewModel` : ports queries/commands.

Encore à traiter :
- `ClientDynamicRecordViewModel` reste fortement dépendant de `IDynamicFormService`, avec des ports Application optionnels et plusieurs chemins de fallback historiques.
- `MauiProgram.cs` conserve l'enregistrement legacy `IDynamicFormService -> SqliteDynamicFormService`.
- Le harness est adapté localement pour les signatures actuelles ; validation obligatoire avant de retirer le dernier chemin historique.

## Dernier blocage CI observé — harness SQLite (historique)

Dernier workflow diagnostiqué : `49040106516`.
- Build Android : SUCCESS.
- Job SQLite/dynamic forms regression harness : FAILURE à la compilation.
- Le harness n'a pas exécuté ses scénarios dans ce run.
- Au moment de ce run, 13 instanciations utilisaient les anciennes signatures : 3 `ClientEditViewModel` et 10 `ClientDetailsViewModel`.
- Causes : paramètres Application requis désormais absents : `IDynamicFormQueries`, `IDynamicFormCommands` et/ou `IClientDetailsPersistenceService`.
- Ne pas corriger en réintroduisant un constructeur de compatibilité legacy dans les ViewModels de production.
- Stratégie : doubles Application fidèles pour les scénarios mémoire ; véritables `SqliteDynamicFormQueries` et `SqliteDynamicFormCommands` pour les scénarios SQLite avec le même coordinator et Workspace ; injecter explicitement `IClientDetailsPersistenceService`.
- Le détail du diagnostic a été consigné dans `ARCHITECTURE-ISOLATION-PLAN.md`.

Depuis ce run historique, adaptation locale effectuée dans `Program.cs` : appels Application, doubles mémoire, adaptateurs SQLite partageant le coordinator/Workspace et injection de `IClientDetailsPersistenceService`. Le scénario 78 couvre `CreateClientWithDraftAsync`; le scénario 79 couvre le writer snapshot JSON. Aucun scénario n'est déclaré validé.

## Prochaine séquence obligatoire

1. Rendre le harness standalone accessible à une validation Visual Studio (projet non référencé par `UltimateManager.slnx`) sans changer son type en faux test framework; construire puis exécuter réellement ses 79 scénarios.
2. Relancer la CI sur le code actuel ; confirmer que les scénarios tournent réellement et que les builds concernés passent.
3. Seulement après preuve verte : migrer `ClientDynamicRecordViewModel` vers les ports Application obligatoires et supprimer les fallbacks legacy après inventaire global.
4. Supprimer l'enregistrement legacy en DI uniquement quand plus aucun consommateur de production ne l'utilise, puis vérifier les tests/builds.
5. Réviser architecture cible, état d'implémentation et décisions à partir du code et des résultats observés.

## Architecture future et limites de décision

- Contacts : fonctionnement local SQLite sans backend requis ; un futur Workspace partagé pourra utiliser une API authentifiée.
- Domain/Application restent indépendants de SQLite et HTTP ; Infrastructure fournit des adaptateurs distincts.
- Les identités locales et distantes doivent être liées explicitement ; pas de supposition sur les IDs.
- Les groupes collaboratifs nécessiteront un backend comme autorité pour groupes, membres, rôles et permissions.
- La possibilité de groupes personnels locaux en plus des groupes partagés n'est pas arbitrée. Les documents qui affirment que les deux modes sont déjà une décision validée doivent être corrigés.
- Modèle conceptuel conservé : `Activity -> Groups -> GroupContactMembers`. Les contacts ne contiennent pas les GroupIds ; DynamicForms reste indépendant.
- Ne pas construire maintenant le backend, l'authentification, la synchronisation, les migrations de tables Groupes ou les règles détaillées.
- La préférence cartographique cible est OpenStreetMap, mais le code actuel enregistre `GoogleMapProvider`. Ne pas prétendre que le fournisseur a été basculé.

## Règles de collaboration

- Un responsable par périmètre ; pas de modifications concurrentes des mêmes fichiers.
- Une demande « continue » ou une mission d'implémentation explicite signifie poursuivre les tâches autorisées, pas refaire un plan à chaque tour.
- Tout prompt d'agent doit demander un rapport final copiable dans la conversation avec statut, périmètre, fichiers, décisions, tests/preuves, risques, blocages, branche/SHA vérifiés et prochaines étapes.
- Enregistrer une copie unique dans `docs/ai-handoff/inbox/` pour les missions qui le permettent ; aucun SHA ou push inventé.
- Les agents ne font pas d'opérations Git par défaut. L'utilisateur garde le contrôle des branches, commits, pushes et merges.
- Ne jamais modifier `develop`, merger PR #9 ou changer de branche sans autorisation explicite.
- Ne jamais utiliser la vraie base SQLite ni des données réelles pour les tests.
- Ne jamais annoncer une mission terminée sans tests verts et preuves suffisantes.

## Mise à jour de reprise — 13/12/2026

Les changements locaux de composition de la poursuite sont partiels : `App` reçoit `AppShell` directement; `AppShell.Services` n'est plus exposé; `AgendaPage`, `ClientDetailsPage` et `ClientEditPage` reçoivent une factory `Func<MeetingEditorViewModel>`; `TemplatesPage` reçoit directement les dépendances nécessaires. Le scénario architectural existant vérifie statiquement l'absence de `IServiceProvider`/`GetRequiredService` dans ces parcours ciblés. Cela ne démontre ni l'activation des routes Shell ni le build.

État de validation courant : le harness contient 79 scénarios déclarés (le point de reprise antérieur mentionnait 78 avant ajout du scénario snapshot JSON). Aucun scénario, test, build Android Release, test manuel ou CI n'a été exécuté/observé dans cette poursuite. Tout reste NOT RUN. Les retours vides de `get_errors` ne sont pas une preuve de compilation.

Validation Visual Studio effectuée ensuite : build Debug de la solution **PASS**, logs affichent « 4 réussite(s), 0 échec(s) » et sorties MAUI Debug pour Android, iOS, Mac Catalyst et Windows. Plusieurs avertissements `MVVMTK0045` WinRT/AOT ont été consignés. Le harness ciblé n'a pas pu être compilé car il est absent de la solution (`Project ... was not found in the current solution`); Test Explorer a rapporté « Les tests à exécuter sont introuvables », 0 test exécuté. Android Release, CI, tests runtime et appareil restent NOT RUN. `UltimateManager.slnx` référence les projets Domain, Application, Infrastructure et MAUI, mais pas `Tests/SQLiteCoordinatorHarness`.

Les migrations SQLite sont toujours dispersées. Le service `SqliteDynamicFormService` historique effectue également des backfills et crée/complète le template système et les structures Meeting; aucune migration versionnée n'a été ajoutée, car les fixtures historiques représentatives et la validation préalable manquent. Ne pas déplacer ces règles ni modifier le schéma tant que ce prérequis n'est pas satisfait.

Suite obligatoire : exécuter le harness dans Visual Studio, traiter les échecs sans réduire les assertions, puis builds solution et Android Release. Après résultat vert seulement, migrer `ClientDynamicRecordViewModel` vers les ports obligatoires. Continuer séparément l'extraction de `CompleteBackupService`; ne pas déclarer B/C/D/E terminées et ne pas commencer Groupes.

Complément sauvegardes : `ICompleteBackupService` expose maintenant `CreateAsync` sans commande de partage. `ToolsPage` crée puis partage l’archive via `Share.Default`; `AutomaticBackupService` continue à appeler uniquement `CreateAsync`. `CompleteBackupService` conserve toutefois la lecture SQLite, l’assemblage/sérialisation ZIP et la publication temporaire. Appels résiduels à `CreateAndShareAsync` non trouvés. Solution Debug compilée; aucun scénario harness exécuté.


## Reprise d'exécution — 13/12/2026

- HEAD de code observé au démarrage de cette mise à jour : `2bc708f58367a48ea2379457e9a95ca1e30cba8f`; les commits documentaires qui suivent font avancer le HEAD.
- CI `49055171345`, commit `4bd9b3118a80d164775c18e1dc5210956f26efc7` : harness SQLite/DynamicForms SUCCESS, **79 PASS, 0 FAIL**. Les cas 16 et 17 sont explicitement NOT_TESTED (pannes injectées fermeture/libération).
- `ClientDynamicRecordViewModel` a été migré vers `IDynamicFormQueries` et `IDynamicFormCommands` obligatoires ; plus aucun fallback `IDynamicFormService` dans ce ViewModel.
- L'enregistrement `IDynamicFormService -> SqliteDynamicFormService` a été retiré de `MauiProgram`. Les fichiers legacy restent présents pour les tests de compatibilité du harness, pas dans la composition MAUI.
- Les commandes d'ajout de champ acceptent le libellé vide ; la validation métier ne réintroduit pas de caractère obligatoire/facultatif.
- Les ports Application et l'adaptateur Infrastructure du snapshot JSON sont ajoutés et testés par le scénario 79.
- CI sur le HEAD `2bc708f` : harness et Android en cours au dernier contrôle ; ne pas déclarer la migration validée sur HEAD tant que les deux jobs ne sont pas verts.
- Pas de Groupes, backend, synchronisation ou migration destructive commencés. Priorité suivante après CI : terminer Phase B (séparation snapshot/assemblage ZIP/accès fichiers/partage MAUI), puis C et D.


## Reprise suivante — extraction du writer ZIP

- Le chemin ZIP reste injecté dans `CompleteBackupService`; le service ne lit pas `FileSystem.AppDataDirectory`.
- `IBackupArchiveWriter` / `BackupArchiveEntry` ont été ajoutés dans Application; `ZipBackupArchiveWriter` publie depuis un fichier `.tmp` dans Infrastructure.
- `CompleteBackupService` utilise ce port. La lecture SQLite, la sélection Workspace et la préparation des données/pièces jointes restent dans le service côté hôte : Phase B n'est pas achevée.
- Le harness passe à 80 scénarios déclarés. Le scénario 80 couvre le writer ZIP et compile, mais n'a pas tourné dans cette reprise.
- Build ciblé harness et build solution : PASS selon les sorties Visual Studio « Génération réussie ».
- Test Explorer : 0 test exécuté, aucun test découvert pour ce projet console. CI, Android Release, appareil et benchmarks restent NOT RUN.
- La recherche de fichiers pour `IServiceProvider`, `GetRequiredService`, `App.Services` et `Application.Current.Services` n'a retourné aucun fichier correspondant dans cette reprise; ce résultat de recherche n'est pas une validation runtime exhaustive.
- Aucun changement de schéma SQLite, aucune opération Git et aucun travail Groupes réalisés.

## Reprise suivante — lecteur des pièces jointes

- Application définit `IBackupAttachmentReader`; Infrastructure fournit `LocalBackupAttachmentReader`, qui copie un fichier vers le flux ZIP et lève `FileNotFoundException` si le chemin manque.
- `CompleteBackupService` délègue la lecture de pièces jointes, préservant le nom métier dans le message d'erreur; la préparation du snapshot et le filtrage Workspace restent dans le service MAUI.
- Scénario 46 renforcé pour vérifier format v3 et ensemble des entrées JSON. Scénario 80 couvre le writer ZIP, succès/échec/annulation. Scénario 81 couvre la lecture binaire et le fichier absent. Harness déclare 81 scénarios.
- Contrôle architectural étendu à l'enregistrement DI des adaptateurs de sauvegarde et à l'absence du service legacy DynamicForms dans `MauiProgram`.
- Après ces changements : build harness ciblé PASS (« Génération réussie »), build solution PASS (« Génération réussie »), Test Explorer 0 test découvert/exécuté. Erreurs de compilation transitoires sur placement du test 81 corrigées avant les builds réussis.
- Les scénarios du harness, CI, Android Release, test appareil et benchmark restent NOT RUN. Phases B/C/D/E ne sont pas déclarées achevées.


## État courant — extraction des sauvegardes, 13/12/2026

- Branche autorisée : refactor/architecture-foundation.
- HEAD observé : 81e75dbf8e5d49dee2a08bf25bdfde6243c8dc5e.
- Phase B : snapshot complet et DTO v3 dans Application; lecteur SQLite dans Infrastructure; orchestrateur et interface de sauvegarde déplacés de MAUI vers Application; writer ZIP et lecteur des pièces jointes isolés dans Infrastructure.
- CI 49062165518 : harness SUCCESS, RESULT failed=0; deux scénarios de défaillance injection (16 et 17) restent NOT_TESTED. Build Android Release IN_PROGRESS au dernier contrôle.
- Le format ZIP v3 et le filtrage Workspace sont couverts par le scénario 46; writer ZIP atomique et lecture des pièces jointes par 80/81.
- Phase B reste partielle : restauration désactivée et derniers effets secondaires de snapshot JSON à auditer. Phases C/D/E non terminées.
- Ne pas commencer Groupes, ne pas modifier develop, ne pas merger PR #9.
