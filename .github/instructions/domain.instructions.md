---
applyTo: "**/Models/**/*.cs,src/UltimateManager.Domain/**/*.cs,src/UltimateManager.Application/**/*.cs"
---

# Règles Domain et Application

- Domain contient les entités, agrégats, Value Objects et invariants purs ; aucune dépendance MAUI, SQLite, HTTP, fichier ou fournisseur technique.
- Application dépend de Domain et porte cas d'utilisation, ports et DTOs neutres ; aucune API SQLite, DbContext, HttpClient, ligne de persistance ou type de View dans ses contrats.
- Garder les objets métier standards spécialisés ; réserver DynamicForms aux structures réellement configurables.
- Isoler les données par Workspace et vérifier les droits côté service/serveur selon la portée.
- Les identifiants locaux et distants sont distincts jusqu'à une liaison explicite.
- Ne pas introduire de dépendance directe vers une View, SQLite ou un fournisseur cartographique.
- Préserver la compatibilité des données et formats existants lors d'une évolution.
- Voir `architecture.instructions.md` et `backend-readiness.instructions.md` pour les frontières et la préparation au backend.
