# Revue globale — performance, mémoire et UX

Date : 31 décembre 2026  
Branche : `feature/pre-playstore-hardening`

## Périmètre et niveau de preuve

Revue statique du code source de la branche, centrée sur le répertoire de contacts, SQLite, la synchronisation des objets Liste, les sauvegardes automatiques et le détail Agenda. Aucun profilage Android, aucune mesure de heap/GC et aucun test tactile sur appareil n'ont été exécutés pendant cette revue. Les constats ci-dessous distinguent donc les coûts visibles dans le code des hypothèses qui nécessitent une mesure runtime.

## Constats prioritaires

### P1 — Synchronisation des listes : motif N+1 et absence d'unité transactionnelle globale

Fichier : `src/UltimateManager.Infrastructure/Persistence/Lists/ListSynchronizationService.cs`

Pour chaque occurrence déjà liée, le service recharge un enregistrement complet, compare ses champs, puis peut effectuer une écriture des valeurs et une autre écriture du lien. Pour chaque nouvelle occurrence, il crée la fiche, enregistre les valeurs puis le lien. Chaque appel repasse par le coordinateur SQLite, qui sérialise les accès. Le coût augmente donc avec le nombre d'occurrences et de passages SQLite.

Le service lit aussi deux fois les occurrences du fournisseur (avec critères et sans critères) afin de distinguer « hors critères » de « source absente ». Cette distinction est utile et ne doit pas être supprimée, mais le fournisseur Agenda devrait pouvoir retourner les deux ensembles dans une seule lecture cohérente.

Risque fonctionnel associé : une synchronisation interrompue au milieu de la boucle peut laisser des fiches créées sans lien ou des mises à jour partielles. Les opérations individuelles sont protégées, mais la synchronisation complète n'est pas atomique.

Correction partielle appliquée : la sauvegarde des valeurs d'une fiche valide maintenant le modèle et les champs en lectures groupées, puis charge les valeurs existantes en une seule lecture avant les insertions/mises à jour. Cela supprime plusieurs recherches SQLite par champ. Le service de synchronisation conserve toutefois encore une lecture de fiche et des écritures de lien par occurrence ; le regroupement multi-fiches/liens et les tests d'interruption/reprise restent à faire avant de déclarer ce P1 résolu.

### P1 — Sauvegarde automatique potentiellement trop fréquente et coûteuse

Fichier : `Services/AutomaticBackupService.cs`

Chaque appel à `SaveAfterChangeAsync` attend le verrou puis génère une sauvegarde complète. Le verrou empêche les générations concurrentes, mais ne fusionne pas les demandes : plusieurs modifications rapprochées peuvent déclencher plusieurs snapshots ZIP complets successifs. Le coût CPU, I/O et allocations peut devenir important sur mobile, notamment avec des documents joints.

Correction recommandée : coalescer les demandes (une seule génération après une courte période de calme), garantir un flush explicite à la fermeture ou à la demande utilisateur, et conserver un indicateur « sauvegarde en attente/échouée ». Ne pas introduire ce changement sans vérifier les contrats d'appel : certains appelants peuvent actuellement attendre la fin effective de la sauvegarde.

### P1 — Répertoire contacts : recherche et tri recalculés à chaque caractère

Fichier : `ViewModels/ClientsViewModel.cs`

La recherche est locale (bonne décision : pas de requête SQLite par caractère), mais chaque changement de texte relance immédiatement le filtrage, le tri et la synchronisation de l'ObservableCollection. Le pipeline matérialise une liste et plusieurs ensembles temporaires. Sur un grand répertoire, cela provoque du travail UI et des allocations répétées pendant la frappe.

Correction recommandée : debounce court (environ 150–250 ms), annulation de la recherche précédente, puis application du résultat sur le thread UI. Mesurer le seuil avant d'introduire pagination/virtualisation ; ne pas remplacer la liste actuelle par CollectionView sans profilage tactile.

### P2 — Allocation doublée lors de la mise à jour des tags

Fichier : `ViewModels/ClientsViewModel.cs`

`UpdateClientTagsAsync` matérialisait deux fois `_sourceClients` en liste pour trouver puis remplacer le contact. Correction appliquée : un seul snapshot est désormais créé et réutilisé.

### P2 — Agenda : rechargement complet des contacts pour enrichir un mois

