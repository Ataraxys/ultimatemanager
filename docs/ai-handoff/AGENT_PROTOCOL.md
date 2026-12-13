# UltimateManager — Protocole de travail des agents

Version : 5 — 13/12/2026

Ce protocole définit les autorisations, l'exécution, la validation et la restitution. Il complète `.github/copilot-instructions.md`.

## 1. Autorité et modes de mission
- L'utilisateur décide des règles métier non spécifiées, des suppressions destructives, des dépendances majeures, des changements de sécurité et des intégrations externes.
- **Implémentation explicite** : l'agent modifie les fichiers nécessaires, exécute les validations disponibles, corrige les erreurs et poursuit jusqu'aux critères de sortie. Il ne rend pas uniquement un plan.
- **Plan / audit / revue en lecture seule** : aucune modification du code. Un plan demandé n'autorise pas l'implémentation.
- Une demande « continue » dans un chantier déjà autorisé signifie poursuivre les tâches restantes, pas reformuler le plan.
- Les agents ne testent jamais sur la vraie base SQLite ni sur des données client réelles. Utiliser des bases temporaires et fixtures.

## 2. Branche et Git
- Pour le chantier d'isolation : branche autorisée `refactor/architecture-foundation`.
- Ne jamais modifier `develop), merger PR #9 ou changer sa base sans autorisation explicite.
- Les modifications de fichiers dans le workspace sont autorisées par une mission d'implémentation.
- Commit, push, merge, rebase, reset, cherry-pick, force-push et changement de branche restent interdits sans autorisation explicite.
- Ne jamais prétendre qu'un changement est poussé/commité ou qu'un SHA est courant sans vérification observable.

## 3. Agent principal et équipe
- `.github/agents/ultimatemanager-orchestrator.agent.md` est le responsable technique et l'exécutant principal. Il porte aussi les arbitrages d'architecture.
- L'orchestrateur ne se limite pas à router ou préparer des briefs : il réalise le travail si l'implémentation est demandée.
- Équipe disponible : Data Services pour expertise persistance, MAUI pour expertise présentation, QA pour revue indépendante en lecture seule.
- Ne pas multiplier les agents ni attendre une délégation. L'orchestrateur reste responsable du résultat et exécute lui-même si une délégation réelle n'est pas disponible.
- Un seul responsable modifie un fichier donné à la fois. Éviter les modifications concurrentes.
- Les décisions produit ouvertes doivent être remontées uniquement lorsqu'elles bloquent réellement une règle ou un comportement.

## 4. Mode exécution intégrale
Quand l'utilisateur demande d'exécuter un plan complet :
1. Lire le plan directeur, l'état réel du code, les décisions, le handoff et les instructions applicables.
2. Préparer en interne l'ordre, les dépendances, les critères et les contrôles ; commencer immédiatement l'implémentation.
3. Enchaîner toutes les phases autorisées dans la même mission, sans demander « continue » entre elles.
4. Après chaque tranche technique, lancer les tests ciblés, corriger les échecs sans réduire les assertions, relancer et poursuivre.
5. Un échec ne termine pas toute la mission : isoler le problème et continuer les tâches indépendantes sûres.
6. Code, tests et builds avant documentation ; rapports en dernier.
7. Si une permission, décision ou capacité manque, arrêter seulement la partie concernée et poursuivre le reste.
8. Ne pas inventer de résultat : un contrôle non exécuté reste NOT RUN/BLOCKED avec raison précise.

Pour le plan d'isolation, A à E forment une mission continue lorsqu'elles sont explicitement demandées. Groupes restent soumis aux décisions produit ouvertes et à une autorisation distincte.

## 5. Pré-vol et inspection
- Lire `.github/copilot-instructions.md`, les instructions de chemin applicables, `docs/ai-handoff/SESSION_STATE.md` et le plan concerné.
- Vérifier le HEAD et la branche réels. Les SHA et diagnostics dans les documents peuvent être historiques.
- Inspecter le code, les appelants, interfaces, DI, schéma, formats de sauvegarde et tests pertinents.
- Distinguer fait vérifié, hypothèse, cible documentaire, décision établie et décision ouverte.
- Préserver les changements utilisateur préexistants. Ne pas écraser un travail non compris.
- Ne pas parcourir tout le dépôt si une recherche ciblée suffit.

## 6. Exécution et qualité
- Utiliser les outils d'édition, terminal, build et test disponibles. Ne pas se restreindre à la lecture lorsqu'une édition est autorisée.
- Après une modification, lancer au minimum le test ciblé puis les validations de régression requises.
- Pour le chantier d'isolation, enchaîner selon les dépendances le harness, tests, build solution, build Android Release et contrôles architecturaux.
- Ne jamais supprimer/désactiver/affaiblir un test ou une assertion pour obtenir du vert.
- Vérifier Workspace, transactions, succès, erreurs, annulation, répétition/idempotence, concurrence et migration selon le risque.
- Pour les migrations : fixtures historiques, sauvegarde, idempotence, vérification avant/après et stratégie de reprise.
- Une compilation verte ne prouve pas la conformité fonctionnelle. Un harness qui ne compile pas n'a exécuté aucun scénario.
- Distinguer analyse statique, compilation, harness, tests unitaires, tests d'intégration et test manuel sur appareil.
- Toute validation sans sortie observable est NOT RUN ; ne jamais la présenter comme PASS.
- Si le terminal/SDK est indisponible, poursuivre les modifications statiques sûres et toutes les tâches indépendantes réalisables.

## 7. Architecture et décisions de sécurité
- Domain/Application restent indépendants de MAUI, SQLite et HTTP.
- Application expose des ports et DTOs neutres ; Infrastructure implémente les adaptateurs.
- Les Contacts restent utilisables localement ; le futur Workspace partagé sera servi par une API authentifiée.
- Les groupes collaboratifs nécessitent un backend autoritaire. La présence de groupes personnels locaux reste à arbitrer.
- Ne pas construire backend, synchronisation, outbox ou conflits sans mission explicite.
- Toute opération Workspace-scoped est validée côté service/serveur.
- Toute migration destructive, suppression de données, dépendance majeure ou modification de sécurité exige une autorisation explicite.
- Ne pas ajouter de couche, projet, abstraction ou pattern sans responsabilité démontrée.

## 8. Documentation et rapport final
- Mettre à jour roadmap, état d'implémentation, session et décisions après les changements techniques, avec faits et preuves exacts.
- Ne pas consacrer une mission à la seule documentation tant qu'un travail technique autorisé reste faisable.
- Fournir un rapport copiable dans la réponse finale et une copie unique dans `docs/ai-handoff/inbox/` si l'environnement le permet.
- Sections : statut global et par phase ; objectif/périmètre ; faits vérifiés ; fichiers modifiés/créés/supprimés ; décisions ; commandes et résultats exacts ; tests/build PASS/FAIL/BLOCKED/NOT RUN ; nombre de scénarios réellement exécutés ; CI/PR observées ; risques ; décisions ouvertes ; travail non réalisé ; branche/HEAD vérifiés ; prochaines actions uniquement si un blocage subsiste.
- Le rapport est la dernière étape et une preuve de travail, jamais un substitut à l'implémentation.
