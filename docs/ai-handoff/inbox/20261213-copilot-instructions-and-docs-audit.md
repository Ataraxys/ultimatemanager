# Rapport — audit des consignes Copilot et de la documentation

Date : 13/12/2026  
Branche : `refactor/architecture-foundation`  
HEAD de base avant ce rapport : `48469aa1209f42dc496005ad579f4d3cc088bfdd`

## Statut
PARTIAL — consignes et documentation réconciliées ; aucune modification de code applicatif et aucun test de build exécuté (modifications documentaires uniquement).

## Objectif
Rendre les consignes persistantes Copilot/agents cohérentes avec la trajectoire actuelle d'UltimateManager, la préparation au backend, la priorité d'isolation avant Groupes et les règles de livraison.

## Constats corrigés
- Le protocole de handoff contenait des autorisations historiques pour une autre branche et la PR #5 ; l'état de session a été remplacé par le contexte actif.
- Les documents marquaient comme définitivement validée la coexistence de groupes locaux SQLite et de groupes partagés backend. Le backend pour les groupes collaboratifs est confirmé ; l'éventuel mode de groupes personnels locaux reste ouvert.
- Les instructions cartographiques confondaient la préférence cible OpenStreetMap avec le fournisseur réellement enregistré (Google).
- Les règles de tests ne ciblaient pas correctement le répertoire `Tests/SQLiteCoordinatorHarness`.
- Des documents décrivaient encore l'ajout de WorkspaceId aux contacts, alors que le modèle possède déjà ce champ ; la couverture complète de l'isolation reste à consolider.
- Le plan DynamicForms avait des étapes obsolètes et un décompte erroné du harness ; correction à 13 appels historiques (3 ClientEditViewModel, 10 ClientDetailsViewModel).
- L'ancien SESSION_STATE contenait une mission, une branche et des autorisations de merge périmées.

## Fichiers créés
- `.github/instructions/architecture.instructions.md`
- `.github/instructions/backend-readiness.instructions.md`
- `.github/instructions/agent-work.instructions.md`

## Fichiers modifiés
- `.github/copilot-instructions.md`
- `.github/instructions/domain.instructions.md`
- `.github/instructions/maui-ui.instructions.md`
- `.github/instructions/persistence.instructions.md`
- `.github/instructions/testing.instructions.md`
- Les six profils sous `.github/agents/`
- Les quatre prompts sous `.github/prompts/`
- `docs/ai-handoff/AGENT_PROTOCOL.md`
- `docs/ai-handoff/README.md`
- `docs/ai-handoff/AGENT_REPORT_TEMPLATE.txt`
- `docs/ai-handoff/SESSION_STATE.md`
- `docs/ai-handoff/AGENT_EVALUATION.md`
- `docs/ai-handoff/AGENT_INSTALLATION.md`
- `docs/01-architecture/ARCHITECTURE.md`
- `docs/01-architecture/ARCHITECTURE_TARGET.md`
- `docs/01-architecture/DATABASE_DESIGN.md`
- `docs/01-architecture/DECISIONS.md`
- `docs/02-roadmap/ARCHITECTURE-ISOLATION-PLAN.md`
- `docs/02-roadmap/IMPLEMENTATION_STATUS.md`
- `docs/02-roadmap/ROADMAP.md`

## Principes désormais écrits
- Contacts locaux SQLite sans backend requis ; futur Workspace partagé via API.
- Ports Application neutres ; adaptateurs SQLite/API distincts ; aucune sélection provider dans les ViewModels.
- Identités locales/distantes reliées explicitement.
- Backend obligatoire pour les groupes collaboratifs ; portée de groupes personnels locaux non arbitrée.
- Modèle conceptuel `Activity -> Groups -> GroupContactMembers`, sans GroupIds dans Contact et sans logique de groupes dans DynamicForms.
- Isolation architecturale avant Groupes.
- Branche active `refactor/architecture-foundation` ; pas de modification de `develop), pas de merge PR #9 sans autorisation.
- Rapport final copiable en conversation et rapport unique dans `docs/ai-handoff/inbox/`; opérations Git contrôlées par l'utilisateur.

## Validation
- Vérification par relecture des principaux fichiers modifiés et recherche de formulations obsolètes ciblées : PASS.
- Vérification des 13 appels de constructeurs et du dernier diagnostic CI connu : PASS documentaire.
- Build MAUI / Android : NOT RUN (aucun code applicatif modifié).
- Harness SQLite : NOT RUN (aucun code applicatif modifié ; le dernier état CI connu reste bloqué à la compilation).

## Risques et limites
- Les agents Copilot/Visual Studio doivent être rechargés après récupération de la branche ; les outils réellement actifs doivent être vérifiés dans Visual Studio.
- Les modifications sont sur la branche de travail distante via les commits effectués pendant cette mission ; aucun merge de PR #9 ni modification de `develop` n'a été effectué.
- Le travail de code sur le harness reste à faire ; ce rapport ne valide pas l'isolation DynamicForms.
