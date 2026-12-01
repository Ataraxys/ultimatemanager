# Architecture — UltimateManager

## Statut de migration

La séparation en projets est engagée, mais la migration des classes métier et des adaptateurs est progressive. Ne pas confondre l'existence des projets avec une séparation déjà achevée.

## Existant vérifié sur la branche de départ

- Un hôte .NET MAUI .NET 10 dans `UltimateManager.csproj`, contenant encore Views, ViewModels, modèles et services.
- MVVM avec CommunityToolkit.Mvvm et composition DI dans `MauiProgram.cs`.
- `SQLiteDatabaseCoordinator` centralise l'accès à la connexion SQLite locale et le verrouillage.
- `Client` porte déjà un `WorkspaceId`; plusieurs services filtrent par Workspace.
- Les modèles de tables SQLite et certains modèles métier restent mélangés dans `Models/`.
- Les interfaces et implémentations de services sont encore principalement dans le projet MAUI.
- Le moteur dynamique reste principalement regroupé dans `SqliteDynamicFormService`.
- Les projets Domain, Application et Infrastructure viennent d'être créés ; leur extraction de code est à réaliser.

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