Fichier : `ViewModels/AgendaViewModel.cs`

À chaque changement de mois, le ViewModel charge les rendez-vous du mois puis tous les contacts, uniquement pour résoudre les noms des contacts liés. C'est simple et cohérent pour un petit volume, mais inutilement large lorsque l'utilisateur possède beaucoup de contacts.

Correction recommandée : ajouter une lecture ciblée des contacts par identifiants distincts présents dans les rendez-vous, ou enrichir le read model Agenda avec le nom via une requête jointe. Conserver l'isolation Workspace et éviter une requête par rendez-vous.

### P2 — Requêtes de contacts : projection large et recherche LIKE non indexable

Fichier : `src/UltimateManager.Infrastructure/Persistence/Contacts/SqliteContactRepository.cs`

Les lectures utilisent `SELECT *`; la recherche applique des motifs `%terme%` à plusieurs colonnes, ce qui empêche généralement l'utilisation d'un index B-tree classique pour le terme libre. La recherche inclut aussi TagsJson, ville et téléphone, ce qui est fonctionnel mais peut scanner tout le workspace.

Correction recommandée : définir une projection de liste compacte (ID, nom, tags utiles, téléphone si affiché, UpdatedAt), réserver les détails complets à l'écran détail, puis mesurer. Pour une recherche très volumineuse, envisager une table/index de recherche dédié (FTS5) après vérification de la compatibilité sqlite-net et de la migration.

## Points positifs observés

- Le coordinateur SQLite centralise l'accès à une connexion et sérialise les opérations, ce qui évite les accès concurrents non maîtrisés.
- Les repositories filtrent les données par Workspace pour les lectures de collection et vérifient l'appartenance lors des mutations.
- Le ViewModel Contacts conserve un cache de tags par ID : les tags JSON ne sont pas désérialisés à chaque filtrage normal.
- L'Agenda conserve le mois en mémoire : changer de jour dans le même mois ne relit pas SQLite.
- La sauvegarde JSON des contacts utilise un fichier temporaire, une taille maximale et un remplacement atomique.
- Le détail Agenda a un mécanisme de session, d'autosave et de rollback ; le bouton principal reste sur le rendez-vous.

## Corrections appliquées pendant cette passe

1. `ClientsViewModel.UpdateClientTagsAsync` : suppression d'une matérialisation complète redondante du répertoire.
2. Renommage du handler `OnEditStructureClicked` en `OnEditAppointmentClicked` dans le XAML et le code-behind : le nom reflète désormais l'action réelle (édition du rendez-vous, et non de sa structure).

## Plan de correction suivant

1. Ajouter des mesures de performance reproductibles (100, 1 000, 10 000 contacts ; 100, 1 000 rendez-vous/occurrences) et relever durée, allocations, collections GC et nombre d'opérations SQLite.
2. Coalescer les sauvegardes automatiques avec une sémantique de flush explicite.
3. Ajouter une API de lecture ciblée des contacts utilisés par l'Agenda.
4. Refactoriser la synchronisation Liste en opérations groupées et reprise idempotente.
5. Debouncer la recherche de contacts et réduire les allocations du pipeline ; garder l'interface responsive et accessible.
6. Mesurer sur appareil Android réel avant d'adopter virtualisation, CollectionView ou cache global.

## Non-conclusions

Aucune fuite mémoire n'est démontrée par cette revue statique. Le nombre de collections GC, les pauses, les allocations réelles, les frames perdues et les temps de rendu ne peuvent pas être affirmés sans profilage. Aucun réglage GC ou cache global ne doit être ajouté sur la base de suppositions.


## Mise à jour après la première passe de corrections

Corrections supplémentaires appliquées :

- La recherche différée des contacts est maintenant appliquée via `MainThread.InvokeOnMainThreadAsync`, afin de ne pas modifier l'`ObservableCollection` depuis un thread de fond.
- Les demandes de sauvegarde automatique rapprochées sont coalescées sur une fenêtre de calme de 750 ms. Les appels attendent la sauvegarde partagée, mais l'annulation d'un appelant n'annule pas la sauvegarde commune. Si une nouvelle modification arrive pendant la création de l'archive, une nouvelle sauvegarde est effectuée après la période de calme.

