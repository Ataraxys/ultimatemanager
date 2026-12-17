# AI Handoff — ChatGPT × Copilot

Ce dossier conserve le contexte et les décisions utiles aux travaux assistés par IA. Il ne constitue pas un canal d'exécution Git partagé.

## Règle universelle
Tous les agents personnalisés et outils IA travaillant sur ce dépôt doivent suivre `AGENT_PROTOCOL.md`.
L'utilisateur garde le contrôle exclusif de Git et de GitHub : les agents ne créent pas de branches, ne commit/push/merge/rebase pas, n'ouvrent pas de PR et ne publient aucun rapport ou commentaire. Les comptes rendus sont fournis dans la conversation. Un document de mission ou rapport dans le dépôt n'est créé que sur demande explicite de l'utilisateur.

## État et documentation
- `AGENT_PROTOCOL.md` : règles actuelles de permissions et de travail.
- `AGENT_EVALUATION.md` : scénarios et grille d'évaluation des profils.
- `AGENT_INSTALLATION.md` : activation et vérification des profils Visual Studio.
- `SESSION_STATE.md` : contexte historique et état des travaux ; les anciennes consignes Git/reporting ne prévalent pas sur le protocole actuel.
- `outbox/` et `inbox/` : archives de missions et de rapports existants. Leur présence ne demande pas aux agents de créer de nouveaux fichiers.
- `AGENT_REPORT_TEMPLATE.txt` : modèle de compte rendu réutilisable dans la conversation ou dans un fichier seulement si l'utilisateur le demande.

## Cycle de travail recommandé
1. Qualifier la demande et lire uniquement le contexte nécessaire.
2. Définir les critères d'acceptation et les risques.
3. Demander l'autorisation avant toute implémentation non explicitement demandée ou action à risque.
4. Implémenter uniquement le périmètre validé.
5. Faire une revue indépendante si le risque le justifie.
6. Donner à l'utilisateur un compte rendu factuel avec les fichiers concernés et les tests réellement exécutés ou restant à exécuter.
7. L'utilisateur décide des commandes Git, de l'intégration, des commits et des PR.

## Qualité et sécurité
- Ne jamais modifier la vraie base SQLite pendant les tests.
- Ne pas confondre analyse statique, harness, tests automatisés, build et test manuel.
- Ne pas affirmer qu'un test/build a réussi sans preuve.
- Préserver les règles produit : « Modifier » édite le contenu ; « ✎ » édite la structure/template.
- Ne pas laisser plusieurs agents modifier simultanément les mêmes fichiers.
