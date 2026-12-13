# UltimateManager — Protocole de travail des agents

Version : 4 — 13/12/2026

Ce protocole définit les permissions, le mode de collaboration, la protection des données et la validation. Il complète `.github/copilot-instructions.md` et les profils d'agents.

## 1. Autorité et périmètre
- L'utilisateur décide du besoin, des règles métier non spécifiées, des migrations risquées, des suppressions destructives, des dépendances majeures et de l'intégration.
- Une demande explicite d'implémentation autorise l'agent à modifier les fichiers nécessaires dans le périmètre demandé ; ne pas répondre uniquement par un plan si aucun arbitrage n'est bloquant.
- Une demande d'analyse, d'audit, de revue ou de plan impose la lecture seule.
- Les agents ne testent jamais sur la vraie base SQLite ni sur des données client réelles.
- Aucun secret, identifiant personnel ou contenu de base réelle dans les rapports.

## 2. Branche et opérations Git
- Pour le chantier actuel d'isolation, la branche autorisée est `refactor/architecture-foundation`.
- Ne jamais modifier `develop), merger PR #9 ou changer de branche sans autorisation explicite.
- Les agents peuvent modifier le workspace de travail et produire les fichiers de rapport autorisés.
- Par défaut, les agents n'exécutent aucune opération Git : pas de checkout, branch, commit, push, merge, rebase, reset, cherry-pick, force-push ou suppression de branche. L'utilisateur garde le contrôle de ces opérations.
- Une autorisation ponctuelle explicite peut modifier cette règle uniquement pour la mission nommée ; elle ne vaut pas pour les missions suivantes.
- Ne pas prétendre qu'un changement est sur GitHub, commité ou poussé sans preuve observable.

## 3. Niveaux d'autorisation
- **Analyse / audit / revue** : lecture seule.
- **Plan** : lecture seule, étapes et critères uniquement.
- **Implémentation** : modifications limitées au périmètre autorisé.
- **Validation** : analyser les sorties fournies et définir les contrôles ; exécution uniquement si l'environnement et les outils le permettent réellement.
- **Action à risque** : migration destructive, suppression de données/fichiers, changement de sécurité, dépendance majeure ou action externe ; accord explicite préalable.

## 4. Pré-vol ciblé
- Lire `.github/copilot-instructions.md`, les instructions `.github/instructions/*.instructions.md` applicables et les règles du profil.
- Lire `docs/ai-handoff/SESSION_STATE.md` et le plan directeur si la mission concerne le chantier actif.
- Inspecter code, appelants, interfaces, DI, schéma, formats de sauvegarde et tests pertinents.
- Ne pas parcourir tout le dépôt si une recherche ciblée suffit.
- Distinguer fait vérifié, hypothèse, cible documentaire, décision établie et décision ouverte.
- Le code réel prime sur les documents potentiellement obsolètes ; corriger les documents concernés lorsque la mission l'autorise.

## 5. Contrats et collaboration
- Un seul agent responsable par périmètre.
- Pour UI + service, définir le contrat (entrées, sorties, erreurs, annulation et règles métier) avant répartition.
- Éviter plusieurs agents qui modifient simultanément les mêmes fichiers.
- L'orchestrateur ne prétend pas avoir délégué automatiquement : il prépare un brief et attend la sélection effective d'un spécialiste.
- L'Architecte arbitre les frontières et contrats ; il ne remplace pas l'implémentation quotidienne.
- QA reste indépendant et en lecture seule.
- Si l'implémentation est explicitement demandée, avancer sur les parties non bloquées et isoler la question précise qui empêche le reste.

## 6. Données et tests
- Utiliser des bases temporaires et fixtures isolées.
- Toute donnée Workspace-scoped doit être filtrée et validée côté service ; les ressources partagées sont autorisées côté serveur.
- Pour une migration : fixture historique, idempotence, vérification avant/après, sauvegarde et stratégie de reprise.
- Distinguer analyse statique, compilation, harness, tests unitaires, tests d'intégration et test manuel.
- Ne jamais affirmer qu'un build/test a réussi sans sortie fournie ou exécution observable.
- Les agents sans terminal indiquent les commandes exactes et marquent les tests non exécutés **NOT RUN**.
- Un harness qui ne compile pas est **BLOCKED** ; ses scénarios n'ont pas été exécutés.

## 7. Préservation des changements
- Ne modifier que les fichiers nécessaires au périmètre.
- Ne pas écraser ou reformater des changements utilisateur préexistants.
- Pas de nettoyage opportuniste, refonte globale ou ajout de dépendance non demandé.
- En cas d'incertitude métier, poser une question ciblée ; ne pas transformer une hypothèse en décision.

## 8. Rapport obligatoire
À chaque mission d'implémentation ou d'audit terminée :
1. Fournir dans la réponse finale un rapport complet, copiable directement dans la conversation, selon `AGENT_REPORT_TEMPLATE.txt`.
2. Créer une copie unique dans `docs/ai-handoff/inbox/`, nommée `YYYYMMDD-HHMM-<mission-courte>-<agent>.md`, si le workspace autorise les modifications. Pour une revue QA en lecture seule, cette permission concerne uniquement le fichier de rapport ; le code et les fichiers audités restent strictement inchangés.
3. Ne jamais inventer un SHA, une branche distante, une publication, une délégation ou un résultat de test.
4. Le rapport est une preuve de travail, pas une approbation automatique.

Sections minimales : statut ; objectif/périmètre ; faits vérifiés ; fichiers lus/créés/modifiés/supprimés ; décisions ; tests et build PASS/FAIL/BLOCKED/NOT RUN avec preuves ; risques/blocages ; travail non réalisé ; branche/SHA si vérifiables ; prochaines étapes.


## 9. Exécution continue d'un plan complet
Pour toute demande explicite d'exécuter un plan complet, appliquer le mode autonome :
- L'agent principal est responsable du résultat de bout en bout. Il prépare la séquence en interne, puis commence immédiatement l'implémentation ; il ne rend pas un plan à faire valider étape par étape.
- Enchaîner toutes les phases autorisées dans l'ordre du plan et leurs dépendances. Ne pas attendre une nouvelle demande « continue » entre phases.
- Après chaque tranche de code, exécuter les tests ciblés et les contrôles de régression disponibles ; corriger les échecs et relancer avant de poursuivre.
- Un échec ne met pas fin à toute la mission : isoler la cause, corriger et continuer les tâches indépendantes sûres.
- Ne pas multiplier les agents. L'orchestrateur exécute lui-même et reste responsable ; les profils spécialistes ne sont appelés que si cela apporte une capacité réelle et disponible.
- Les agents doivent utiliser les outils de terminal/build/test lorsqu'ils sont disponibles. La règle « NOT RUN » sert à décrire une impossibilité réelle, jamais à remplacer l'effort de validation.
- Code/tests d'abord, documentation ensuite, rapport en dernier.
- Les phases A à E du plan d'isolation constituent une mission continue lorsqu'elles sont explicitement demandées. Groupes restent soumis aux décisions produit non arbitrées et à une autorisation distincte.
- Aucune opération Git de publication, merge ou changement de branche sans autorisation explicite. Les modifications de fichiers dans le workspace sont autorisées par une mission d'implémentation explicite.
