## v1.6.1-pre.1 (prerelease)

Changes since v1.6.0:

- Bump Polyfill from 12.1.0 to 12.2.0 (dependabot[bot])
- Pin ktsu SDKs to one version (github-actions[bot])

## v1.6.0 (minor)

Changes since v1.5.0:

- Show failures in the tray menu when a tool has no status line [minor] (Claude)
- Run OnStop when a rejected option ends a run after a restore [patch] (Claude)
- Bump every Avalonia package in one Dependabot PR (Claude)
- Keep the demo's status line counting while it runs [patch] (Claude)
- Show a failing ActiveWhen getter in the status line [patch] (Claude)
- Undo a restored toggle whose setter changed state and then threw [patch] (Claude)
- [patch] Report a stop action that throws and exit 1, in both modes (Claude)
- Clear a getter's failure from the status line once the getter recovers [patch] (Claude)
- ci: call the shared Update SDKs workflow instead of the inline script (#124) (matt-edmondson)
- Undo dependent tray preferences before their parents ([@ImmortalWhiteIsBack](https://github.com/ImmortalWhiteIsBack))
- Refuse an attached switch as a value option's value [patch] (#106) (matt-edmondson)
- Record a throwing status or toggle getter instead of letting it escape the refresh [patch] (#107) (matt-edmondson)
- Check both tray icon resources before the tool starts [patch] (#108) (matt-edmondson)
- Start with defaults when preferences can't be read, and exit cleanly when they can't be saved [patch] (#92) (matt-edmondson)
- Show underscores in tray menu text instead of reading them as access keys [patch] (#91) (matt-edmondson)
- Skip restoring a remembered toggle whose isEnabled predicate is false [patch] (#82) (matt-edmondson)
- [patch] Read the status line of a console run through StatusReport.Read (#83) (matt-edmondson)
- [patch] Claim the shutdown on Quit and the --for expiry, not only on a signal (#84) (matt-edmondson)
- Indent a multi-line --status value to the value column [patch] (#86) (matt-edmondson)
- Read a long option's value attached with =, as in --for=5s [patch] (#90) (matt-edmondson)
- Keep the tray item's Id the same in every status on Linux [patch] (#96) (matt-edmondson)
- Report no save failure when quitting during a debounced write [patch] (#97) (matt-edmondson)
- Undo remembered tray preferences when falling back to the console [patch] (#98) (matt-edmondson)
- [patch] Keep a gap after a long label in --status and align every value (#76) (matt-edmondson)
- Report an out-of-range number for an option as a usage error [patch] (#70) (matt-edmondson)
- Leave a later toggle alone when the tray icon's first toggle is disabled [patch] (#68) (matt-edmondson)
- Let a repeated Ctrl+C, SIGTERM or SIGHUP end a run whose shutdown hangs [patch] (#66) (matt-edmondson)
- Skip restoring a toggle already in its remembered state [patch] (#65) (matt-edmondson)
- Report a throwing status getter in its own row instead of crashing --status [patch] (#64) (matt-edmondson)
- Refuse a persistAs key another toggle already remembers [patch] (#60) (matt-edmondson)
- Reject a sub-tick --for and report an overflowing one as too long [patch] (#59) (matt-edmondson)
- Leave a gap after the longest option in --help [patch] (#58) (matt-edmondson)

## v1.5.5-pre.1 (prerelease)

Changes since v1.5.4:

- Bump ktsu.Sdk and 8 others (dependabot[bot])
- Bump MSTest.Sdk from 4.5.2 to 4.5.3 (dependabot[bot])

## v1.5.4 (patch)

Changes since v1.5.3:

- Start with defaults when preferences can't be read, and exit cleanly when they can't be saved [patch] (#92) (matt-edmondson)

## v1.5.3 (patch)

Changes since v1.5.2:

- Show underscores in tray menu text instead of reading them as access keys [patch] (#91) (matt-edmondson)

## v1.5.2 (patch)

Changes since v1.5.1:

- Skip restoring a remembered toggle whose isEnabled predicate is false [patch] (#82) (matt-edmondson)

## v1.5.1 (patch)

Changes since v1.5.0:

- [patch] Read the status line of a console run through StatusReport.Read (#83) (matt-edmondson)
- [patch] Claim the shutdown on Quit and the --for expiry, not only on a signal (#84) (matt-edmondson)
- Indent a multi-line --status value to the value column [patch] (#86) (matt-edmondson)
- Read a long option's value attached with =, as in --for=5s [patch] (#90) (matt-edmondson)
- Keep the tray item's Id the same in every status on Linux [patch] (#96) (matt-edmondson)
- Report no save failure when quitting during a debounced write [patch] (#97) (matt-edmondson)
- Undo remembered tray preferences when falling back to the console [patch] (#98) (matt-edmondson)
- [patch] Keep a gap after a long label in --status and align every value (#76) (matt-edmondson)
- Report an out-of-range number for an option as a usage error [patch] (#70) (matt-edmondson)
- Leave a later toggle alone when the tray icon's first toggle is disabled [patch] (#68) (matt-edmondson)
- Let a repeated Ctrl+C, SIGTERM or SIGHUP end a run whose shutdown hangs [patch] (#66) (matt-edmondson)
- Skip restoring a toggle already in its remembered state [patch] (#65) (matt-edmondson)
- Report a throwing status getter in its own row instead of crashing --status [patch] (#64) (matt-edmondson)
- Refuse a persistAs key another toggle already remembers [patch] (#60) (matt-edmondson)
- Reject a sub-tick --for and report an overflowing one as too long [patch] (#59) (matt-edmondson)
- Leave a gap after the longest option in --help [patch] (#58) (matt-edmondson)

## v1.5.0 (minor)

Changes since v1.4.0:

- Take SIGHUP in tray mode so closing the terminal still runs OnStop (Claude)
- Move the tray's signal handling into ShutdownSignals so it is unit tested (Claude)
- [patch] Shut a tray run down through OnStop on SIGTERM and Ctrl+C (Claude)
- Reject a preference debounce a timer cannot wait for when it is configured [patch] (Claude)
- Fail a value option followed by a switch instead of taking the switch as its value [patch] (Claude)

## v1.4.4-pre.1 (prerelease)

Changes since v1.4.3:

- Bump MSTest.Sdk from 4.5.1 to 4.5.2 (dependabot[bot])

## v1.4.3 (patch)

Changes since v1.4.2:

- Move the tray's signal handling into ShutdownSignals so it is unit tested (Claude)
- [patch] Shut a tray run down through OnStop on SIGTERM and Ctrl+C (Claude)

## v1.4.3-pre.2 (prerelease)

Changes since v1.4.3-pre.1:

- Bump Avalonia.Desktop from 12.1.3 to 12.1.4 (dependabot[bot])
- Bump Polyfill from 11.4.3 to 11.4.5 (dependabot[bot])
- Bump the ktsu group with 5 updates (dependabot[bot])

## v1.4.3-pre.1 (prerelease)

Changes since v1.4.2:

- Bump Avalonia and Avalonia.Native (dependabot[bot])
- Bump the ktsu group with 5 updates (dependabot[bot])

## v1.4.2 (patch)

Changes since v1.4.1:

- Fail a value option followed by a switch instead of taking the switch as its value [patch] (Claude)

## v1.4.1 (patch)

Changes since v1.4.0:

- Reject a preference debounce a timer cannot wait for when it is configured [patch] (Claude)

## v1.4.1-pre.2 (prerelease)

Changes since v1.4.1-pre.1:

- Bump the ktsu group with 5 updates (dependabot[bot])

## v1.4.1-pre.1 (prerelease)

Changes since v1.4.0:

- Bump MSTest.Sdk from 4.4.1 to 4.5.1 (dependabot[bot])
- Bump the ktsu group with 5 updates (dependabot[bot])

## v1.4.0 (minor)

Changes since v1.3.0:

- Keep --status read-only by not restoring preferences for it (Claude)
- Refuse an option alias that a standard switch or another option already owns (Claude)
- Run a flag's handler once however many times it was given (Claude)

## v1.3.1-pre.1 (prerelease)

Changes since v1.3.0:

- Bump Polyfill from 11.4.1 to 11.4.3 (dependabot[bot])

## v1.3.0 (minor)

Changes since v1.2.0:

- Cover the no-start-action, no-host and debug-output recovery paths (Claude)
- Keep the restore error and stop the tool once when tray start-up fails (Claude)

## v1.2.1-pre.1 (prerelease)

Changes since v1.2.0:

- Bump Polyfill from 11.4.0 to 11.4.1 (dependabot[bot])
- Bump the ktsu group with 5 updates (dependabot[bot])

## v1.2.0 (minor)

Changes since v1.1.0:

- Reject --for durations longer than a wait can take (Claude)
- test: cover the disabled-item backstop in Activate [patch] (Claude)
- fix: do not activate a disabled toggle from a tray icon click [patch] (Claude)
- Never absorb a fatal exception from the tool's own code (matt-edmondson)
- [patch] Do not let a refused preference restore kill the tray (matt-edmondson)

## v1.1.6 (patch)

Changes since v1.1.5:

- Bump the ktsu group with 5 updates (dependabot[bot])

## v1.1.5 (patch)

Changes since v1.1.4:

- Bump the ktsu group with 5 updates (dependabot[bot])

## v1.1.4 (patch)

Changes since v1.1.3:

- test: cover the disabled-item backstop in Activate [patch] (Claude)
- fix: do not activate a disabled toggle from a tray icon click [patch] (Claude)

## v1.1.3 (patch)

Changes since v1.1.2:

- Bump the ktsu group with 14 updates (dependabot[bot])

## v1.1.2 (patch)

Changes since v1.1.1:

- Never absorb a fatal exception from the tool's own code (matt-edmondson)
- [patch] Do not let a refused preference restore kill the tray (matt-edmondson)

## v1.1.1 (patch)

Changes since v1.1.0:

- Bump Avalonia, Avalonia.Desktop and Avalonia.Native (dependabot[bot])
- Bump the ktsu group with 9 updates (dependabot[bot])

## v1.1.0 (major)

- Give the idempotent-dispose test something to assert (matt-edmondson)
- Clear the Sonar findings and cover what was untested (matt-edmondson)
- Add a tray menu click probe, so the menu is verified and not just the icon (matt-edmondson)
- Fix the file header text, and ship the packaging props at all (matt-edmondson)
- [minor] Add ktsu.TrayApp, the skeleton behind cross-platform tray tools (matt-edmondson)
- Initial commit (matt-edmondson)

