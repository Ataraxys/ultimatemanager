# Recommandations officielles UX et ingénierie — UltimateManager

**Statut :** recommandations validées par le propriétaire produit le 25 décembre 2026.  
**Portée :** critères transversaux pour l'évolution de l'application ; ne remplacent pas les règles métier existantes.  
**Règle :** ne pas copier une interface de plateforme. Appliquer les principes officiels à l'identité et aux usages d'UltimateManager.

## Positionnement à préserver

UltimateManager est un espace de travail professionnel local-first permettant de gérer des contacts et de construire librement leurs fiches : pages, blocs, champs autonomes et listes. La personnalisation doit être puissante mais simple à comprendre. Les recommandations de navigation, de responsive et de design ne doivent pas transformer l'application en CRM standard ni introduire des modules hors périmètre.

## 1. Drag-and-drop et réorganisation

### Fondations natives

- MAUI fournit `DragGestureRecognizer`, `DropGestureRecognizer`, `DragStarting`, `DragOver`, `DragLeave`, `Drop` et `DropCompleted`.
- Android fournit `View.DragShadowBuilder` pour personnaliser l'aperçu natif. Quand cela fonctionne sur appareil, utiliser la vue native correspondant à la carte entière plutôt que la poignée seule.
- Conserver un coordinateur de session unique, les identifiants stables de source et les règles métier de destination.

### Critères UX

- L'aperçu doit montrer la carte entière, être distinct du fond et rester lisible.
- **Ne pas afficher de grandes bandes ou cases de dépôt permanentes.** Le modèle visuel cible est un réordonnancement « lift, hover, place » : la carte saisie se détache du flux, suit le doigt sous forme de carte flottante/ghost, et la liste réorganise visuellement l'espace pour montrer où elle va se placer.
- L'emplacement cible est indiqué par un marqueur d'insertion fin et animé (ligne/repère avec accent visuel), accompagné d'un léger déplacement des éléments voisins pour ouvrir l'espace. Le marqueur peut prendre la forme d'un placeholder de carte lorsque cela rend l'emplacement plus clair.
- Les hit targets peuvent être invisibles et plus larges que le marqueur visuel : la précision visuelle ne doit pas réduire la facilité tactile. La détection choisit l'intervalle avant/après le centre de la carte la plus proche.
- Ne montrer qu'une destination valide à la fois. Une cible invalide ne doit pas ressembler à un emplacement accepté.
- Au relâchement, animer la carte vers sa position finale ; en cas d'annulation, la ramener à sa position de départ.
- L'auto-scroll est progressif, déclenché par proximité des bords et ne fait pas sauter les cibles.
- Les animations doivent rester sobres, rapides et désactivables si l'utilisateur préfère la réduction des animations.
- Un dépôt invalide ou une annulation ne modifie pas la structure.
- Le dépôt accepté constitue une seule opération structurelle atomique.
- La persistance est confirmée avant d'afficher un état de succès ; en cas d'échec, l'ordre précédent est conservé ou restauré.
- Le drag-and-drop reste un moyen direct de réorganisation, mais une alternative accessible « Déplacer vers… » doit permettre de choisir la page et la position. Ne pas remplacer le geste principal par des flèches haut/bas.

### Règles produit actuelles

- Bloc : déplacement au niveau page, entre blocs.
- Champ autonome : déplacement au niveau page, entre éléments autonomes.
- Champ appartenant à un bloc : déplacement dans son bloc uniquement.
- Aucun dépôt sur le corps d'une carte.
- Aucun déplacement inter-blocs sans nouvelle décision explicite.
- Pendant la réorganisation, les contrôles d'édition ne doivent pas intercepter le geste.

## 2. Éditeur de structure et templates

- Trois catégories d'ajout explicites : Bloc, Champ autonome, Liste.
- Agenda est un type de Liste, jamais un champ non éditable.
- Présenter les types après le choix de catégorie, plutôt qu'un menu plat et surchargé.
- Afficher les propriétés en contexte de l'élément sélectionné.
- Prévisualiser le rendu réel, pas seulement la définition abstraite.
- Annuler/rétablir toutes les mutations structurelles importantes.
- Avant propagation d'un template, montrer un aperçu des changements et expliquer la conservation des valeurs.
- Ne jamais faire correspondre deux champs uniquement sur leur libellé ; utiliser identité stable et règles de compatibilité typées.

## 3. Responsive et navigation

Android recommande les Window Size Classes et une adaptation basée sur la largeur réelle de la fenêtre. Fluent recommande une hiérarchie visuelle, une navigation claire et l'usage raisonné de l'espace.

