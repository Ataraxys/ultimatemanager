# Architecture cible — UltimateManager

## Décision

UltimateManager adopte une **Clean Architecture modulaire**, avec des principes d'architecture hexagonale (Ports & Adapters) et du Domain-Driven Design pragmatique.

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

## État réel de l'extraction

- Les projets Domain, Application et Infrastructure sont créés, référencés et utilisés par le build MAUI.
- Domain contient les Value Objects `TextValue`, `AddressValue`, `PhoneNumberValue`, `GeoPointValue`, `CommentValue`, `DocumentValue`, l'enum `FieldType` et les agrégats `Client` et `Meeting`.
- Application contient les ports workspace, sélection cartographique, sérialisation des valeurs dynamiques, opérations Client, agenda et sauvegarde de snapshot.
- Infrastructure contient le coordinateur SQLite, l'accès bas niveau, le workspace local, les lignes SQLite Client/Workspace/Meeting, les mappings Client/Meeting et les adaptateurs de sérialisation, de contacts et d'agenda.
- Le modèle SQLite Client a été séparé du domaine sans renommer la table `Clients` ni changer ses colonnes. Les sauvegardes JSON conservent les noms de propriétés historiques.
- Le port et l'adaptateur SQLite des rendez-vous ont été extraits. Les services dynamiques, les modèles SQLite de formulaires, la sauvegarde complète et plusieurs adaptateurs MAUI restent à extraire. La séparation n'est donc pas achevée.
- Aucune migration destructive ni modification du schéma utilisateur n'a été introduite par l'extraction Client. Les migrations existantes restent rétrocompatibles.

## Portée de données et sélection des fournisseurs

Les Contacts doivent fonctionner dans deux contextes sans changer les ViewModels ni les règles métier :

- **Workspace local** : les contacts sont détenus et persistés localement dans SQLite ; aucun compte ni backend n'est requis.
- **Workspace partagé** : les contacts sont des ressources du Workspace distant et le backend est la source de vérité. Le mobile peut utiliser SQLite comme cache/offline store et synchroniser selon les règles définies ; il ne se connecte jamais directement à la base serveur.

La sélection des adaptateurs s'effectue dans la composition DI à partir du contexte/type du Workspace. Application définit les ports et les cas d'utilisation ; Infrastructure fournit les adaptateurs SQLite et API. Un même contrat métier peut avoir plusieurs adaptateurs, mais les opérations qui nécessitent une autorité distante (droits, membres, ressources partagées) doivent être confirmées par le backend. Les identités locales et distantes sont reliées explicitement lors d'une publication/liaison, jamais par supposition sur un identifiant SQLite.

Les données locales et les données partagées ne sont pas automatiquement fusionnées. Une migration, publication ou conversion entre les deux portées est une action explicite avec stratégie de dédoublonnage et résolution d'identité.

## Choix technologique des bases

Le client MAUI conserve SQLite avec son adaptateur local. Le serveur distant, lorsqu'il sera construit, sera responsable de sa propre persistance. Si le backend est développé en .NET, Entity Framework Core et ses fournisseurs seront évalués à ce moment-là selon la base retenue, leur compatibilité de version, leur maintenance et leurs contraintes de déploiement. EF Core n'est pas ajouté au client MAUI dans cette étape.

## Responsabilités

### Domain
- Entités et agrégats métier spécialisés : Client/Contact, Workspace, Project, Task, Event, Document.
- Value Objects fortement typés : AddressValue, PhoneNumberValue, GeoPointValue, TextValue, DocumentValue, etc.
- Invariants et règles métier pures.
- Aucun attribut SQLite, type MAUI, accès fichier, HTTP, préférence ou configuration technique.

### Application
- Cas d'utilisation explicites, par exemple CreateClient, UpdateClient, GetWorkspaceClients, SaveDynamicRecord.
- Ports définis selon les besoins métier : IClientRepository, IWorkspaceRepository, IDynamicRecordRepository, IFileStorage, ICurrentExecutionContext, IUnitOfWork lorsque nécessaire.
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


