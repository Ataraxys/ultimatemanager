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

This inventory is static XAML inspection only; it is not a runtime performance or usability measurement.

| Screen | ScrollView | BindableLayout | CollectionView | Buttons | Gesture recognizers |
|---|---:|---:|---:|---:|---:|
| ClientEditPage | 6 | 8 | 0 | 35 | 53 |
| ClientDetailsPage | 2 | 8 | 0 | 19 | 15 |
| TemplateEditorPage | 2 | 5 | 0 | 25 | 19 |
| AgendaHistoryDetailPage | 1 | 2 | 0 | 12 | 5 |
| AgendaPage | — | — | 6 | — | — |

- The inspected DataTemplates in the nine principal screens all declare `x:DataType`; however, `MauiStrictXamlCompilation` is not enabled in the project.
- `TemplateEditorPage`, `TemplatesPage` and `ListDisplayEditorPage` contain no explicit `SemanticProperties.Description` in XAML. Icon-only controls need a complete TalkBack/Voice Access review.
- The dynamic editor still materializes block and field collections through BindableLayout inside ScrollViews. This is a scalability risk for large templates; do not replace it blindly before a CollectionView prototype proves drag/drop, nested scrolling, selection and accessibility.
- The 48×48 dp target is implemented in the shared edit action bar, but it has not been verified for every interactive icon across the app.

## References
- Microsoft .NET MAUI accessibility: https://learn.microsoft.com/dotnet/maui/fundamentals/accessibility
- Microsoft .NET MAUI device-independent units: https://learn.microsoft.com/dotnet/maui/user-interface/device-independent-units
- Android accessibility touch target guidance: https://support.google.com/accessibility/android/answer/7101858
- Android Views accessibility: https://developer.android.com/guide/topics/ui/accessibility/views/apps-views

## Remaining verification
- On-device tests for drag/drop, Voice Access/TalkBack, large fonts, and all three themes.
- UX walkthrough with a first-time user; static review cannot establish learnability.
- Verify the alternative move command is implemented consistently for blocks, fields, and pages.
