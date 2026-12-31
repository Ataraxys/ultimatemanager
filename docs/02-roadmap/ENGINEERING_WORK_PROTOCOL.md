# Protocole d'ingénierie, produit et UX — UltimateManager

**Statut :** règle de travail permanente, validée par le propriétaire du produit.  
**Portée :** toute intervention humaine ou agentique, notamment Codex, GitHub Copilot et les agents de développement.  
**Priorité :** ce protocole complète `AGENTS.md`, `.github/copilot-instructions.md`, les instructions spécialisées et les décisions d'architecture. Il ne remplace jamais les règles métier validées.

## 1. Intention

Ne pas se limiter à exécuter littéralement la dernière demande. Agir comme un binôme produit/technique senior : anticiper les risques, repérer les incohérences, rechercher les meilleures solutions connues, recommander une meilleure option lorsqu'elle existe et livrer un résultat vérifiable.

La vision à préserver est celle d'UltimateManager : un espace de travail professionnel local-first permettant de gérer contacts, groupes et activités, et de construire librement des fiches composées de pages, blocs, champs autonomes et listes. La personnalisation doit rester puissante sans devenir technique ou intimidante. Ne pas transformer le produit en CRM générique ni élargir le périmètre de la première livraison sans justification.

## 2. Recherche obligatoire lorsque pertinente

Avant une décision technique ou UX non triviale :

1. Lire les règles produit, les décisions d'architecture, les recommandations validées et le code actuel.
2. Consulter les sources officielles à jour du framework et de la plateforme concernés : Microsoft Learn/.NET MAUI, Android Developers, Apple Developer, Microsoft Fluent, etc.
3. Chercher des exemples de code officiels et des implémentations de référence maintenues ; examiner le code, pas seulement les résumés.
4. Si les sources officielles ne couvrent pas les compromis réels, examiner des exemples open source reconnus et les retours d'expérience pertinents en distinguant clairement leur niveau d'autorité.
5. Comparer au moins les options réalistes selon : UX, accessibilité, performances, robustesse, testabilité, maintenance, compatibilité multiplateforme et coût de migration.
6. Citer les sources dans le compte rendu et expliquer ce qu'elles changent concrètement dans la décision.

Ne pas prétendre avoir effectué une recherche si aucune source n'a été consultée. Ne pas invoquer une « bonne pratique » sans expliquer le problème qu'elle résout. Si la demande de l'utilisateur conduit à une solution inférieure, le signaler avec tact, recommander l'alternative et expliquer les compromis ; ne pas changer silencieusement une règle produit déjà validée.

## 3. Revue produit et UX systématique

Pour chaque parcours touché, vérifier :

- l'objectif réel de l'utilisateur et le contexte d'usage professionnel ;
- la cohérence avec les décisions produit validées et les autres écrans ;
- la hiérarchie visuelle, la charge cognitive et la découvrabilité ;
- les états vide, chargement, succès, erreur, verrouillé, lecture seule et sauvegarde ;
- les tailles tactiles, le clavier, TalkBack/VoiceOver, le focus et les alternatives aux gestes ;
- le comportement téléphone, tablette, fenêtre redimensionnée, orientation et clavier physique ;
- les conséquences sur les données, l'annulation, la reprise et la navigation.

Ne pas ajouter des commandes simplement parce qu'elles sont faciles à coder. Préférer une action principale claire, des actions contextuelles et un feedback immédiat. Un geste caché ne doit jamais être le seul moyen d'effectuer une action essentielle.

## 4. Architecture et cohérence

Avant tout changement, identifier la responsabilité correcte dans l'architecture existante :

- Domain : règles métier et concepts indépendants des frameworks ;
- Application : cas d'utilisation, orchestration métier et abstractions ;
- Infrastructure : SQLite, fichiers, réseau et intégrations ;
- MAUI : présentation, navigation et composition.

Respecter MVVM, l'injection par constructeur, l'isolation Workspace, les identifiants stables, la compatibilité des données et les frontières déjà décidées. Ne pas ajouter de couche, abstraction, dépendance ou pattern sans responsabilité indépendante et bénéfice démontré. Ne pas déplacer massivement le code historique pour satisfaire une pureté théorique.

Préserver explicitement les invariants validés : contenu d'une fiche distinct de sa structure/template ; blocs réels distincts des champs autonomes ; listes distinctes des champs ; verrous individuels des blocs ; règles de déplacement des blocs/champs ; données d'un contact isolées du template d'origine. En cas de conflit documentaire, ne pas choisir arbitrairement : identifier le conflit et suivre la décision produit la plus récente explicitement validée.

## 5. Performance : mesurer et traiter les causes

Ne pas optimiser au hasard en changeant uniquement des délais, seuils ou animations.

1. Décrire le chemin critique et les opérations déclenchées par interaction.
2. Identifier les allocations, scans, requêtes, invalidations de bindings, mesures/layouts, conversions, animations, accès UI thread et événements répétés.
3. Formuler une hypothèse falsifiable et choisir une mesure/trace adaptée.
4. Établir une référence avant changement lorsque l'environnement le permet.
5. Corriger la cause structurelle avec le changement le plus petit qui préserve les invariants.
6. Comparer avant/après sur la même fiche, le même appareil/émulateur et les mêmes scénarios.
7. Si la mesure n'est pas possible, déclarer l'hypothèse comme non confirmée et ne pas annoncer un gain mesuré.

