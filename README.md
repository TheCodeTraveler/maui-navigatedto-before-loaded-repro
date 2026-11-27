# MAUI NavigationPage NavigatedTo-before-Loaded repro

On iOS and Mac Catalyst, .NET MAUI 11's `NavigationPage` raises `NavigatedTo` before the page's `Loaded` when `PushAsync` or `PopAsync` run without animation. The legacy `NavigationRenderer` (MAUI 10's iOS handler, still shipped in 11.0.10), animated navigation and the modal and Shell rows raise `Loaded` first.

CI: [run 45938619727](https://github.com/TheCodeTraveler/maui-navigatedto-before-loaded-repro/actions/runs/45938619727) (proving run, all legs green). Runs [45936770674](https://github.com/TheCodeTraveler/maui-navigatedto-before-loaded-repro/actions/runs/45936770674) and [45935386091](https://github.com/TheCodeTraveler/maui-navigatedto-before-loaded-repro/actions/runs/45935386091) are earlier runs with identical rows. All runs: [workflow runs page](https://github.com/TheCodeTraveler/maui-navigatedto-before-loaded-repro/actions/workflows/repro.yml)
Upstream issue: https://github.com/dotnet/maui/issues/40686

## Run it

Needs an Apple silicon Mac with Xcode 27.2 (27B52), .NET SDK 11.0.100 and the `maui` workload from workload set 11.0.100.1 (iOS and Mac Catalyst 27.2.11039). The iOS run used the iOS 27.2 simulator. The app uses Microsoft.Maui.Controls 11.0.10.

```sh
dotnet build -c Release -p:TargetFrameworks=net11.0-maccatalyst -p:RuntimeIdentifier=maccatalyst-arm64 &&
C22_VARIANT=default bin/Release/net11.0-maccatalyst/maccatalyst-arm64/NavigationOrderRepro.app/Contents/MacOS/NavigationOrderRepro
```

For the workaround, run the same binary with `C22_VARIANT=legacy-renderer`.

For iOS, boot an iPhone simulator (`xcrun simctl boot <device name or UDID>`), then build, install and run:

```sh
dotnet build -c Release -p:TargetFrameworks=net11.0-ios -p:RuntimeIdentifier=iossimulator-arm64
xcrun simctl install booted bin/Release/net11.0-ios/iossimulator-arm64/NavigationOrderRepro.app
SIMCTL_CHILD_C22_VARIANT=default xcrun simctl launch --console-pty booted com.example.navigationorderrepro
```

For the workaround, launch with `SIMCTL_CHILD_C22_VARIANT=legacy-renderer`. The app prints `C22` lines and exits by itself.

## Observed and expected

Per row, the app pushes or pops a fresh `ContentPage` and logs its events.

| Row | Expected | Observed on iOS and Mac Catalyst, 11.0.10 |
| --- | --- | --- |
| push-animated | `loaded` before `navigatedTo` | as expected |
| push-not-animated | `loaded` before `navigatedTo` | `appearing>navigatedTo>loaded` (bug) |
| pop-back-animated | `loaded` before `navigatedTo` | as expected |
| pop-back-not-animated | `loaded` before `navigatedTo` | `appearing>navigatedTo>loaded` (bug) |
| modal-push-not-animated | `loaded` before `navigatedTo` | as expected |
| shell-push-not-animated | `loaded` before `navigatedTo` | as expected |

## Legs

All legs are in [.github/workflows/repro.yml](.github/workflows/repro.yml). The workflow is green only when every leg meets its expectation. [ci/assert-results.py](ci/assert-results.py) fails a leg whose app did not start or finish, ran on the wrong platform, variant, handler (`handler=` in the START line) or MAUI version, or lacks a row. Each job's summary shows expected against observed.

- **Bug legs** (iOS simulator, Mac Catalyst; variant `default`): the two non-animated rows show `navigatedTo` before `loaded`.
- **Control rows** (same run, same binary): the animated, modal and Shell rows must show `loaded` first. The animated rows differ from the bug rows only in `animated: true`. The modal and Shell rows run the same non-animated navigation through other containers. They are clean on iOS and Mac Catalyst, but only Shell and Windows' `StackNavigationManager` wait for `Loaded`. Modal navigation raises `NavigatedTo` right after the platform push returns, so its clean row depends on timing.
- **Workaround legs** (iOS simulator, Mac Catalyst; variant `legacy-renderer`): the app registers MAUI 11's still-shipped MAUI 10 renderer with `handlers.AddHandler<NavigationPage, NavigationRenderer>()` ([MauiProgram.cs](MauiProgram.cs)). Every row must show `loaded` first, and the START line must report `handler=NavigationRenderer` (the bug legs report `NavigationViewHandler`). This is a workaround from user code, not the fix below, which belongs in MAUI.
- **Android** (emulator, API 36; observation leg): not measured before, so the rows are recorded and not gated. The leg fails only if a row did not run. Run 45935386091 (animations off) and run 45936770674 (animations on) showed the same rows: `loaded` first in the NavigationPage rows and `navigatedTo` first in the modal row, which is not part of this report.

## Root cause

- MAUI 11 replaced the iOS `NavigationRenderer` with `NavigationViewHandler` ([dotnet/maui#36109](https://github.com/dotnet/maui/pull/36109)). The handler calls `NavigationFinished` synchronously from `DidShowViewController`, and `NavigationPage` raises `NavigatedTo` inline.
- `Loaded` on iOS is dispatched one main-loop turn after `MovedToWindow`. Without animation both happen in the same transition, so `NavigatedTo` wins. With animation `DidShowViewController` runs after about 0.35 s, when `Loaded` has fired.
- The old renderer completed through `BeginInvokeOnMainThread`, so `Loaded` came first. Shell ([dotnet/maui#30757](https://github.com/dotnet/maui/pull/30757)) and Windows' `StackNavigationManager` already wait for `Loaded`. MAUI 10's default renderer is clean on 11.0.10 in the same run, so the regression is the default handler change in 11.
- `IsLoaded` is already `True` at `NavigatedTo` in every bug row (`isLoadedAtNavigatedTo=True`). Only the `Loaded` event is late, as in `Shell.cs`, so a fix should check `IsLoadedFired`, not `IsLoaded`.

## Recommended fix

Make `NavigationPage` wait for the new page's `Loaded` before it raises `NavigatedTo`, as `Shell.PropagateSendNavigatedTo` does when `IsLoadedFired` is false. Alternatively dispatch `NavigationFinished` with `BeginInvokeOnMainThread` in `NavigationViewHandler.iOS.cs` (`OnNavigationComplete`), as the old renderer did.
