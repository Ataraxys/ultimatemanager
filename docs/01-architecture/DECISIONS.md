# Décisions et questions ouvertes — UltimateManager

## Décisions établies

- La cible est .NET MAUI .NET 10.
- L'application reste local-first et utilisable offline.
- Les identifiants métier sont des Guid.
- Les données sont isolées par Workspace ; les repositories Contact et Meeting appliquent ce périmètre et les opérations Dynamic Forms doivent conserver le même invariant.
- Les valeurs des champs personnalisés sont séparées de la configuration de structure.
- Le champ autonome « Coordonnées GPS » n'est plus proposé à la création : les coordonnées appartiennent au Value Object Adresse. `GeoPointValue` reste le type interne de `AddressValue.Location`; la prise en charge de `FieldType.GeoPoint` est conservée temporairement pour lire les anciennes fiches sans perte de données.
- Un champ dynamique de type Adresse reste un Value Object fortement typé. L'interface expose une adresse complète et deux coordonnées distinctes.
- Dans l'éditeur de contact, les champs appartenant à un bloc ne peuvent être réordonnés qu'à l'intérieur de leur bloc. Les champs autonomes restent des éléments de niveau page. Aucun déplacement inter-blocs n'est autorisé dans le fonctionnement produit actuel.
- La réorganisation doit proposer un drag-and-drop tactile avec feedback explicite et une alternative accessible « Déplacer vers… » ; le geste ne doit pas être l'unique moyen d'agir.
- Les templates et les fiches sont indépendants.
- L'édition des données et l'édition de la structure sont deux responsabilités distinctes.
- Chaque contact possède un template privé ; aucun template global n'est appliqué automatiquement.
- OpenStreetMap reste la préférence produit cible, derrière une abstraction remplaçable. **L'implémentation actuelle enregistre Google Maps et Google Places** : ce choix devra être aligné avant publication ou explicitement assumé.
- Aucune suppression automatique de donnée métier sans règle de conservation explicite.
- La restauration SQLite et celle des fichiers doivent être coordonnées par une stratégie temporaire, réversible et journalisée.
- Les sauvegardes automatiques restent dans le stockage privé de l'application. Leur partage est une action explicite de l'utilisateur.
- La sauvegarde complète est actuellement exportable mais sa restauration n'est pas implémentée. Ne pas présenter l'export ZIP comme une stratégie de restauration disponible.
- Le manifeste Android désactive désormais `allowBackup` pour éviter l'inclusion automatique des données privées dans les sauvegardes système Android. L'export applicatif explicite reste distinct de cette politique.
- Le manifeste Android désactive explicitement le trafic HTTP en clair avec `usesCleartextTraffic="false"`. Les intégrations réseau doivent utiliser HTTPS ; toute exception HTTP nécessite une analyse de sécurité et une justification documentée.

## Décision — opérations pures de saisie de localisation

- La normalisation d'adresse et l'analyse des coordonnées textuelles sont des opérations pures de l'Application, partagées par le ViewModel d'édition et testées sans dépendance MAUI. Le format numérique reste invariant (`.`) et les champs vides représentent une coordonnée absente ; les règles historiques de parsing sont conservées.

## Décision structurante — architecture et persistance

UltimateManager adopte une Clean Architecture modulaire avec Ports & Adapters et DDD pragmatique. Les projets `UltimateManager.Domain`, `UltimateManager.Application` et `UltimateManager.Infrastructure` sont créés ; l'extraction des composants existants se fait progressivement.

La persistance mobile cible est **local-first** :
- mode LocalOnly : SQLite et fichiers locaux, sans compte ni serveur ;
- mode ConnectedOfflineFirst : SQLite local reste disponible et une API authentifiée sert de frontière vers les données distantes ;
- synchronisation différée via Outbox/ChangeLog, idempotence et résolution des conflits ;
- le mobile ne se connecte pas directement aux bases SQL de production.

