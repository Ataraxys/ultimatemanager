# UltimateManager — état de session courant

Dernière mise à jour : 13/12/2026

> Ce fichier remplace les anciennes autorisations de mission historiques. Les missions de novembre 2026 et leurs branches/PR ne sont plus des autorisations actives.

## Mission active — isolation architecturale avant Groupes

- Branche autorisée : `refactor/architecture-foundation`.
- HEAD connu avant cette mise à jour documentaire : `444e840a8f632ef64649b41d59cfe7a228442683`. Toujours vérifier le HEAD courant avant de commencer.
- PR #9 : https://github.com/Ataraxys/ultimatemanager/pull/9 — brouillon, ne pas merger sans autorisation explicite.
- `develop` ne doit pas être modifiée.
- Objectif : terminer l'isolation des services et ViewModels, stabiliser les contrats Application, les adaptateurs et le harness, puis seulement réévaluer l'entrée dans le module Groupes.
- Lire `docs/02-roadmap/ARCHITECTURE-ISOLATION-PLAN.md`, `IMPLEMENTATION_STATUS.md`, `docs/01-architecture/ARCHITECTURE_TARGET.md` et `DECISIONS.md` avant tout travail transversal.

## État de la migration DynamicForms

ViewModels déjà migrés vers les ports Application :
- `TemplatesViewModel` : `IDynamicFormQueries`, `IDynamicFormCommands`, sauvegarde.
- `TemplateEditorViewModel` : ports Application.
- `ClientsViewModel` : `IClientService`, dépendance DynamicForms inutilisée retirée.
- `ClientDetailsViewModel` : ports queries/commands.
- `ClientEditViewModel` : ports queries/commands.

Encore à traiter :
- `ClientDynamicRecordViewModel` reste fortement dépendant de `IDynamicFormService`, avec des ports Application optionnels et plusieurs chemins de fallback historiques.
- `MauiProgram.cs` conserve l'enregistrement legacy `IDynamicFormService -> SqliteDynamicFormService`.
- Le harness doit être adapté avant de retirer le dernier chemin historique.

## Blocage CI connu — harness SQLite

Dernier workflow diagnostiqué : `49040106516`.
- Build Android : SUCCESS.
- Job SQLite/dynamic forms regression harness : FAILURE à la compilation.
- Le harness n'a pas exécuté ses scénarios dans ce run.
- 13 instanciations de ViewModels dans `Tests/SQLiteCoordinatorHarness/Program.cs` utilisent les anciennes signatures : 3 appels `ClientEditViewModel` (lignes 766, 837, 1324) et 10 appels `ClientDetailsViewModel` (lignes 911, 972, 1079, 1130, 1225, 1257, 1367, 1450, 1483, 1511).
- Causes : paramètres Application requis désormais absents : `IDynamicFormQueries`, `IDynamicFormCommands` et/ou `IClientDetailsPersistenceService`.
- Ne pas corriger en réintroduisant un constructeur de compatibilité legacy dans les ViewModels de production.
- Stratégie : doubles Application fidèles pour les scénarios mémoire ; véritables `SqliteDynamicFormQueries` et `SqliteDynamicFormCommands` pour les scénarios SQLite avec le même coordinator et Workspace ; injecter explicitement `IClientDetailsPersistenceService`.
- Le détail du diagnostic a été consigné dans `ARCHITECTURE-ISOLATION-PLAN.md`.

## Prochaine séquence obligatoire

1. Lire les contrats complets `IDynamicFormQueries`, `IDynamicFormCommands`, DTOs et signatures des ViewModels.
2. Concevoir un adaptateur/doubles de test fidèles ; ne pas retourner des DTO vides pour satisfaire artificiellement les tests.
3. Adapter les 13 appels de constructeurs dans le harness en préservant les assertions métier.
4. Lancer CI et attendre les résultats ; ne pas déclarer les scénarios verts avant leur exécution.
5. Traiter les erreurs fonctionnelles éventuelles et documenter les preuves.
6. Migrer ensuite `ClientDynamicRecordViewModel` vers les ports Application obligatoires, supprimer les fallbacks legacy après inventaire global.
7. Supprimer l'enregistrement legacy dans DI uniquement quand plus aucun consommateur réel ne l'utilise.
8. Réviser l'architecture cible, l'état d'implémentation et les décisions après vérification du code.

## Architecture future et limites de décision

- Contacts : fonctionnement local SQLite sans backend requis ; un futur Workspace partagé pourra utiliser une API authentifiée.
- Domain/Application restent indépendants de SQLite et HTTP ; Infrastructure fournit des adaptateurs distincts.
- Les identités locales et distantes doivent être liées explicitement ; pas de supposition sur les IDs.
- Les groupes collaboratifs nécessiteront un backend comme autorité pour groupes, membres, rôles et permissions.
- La possibilité de groupes personnels locaux en plus des groupes partagés n'est pas arbitrée. Les documents qui affirment que les deux modes sont déjà une décision validée doivent être corrigés.
- Modèle conceptuel conservé : `Activity -> Groups -> GroupContactMembers`. Les contacts ne contiennent pas les GroupIds ; DynamicForms reste indépendant.
- Ne pas construire maintenant le backend, l'authentification, la synchronisation, les migrations de tables Groupes ou les règles détaillées.
- La préférence cartographique cible est OpenStreetMap, mais le code actuel enregistre `GoogleMapProvider`. Ne pas prétendre que le fournisseur a été basculé.

## Règles de collaboration

- Un responsable par périmètre ; pas de modifications concurrentes des mêmes fichiers.
- Une demande « continue » ou une mission d'implémentation explicite signifie poursuivre les tâches autorisées, pas refaire un plan à chaque tour.
- Tout prompt d'agent doit demander un rapport final copiable dans la conversation avec statut, périmètre, fichiers, décisions, tests/preuves, risques, blocages, branche/SHA vérifiés et prochaines étapes.
- Enregistrer une copie unique dans `docs/ai-handoff/inbox/` pour les missions qui le permettent ; aucun SHA ou push inventé.
- Les agents ne font pas d'opérations Git par défaut. L'utilisateur garde le contrôle des branches, commits, pushes et merges.
- Ne jamais modifier `develop`, merger PR #9 ou changer de branche sans autorisation explicite.
- Ne jamais utiliser la vraie base SQLite ni des données réelles pour les tests.
- Ne jamais annoncer une mission terminée sans tests verts et preuves suffisantes.
