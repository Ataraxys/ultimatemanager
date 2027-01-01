# UltimateManager — architecture, données et décisions

> **Source de vérité technique.** Les sections « architecture réellement présente » décrivent le code observé au moment de leur rédaction ; les sections « cible », « conception » et « proposé » ne doivent jamais être présentées comme déjà livrées. Vérifier le code et [STATUS.md](STATUS.md) avant toute décision d'implémentation. Les objectifs fonctionnels sont dans [PROJECT.md](PROJECT.md).


---

<!-- Consolidated from docs/01-architecture/ARCHITECTURE.md -->

# Architecture — UltimateManager

## Statut

La migration vers une Clean Architecture modulaire est engagée et partiellement validée. Cette branche stabilise l'application locale avant l'introduction des groupes et de la collaboration. Les projets séparés matérialisent déjà plusieurs frontières réelles, mais l'hôte MAUI conserve encore des modèles, ViewModels, façades et adaptateurs de compatibilité.

## Système de design et ressources visuelles

Les couleurs et styles partagés ne sont pas des décisions locales de chaque écran. Le dictionnaire MAUI `Resources/Styles/Colors.xaml` implémente les tokens décrits par la source canonique [DESIGN_SYSTEM.md](DESIGN_SYSTEM.md). Les vues doivent consommer ces ressources partagées et ne pas introduire de couleurs codées en dur. Les couleurs de module, les couleurs d'état, les tags et les séries de visualisation ont des rôles distincts.

## Architecture réellement présente

### Domain — `src/UltimateManager.Domain`

- Contient les Value Objects et les premières entités métier extraites, notamment Contact et Meeting.
- Porte les règles métier indépendantes de l'interface et de la persistance.
- Ne référence ni MAUI, ni SQLite, ni les modèles de présentation.

### Application — `src/UltimateManager.Application`

- Référence uniquement Domain.
- Définit les ports de persistance, de contexte et d'initialisation nécessaires aux cas d'utilisation et à l'hôte applicatif, dont `IContactSchemaInitializer` et `IContactDynamicFormBootstrapper`.
- Contient notamment les contrats Contact, Workspace, sauvegarde et Dynamic Forms.
- Contient des cas d'utilisation tels que `SaveContactDetails`, `CreateContactWithDraft`, `EnsurePrivateContactTemplate`, `SaveReusableContactTemplate` et `ApplyReusableContactTemplate`.
- Vérifie les invariants applicatifs, dont l'appartenance au Workspace actif, avant de déléguer les opérations transactionnelles aux ports.

### Infrastructure — `src/UltimateManager.Infrastructure`

- Référence Application et Domain, sans dépendance au projet MAUI.
- Implémente les ports avec les adaptateurs SQLite.
- Contient les modèles de persistance distincts des entités Domain, le coordinateur SQLite, le contexte Workspace, les repositories et les migrations versionnées.
- Centralise les migrations dans un catalogue ordonné et un runner transactionnel partagé par les services Contact et Dynamic Forms. Les migrations inconnues ou non contiguës sont refusées.
- Porte les opérations transactionnelles de persistance et les garanties d'isolation Workspace.

### Hôte MAUI — `UltimateManager.csproj`

L'hôte MAUI reste temporairement responsable de la composition DI dans `MauiProgram.cs`, de la navigation, des Views, des ViewModels et de plusieurs modèles historiques.

Il contient aussi des façades de compatibilité qui adaptent les anciens modèles de présentation aux contrats Application. Par exemple :

- `SqliteClientRepository` mappe le modèle MAUI `Client` vers l'entité Domain `Contact` et délègue les accès au port `IContactRepository`.
- `SqliteClientService` orchestre les opérations Contact et la sauvegarde automatique ; il dépend du port Application `IContactSchemaInitializer`, implémenté par `SqliteContactSchemaInitializer` dans Infrastructure, plutôt que de connaître directement le mécanisme de migration SQLite.
- `SqliteClientDetailsPersistenceService` délègue la sauvegarde à `SaveContactDetails`.
- `SqliteClientDynamicFormOperations` adapte encore les modèles historiques MAUI aux contrats Application pour les opérations spécifiques Contacts.
- `SqliteClientDynamicFormInitializer` orchestre le démarrage des formulaires dynamiques via le port Application `IContactDynamicFormBootstrapper`, implémenté par Infrastructure ; le détail du bootstrap SQLite reste hors de l'hôte.
- `SqliteDynamicFormService` expose le moteur générique aux consommateurs MAUI tout en déléguant les opérations de persistance aux repositories Infrastructure ; son initialisation utilise le même `IContactSchemaInitializer` singleton que `SqliteClientService`.

Ces façades sont transitoires : elles ne doivent pas devenir le lieu où réintroduire des règles métier ou du SQL.

### Frontière Dynamic Forms — état détaillé

Le moteur générique possède déjà des contrats Application indépendants de MAUI :

- `IDynamicFormTemplateCatalog` et ses read models `DynamicFormTemplate*` ;
- `IDynamicFormTemplateRepository` ;
- `IDynamicFormStructureRepository` ;
- `IDynamicFormBlockTemplateRepository` ;
- `IDynamicFormRecordRepository` et le read model `DynamicFormRecord`.

Les adaptateurs Infrastructure implémentent ces ports. Les services `SqliteDynamicFormQueryService`, `SqliteDynamicFormTemplateService`, `SqliteDynamicFormStructureService` et `SqliteDynamicFormRecordService` réalisent ensuite le mapping vers les anciens modèles consommés par les écrans.

Le schéma SQLite global est initialisé par un seul service singleton partagé : cela évite que les façades Contact et Dynamic Forms construisent chacune leur propre runner de migrations. Le bootstrap des données système reste séparé et idempotent via `IContactDynamicFormBootstrapper`.

La dette architecturale restante est donc principalement dans le contrat de présentation : `IDynamicFormService` et `IClientDynamicFormService` sont encore déclarés dans le projet MAUI et exposent `TemplateDefinition`, `EntityRecordModel`, `BlockDefinition` et d'autres modèles historiques. Plusieurs ViewModels consomment ces contrats.

Le fichier `Models/DynamicForms/DynamicFormModels.cs` mélange également des lignes de persistance historiques annotées SQLite et des agrégats utilisés par la présentation. Il ne faut pas déplacer ce fichier en bloc vers Application ou Infrastructure : ses responsabilités doivent d'abord être séparées et chaque usage réel vérifié.