Application :
- téléphone : navigation compacte et parcours séquentiels ;
- tablette : densité et disposition adaptées, éventuellement liste/détail ;
- Windows/grands écrans : navigation latérale si elle améliore le parcours, liste/détail et éditeur à deux zones lorsque l'espace le permet ;
- garder une logique métier commune, adapter la présentation et les interactions propres à la plateforme ;
- vérifier redimensionnement, orientation, DPI, taille de texte et clavier.

Ne pas imposer une navigation latérale ni une vue en deux panneaux sur tous les écrans.

## 4. Formulaires, feedback et accessibilité

- Adapter le clavier et la validation au type de champ.
- Valider au bon moment ; ne pas interrompre prématurément la saisie.
- Conserver les brouillons lors d'une navigation vers une carte, un document ou un sélecteur.
- Présenter des états de chargement, enregistrement, enregistré, échec et absence de données.
- Ne jamais afficher « enregistré » avant confirmation effective.
- Donner des descriptions sémantiques aux contrôles iconographiques, maintenir un ordre de focus logique, prendre en charge le clavier et TalkBack, assurer contraste et taille tactile.
- Aucun geste caché ne doit être le seul moyen d'accomplir une action essentielle.

## 5. Performance

Audit détaillé de l'éditeur et des options de virtualisation : `docs/02-roadmap/EDITOR_PERFORMANCE_AUDIT.md`. Ce document décrit l'arbre visuel actuel, les références Microsoft, les options de migration et le protocole de mesure. Le diagnostic reste une hypothèse tant qu'il n'a pas été mesuré sur Android.


- Utiliser `CollectionView` pour les collections longues qui nécessitent défilement/virtualisation.
- Réserver `BindableLayout` aux petites collections adaptées et non virtualisées.
- Ne pas remplacer aveuglément les collections de l'éditeur : les cibles de drag doivent rester stables.
- Utiliser les bindings compilés lorsque les types et templates le permettent.
- Mesurer sur appareils réels : démarrage, ouverture de fiche, recherche, autosave, mémoire, fluidité du drag.
- Ne déclarer un gain que sur la base de mesures comparables avant/après.

## 6. Local-first, données et sécurité

- Les opérations métier essentielles doivent fonctionner hors ligne.
- Les services distants ne doivent pas bloquer la consultation et la modification des données locales.
- Séparer données durables et cache.
- Les sauvegardes doivent inclure les données et fichiers nécessaires, être vérifiées et restaurables de façon transactionnelle et réversible.
- Les logs ne doivent pas exposer les données personnelles.
- Évaluer le chiffrement au repos des bases et archives avec une gestion de clés adaptée.

## 7. Pistes produit futures — non bloquantes

Après stabilisation de l'éditeur, des sauvegardes, de la persistance et des parcours métier :
- détection assistée des doublons ;
- timeline d'activité du contact ;
- actions en masse ;
- recherche globale locale indexée ;
- accueil personnalisable ;
- bibliothèque de templates enrichie.

Ces propositions ne sont pas des exigences pour la première livraison Android.

## 8. Références officielles

- Microsoft .NET MAUI — Drag and drop : https://learn.microsoft.com/dotnet/maui/fundamentals/gestures/drag-and-drop
- Android — Drag and drop : https://developer.android.com/develop/ui/views/touch-and-input/drag-drop
- Android — View.DragShadowBuilder : https://developer.android.com/reference/android/view/View.DragShadowBuilder
- Apple — Drag and drop HIG : https://developer.apple.com/design/human-interface-guidelines/drag-and-drop
- Android — Window size classes : https://developer.android.com/develop/ui/compose/layouts/adaptive/window-size-classes
- Microsoft Fluent 2 — Design principles : https://fluent2.microsoft.design/design-principles
- Microsoft .NET MAUI — CollectionView : https://learn.microsoft.com/dotnet/maui/user-interface/controls/collectionview
- Microsoft .NET MAUI — Compiled bindings : https://learn.microsoft.com/dotnet/maui/fundamentals/data-binding/compiled-bindings
- Microsoft .NET MAUI — Accessibility : https://learn.microsoft.com/dotnet/maui/fundamentals/accessibility
- Microsoft .NET MAUI — Performance : https://learn.microsoft.com/dotnet/maui/deployment/performance
- Microsoft .NET MAUI — SQLite : https://learn.microsoft.com/dotnet/maui/data-cloud/database-sqlite

## 9. Gouvernance

Une recommandation n'est pas considérée comme implémentée parce qu'elle est documentée ou compilée. Chaque objectif doit être relié à un comportement, des critères d'acceptation et des preuves de test. Les interactions tactiles, responsive et accessibilité nécessitent une validation sur appareil/plateforme réelle.
