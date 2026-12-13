---
description: Auditer l'architecture réelle d'UltimateManager et produire des écarts vérifiables avec la cible.
---

Analyse le code réel avant toute conclusion. Lis d'abord `.github/copilot-instructions.md`, les instructions applicables, `docs/01-architecture/ARCHITECTURE.md`, `ARCHITECTURE_TARGET.md`, `DECISIONS.md`, `DOMAIN_MODEL.md` et le plan d'isolation courant.

Décris séparément :
1. l'existant vérifié avec chemins, types et appels ;
2. les problèmes avec preuve, risque et priorité ;
3. l'architecture cible et ce qui n'est pas encore implémenté ;
4. les décisions établies et les décisions ouvertes ;
5. les écarts/contradictions documentaires à corriger ;
6. les prochaines missions testables.

Prends en compte la séparation Domain/Application/Infrastructure/Presentation progressive, les ports neutres, les adaptateurs SQLite/API futurs, les identités locales/distantes, et l'indépendance Contacts/DynamicForms/Groupes. Le backend et la synchronisation ne doivent pas être présentés comme existants. La portée de groupes personnels locaux reste à arbitrer. Ne modifie aucun fichier sauf demande explicite.