Validation CI du commit contenant ces deux corrections : workflow GitHub Actions #53036683251 lancé ; les deux jobs (régression SQLite/dynamic forms et build Android Release) étaient encore en cours lors de la dernière vérification. Aucun résultat final n'est revendiqué.

Les points « synchronisation Liste » et « chargement Agenda » restent des refactorisations à traiter avec tests dédiés. Ils ne sont pas déclarés corrigés dans cette passe : les changer sans étendre les ports de repository, leurs implémentations SQLite et le harness de tests ferait courir un risque de régression et d'incohérence de données.


## Mise à jour — 31 décembre 2026 (suite)

- Agenda : la lecture ciblée `GetByIdsAsync` est implémentée dans le port Application, le repository SQLite, le service client et le ViewModel. Les identifiants sont dédupliqués et les lectures SQLite sont découpées en lots de 500, toujours filtrés par espace de travail.
- Dynamic forms : `SaveFieldValuesAsync` valide le modèle une fois, charge les définitions de champs et de blocs en groupe, puis charge les valeurs existantes du record en une lecture. Les écritures restent dans une transaction unique par fiche.
- CI : le workflow sur le commit `7650eaf` a révélé deux doubles de test incomplets après l'ajout de `GetByIdsAsync`. Les doubles du harness ont été mis à jour. Le workflow du dernier commit doit encore confirmer la compilation et les régressions.
- Limite restante : la synchronisation Liste n'est pas encore entièrement groupée. Les lectures complètes par occurrence, la création des nouvelles fiches et les upserts des liens restent des opérations séparées. Cette partie doit être traitée avec des tests dédiés ; elle n'est pas présentée comme terminée.


## Mise à jour — synchronisation des listes

- Ajout du contrat `IListRepository.SaveSourceLinksAsync` pour enregistrer un lot de liaisons d'une même liste.
- Implémentation SQLite : validation du workspace, du modèle et de toutes les fiches liées dans une transaction ; upsert des liaisons par clé stable source/occurrence ; conservation de l'ID existant d'une liaison ; rejet des doublons dans un lot.
- `ListSynchronizationService` accumule maintenant les liaisons à créer/mettre à jour (y compris les occurrences sorties des critères) et les écrit en un seul appel de lot après le traitement des occurrences.
- Limite restante : la lecture des fiches et l'écriture des valeurs restent par occurrence. Une interruption avant le commit des liaisons peut laisser une fiche créée sans liaison, mais la prochaine synchronisation pourra la recréer ; l'atomicité complète fiche+valeurs+liaison n'est pas encore garantie. Il faut ajouter des tests d'idempotence/reprise et envisager une opération transactionnelle dédiée pour cette unité.


## Mise à jour — contrôles d'intégrité des liaisons (31 décembre 2026)

- Les deux chemins d'écriture (unitaire et groupé) refusent désormais qu'un ID de liaison déjà utilisé dans une autre liste ou pour une autre occurrence soit réutilisé. Cela évite qu'un `InsertOrReplace` remplace silencieusement une liaison étrangère au lot.
- Lorsqu'une liaison existante pointe vers une fiche absente ou dont le modèle ne correspond plus au modèle de la liste, la synchronisation ne compare plus les valeurs source avec celles de cette fiche invalide. Toutes les valeurs mappées sont donc réécrites dans la nouvelle fiche.
- Ces contrôles renforcent l'intégrité, mais ne résolvent pas encore l'atomicité création de fiche + valeurs + liaison. Les tests dédiés de reprise/idempotence restent à ajouter.

- Validation des fiches dans `SaveSourceLinksAsync` : la requête ne charge plus toutes les fiches du modèle pour filtrer ensuite en mémoire. Les identifiants demandés sont dédupliqués puis vérifiés par lots de 500, avec le filtre workspace + modèle conservé dans SQLite.


## Plan suivi — performances à l'ouverture du répertoire Contacts (31 décembre 2026)

### Objectif
Réduire le temps d'affichage du répertoire et des fiches en supprimant les relectures SQLite, conversions et rafraîchissements qui ne sont pas nécessaires, sans sacrifier la fraîcheur des données ni l'isolation par espace de travail.

