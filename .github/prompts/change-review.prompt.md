---
description: Réviser un changement UltimateManager sous l’angle architecture, persistance, UX et régressions.
---

Examine les fichiers modifiés et vérifie :

- respect des couches et dépendances ;
- isolation Workspace ;
- conservation des données et transactions ;
- séparation données/structure des fiches ;
- tests et critères d’acceptation ;
- cohérence avec la documentation de référence.

Classe les observations par priorité et cite les preuves. Ne corrige pas le code par défaut.


## Revue obligatoire du parcours complet

Pour chaque changement, ne pas s'arrêter au fichier modifié. Tracer le chemin UI → binding/événement → ViewModel → service/cas d'utilisation → persistance → retour UI/navigation. Examiner tous les écrans qui réutilisent le composant ou le contrat.

Vérifier explicitement :
- source de vérité et transitions d'état ;
- doublons/legacy et concurrence autosave/sauvegarde explicite ;
- annulation sans fermeture involontaire ;
- bindings XAML, notifications, ressources et trois thèmes ;
- erreurs, retry, données persistées et rechargement ;
- tests sur le SHA exact du dernier commit.

Classer chaque observation avec preuve de code ou résultat de test. Séparer clairement statique, build, tests automatisés et validation runtime. Ne pas approuver un changement dont le build ou les tests disponibles ne sont pas exécutés ; indiquer BLOCKED/NOT RUN avec la raison.
