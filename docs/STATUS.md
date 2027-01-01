# UltimateManager — état courant et prochaines priorités

> Ce fichier est le tableau de bord opérationnel unique. Il doit rester court et être mis à jour lorsqu'un lot est livré. La vision produit est dans [PROJECT.md](PROJECT.md), les décisions et l'architecture dans [ARCHITECTURE.md](ARCHITECTURE.md). Les anciens audits détaillés ont été consolidés ici et dans ces deux références ; l'historique Git reste disponible.

## Lot local non commité (au-dessus de `2cfb354f`)

- Sauvegarde explicite (brouillon en mémoire, sans autosave) : fiche contact (`fe078d2d`) et détail de rendez-vous (`2cfb354f`). Cette règle remplace toute mention d'autosave plus bas.
- Retrait du drag-and-drop de `ClientEditPage` : moteur, analyseur, états, visuels et tests dédiés supprimés. Ceci remplace les mentions de retrait inachevé plus bas.
- Validé localement sur l'arbre non commité : harness SQLite/Dynamic Forms (`failed=0`), build Android Debug et Release (Release réussi au second essai, après un échec de signature ; moins de 1 Go libre sur C:).
- Non validé : CI sur un SHA final, appareil ou émulateur.
- Reste à faire : brouillon de l'éditeur de modèles, unification des sessions d'édition, persistance immédiate des pièces jointes de rendez-vous à examiner, tests d'intégrité complémentaires.

## État de référence — 1er janvier 2027

- Branche de travail active : `feature/pre-playstore-hardening`. `develop` reste la branche d'intégration uniquement.
- Dernier commit de documentation : `3ff62cf9a6d3f080b65d564aec99f860d6b05f54`. Dernier commit de code validé par les deux jobs CI : `44824aafc8814339ddd1340a7b8d2214efd9faa3`.
- CI sur le HEAD `44824aafc8814339ddd1340a7b8d2214efd9faa3` : workflow `53083750087` — harness SQLite/Dynamic Forms **PASS** et build MAUI Android Release **PASS**. Les deux jobs sont terminés avec succès sur ce SHA.
- Le build précédent `53083252160` sur `26f6d3d2ade7939556ac7d5f523e1a4b5ae77e00` échouait avec 327 erreurs C# dues à des références résiduelles au sous-système drag-and-drop dans `ClientEditPage.xaml.cs`. Le XAML de cette page ne contient plus de `DragGestureRecognizer` ni de `DropGestureRecognizer`, mais le code-behind restauré conserve encore l'ancien moteur d'interaction et doit faire l'objet d'un retrait complet, contrôlé et compilable.
- Tests Android runtime, gestes tactiles, TalkBack, Voice Access, grandes polices et profilage sur appareil réel : **NOT RUN**.
- Pas de chantier Play Store ni de génération/signature d'APK par l'agent. Le propriétaire génère et signe localement depuis Visual Studio.

## Fondations confirmées

- Identité métier des blocs, champs, listes et éléments par IDs stables ; libellés facultatifs, modifiables et dupliqués.
- Provenance inter-template `SourceFieldDefinitionId` (migration v12) et rôles sémantiques `SystemRole` (migration v13).
- Propagation de templates avec aperçu, contrôles d'identité et revalidation transactionnelle.
- Projets Domain, Application et Infrastructure ; coordinateur SQLite, migrations centralisées et transactions.
- Sauvegardes complètes exportables, mais restauration complète non disponible.
- Le harness automatisé SQLite/Dynamic Forms et le build Android Release sont verts sur le HEAD actuel `44824aaf` (workflow `53083750087`).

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

1. **P0 — Identité multicolore et éditeur** : les tokens fonctionnels et d'état, la palette déterministe de 10 couleurs de tags et les accents des écrans principaux Contacts/Agenda/fiche/éditeur sont présents. Les autres écrans, les contrastes WCAG 2.2 AA et l'attribution manuelle persistée des couleurs de tags ne sont pas terminés. Pour le déplacement, les quatre `DragGestureRecognizer` et les sept `DropGestureRecognizer` ont été retirés de `ClientEditPage.xaml` ; les menus explicites « Déplacer vers… » et les actions de collage sont conservés. **Le retrait complet du sous-système drag-and-drop n'est pas terminé** : code-behind, états, gestionnaires, auto-scroll et éléments/bindings visuels legacy subsistent et doivent être audités/supprimés sans casser copier/coller, déplacement explicite, Undo/Redo ni persistance. Le test de déplacement inter-page est présent mais doit être exécuté et renforcé. Le harness SQLite/Dynamic Forms et le build Android Release passent désormais sur le HEAD `44824aaf` (workflow `53083750087`). Les erreurs 327 du SHA précédent `26f6d3d` étaient liées à une suppression incomplète du code drag/drop ; le code-behind cohérent a été restauré avant de reprendre ce retrait proprement. Voir `PROJECT.md` et `ARCHITECTURE.md`.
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


