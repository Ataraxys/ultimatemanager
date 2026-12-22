# Mission 2 — Isolation des données par Workspace

## Statut

**Socle implémenté et couvert par le harness ; audit exhaustif des chemins restants à poursuivre.**

L'ancien statut « planifiée — non démarrée » n'était plus exact. Le dépôt contient déjà des modèles, ports Application, adaptateurs Infrastructure et scénarios de régression qui appliquent l'isolation Workspace. Cette mission ne doit toutefois pas être déclarée entièrement terminée : tous les parcours de l'application et toutes les mutations ne sont pas encore prouvés par des tests d'intégration dédiés.

## Garanties actuellement présentes

- Le contexte actif est exposé par le port Application `IWorkspaceContext` et implémenté dans Infrastructure.
- Le contexte initialise ou retrouve un Workspace local et applique le catalogue global des migrations.
- Le repository Contact filtre les lectures et recherches par `WorkspaceId`, impose le Workspace actif à la création et refuse la modification d'un contact appartenant à un autre Workspace.
- Le repository Meeting filtre les lectures, vérifie le Workspace du rendez-vous existant et valide qu'un contact lié appartient au même Workspace.
- Les opérations de suppression et de détachement des rendez-vous sont limitées au Workspace actif.
- Les repositories de sauvegarde lisent les contacts, rendez-vous, modèles, fiches, blocs et valeurs du Workspace demandé.
- Les mutations de structure et de templates ont des garde-fous de propriété Workspace, avec des tests de non-régression.
- Les scénarios du harness couvrent notamment l'isolation Contact, la cascade de suppression, les références de template inter-Workspace, les snapshots de sauvegarde et les mutations de structure.

## Points restant à auditer avant clôture

- Vérifier chaque chemin de lecture, écriture, import, suppression, recherche et export encore présent dans les façades MAUI historiques.
- Vérifier les accès indirects aux données dynamiques : fiches, blocs, champs, valeurs et templates, y compris les opérations de clonage et de propagation.
- Vérifier les cas de changement ou de réinitialisation du Workspace sélectionné pendant la durée de vie des services singleton.
- Documenter et tester explicitement le rattachement des données historiques lors de la migration d'une base existante.
- Ajouter des tests d'intégration ciblés sur les adaptateurs et les parcours utilisateur qui ne sont pas couverts par le harness actuel.
- Confirmer qu'aucun export ou partage ne mélange les données de plusieurs Workspaces.

## Critères de sortie

La mission pourra être déclarée terminée lorsque tous les chemins de données identifiés auront une règle de propriété explicite, que les opérations refusent systématiquement les références inter-Workspace, et que les scénarios positifs/négatifs auront été exécutés sur le HEAD courant. Les résultats doivent distinguer PASS, FAIL et NOT TESTED.

## Références

- [Modèle de domaine](../../01-architecture/DOMAIN_MODEL.md)
- [Conception SQLite](../../01-architecture/DATABASE_DESIGN.md)
- [État d'implémentation](../../02-roadmap/IMPLEMENTATION_STATUS.md)
- [Roadmap](../../02-roadmap/ROADMAP.md)