## Modules métier à isoler

Les projets restent organisés en couches, mais le code est découpé par capacité métier à l'intérieur de chaque couche. Les groupes et activités constituent un module autonome, pas une extension du modèle Client ni du moteur de formulaires.

| Couche | Emplacement logique | Responsabilité |
|---|---|---|
| Domain | `Activities`, `Groups` | Agrégats, identité, invariants et règles d'appartenance |
| Application | `Activities`, `Groups` | Cas d'utilisation et contrats de lecture/écriture |
| Infrastructure | `Persistence/Entities`, `Mappers`, adaptateurs Groups/Activities | Adaptateurs SQLite pour groupes locaux et adaptateurs HTTP/API pour groupes partagés ; cache local et synchronisation des données distantes |
| Presentation | vues et ViewModels Groupes/Activités | Navigation, affichage et interactions uniquement ; aucune décision de stockage ou d'autorisation |

### Deux portées de groupes — décision validée

UltimateManager supporte deux catégories de groupes :

- **LocalGroup** : données détenues par l'installation/Workspace local, persistées dans SQLite, utilisables sans compte ni connexion. Les membres sont des contacts locaux du même Workspace local. Aucune publication ou synchronisation cloud implicite.
- **SharedGroup** : données détenues par un Workspace distant, persistées et gouvernées par le backend. Authentification et autorisation serveur obligatoires. Le mobile peut maintenir un cache SQLite pour la consultation hors ligne ; les mutations hors ligne, si elles sont autorisées par le produit, restent des commandes en attente et sont revalidées côté serveur avant confirmation.

Les deux portées peuvent partager les concepts métier et les règles communes, mais elles ne doivent pas être confondues dans la persistance ou l'autorité :
- les ports Application expriment des cas d'utilisation et distinguent explicitement la portée locale de la portée partagée, ou reçoivent un contexte de Workspace typé qui permet de choisir l'adaptateur sans logique conditionnelle dans les ViewModels ;
- l'adaptateur local utilise SQLite ; l'adaptateur distant communique avec l'API authentifiée. Ne jamais traiter HTTP comme une connexion de base de données ni exposer SQLite/HttpClient dans les contrats ;
- pour un SharedGroup, le backend est la source de vérité pour le groupe, ses membres, les rôles et les permissions. Le cache local n'est jamais une autorité de sécurité ;
- un contact local ne peut rejoindre un SharedGroup qu'après publication/création ou liaison explicite avec une identité de contact connue du backend. Conserver une correspondance stable LocalContactId ↔ RemoteContactId ; ne jamais envoyer un identifiant SQLite local en supposant qu'il identifie un contact distant ;
- les identifiants partagés sont stables et globaux (Guid ou identifiant opaque serveur), et chaque ressource/association est cloisonnée par Workspace ;
- convertir ou partager un groupe local vers un Workspace distant est une action explicite ultérieure, avec contrôle des doublons et correspondance des contacts. Aucun transfert automatique ;
- les activités suivent la même portée que leurs groupes : une activité locale ne devient pas distante par simple connexion, et une activité partagée est autoritaire côté backend.

Modèle métier conceptuel :
- une `Activity` appartient à un Workspace local ou distant ;
- un `Group` appartient à une Activity de la même portée et du même Workspace ;
- une association `GroupContactMembership` relie un Group à une identité de contact appropriée à cette portée ;
- un contact ne contient aucune collection de GroupIds et DynamicForms ne connaît pas les appartenances ;
- la cardinalité d'appartenance, l'unicité, l'archivage, la suppression, le déplacement entre activités et la suppression/désassociation de contacts restent à arbitrer avant le schéma.

Les contrats Application ne doivent pas exposer les lignes SQLite. Les opérations qui modifient une activité, un groupe et ses associations doivent être atomiques dans leur autorité de stockage (transaction locale ou transaction backend). Les règles de domaine communes restent partagées ; les permissions d'un SharedGroup sont toujours vérifiées côté serveur.