La sauvegarde complète utilise désormais des DTO d'archive explicites (`BackupArchive*`) dans l'hôte MAUI pour les sections dynamiques du ZIP. Ces types n'ont pas d'attributs SQLite et reproduisent les propriétés historiques, y compris les valeurs numériques de `FieldType`. `CompleteBackupService` ne désérialise donc plus ces sections dans les modèles MAUI annotés SQLite. Le harness vérifie la désérialisation des sections avec les DTO dédiés et le filtrage Workspace. Les noms des entrées ZIP, la version de format 2, les noms JSON et le schéma SQLite restent inchangés. Les anciens modèles demeurent nécessaires ailleurs dans l'interface et ne sont pas supprimés. La restauration complète restant désactivée, aucune nouvelle capacité de restauration ne doit être déduite de ce travail.

Ordre de migration retenu :

1. inventorier les consommateurs des contrats et modèles historiques ;
2. distinguer les modèles de présentation des anciennes lignes SQLite ;
3. faire consommer aux ViewModels des contrats de présentation explicites, sans exposer de repositories ;
4. isoler les lignes de persistance historiques et supprimer uniquement celles dont l'usage et la compatibilité sont démontrés ;
5. envisager un projet Presentation seulement si la séparation obtenue correspond à une vraie frontière de dépendances.

Aucun changement de schéma SQLite ni création de module métier n'est requis pour cette étape.

## Flux de dépendances

Le graphe de références des projets est le suivant :

```text
UltimateManager (hôte MAUI / composition)
    ├──> Application
    └──> Infrastructure

Infrastructure ──> Application ──> Domain
       └────────────────────────> Domain
```

La présentation consomme les contrats et cas d'utilisation Application. Seul l'hôte de composition connaît les implémentations concrètes Infrastructure.

Règles à préserver :

- Domain ne dépend ni de MAUI, ni de SQLite, ni de HTTP.
- Application dépend de Domain et définit des ports métier étroits.
- Infrastructure implémente les ports et confine les détails SQLite/fichiers/HTTP.
- Les contrats Application n'exposent aucun modèle SQLite ou MAUI.
- Les ViewModels ne doivent pas accéder directement aux repositories Infrastructure.
- La composition des implémentations est centralisée dans l'hôte.
- Les modules Contacts, Groups, Agenda et futurs modules ne doivent pas dépendre directement les uns des autres.
- Le moteur Dynamic Forms fournit des mécanismes génériques ; il ne porte pas les règles métier des modules.

Un test de frontière architecturale dans le harness vérifie les références des projets et recherche plusieurs dépendances interdites dans les sources Domain, Application et Infrastructure. Ce garde-fou est utile mais ne remplace pas à terme des tests d'architecture dédiés plus complets.

## Principes de conception

- **Local-first** : SQLite reste la source opérationnelle locale ; l'application doit fonctionner hors ligne.
- **Workspace** : toutes les lectures et écritures d'une entité Workspace-scoped sont filtrées par le contexte actif.
- **Transactions** : une opération multi-table atomique possède sa transaction dans l'adaptateur Infrastructure concerné.
- **Compatibilité** : une migration de schéma doit être testée depuis une base historique représentative, être idempotente et préserver les données.
- **Métier** : les objets standards (Contact, Meeting, Task, Project, Document) restent spécialisés. Le moteur dynamique est réservé aux types réellement configurables.
- **Sauvegardes** : les snapshots complets doivent être cohérents, Workspace-scoped et restaurables de manière sûre avant d'activer le parcours de restauration.
- **Synchronisation** : aucune dépendance à une base distante directement depuis le mobile ; le futur mode connecté passera par une API et une couche de synchronisation dédiée.
- **Évolution** : ne pas commencer les modules collaboratifs tant que les frontières, migrations, sauvegardes et tests de régression de la fondation locale ne sont pas suffisamment solides.

## État et limites connues

- L'extraction Domain/Application/Infrastructure est réelle, mais la migration des entités métier et des opérations Contacts n'est pas terminée.
- Certains adaptateurs et mappings historiques restent dans le projet MAUI.
- La composition DI reste dans `MauiProgram.cs`.
- Presentation et App ne sont pas encore des projets séparés.
- Les contraintes de clés étrangères explicites, la suppression logique et les métadonnées de synchronisation restent à traiter.
- La restauration complète est actuellement désactivée/refusée de manière sûre ; ne pas la présenter comme opérationnelle.
- Les tests unitaires avec framework standard et les tests d'intégration organisés par adaptateur restent à structurer.
- Le build Android Release est automatisé dans GitHub Actions. Le build iOS et la validation sur appareil Android réel restent à faire.

## Prochaines extractions

1. Terminer l'audit des responsabilités SQLite et des migrations historiques.
2. Extraire progressivement les adaptateurs et mappings encore hébergés dans MAUI, sans casser les modèles historiques ni modifier le schéma par inadvertance.
3. Déplacer les cas d'utilisation restants vers Application et migrer les ViewModels pour qu'ils consomment des contrats/cas d'utilisation plutôt que les services SQLite concrets.
4. Clarifier la séparation Presentation et l'hôte App, puis déplacer la composition DI dans le bon projet de démarrage.
5. Compléter les tests unitaires, d'intégration, d'architecture et les validations Android/iOS.
6. Seulement après validation des fondations, concevoir et implémenter Groups comme module métier indépendant, avec appartenance Workspace explicite.

## Références

