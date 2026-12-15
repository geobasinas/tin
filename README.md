# Tin

Tin is a small Windows capture tool for people who work across several AI apps at once. Press
**Shift twice** anywhere in Windows: if text is selected it is saved as an item, otherwise a small
panel opens ready to type. Later, copy items back out and check them off. It is a to-do list, a
clipboard and a scratchpad in one panel.

- Everything is stored in one Markdown file, `%AppData%\Tin\Tin.md`, using task-list checkboxes.
- No account, no sync, no telemetry. Tin makes no network requests unless you build it with an
  update address and press "Check now" in Settings.
- The keyboard hook only looks at whether a key is Shift. It never records or stores other keys.
- Password fields are never captured.
- Files selected in File Explorer and copied images are captured too: they are copied into
  `attachments\` next to the notes file and linked from the item (files over 100 MB and folders
  are linked where they are).
- Items can be pinned to the top of a list, and several items can be selected and copied, checked,
  moved or deleted together.

Design notes, mockups and the full keyboard map are in [docs/design/DESIGN.md](docs/design/DESIGN.md).

## Install

```powershell
irm https://raw.githubusercontent.com/geobasinas/tin/main/install.ps1 | iex
```

This downloads the latest release installer for your processor and installs it for the current
user (no administrator rights). You can also download `Tin-<version>-<arch>-setup.exe` from the
Releases page and run it. Uninstall from Windows Settings > Apps; your notes file is left in place.

The one-line command needs the repository and its releases to be public.

## Project layout

| Path | What it is |
|---|---|
| `src/Tin.Core` | Platform-independent logic: document model, Markdown, atomic saving and backups, merge of external edits, undo, search, double-Shift detector, hotkey parsing, settings, licence keys, update check. Fully unit tested. |
| `src/Tin.App` | The WinUI 3 app. `Interop/` wraps Win32 (via CsWin32): keyboard hook, hotkey, clipboard, UI Automation, tray icon. `Services/` wires things together (`AppController` is the composition root). `ViewModels/` and `Views/` are the UI. |
| `tests/Tin.Tests` | xUnit tests for `Tin.Core`. |
| `tools/Tin.KeyGen` | Command-line tool that creates the signing key and issues licence keys. |
| `installer/`, `build/`, `install.ps1` | Inno Setup script, packaging script, one-line installer. |

To add a feature, put logic that does not need Windows in `Tin.Core` with a test, add any new Win32
call to `src/Tin.App/NativeMethods.txt` and wrap it in `Interop/`, and expose it to the UI through
`PanelViewModel` or `AppController`.

## Build

Requirements: Windows 10 2004 or later (Windows 11 for Mica), the [.NET 10 SDK](https://dotnet.microsoft.com/download).
Visual Studio is optional.

```powershell
dotnet test tests/Tin.Tests                              # unit tests
dotnet build src/Tin.App -p:Platform=x64                 # debug build
dotnet run --project src/Tin.App -p:Platform=x64         # run it
```

To produce a self-contained build and installer (needs [Inno Setup 6](https://jrsoftware.org/isinfo.php)):

```powershell
./build/package.ps1 -Arch x64 -Version 1.0.0     # or -Arch arm64
```

Output: `artifacts/publish/<arch>` and `artifacts/installer/Tin-<version>-<arch>-setup.exe`.

Command-line switches of `Tin.exe`: `--background` (start without showing the panel),
`--settings`, `--quit` (ask the running instance to exit).

## Release

1. Push a tag: `git tag v1.0.0 && git push origin v1.0.0`.
2. The `Release` workflow runs the tests, builds x64 and ARM64, builds both installers and creates
   a GitHub release with the installers and `install.ps1` attached.

Every pull request and push to `main` runs the `CI` workflow (tests and both builds).

### Update check

The update check is absent unless you configure it. Set the repository variable `TIN_UPDATE_URL`
(or pass `-UpdateUrl` to `build/package.ps1`) to one HTTPS address that returns:

```json
{ "version": "1.2.0", "url": "https://example.com/download" }
```

Builds made with that address show a "Check now" button in Settings > About. Nothing is ever
requested automatically.

## Licence keys

Licence keys are verified offline with an ECDSA P-256 signature. The app contains only the public
key (`src/Tin.Core/Licensing/LicencePublicKey.cs`); you keep the private key. A valid key shows
"Licensed to <name>" in Settings > About. Tin does not restrict any feature without one.

Create a signing key once (keep the `.pem` out of the repository; `*.pem` is git-ignored):

```powershell
dotnet run --project tools/Tin.KeyGen -- new-keypair tin-private.pem
```

Paste the printed public key into `LicencePublicKey.cs` and rebuild. Then, for each customer:

```powershell
dotnet run --project tools/Tin.KeyGen -- issue tin-private.pem "Ada Lovelace" ada@example.com
dotnet run --project tools/Tin.KeyGen -- verify TIN-...
```

The customer pastes the key into Settings > About > Licence key.

## Notes file format

```markdown
# Tin

## Inbox

- [ ] An item
  with a second line
  <!-- tin app="Google Chrome" title="Example Domain" url="https://example.com" at="2026-01-01T10:00:00+00:00" -->
- [x] A finished item
- [ ] A pinned item
  <!-- tin pinned="true" -->
- [ ] ![image](attachments/image-20260101-100000.png)
- [ ] [report.pdf](attachments/report.pdf)

## Another list

- [ ] ...
```

Each `##` heading is a list. You can edit the file in any editor while Tin is running; changes are
picked up and merged with anything changed in Tin at the same time. The last ten versions are kept
in `backups\` next to the file (at most one every ten minutes). Deleting an item does not delete
its attachment file, so undo always works; remove unwanted files from `attachments\` yourself.