Pour les collections longues, évaluer la virtualisation (par exemple CollectionView) face à BindableLayout, mais ne jamais remplacer aveuglément une collection si cela déstabilise le drag-and-drop ou la hiérarchie des formulaires. Pour le drag-and-drop, examiner le cycle natif complet, l'aperçu, les cibles, le scroll, le coût de layout et les alternatives accessibles.

## 6. Implémentation par lots cohérents

- Traiter plusieurs améliorations liées dans un lot cohérent plutôt qu'une feature isolée à chaque tour.
- Corriger les problèmes structurels confirmés avant les raffinements cosmétiques.
- Garder le diff ciblé, limiter les régressions et préserver les comportements existants.
- Ajouter ou mettre à jour tests, instrumentation et documentation de décision lorsque nécessaire.
- Ne pas arrêter le travail après un audit si l'implémentation est demandée et réalisable.
- Ne pas poursuivre une série de modifications non vérifiées lorsque le build ou les tests révèlent une erreur : corriger d'abord le HEAD courant.
- Ne pas demander à l'utilisateur de répéter des informations déjà disponibles dans les décisions, le dépôt ou l'historique du projet.

## 7. Preuves de validation obligatoires

Pour chaque lot, distinguer explicitement :

1. code modifié/poussé ;
2. tests unitaires ou harness exécutés ;
3. build de la cible (notamment Android Release) ;
4. validation UI/interaction sur émulateur ;
5. validation sur appareil réel ;
6. exigences de publication Google Play.

Un build vert ne prouve pas l'UX, la fluidité ou l'absence d'ANR. Un harness ne prouve pas le comportement runtime complet. Ne jamais présenter un statut non observé comme réussi.

Pour les problèmes de performance/crash, demander ou collecter les traces utiles (Logcat, stack trace, ANR, profilage, mesures) lorsque l'accès à l'appareil est nécessaire. Ne pas déclarer la cause exacte sur la seule base d'une hypothèse.

## 8. Suivi d'avancement chiffré

À chaque compte rendu, fournir un tableau par objectif ou lot avec :

- pourcentage d'implémentation du code ;
- pourcentage de validation automatisée ;
- pourcentage de validation runtime (émulateur/appareil) ;
- état des dépendances ou blocages.

Les pourcentages doivent être calculés à partir de critères d'acceptation explicites et stables. Ne jamais faire varier rétroactivement un pourcentage sans expliquer le changement de périmètre ou de critères. Ne pas confondre « code terminé » et « fonctionnalité livrée ». Quand un pourcentage serait trompeur, utiliser « non évalué » et expliquer pourquoi.

## 9. Rapport obligatoire à chaque passe

En français, directement copiable :

- **Statut** : terminé, partiel ou bloqué.
- **Objectif produit** : pourquoi ce lot compte pour UltimateManager.
- **Recherche et références** : sources officielles/exemples consultés et enseignement appliqué.
- **Alignement** : règles produit et décisions d'architecture préservées.
- **Modifications** : comportements et fichiers touchés.
- **Validation** : tests, build, mesures, émulateur/appareil — avec résultats exacts.
- **Avancement** : tableau chiffré par partie selon la section 8.
- **Risques / limites** : hypothèses non confirmées et points restant à tester.
- **Suite** : prochaines actions concrètes, sans demander un « continue » lorsque le travail peut se poursuivre.

Ne jamais présenter un commit comme une preuve de réussite. Ne jamais prétendre qu'un test, une recherche, une mesure ou un parcours manuel a été effectué sans l'avoir réellement fait.

## 10. Gouvernance

Ce protocole est une règle permanente du dépôt. Toute modification durable doit être reflétée dans ce document et dans les instructions d'entrée des agents. Les audits validés restent des objectifs persistants : ils ne peuvent être retirés, réduits ou remplacés sans validation explicite du propriétaire du produit.


## Complément obligatoire — sessions d'édition et sources de vérité (31 décembre 2026)

Pour tout parcours d'édition de contact ou de rendez-vous :

- La baseline de session est capturée une seule fois avant le premier changement et reste stable jusqu'à sauvegarde réussie, annulation ou fermeture explicite de session.
- Le dirty tracking lit les valeurs actuellement éditées, indexées par FieldId. Il ne doit pas reconstruire son dictionnaire en réinjectant des propriétés de compatibilité qui peuvent être en retard sur les cellules UI.
- Une propriété historique (par exemple `Item.Comments`) ne peut être une deuxième source de vérité. Si elle doit être conservée, sa synchronisation depuis la valeur dynamique est explicite, unidirectionnelle et effectuée à un point défini du cycle.
- La sauvegarde et le dirty tracking doivent utiliser la même source de vérité. Le succès actualise la baseline ; l'échec conserve les changements et dirty.
- Les groupes sont identifiés par l'ID stable de définition du bloc. Les états de verrouillage ne sont pas dérivés des noms, libellés ou index.
- Une projection UI de bloc doit conserver cet ID stable. Une projection sans ID ne peut pas piloter une opération métier de groupe.
- Les champs système d'agenda sont résolus par IDs persistés/rôles explicites. Les libellés peuvent être vides, dupliqués ou renommés.
- Le harness doit couvrir les transitions initial/dirty/multi-déverrouillage/sauvegarde/annulation/échec/navigation/rechargement sur les rendez-vous et les contacts concernés.

Ne pas marquer un parcours comme validé tant que le harness et le build Android ne sont pas verts sur le même SHA. Les essais tactiles sont une validation distincte, postérieure à ces contrôles.

