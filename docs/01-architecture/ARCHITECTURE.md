# Architecture — UltimateManager

## Statut de migration

La migration vers une Clean Architecture modulaire est engagée mais non achevée. Cette branche constitue une tranche de stabilisation de l’application locale avant l’introduction des groupes et de la collaboration.

## Architecture réellement présente

L’hôte MAUI `UltimateManager.csproj` contient encore les Views, ViewModels, modèles métier/persistance et une grande partie des services. La composition des dépendances reste dans `MauiProgram.cs`.

Les projets suivants sont présents dans la solution :

- `src/UltimateManager.Domain` : contient actuellement les Value Objects extraits.
- `src/UltimateManager.Application` : projet créé et référencé à Domain, sans cas d’utilisation/ports métier migrés à ce stade.
- `src/UltimateManager.Infrastructure` : projet créé et référencé à Domain/Application, sans adaptateur SQLite migré à ce stade.
- `UltimateManager.csproj` : hôte MAUI temporaire (composition + présentation).

Il ne faut pas confondre les frontières de projets déjà créées avec une migration effective des responsabilités.

## Responsabilités déjà isolées dans le projet MAUI

Le moteur de formulaires dynamiques n’est plus concentré dans une seule classe :

- `SqliteDynamicFormInitializer` : schéma et initialisation génériques du moteur.
- `SqliteDynamicFormService` : façade des opérations génériques.
- `SqliteDynamicFormStructureService` : mutations des blocs et champs.
- `SqliteDynamicFormRecordService` : opérations sur les records et valeurs.
- `SqliteTemplateReader` : lecture et assemblage des définitions.
- `SqliteClientDynamicFormInitializer` : bootstrap et migration des données spécifiques Contacts.
- `SqliteClientDynamicFormOperations` : orchestration des fiches et templates Contacts.
- `SqliteClientDynamicFormService` : façade spécialisée consommée par les ViewModels Contacts.

Les services extraits partagent le même `ISqliteDatabase`, le même contexte Workspace et le coordinateur. Ils ne doivent pas ouvrir leurs propres connexions.

La propriété des templates est désormais générique (`OwnerEntityId`, `OwnerEntityType`). Une migration de compatibilité copie les anciennes valeurs `OwnerClientId` vers la nouvelle référence sans supprimer immédiatement l’ancienne colonne. Un test dédié couvre cette migration et son idempotence.

## Règles de dépendance cible

- Domain ne dépend ni de MAUI, ni de SQLite, ni de HTTP.
- Application dépend de Domain et définit des ports métier étroits.
- Infrastructure implémente les ports et confine les détails SQLite/fichiers/HTTP.
- Presentation dépend d’Application et ne connaît pas les implémentations de persistance.
- L’hôte App compose les adaptateurs par injection de dépendances.
- Les modules Contacts, Groups, Agenda et futurs modules ne doivent pas dépendre directement les uns des autres.
- Le moteur dynamique fournit des mécanismes génériques ; il ne porte pas les règles métier des modules.

## Principes de conception

- Local-first : SQLite reste la source opérationnelle locale et l’application doit fonctionner hors ligne.
- Workspace : toutes les lectures et écritures d’une entité Workspace-scoped sont filtrées par le contexte actif.
- Transactions : une opération multi-table atomique doit posséder sa transaction au bon niveau.
- Compatibilité : une migration de schéma doit être testée depuis une base historique représentative, être idempotente et préserver les données.
- Métier : les objets standards (Contact, Meeting, Task, Project, Document) restent spécialisés. Le moteur dynamique est réservé aux types réellement configurables.
- Synchronisation : aucune dépendance à une base distante directement depuis le mobile ; le futur mode connecté passera par une API et une couche de synchronisation dédiée.

## Prochaines extractions

1. Introduire un gestionnaire central de migrations versionnées (remplacer progressivement les `ALTER TABLE` ad hoc).
2. Extraire les modèles de persistance SQLite et le coordinateur dans Infrastructure.Local.
3. Définir les ports Application par cas d’utilisation, sans exposer de types SQLite.
4. Migrer les ViewModels vers des cas d’utilisation Application.
5. Extraire Presentation et l’hôte App lorsque les dépendances sont prêtes.
6. Ajouter les tests d’intégration et les builds MAUI automatisés.

## Références

- [Architecture cible](ARCHITECTURE_TARGET.md)
- [État d’implémentation](../02-roadmap/IMPLEMENTATION_STATUS.md)
- [Modèle de domaine](DOMAIN_MODEL.md)
- [Conception SQLite](DATABASE_DESIGN.md)
- [Décisions](DECISIONS.md)
