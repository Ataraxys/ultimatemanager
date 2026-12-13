# AI Handoff — UltimateManager

Ce dossier maintient la continuité entre ChatGPT, Copilot et les agents du dépôt.

## Références normatives
- `.github/copilot-instructions.md` : règles globales Copilot.
- `.github/instructions/` : consignes spécialisées appliquées selon les fichiers.
- `.github/agents/` : rôles et frontières des agents.
- `.github/prompts/` : audits, plans et revues réutilisables.
- `AGENT_PROTOCOL.md` : autorisations, branche, tests et rapports.
- `SESSION_STATE.md` : état courant ; doit être actualisé après toute évolution majeure.
- `AGENT_REPORT_TEMPLATE.txt` : format obligatoire du rapport.

## Dossiers d'échange
- `outbox/` : missions et briefs adressés aux agents.
- `inbox/` : rapports de retour des agents, un fichier unique par mission terminée.
- Les rapports doivent aussi être fournis en texte copiable dans la réponse de l'agent.
- Les rapports dans le workspace ne sont pas automatiquement commités ou publiés ; l'utilisateur contrôle Git.

## Cycle recommandé
1. Lire les consignes globales et le contexte courant.
2. Qualifier objectif, périmètre, critères, risques et dépendances.
3. Choisir le minimum de spécialistes ; un responsable par périmètre.
4. Pour une implémentation explicitement demandée, exécuter le travail autorisé ; demander arbitrage seulement sur les vrais blocages.
5. Contrôler les changements et preuves ; faire intervenir QA en lecture seule si le risque le justifie.
6. Fournir le rapport final et son fichier dans `inbox/`.
7. L'utilisateur décide des commits, pushes, branches et merges.

## Règles qualité
- Ne jamais tester sur la base réelle de l'utilisateur.
- Ne pas confondre analyse statique, compilation, harness, tests d'intégration et test manuel.
- Ne pas affirmer PASS sans preuve.
- Préserver la règle UX : « Modifier » = contenu ; « ✎ » = structure/template.
- Le chantier d'isolation précède l'implémentation Groupes.