- [Architecture cible](ARCHITECTURE.md)
- [État d'implémentation](STATUS.md)
- [Modèle de domaine](ARCHITECTURE.md)
- [Conception SQLite](ARCHITECTURE.md)
- [Décisions](ARCHITECTURE.md)


---

<!-- Consolidated from docs/01-architecture/ARCHITECTURE_TARGET.md -->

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

La conception détaillée, les concepts de données, les règles d'accès et la séquence de livraison sont décrits dans [Conception cible — Groupes et collaboration](ARCHITECTURE.md). Cette conception n'indique pas que ces fonctionnalités sont déjà implémentées.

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


---

<!-- Consolidated from docs/01-architecture/DECISIONS.md -->

# Décisions et questions ouvertes — UltimateManager

## Décisions établies

- La cible est .NET MAUI .NET 10.
- L'application reste local-first et utilisable offline.
- Les identifiants métier sont des Guid.
- Les données sont isolées par Workspace ; les repositories Contact et Meeting appliquent ce périmètre et les opérations Dynamic Forms doivent conserver le même invariant.
- Les valeurs des champs personnalisés sont séparées de la configuration de structure.
- L'identité visuelle est unique et pilotée par des tokens sémantiques centralisés ; aucune galerie de thèmes de marque sélectionnables. La direction cible est joyeuse, colorée et accessible : couleur stable par grande fonctionnalité, palette indépendante de 10 couleurs réutilisables pour les tags, et tokens séparés pour les états système. Les variantes d'apparence éventuelles déclinent la même identité.
- Le champ autonome « Coordonnées GPS » n'est plus proposé à la création : les coordonnées appartiennent au Value Object Adresse. `GeoPointValue` reste le type interne de `AddressValue.Location`; la prise en charge de `FieldType.GeoPoint` est conservée temporairement pour lire les anciennes fiches sans perte de données.
- Un champ dynamique de type Adresse reste un Value Object fortement typé. L'interface expose une adresse complète et deux coordonnées distinctes.
- Dans l'éditeur de contact, les champs appartenant à un bloc ne peuvent être réordonnés qu'à l'intérieur de leur bloc. Les champs autonomes restent des éléments de niveau page. Aucun déplacement inter-blocs n'est autorisé dans le fonctionnement produit actuel.
- La réorganisation n'utilise aucun drag-and-drop natif ou simulé. Elle passe par une commande explicite de déplacement, une destination choisie et une mutation métier atomique.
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


## Décision — déplacement explicite sans drag-and-drop

**Statut : décision produit et architecture validée ; implémentation partielle observée au 1er janvier 2027.** Les `DragGestureRecognizer` et `DropGestureRecognizer` ont été retirés de `Views/ClientEditPage.xaml`, mais le code-behind conserve encore des gestionnaires, états et mécanismes de drag/auto-scroll ainsi que des reliquats visuels/bindings. Le retrait n'est donc pas considéré comme achevé ; consulter `STATUS.md` pour les preuves de validation et le prochain lot.

- Le glisser-déposer est retiré des éditeurs de fiches et de modèles. Ne pas utiliser `DragGestureRecognizer`, `DropGestureRecognizer` ni les API natives Android/iOS pour déplacer pages, blocs, champs ou éléments de liste.
- Le parcours unique est : sélectionner « Déplacer » sur la source → choisir une destination compatible → choisir une position → prévisualiser si nécessaire → confirmer.
- La sélection conserve l'identité stable de la source (Guid), son type et son parent. La destination est exprimée par des identifiants stables de page/conteneur et d'ancrage (avant/après un élément ou fin de collection), pas par le libellé ni un index UI conservé.
- Les règles de compatibilité sont centralisées dans Application : bloc au niveau page, champ autonome au niveau page, champ de bloc dans son bloc uniquement, page entre pages. Aucun déplacement inter-blocs implicite.
- Une seule session de déplacement est active. L'annulation avant confirmation n'effectue aucune mutation. La commande confirmée applique une seule mutation transactionnelle ; en cas d'échec, la structure et les valeurs précédentes sont conservées/restaurées.
- Les destinations incompatibles ne sont pas proposées comme choix. L'interface explique les destinations possibles avec des libellés compréhensibles.
- Le parcours est accessible au tactile, au clavier et avec TalkBack. Aucun geste caché n'est requis.
- Réutiliser les transformations pures de disposition déjà présentes dans Application après audit ; ne pas créer un second moteur ni une abstraction de drag/drop de remplacement.

**Conséquence :** supprimer les gestionnaires, reconnaisseurs, états, temporisations, auto-scroll, aperçus et ressources visuelles exclusivement liés au drag/drop lorsqu'ils ne sont plus utilisés par aucun autre parcours. Conserver les opérations métier pures et les tests de disposition qui restent pertinents.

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



---

<!-- Consolidated from docs/01-architecture/DOMAIN_MODEL.md -->

# Modèle de domaine — UltimateManager

## Statut

La première partie décrit les modèles effectivement observés. La seconde décrit la cible recommandée.

## Existant vérifié

Modèle métier fixe :

- `Client` dans `Models/Client.cs`.

Modèles dynamiques persistés :

- `Workspace`
- `EntityTemplate`
- `BlockDefinition`
- `FieldDefinition`
- `EntityRecord`
- `BlockInstance`
- `FieldValue`

Types de champs observés :

- texte court et long ;
- nombre ;
- date ;
- téléphone ;
- adresse ;
- coordonnées GPS ;
- email ;
- URL ;
- case à cocher ;
- liste déroulante ;
- commentaire ;
- document.

Le code contient des value objects pour adresse, téléphone, coordonnées, commentaire et document.

## Limites actuelles

- Aucun utilisateur, membre, groupe, rôle ou permission.
- Aucun objet relationnel générique.
- Aucune relation métier entre contacts.
- Aucun versionnement de définition.
- `EntityType` est une chaîne libre.
- Les champs dynamiques ne portent pas de propriété `IsRequired` : leur saisie reste facultative et aucune option « obligatoire / facultatif » n'est exposée.

## Modèle cible

### Collaboration

- `User`
- `Workspace`
- `WorkspaceMember`
- `Group`
- `GroupUserMember`
- `GroupContactMember`
- `Role`
- `Permission`

### Moteur dynamique

- `ObjectDefinition` : type d’objet configurable.
- `FieldDefinition` : champ d’une définition.
- `ObjectRecord` : instance d’un objet dynamique.
- `ObjectRelation` : relation entre instances.
- `ObjectTemplate` : structure initiale ou versionnée.
- `ObjectView` : configuration d’affichage.

### Objets standards

- `Contact`
- `Task`
- `Project`
- `Event`
- `Document`

## Principes de propriété

Toute entité Workspace-scoped doit porter son Workspace ou être atteignable par une relation contrôlée vers celui-ci.

Les champs personnalisés sont stockés dans des lignes séparées. Les valeurs personnelles sont séparées de la configuration de structure.

Les modifications de structure ne doivent pas détruire automatiquement les valeurs existantes.

Un `EntityTemplate` lié à un contact via `OwnerClientId` est privé et exclu du catalogue réutilisable. Un modèle réutilisable est publié explicitement. Les nouveaux contacts clonant un modèle ou utilisant la structure initiale reçoivent chacun leur propre template/record.

## Références

- [Architecture](ARCHITECTURE.md)
- [Conception SQLite](ARCHITECTURE.md)
- [Décisions](ARCHITECTURE.md)


---

<!-- Consolidated from docs/01-architecture/DATABASE_DESIGN.md -->

# Conception SQLite — UltimateManager

## Statut

La conception actuelle est inventoriée à partir du code. Le schéma cible est une proposition de migration et n’est pas encore implémenté.

## Schéma actuel vérifié

Tables créées par `sqlite-net-pcl` :

- `Clients`
- `Workspaces`
- `EntityTemplates`
- `BlockDefinitions`
- `FieldDefinitions`
- `EntityRecords`
- `BlockInstances`
- `FieldValues`

Les relations sont exprimées par des Guid, sans clés étrangères déclarées.

Les colonnes dynamiques utilisent :

- `FieldDefinition.OptionsJson` pour certaines configurations ;
- `FieldValue.ValueJson` pour les valeurs.

## Risques actuels

- Initialisation SQLite répartie entre plusieurs services.
- Les migrations de schéma sont centralisées dans `SqliteMigrationCatalog` et exécutées par `SqliteMigrationRunner`.
- Chaque migration est journalisée dans `SchemaMigrations` dans la même transaction que ses changements de schéma ; un échec annule donc aussi le journal.
- Les versions doivent être contiguës à partir de 1, uniques et associées à des noms stables et uniques. Les historiques incomplets, incompatibles ou issus d'une version future sont refusés.
- Les tests couvrent l'idempotence, le rollback atomique et le rejet des catalogues invalides.
- Pas de transaction pour les opérations multi-écritures.
- Pas de contrainte d’unicité sur une valeur par record et champ.
- `Client` n’est pas isolé par Workspace.
- Restauration complète destructive et non transactionnelle.
- Deux formats de sauvegarde concurrents : clients JSON et archive ZIP complète.
- Une transaction SQLite ne suffit pas à rendre atomiques les modifications SQLite et les fichiers physiques.
- Les suppressions métier ne doivent pas être autorisées uniquement parce qu’elles sont transactionnelles.

## Schéma cible recommandé

Tables de collaboration :

- `Users`
- `Workspaces`
- `WorkspaceMembers`
- `Groups`
- `GroupUserMembers`
- `GroupContactMembers`
- `Roles`
- `Permissions`
- tables d’association de rôles et permissions.

Tables métier :

- `Contacts`
- `ContactAddresses`
- `ContactPhoneNumbers`
- tables spécialisées pour tâches, projets, événements et documents si nécessaire.

Tables dynamiques :

- `ObjectDefinitions`
- `FieldDefinitions`
- `ObjectRecords`
- `ObjectFieldValues`
- `ObjectRelations`
- `ObjectTemplates`
- `ObjectTemplateFields`
- `ObjectViews`

## Règles de persistance cible

- Identifiants Guid.
- `WorkspaceId` sur les entités Workspace-scoped.
- `CreatedAt`, `UpdatedAt`, `CreatedBy`, `UpdatedBy`, `Version` et `DeletedAt` pour les entités synchronisables.
- Unicité de `(RecordId, FieldDefinitionId)`.
- Migrations numérotées et journalisées.
- Transactions pour les opérations atomiques multi-tables.
- Une politique de conservation doit être définie avant toute suppression métier.
- Valeurs en `ValueJson`, configuration en `ConfigJson`.
- Pas de colonne par champ personnalisé ni de fiche complète dans un JSON unique.
- Les restaurations avec pièces jointes utilisent un staging temporaire, un journal de reprise et un nettoyage différé.

## Migration sans perte

1. Sauvegarder et copier la base.
2. Inventorier et vérifier les données orphelines.
3. Ajouter un gestionnaire de versions de schéma.
4. Centraliser la propriété des connexions et sérialiser les écritures.
5. Définir les règles de conservation avant les transactions destructives.
6. Mettre en place une restauration en deux phases pour SQLite et fichiers physiques.
7. Ajouter le Workspace aux contacts dans la mission dédiée.
8. Migrer progressivement `Clients` vers `Contacts` dans une mission ultérieure.
9. Conserver les anciens records lors des changements de template.
10. Introduire les nouvelles tables avec une couche de compatibilité.
11. Unifier les sauvegardes après validation des migrations.

## Références

- [Architecture](ARCHITECTURE.md)
- [Mission 1 — Plan](STATUS.md)
- [Mission 1 — Tests](STATUS.md)


## Provenance canonique des champs — migration 12

`FieldDefinitions.SourceFieldDefinitionId` conserve l'identité canonique d'un champ à travers les clones privés et les générations de templates réutilisables. `FieldDefinitions.Id` reste l'identifiant local immuable de la définition dans un template donné ; `SourceFieldDefinitionId` est la clé de correspondance inter-template. Les deux ne doivent pas être confondus.

- La création d'un clone persiste l'identité canonique de la source.
- La publication d'un template privé conserve l'identité déjà présente ; un champ local sans provenance reçoit son propre ID comme identité initiale.
- Les anciennes fiches sans provenance ne sont pas backfillées par libellé/type/position. Une migration automatique serait non déterministe et pourrait fusionner des champs distincts.
- Les valeurs d'un champ supprimé ou dont le type change ne sont pas abandonnées ni converties implicitement : la propagation est refusée tant qu'une procédure explicite d'archivage/conversion n'existe pas.


---

<!-- Consolidated from docs/01-architecture/DYNAMIC_FORMS_PAGES_DESIGN.md -->

# Dynamic Forms — conception Pages / champs autonomes / blocs facultatifs

## Statut
Audit du code existant et décision de conception préparatoire. Aucun changement de schéma ni de comportement utilisateur n'est introduit par ce document.

## Résultat de l'audit

Le moteur Dynamic Forms est déjà générique et dispose de contrats Application et d'adaptateurs SQLite dans Infrastructure. Il ne faut pas le réécrire.

### Modèle actuellement persisté

- `EntityTemplates` représente la structure d'un type d'entité.
- `BlockDefinitions` appartient à un template.
- `FieldDefinitions` appartient obligatoirement à un bloc via `BlockDefinitionId`.
- `EntityRecords` représente les données dynamiques d'une entité externe, avec WorkspaceId, ExternalEntityId et EntityType.
- `BlockInstances` matérialise les blocs d'un record.
- `FieldValues` stocke les valeurs par couple record / définition de champ. Les valeurs sont déjà indépendantes des instances de blocs.
- Les templates de blocs réutilisables sont séparés dans `BlockTemplates` et `BlockTemplateFields`.

### Limite centrale confirmée

Le modèle de définition impose aujourd'hui qu'un champ appartienne à un bloc : `FieldDefinitionRow.BlockDefinitionId` est obligatoire. Le modèle ne possède aucune entité Page ni aucun élément de contenu ordonné au niveau d'une page.

Le service d'édition et son ViewModel exposent donc une collection de blocs contenant chacun leurs champs. L'interface d'édition propose « Ajouter un bloc », puis « Ajouter un élément » dans ce bloc. Il n'existe pas de parcours natif pour ajouter un champ directement à la fiche.

### Points solides à conserver

- Les valeurs sont déjà persistées par `EntityRecordId + FieldDefinitionId`, ce qui permet d'ajouter des champs autonomes sans inventer un nouveau mécanisme de valeur.
- Les identifiants stables des définitions et les tests existants protègent la conservation des valeurs lors des renommages et changements de type.
- Les opérations de structure passent par le port Application `IDynamicFormStructureRepository`; SQLite reste dans Infrastructure.
- Les opérations sont Workspace-scoped et plusieurs invariants EntityType / Template sont déjà testés.
- Les sauvegardes complètes sérialisent explicitement les tables de définitions, records, instances et valeurs. Toute nouvelle table devra être ajoutée aux snapshots et archives avant d'être considérée comme prise en charge.
- Les templates réutilisables et la propagation de templates sont déjà des parcours sensibles : ils doivent cloner les nouvelles pages et leurs éléments, en remappant les IDs sans perdre les valeurs.

## Décisions de conception

### 1. Vocabulaire métier

- **Dossier / Record** : instance dynamique rattachée à une entité métier (Contact aujourd'hui).
- **Template** : structure réutilisable applicable à un type d'entité.
- **Page** : section nommée d'un template, ordonnée dans le dossier.
- **Élément de page** : élément ordonné affiché dans une page ; il référence soit un champ autonome, soit un bloc.
- **Champ** : définition d'une donnée (libellé, type, options), avec une valeur par dossier.
- **Bloc** : regroupement facultatif de champs, lui-même placé dans une page.

### 2. Règle de composition

Une page contient une liste ordonnée d'éléments. Chaque élément est exactement l'un des deux types :
- champ autonome ;
- bloc.

Un bloc contient ses champs dans un ordre propre. Un champ autonome n'a pas de bloc parent. Un champ ne doit apparaître qu'une seule fois dans la structure d'un template.

Un template possède toujours au moins une page. Une page par défaut est créée pour les templates historiques lors de la migration.

### 3. Modèle de persistance cible

Introduire des lignes Infrastructure dédiées :
- `TemplatePages`: Id, TemplateId, Title, DisplayOrder.
- `TemplatePageItems`: Id, PageId, ItemType, FieldDefinitionId nullable, BlockDefinitionId nullable, DisplayOrder.

Faire évoluer `FieldDefinitions` afin que `BlockDefinitionId` puisse être NULL pour un champ autonome. La relation et l'ordre d'affichage des éléments de premier niveau sont portés par `TemplatePageItems`; l'ordre des champs à l'intérieur d'un bloc reste porté par `FieldDefinitions.DisplayOrder`.

Les définitions de blocs restent dans `BlockDefinitions`. Les valeurs restent dans `FieldValues`. Les identifiants historiques des champs, blocs, records et valeurs sont préservés.

Le premier incrément utilise une colonne JSON additive et le runner de migrations versionné. La migration est compatible avec les tables historiques et ne reconstruit pas les tables de champs.

### 4. Modèle Application

Les read models doivent représenter explicitement les pages et leurs éléments ordonnés, sans exposer de types SQLite ou MAUI. Les contrats Application doivent permettre :
- créer / renommer / supprimer / réordonner une page ;
- ajouter un champ autonome à une page ;
- ajouter un bloc à une page ;
- déplacer un champ autonome ou un bloc dans l'ordre de la page ;
- continuer à gérer les champs à l'intérieur d'un bloc ;
- charger et sauvegarder les valeurs d'un record sans dépendre de la présentation.

Les ViewModels ne doivent pas appeler les repositories Infrastructure.

### 5. Présentation MAUI

Le contenu des pages et des cartes reste défini en XAML. Les ViewModels fournissent des collections de pages et d'éléments. La navigation interne du dossier utilise une rangée horizontale d'onglets/segments en haut, avec un geste horizontal facultatif entre pages. Le swipe ne doit pas être ajouté à la navigation globale Contacts/Agenda dans la même livraison afin d'éviter les conflits de gestes.

Le bouton d'ajout doit proposer clairement « Champ » ou « Bloc ». Un champ autonome reçoit directement un libellé et un type, sans étape de création de bloc.

## Migration et compatibilité

La migration doit être additive, transactionnelle et idempotente :
1. ajouter la colonne `PageLayoutJson` avec une page « Général » pour chaque template existant ;
2. ajouter dans cette page une référence ordonnée vers chaque bloc existant ;
3. conserver les IDs et valeurs historiques ;
4. les prochaines étapes rendront le parent de bloc nullable pour autoriser les champs autonomes ;
5. les templates de blocs réutilisables restent utilisables ;
6. chaque nouveau template reçoit une page initiale par défaut.

Ne jamais reconstruire les IDs des définitions historiques pour les « faire rentrer » dans le nouveau modèle.

## Impacts obligatoires à couvrir

- Catalogue / read models de templates.
- Repositories de structure et de record.
- Services de compatibilité MAUI et ViewModels d'édition / consultation.
- Templates privés par Contact, clonage, propagation à tous ou à une sélection de contacts.
- Sauvegarde ZIP : snapshot SQLite, DTO d'archive, export/import éventuel. Le format existant est version 2 ; toute évolution de format doit être explicite et rétrocompatible.
- Suppression de champs / blocs / pages et nettoyage des valeurs sans supprimer les données d'un autre Workspace.
- Bootstrap des templates système.
- Harness de régression et build Android Release.

## Séquence d'implémentation recommandée

1. **Fondation données** : migration versionnée + lignes Page/PageItem + tests de migration des templates historiques.
2. **Contrats et repositories** : read models ordonnés, CRUD de pages et placement des éléments, invariants Workspace/Template.
3. **Valeurs autonomes** : lecture/écriture des champs directs et tests de round-trip après redémarrage.
4. **Templates et sauvegardes** : clonage, propagation, bootstrap et archives.
5. **UI XAML** : éditeur et consultation multi-pages, ajout direct de champs ou de blocs.
6. **Navigation tactile** : swipe interne aux pages, seulement après validation de la navigation tap.
7. **Validation** : harness complet, CI Android Release et essai sur appareil.

## Risques à ne pas masquer

- Les migrations SQLite ne doivent pas supposer qu'une colonne NOT NULL peut être rendue nullable par un simple ALTER TABLE ; une reconstruction contrôlée de la table peut être nécessaire selon SQLite-net.
- Les sauvegardes existantes doivent continuer à être lisibles. Ajouter des tables à la base sans les inclure dans les snapshots créerait des sauvegardes incomplètes.
- Les templates clonés/propagés sont un risque de perte de données si les identifiants de champs ou les valeurs ne sont pas remappés de façon cohérente.
- Les gestes de swipe peuvent interférer avec les ScrollView, CollectionView et le drawer Shell ; le swipe est donc une étape UI séparée.

## Hors périmètre de cette fondation

Groupes, activités, chat, collaboration multi-utilisateur, synchronisation cloud et navigation gestuelle globale. Le moteur de dossiers doit être générique sans lancer ces modules maintenant.


---

<!-- Consolidated from docs/01-architecture/GROUP_COLLABORATION_DESIGN.md -->

# Conception cible — Groupes et collaboration

## Positionnement

Un Groupe est un espace métier collaboratif rattaché à un Workspace. Ce n'est ni une variante de Contact, ni un simple filtre de contacts, ni un formulaire dynamique. Il rassemble des personnes, des activités et des ressources autour d'un objectif commun.

Le groupe doit pouvoir exister avant que toutes les fonctionnalités collaboratives soient disponibles. Son noyau métier doit donc rester indépendant des modules Tâches, Discussions, Documents et Agenda.

## Périmètre fonctionnel cible

- **Membres** : contacts externes et utilisateurs internes disposant d'un compte UltimateManager.
- **Rôles** : propriétaire/administrateur, gestionnaire et membre, avec permissions explicites et extensibles.
- **Tâches** : tâches rattachées au groupe, assignées à un ou plusieurs membres, avec statut, priorité, échéance, commentaires et historique.
- **Discussions** : conversations du groupe et, à terme, fils liés à une tâche ou à un événement.
- **Documents** : fichiers partagés au niveau du groupe ou associés à une tâche/conversation.
- **Agenda** : réunions et événements rattachés au groupe, avec liens facultatifs vers contacts et tâches.
- **Activité** : journal chronologique des événements métier utiles (adhésion, attribution, changement de statut, document ajouté, message publié).

## Identité et appartenance

Il faut distinguer deux notions qui ne doivent jamais être confondues :

1. **Contact externe** : personne ou organisation suivie dans le carnet de contacts, sans compte ni droit de connexion présumé.
2. **Utilisateur interne** : identité authentifiée pouvant se connecter à UltimateManager et recevoir des autorisations.

Une adhésion de groupe référence un sujet membre typé (par exemple utilisateur interne ou contact externe), avec une contrainte d'unicité sur le groupe et le sujet. Elle porte son propre rôle, son statut d'adhésion, ses dates d'entrée/sortie et éventuellement son initiateur.

Un Contact externe ne reçoit pas implicitement un accès à l'application. Pour participer au chat ou recevoir des tâches dans une future expérience connectée, il faudra une invitation et une identité authentifiée/activée, sans transformer silencieusement le Contact en compte utilisateur.

Les utilisateurs internes appartiennent à un Workspace via une adhésion distincte. L'accès à un groupe est donc conditionné par l'appartenance au Workspace, l'adhésion au groupe et les permissions correspondantes.

## Frontières des modules

- **Groups** possède les groupes, leurs paramètres, les adhésions, les invitations et les règles de rôle.
- **Tasks** possède les tâches, les affectations, les transitions de statut, les échéances et les commentaires de tâche.
- **Discussions** possède les conversations, les participants, les messages, les pièces jointes de message et les marqueurs de lecture.
- **Documents** possède les métadonnées, le stockage, les versions et les autorisations des fichiers.
- **Calendar/Events** possède les événements et les participants.
- **Activity** projette les événements métier utiles; il ne devient pas la source de vérité des autres modules.
- **Dynamic Forms** peut personnaliser les champs descriptifs d'un Groupe ou d'une Tâche si le besoin le justifie, mais ne possède ni les adhésions, ni les permissions, ni les messages, ni les transitions métier.

Les modules communiquent par identifiants et contrats Application explicites. Éviter les dépendances circulaires et les accès directs aux tables d'un autre module.

## Modèle de données conceptuel

Les noms ci-dessous sont des concepts cibles, pas des tables à créer immédiatement :

- `Group` : identité, WorkspaceId, nom, description, état, dates.
- `GroupMembership` : GroupId, MemberType, MemberId, Role, Status, dates.
- `GroupInvitation` : cible, rôle proposé, jeton/invitation sécurisée, expiration et état.
- `Task` / `TaskAssignment` : tâche métier et affectations distinctes.
- `Conversation` / `ConversationParticipant` / `Message` : discussion et historique.
- `Document` / `DocumentLink` : fichier et relation explicite vers groupe, tâche ou conversation.
- `Event` / `EventParticipant` : calendrier et participants.
- `ActivityEntry` : projection d'événements utiles, avec auteur et date.

Les relations vers les objets métier doivent être typées et vérifiées. Ne pas utiliser un champ texte libre universel comme substitut à des relations métier sûres.

## Règles d'accès et d'isolation

- Chaque groupe appartient à un seul Workspace.
- Toute lecture, écriture, recherche, notification ou téléchargement doit vérifier le Workspace et l'autorisation sur la ressource.
- Une tâche, conversation, pièce jointe ou entrée d'activité ne doit jamais être accessible simplement parce que son identifiant est connu.
- Les rôles du groupe ne remplacent pas les permissions du Workspace : les deux niveaux sont évalués.
- Les suppressions et départs de membres doivent préserver l'historique métier selon une politique explicite; ne pas effacer les messages ou tâches historiques par cascade implicite.
- Le serveur devra refaire toutes les vérifications d'accès en mode connecté; les contrôles du client ne sont pas une frontière de sécurité.

## Chat : contraintes particulières

Le chat est un module à part entière, pas une colonne texte sur le Groupe. Il doit prévoir :
- messages persistés avec identifiants stables, auteur, conversation et horodatage ;
- ordre déterministe et pagination de l'historique ;
- édition/suppression avec politique d'audit explicite ;
- pièces jointes référencées par le module Documents ;
- accusés de lecture et notifications comme capacités séparées ;
- transport temps réel abstrait (le protocole et le fournisseur ne sont pas décidés à ce stade).

En mode local, l'historique doit rester consultable hors ligne. En mode connecté, une couche de synchronisation dédiée devra gérer l'envoi différé, les doublons, l'ordre, les conflits et les reprises. Ne pas concevoir le chat comme un simple flux temps réel sans persistance durable.

## Tâches : contraintes particulières

Les tâches restent des agrégats métier spécialisés, indépendants du moteur de formulaires. Une tâche possède son cycle de vie, son créateur, ses affectations, ses dates, ses commentaires et son historique. L'assignation doit référencer une identité membre autorisée, pas seulement un Contact arbitraire. Les tâches peuvent être liées à un Groupe, un Contact, un Projet ou un événement via des relations explicites.

## Stratégie offline et synchronisation

La première version collaborative locale peut utiliser SQLite et rester mono-appareil. Cela ne suffit pas à fournir du partage multi-utilisateur. Le partage réel nécessitera une API authentifiée, des identités, des permissions serveur et une synchronisation.

Avant cette étape, les objets destinés à être partagés doivent prévoir :
- identifiants stables ;
- WorkspaceId et relations contrôlées ;
- dates de création/modification et auteur quand pertinent ;
- suppression logique ou tombstones lorsque nécessaire ;
- version/concurrency token et identifiant d'opération pour l'idempotence ;
- stratégie de résolution des conflits adaptée au type d'objet.

Les messages de chat, les affectations de tâches et les modifications de membres n'ont pas nécessairement la même stratégie de conflit. Ne pas imposer une résolution universelle.

## Séquence de livraison

1. Stabiliser SQLite, migrations, Workspace et frontières Domain/Application/Infrastructure.
2. Introduire l'identité utilisateur et l'adhésion Workspace.
3. Livrer le noyau Groups : groupe, membres typés, rôles, invitations et tests d'accès.
4. Livrer Tasks comme module indépendant, avec liens aux groupes et contacts.
5. Livrer Documents et Calendar avec relations explicites.
6. Livrer Discussions persistées localement, puis notifications et transport temps réel.
7. Ajouter API et synchronisation multi-utilisateur après définition des règles de sécurité et de conflits.

La conception est documentée pour guider les fondations; aucune de ces fonctionnalités collaboratives n'est déclarée implémentée à ce stade.


---

<!-- Consolidated from docs/03-missions/04-dynamic-list-objects/TECHNICAL_DESIGN.md -->

# Objets Liste alimentés par une source — conception

## Objectif

Un objet Liste est un objet métier préconfiguré, construit sur un moteur générique. Le client choisit un objet compréhensible (par exemple « Historique agenda »), et non un mécanisme technique abstrait.

Le modèle Liste est un composant générique de premier niveau, réutilisable par plusieurs fonctionnalités. Il définit une collection d'objets-fiches, leur structure et leur présentation. Une liste peut être alimentée manuellement ou par une source de données.

Un objet Liste est associé à :
- une source de données ;
- des critères qui sélectionnent les occurrences ;
- un modèle de fiche, instancié une fois par occurrence correspondante ;
- un modèle d'affichage, qui définit les colonnes visibles dans la liste ;
- une liaison stable entre chaque fiche générée et son occurrence source.

Le moteur doit pouvoir accueillir d'autres sources que l'Agenda sans modifier le composant Liste.

## Distinction des modèles

### Réutilisation par les champs Liste déroulante

Le champ « Liste déroulante » ne doit pas devenir un mécanisme concurrent. Il pourra référencer un objet Liste comme catalogue d'options : chaque élément de la liste fournit une option, et la valeur sélectionnée conserve une référence stable à l'élément (plutôt qu'une simple copie du libellé). Le champ pourra aussi conserver son mode actuel à options statiques pour assurer la compatibilité des formulaires existants.

Ainsi, le même moteur de définition, de stockage, de lecture et de sélection des éléments est réutilisable :
- liste alimentée par une source : génère et affiche des fiches par occurrence ;
- liste statique : contient des éléments définis manuellement ;
- liste déroulante : présente les éléments d'une liste comme options sélectionnables.

La vue déroulante et la vue tabulaire sont deux présentations/consommateurs du même modèle de liste, pas deux structures de données différentes.

### Modèle métier proposé au client

Exemple : « Historique agenda ».

Il regroupe et préconfigure la source, les critères initiaux, le modèle de fiche et le modèle d'affichage. Son nom et sa description sont orientés métier.

### Modèle de fiche par occurrence

Il définit les champs disponibles dans la fiche détaillée créée pour chaque occurrence source. Il distingue :
- les champs alimentés par la source et synchronisés ;
- les champs personnalisables saisis dans UltimateManager et conservés lors des synchronisations.

### Modèle d'affichage de la liste

Il définit les colonnes affichées pour parcourir les fiches : champ lié, libellé, ordre, visibilité et éventuellement tri par défaut. Il ne doit pas être confondu avec la structure de la fiche détaillée.

## Premier modèle métier : Historique agenda

### Source et critères initiaux

- Source : Agenda.
- Contexte : contact auquel l'objet Liste est attaché.
- Critère initial : l'identifiant du contact de l'occurrence Agenda correspond à l'identifiant du contact porteur de la Liste.
- Les rendez-vous annulés sont exclus par défaut, mais ce critère doit être modifiable.
- Les rendez-vous passés et futurs sont inclus par défaut.

Le lien au contact est contextuel : il ne doit pas être codé en dur dans le fournisseur Agenda. Le critère doit être une configuration explicite du modèle métier.

### Modèle de fiche par défaut

| Champ | Origine | Règle |
|---|---|---|
| Client | Source Agenda / contact lié | Alimenté automatiquement, synchronisé |
| Date du rendez-vous | Agenda.StartAt | Alimenté automatiquement, synchronisé |
| Heure de début | Agenda.StartAt | Alimenté automatiquement, synchronisé |
| Heure de fin | Agenda.EndAt | Alimenté automatiquement, synchronisé |
| Objet | Agenda.Title | Alimenté automatiquement, synchronisé |
| Statut | Agenda.Status | Alimenté automatiquement, synchronisé |
| Lieu | Agenda.MeetingAddress / Location | Alimenté automatiquement, synchronisé |
| Compte rendu | Fiche personnalisée | Saisie libre, conservée |
| Commentaires | Fiche personnalisée | Saisie libre, conservée |
| Documents | Fiche personnalisée | Pièces jointes, conservées |
| URL | Fiche personnalisée | Saisie libre, conservée |

Les champs de source sont identifiés comme tels dans la définition. Une synchronisation ne doit jamais écraser les champs personnalisés. Les champs source peuvent être actualisés depuis l'occurrence Agenda.

### Modèle d'affichage de la liste par défaut

Colonnes visibles, dans cet ordre :
1. Client
2. Date
3. Heure
4. Objet
5. Statut

Le compte rendu, les commentaires, documents et URL restent disponibles dans la fiche détaillée, sans encombrer l'affichage initial. Le client pourra ensuite personnaliser les colonnes.

Tri initial : date du rendez-vous décroissante (les plus récents en premier). Le tri doit être modifiable.

## Identité, création et synchronisation des fiches

Chaque fiche générée conserve une référence stable à :
- l'espace de travail ;
- l'objet Liste installé ;
- la source de données ;
- l'identifiant de l'occurrence source.

Une contrainte d'unicité doit empêcher la création de plusieurs fiches pour la même occurrence dans le même objet Liste.

Comportement attendu :
- une occurrence qui satisfait les critères crée une fiche si elle n'existe pas ;
- une occurrence déjà liée met à jour les champs synchronisés de sa fiche ;
- une occurrence qui ne satisfait plus les critères ne doit pas provoquer une suppression silencieuse de la fiche enrichie : elle doit être marquée comme hors critères / inactive, avec une règle de visibilité explicite ;
- la suppression de l'occurrence source doit être traitée comme une perte de source, sans supprimer les notes et documents personnalisés ;
- une fiche enrichie ne doit jamais être recréée en doublon lors d'une nouvelle synchronisation.

Les règles de suppression, d'archivage et de visibilité devront être exposées dans la configuration du modèle métier, avec une politique sûre par défaut : conserver la fiche personnalisée et signaler que la source n'est plus disponible.

## Contrats génériques à prévoir

- IListDataSourceProvider : décrit une source et expose ses champs ainsi que la lecture des occurrences.
- ListDataSourceOccurrence : identifiant stable, type de source et valeurs typées de l'occurrence.
- ListObjectDefinition : configuration du modèle métier proposé au client.
- ListCriteriaDefinition : critères de sélection configurables, avec opérateurs validés selon le type de champ.
- ListOccurrenceRecordLink : lien unique entre une occurrence source et la fiche générée.
- ListRecordTemplate : référence au modèle dynamique utilisé pour construire chaque fiche.
- ListDisplayDefinition / ListDisplayColumn : colonnes, ordre, visibilité et tri.

Les fournisseurs de données ne doivent pas dépendre de l'interface MAUI. Le fournisseur Agenda adaptera les rendez-vous existants ; il ne dupliquera pas l'Agenda ni ne créera un second système de rendez-vous.

## Intégration à l'existant et précautions

Le projet possède déjà un moteur de fiches dynamiques (EntityTemplate, FieldDefinition, EntityRecord, FieldValue) et un Agenda autonome (Meeting). Le nouveau mécanisme doit réutiliser ces fondations quand elles conviennent. Le type Dropdown actuel doit rester rétrocompatible, puis évoluer pour pouvoir référencer une définition de Liste. Il ne faut pas assimiler l'objet Liste au type Dropdown : le premier est le modèle de données générique, le second est une présentation/interaction de sélection qui peut consommer ce modèle.

Avant toute migration, il faudra vérifier les modèles et usages de l'objet Liste mentionné dans l'interface existante. Ne pas remplacer ni supprimer une fonctionnalité existante sur la seule base du nom.

## Découpage d'implémentation recommandé

1. Introduire le modèle Liste générique (définition, fiche/élément, modèle de fiche, modèle d'affichage, source facultative, critères et liaisons), avec migration SQLite et isolation Workspace.
2. Préserver les listes déroulantes statiques existantes et permettre ensuite à un Dropdown de référencer une Liste comme catalogue d'options.
3. Définir les contrats génériques de source et implémenter Agenda comme premier fournisseur.
4. Fournir « Historique agenda » avec le modèle de fiche et les colonnes par défaut décrits ci-dessus.
5. Implémenter la synchronisation idempotente et les règles de conservation des données personnalisées.
6. Ajouter l'affichage et l'ouverture de la fiche générée depuis la liste.
7. Ajouter les tests de migration, isolation Workspace, unicité, synchronisation, sélection Dropdown et conservation des champs personnalisés.

## Hors périmètre de la première livraison

- Autres fournisseurs que l'Agenda.
- Envoi automatique de messages.
- Synchronisation bidirectionnelle des champs personnalisés.
- Suppression automatique des fiches enrichies.


## Implementation status (feature branch)

The first Agenda-backed implementation is now present on `feature/pre-playstore-hardening`:

- Workspace-scoped SQLite persistence for list definitions, saved list templates, and source-occurrence links.
- Stable source-to-record mapping and partial synchronization: only source-mapped fields are refreshed; user-entered fields are retained.
- Agenda provider with contact context, cancelled/past/future criteria, optional date bounds, and missing-source detection.
- On-demand default `Historique agenda` list, with one shared `ListItem` record template and one list instance per contact.
- Contact-detail entry point and history screen for configured columns, editable custom fields, report/comments/URL, and document attachment.
- Display editor: add/remove columns, reorder them, mark supported fields as required, edit the record template, and save/apply reusable list templates.
- Complete backup format version 4 includes list definitions, saved templates, and source links; version 3 validation remains supported.

Not yet implemented:
- Dropdown fields reference saved reusable list templates, not a single contact-specific list instance. Each client resolves its own Agenda-backed list instance from the shared template and stores the stable generated record ID as the selected value. Legacy inline static dropdown options remain supported.
- The generic List engine remains an internal mechanism; it is not exposed as a generic object in the contact field palette. The concrete "Historique agenda" object is shown directly on every client details page, with a recent-entry preview and access to the full history.
- A general-purpose visual criteria builder and source selector for providers beyond Agenda.
- Manual list-item creation and additional source providers are not yet implemented; the current end-to-end list source is Agenda.
- Restore/import of the new list data; the existing backup system still does not implement restore.
- Android emulator/device validation of the new flows.




## Contrat UX — actions structurelles contextuelles

Les vues exposent les actions structurelles via des menus contextuels et ne dépendent pas d'un état global IsStructureEditing. La couche de présentation demande au moteur une opération explicite (move/copy/delete/insert) en transmettant les IDs stables et la destination. Le moteur valide les compatibilités, l'appartenance au Workspace, les éléments protégés et l'ordre cible ; la persistance doit être atomique. Undo/Redo s'applique aux opérations validées et ne crée pas d'entrée lors d'un échec.

Le contrat de déplacement comprend une destination (page/zone), un ancrage stable facultatif et une position relative (before/after/end). Les destinations sont filtrées par type d'élément. Le copier-coller crée de nouveaux IDs pour les nouvelles instances et préserve les références métier requises.

Les vues Agenda réutilisent les mêmes composants de menu et services de structure que les Contacts. Les éléments système du rendez-vous sont protégés ; les opérations sur le modèle ne doivent pas altérer les valeurs historiques des rendez-vous existants.

Les couleurs de module sont des ressources sémantiques centralisées dans Resources/Styles/Colors.xaml. Les vues Agenda utilisent Agenda/AgendaSoft ; aucune vue ne doit coder en dur une couleur de module. Success/Warning/Danger/Information et Tag01..Tag10 sont des palettes séparées.

## Contrat du menu de structure

Le menu contextuel de page est le point d'entrée principal des créations : nouvelle page, nouveau bloc, champ autonome. Le menu contextuel d'un bloc expose l'ajout d'un champ enfant ainsi que déplacer/copier/sauvegarder comme modèle/supprimer selon les protections. Les menus de champs et d'objets exposent déplacer/copier/supprimer selon les règles de compatibilité et de protection. Ces actions sont des use cases explicites et ne doivent pas dépendre d'un booléen global IsStructureEditing. Les actions modifiant les valeurs métier restent séparées de la structure.
