# Objectifs produit — Audit UX validé

**Statut :** cahier des charges validé par le propriétaire, implémentation en cours.  
**Branche de référence :** la branche de travail explicitement autorisée dans la session Git en cours ; ne pas inscrire un nom de branche permanent ici.  
**Règle :** aucune recommandation de cet audit ne peut être considérée comme terminée sur la seule base d'un commit. Elle doit satisfaire ses critères d'acceptation et être vérifiée sur l'application.

Ce document transforme l'audit UX validé le 19 décembre 2026 en objectifs persistants du projet. Il complète la roadmap technique ; il ne la remplace pas.

## Objectif produit

Rendre UltimateManager immédiatement compréhensible et agréable à utiliser au quotidien par un professionnel : navigation évidente, actions prévisibles, écrans sobres, construction de fiches accessible sans expertise technique, absence de sauvegardes manuelles répétitives et retours visuels fiables.

Le problème principal identifié par l'audit n'est pas un bouton isolé : c'est le manque de cohérence entre les parcours, les modes d'édition, la construction des formulaires et les repères visuels. Les lots ci-dessous doivent donc être traités comme un ensemble cohérent.

## Principes non négociables

1. **Une action principale claire par écran.** Les actions secondaires sont discrètes et contextuelles.
2. **Pas de sauvegarde manuelle répétitive.** Les modifications du contenu sont enregistrées automatiquement, avec un état de sauvegarde compréhensible et une possibilité de récupération/annulation.
3. **Contenu et structure sont deux responsabilités distinctes.** Modifier les valeurs d'un contact ne modifie jamais son modèle ; modifier le modèle ne doit jamais écraser les valeurs des contacts.
4. **La structure est manipulable au doigt.** Toute insertion et tout déplacement essentiel sont accessibles par des commandes tactiles explicites et contextuelles. Le glisser-déposer peut exister comme raccourci facultatif, jamais comme unique moyen d'agir.
5. **Ne pas réinventer ce qui fonctionne.** L'agenda et les rendez-vous sont confirmés fonctionnels : améliorer leur lisibilité sans réécrire leur logique métier ni casser les parcours existants.
6. **Préserver les données et les fonctions existantes.** Exports, sauvegardes externes, import, rendez-vous, templates et données historiques doivent rester compatibles.
7. **Les outils sont secondaires.** Ils ne doivent pas concurrencer les parcours métier principaux.

## Lots et objectifs d'acceptation

### Lot 1 — Navigation et repères

- [ ] Organiser la navigation autour des usages métier : Contacts, Groupes, Activités et Agenda, selon la disponibilité réelle des modules.
- [ ] Garder les outils, paramètres, import/export et fonctions utilitaires dans un accès secondaire clairement identifiable.
- [ ] Ne pas afficher de destination vide ou trompeuse : Groupes et Activités ne deviennent des destinations actives que lorsque leurs parcours sont utilisables ; en attendant, leur statut doit être explicite.
- [ ] À l'ouverture, arriver sur le répertoire Contacts, sans écran d'accueil générique inutile.
- [ ] Uniformiser titres, marges, typographie, boutons, cartes, états vides, chargement, erreurs et confirmations.
- [ ] Chaque écran présente une action principale identifiable ; les actions secondaires sont placées au plus près de l'élément concerné.

**Acceptation :** un nouvel utilisateur peut identifier sans explication où retrouver ses contacts, accéder à l'agenda et trouver les outils secondaires. Aucun bouton concurrent ou décoratif ne détourne du parcours principal.

### Lot 2 — Répertoire Contacts

- [ ] Améliorer la recherche pour qu'elle soit immédiate, tolérante et cohérente avec les informations réellement indexées.
- [ ] Rechercher en saisissant librement un nom ou un tag ; la recherche doit porter sur les deux sans obliger à choisir une valeur exacte.
- [ ] Proposer les tags existants sous forme de filtres visuels sélectionnables (chips), pas dans un Picker technique ; rendre la suppression des filtres évidente.
- [ ] Ajouter un tri compréhensible et prévisible (nom, récemment modifié, et critères réellement disponibles).
- [ ] Clarifier les actions sur un contact : ouvrir, modifier, appeler/contacter si disponible, supprimer avec confirmation.
- [ ] Conserver un état vide utile, un indicateur de chargement et un retour d'erreur compréhensible.
- [ ] Garder l'ajout de contact évident, sans multiplier les boutons + concurrents.

