# Décisions et questions ouvertes — UltimateManager

## Décisions établies

- La cible est .NET MAUI .NET 10.
- L'application reste local-first et utilisable offline.
- Les identifiants métier sont des Guid.
- Les données sont isolées par Workspace ; `Client.WorkspaceId` est déjà présent dans le modèle actuel.
- Les valeurs des champs personnalisés sont séparées de la configuration de structure.
- Le champ autonome « Coordonnées GPS » n'est plus proposé à la création : les coordonnées appartiennent au Value Object Adresse. `GeoPointValue` reste le type interne de `AddressValue.Location`; la prise en charge de `FieldType.GeoPoint` est conservée temporairement pour lire les anciennes fiches sans perte de données.
- Un champ dynamique de type Adresse reste un Value Object fortement typé. L'interface expose une adresse complète et deux coordonnées distinctes.
- Les templates et les fiches sont indépendants.
- L'édition des données et l'édition de la structure sont deux responsabilités distinctes.
- Chaque contact possède un template privé ; aucun template global n'est appliqué automatiquement.
- OpenStreetMap est le fournisseur cartographique de départ préféré, derrière une abstraction remplaçable.
- Aucune suppression automatique de donnée métier sans règle de conservation explicite.
- La restauration SQLite et celle des fichiers doivent être coordonnées par une stratégie temporaire, réversible et journalisée.

## Décision structurante — architecture et persistance

UltimateManager adopte une Clean Architecture modulaire avec Ports & Adapters et DDD pragmatique. Les projets `UltimateManager.Domain`, `UltimateManager.Application` et `UltimateManager.Infrastructure` sont créés ; l'extraction des composants existants se fait progressivement.

La persistance mobile cible est **local-first** :
- mode LocalOnly : SQLite et fichiers locaux, sans compte ni serveur ;
- mode ConnectedOfflineFirst : SQLite local reste disponible et une API authentifiée sert de frontière vers les données distantes ;
- synchronisation différée via Outbox/ChangeLog, idempotence et résolution des conflits ;
- le mobile ne se connecte pas directement aux bases SQL de production.