### Ordre d'implémentation
1. **Cache du répertoire avec invalidation explicite** : ne pas relancer `GetAllAsync` à chaque `ClientsPage.OnAppearing`; invalider avant les parcours susceptibles de modifier un contact (création, import, ouverture du détail qui peut modifier le contact) et après les mutations locales. En cas d'échec de chargement, conserver le cache comme invalide afin que Retry retente réellement.
2. **Projection SQLite légère pour la liste** : introduire un modèle de lecture contenant uniquement ID, identité/nom, ville, tags et coordonnées d'action nécessaires; garder le chargement complet pour le détail. Mesurer l'impact avant de complexifier avec pagination/FTS.
3. **Tags** : éviter les aller-retours JSON -> liste -> JSON -> liste entre repository, mapper et ViewModel; choisir une représentation de lecture unique et conserver le comportement de tags existant.
4. **Agenda de la fiche** : rafraîchir rendez-vous et historique uniquement après mutation ou invalidation, pas à chaque retour sans changement.
5. **Formulaire dynamique** : profiler les lectures template/record/valeurs et regrouper les accès redondants sans altérer les IDs stables, les champs autonomes, les valeurs et les données de l'utilisateur.
6. **Mesure** : comparer les temps et le nombre d'accès pour 100, 1 000 et 10 000 contacts; ne pas annoncer de gain non mesuré.

### État
- [x] Étape 1 — le ViewModel conserve son répertoire chargé; `LoadAsync` ne relit plus la base tant que le cache est valide. Retry invalide explicitement le cache. Les parcours de création, import et ouverture d'une fiche invalident le cache avant navigation pour garantir une relecture au retour. Une version d'invalidation protège aussi contre une invalidation concurrente pendant une lecture SQLite : le chargement en cours ne peut pas marquer à tort le cache comme valide.
- [x] Étape 2 — projection SQLite légère implémentée : la liste sélectionne uniquement ID, workspace, identité, noms, tags, téléphone, e-mail, ville et dates. Adresse détaillée, coordonnées et commentaire restent chargés à l'ouverture de la fiche.
- [x] Étape 3 — le modèle `Client` met en cache les tags désérialisés et invalide ce cache uniquement lorsque `TagsJson` change; le ViewModel réutilise cette représentation au lieu de désérialiser une deuxième fois.
- [x] Étape 4 — suppression des rafraîchissements rendez-vous + historique systématiques à chaque `OnAppearing`. Les rendez-vous sont déjà actualisés par le callback de mutation de l'éditeur; l'historique est réactualisé au retour de sa page dédiée.
- [ ] Étape 5 — mesurer et optimiser les lectures du formulaire dynamique. Point restant identifié : les dropdowns alimentés par des listes chargent encore les fiches liées individuellement; une lecture groupée doit être ajoutée avec tests workspace/template avant de remplacer ce chemin.
- [ ] Étape 6 — mesures reproductibles avant/après sur 100, 1 000 et 10 000 contacts; CI valide la compilation et les régressions mais ne remplace pas un benchmark de performance.

### Garde-fous
Ne jamais servir une liste périmée après une mutation connue; une erreur de chargement ne valide pas le cache; garder les opérations de détail complètes et l'isolation workspace; ne pas introduire de cache global non invalidable.


### Résumé d'implémentation
Les étapes 1 à 4 sont maintenant implémentées sur `feature/pre-playstore-hardening`. La projection de répertoire reste workspace-scoped et n'est utilisée que par `ClientsViewModel`; les chargements de détail continuent d'utiliser `GetByIdAsync` complet. Le cache des tags est invalidé via le setter de `TagsJson`, y compris après édition. Les étapes 5 (batch de lectures des fiches de dropdown) et 6 (benchmarks) restent explicitement ouvertes.


### Complément — chargement des dropdowns de listes
- `ResolveDropdownListAsync` ne sauvegarde plus systématiquement une liste dérivée agenda lorsqu'elle est déjà identique au modèle (nom, description, critères, présentation, mappings, modèle et état activé). Auparavant, chaque ouverture pouvait écrire la même liste et modifier `UpdatedAt` sans changement fonctionnel.
- Si un des paramètres a réellement changé, la sauvegarde reste effectuée. La synchronisation des occurrences et la lecture des fiches liées restent distinctes et ne sont pas déclarées optimisées par ce changement.
- Le chargement individuel des fiches liées dans `RefreshListDropdownsAsync` demeure un point ouvert; il faut une vraie lecture groupée avec hydratation des blocs/champs et validation workspace/template, pas seulement paralléliser `GetRecordAsync`.


