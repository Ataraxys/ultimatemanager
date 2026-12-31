---
applyTo: "**/*Tests/**/*.cs,**/*.Tests.cs,**/test/**/*.cs"
---

## Tests d'identité et de libellés dynamiques
- Vérifier que chaque bloc/champ est relié par son ID stable, jamais par son nom/libellé.
- Couvrir les libellés vides, composés d'espaces et dupliqués ; aucun ne doit empêcher la création ni provoquer de collision.
- Tester View déverrouillé et Edit avec les mêmes types et objets : ajout sans saisie de libellé, sauvegarde, navigation/rechargement et conservation de la valeur par FieldId.
- Couvrir réorganisation, duplication/copie, application de template et sauvegarde/restauration en vérifiant les relations par ID.
- Tester séparément le libellé (métadonnée facultative) et la valeur du champ (donnée du contact).
- Pour les crashes tactiles, les tests automatisés et la compilation ne remplacent pas la validation Android runtime ; attendre une CI verte avant de solliciter un test manuel utilisateur.

# Règles de test

- Tester les invariants métier et les cas d’utilisation sans dépendre de MAUI lorsque cela n’est pas nécessaire.
- Tester explicitement l’isolation entre Workspaces.
- Couvrir les migrations sur une base représentative des données existantes.
- Vérifier les transactions, annulations, erreurs et reprises après échec.
- Tester séparément la structure des templates et les valeurs des fiches.
- Tester la provenance canonique `SourceFieldDefinitionId` à travers création, clone, publication d'un template privé et au moins deux générations de propagation.
- Tester qu'un champ renseigné absent du template cible ou dont le type change bloque la transaction sans modifier template ni valeur.
- Tester les anciens clones sans provenance : aucun rapprochement par libellé ; échec fermé et données conservées.
- Couvrir les champs autonomes autant que les champs appartenant à un bloc.
- Ajouter un scénario de non-régression pour chaque perte de données potentielle identifiée dans `docs/01-architecture/ARCHITECTURE.md` et `docs/01-architecture/DATABASE_DESIGN.md`.
- Pour la Mission 1, reporter séparément les tests passants, échouants et bloqués dans `docs/03-missions/01-sqlite-security/TEST_PLAN.md` et `IMPLEMENTATION_REPORT.md`.
- Ne pas considérer une simple compilation comme une preuve de conformité fonctionnelle.


## Tests de parcours complets — obligation pour toute évolution de fiche

Pour toute modification touchant les fiches contact, rendez-vous, cadenas, barre d'action, éditeur de structure ou sauvegarde, ajouter/adapter des tests qui couvrent les transitions de bout en bout :
- état initial en consultation : aucune action de sauvegarde injustifiée ;
- premier changement : état dirty détecté et commandes visibles uniquement au bon moment ;
- plusieurs blocs déverrouillés : un seul snapshot initial et aucune perte de changements ;
- sauvegarde : une seule voie d'écriture, persistance vérifiée, état dirty remis à false et message de succès ;
- annulation : restauration des valeurs et de la structure attendues sans navigation/fermeture involontaire ;
- échec : état dirty conservé, erreur visible et possibilité de réessayer ;
- navigation/changement de page/réouverture : aucun changement perdu ni sauvegarde en double ;
- mêmes scénarios sur contact et rendez-vous lorsque le comportement est partagé.

Les tests doivent vérifier les effets persistés, pas uniquement les propriétés UI ou les appels de méthodes. Pour les composants MAUI, compléter les tests de ViewModel par une revue XAML des bindings et une validation Android runtime lorsque l'interaction tactile ou la navigation est concernée.


## Tests agenda — session, groupes et valeurs dynamiques

Ajouter/maintenir des tests de régression qui vérifient les effets persistés pour les rendez-vous :

- Dirty immédiat après modification d'une cellule Comments, Report ou Url, avant l'appel à la sauvegarde.
- Une valeur dynamique ne doit pas être masquée par une propriété historique non synchronisée lors de `RefreshDirty`.
- Baseline unique conservée lors du déverrouillage successif de plusieurs blocs.
- Verrouillage de groupe indexé par BlockDefinitionId ; deux blocs de même nom, renommés ou sans libellé restent indépendants.
- Champ indépendant et champs internes : verrouillage et dirty conformes à leur périmètre.
- Sauvegarde : lecture des valeurs courantes par FieldId, persistance vérifiée, synchronisation des propriétés historiques, baseline actualisée.
- Échec de sauvegarde : valeurs conservées, dirty maintenu, erreur observable et retry possible.
- Annulation : restauration de toutes les valeurs de baseline sans fermeture involontaire.
- Navigation, changement de page, fermeture/réouverture : aucune perte ni écriture doublée.
- Champs système avec libellés vides ou dupliqués : aucune collision et aucune recherche métier par libellé.
- Régression équivalente sur les contacts lorsque le mécanisme de session est partagé.

Le test doit échouer si dirty est calculé uniquement après synchronisation effectuée par la sauvegarde : il doit être détecté dès la modification de la cellule.

