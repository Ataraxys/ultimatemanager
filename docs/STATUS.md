# UltimateManager — état courant et prochaines priorités

> Ce fichier est le tableau de bord opérationnel unique. Il doit rester court et être mis à jour lorsqu'un lot est livré. La vision produit est dans [PROJECT.md](PROJECT.md), les décisions et l'architecture dans [ARCHITECTURE.md](ARCHITECTURE.md). Les anciens audits détaillés ont été consolidés ici et dans ces deux références ; l'historique Git reste disponible.

## État de référence — 31 décembre 2026

- Branche de travail : `feature/pre-playstore-hardening`. Ne pas travailler sur `develop`, ne pas créer de branche supplémentaire sans demande explicite.
- SHA de code validé : `84630dd1f77de97417c4384b00dd821dd179f503` (le HEAD courant peut inclure des commits documentaires uniquement).
- Validation de ce SHA : workflow [#52932680840](https://github.com/Ataraxys/ultimatemanager/actions/runs/52932680840) — harness SQLite/Dynamic Forms **159 PASS / 0 FAIL**, build Android Release **PASS, 0 warning, 0 error**.
- Les validations précédentes sur des SHA différents ne remplacent pas cette preuve.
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

1. Valider sur appareil Android réel les parcours de contenu Contact et AgendaHistory : plusieurs blocs déverrouillés, autosave, perte de focus, sauvegarde, abandon, retour système, PopToRoot, changement d'onglet et navigation vers carte/sélecteur.
2. Vérifier le format horaire `HH:mm` sur saisie, affichage, sauvegarde et relecture.
3. Porter les cibles tactiles réelles à 48 dp ; compléter les libellés sémantiques et les tests d'accessibilité.
4. Coalescer les sauvegardes ZIP complètes pour éviter plusieurs snapshots sur une seule action utilisateur.
5. Découpler le fournisseur cartographique de la navigation MAUI ; clarifier la décision Google/OSM et les conditions du fournisseur.
6. Auditer les relations SQLite, les orphelins et les clés étrangères avant d'activer les contraintes.
7. Prototyper CollectionView uniquement après profilage et validation des gestes, du focus et du drag/drop.
8. Concevoir une restauration complète transactionnelle avant de présenter l'export comme une solution de reprise.

## Règle de mise à jour

À chaque livraison, mettre à jour uniquement :
- l'état réellement observé et le SHA du code ;
- les critères terminés avec preuves exactes ;
- les risques restants et le prochain lot prioritaire.

Ne pas recopier ici l'historique complet des commits, les anciens plans de mission ou les rapports d'agents. Ces éléments appartiennent à l'historique Git, pas au contexte permanent des agents.