Les contrats Application sont définis selon les capacités métier (repositories spécialisés, stockage de fichiers, contexte d'exécution), et ne doivent exposer ni `SQLiteConnection`, ni `DbContext`, ni `HttpClient`. Ne pas créer une abstraction générique de connexion qui prétendrait rendre SQL et HTTP interchangeables.

La composition DI choisit les adaptateurs au démarrage. Les ViewModels et le Domain ne connaissent pas le fournisseur.

## Clé Google Maps (Android)

En local, copier `GoogleMaps.Local.props.example` en `GoogleMaps.Local.props` à la racine du projet, puis renseigner `GoogleMapsApiKey`. Le fichier réel est ignoré par Git. En CI, mapper le secret vers `GOOGLE_MAPS_API_KEY` uniquement pendant le build et ne pas l'écrire dans les journaux.

Une clé mobile reste extractible du binaire. Restreindre la clé dans Google Cloud à l'API nécessaire, au nom de package Android et aux empreintes de certificats de signature, et appliquer des quotas. Toute clé déjà publiée doit être révoquée et remplacée.

## État observé à ne pas confondre avec la cible

- Le projet MAUI contient encore les Views, ViewModels, modèles de compatibilité et services ; l'extraction vers Domain/Application/Infrastructure est réelle mais partielle.
- `Client` conserve des usages historiques dans l'hôte MAUI ; le modèle Domain `Contact` et le `ContactRow` Infrastructure existent déjà.
- Les migrations SQLite sont centralisées dans `SqliteMigrationCatalog` et exécutées par `SqliteMigrationRunner`. Le catalogue observé comprend les versions 1 à 12 ; la version 12 ajoute `SourceFieldDefinitionId`. Toute nouvelle migration doit être ajoutée à ce catalogue et testée sur des bases existantes.
- `SQLiteDatabaseCoordinator` centralise la connexion et la sérialisation des accès. Cela ne prouve pas à lui seul que chaque requête Dynamic Forms est correctement filtrée par Workspace : les repositories doivent rester audités.
- Le code cartographique enregistre actuellement Google Maps et Google Places, malgré la préférence produit OSM documentée.
- Les utilisateurs, groupes, permissions, API distante et synchronisation ne sont pas implémentés.
- La Clean Architecture n'est pas achevée : le code-behind, les ViewModels et certains services restent dans le projet MAUI.

## Décisions à prendre plus tard

- Frameworks de tests unitaires et d'intégration compatibles .NET 10.
- Fournisseur d'identité et protocole d'authentification.
- API serveur et technologie de persistance serveur.
- Politique de conflits et règles de synchronisation offline.
- Modèle exact de rôles et permissions.
- Politique de partage des templates.
- Stratégie de versionnement des structures dynamiques et de conservation des données.
- Stratégie de chiffrement au repos de SQLite et des archives de sauvegarde, avec gestion de clés adaptée au mobile.
- Parcours de restauration complet, validé par tests de compatibilité, intégrité, rollback et fichiers joints.
- Périmètre des fonctions cloud selon les offres commerciales.


## Décision — activation des pages Shell par DI

- Toutes les pages utilisées par `Routing.RegisterRoute` doivent être enregistrées en transient dans `MauiProgram`. Les pages racines des onglets Contacts et Agenda sont également créées via des `DataTemplate` qui résolvent leurs pages dans le conteneur.
- Le harness d'architecture vérifie désormais les deux chemins d'activation : routes typées sans doublons et pages racines effectivement référencées par les templates Shell. Il vérifie que chacune possède un enregistrement transient.
- L'accès à `IServiceProvider` dans `AppShell` est conservé comme frontière de composition UI : il sert uniquement à créer les pages racines et ne doit pas se propager dans les ViewModels ou le domaine.
- Cette vérification est statique. Elle ne prouve pas qu'une page et toutes ses dépendances peuvent être activées à l'exécution, ni que les routes fonctionnent sur Android. Un test runtime de navigation reste nécessaire ; il devra être ajouté dans un environnement MAUI capable d'initialiser le Shell.


## Décision — transformations pures de disposition des pages

- Les algorithmes de déplacement d'éléments entre positions/pages et de réordonnancement des pages sont centralisés dans `DynamicFormPageLayoutOperations`, dans le projet Application. Cette classe ne dépend ni de MAUI, ni de SQLite, ni des ViewModels.
- `ClientEditViewModel` reste responsable de l'orchestration : sauvegarde du layout, sauvegarde de secours, sélection de page, historique et notifications UI.
- Les opérations pures retournent une nouvelle disposition ou `null` lorsqu'une commande est invalide ou sans effet. Elles ne déclenchent aucune écriture.
- Les tests du harness couvrent le déplacement intra-page, le transfert inter-page, le réordonnancement des pages, la stabilité des identifiants et la normalisation des index.
- La duplication de page et la création/copie des définitions de blocs/champs restent volontairement hors de cette extraction : elles modifient les définitions et les valeurs, et ne sont pas de simples transformations de disposition.


## Décision — complétion déterministe de la disposition des templates

- La complétion de la disposition des pages est une transformation pure dans `DynamicFormPageLayoutOperations`.
- Les définitions de blocs et de champs autonomes absentes des pages sont ajoutées une seule fois à la première page ; les définitions déjà affectées à une autre page ne sont pas déplacées.
- Si aucune page n'existe, l'appelant fournit l'identifiant de la page de repli, ce qui garde la transformation déterministe et testable.
- Le ViewModel reste responsable de fournir les identifiants des définitions et d'intégrer le résultat à son état observable.

## Décision — historique Undo/Redo borné des structures dynamiques

- La mécanique générique des piles Undo/Redo est isolée dans `BoundedUndoRedoHistory<T>` (Application), avec une capacité explicite, une éviction des états les plus anciens et l'invalidation de Redo lors d'une nouvelle modification.
- `ClientDynamicRecordViewModel` reste propriétaire de la capture et de la restauration des snapshots métier (template, valeurs, blocs déverrouillés et page sélectionnée) ainsi que des notifications UI.
- Cette séparation ne déplace ni la persistance ni les règles de draft dans Application. Les tests couvrent la capacité, Undo/Redo, la création d'une nouvelle branche après Undo et Clear.


## Décision — identité et transfert des champs dynamiques

- L'identité métier d'un bloc, d'un champ, d'une liste ou d'un élément de page repose exclusivement sur un ID stable et immuable. Le libellé, le nom, l'ordre et la position sont des métadonnées de présentation ; ils ne sont jamais des clés.
- Les libellés de champs et noms de blocs peuvent être vides ou dupliqués. Seule une valeur réellement nulle dans un contrat non nullable est rejetée ou normalisée à la frontière ; le contenu vide n'est pas une erreur.
- Un changement de structure conserve une valeur uniquement lorsqu'une identité stable commune est prouvée. Aucun transfert courant par couple type + libellé, normalisation de texte, position ou ordre n'est autorisé.
- La propagation d'un modèle réutilisable utilise `SourceFieldDefinitionId` comme identité canonique entre le champ source et ses clones privés. Lorsqu'un modèle privé est publié, l'identité canonique existante est conservée ; un champ local sans provenance reçoit son propre ID comme identité de départ.
- Un record qui utilise encore directement le template source peut résoudre l'identité par son FieldDefinitionId source. Un clone privé doit posséder une provenance persistée. Les anciens clones sans provenance ne sont jamais rapprochés par libellé : la propagation échoue sans modifier les données.
- Une propagation qui supprimerait une valeur existante ou changerait le type d'un champ renseigné échoue également tant qu'une procédure explicite d'archivage ou de conversion n'est pas disponible.
- La création, le clonage, la sauvegarde, le rechargement, la duplication et la propagation doivent préserver cette identité. Les tests vérifient les champs en bloc et autonomes, les libellés vides/dupliqués, plusieurs générations de templates, les valeurs historiques et les refus sans perte.
- Le ViewModel conserve l'orchestration et la sérialisation ; Application ne connaît ni les objets UI ni le format de stockage des champs.

 
## Décision — validation des valeurs de champs dynamiques

- Les règles de validation de type Number, Email, Url et Dropdown sont centralisées dans une transformation pure d'Application (`DynamicFieldValueValidationOperations`).
- Le ViewModel ne fait que projeter les champs UI vers des entrées immuables et conserve l'ordre de validation ainsi que le premier message d'erreur.
- Les règles existantes sont conservées : parsing numérique avec culture courante puis invariant, acceptation d'une URL HTTP(S) sans schéma (préfixée en HTTPS), contrôle des options sans distinction de casse et absence de validation sur les valeurs facultatives vides.
- La validation ne dépend ni de MAUI ni de la persistance ; le harnais de régression couvre les cas valides et invalides.


## Décision — capture des valeurs d'un brouillon dynamique

- La projection des champs dynamiques vers le dictionnaire de valeurs d'un brouillon est isolée dans `DynamicRecordDraftValueOperations` (Application).
- L'opération reçoit uniquement des identifiants, indicateurs Meetings et valeurs déjà sérialisées ; elle ne connaît aucun objet observable ou service MAUI.
- Les champs Meetings sont exclus, les valeurs sérialisées vides sont conservées et les identifiants dupliqués continuent de provoquer l'exception de clé dupliquée de `ToDictionary`.
- Le ViewModel conserve la vérification du mode brouillon et la sérialisation des objets UI. La restauration du snapshot reste orchestrée par le ViewModel.
## Décision — résolution de la page sélectionnée lors de la restauration d'un snapshot

- La résolution de l'identifiant de page mémorisé est une transformation pure d'Application (`DynamicRecordStructureSnapshotOperations`).
- La page mémorisée est conservée si elle existe dans la structure restaurée ; sinon, la première page est sélectionnée ; une structure sans page retourne `Guid.Empty`.
- Le ViewModel conserve la reconstruction des objets observables, la restauration des valeurs et les notifications UI.
- Le harness couvre les trois branches de résolution. Cela ne constitue pas à lui seul une preuve runtime de l'ensemble du cycle Undo/Redo.
## Décision — préparation pure du plan de restauration des snapshots

- `DynamicRecordStructureSnapshotOperations.CreateRestorePlan` projette les définitions de blocs/champs, les valeurs sérialisées, les états de verrouillage et la page sélectionnée vers un plan indépendant de MAUI.
- Les blocs et champs sont ordonnés selon leurs `DisplayOrder`. Les valeurs absentes restent nulles ; les valeurs présentes sont associées par identifiant de définition.
- Le ViewModel conserve la création des objets observables `DynamicRecordBlockItem` et `DynamicRecordFieldItem`, leur configuration Meetings, les notifications et le rafraîchissement asynchrone.
- Le harness vérifie l'ordre, les valeurs, les champs autonomes, les verrous et le repli de page. Les règles de construction et de restauration des objets MAUI restent à couvrir par des tests d'intégration.


## Décision — bornes des coordonnées GPS

- Les champs de latitude et longitude sont analysés avec le format invariant déjà utilisé par l'éditeur, puis contrôlés selon leurs domaines géographiques respectifs : latitude [-90, 90], longitude [-180, 180].
- Les valeurs non finies (NaN et infinis) sont rejetées. Une chaîne vide reste une coordonnée absente, conformément au comportement existant.
- Les contrôles sont partagés par les parcours de validation, d'enregistrement et de sélection de position ; le modèle de localisation UI n'est pas déplacé dans Application.

## Décision — coordonnées des rendez-vous

- L'éditeur de rendez-vous réutilise les règles de parsing GPS de l'éditeur de contact : format invariant, bornes géographiques et rejet des valeurs non finies.
- Une paire GPS doit être complète ; deux champs vides restent autorisés et conservent le comportement historique de repli sur le point déjà associé à l'adresse.
- Les coordonnées renvoyées par le sélecteur cartographique sont validées avant de modifier l'adresse du rendez-vous. Une réponse invalide ne doit pas écraser le point existant.

## Décision — validation des coordonnées des champs Adresse

- Les coordonnées des champs dynamiques Adresse passent par le même parseur de paire GPS que les contacts et les rendez-vous.
- Cela empêche la sérialisation d'une adresse avec une latitude ou longitude hors plage, non finie ou incomplète ; le champ GeoPoint conserve également ses contrôles spécifiques.
- Les coordonnées absentes restent absentes et ne sont pas transformées en point GPS (les sorties numériques du helper sont ignorées lorsque la méthode retourne false).

## Décision — parsing des tags de contact

- La lecture des tags du contact est centralisée dans `ClientTagInputOperations` (Application), sans dépendance au ViewModel ou à MAUI.
- Les tableaux JSON restent le format prioritaire ; les anciennes chaînes délimitées par virgules, points-virgules ou retours ligne restent acceptées. Un JSON mal formé conserve le fallback historique.
- Les tags vides sont ignorés, les espaces externes sont retirés et les doublons sont éliminés sans distinction de casse en conservant la première occurrence et son ordre.


## Décision — capture pure de la structure des brouillons dynamiques

- La projection ordonnée des définitions de blocs, champs et champs autonomes vers un plan de capture est centralisée dans `DynamicRecordStructureSnapshotCaptureOperations` (Application).
- Le plan transporte uniquement des identifiants, libellés, noms de types, ordres et options sérialisées ; il ne dépend ni de MAUI ni des modèles observables.
- Le ViewModel conserve la conversion vers les modèles de template historiques et la copie des pages, afin de préserver les contrats de persistance.
- Les tests vérifient l'ordre des blocs/champs et la conservation des identifiants, types et options. La sérialisation des valeurs reste dans `DynamicRecordDraftValueOperations`.


## Décision — enveloppe de capture des snapshots structurels

- `DynamicRecordStructureSnapshotCaptureOperations.CreateSnapshotData` regroupe le plan ordonné de structure, une copie détachée des valeurs sérialisées, les identifiants des blocs déverrouillés et la page sélectionnée.
- La page sélectionnée est normalisée à la capture : elle est conservée si elle existe, sinon la première page disponible est retenue, ou `Guid.Empty` si aucune page n'existe.
- Le ViewModel conserve le `TemplateDefinition` historique nécessaire à la restauration des modèles UI ; l'enveloppe Application contient les métadonnées pures du snapshot et ne remplace pas le contrat de persistance.
- Le harness vérifie l'isolation des collections sources après capture et le repli déterministe de la page. La reconstruction des objets MAUI reste une responsabilité du ViewModel.


## Décision — identité des groupes et cohérence des sessions d'édition

- Un bloc/groupe est identifié exclusivement par son ID stable de définition (`BlockDefinitionId`). Son nom, son libellé, son icône, son ordre et son état d'affichage ne constituent jamais son identité.
- Toute projection de bloc utilisée pour commander le verrouillage, la sauvegarde ou la restauration doit transporter cet ID stable. Une projection purement visuelle peut omettre des métadonnées, mais elle ne peut alors pas déclencher une opération métier sur le groupe.
- Une session d'édition possède une baseline unique des valeurs initiales, indexée par FieldId. Le déverrouillage de plusieurs groupes étend l'ensemble des champs éditables sans réinitialiser cette baseline.
- Le dirty tracking et la sauvegarde partagent une source de vérité unique : les valeurs éditables courantes par FieldId. Les propriétés historiques conservées pour compatibilité sont des projections synchronisées, jamais des sources concurrentes.
- Les valeurs des champs système agenda sont résolues par IDs persistés/rôles explicites. Tout fallback par libellé est limité à une migration ou à une compatibilité legacy isolée et ne peut devenir une règle de fonctionnement courant.
- L'Agenda reste un type de Liste, identifié par sa clé ObjectKey stable ; il n'est pas transformé en champ spécial ni injecté implicitement dans une page.
- Ces règles sont des invariants d'architecture. Leur implémentation dans les parcours agenda/contact doit être prouvée par tests de cycle complet et ne doit pas être présumée à partir de la seule présence de `RecordEditingSession`.

