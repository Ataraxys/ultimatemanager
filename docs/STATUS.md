# UltimateManager — état courant et prochaines priorités

> Ce fichier est le tableau de bord opérationnel unique. Il doit rester court et être mis à jour lorsqu'un lot est livré. La vision produit est dans [PROJECT.md](PROJECT.md), les décisions et l'architecture dans [ARCHITECTURE.md](ARCHITECTURE.md). Les anciens audits détaillés ont été consolidés ici et dans ces deux références ; l'historique Git reste disponible.

## État de référence — 31 décembre 2026

- Branche de travail : `feature/pre-playstore-hardening`. Ne pas travailler sur `develop`, ne pas créer de branche supplémentaire sans demande explicite.
- Code audité : `24ef4d641835bac0ffd2109fb901379a3133f523`.
- Validation de ce code SHA : workflow [#52920975927](https://github.com/Ataraxys/ultimatemanager/actions/runs/52920975927), harness SQLite/Dynamic Forms **158 PASS / 0 FAIL**, build Android Release **PASS, 0 warning, 0 error**.
- Les commits documentaires ultérieurs ne changent pas le code validé.
- Tests Android runtime, gestes tactiles, TalkBack, Voice Access, grandes polices et profilage sur appareil : **NOT RUN**.
- Pas de chantier Play Store ni de génération/signature d'APK par l'agent. Le propriétaire génère et signe localement depuis Visual Studio.

## Fondations confirmées

- Identité métier des blocs, champs, listes et éléments par IDs stables ; libellés facultatifs, modifiables et dupliqués.
- Provenance inter-template `SourceFieldDefinitionId` (migration v12) et rôles sémantiques `SystemRole` (migration v13).
- Propagation de templates avec aperçu, contrôles d'identité et revalidation transactionnelle.
- Projets Domain, Application et Infrastructure ; coordinateur SQLite, migrations centralisées et transactions.
- Sauvegardes complètes exportables, mais restauration complète non disponible.
- Build XAML strict et harness automatisé verts sur le SHA indiqué ci-dessus.

## Priorité immédiate — corriger les P0

| ID | Défaut confirmé dans le code audité | Critère de sortie |
|---|---|---|
| P0.1 | La perte de focus d'un nom de bloc/champ déclenche une sauvegarde structurelle avant validation explicite. | Unfocused ne persiste pas ; Annuler restaure tout le snapshot ; tests renommage/focus/navigation/reload/erreur. |
| P0.2 | Ajouter/supprimer un champ depuis le mode contenu peut modifier et persister la structure immédiatement. | Le mode contenu ne change que les valeurs ; toute mutation de structure passe par le brouillon structure et Apply/Cancel. |
| P0.3 | L'autosave débouncé décrit dans l'ancienne UX n'est pas implémenté ; certaines méthodes FlushAutoSaveAsync sont des no-op. | Un seul pipeline de contenu, états de sauvegarde explicites, annulation et rollback persistants, tests Contact + AgendaHistory. |
| P0.4 | Le détail AgendaHistory peut être quitté sans garde dirty. | Fermeture, retour Shell et retour système proposent Enregistrer / Abandonner / Rester et attendent une sauvegarde en cours. |
| P0.5 | Les pièces jointes AgendaHistory sont persistées en dehors de la baseline de session. | Le document appartient au brouillon/rollback ou est explicitement traité comme action autonome, sans fausse promesse d'annulation. |

## Priorités suivantes

1. Unifier baseline, dirty tracking, IDs de blocs déverrouillés, autosave et rollback dans une session de contenu commune, indépendante de MAUI. Garder les règles spécifiques aux entités.
2. Aligner le verrouillage Contact sur une transition groupée par `BlockDefinitionId`.
3. Forcer le format horaire `HH:mm` et vérifier la saisie/relecture.
4. Porter toutes les cibles tactiles réelles à 48 dp ; compléter les libellés sémantiques et les tests d'accessibilité.
5. Coalescer les sauvegardes ZIP complètes pour éviter plusieurs snapshots sur une seule action utilisateur.
6. Découpler le fournisseur cartographique de la navigation MAUI ; clarifier la décision Google/OSM et les conditions du fournisseur.
7. Auditer les relations SQLite, les orphelins et les clés étrangères avant d'activer les contraintes.
8. Prototyper CollectionView uniquement après profilage et validation des gestes, du focus et du drag/drop.
9. Concevoir une restauration complète transactionnelle avant de présenter l'export comme une solution de reprise.

## Règle de mise à jour

À chaque livraison, mettre à jour uniquement :
- l'état réellement observé et le SHA du code ;
- les critères terminés avec preuves exactes ;
- les risques restants et le prochain lot prioritaire.

Ne pas recopier ici l'historique complet des commits, les anciens plans de mission ou les rapports d'agents. Ces éléments appartiennent à l'historique Git, pas au contexte permanent des agents.
