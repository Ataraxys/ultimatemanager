---
applyTo: "**/Infrastructure/Persistence/**/*,**/Services/Sqlite*.cs,**/Services/*Backup*.cs,**/Services/*Workspace*.cs"
---

## Libellés des champs dynamiques
- Le libellé appartient à la définition du champ (métadonnée de structure), pas à sa valeur utilisateur. Le conserver indépendamment dans la table/entité de définition réellement utilisée.
- Refuser la création et la mise à jour d'une définition avec un libellé nul, vide ou composé d'espaces ; la valeur initiale doit provenir d'un libellé de palette explicite ou d'un nom validé.
- Toute opération de sauvegarde, renommage, réorganisation, duplication, application de template, export/import et restauration doit conserver le libellé. Ne jamais remplacer un libellé valide par une valeur par défaut vide ou par une propriété de contenu.
- Préserver les anciens enregistrements incomplets sans migration destructive ; gérer leur fallback d'affichage séparément et corriger seulement via une action explicite ou une migration documentée/testée.
- Ajouter des tests round-trip (écriture → lecture) et de non-régression pour les opérations qui touchent à la structure.

# Règles de persistance

- Centraliser la connexion SQLite et les migrations versionnées.
- Exécuter les opérations multi-écritures dans une transaction.
- Utiliser des clés `Guid`, des clés étrangères ou des contrôles d’intégrité explicites et des index adaptés.
- Filtrer chaque lecture et écriture par Workspace lorsque l’entité est Workspace-scoped.
- Stocker les valeurs personnalisées en `ValueJson` et leur configuration en `ConfigJson`; ne pas stocker une fiche entière dans un JSON unique.
- Ne jamais supprimer des données existantes lors d’un changement de template sans migration explicite et sauvegarde vérifiable.
- Rendre les sauvegardes versionnées, restaurables et non destructives pour les autres Workspaces.