Les contrats Application sont définis selon les capacités métier (repositories spécialisés, stockage de fichiers, contexte d'exécution), et ne doivent exposer ni `SQLiteConnection`, ni `DbContext`, ni `HttpClient`. Ne pas créer une abstraction générique de connexion qui prétendrait rendre SQL et HTTP interchangeables.

La composition DI choisit les adaptateurs au démarrage. Les ViewModels et le Domain ne connaissent pas le fournisseur.


## Extraction des agrégats Client et Meeting

- Les objets de domaine `Client` et `Meeting` ne portent plus les attributs SQLite.
- Les schémas physiques restent inchangés : tables `Clients` et `Meetings`, colonnes et types persistés conservés.
- `ClientMapper` et `MeetingMapper` font le pont entre Domain et les lignes Infrastructure.
- Les contrats `IClientService`, `IClientDetailsPersistenceService` et `IMeetingService` sont dans Application ; leurs adaptateurs SQLite sont dans Infrastructure.
- Les tests de régression doivent vérifier les opérations CRUD, l'isolation Workspace, les associations Client/Meeting, les rappels et le format des sauvegardes après chaque déplacement.

## Clé Google Maps (Android)

En local, copier `GoogleMaps.Local.props.example` en `GoogleMaps.Local.props` à la racine du projet, puis renseigner `GoogleMapsApiKey`. Le fichier réel est ignoré par Git. En CI, mapper le secret vers `GOOGLE_MAPS_API_KEY` uniquement pendant le build et ne pas l'écrire dans les journaux.

Une clé mobile reste extractible du binaire. Restreindre la clé dans Google Cloud à l'API nécessaire, au nom de package Android et aux empreintes de certificats de signature, et appliquer des quotas. Toute clé déjà publiée doit être révoquée et remplacée.

## État observé à ne pas confondre avec la cible

- Le projet MAUI reste l'hôte de composition et contient encore Views, ViewModels, services de présentation/plateforme et le moteur de formulaires dynamiques.
- Les agrégats `Client` et `Meeting` sont désormais dans Domain, sans attributs SQLite. Les Value Objects et `FieldType` sont également dans Domain.
- Les lignes SQLite `ClientRow`, `MeetingRow` et `Workspace`, leurs mappings, le coordinateur SQLite et les adaptateurs de persistance Client/Meeting sont dans Infrastructure.
- Application porte notamment les contrats Client, Meeting, Workspace, sauvegarde automatique, sélection cartographique et sérialisation des valeurs dynamiques.
- Les ViewModels et pages utilisent encore certaines résolutions via `App.Services`; l'extraction d'un projet Presentation et l'injection constructeur restent à faire.
- Le moteur `SqliteDynamicFormService`, ses entités SQLite et ses agrégats restent dans le projet MAUI ; c'est le principal bloc d'extraction restant.
- Les sauvegardes complètes mêlent encore snapshot SQLite et opérations de fichiers/partage MAUI ; elles doivent être séparées.
- Les services SQLite utilisent le coordinateur centralisé ; les migrations ne sont pas encore regroupées dans un runner versionné.
- Le code cartographique enregistre actuellement Google comme fournisseur.
- Les utilisateurs, groupes, permissions, API distante et synchronisation ne sont pas implémentés.

## Décisions à prendre plus tard

- Frameworks de tests unitaires et d'intégration compatibles .NET 10.
- Fournisseur d'identité et protocole d'authentification.
- API serveur et technologie de persistance serveur.
- Politique de conflits et règles de synchronisation offline.
- Modèle exact de rôles et permissions.
- Politique de partage des templates.
- Stratégie de versionnement des structures dynamiques et de conservation des données.
- Périmètre des fonctions cloud selon les offres commerciales.



## Stabilisation des latences et de la réactivité

- La recherche de contacts attend 250 ms après la dernière frappe et annule la requête précédente lorsqu'une nouvelle recherche la remplace.
- Les sauvegardes automatiques sont regroupées après 2 secondes sans nouvelle modification et exécutées hors du parcours bloquant de sauvegarde utilisateur.
- Les champs dynamiques utilisent un identifiant métier stable `LogicalId`, indépendant du libellé et de l'identifiant de ligne ; les libellés vides ou modifiés ne font donc plus disparaître les valeurs lors des rechargements ou propagations.
- Les chargements de formulaires regroupent les définitions et valeurs par identifiant pour éviter les recherches répétées champ par champ.
- Le harness de régression couvre maintenant 73 scénarios, dont les migrations d'identité logique, les chargements concurrents, les sauvegardes et les opérations Agenda. Ces tests vérifient la non-régression fonctionnelle ; ils ne remplacent pas encore un benchmark chronométré ni un profilage sur téléphone.

## Agenda, calendrier et rappels locaux

- L'agenda s'ouvre sur une vue mensuelle en calendrier; les jours contenant des rendez-vous sont marqués et la sélection d'un jour affiche sa liste.
- Les heures de rendez-vous sont saisies en format 24 h avec des champs numériques heure/minute, sans sélecteur circulaire ni AM/PM.
- Les rappels sont des préférences persistées sur chaque rendez-vous (activés par défaut à 15 minutes). Leur planification passe par un service dédié et les notifications locales du système; le refus de permission ne doit jamais empêcher l'enregistrement du rendez-vous.
- Lorsqu'un rendez-vous est modifié, son rappel est remplacé; lorsqu'il est désactivé, annulé ou supprimé, la notification en attente est annulée.


## Identité des champs dynamiques

- Chaque champ possède un identifiant technique stable `LogicalId`, distinct de son `Id` de ligne SQLite et de son libellé utilisateur.
- Le libellé peut être vide, modifié ou dupliqué. Il ne sert jamais de clé d'identité.
- Les clones de templates vers les fiches privées conservent `LogicalId`; les nouveaux champs indépendants reçoivent un nouvel identifiant.
- La migration initialise les anciennes lignes avec `LogicalId = Id`. Lors de la propagation, le rapprochement historique par type/libellé n'est utilisé qu'en repli et seulement lorsqu'il est non ambigu.
- Les sauvegardes complètes utilisent le format version 3 pour inclure cette identité.

## Sauvegardes automatiques et réactivité

- Une modification métier ne doit jamais ouvrir automatiquement l'interface native de partage.
- Les sauvegardes complètes automatiques sont regroupées après une période d'inactivité et exécutées hors du thread UI.
- Le partage d'une sauvegarde reste une action explicite de l'utilisateur depuis les outils.


## Décision d'architecture — module Groupes / Activités (préparation)

- Les fonctionnalités Groupes et Activités seront des modules métier distincts des Contacts et de DynamicForms.
- Une activité regroupe des groupes ; un groupe appartient à une activité ; les contacts sont associés aux groupes via une relation dédiée.
- Les règles métier, les cas d'utilisation et la persistance seront séparés dans Domain, Application et Infrastructure. Les namespaces seront dédiés, mais aucun nouveau projet .csproj ne sera créé avant qu'une frontière de déploiement ou d'équipe le justifie.
- Le modèle Client ne contiendra pas de collection de GroupIds et le moteur DynamicForms ne contiendra pas de logique d'appartenance.
- Les tables Activities, Groups et GroupContactMembers sont uniquement une cible documentaire : aucune migration ni modification de base existante n'est autorisée dans cette étape.
- À confirmer avant implémentation : un contact peut-il appartenir à plusieurs groupes, un groupe peut-il être déplacé entre activités, et quelle est la différence entre archiver et supprimer.


## Décision validée — groupes locaux et groupes partagés backend

Le produit doit prendre en charge les deux modes, sans les confondre :

- **Groupes locaux** : créés et persistés dans SQLite, utilisables sans compte ni connexion, rattachés à un Workspace local et composés de contacts locaux de ce Workspace. Ils ne sont jamais synchronisés ou publiés automatiquement.
- **Groupes partagés** : créés et persistés côté backend dans un Workspace distant. Le backend est l'autorité pour les groupes, les activités partagées, les appartenances, l'authentification et les permissions. Le mobile peut conserver un cache local pour la consultation hors ligne ; toute mutation en attente doit être revalidée côté serveur.
- Les activités suivent la même portée que leurs groupes : locale ou partagée/distance.
- Le modèle Client ne contient aucune collection de groupes. La relation reste dans le module Groupes (ex. `GroupContactMembership`) et DynamicForms reste indépendant.
- Un contact local ne rejoint un groupe partagé qu'après publication/création ou liaison explicite avec une identité distante. La correspondance `LocalContactId ↔ RemoteContactId` est explicite et stable ; un identifiant SQLite local n'est jamais présumé valide côté serveur.
- Aucun groupe local n'est converti ou synchronisé automatiquement vers le cloud. Un futur partage/transfert est une action explicite qui doit résoudre les identités et les doublons.
- Application expose des ports métier indépendants de SQLite et HTTP. Les adaptateurs locaux et distants sont sélectionnés par le contexte de Workspace/portée, jamais par les ViewModels. Le serveur vérifie les permissions même si un cache local existe.
- Les cardinalités, l'unicité d'appartenance, les règles d'archivage/suppression, le déplacement de groupes entre activités et le comportement lors de la suppression d'un contact restent à spécifier avant la création du schéma.

Conséquence immédiate : l'isolation en cours doit préserver la possibilité d'avoir plusieurs adaptateurs de persistance et des identifiants stables, mais ne doit pas implémenter maintenant le backend ni les tables des groupes.

## Décision — suppression du caractère obligatoire des champs

- Les nouveaux champs dynamiques sont facultatifs par défaut ; l'application ne propose plus de bascule « Obligatoire ».
- La validation de sauvegarde ne bloque plus un enregistrement parce qu'un champ dynamique est vide.
- La colonne/propriété SQLite historique `IsRequired` est conservée temporairement pour compatibilité avec les bases et archives déjà créées, mais elle n'est plus utilisée par l'interface ni par la validation métier.
- Aucune migration destructive n'est introduite pour ce retrait. La suppression physique de la colonne et des propriétés legacy sera traitée dans une migration versionnée ultérieure, après tests de restauration et de sauvegarde.