### Batch de lecture des fiches de dropdown — implémentation
- Ajout de `IDynamicFormRecordRepository.GetRecordsAsync` pour charger un ensemble de fiches en une opération applicative.
- L'adaptateur SQLite vérifie les fiches dans l'espace de travail actif, valide l'appartenance des modèles et répare les instances de blocs manquantes dans une seule transaction pour le lot.
- Les blocs, définitions de champs et valeurs sont ensuite chargés par lots de 500, puis assemblés en mémoire par ID de record/template. Les champs autonomes sont inclus.
- `RefreshListDropdownsAsync` collecte les IDs manquants puis hydrate le cache par lot, au lieu d'appeler `GetRecordAsync` une fois par occurrence. Les records déjà chargés sont réutilisés entre les dropdowns.
- À valider par CI; les benchmarks de tailles réelles restent nécessaires pour quantifier le gain.

- Le chemin de réparation des anciennes instances de blocs est lui aussi groupé : définitions par modèle et instances existantes par record sont lues par lots, puis seules les instances manquantes sont insérées. Il n'y a plus de lecture de définitions/blocs par fiche dans la transaction de réparation.

## Revue qualité MAUI / C# — 1er janvier 2027

### Périmètre et méthode
Revue statique du composition root, des ViewModels et pages du parcours Contacts, des adaptateurs SQLite concernés, des bindings XAML et des tâches asynchrones. Les conclusions sont des constats de code; elles ne remplacent pas un profilage Android sur appareil réel.

### Points positifs observés
- ClientsPage.xaml utilise CollectionView pour le répertoire et des x:DataType sur la page et le template : c'est préférable à une BindableLayout non virtualisée pour une liste de contacts.
- Les ViewModels et pages Contacts/Détail/Édition sont enregistrés Transient; les services SQLite partagés sont enregistrés Singleton derrière des abstractions.
- Les handlers d'événements MAUI async void sont majoritairement des handlers d'UI; les exceptions des actions de page sont traitées par affichage d'erreur.
- Les mises à jour de la collection du répertoire après recherche différée sont explicitement marshalisées sur le thread UI.
- La persistance SQLite est centralisée dans SQLiteDatabaseCoordinator et sérialisée par un verrou asynchrone; les repositories appliquent les filtres workspace.

### Défauts et risques à traiter

#### P1 — Cycle de vie du CancellationTokenSource de recherche
ClientsViewModel.ScheduleSearch annulait l'ancien CTS sans synchroniser l'annulation avec son Dispose dans le finally du worker. Une frappe arrivant précisément pendant cette fenêtre pouvait appeler Cancel() sur un CTS déjà disposé. Correction appliquée : verrou privé autour de l'échange/annulation et de la remise à null; le dispose intervient après la sortie de la section critique.

#### P1 — Rafraîchissements asynchrones fire-and-forget
ClientDetailsViewModel.SelectPage et ClientDynamicRecordViewModel.SelectPage déclenchent des rafraîchissements avec _ = ...Async(). Le premier peut se terminer après une sélection de page plus récente et afficher des données obsolètes; plusieurs rafraîchissements d'historique peuvent aussi se chevaucher. La gestion d'erreur interne limite les exceptions non observées, mais ne résout pas la course. À corriger avec une annulation/version de requête et une publication conditionnelle des résultats.

#### P1 — Chargement de fiche non protégé contre les appels concurrents
ClientDynamicRecordViewModel.LoadAsync(record, template, ...) remplace plusieurs collections et identifiants d'état pendant des await et ne possède pas de garde contre deux chargements simultanés. Si une navigation ou un rechargement est déclenché avant la fin du précédent, les collections peuvent représenter le mauvais contact. Ajouter un SemaphoreSlim ou une stratégie latest-request-wins avec CancellationTokenSource lié au cycle de vie de la page, puis tester deux chargements concurrents.

#### P2 — Gestion du cycle de vie de la page Détail
ClientDetailsPage.OnDisappearing retire l'abonnement Shell.Navigating, ce qui est correct, mais les opérations de chargement, d'historique et d'autosave ne sont pas toutes liées à un token de cycle de vie. Une page qui disparaît peut donc continuer des lectures et tenter de mettre à jour son ViewModel. Introduire un token de page pour les lectures annulables, sans annuler une sauvegarde déjà engagée qui protège des données utilisateur.

