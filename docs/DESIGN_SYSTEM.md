# UltimateManager — charte graphique et système de couleurs

> **Source de vérité visuelle obligatoire** pour toutes les interfaces MAUI, tous les modules et tous les agents. Toute nouvelle interface ou modification visuelle doit respecter ce document. En cas d'écart entre une vue et cette charte, corriger la vue ou proposer explicitement une évolution de la charte ; ne pas créer une couleur locale arbitraire.

## 1. Intention visuelle

UltimateManager doit être professionnel, lisible, calme et immédiatement compréhensible. L'application peut disposer d'une palette riche, mais ne doit pas afficher toutes ses couleurs simultanément.

Principes :
- Les surfaces et contenus restent majoritairement neutres.
- Les couleurs identifient une fonction ou une catégorie, jamais une décoration gratuite.
- La même fonction garde la même couleur dans tous les écrans.
- Une couleur vive sert d'accent ; sa variante douce sert aux surfaces teintées.
- Éviter les cartes entièrement saturées, les dégradés décoratifs et les accents concurrents.
- La couleur ne doit jamais être le seul moyen de transmettre une information : ajouter libellé, icône, forme ou état accessible.

## 2. Couleurs d'identité des modules

Ces six couleurs sont stables à l'échelle de toute l'application. Elles identifient les domaines fonctionnels dans la navigation, les titres, les icônes de module, les repères et les états sélectionnés.

| Module | Accent | Fond doux |
|---|---|---|
| Contact | `#2878F0` | `#EAF2FF` |
| Groupe | `#8B5CF6` | `#F1EBFF` |
| Activité | `#F97360` | `#FFF0EC` |
| Agenda | `#0F9F91` | `#E5F8F5` |
| Documents | `#C88708` | `#FFF5DD` |
| Statistiques | `#DB4B91` | `#FCECF4` |

Règles d'emploi :
- Utiliser l'accent pour les icônes et titres de module, indicateurs de sélection, petits traits, bordures ciblées et actions explicitement propres au module.
- Utiliser le fond doux pour badges de contexte, surfaces secondaires et sélections non dominantes.
- Ne pas teinter automatiquement chaque bouton, chaque champ ou chaque carte avec la couleur du module.
- Dans une page de détail, le module donne le repère principal ; les composants internes restent neutres sauf s'ils portent une autre information sémantique.
- Le bleu Contact ne doit pas être utilisé comme couleur universelle par défaut lorsque le composant appartient clairement à un autre module.

## 3. Couleurs fonctionnelles et d'état

Ces couleurs ont un sens universel et ne changent jamais selon le module.

| Sens | Couleur |
|---|---|
| Succès | `#18794E` |
| Avertissement | `#A65A00` |
| Information | `#245FC4` |
| Danger / erreur | `#B42318` |
| État neutre | `#64748B` |

Réserver ces couleurs aux confirmations, erreurs, alertes, statuts et feedbacks. Ne pas employer le vert Succès comme couleur d'identité d'un module, ni le rouge Danger comme simple accent décoratif.

## 4. Palette catégorielle des visualisations

Palette réservée aux graphiques, séries, catégories de données et comparaisons multicolores. Elle ne remplace jamais les couleurs d'identité ou d'état.

| Token | Couleur |
|---|---|
| DataSeries01 | `#2878F0` |
| DataSeries02 | `#8B5CF6` |
| DataSeries03 | `#0F9F91` |
| DataSeries04 | `#D97706` |
| DataSeries05 | `#DB4B91` |
| DataSeries06 | `#64748B` |
| DataSeries07 | `#16A34A` |
| DataSeries08 | `#0E7490` |

Ordre stable : attribuer les couleurs dans cet ordre aux séries distinctes d'un même graphique. Garder la même correspondance entre légende et données. Si une catégorie persistante nécessite une couleur durable, son attribution doit être stockée par ID de catégorie, jamais déduite d'un libellé modifiable.

## 5. Couleurs des tags

Les tags disposent d'une palette indépendante de dix couples fond/texte, définis par les tokens `Tag01Background/Foreground` à `Tag10Background/Foreground` dans `Resources/Styles/Colors.xaml`.

- Une couleur de tag est indépendante du module et du statut.
- Une même identité de tag doit conserver la même couleur dans toutes les vues.
- L'attribution automatique actuelle peut être déterministe ; ne pas utiliser l'index d'affichage, l'ordre de la liste ou la position visuelle.
- Une future attribution manuelle doit être persistée par ID stable du tag.
- Le contraste texte/fond doit rester lisible.

## 6. Fondations neutres et hiérarchie

Tokens de base actuellement définis dans `Resources/Styles/Colors.xaml` :

- Fond de page : `PageBackground #F6F8FC`.
- Surface principale : `Surface #FFFFFF`.
- Surface secondaire : `SurfaceAlt #F0F4FA`.
- Texte principal : `TextPrimary #182235`.
- Texte secondaire : `TextSecondary #66758B`.
- Bordure : `Border #E2E8F0`.