**Acceptation :** l'utilisateur peut retrouver un contact dans un répertoire volumineux, réduire la liste par filtre, changer son ordre et accéder à ses actions sans chercher dans plusieurs menus. Les critères de recherche/tri ne doivent pas promettre des champs non indexés.

### Lot 3 — Fiche Contact : consultation et édition du contenu

- [ ] Avoir un rendu cohérent entre consultation et modification ; seuls les contrôles d'édition changent.
- [ ] Le bouton « Modifier » active exclusivement l'édition du contenu ; le crayon ouvre l'édition de structure.
- [ ] Enregistrer automatiquement les changements après une courte temporisation et avant de quitter l'écran, sans bouton « Enregistrer » permanent.
- [ ] Afficher un indicateur discret mais fiable : modification en cours, sauvegarde, enregistré, échec.
- [ ] Terminer explicitement la session d'édition avec « Terminer » : attendre la dernière sauvegarde, vérifier son succès, puis revenir en consultation.
- [ ] Proposer « Annuler » pour restaurer l'état présent au début de la session d'édition, même si certaines modifications ont déjà été autosauvegardées.
- [ ] En cas d'échec, ne jamais afficher « enregistré » ni fermer la session ; conserver les changements récupérables et proposer une reprise.
- [ ] Éviter les dialogues de confirmation à chaque modification ; réserver les confirmations aux opérations destructrices ou ambiguës.
- [ ] Vérifier les types de champs : texte, texte long, case à cocher, date, liste, téléphone, email, adresse/coordonnées, document et rendez-vous.
- [ ] Les actions téléphone, email, carte, document et rendez-vous doivent être contextuelles au champ concerné.

**Acceptation :** une modification simple est persistée sans bouton Enregistrer, survit à la navigation et à la réouverture, et son état est compréhensible. « Terminer » ferme la session uniquement après confirmation de la dernière sauvegarde ; « Annuler » restaure les valeurs de début de session, y compris celles déjà persistées par autosave. Une panne de sauvegarde ne provoque ni perte silencieuse ni faux succès. Les valeurs et la structure restent séparées.

### Lot 4 — Éditeur de structure et construction des fiches

- [ ] Rendre le mode structure immédiatement reconnaissable et distinct du mode contenu.
- [ ] Insérer un élément exactement à l'endroit choisi : un bouton d'ajout contextuel apparaît entre les éléments et après le dernier élément, sans obliger à remonter en haut de la fiche.
- [ ] Ouvrir depuis ce point d'insertion un panneau inférieur tactile présentant les types de champs et les actions de création de bloc ; éviter les chaînes de menus et dialogues techniques.
- [ ] Ajouter un champ dans le bloc choisi ou comme champ indépendant, selon le contexte explicite de l'utilisateur.
- [ ] Ajouter un bloc à la position choisie, y compris après un bloc existant, et non systématiquement en fin de page.
- [ ] Déplacer un bloc ou un champ par une action « Déplacer » accessible depuis son menu contextuel ; choisir la page et la position cible avec des commandes tactiles explicites.
- [ ] Permettre de déplacer un bloc ou un champ indépendant entre pages sans modifier ses identifiants ni les valeurs du contact ; les champs appartenant à un bloc restent dans leur bloc.
- [ ] Le glisser-déposer peut être conservé comme raccourci facultatif uniquement après validation tactile Android et iOS ; aucune opération essentielle ne doit en dépendre.
- [ ] Placer un bouton + d'ajout de page directement à côté des onglets de pages.
- [ ] Supprimer la palette horizontale permanente située au-dessus du formulaire : les outils d'ajout apparaissent à l'endroit où l'utilisateur souhaite agir.
- [ ] Corriger le contraste de la page sélectionnée : l'onglet actif doit être immédiatement reconnaissable dans tous les thèmes.
- [ ] Clarifier visuellement la différence entre un bloc (groupe de champs) et un champ indépendant.
- [ ] Réduire les actions visibles en permanence ; afficher modifier, supprimer, enregistrer comme modèle et autres actions dans le contexte de l'élément.
- [ ] Permettre de modifier un champ directement depuis son crayon (nom, type, options et propriétés pertinentes), sans mode global ambigu.
- [ ] Simplifier le parcours de création et de modification des templates ; éviter de demander des décisions techniques inutiles.
- [ ] Fournir un aperçu fidèle du rendu réel du template, pas uniquement une liste abstraite de définitions.
- [ ] Autoriser les champs et blocs sans libellé ; leur identité repose sur un ID stable. Les libellés vides ou dupliqués ne doivent jamais bloquer création, déplacement, sauvegarde, rechargement, duplication ou application de template.
- [ ] Préserver les valeurs des contacts lors de toute évolution de structure, avec règles explicites pour les changements de type et suppressions.