#### P2 — Erreurs et concurrence de l'historique
RefreshAgendaHistoryAsync intercepte toutes les exceptions, y compris OperationCanceledException, et les convertit en message d'erreur visible. Il n'y a pas de garde contre les appels concurrents et IsAgendaHistoryLoading peut repasser à false alors qu'une autre requête est toujours active. Prévoir un token/version et ne traiter l'annulation attendue ni comme erreur ni comme fin d'une requête plus récente.

#### P2 — Chargement groupé des records dynamiques
GetRecordsAsync respecte le workspace et regroupe les lectures, mais effectue une transaction de réparation même si toutes les instances de blocs existent déjà. Ce comportement est sûr mais conserve un passage en écriture à chaque refresh. À mesurer; une optimisation lecture d'abord / transaction seulement si réparation nécessaire devra conserver la protection contre les créations concurrentes.

#### P2 — Matérialisation des blocs/champs
Dans GetRecordsAsync, chaque bloc reparcourt toutes les définitions de champs du modèle (fields.Where(...)). Indexer une fois les champs par BlockDefinitionId réduirait le coût CPU pour les modèles volumineux. Le coût est secondaire par rapport aux allers-retours SQLite, mais facile à améliorer après test.

#### P2 — BindableLayout pour les champs dynamiques
Les templates dynamiques utilisent plusieurs BindableLayout dans une page scrollable. C'est acceptable pour les fiches courtes et préserve le layout imbriqué, mais ce n'est pas virtualisé. Si un modèle peut contenir des centaines de champs/objets, le coût de mesure, de rendu et de mémoire augmente. Définir une limite UX raisonnable ou passer à une liste virtualisée quand la structure le permet; ne pas imbriquer des CollectionView dans un ScrollView sans architecture de défilement adaptée.

#### P3 — Composition root et configuration
MauiProgram est lisible mais concentre tous les enregistrements et factories; extraire des méthodes d'extension par module (Contacts, DynamicForms, Agenda, Backup) améliorerait la maintenance sans changer les durées de vie. L'identifiant Android par défaut com.companyname.ultimatemanager est encore un placeholder; le garde-fou Play Store le bloque correctement. Ce point doit être résolu avant publication.

#### P3 — Projections partielles SQLite
SqliteContactRepository.GetDirectoryAsync hydrate ContactRow avec une projection partielle. C'est un gain légitime, mais fragile si le mapper est ensuite modifié pour supposer des colonnes détail non sélectionnées. Introduire un DTO ContactDirectoryRow dédié (ou un mapper explicitement limité) pour rendre le contrat de projection auto-documenté et empêcher les valeurs par défaut de se propager dans un modèle détail.

### Recommandations MAUI transversales
- Garder CollectionView pour les collections longues; réserver BindableLayout aux collections petites et bornées.
- Garder x:DataType sur les pages/templates pour compiler les bindings et détecter les erreurs tôt; auditer les templates qui en sont dépourvus.
- Toute mutation d'ObservableCollection ou propriété liée doit être faite sur le thread UI; les services/repositories ne doivent jamais toucher directement aux contrôles.
- Les handlers async void doivent rester limités aux événements/overrides MAUI et contenir une frontière d'exception; les méthodes métier exposent Task.
- Annuler les lectures devenues inutiles à la disparition/changement de contact; ne pas annuler une écriture critique après que l'utilisateur a confirmé une sauvegarde.
- Éviter Task.Run pour les opérations I/O SQLite déjà asynchrones et éviter .Result/.Wait() sur le thread UI.

### État des corrections
- [x] Correction du cycle de vie concurrent du CTS de recherche (ClientsViewModel).
- [ ] Rafraîchissements page/historique : latest-request-wins et annulation.
- [ ] Sérialisation/annulation des chargements de fiche dynamique.
- [ ] Token de cycle de vie de page pour les lectures annulables.
- [ ] DTO dédié à la projection de répertoire.
- [ ] Indexation des champs par bloc dans le batch dynamique.
- [ ] Tests de concurrence et CI après chaque correction.
- [ ] Profilage sur appareil Android réel, notamment rendu des fiches avec gros modèles.