Hiérarchie recommandée :
1. Fond neutre de page.
2. Cartes/surfaces blanches ou légèrement teintées, avec bordure discrète.
3. Texte principal sombre, texte secondaire atténué.
4. Un accent de module par zone fonctionnelle.
5. Couleurs multiples uniquement lorsqu'elles distinguent réellement plusieurs catégories ou séries.

## 7. Icônes, boutons et composants

- Les icônes de navigation et d'identité de module reprennent l'accent du module concerné.
- Les icônes d'action génériques (retour, fermer, menu, ajouter, rechercher, modifier) restent neutres, sauf état actif ou danger explicite.
- Les icônes de suppression utilisent Danger uniquement lorsque l'action est destructive ; ne pas colorer toutes les icônes en vert ou avec l'accent global.
- Les boutons primaires utilisent le token sémantique prévu par leur action et le contexte ; les boutons secondaires restent neutres.
- Les contrôles désactivés utilisent les tokens Disabled/Neutral, jamais une couleur vive.
- Les états sélectionnés, focus clavier et focus accessibilité doivent être visibles sans dépendre uniquement de la couleur.

## 8. Accessibilité et validation

- Viser WCAG 2.2 AA : contraste minimum 4,5:1 pour le texte courant, 3:1 pour le grand texte et les composants/indicateurs graphiques pertinents.
- Vérifier les couleurs sur fond clair et sombre si le mode sombre est introduit.
- Vérifier daltonisme, niveaux de gris, zoom, TalkBack et Voice Access.
- Ne pas supposer qu'une paire fond/texte est conforme : mesurer le contraste réel de chaque combinaison utilisée.
- Les graphiques doivent aussi distinguer les séries par libellé, motif, marqueur ou forme lorsque nécessaire.
- Toute nouvelle couleur ou tout nouveau token doit être ajouté ici et dans le dictionnaire de ressources, avec une justification sémantique.

## 9. Implémentation

- Dictionnaire canonique des tokens MAUI : `Resources/Styles/Colors.xaml`.
- Les vues consomment les tokens partagés via StaticResource/DynamicResource ; éviter les codes hexadécimaux en ligne dans XAML/C#.
- Ne pas dupliquer une couleur existante sous un nouveau nom.
- Les anciens tokens ne sont supprimés qu'après migration de tous leurs usages.
- Avant de déclarer la charte complètement appliquée, rechercher les couleurs codées en dur, les icônes SVG aux couleurs embarquées, les styles locaux concurrents et les écrans oubliés.
- Toute modification de charte doit mettre à jour ce document, le dictionnaire de tokens et les références dans AGENTS.md/PROJECT.md si nécessaire.

## 10. Cohérence des zones, destinations et composants interactifs

Les zones de destination (page, bloc, emplacement avant/après/fin), les onglets, les cartes et les panneaux de sélection doivent appartenir à un même langage visuel. Une même fonction ne doit jamais changer de forme, de dimensions, de rayon, d'espacement ou de hiérarchie selon l'écran qui l'affiche.

Règles :
- Réutiliser le même composant ou le même style partagé pour les mêmes concepts dans ClientDetailsPage, ClientEditPage, les éditeurs de modèles et les autres modules.
- Les onglets de page ont le même gabarit, la même hauteur tactile, le même rayon, le même espacement, les mêmes états sélectionné/non sélectionné et les mêmes règles de texte dans les modes consultation et édition.
- Les zones de destination affichent une géométrie stable : dimensions et marges constantes, rayon identique, bordure et fond issus de tokens partagés. Ne pas créer un style spécifique par type d'élément déplacé.
- États visuels à définir une seule fois : normal, survol/focus, sélectionné, destination disponible, destination active, destination incompatible/désactivée et erreur. Un état identique doit avoir la même apparence partout.
- Destination disponible : fond doux du contexte ou surface neutre, bordure discrète. Destination active : accent du module/context, contraste texte suffisant et indication non uniquement chromatique. Destination incompatible : désactivée et explicitement non interactive, jamais présentée comme une cible valide.
- Les libellés, icônes, alignements, espacements, zones tactiles et animations doivent rester cohérents entre les différents parcours.
- Les boîtes de dialogue et menus de choix de destination doivent utiliser le même ordre de choix, le même vocabulaire et les mêmes niveaux de confirmation. Ne pas demander une confirmation supplémentaire pour une action non destructive.
- Ne pas réintroduire du drag-and-drop : le déplacement structurel s'effectue par sélection explicite de l'élément, destination et position.
- Si une zone visuelle représente le même concept qu'une autre, extraire un composant/style partagé plutôt que recopier un XAML divergent.

## 11. Checklist obligatoire pour tout nouvel écran

- [ ] Le module propriétaire est identifié et utilise son accent stable.
- [ ] Les surfaces, textes et bordures utilisent les tokens neutres.
- [ ] Les couleurs d'état sont réservées à leur sens fonctionnel.
- [ ] Les couleurs de visualisation ne servent qu'aux catégories/séries.
- [ ] Les tags gardent une couleur cohérente par identité.
- [ ] Les icônes SVG n'introduisent pas de couleur concurrente non documentée.
- [ ] Les contrastes et les états focus sont vérifiés.
- [ ] Aucune couleur arbitraire n'a été ajoutée directement dans la vue.
