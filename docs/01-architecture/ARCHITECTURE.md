# Architecture — UltimateManager

## Statut de migration

La séparation en projets est engagée, mais la migration des classes métier et des adaptateurs est progressive. Ne pas confondre l'existence des projets avec une séparation déjà achevée.

## État actuel de la migration (branche `refactor/architecture-foundation`)

- L'hôte MAUI .NET 10 reste le projet de composition et contient encore Views, ViewModels et plusieurs services historiques.
- MVVM avec CommunityToolkit.Mvvm ; la composition DI reste dans `MauiProgram.cs`.
- Domain contient les Value Objects persistés, `FieldType` et l'agrégat `Client`, sans dépendance SQLite/MAUI.
- Application contient les ports `IWorkspaceContext`, `IWorkspaceSettings`, `IAutomaticBackupService`, `IClientBackupSnapshotService`, `IClientService`, `IClientDetailsPersistenceService`, `IMapProvider` et `IDynamicFieldValueSerializer`.
- Infrastructure contient le sérialiseur JSON, `ISqliteDatabase`, `SQLiteDatabaseCoordinator`, les lignes SQLite Workspace/Client, leurs mappings, `LocalWorkspaceContext`, `SqliteClientService` et `SqliteClientDetailsPersistenceService`.
- L'adaptateur MAUI `PreferencesWorkspaceSettings` encapsule Preferences ; le chemin SQLite est fourni au coordinateur depuis la composition MAUI.
- La persistance des contacts utilise maintenant `Client` (Domain) et `ClientRow` (Infrastructure), reliés par `ClientMapper`. Le schéma SQLite existant `Clients` et les propriétés sérialisées sont conservés.
- Les références de projets respectent le sens Domain <- Application <- Infrastructure ; l'hôte MAUI référence les trois pour composer les adaptateurs.
- Les services de formulaires dynamiques, rendez-vous, sauvegarde complète, persistance atomique fiche/valeurs et plusieurs contrats restent encore dans l'hôte historique.
- Le moteur dynamique est toujours principalement regroupé dans `SqliteDynamicFormService` et manipule encore des modèles SQLite sous `Models/DynamicForms`. Sa séparation en contrats Application, DTOs et adaptateurs Infrastructure est le prochain chantier majeur.
- Les projets sont donc réellement utilisés, mais l'architecture n'est pas encore achevée : les modèles SQLite de formulaires/rendez-vous et plusieurs services restent à extraire.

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
