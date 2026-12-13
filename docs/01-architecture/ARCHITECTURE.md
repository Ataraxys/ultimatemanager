# Architecture — UltimateManager

## Statut de migration

La séparation en projets est engagée, mais la migration des classes métier et des adaptateurs est progressive. Ne pas confondre l'existence des projets avec une séparation déjà achevée.

## État actuel de la migration (branche `refactor/architecture-foundation`)

- L'hôte MAUI .NET 10 reste le projet de composition et contient encore Views, ViewModels et plusieurs services historiques.
- MVVM avec CommunityToolkit.Mvvm ; la composition DI reste dans `MauiProgram.cs`.
- Domain contient les Value Objects persistés, `FieldType`, les agrégats `Client` et `Meeting`, sans dépendance SQLite/MAUI.
- Application contient les ports `IWorkspaceContext`, `IWorkspaceSettings`, `IAutomaticBackupService`, `IClientBackupSnapshotService`, `IClientService`, `IClientDetailsPersistenceService`, `IMapProvider`, `IDynamicFieldValueSerializer` et `IMeetingService`.
- Infrastructure contient le sérialiseur JSON, `ISqliteDatabase`, `SQLiteDatabaseCoordinator`, les lignes SQLite Workspace/Client, leurs mappings, `LocalWorkspaceContext`, `SqliteClientService`, `SqliteClientDetailsPersistenceService`, `MeetingRow`, `MeetingMapper` et `SqliteMeetingService`.
- L'adaptateur MAUI `PreferencesWorkspaceSettings` encapsule Preferences ; le chemin SQLite est fourni au coordinateur depuis la composition MAUI.
- La persistance des contacts utilise maintenant `Client` (Domain) et `ClientRow` (Infrastructure), reliés par `ClientMapper`. Le schéma SQLite existant `Clients` et les propriétés sérialisées sont conservés.
- Les références de projets respectent le sens Domain <- Application <- Infrastructure ; l'hôte MAUI référence les trois pour composer les adaptateurs.
- Le port et l'adaptateur SQLite de l'agenda sont maintenant dans Application/Infrastructure ; la sauvegarde complète et le moteur de formulaires dynamiques restent encore dans l'hôte historique.
- Le moteur dynamique est en cours d'extraction : les contrats `IDynamicFormQueries` / `IDynamicFormCommands`, les DTOs Application et les adaptateurs SQLite Infrastructure existent. Plusieurs ViewModels ont été migrés vers ces ports. `ClientDynamicRecordViewModel` conserve encore une dépendance/fallback vers `IDynamicFormService`; le harness SQLite est actuellement bloqué à la compilation par des appels de constructeurs de ViewModels non adaptés. La séparation n'est donc pas achevée.
- Les projets sont donc réellement utilisés, mais l'architecture n'est pas encore achevée : les modèles SQLite de formulaires/rendez-vous et plusieurs services restent à extraire.

## Ordre de migration restant

1. **Formulaires dynamiques** : terminer la migration des ViewModels et du harness vers les ports/DTOs Application ; isoler les derniers chemins legacy et supprimer l'enregistrement/service historique seulement après inventaire des consommateurs et CI verte.
2. **Agenda** : extraction du modèle, du port et de l'adaptateur SQLite réalisée ; reste à séparer les libellés de présentation et à tester les migrations de schéma des rappels sur une base historique.
3. **Sauvegardes** : isoler le format d'archive et les snapshots de la sélection de fichiers, du partage Android et des chemins MAUI.
4. **Présentation** : extraire Views/ViewModels dans un projet Presentation ; remplacer les résolutions `App.Services` par l'injection constructeur et garder l'hôte MAUI comme composition root.
5. **Production** : tests de cycle de vie, annulation et concurrence, profilage mémoire sur appareil, mesure des temps de chargement, tests de restauration et essais Android réels.

Ne pas créer de couche API distante ni de projet Sync tant que les besoins de synchronisation multi-appareils ne sont pas définis. Garder l'architecture locale simple et testable.

## Projets créés

- `src/UltimateManager.Domain` : domaine pur, sans dépendance technique.
- `src/UltimateManager.Application` : cas d'utilisation et ports, dépend de Domain.
- `src/UltimateManager.Infrastructure` : adaptateurs techniques, dépend de Application et Domain.
- `UltimateManager.csproj` : hôte MAUI temporaire (App + Presentation), référence les trois projets.

## Architecture cible détaillée

Voir [ARCHITECTURE_TARGET.md](ARCHITECTURE_TARGET.md), qui fixe les règles de dépendance, la stratégie local-first / API distante et l'ordre de migration.

## Règles non négociables

- Domain ne dépend ni de MAUI, ni de SQLite, ni de HTTP.
- Application dépend de Domain et définit les ports nécessaires aux cas d'utilisation.
- Infrastructure implémente ces ports ; elle ne contient pas les règles métier.
- Presentation dépend d'Application et ne connaît aucun fournisseur de persistance.
- L'hôte MAUI compose les implémentations par injection de dépendances.
- Aucun ViewModel ne choisit un fournisseur de base ou n'accède à SQLite.
- Pas de service locator `App.Services`.
- Les objets métier standards restent spécialisés ; le moteur dynamique est réservé aux structures configurables.
- Toute migration de données doit être rétrocompatible, testée sur copie et réversible autant que possible.

## Références

- [Architecture cible](ARCHITECTURE_TARGET.md)
- [Modèle de domaine](DOMAIN_MODEL.md)
- [Conception SQLite](DATABASE_DESIGN.md)
- [Décisions](DECISIONS.md)
- [Mission 1 — Sécurisation SQLite](../03-missions/01-sqlite-security/PLAN.md)


## Formulaires dynamiques — état de la prochaine extraction

Le retrait de la règle « obligatoire » est appliqué dans l'interface et dans le parcours de validation : les champs dynamiques ne bloquent plus l'enregistrement parce qu'ils sont vides. Les propriétés SQLite historiques `IsRequired` sont conservées provisoirement pour lire les anciennes bases et archives ; elles ne sont plus exposées aux utilisateurs ni utilisées comme règle de validation. Leur retrait physique nécessitera une migration de schéma/format dédiée, pas une suppression opportuniste de colonne.

L'extraction du moteur n'est pas encore considérée comme achevée. `SqliteDynamicFormService` (environ 1 878 lignes) reste dans l'hôte MAUI et les modèles sous `Models/DynamicForms` mélangent encore lignes persistées et modèles composites utilisés par l'interface. Il ne faut pas simplement déplacer ce fichier dans Infrastructure : son contrat actuel expose ces types et ferait remonter les détails de persistance vers les ViewModels.

La migration doit d'abord introduire des contrats/DTOs indépendants dans Application, puis des lignes SQLite et mappings dans Infrastructure, et enfin migrer l'adaptateur par cas d'utilisation. La compatibilité des tables `EntityTemplates`, `BlockDefinitions`, `FieldDefinitions`, `BlockTemplates`, `BlockTemplateFields`, `EntityRecords`, `BlockInstances` et `FieldValues` ainsi que des archives JSON/ZIP doit être testée avant de retirer les anciens modèles.
