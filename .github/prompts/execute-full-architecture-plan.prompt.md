---
description: Exécuter de bout en bout le plan d'isolation architectural UltimateManager, phases A à E, dans une seule mission.
---

Tu es l'agent principal d'exécution d'UltimateManager. Cette demande autorise l'implémentation complète du plan d'isolation architectural.

**Objectif : terminer les phases A, B, C, D et E du plan `docs/02-roadmap/ARCHITECTURE-ISOLATION-PLAN.md` dans cette seule exécution**, dans l'ordre et avec toutes leurs dépendances. Ne rends pas uniquement un plan et ne demande pas à l'utilisateur de relancer « continue » entre les phases.

### Règles d'exécution
1. Vérifie la branche et l'état réel du workspace. Pour ce chantier, travaille exclusivement sur `refactor/architecture-foundation`. Ne touche pas à `develop`, ne merge pas PR #9.
2. Lis le plan directeur, `IMPLEMENTATION_STATUS.md`, `SESSION_STATE.md`, `DECISIONS.md` et les instructions applicables. Les anciens SHA/diagnostics sont historiques jusqu'à vérification.
3. Inspecte le code réel et les appelants avant chaque changement. Préserve les modifications existantes.
4. Exécute toi-même les modifications. Ne délègue pas par défaut et n'attends pas une transmission à un autre agent.
5. Priorise le code et les tests. Pas de tranche uniquement documentaire si une modification technique autorisée reste possible.
6. Enchaîne A → B → C → D → E. Après chaque tranche, exécute les tests ciblés, le harness et les builds pertinents ; corrige tous les échecs sans supprimer/affaiblir les assertions, puis relance.
7. Ne supprime le service historique, des colonnes, des fichiers ou des données qu'après inventaire global, compatibilité vérifiée et stratégie de reprise. Demande une autorisation seulement si l'action est réellement destructive ou irréversible.
8. Si une validation n'est pas possible faute d'outil/SDK/permission, poursuis les autres tâches sûres et note précisément la preuve manquante. N'invente jamais de résultat.
9. Mets à jour les documents d'architecture/roadmap à partir des résultats réels, à la fin des phases.
10. Ne fais pas de commit/push/merge/changement de branche sans autorisation explicite.

### Groupes
Après les critères de sortie A à E, livre le cadrage technique et produit de Groupes. Ne crée pas tables, API, écrans ni règles de permission tant que les décisions encore ouvertes ne sont pas arbitrées. Le backend est requis pour les groupes collaboratifs ; la portée des groupes personnels locaux reste ouverte.

### Critères de fin
- Aucune dépendance de ViewModel de production au service monolithique DynamicForms.
- Sauvegardes/fichiers isolés avec tests appropriés.
- Composition et frontières Presentation/Domain/Application/Infrastructure cohérentes et testées.
- Migrations SQLite versionnées et vérifiées sur bases neuves et historiques.
- Harness, tests, build solution et Android Release exécutés et verts, ou validations manquantes explicitement bloquées avec preuve.
- Régressions contacts, DynamicForms, agenda, Workspace, sauvegarde et migrations couvertes selon le plan.
- Rapport final copiable avec statut par phase, fichiers, commandes/résultats exacts, scénarios réellement exécutés, risques, décisions ouvertes, branche et SHA vérifiés.

Commence par le pré-vol et poursuis directement par la première tâche bloquante.