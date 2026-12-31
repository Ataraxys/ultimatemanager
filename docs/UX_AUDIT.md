# UX audit — UltimateManager

Date: 2026-12-31

## Scope and method
Static review of the MAUI XAML and ViewModels for Contacts, Client Details/Edit, Agenda, Agenda History, appointment details, and shared edit controls. This is not a substitute for on-device usability/accessibility testing.

## Findings (prioritized)

### P0 — Interaction consistency
- Editing has three concepts (content editing, structure editing, per-block locks) that must remain mutually clear. Structure mode must not inherit content-lock semantics.
- Contact and appointment editing should use the same editor surface, action bar, lock behavior, draft lifecycle, and drag/drop coordinator. Domain adapters may remain specific.
- Content editing follows the approved autosave lifecycle: one baseline per editing session, debounced persistence, visible save state, and Cancel/Undo restoring the captured baseline. No separate Save button may race the autosave pipeline.
- Structure editing is a separate draft: explicit Apply/Cancel, no content-value writes while reorganizing, and stable-ID-only mutations.
- Contact and appointment editing must share the same session semantics, lock rules, action bar and drag/drop coordinator. The current separate contact and appointment editing paths are an implementation gap, not an accepted product difference.

### P1 — Drag and drop discoverability and safety
- Keep a clear drag handle separate from the field's own interaction surface.
- Show only valid destinations; adjacent insertion slots that preserve the current order must be disabled and visually muted.
- Give immediate feedback for source, valid targets, invalid targets, and successful drop.
- Provide a non-drag alternative ("Déplacer vers…") for touch users and accessibility services.
- End/cancel drag sessions in every completion, cancellation, navigation, and exception path.

### P1 — Shared action controls
- Use one shared edit action bar and one shared floating add control across contact and appointment editors.
- Keep icon/glyph-only actions visually compact but expose localized semantic descriptions.
- Minimum 48x48 dp touch areas for interactive controls on Android; leave enough separation to avoid overlapping hit targets.
- Disabled validation remains visible but muted; no hidden duplicate action icons or legacy controls.

### P1 — Information hierarchy
- Appointment detail must not duplicate mandatory appointment metadata in both the fixed header and dynamic blocks.
- Keep mandatory appointment fields fixed and read-only in structure mode; Summary content may be edited independently.
- List display configuration must affect only list previews, never record structure or values.

### P2 — Accessibility and responsive layout
- Verify every icon-only control has SemanticProperties.Description.
- Test larger font scales, high contrast, and all three app themes.
- Verify scroll behavior and sticky actions on narrow devices and with keyboard visible.
- Prefer dynamic resources over hard-coded colors in controls and SVG assets.

## Changes implemented in this pass
- EditActionBar uses consistent icon/glyph-only Add, Cancel, and Validate controls with semantic descriptions.
- Floating add control uses a circular, elevated, theme-aware accent surface and a plus glyph (not a hard-coded green SVG).
- Edit action targets are 48x48 dp.
- Historical note only: PR #44 and its CI results apply to the SHA merged at that time. They do not validate the current branch or current editor behavior.

## Static inventory — 31 December 2026

This inventory is static XAML inspection only; it is not a runtime performance or usability measurement. Counts use actual control tags (attached-property elements such as ScrollView.GestureRecognizers are not counted as additional controls).

| Screen | ScrollView | BindableLayout | CollectionView | Buttons | Gesture recognizers |
|---|---:|---:|---:|---:|---:|
| ClientEditPage | 4 | 8 | 0 | 35 | 17 |
| ClientDetailsPage | 2 | 8 | 0 | 22 | 5 |
| TemplateEditorPage | 2 | 5 | 0 | 25 | 9 |
| AgendaHistoryDetailPage | 1 | 2 | 0 | 4 | 2 |
| AgendaPage | 0 | 0 | 2 | 5 | 2 |
| ClientsPage | 0 | 1 | 1 | 4 | 1 |

- The inspected DataTemplates in the nine principal screens all declare `x:DataType`. `MauiStrictXamlCompilation` is now enabled in `UltimateManager.csproj`; the Android build on the current code SHA is still running, so compiler diagnostics must be reviewed before considering this control complete.
- Icon-only controls in `TemplateEditorPage`, `ListDisplayEditorPage`, `ClientEditPage`, `AgendaHistoryPage` and the main contact/agenda screens now have semantic descriptions where inspected. Text-only template actions remain self-describing. A complete XAML-wide scan and TalkBack/Voice Access review are still required.
- The dynamic editor still materializes block and field collections through BindableLayout inside ScrollViews. This is a scalability risk for large templates; do not replace it blindly before a CollectionView prototype proves drag/drop, nested scrolling, selection and accessibility.
- The principal icon-only actions, lock targets and drag handles in the contact editor, template editor, agenda, agenda history and contact list have been given 48×48 dp targets. Other icon controls and effective hit areas still need a full audit on physical devices; XAML dimensions alone do not prove the rendered touch target.

## References
- Microsoft .NET MAUI accessibility: https://learn.microsoft.com/dotnet/maui/fundamentals/accessibility
- Microsoft .NET MAUI device-independent units: https://learn.microsoft.com/dotnet/maui/user-interface/device-independent-units
- Android accessibility touch target guidance: https://support.google.com/accessibility/android/answer/7101858
- Android Views accessibility: https://developer.android.com/guide/topics/ui/accessibility/views/apps-views

