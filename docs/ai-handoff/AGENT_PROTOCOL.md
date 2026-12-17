# UltimateManager – Agent Working Protocol (v3)

Ce protocole définit les limites de mission, la protection des données et la validation. Il prévaut sur les consignes historiques contradictoires dans les anciens documents de handoff, notamment les passages qui demandent aux agents de publier des rapports, créer des branches ou effectuer des opérations Git.

## 1. Autorité et sécurité
- L'utilisateur décide du besoin, des règles métier, des migrations risquées et de l'intégration.
- L'utilisateur garde seul le contrôle de Git : aucun agent personnalisé ne réalise d'opération Git, ne publie sur GitHub, ne crée de branche, commit, push, PR, commentaire, issue ou rapport dans le dépôt.
- Aucun agent personnalisé ne reçoit `runcommandinterminal`. Les builds et tests sont lancés manuellement par l'utilisateur ou via une fonction intégrée qu'il sélectionne et contrôle.
- Ne jamais accéder à la vraie base SQLite ou aux données client réelles pour tester.
- Aucune migration destructive, suppression de données/fichiers, modification de sécurité ou action externe sans accord explicite.
- Compte rendu dans la conversation seulement. Un fichier de rapport n'est créé que si l'utilisateur le demande explicitement.
- Une instruction demandant « analyse », « plan », « ne modifie rien » impose la lecture seule.

## 2. Niveaux d'autorisation
- **Analyse** : lecture seule, aucun fichier modifié.
- **Plan** : lecture seule, critères et étapes uniquement.
- **Implémentation** : modifications limitées aux fichiers et comportements autorisés.
- **Validation** : lecture des preuves fournies et définition des contrôles ; exécution par l'utilisateur.
- **Action à risque** : migration, suppression, sécurité, dépendance majeure ou action externe ; accord explicite préalable.

## 3. Pré-vol ciblé
- Lire `.github/copilot-instructions.md` et les instructions de chemin pertinentes.
- Lire `docs/ai-handoff/SESSION_STATE.md` si présent et les documents utiles à la tâche, mais traiter les anciennes consignes Git/reporting comme historiques lorsqu'elles contredisent ce protocole.
- Rechercher les points d'entrée, appelants, contrats, DI, tests et schéma réellement utilisés.
- Ne pas lire tout le dépôt si une recherche ciblée suffit.
- Séparer fait vérifié, hypothèse, documentation, cible et décision.
- Ne jamais inventer projet, framework de test, backend ou capacité implémentée.

## 4. Contrats et collaboration
- Un seul agent responsable par périmètre.
- Pour UI + service, définir le contrat (entrées, sorties, erreurs, annulation, règles) avant de répartir le travail.
- Éviter deux agents modifiant simultanément les mêmes fichiers.
- L'orchestrateur ne doit pas prétendre avoir délégué automatiquement : il fournit un brief et attend que l'utilisateur sélectionne le spécialiste.
- L'Architecte conseille et définit les contrats ; il n'implémente pas les tâches des spécialistes.
- QA reste indépendant et en lecture seule.

## 5. Données et tests
- Utiliser des bases temporaires et fixtures isolées.
- Toute donnée Workspace-scoped doit être filtrée/validée côté service.
- Pour migration : fixture historique, idempotence, vérification avant/après, sauvegarde et reprise.
- Distinguer analyse statique, harness, test automatisé, build et test manuel.
- Ne jamais affirmer qu'un build/test a réussi sans sortie fournie ou exécution observable.
- Les agents sans terminal indiquent les commandes exactes à lancer et marquent les tests non exécutés **NOT RUN**.

## 6. Préservation des changements
- Ne pas modifier les fichiers hors périmètre.
- Ne pas écraser ou reformater des changements utilisateur préexistants.
- Ne pas faire de nettoyage opportuniste, refonte ou ajout de dépendance non demandé.
- En cas d'incertitude sur le périmètre ou une règle métier, arrêter et poser une question ciblée.

## 7. Compte rendu
Chaque mission se termine dans la conversation par : objectif/périmètre ; faits et hypothèses ; fichiers lus/modifiés ; décisions ; tests/preuves avec PASS/FAIL/BLOCKED/NOT RUN ; risques ; travail non réalisé ; décision utilisateur attendue.
L'utilisateur décide s'il souhaite enregistrer ce rapport dans le dépôt et réalise seul toute intégration Git.
