# UltimateManager — état de session courant

Dernière mise à jour : 13/12/2026

> Ce fichier remplace les anciennes autorisations de mission historiques. Les missions de novembre 2026 et leurs branches/PR ne sont plus des autorisations actives.

## Mission active — isolation architecturale avant Groupes

- Branche autorisée : `refactor/architecture-foundation`.
- HEAD : ne pas figer un SHA dans ce document ; récupérer le HEAD réel de `refactor/architecture-foundation` au début de chaque mission.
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
- Le harness est adapté localement pour les signatures actuelles ; validation obligatoire avant de retirer le dernier chemin historique.

## Dernier blocage CI observé — harness SQLite (historique)

Dernier workflow diagnostiqué : `49040106516`.
- Build Android : SUCCESS.
- Job SQLite/dynamic forms regression harness : FAILURE à la compilation.
- Le harness n'a pas exécuté ses scénarios dans ce run.
- Au moment de ce run, 13 instanciations utilisaient les anciennes signatures : 3 `ClientEditViewModel` et 10 `ClientDetailsViewModel`.
- Causes : paramètres Application requis désormais absents : `IDynamicFormQueries`, `IDynamicFormCommands` et/ou `IClientDetailsPersistenceService`.
- Ne pas corriger en réintroduisant un constructeur de compatibilité legacy dans les ViewModels de production.
- Stratégie : doubles Application fidèles pour les scénarios mémoire ; véritables `SqliteDynamicFormQueries` et `SqliteDynamicFormCommands` pour les scénarios SQLite avec le même coordinator et Workspace ; injecter explicitement `IClientDetailsPersistenceService`.
- Le détail du diagnostic a été consigné dans `ARCHITECTURE-ISOLATION-PLAN.md`.

Depuis ce run historique, adaptation locale effectuée dans `Program.cs` : appels Application, doubles mémoire, adaptateurs SQLite partageant le coordinator/Workspace et injection de `IClientDetailsPersistenceService`. Un scénario 78 couvre maintenant `CreateClientWithDraftAsync` (succès, Workspace, remapping/valeur, visibilité inter-Workspace, rollback, rejet d'une répétition et annulation avant écriture). Ces changements n'ont pas été compilés ni exécutés ; aucun des scénarios n'est donc déclaré validé.

## Prochaine séquence obligatoire

1. Exécuter localement le harness modifié et traiter les erreurs sans réduire les assertions.
2. Relancer la CI sur le code actuel ; confirmer que les scénarios (maintenant 78) tournent réellement et que les builds concernés passent.
3. Seulement après preuve verte : migrer `ClientDynamicRecordViewModel` vers les ports Application obligatoires et supprimer les fallbacks legacy après inventaire global.
4. Supprimer l'enregistrement legacy en DI uniquement quand plus aucun consommateur de production ne l'utilise, puis vérifier les tests/builds.
5. Réviser architecture cible, état d'implémentation et décisions à partir du code et des résultats observés.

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
