# Badi

[![CI](https://github.com/bleedingdeacons/register/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/bleedingdeacons/register/actions/workflows/ci.yml) [![Coverage Status](https://coveralls.io/repos/github/bleedingdeacons/register/badge.svg?branch=main)](https://coveralls.io/github/bleedingdeacons/register?branch=main)

## Building

The Integrity client is consumed as the **`Integrity.Client`** package from
GitHub Packages (published from
[integrity-sharp](https://github.com/bleedingdeacons/integrity-sharp)). That
registry requires authentication even for packages from public repositories, so
a token is needed to restore.

Create a **classic** PAT with the `read:packages` scope — read-only; do not reuse
integrity-sharp's publishing token, which also carries `write:packages` and
`repo` — then expose it as `GITHUB_PACKAGES_TOKEN`:

```powershell
[Environment]::SetEnvironmentVariable('GITHUB_PACKAGES_TOKEN', '<token>', 'User')
```

`nuget.config` reads the variable at restore time, so no token is stored in the
repo. Package Source Mapping there routes `Integrity.*` to the private feed and
everything else to nuget.org; new first-party package prefixes must be added to
that mapping or they will not resolve.

To build against a local integrity-sharp checkout instead — for working across
both repos without cutting a release — pass `-p:UseLocalIntegritySharp=true`.
`IntegritySharpDir` points at the checkout and defaults to a sibling directory.

The Freedom packages (`Freedom.Client`, and `Freedom.Client.Maui` on
Android) come from the same feed with the same token; `Freedom.*` is in the
mapping.

## Project layout

| Project | What |
| --- | --- |
| `…Intergroup.Register` | The MAUI app: views, view models, and everything that touches the platform. |
| `…Intergroup.Register.Core` | Plain net10.0. Attendance and compliance, the two event logs, the snapshot and reconcile, the email queue and its templates, the Freedom overlay. |
| `…Unity.Intergroup` | The local SQLite replica of Unity's data, its repositories, and the sync that fills it. |
| `…Unity.Intergroup.Tests` | xUnit v3 over Unity.Intergroup. |
| `…Intergroup.Register.Tests` | xUnit v3 over Register.Core — the edges: torn logs, refused passwords, answers that are not JSON. |
| `…Intergroup.Register.Specs` | Reqnroll over Register.Core — the behaviour, in the words a meeting would use for it. |

**Core exists because a test project cannot reference a MAUI app.** The
app's target frameworks are platform heads; a `net10.0` test host has no
compatible framework to resolve against, and there is no such thing as a
`net10.0` head of a MAUI app. So the code worth testing has to live
somewhere a test project can see it. Link and Hand reached the same
arrangement for the same reason.

The line is not stylistic: the moment a file references `Preferences`,
`SecureStorage`, `FileSystem`, `Connectivity` or any `Microsoft.Maui` type,
it stops compiling in Core. That constraint is why the event logs take the
path they write to, the email service takes a network probe and an SMTP
client factory, and the temporary id counter takes a store. Each seam is
the one a platform detail would otherwise have been welded across, and the
one a test drives. What stayed in the app, and why, is listed in Core's
project file.

### The upload, and what each part may ask for

`ReconciliationService` runs the upload: it replays the two event logs, sends
each stage in order, and clears the logs only if nothing failed. The stages are
in `Services/Upload`: `MemberCreates`, `MemberUpdates`, `ConsentRecords`, then
`AttendanceRecords`. They share one `UploadRun`, which holds the counts and the
real id each new member was given. The order matters, because nobody can be
registered before they exist on Unity.

View models do not open the database. `MemberEditor` makes their changes to
members, and `LocalRecords` clears the tablet.

A class takes the smallest interface it needs, such as `IUnitySettings` or
`IEmailSender`. There is none for the whole of the settings or the email
service. `AddSettings` and `AddEmail` register the one of each as all of its
interfaces. A new one has to be added there, and a test fails if it is not.

### Tests and the specification

They are not duplicates and none replaces another. Register.Tests and
Unity.Intergroup.Tests are where the edges live: a torn log line, an SMTP
server that refuses the password, a Scrutiny that answers HTML. They are
what the coverage badge measures, merged into one report by Coverlet.
Register.Specs is where the behaviour lives, written as sentences: a group
brings its officers with it, the last thing said about a group is what
counts, a refused registration keeps the logs for next time.

```bash
dotnet test --project TheBleedingDeacons.Intergroup.Register.Tests
```

```bash
dotnet test --project TheBleedingDeacons.Intergroup.Register.Specs
```

All three run in CI. The specs are a gate, not a contribution to the
badge: folding them into the coverage run would quietly change what the
number means. That number fell when Register.Core joined it, from about
92% of Unity.Intergroup alone to about 46% of both. That is Core being
measured for the first time, not anything getting worse.

The narrative behind the feature files, and the glossary they use, is
[`specs/domain-model.md`](specs/domain-model.md). It was written by
reading the code: the app came first and the specification was
reverse-engineered from it, so where the two disagree the feature files
are what runs. It also lists the behaviour found while writing them that
is pinned rather than fixed. The sharpest: a wrong SMTP password never
trips the email circuit breaker.

**What Integrity really sends** is in
`TheBleedingDeacons.Unity.Intergroup.Tests/Fixtures`, one JSON file per
request with its whole answer. The files are copied from
`tests/fixtures/contract` in the
[plugin](https://github.com/bleedingdeacons/integrity), whose own tests compare
them with its controllers. `ContractTests` syncs from them, and
`ReconciliationContractTests` in Register.Tests sends a meeting back to them.
The specs cannot do this: their FakeUnity writes its answers from the client's
own models, so it agrees with the client whatever the plugin does. Do not edit
the files here. Change them in the plugin and copy the folder over; one test
compares the two copies, when the plugin is checked out at `../integrity`. It
is skipped in CI.

**Scenarios tagged `@manual @ignore` are on-device acceptance criteria**
and Reqnroll skips them: the Yes button greying out, Freedom's sign-in
through its callback, Reset Device deleting both logs. No test host can
reach any of them.

### Automation ids

Every control a person can use has an `AutomationId`, for UI tests to find it
by, and so do the labels a test needs to read. An id is the screen, then the
control: `EditGroupSaveButton`. The screen itself has its own name as its id,
so a test can wait for `EditGroupPage`. On Android the id is the view's
`resource-id`, `<package>:id/EditGroupSaveButton`.

- **A new control needs one.** `AutomationIdTests` in Register.Tests reads the
  XAML and fails on a control without an id, or an id used twice.
- **Rows in a list share their ids**, because a list reuses its rows and MAUI
  throws when an id is set twice. Find the row by its text, then the button in it.
- **The shared entries name their parts after themselves**: the text box in
  `EditGroupNameEntry` is `EditGroupNameEntryInput`, and its buttons end in
  `ClearButton`, `CloseButton` and `UndoButton`.
- **Android's own dialogs have none.** The confirmations raised with
  `DisplayAlertAsync` are found by their text.

### UI tests

`TheBleedingDeacons.Intergroup.Register.UiTests` drives the real app on an
Android device: registering, editing GSRs and position holders, moving a
member, the Registrations page, loading, starting, finishing and purging a
meeting, and the settings, email and diagnostics pages. Each test starts from a
newly wiped app and an invented intergroup, and most end by checking what
reached Unity. All 42 take about 50 minutes on the emulator; `-Flow AdminFlow`
runs one group of them.

```powershell
Utils\ui-tests.ps1 -Serial <from "adb devices">
Utils\ui-tests.ps1 -Serial (Utils\tablet-emulator.ps1)   # no tablet to hand
```

`tablet-emulator.ps1` makes and starts an emulator shaped like the meeting
tablet, a Lenovo Tab M11 (TB330FU): 1920 x 1200, always landscape, 4 GB, Android
15. Its 240 dpi is an assumption, because Lenovo does not publish the figure;
`-Like <serial>` copies the screen of a real one instead. It says what to install
the first time. `-MemoryMb 3072` is enough on a PC short of memory. It is no
stand-in for the tablet's speed, or for Lenovo's own Android.

- **It installs an app of its own**, "Register UI Tests", built with
  `-p:RegisterUiTests=true`. It sits beside the device's Register and never
  touches it. That build has made-up settings and the screen code off, so the
  build refuses to be a Release.
- **Unity is a stand-in on the PC**: the specs' FakeUnity on a port, which the
  device reaches through `adb reverse`. No site is contacted and no email can
  be sent.
- **They need a device, so CI does not run them.** Without
  `REGISTER_UITEST_SERIAL` they are skipped, and only the tests of the harness
  itself run. The device must be unlocked and online, and is in use until they finish.
- **Three of the `@manual` scenarios are covered here in full**: the stand-in's
  name, the consent popup and Reset Device. Two more are covered in part.

## Settings from Freedom

**Every credential and endpoint comes from the site, and from nowhere
else**: SMTP, Unity, Better Stack and the compliance contact. Nothing is built
into the app and nothing can be typed in on the tablet — see
[freedom-sharp](https://github.com/bleedingdeacons/freedom-sharp) and the
Freedom WordPress plugin. The build names only *which* Freedom site to ask, in
the git-ignored `appsettings.json`, alongside the logging level. That choice is
the test-or-live choice: `/amber` is the test bed.

```json
"Freedom": {
  "BaseUrl": "https://aa-bristol.org",
  "Application": "register"
}
```

**The tablets use the live site, from 2026-10-31.** Play builds, which are
what the tablets install, are made from this machine's `appsettings.json`, and
that now names `https://aa-bristol.org`. Live's Freedom has its own `register`
application, copied from `/amber`'s, with `unity.base_url` set to the live site.
Its `unity.api_key` is live Unity's own key, not the test bed's. A tablet moving
across signs in to live's Freedom afresh: its `/amber` sign-in does not carry
over. Point a build at `/amber` only to test, and `/acceptance` then needs
`test-bed` to accept it.

**A build with Freedom.Client 0.3.0 or later needs each tablet to sign in
again**, and the site to run the Freedom that takes X-Wing keys; an older one
refuses the sign-in. Until then the tablet works on the settings it already
holds, and takes no new ones.

`CallbackUri` defaults to
`org.thebleedingdeacons.intergroup.register.freedom://auth`, which is what
`Platforms/Android/FreedomCallbackActivity.cs` catches; the Freedom admin's
`register` application must have the same Callback URI. Then sign the tablet in
from **API Settings → Freedom**. **Android only**: the Windows head builds, but
has no Freedom sign-in and so runs with no settings.

- **A key the site has not set is not set at all.** Mail Settings and API
  Settings show it as "Not set", keep their Test buttons, and point at the
  sign-in. Only the shape of a connection has a default (port 587, TLS on).
  The keys are in `Register.Core/Services/FreedomSettings.cs`: `smtp.host`,
  `smtp.port`, `smtp.username`, `smtp.password`, `smtp.enable_ssl`,
  `smtp.from_display_name`, `smtp.timeout_seconds`, `unity.base_url`,
  `unity.api_key`, `betterstack.endpoint`, `betterstack.source_token`,
  `compliance.email`. Tick the password, API key and source token as
  **Secret** in the admin, so they arrive sealed to the tablet.
- **Nothing waits on the network.** Each start reads what Freedom stored last
  time, then syncs in the background; a change is applied as it arrives — the
  email service and Better Stack sink are reconfigured, no restart needed.
- **Each key says what a change to it sets off**, in
  `Register.Core/Services/FreedomChangePlan.cs`: the mail queue, the log
  shipper, a Unity site check, or nothing because it is read afresh each time.
  A test fails if a key in `FreedomSettings` has no entry, so a new key cannot
  be added without deciding that. A key the site holds and this build does not
  read is logged as unused — usually the site was set up for a newer build.
- **A tablet will not send one Unity site's records to another.** Load Unity
  records which site it fetched from (`UnitySiteGuard`). If Freedom then points
  `unity.base_url` somewhere else, the tablet says so as soon as the change
  arrives. Finish Meeting then sends nothing, and Load Unity refuses to load
  over unsent registrations or consent. Nothing is discarded: point Freedom
  back and finish, or Reset Device, which deletes both logs and forgets the
  site. The same site with a trailing slash or in different case is the same
  site; `/amber` and the root are not.
- **There is no `devsettings.json` any more**, and no `UseDevCredentials`
  switch. A Debug build used to embed one — whose Unity address was the live
  site, which is how a test tablet ended up synced from live. Any copies left
  in a working tree are git-ignored and unused; delete them.
- **The feature switches stay on the tablet**: both event logs, auto-register
  positions, the single-GSR shortcut, add position holder, welcome and
  acceptance emails, and the device label. So does the active meeting.
- **An upgraded tablet forgets what was typed in.** The first start of a build
  without the fallback removes the SMTP password, Unity key and Better Stack
  token from SecureStorage, the three settings files and the compliance
  address, once (`Services/LegacySettings.cs`).

### Tokens in CI

| Secret | Scope | Used for | On expiry |
| --- | --- | --- | --- |
| `PACKAGES_READ_TOKEN` | `read:packages` | Restoring `Integrity.Client` | Both jobs fail within seconds at *Verify GitHub Packages credentials* with an explicit rotate-me error |

`GITHUB_TOKEN` cannot substitute: the package belongs to the integrity-sharp
repository, and a workflow token cannot read a package owned by a different
repository. It remains configured as a fallback in case the package is later
granted access to this repository under its *Manage Actions access* settings.