## Lot UX — spécification validée, implémentation à terminer

- [x] Décision produit : palette sémantique globale par module, incluant Agenda ; couleurs de feedback et tags indépendantes.
- [x] Décision produit : accès aux actions de structure via menus contextuels « … » en consultation, sans mode global d'édition de structure.
- [x] Décision produit : déplacement dans la page ou vers une autre page, avec insertion avant/après/fin et destinations filtrées selon le type.
- [ ] Implémenter et brancher les menus contextuels sur tous les éléments Contacts et Agenda.
- [ ] Remplacer les parcours de déplacement limités à une autre page par le sélecteur commun de zones et d'ancrages.
- [ ] Ajouter copier/déplacer à l'Agenda en préservant les données historiques et les éléments système.
- [ ] Auditer toutes les vues et ressources pour supprimer les anciennes couleurs de module, sans altérer feedback ni tags.
- [ ] Tests de non-régression, build Android Debug/Release et validation tactile sur émulateur/appareil.

Aucun élément de cette liste n'est déclaré livré par la seule mise à jour documentaire. Mettre à jour chaque case uniquement après modification effective et preuve de test sur le SHA concerné.


## Avancement — menus contextuels Agenda (lot partiel)

- [x] Les cartes de rendez-vous de l'Agenda disposent d'un menu contextuel discret.
- [x] L'action « Déplacer / modifier » ouvre l'éditeur existant du rendez-vous, où la date et les horaires peuvent être changés. Ce n'est pas encore un sélecteur de destination dédié.
- [x] L'action « Copier le rendez-vous » crée un nouvel ID et reprend les informations du rendez-vous ; la copie est créée au même créneau, avec le statut « Prévu ».
- [ ] Ajouter un vrai parcours « Déplacer » avec choix de date/créneau et retour direct à l'agenda.
- [ ] Ajouter le menu contextuel partagé aux vues de consultation Contact et aux éléments structurels des fiches.
- [ ] Remplacer l'action de copie Agenda par un parcours permettant de choisir la date/créneau de destination avant validation.
- [ ] Exécuter build Android et tests automatisés après ce lot.


## Clarification produit — ajout/suppression depuis les menus

- [x] Décision produit : l'ajout de page, bloc et champ est accessible depuis le menu principal de structure ; l'ajout de champ enfant est dans le menu « … » du bloc.
- [x] Décision produit : la suppression des pages, blocs, champs et objets est accessible depuis leurs menus « … », avec confirmation et respect des éléments protégés.
- [ ] Déplacer les commandes d'ajout actuellement dans la barre/bouton flottant vers le menu principal de page et les menus de blocs.
- [ ] Déplacer toutes les commandes de suppression vers les menus contextuels correspondants.
- [ ] Retirer les gardes IsStructureEditing des actions contextuelles après migration, puis supprimer le mode global et son état ViewModel.
- [ ] Vérifier qu'aucune commande de structure ne reste uniquement accessible dans EditActionBar ou une feuille globale d'édition.

État observé sur la branche au dernier audit : le mode global est toujours présent dans ClientEditPage.xaml et ClientEditViewModel ; plusieurs menus « … » sont encore masqués ou refusés hors de ce mode. Ce chantier n'est donc pas terminé.


## État actuel — menus structurels hors du mode global (partiel)

- [x] Le menu de page est désormais affiché lorsque le modèle est chargé, sans conditionner sa visibilité à IsStructureEditing.
- [x] Les menus contextuels de bloc et de champ sont affichés sans dépendre de CanShowStructureOptions.
- [x] Les gestionnaires de menus de page, bloc, champ et objet Liste ne refusent plus l'action uniquement parce que IsStructureEditing est faux.
- [x] Le menu de page propose « Ajouter un élément… » ; le menu de bloc propose « Ajouter un champ… ».
- [ ] Le panneau d'ajout et plusieurs opérations de structure dépendent encore de la façon dont le ViewModel charge et persiste le modèle. Vérifier les opérations une par une en mode consultation avant d'élargir davantage.
- [ ] Le vrai écran ClientDetailsPage n'a pas encore reçu le système de menus structurels partagé ; le parcours actuel passe par ClientEditPage en mode contenu.
- [ ] Ajouter les actions d'ajout/suppression explicites dans les menus, notamment champ autonome/bloc/page, puis retirer la barre globale et l'état IsStructureEditing sans casser la création d'un nouveau contact.
- [ ] Unifier le déplacement dans la page courante et entre pages ; vérifier les compatibilités et les IDs stables.
- [ ] Ajouter tests automatisés couvrant les actions structurelles en mode consultation, échec de persistance, annulation et éléments protégés.
- [ ] Build Android Debug/Release et validation sur émulateur/appareil non exécutés pour ces changements.

Les changements de visibilité et de gardes sont une étape d'accessibilité, pas une preuve que chaque opération de structure est persistée correctement en consultation. Ne pas déclarer le parcours livré avant les validations ci-dessus.