**Acceptation :** un utilisateur peut créer une fiche complète, ajouter pages/blocs/champs à la position voulue, déplacer les éléments par commandes tactiles explicites, prévisualiser le résultat, enregistrer un template et appliquer le template sans perdre les valeurs existantes. Le glisser-déposer n'est qu'un raccourci optionnel. Chaque action a un résultat visuel évident.

### Lot 5 — Cohérence visuelle et réduction de la charge cognitive

- [ ] Réduire les actions simultanément visibles et les libellés techniques.
- [ ] Employer des libellés orientés utilisateur et cohérents d'un écran à l'autre.
- [ ] Uniformiser les états actif/inactif, sélectionné, verrouillé, lecture seule, erreur et sauvegarde.
- [ ] Éviter les champs qui ressemblent à des zones éditables lorsqu'ils sont en consultation.
- [ ] Rendre les zones tactiles confortables et les gestes découvrables ; ne pas dépendre d'un geste caché pour une action essentielle.
- [ ] Ajouter des confirmations uniquement là où elles protègent réellement contre une perte ou une action irréversible.
- [ ] Vérifier les thèmes clair/sombre et les thèmes de couleur existants.

**Acceptation :** chaque écran expose une hiérarchie visuelle stable, les éléments interactifs sont identifiables, les états sont perceptibles et les actions essentielles restent accessibles sans geste caché.

### Lot 6 — Agenda : lisibilité sans régression

- [ ] Conserver le fonctionnement actuel de l'agenda et des rendez-vous.
- [ ] Distinguer visuellement les jours du mois courant des jours affichés en débordement du mois précédent/suivant.
- [ ] Rendre la date sélectionnée, aujourd'hui et les jours avec rendez-vous clairement différenciables entre eux.
- [ ] Conserver la navigation mensuelle, le retour à aujourd'hui, la liste des rendez-vous et l'ouverture d'une fiche liée.
- [ ] Préserver le format horaire 24 h et les notifications/rappels déjà configurés.
- [ ] Ne pas refondre l'agenda métier sans nouvel audit et validation explicite.

**Acceptation :** l'utilisateur comprend immédiatement le mois courant, la date sélectionnée, aujourd'hui et les rendez-vous, sans confusion sur les jours adjacents. Les scénarios agenda existants continuent de passer.

### Lot 7 — Préservation, qualité et validation réelle