## Remaining verification
- On-device tests for drag/drop, Voice Access/TalkBack, large fonts, and all three themes.
- UX walkthrough with a first-time user; static review cannot establish learnability.
- Verify the alternative move command is implemented consistently for blocks, fields, and pages.


## Re-audit update — 31 December 2026

- Enabled `MauiStrictXamlCompilation` in the MAUI project; the current Android Release build is the required proof that the XAML tree still compiles.
- Added semantic descriptions to the list-column move arrows and the editor's page/block/field menu and close controls.
- Increased the explicit hit areas of primary icon-only actions to 48×48 dp across agenda, agenda history, contact list, contact details, contact editing and template editing.
- Corrected the template-propagation confirmation text: it now describes stable source identity and type compatibility, and explains that unsafe propagation is refused without modifying contacts. It no longer promises matching by type/label or silent removal of values.
- Added the source-field provenance to backup archive DTOs and restore mapping.
- These are static/code changes. TalkBack, Voice Access, font scaling, visual contrast and actual touch targets remain unverified at runtime.


- CI revalidation: workflow #52902940903 on code SHA `03616c5` passed both the SQLite regression harness and MAUI Android Release build with strict XAML compilation enabled. This does not replace on-device accessibility or interaction tests.


## Mise à jour — 31 décembre 2026, SHA 24f9ce3

- L'aperçu de propagation est branché dans les parcours « tous les contacts » et « contacts sélectionnés ». Il présente structure cible, volumes, valeurs conservables et raisons de blocage avant confirmation.
- Les fiches historiques sans provenance source, les champs renseignés supprimés et les changements de type non convertis sont bloqués sans mutation ; le repository réexécute les contrôles dans la transaction d'application.
- CI sur le SHA exact : harness 133 PASS, 0 échec ; build Android Release PASS, 0 avertissement, 0 erreur (workflow #52906127886).
- Les points UX non validés restent inchangés : session commune Contact/Rendez-vous, drag/drop tactile, auto-scroll, TalkBack/Voice Access, grandes polices, responsive, performance mesurée et parcours utilisateur débutant.


---

## Ré-audit UX du HEAD courant — 31 décembre 2026

Le rapport de référence détaillé est la section 11 de docs/02-roadmap/ULTIMATEMANAGER_GLOBAL_AUDIT_2026-12-31.md.

**Défauts P0 confirmés :**
- perte de focus dans le nom d'un bloc/champ déclenche SaveStructureAsync et peut valider avant le bouton explicite ;
- ajout/suppression de champ depuis un bloc déverrouillé persiste la structure hors du brouillon structure ;
- l'autosave débouncé décrit par cet audit n'est pas implémenté ; FlushAutoSaveAsync est actuellement un no-op ;
- le détail AgendaHistory peut être quitté sans garde des modifications en attente ;
- les pièces jointes AgendaHistory sont persistées immédiatement hors de la baseline d'édition.

**Inventaire XAML actualisé** (comptage des balises de contrôles réelles, pas des propriétés attachées) :

| Écran | ScrollView | BindableLayout | CollectionView | Boutons | Gesture recognizers |
|---|---:|---:|---:|---:|---:|
| ClientEditPage | 4 | 8 | 0 | 35 | 17 |
| ClientDetailsPage | 2 | 8 | 0 | 22 | 5 |
| TemplateEditorPage | 2 | 5 | 0 | 25 | 9 |
| AgendaHistoryDetailPage | 1 | 2 | 0 | 4 | 2 |
| AgendaPage | 0 | 0 | 2 | 5 | 2 |
| ClientsPage | 0 | 1 | 1 | 4 | 1 |

**Recommandation graphique :**
- Consultation : nom en texte, tags, blocs lisibles, valeurs présentées comme contenu, cadenas discret et actions contextuelles.
- Contenu : même rendu que consultation ; seuls les champs déverrouillés sont éditables ; barre basse et état de sauvegarde communs.
- Structure : onglets de pages + discret, cartes de blocs/champs, poignée distincte, panneau d'ajout Bloc / Champ / Liste, propriétés contextuelles, aperçu, Undo/Redo, Annuler/Appliquer.
- Déplacement : lift → hover → place, insertion fine, une seule cible valide, auto-scroll progressif, alternative Déplacer vers…
- Agenda : cibles de dates de 48 dp minimum, cartes avec heure/objet/contact/statut.
- Rendez-vous : métadonnées obligatoires affichées une seule fois ; Summary et champs personnalisés séparés.

**Contrôles visuels à corriger :** styles globaux Button/CheckBox/DatePicker à 44 dp ; tuiles de calendrier à 43 dp ; cadenas AgendaHistory à 40 × 40 ; identité Contact encore en Entry IsReadOnly ; TimePicker sans HH:mm ; splash violet et icône verte.

Le workflow #52920975927 valide le harness et le build Android, pas le runtime. TalkBack, Voice Access, grandes polices, contraste, responsive, auto-scroll et drag/drop restent NOT RUN.
