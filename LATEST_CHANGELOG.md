## v1.5.5 (patch)

Changes since v1.5.4:

- Show a failing ActiveWhen getter in the status line [patch] (Claude)
- Undo a restored toggle whose setter changed state and then threw [patch] (Claude)
- [patch] Report a stop action that throws and exit 1, in both modes (Claude)
- Clear a getter's failure from the status line once the getter recovers [patch] (Claude)
- ci: call the shared Update SDKs workflow instead of the inline script (#124) (matt-edmondson)
- Undo dependent tray preferences before their parents ([@ImmortalWhiteIsBack](https://github.com/ImmortalWhiteIsBack))
- Refuse an attached switch as a value option's value [patch] (#106) (matt-edmondson)
- Record a throwing status or toggle getter instead of letting it escape the refresh [patch] (#107) (matt-edmondson)
- Check both tray icon resources before the tool starts [patch] (#108) (matt-edmondson)

