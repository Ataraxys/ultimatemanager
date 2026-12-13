---
applyTo: "**/Infrastructure/Persistence/**/*,**/Services/Sqlite*.cs,**/Services/*Backup*.cs,**/Services/*Workspace*.cs"
---

# Règles de persistance et de stockage

- Centraliser l'accès SQLite via `ISqliteDatabase` / `SQLiteDatabaseCoordinator` selon leur contrat actuel ; pas de connexion indépendante au même fichier sans justification.
- Les migrations doivent être centralisées et évoluer vers un mécanisme versionné ; ne pas prétendre qu'elles le sont déjà si le code ne le confirme pas.
- Exécuter les opérations multi-écritures devant être atomiques dans une transaction.
- Utiliser des Guid, des contrôles d'intégrité explicites et des index justifiés par les accès réels.
- Filtrer et valider chaque lecture/écriture par Workspace pour les ressources concernées.
- Stocker les valeurs personnalisées en `ValueJson` et leur configuration dans le champ réellement utilisé par le schéma (actuellement certaines configurations utilisent `OptionsJson` ; ne pas supposer que `ConfigJson` existe).
- Ne jamais supprimer des données existantes lors d'un changement de template sans migration explicite, sauvegarde vérifiable et stratégie de reprise.
- Distinguer transaction SQLite et opérations sur fichiers physiques ; une transaction SQL ne rend pas les deux atomiques.
- Les adaptateurs locaux et futurs adaptateurs API doivent implémenter des contrats Application neutres ; ne pas exposer SQLite/HTTP au Domain ou à l'UI.
- Toute migration doit être testée sur copie représentative, idempotente et rétrocompatible autant que possible.
