# GitHub Copilot — UltimateManager

Le contrat de travail commun et la source de vérité sont à la racine dans [AGENTS.md](../AGENTS.md). **Lis-le avant toute intervention** et applique-le intégralement.

## General Guidelines
- Selon le besoin, consulte uniquement les références canoniques utiles :
  - [État courant et prochain lot](../docs/STATUS.md)
  - [Vision produit et UX](../docs/PROJECT.md)
  - [Architecture et décisions](../docs/ARCHITECTURE.md)
  - [Configuration cartographique](../docs/GOOGLE_MAPS_API_KEY_SETUP.md)
- UltimateManager : pas d'autosave. Les éditeurs (fiches et modèles) gardent un brouillon en mémoire avec Undo/Redo ; seul « Enregistrer » persiste, de façon atomique ; « Annuler » abandonne ; confirmation et protection de navigation uniquement si le brouillon est réellement modifié.
- UltimateManager : aucun mode global Edit/Structure ; les actions structurelles passent par les menus en consultation et sont persistées immédiatement et atomiquement (avec Undo/Redo). Les valeurs de champs gardent brouillon + Enregistrer/Annuler explicites. Pas de drag-and-drop.

Ne duplique pas ici les règles de AGENTS.md. Les fichiers .github/agents/*.agent.md définissent des rôles Copilot spécialisés ; ils ne remplacent pas le contrat commun. En cas de divergence, signale-la et applique la priorité définie dans AGENTS.md.
