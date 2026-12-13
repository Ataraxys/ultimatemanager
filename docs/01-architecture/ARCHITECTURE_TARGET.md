# Architecture cible — UltimateManager

## Décision

UltimateManager adopte une **Clean Architecture modulaire**, avec des principes d'architecture hexagonale (Ports & Adapters) et un Domain-Driven Design pragmatique.

Cette décision répond à quatre contraintes :
- conserver une application mobile autonome et utilisable hors ligne ;
- permettre ultérieurement un mode connecté avec plusieurs utilisateurs et Workspaces ;
- pouvoir faire évoluer le stockage sans propager les détails techniques dans le métier ou l'interface ;
- garder une trajectoire progressive, sans réécriture totale ni migration destructive des données.

## Architecture logique

```text
UltimateManager.App (composition MAUI, plateformes, configuration)
        |
        v
UltimateManager.Presentation (Views, ViewModels, navigation)
        |
        v
UltimateManager.Application (use cases, ports, orchestration)
        |
        v
UltimateManager.Domain (entités, agrégats, Value Objects, invariants)

Adaptateurs externes :
- Infrastructure.Local  -> SQLite, fichiers locaux, sauvegardes
- Infrastructure.Remote -> API distante, stockage distant
- Infrastructure.Sync   -> outbox, synchronisation, résolution de conflits
```

Les flèches représentent les dépendances de compilation. Les adaptateurs dépendent des contrats du cœur ; le Domain ne dépend d'aucune couche externe.

## État de la première tranche

- Les projets Domain, Application et Infrastructure sont créés et référencés par la solution.
- Les Value Objects `TextValue`, `AddressValue`, `PhoneNumberValue`, `GeoPointValue`, `CommentValue` et `DocumentValue` ainsi que les enums métier `FieldType` et `MeetingStatus` ont été extraits vers Domain.
- Les valeurs numériques historiques des deux enums sont explicitement conservées et testées contre SQLite.
- Les noms et types de propriétés sérialisées ont été conservés pour préserver le JSON historique.
- Le contrat de contexte Workspace est maintenant dans Application.
- Le contrat technique SQLite et le coordinateur de connexion sont extraits dans `UltimateManager.Infrastructure.Persistence`, sans dépendance MAUI; le chemin de base est fourni par la composition MAUI.
- Les services SQLite métier, les modèles de tables, les cas d'utilisation et les ViewModels restent à migrer. Les projets Application et Infrastructure sont donc des frontières initiales, pas une séparation achevée.
- Aucun schéma SQLite ni donnée utilisateur n'a été modifié dans cette tranche.

## Audit de migration des modèles et adaptateurs SQLite

L'extraction récente des responsabilités Contacts a séparé l'initialisation, les lectures/écritures, la suppression transactionnelle et la régénération des sauvegardes. Ces composants restent toutefois dans le projet MAUI historique : leur découpage améliore la lisibilité, mais ne constitue pas encore leur migration vers Infrastructure.

Un déplacement direct de `SqliteClientRepository` vers Infrastructure est interdit dans l'état actuel :
- `Client` est défini dans `Models/Client.cs` du projet MAUI ;
- cette classe porte les attributs `[Table]`, `[PrimaryKey]` et `[Indexed]` de SQLite ;
- elle mélange les données persistées avec des propriétés calculées d'affichage (`FullName` et `TagsDisplay`) ;
- Infrastructure référence Domain et Application, mais ne doit pas référencer le projet MAUI.

Le même mélange existe dans `Models/Meeting.cs` : le modèle persistant porte aussi des propriétés de présentation telles que `DateDisplay`, `TimeDisplay`, `ContactDisplay` et `StatusDisplay`.

La migration doit donc se faire dans cet ordre, sans déplacer les classes historiques telles quelles :

1. Définir les modèles métier Contact et Meeting dans Domain, sans attribut SQLite ni propriété d'affichage.
2. Définir dans Infrastructure des lignes de persistance dédiées (`ClientRow`, `MeetingRow`) qui conservent exactement les noms de tables, colonnes, types et clés historiques.
3. Définir dans Application les ports spécialisés, par exemple `IClientRepository` et `IMeetingRepository`, avec des contrats métier qui n'exposent aucun type SQLite.
4. Implémenter les adaptateurs Infrastructure et leurs mappings explicites entre lignes SQLite et modèles métier.
5. Conserver temporairement les façades `IClientService` et `IMeetingService` de compatibilité dans l'hôte MAUI ; les ViewModels seront migrés vers les cas d'utilisation Application dans une étape distincte.
6. Ajouter des tests de compatibilité sur une base historique avant de supprimer les anciens modèles ou adaptateurs.

