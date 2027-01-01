# UltimateManager — état courant et prochaines priorités

> Ce fichier est le tableau de bord opérationnel unique. Il doit rester court et être mis à jour lorsqu'un lot est livré. La vision produit est dans [PROJECT.md](PROJECT.md), les décisions et l'architecture dans [ARCHITECTURE.md](ARCHITECTURE.md). Les anciens audits détaillés ont été consolidés ici et dans ces deux références ; l'historique Git reste disponible.

## État de référence — 1er janvier 2027

- Branche de travail : `feature/pre-playstore-hardening`. Ne pas travailler sur `develop`, ne pas créer de branche supplémentaire sans demande explicite.
- Dernier SHA validé : `ccfdac75dec63470098ad4ddf05f95caa4f0352f`.
- Validation CI de ce SHA : workflow [#53066206110](https://github.com/Ataraxys/ultimatemanager/actions/runs/53066206110) — harness SQLite/Dynamic Forms **PASS**, build MAUI Android Release **PASS**.
- SHA validé : `f1f72d10faecd59bba8b532cfc69429d13faf313` — optimisation des lectures de sauvegarde validée par le workflow [#53067276143](https://github.com/Ataraxys/ultimatemanager/actions/runs/53067276143), harness et build Android **PASS**.
- SHA validé : `3ccad31bebd81561a74ae0b8f9dd0f437ac9bf89` — workflow [#53071072459](https://github.com/Ataraxys/ultimatemanager/actions/runs/53071072459), build Android Release et harness **PASS**.
- HEAD de travail : `ad160c5f9348e4325651217df921da6c1965e383` — session d’édition propre fermée sans confirmation ni écriture, test ajouté; **validation CI en attente**.
- La CI valide la compilation et les tests automatisés du workflow, pas les interactions natives ni les performances sur appareil.
- Tests Android runtime, gestes tactiles, TalkBack, Voice Access, grandes polices et profilage sur appareil réel : **NOT RUN**.
- Pas de chantier Play Store ni de génération/signature d'APK par l'agent. Le propriétaire génère et signe localement depuis Visual Studio.

## Fondations confirmées

- Identité métier des blocs, champs, listes et éléments par IDs stables ; libellés facultatifs, modifiables et dupliqués.
- Provenance inter-template `SourceFieldDefinitionId` (migration v12) et rôles sémantiques `SystemRole` (migration v13).
- Propagation de templates avec aperçu, contrôles d'identité et revalidation transactionnelle.
- Projets Domain, Application et Infrastructure ; coordinateur SQLite, migrations centralisées et transactions.
- Sauvegardes complètes exportables, mais restauration complète non disponible.
- Build XAML strict et harness automatisé verts sur le SHA indiqué ci-dessus.

## P0 — état après correction et revue du code

| ID | État | Correction et limite |
|---|---|---|
| P0.1 — sauvegarde au simple Unfocused d'un nom | **Corrigé au niveau du code** | Les noms de blocs/champs dans le brouillon structurel sont sauvegardés par l'action explicite de validation du brouillon ; le renommage du TemplateEditor passe par une confirmation explicite. Aucun handler `Unfocused` ne persiste les noms. Le handler Unfocused restant concerne uniquement les options de Dropdown. |
| P0.2 — mutation structurelle depuis le mode contenu | **Garde-fous présents** | L'ajout/suppression de champ depuis la fiche exige un brouillon structurel actif ; le mode contenu normal ne peut pas appeler ces mutations. L'éditeur de structure utilise son propre brouillon et une sauvegarde explicite. |
| P0.3 — autosave et rollback | **Implémenté** | Autosave débouncé, flush avant sauvegarde/annulation, baseline par ID stable et restauration persistée pour Contact et AgendaHistory. Le harness couvre notamment le cycle autosave/rollback Contact ; le cycle UI complet AgendaHistory reste à valider sur appareil. |
| P0.4 — sortie du détail AgendaHistory sans garde dirty | **Corrigé au niveau du code** | Le retour système, la fermeture et les sorties Shell Pop/PopToRoot proposent Enregistrer / Abandonner / Rester. Les changements d'onglet Shell ne sont pas bloqués. |
| P0.5 — pièces jointes hors baseline | **Comportement explicite** | L'ajout d'une pièce jointe est une action autonome persistée immédiatement ; une confirmation l'annonce avant sélection et précise que l'annulation des champs ne supprimera pas le document. Ce n'est pas présenté comme annulable avec la session de contenu. |
| P0.6 — Historique Agenda vide malgré des rendez-vous visibles dans la fiche | **Implémenté non vérifié** | Après synchronisation, l'historique compare les liens aux rendez-vous renvoyés par le même `IMeetingRepository.GetForContactAsync(contactId)` que le bloc Agenda. Il répare les liens absents/inactifs à partir du GUID du rendez-vous, sans rapprochement par libellé, et crée uniquement la fiche d'enrichissement manquante. Validation runtime Android et CI du HEAD exact encore requises. |

**Réserve importante :** « corrigé au niveau du code » signifie que les chemins et garde-fous ont été revus et que le build/harness passent. Cela ne remplace pas les essais runtime MAUI/Android, notamment navigation Shell, sélecteurs natifs, autosave en arrière-plan et interactions tactiles.

## Priorités suivantes

1. **P0 — Direction UX et identité multicolore documentées, code non modifié** : remplacer complètement le drag-and-drop par le parcours explicite « Déplacer » (source → destination compatible → position → aperçu → confirmation atomique) ; remplacer les palettes de marque sélectionnables par une identité joyeuse et multicolore, avec une couleur stable par fonctionnalité, 10 couleurs de tags réutilisables et des couleurs sémantiques système séparées. Les documents sont mis à jour ; prototype UI, implémentation et tests restent à planifier. Voir `PROJECT.md` et `ARCHITECTURE.md`.
2. **P1 — Cycle de vie page** : chargement du détail « latest request wins »; `OnDisappearing` annule les lectures de détail et d'historique, sans annuler autosave ni écriture engagée. Vérifier encore sur appareil les transitions Shell et les sélecteurs natifs.
3. **P1 — Tests de session** : tests latest-request-wins du ViewModel dynamique et du détail client ajoutés; test ajouté pour fermer une session propre sans écriture; étendre aux changements rapides de page, autosave/flush/rollback et navigation pendant une écriture.
4. **P2 — Persistance dynamique** : éviter la transaction de réparation lorsqu'aucune instance de bloc ne manque; indexer les définitions de champs par bloc; préserver isolation Workspace et réparation legacy.
5. **P2 — Mesurer et réduire les requêtes de sauvegarde** : les définitions et valeurs dynamiques sont maintenant chargées une fois par sauvegarde de fiche, au lieu de trois recherches par champ; confirmer par CI et garder le round-trip multi-types comme régression.
6. **P2 — Contrats de lecture** : remplacer la projection partielle de ContactRow par un read model dédié, après vérification de tous ses consommateurs.
7. **P2 — Synchronisation de listes** : compléter les tests d'idempotence/reprise et étudier l'atomicité fiche + valeurs + liaison sans élargir inutilement les transactions.
8. **P2 — Mesures Android** : mesurer ouverture de fiche, rendu de modèles volumineux, recherche, autosave et mémoire sur appareil réel.
9. Valider les cibles tactiles 48 dp, les libellés sémantiques et les parcours TalkBack/Voice Access.
10. Conserver les chantiers de restauration complète, contraintes SQLite et cartographie derrière les priorités de fiabilité; ne pas lancer de refonte sans preuve ou besoin produit.

## Règle de mise à jour

À chaque livraison, mettre à jour uniquement :
- l'état réellement observé et le SHA du code ;
- les critères terminés avec preuves exactes ;
- les risques restants et le prochain lot prioritaire.

Ne pas recopier ici l'historique complet des commits, les anciens plans de mission ou les rapports d'agents. Ces éléments appartiennent à l'historique Git, pas au contexte permanent des agents.
