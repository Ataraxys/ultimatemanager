---
description: Réviser un changement UltimateManager sous l'angle architecture, persistance, UX et régressions.
---

Lis les consignes globales et les documents de référence à jour. Examine le diff complet lorsqu'il est disponible et suis les appels/contrats concernés.

Vérifie :
- respect des couches et dépendances ; Application sans détails SQLite/HTTP ;
- sélection des adaptateurs hors des ViewModels ;
- isolation Workspace et sécurité des ressources partagées ;
- conservation des données, identifiants, transactions, migrations et sauvegardes ;
- séparation contenu/structure des fiches ;
- indépendance Contacts, DynamicForms et Groupes ;
- tests et critères d'acceptation, avec preuves réelles ;
- cohérence documentaire, sans présenter une cible comme déjà implémentée ;
- respect de la branche et du périmètre autorisés.

Classe les observations par priorité et certitude. Distingue PASS / FAIL / BLOCKED / NOT RUN. Ne corrige pas le code par défaut.