- [ ] Préserver import/export, sauvegarde locale et sauvegarde externe ; aucune simplification UX ne doit supprimer une capacité existante.
- [ ] Ajouter des tests de régression pour recherche, filtres, tri, navigation, modes d'édition, autosave, annulation/récupération, structure, templates et agenda.
- [ ] Tester les migrations et la conservation des valeurs sur des données historiques représentatives.
- [ ] Exécuter le harness SQLite et le build Android Release sur le HEAD exact de la branche.
- [ ] Tester les parcours tactiles sur Android réel ou émulateur : glisser-déposer pages/blocs/champs, édition, navigation pendant une sauvegarde et reprise après erreur.
- [ ] Vérifier les thèmes clair/sombre et les différentes tailles d'écran.
- [ ] Ne déclarer un lot terminé qu'avec les preuves de test correspondantes et une revue UX du parcours complet.

**Acceptation :** aucun lot n'est « terminé » sur la seule base d'une compilation ou de la présence de contrôles XAML. Les scénarios utilisateur et la conservation des données sont vérifiés.

## Ordre de réalisation retenu

1. **Fondations UX :** navigation, repères, cohérence des modes et états d'écran.
2. **Fiche et moteur de construction :** autosave fiable, distinction contenu/structure, éditeur tactile et templates.
3. **Répertoire et organisation :** recherche, filtres, tri et actions contextuelles.
4. **Finition :** cohérence visuelle, agenda, accessibilité et validation multi-écrans.

Les lots peuvent être développés en sous-étapes techniques, mais les critères d'acceptation restent ceux de ce document. L'ordre ne permet pas de déclarer oubliées les recommandations des lots ultérieurs.

## Règle de gouvernance des audits validés

Lorsqu'un audit est validé par le propriétaire :

1. ses conclusions deviennent des objectifs persistants dans ce document ou un document dédié lié depuis la roadmap ;
2. chaque recommandation est transformée en tâche vérifiable et en critère d'acceptation ;
3. les objectifs sont classés par priorité, dépendances et risques ;
4. l'état est suivi explicitement : À faire, En cours, Implémenté non vérifié, Vérifié, Bloqué ;
5. chaque changement de statut cite le commit et les tests/preuves correspondants ;
6. aucun objectif validé n'est retiré, réduit ou remplacé sans décision explicite du propriétaire ;
7. avant chaque nouvelle mission, l'orchestrateur relit les objectifs validés et sélectionne le prochain objectif non terminé ;
8. après chaque lot, un rapport compare les critères d'acceptation aux résultats observés et met à jour ce document.

**Cette règle s'applique à tous les audits futurs du projet, pas uniquement à l'audit UX.**


## Décision complémentaire validée — refonte de l'éditeur tactile (19 décembre 2026)

Le propriétaire a validé le nouvel audit UX après constat que le drag-and-drop de l'éditeur ne fonctionne pas sur l'émulateur et que la palette horizontale placée en haut de la fiche est mal positionnée. Cette décision précise et remplace les critères d'interaction du Lot 4 qui reposaient sur le drag-and-drop obligatoire ; les anciens critères restent conservés dans l'historique Git. La décision complémentaire du 25 décembre 2026 privilégie le modèle « lift → hover → place » décrit dans le référentiel officiel, sans obligation de grandes zones d'insertion visibles.

### Objectifs complémentaires obligatoires

- [ ] Retirer la palette d'ajout permanente située avant le contenu de la fiche.
- [ ] Fournir un point d'insertion contextuel après chaque bloc et après le dernier élément visible.
- [ ] Ouvrir un panneau inférieur depuis ce point d'insertion, avec les types de champs et la création de bloc.
- [ ] Conserver le contexte d'insertion : ajouter un champ dans le bloc choisi, créer un champ indépendant ou insérer un bloc à cet emplacement.
- [ ] Permettre le déplacement sans drag-and-drop obligatoire : menu « Déplacer », choix de la page, puis position d'insertion.
- [ ] Réutiliser les mêmes principes et comportements dans l'éditeur de modèles.
- [ ] Supprimer ou désactiver les anciens gestes obligatoires et les contrôles redondants lorsque le nouveau parcours les remplace.
- [ ] Vérifier sur Android tactile l'ajout au milieu et en fin de fiche, l'ajout de champ dans un bloc, le déplacement intra-page et inter-pages, puis la conservation des données après fermeture/réouverture.

