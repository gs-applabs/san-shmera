# Integration with Opsis (widget and News Crawler)

Full description of the contract and of who does what: `OpsisNewsCrawler\docs\PLUGIN-FEEDS-AND-WIDGETS.md`.

## What the plugin offers
* **Widget** `calendar` (replaces Opsis' built-in calendar): the Chronikologio calendar panel, with the flag for the country, the dates of both calendars, holidays and fasts.
* **Feed** `san-simera` («Σαν σήμερα») for the bars of the News Crawler: holidays and fast of the day, who celebrates (with the old calendar date), the saints, the events, the births.

## What the host must have
Opsis 2.6.0 or newer (plugin contract 1.0.0.0, .NET 11). An older Opsis, for example 2.3.1 installed under `C:\Program Files\Opsis - Desktop Customization`
has the older contract: it skips the plugin and writes `Could not load type '...IPluginWidgetProvider'` to `%AppData%\Opsis\plugins.log`.
The current Opsis builds are in `MotionDeskStudio\bin\Release\net11.0-windows10.0.19041.0\win-x64`.

## Install and check
1. Close Opsis. Run `install-plugin.bat` (or the setup, component "Plugin"): it copies `dist\plugin` to `%AppData%\Opsis\plugins\Chronikologio`.
2. Start an Opsis with the new contract; approve the plugin when asked (it asks again after every new build: the approval is the SHA-256 of the DLL).
3. Desktop: the calendar widget is the Chronikologio one. News Crawler settings: a bar slot can show «Σαν σήμερα».
4. `%AppData%\Opsis\plugins.log` shows any load error.

## Tests
`test-all.bat` runs this repository's tests (`HostLoadingTests` loads the DLL the way `PluginHost` does) and the three Opsis suites.

## Shared feed ownership (FINAL technical sprint 5)
All current writers, including the plugin's one-shot `FeedExchange.TryWrite`, respect the per-folder cooperative lease. A standalone owner retains its lease until disposal; the plugin one-shot path releases immediately and does not overwrite an owned feed. In-process OPSIS feed registration and schema 1 remain unchanged. The plugin Stop barrier drains an already-running publication before returning; stale callbacks cannot publish after retirement. Older unmodified binaries may ignore the lock. A simultaneous real installed host/standalone/Crawler test remains separate from unit and ABI verification.

## FINAL technical sprint 7 — host diagnostic evidence
Pinned source-host gate `opsis-rc-packed` already proves actual built host calendar replacement, `san-simera`, and DLL ABI 1.0.0.0. Historical installed-host workflows now fail on timeout, nonzero exit, missing widget evidence, missing expected ABI or missing plugin log; do not treat these older published-version paths as current RC certification. Extended existing plugin host test covers duplicate Start, duplicate Stop, empty stale feed after retirement, and a fresh snapshot after restart. Installed-host tests have not been dispatched here.
