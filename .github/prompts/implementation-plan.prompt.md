---
description: Préparer un plan d'implémentation incrémental et vérifiable pour une mission UltimateManager.
---

À partir de la demande, des documents actuels et du code réel, prépare un plan ordonné :
- objectif et critères d'acceptation ;
- prérequis, dépendances et risques ;
- fichiers/symboles concernés et appelants à inventorier ;
- une action principale par étape ;
- stratégie de migration sans perte et de compatibilité ;
- tests, builds et validations avec commandes exactes ;
- critères de fin et éléments explicitement hors périmètre.

Pour le chantier d'isolation, lire obligatoirement `docs/02-roadmap/ARCHITECTURE-ISOLATION-PLAN.md` et traiter `IMPLEMENTATION_STATUS.md` comme état à confronter à la CI/code. L'isolation doit être stabilisée avant Groupes. Ne jamais présenter le backend, les groupes ou la synchronisation comme implémentés. Respecter `DECISIONS.md` et les instructions ciblées. Ne pas modifier le code si l'utilisateur demande uniquement un plan.
