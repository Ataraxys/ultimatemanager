# État d’implémentation — UltimateManager

## Légende

- **Présent** : vérifié dans le code actuel.
- **Partiel** : mécanisme présent mais incomplet ou non conforme à la cible.
- **Planifié** : décrit dans la documentation, mais pas implémenté.
- **Bloqué** : nécessite une décision ou un prérequis non disponible.

## Présentation

| Fonction | État |
|---|---|
| Application .NET MAUI .NET 10 | Présent |
| MVVM avec CommunityToolkit.Mvvm | Présent |
| Navigation Shell | Présent |
| Injection DI dans MauiProgram | Présent |
| Projets Domain/Application/Infrastructure dans la solution | Présent (frontières créées) |
| Extraction effective des responsabilités vers Domain/Application/Infrastructure | Partiel |
| Projet Presentation séparé | Planifié |
| Composition dans un projet App dédié | Planifié |
| Résolution de services sans Service Locator dans toutes les pages | Partiel |
| Harness SQLite exécutable | Bloqué temporairement : le projet existe, mais la dernière CI échoue à la compilation sur les constructeurs ViewModels non adaptés |
| Suite de tests standard intégrée à la solution | Planifié |

## Domaine et contacts

| Fonction | État |
|---|---|
| Value Objects purs extraits dans Domain | Présent |
| Modèle Client séparé de son modèle de persistance | Planifié |
| Création, modification et suppression des clients | Présent |
| Import depuis les contacts de l’appareil | Présent |
| Champs personnalisés | Partiel |
| Relations entre contacts | Planifié |
| WorkspaceId sur Client | Présent |
| Contacts utilisables en Workspace local SQLite | Présent |
| Adaptateur Contacts backend pour Workspace partagé | Planifié |
| Liaison explicite identité Contact locale/distante | Planifié |
| Filtrage des clients par Workspace dans le service SQLite | Présent |
| Isolation Workspace couverte par tests de non-régression complets | Partiel |
| Validation métier centralisée dans Domain/Application | Planifié |

## Templates et objets dynamiques

| Fonction | État |
|---|---|
| Templates | Présent |
| Blocs et champs | Présent |
| Valeurs en JSON par champ | Présent |
| Configuration distincte en ConfigJson | Planifié; le code utilise principalement OptionsJson |
| Versionnement des structures | Planifié |
| Relations entre objets | Planifié |
| Vues configurables | Planifié |
| Création de types d’objets utilisateur | Partiel; EntityType est une chaîne libre |
| Conservation des valeurs lors d’un changement de structure | Partiel; mécanismes existants à formaliser et tester |

## Persistance

| Fonction | État |
|---|---|
| SQLite local | Présent |
| Identifiants Guid | Présent |
| Coordinateur SQLite centralisé | Présent |
| Chemin SQLite injectable par constructeur | Présent |
| Initialisation et migrations entièrement centralisées | Partiel |
| Sérialisation des accès/écritures via coordinateur | Présent |
| Migrations versionnées et journalisées | Planifié |
| Transactions multi-écritures | Partiel; plusieurs opérations critiques les utilisent |
| Clés étrangères explicites et contraintes d'intégrité | Planifié |
| Suppression logique | Planifié |
| Politique de conservation avant suppression | Partiel; principe documenté, application à généraliser |
| Métadonnées de synchronisation | Planifié |
| Sauvegarde JSON legacy | Présent |
| Sauvegarde ZIP complète | Présent |
| Restauration complète sûre et réversible | Partiel; restauration indisponible/protégée dans le parcours actuel |
| Adaptateur de persistance distante | Planifié |
| Mode local-only conservé | Présent |
| Mode connecté offline-first et synchronisation | Planifié |

## Tests et validation

| Fonction | État |
|---|---|
| Harness SQLite avec base temporaire | Présent |
| Tests unitaires via framework standard | Planifié |
| Tests d'intégration SQLite reproductibles | Bloqué temporairement : les scénarios existent, mais le dernier run n'a pas pu les exécuter car le harness ne compile pas |
| Tests de restauration | Partiel; couverture et restauration à finaliser |
| Tests d'isolation dynamique | Partiel |
| Tests d'isolation des contacts | Partiel |
| Validation des dépendances entre projets | Planifié |
| Builds MAUI automatisés après refactorisation | Planifié |

## Collaboration

| Fonction | État |
|---|---|
| Utilisateurs | Planifié |
| Membres de Workspace | Planifié |
| Groupes personnels locaux SQLite | Bloqué (portée locale ou exclusivement partagée à arbitrer) |
| Groupes collaboratifs backend | Planifié (backend requis, non implémenté) |
| Rôles et permissions | Planifié |
| API distante | Planifié |
| Adaptateurs local/distant sélectionnés par Workspace | Planifié |
| Synchronisation cloud | Planifié |

## Prochaines étapes prioritaires

1. Extraire les entités métier de `Models` vers Domain sans dépendance SQLite.
2. Définir les ports Application par cas d'utilisation et migrer progressivement les ViewModels.
3. Extraire les modèles de persistance, le coordinateur SQLite et les migrations vers un adaptateur local.
4. Mettre en place des tests de contrats et d'intégration pour les adaptateurs.
5. Séparer Presentation et l'hôte MAUI App.
6. Préparer l'API distante, l'identité, les permissions et la synchronisation.
7. Après stabilisation de l'isolation, arbitrer la portée des groupes personnels locaux ; concevoir le module collaboratif avec backend obligatoire, conformément à `docs/01-architecture/DECISIONS.md`.

Aucune fonctionnalité marquée Planifié ou Bloqué ne doit être présentée comme disponible.


## Contrôle CI — branche `refactor/architecture-foundation` (13/12/2026)

- HEAD documentaire contrôlé : `9835fd1c24a1913d36f8cda0dc471fae043fe540`.
- Workflow `49040106516` : **FAILURE**.
- Dernier run ayant compilé l'application : build Android **SUCCESS**.
- Harness : **FAILURE à la compilation**, avec appels de constructeurs obsolètes dans `Tests/SQLiteCoordinatorHarness/Program.cs` (3 appels ClientEditViewModel, 10 appels ClientDetailsViewModel).
- Les scénarios du harness n'ont pas été exécutés dans ce run. Les résultats précédents ne constituent donc pas une validation des changements récents.
- Priorité bloquante : adapter le harness aux ports `IDynamicFormQueries` / `IDynamicFormCommands` et à `IClientDetailsPersistenceService`, sans ajouter de dépendance historique dans les ViewModels de production.
- Aucun feu vert pour démarrer Groupes. `develop` n'a pas été modifiée et la PR #9 n'a pas été mergée.


## Alignement des décisions Groupes — 13/12/2026

Les formulations antérieures qui marquaient comme validée la coexistence de groupes locaux SQLite et de groupes partagés backend ont été corrigées. Le besoin d'un backend pour les groupes collaboratifs est confirmé ; l'existence d'un mode supplémentaire de groupes personnels locaux reste à arbitrer. Aucun des deux modes n'est encore implémenté.