Aucun renommage de table (`Clients` vers `Contacts`), aucune modification de clé, et aucune migration destructive ne doit être couplée à cette extraction de couches. Le renommage éventuel de `Client` vers `Contact` sera une décision métier et une migration séparée.

**Règle de contrôle :** tant que les modèles de persistance ne sont pas séparés des modèles métier, un repository SQLite qui les utilise reste un adaptateur de l'hôte MAUI, même s'il est isolé dans un fichier dédié.

## Choix technologique des bases

Le client MAUI conserve SQLite avec son adaptateur local. Le serveur distant, lorsqu'il sera construit, sera responsable de sa propre persistance. Si le backend est développé en .NET, Entity Framework Core et ses fournisseurs seront évalués à ce moment-là selon la base retenue, leur compatibilité de version, leur maintenance et leurs contraintes de déploiement. EF Core n'est pas ajouté au client MAUI dans cette étape.

## Responsabilités

### Domain
- Entités et agrégats métier spécialisés : Client/Contact, Workspace, Group, Project, Task, Event, Document, Conversation et Message.
- Value Objects fortement typés : AddressValue, PhoneNumberValue, GeoPointValue, TextValue, DocumentValue, etc.
- Invariants et règles métier pures.
- Aucun attribut SQLite, type MAUI, accès fichier, HTTP, préférence ou configuration technique.

### Application
- Cas d'utilisation explicites, par exemple CreateClient, UpdateClient, GetWorkspaceClients, SaveDynamicRecord, CreateGroup, AddGroupMember, AssignTask et SendMessage.
- Ports définis selon les besoins métier : IClientRepository, IWorkspaceRepository, IGroupRepository, ITaskRepository, IConversationRepository, IDynamicRecordRepository, IFileStorage, ICurrentExecutionContext, IUnitOfWork lorsque nécessaire.
- DTO de cas d'utilisation, validation et orchestration.
- Les interfaces ne doivent exposer ni SQLiteConnection, ni SQLiteAsyncConnection, ni DbContext, ni HttpClient.
- Les opérations doivent recevoir CancellationToken et appliquer les règles d'accès Workspace côté Application.

### Infrastructure
- Adaptateurs des ports Application.
- Mapping entre modèles de persistance et objets Domain.
- Migrations, transactions, stratégie de connexion, sauvegarde et journal technique.
- Les détails du fournisseur sont confinés dans l'adaptateur correspondant.

### Presentation
- Pages MAUI, XAML, ViewModels, navigation et état d'affichage.
- Appelle les cas d'utilisation Application.
- Ne référence aucune implémentation SQLite, aucun modèle de table et aucun fournisseur distant.

### App
- Point de composition : enregistre les ports et adaptateurs dans le conteneur DI.
- Choisit la configuration locale ou connectée.
- Ne contient pas de règles métier.

## Modules métier et collaboration

Un Groupe est un espace collaboratif rattaché à un Workspace, et non un sous-type de Contact ou un simple formulaire dynamique. Il possède ses membres, adhésions, rôles, invitations et règles d'accès.

Les capacités collaboratives restent des modules métier séparés :
- Groups : groupes, adhésions typées, rôles et invitations.
- Tasks : tâches, affectations, échéances, statuts et commentaires.
- Discussions : conversations, participants, messages et marqueurs de lecture.
- Documents : fichiers, versions et liens vers groupes/tâches/conversations.
- Calendar/Events : événements et participants.
- Activity : projection de l'activité métier, sans devenir la source de vérité des autres modules.

Un membre peut être un **Contact externe sans compte** ou un **Utilisateur interne authentifié**. Ces identités ne sont pas interchangeables : un Contact n'obtient aucun accès à l'application par sa seule présence dans un groupe. Les utilisateurs internes doivent également appartenir au Workspace. Les permissions combinent donc le niveau Workspace et le niveau Groupe.

Le chat doit être un module persistant, paginé et auditable, pas un simple flux temps réel. Les tâches doivent rester des agrégats spécialisés, pas des records dynamiques. Le moteur Dynamic Forms peut personnaliser des champs descriptifs, mais ne possède ni les adhésions, ni les permissions, ni les messages, ni les transitions de tâches.

La conception détaillée, les concepts de données, les règles d'accès et la séquence de livraison sont décrits dans [Conception cible — Groupes et collaboration](GROUP_COLLABORATION_DESIGN.md). Cette conception n'indique pas que ces fonctionnalités sont déjà implémentées.

## Stratégie de persistance : local d'abord, distant par API

Il ne faut **pas** faire dépendre l'application mobile directement d'une base SQL Server/PostgreSQL distante.

La cible recommandée est :

