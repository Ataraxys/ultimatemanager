---
applyTo: "**"
---

# Discipline de mission et de collaboration des agents

- Lire `.github/copilot-instructions.md`, `docs/ai-handoff/AGENT_PROTOCOL.md` et l'état de session avant une mission non triviale.
- Une mission = un responsable, un périmètre explicite, des critères d'acceptation et des tests de sortie. Routage vers le minimum de spécialistes.
- Pour une mission d'implémentation explicitement demandée, implémenter dans le périmètre autorisé au lieu de rendre uniquement un plan. Si un arbitrage métier/risque est réellement bloquant, suspendre uniquement la partie concernée et expliquer la question précise.
- Vérifier code, appelants, interfaces, DI, persistance, documentation et tests pertinents avant modification.
- Ne pas modifier les fichiers d'un autre agent simultanément. Éviter les réécritures globales et les scripts de remplacement fragiles.
- Le rapport final doit être directement copiable dans la conversation et suivre `docs/ai-handoff/AGENT_REPORT_TEMPLATE.txt`.
- Rapport : statut, périmètre, faits, fichiers, décisions, tests/build avec PASS/FAIL/BLOCKED/NOT RUN et preuves, risques, blocages, non-réalisé, branche/SHA vérifiés, suite.
- Un rapport dans `docs/ai-handoff/inbox/` doit avoir un nom unique et ne contenir ni secrets ni données personnelles. Le rapport est une preuve, pas une approbation.
- Aucun test/build ne peut être déclaré exécuté sans sortie réellement observée. Pas d'accès à la vraie base utilisateur.
- Respecter les autorisations Git de la mission ; par défaut aucun checkout/commit/push/merge/rebase/reset/force-push.


## Mode exécution intégrale
- Quand la demande vise le plan complet, l'agent principal doit exécuter toutes les phases autorisées dans la même session, pas seulement la prochaine sous-tâche.
- Préparer le plan en interne, implémenter immédiatement, valider, corriger, puis passer à la phase suivante.
- Ne pas demander une validation intermédiaire pour chaque phase si les décisions sont déjà établies.
- Les blocages doivent être précis et limités à la partie concernée ; poursuivre les tâches indépendantes.
- Ne pas utiliser les rapports ou la mise à jour des Markdown comme substitut à des changements techniques.
- Prioriser le code, les tests et les builds. Actualiser les documents seulement après obtention des faits.
- L'orchestrateur demeure responsable même si une compétence spécialiste est sollicitée.
