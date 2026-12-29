---
applyTo: "**/Infrastructure/Persistence/**/*,**/Services/Sqlite*.cs,**/Services/*Backup*.cs,**/Services/*Workspace*.cs"
---

## Identité et persistance des champs/blocs dynamiques
- Les relations et références utilisent exclusivement les IDs stables des blocs et champs (Guid), jamais les noms/libellés.
- Les noms/libellés sont des métadonnées de présentation facultatives. Persister fidèlement les chaînes vides et les doublons ; ne pas valider leur non-vacuité et ne pas les remplacer par un fallback générique.
- Les valeurs personnelles sont associées par FieldId. Les opérations de sauvegarde, réorganisation, duplication, application de template, export/import et restauration ne doivent jamais rechercher ou relier un champ par son libellé.
- Ajouter des tests round-trip vérifiant IDs distincts, labels vides/dupliqués, relations par ID et conservation des valeurs indépendamment du libellé.

# Règles de persistance

- Centraliser la connexion SQLite et les migrations versionnées.
- Exécuter les opérations multi-écritures dans une transaction.
- Utiliser des clés `Guid`, des clés étrangères ou des contrôles d’intégrité explicites et des index adaptés.
- Filtrer chaque lecture et écriture par Workspace lorsque l’entité est Workspace-scoped.
- Stocker les valeurs personnalisées en `ValueJson` et leur configuration en `ConfigJson`; ne pas stocker une fiche entière dans un JSON unique.
- Ne jamais supprimer des données existantes lors d’un changement de template sans migration explicite et sauvegarde vérifiable.
- Rendre les sauvegardes versionnées, restaurables et non destructives pour les autres Workspaces.