**Priorité : P0.** Cette refonte est prioritaire sur les finitions visuelles. Les opérations de structure doivent rester compatibles avec les transactions SQLite, les IDs existants, les valeurs dynamiques, les sauvegardes et les templates privés par contact.


## Recommandations officielles transversales — validées le 25 décembre 2026

Ces recommandations complètent les lots précédents. Elles s'appliquent à l'ensemble des écrans et parcours, sans dénaturer le positionnement d'UltimateManager comme espace de travail professionnel personnalisable.

### Interaction et réorganisation

- [ ] Privilégier un réordonnancement moderne « lift → hover → place » : carte entière soulevée et flottante, espace/placeholder dynamique, voisins animés, hit targets discrètes, auto-scroll maîtrisé et retour animé sans mutation en cas d'annulation. Ne pas imposer de grandes zones d'insertion visibles si un feedback spatial plus naturel est plus clair.
- [ ] Fournir une alternative accessible « Déplacer vers… » avec choix de page et position. Le drag-and-drop n'est pas l'unique moyen d'effectuer une opération structurelle.
- [ ] Le dépôt est une opération atomique ; la structure et les valeurs restent intactes en cas d'échec.
- [ ] Valider les interactions natives sur appareils Android réels ; ne pas conclure sur la seule compilation.

### Éditeur et templates

- [ ] L'ajout passe par trois catégories explicites : Bloc, Champ autonome, Liste. Agenda est un type de Liste, jamais un champ non éditable.
- [ ] Les propriétés sont contextuelles à l'élément sélectionné ; l'aperçu reflète le rendu réel.
- [ ] L'historique Annuler/Rétablir couvre toutes les mutations structurelles importantes.
- [ ] Avant application d'un template, présenter un aperçu des changements structurels et des règles de conservation des valeurs. Ne jamais apparier des champs uniquement sur leur libellé.

### Adaptation multi-écrans

- [ ] Adapter la présentation aux classes de largeur disponibles : navigation compacte sur téléphone, vues plus denses et éventuellement liste/détail côte à côte sur grand écran.
- [ ] Garder une seule logique métier multiplateforme et adapter uniquement la présentation et les interactions propres à la plateforme.
- [ ] Vérifier redimensionnement Windows, orientations, densités et tailles de texte.

### Formulaires, feedback et accessibilité

- [ ] Adapter le clavier et la validation au type de champ ; éviter les validations prématurées et conserver les brouillons lors des navigations vers cartes ou sélecteurs.
- [ ] Afficher des états de chargement, sauvegarde, succès et erreur exacts. Aucun faux succès si la persistance n'est pas confirmée.
- [ ] Fournir descriptions sémantiques, navigation clavier/focus, compatibilité TalkBack, contrastes et zones tactiles confortables.
- [ ] Les gestes cachés ne doivent jamais être le seul moyen d'accéder à une action essentielle.

### Performance et qualité

- [ ] Utiliser CollectionView pour les collections longues qui nécessitent virtualisation ; réserver BindableLayout aux petites collections adaptées.
- [ ] Activer les bindings compilés là où ils sont compatibles.
- [ ] Mesurer démarrage, ouverture de fiche, recherche, autosave, mémoire et fluidité du drag sur appareil réel avant de déclarer un gain.
- [ ] Préserver le fonctionnement local-first hors ligne pour les opérations essentielles.

### Évolutions produit proposées, non bloquantes pour la première livraison

- [ ] Détection et rapprochement assisté des contacts en doublon.
- [ ] Timeline d'activité du contact, sans dupliquer les données sources des rendez-vous et autres modules.
- [ ] Actions en masse avec aperçu, confirmation et tests d'isolation Workspace.
- [ ] Recherche globale indexée dans les données locales.
- [ ] Accueil personnalisable et bibliothèque de templates enrichie.

**Règle de priorité :** ces évolutions ne doivent pas retarder la stabilisation, les tests et la livraison de la version Android initiale. Elles sont planifiées après fiabilité de l'éditeur, autosave, persistance, agenda et communication.
