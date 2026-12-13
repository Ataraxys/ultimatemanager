---
description: Préparer un plan uniquement lorsque l'utilisateur demande explicitement une planification, sans remplacer une demande d'exécution.
---

Ce prompt est réservé aux demandes de planification en lecture seule. Si l'utilisateur demande d'implémenter, de continuer ou d'exécuter un plan, ne l'utilise pas pour produire une liste d'étapes : utilise l'agent principal `.github/agents/ultimatemanager-orchestrator.agent.md` et exécute le travail.

À partir de la demande, des documents actuels et du code réel, prépare un plan ordonné :
- objectif et critères d'acceptation ;
- prérequis, dépendances et risques ;
- fichiers/symboles concernés et appelants à inventorier ;
- une action principale par étape ;
- stratégie de migration sans perte et de compatibilité ;
- tests, builds et validations avec commandes exactes ;
- critères de fin et éléments explicitement hors périmètre.

Pour le chantier d'isolation, lire obligatoirement `docs/02-roadmap/ARCHITECTURE-ISOLATION-PLAN.md` et confronter `IMPLEMENTATION_STATUS.md` à la CI et au code réel. L'isolation doit être stabilisée avant Groupes. Ne jamais présenter le backend, les groupes ou la synchronisation comme implémentés. Respecter `DECISIONS.md` et les instructions ciblées. Ne modifier aucun fichier lorsque l'utilisateur demande uniquement un plan.