1. **Mode local** : SQLite local reste la source de données de l'application. Aucun compte ni serveur requis.
2. **Mode connecté/offline-first** : SQLite reste la base locale/cache opérationnel ; une API authentifiée est la frontière vers le système distant.
3. **Serveur** : l'API applique l'authentification, les permissions et l'isolation des Workspaces, puis utilise sa propre infrastructure de persistance (SQL Server, PostgreSQL ou autre).
4. **Synchronisation** : une couche dédiée propage les changements locaux via un Outbox/ChangeLog idempotent et traite les conflits. Elle n'est pas activée tant que les règles de synchronisation ne sont pas définies.

Cette approche évite d'exposer des identifiants de base de données dans le binaire mobile, permet le travail hors ligne et garde le serveur indépendant du fournisseur choisi côté mobile.

## Choix et résolution des adaptateurs

Le conteneur DI de l'application sélectionne les implémentations au démarrage à partir d'une configuration explicite :
- LocalOnly : adaptateurs SQLite et stockage local.
- ConnectedOfflineFirst : SQLite local + adaptateur API + synchronisation.

Le choix ne doit pas être effectué dans les ViewModels ni dans les entités. Aucun service métier ne doit contenir de branche `if (provider == Sqlite)`.

Ne pas introduire une abstraction générique `IDatabaseConnection` commune à SQLite, SQL Server et HTTP. Une API distante n'est pas une connexion de base de données et les dialectes SQL ne sont pas interchangeables. Préférer des ports métier étroits et des adaptateurs spécifiques.

## Règles de persistance

- Les contrats Application manipulent des entités/DTO métier, jamais des modèles de tables.
- Les modèles SQLite sont des modèles d'infrastructure dédiés.
- Les repositories sont définis par agrégat ou capacité métier ; pas de repository générique universel.
- Une transaction/unité de travail est délimitée à un cas d'utilisation cohérent et à une seule base locale.
- Les opérations impliquant SQLite et fichiers utilisent staging, journal et reprise ; une transaction SQL ne rend pas les deux systèmes atomiques.
- Les migrations sont versionnées et exécutées par un composant centralisé.
- Les identifiants sont stables (Guid) ; les données synchronisables prévoient version, dates, suppression logique et métadonnées d'origine.
- WorkspaceId et les contrôles d'accès sont appliqués dans les cas d'utilisation, puis revérifiés côté serveur en mode connecté.
- Les ressources collaboratives (messages, tâches, documents, événements) doivent vérifier l'accès à leur groupe et à leur Workspace à chaque opération ; connaître un identifiant ne confère aucun droit.

## Structure de projets visée

- `UltimateManager.Domain`
- `UltimateManager.Application`
- `UltimateManager.Infrastructure`
- `UltimateManager.Infrastructure.Local` (à extraire quand les adaptateurs SQLite seront migrés)
- `UltimateManager.Infrastructure.Remote` (à créer avec l'API)
- `UltimateManager.Presentation` (à extraire du projet MAUI actuel)
- `UltimateManager.App` (composition MAUI et plateformes)
- `UltimateManager.Tests.Unit`
- `UltimateManager.Tests.Integration`

Les trois premiers projets sont créés dans cette première étape. Le projet MAUI historique reste temporairement l'hôte App + Presentation pour ne pas déplacer toutes les pages en une seule opération.

## Migration progressive obligatoire

1. Créer les frontières de projets et rendre explicites les dépendances.
2. Extraire les Value Objects et règles pures vers Domain sans changer leur comportement ni casser la sérialisation historique.
3. Déplacer les contrats de cas d'utilisation/repositories vers Application.
4. Isoler les modèles SQLite, le coordinateur et les migrations dans Infrastructure.Local.
5. Introduire les cas d'utilisation Application et faire appeler ceux-ci par les ViewModels.
6. Extraire Presentation et la composition MAUI dans leurs projets respectifs.
7. Ajouter les tests de contrat et d'intégration pour chaque adaptateur.
8. Construire le backend et Infrastructure.Remote uniquement lorsque les besoins d'identité, de permissions et de partage sont spécifiés.

Chaque étape doit préserver les données existantes, conserver la compatibilité des formats persistés ou fournir une migration testée, et laisser le parcours local opérationnel.

## Critères d'acceptation de cette première étape

- Les projets Domain, Application et Infrastructure existent et sont inclus dans la solution.
- Les références respectent Domain <- Application <- Infrastructure ; aucune référence inverse n'est autorisée.
- L'application MAUI référence les projets du cœur.
- Aucun changement de schéma SQLite ni migration de données n'est effectué par cette étape.
- Le comportement de l'application n'est pas déclaré validé tant que les builds et tests ne sont pas exécutés sur l'environnement .NET MAUI du projet.
