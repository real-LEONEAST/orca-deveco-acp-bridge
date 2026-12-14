# orca-deveco-acp-bridge

An unofficial compatibility shim that lets **DevEco Code** use Orca's structured
**OpenCode Chat** surface.

DevEco Code already speaks the Agent Client Protocol (ACP) through `deveco acp`,
and Orca already knows how to render ACP sessions. The practical blocker is
Orca's OpenCode integration checking the OpenCode CLI version: DevEco reports
its own `0.2.x` version, which Orca rejects as too old.

This bridge makes one narrow adjustment: when Orca asks for `--version`, it
prints the OpenCode compatibility version. Every other invocation is forwarded
unchanged to `deveco`, including binary stdin/stdout/stderr.

> This project is not affiliated with Orca or Huawei. It bundles no Orca or
> DevEco binaries and does not replace DevEco's authentication, tooling, or
> device setup.

## What you get

- OpenCode-styled **Chat** in Orca backed by DevEco Code's ACP server
- Streamed updates and structured tool calls rendered by Orca
- DevEco model discovery through ACP `configOptions`
- Existing DevEco login, MCP, skills, plugins, and HarmonyOS toolchain

The Orca agent row and model-pill labels still say **OpenCode**; this project
plugs into that built-in slot. That is expected. A native DevEco Code agent row
belongs in Orca itself, not in a wrapper.

## Requirements

- Orca with the built-in OpenCode Chat integration (tested with Orca 1.4.309)
- DevEco Code with `deveco acp` (tested with DevEco Code 0.2.6)
- Windows x64 for the C# wrapper, or macOS/Linux with the POSIX shell wrapper
  (DevEco currently ships its agent for Windows and macOS; Linux needs its own
  DevEco build)
- Windows build: .NET Framework 4.x `csc.exe`
- DevEco logged in to a Huawei account for model requests

## Quick start on Windows

From a PowerShell prompt at the repository root:

```powershell
pwsh ./scripts/install.ps1
```

This builds `orca-deveco.exe` and installs it to:

```text
%USERPROFILE%\.local\bin\orca-deveco.exe
```

If script execution is blocked:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\install.ps1
```

Then configure Orca:

1. Open **Settings → Agents**.
2. Pick the **OpenCode** row (not the "Open Code" label from a third-party
   plugin, if one is installed).
3. Turn on its **Chat** mode.
4. Set **Command** to the installed path, for example:
   `C:\Users\<you>\.local\bin\orca-deveco.exe`.
5. Leave arguments and environment empty unless you need them.
6. Start a new chat or restart Orca.

The **"not installed"** text and the **Install** button belong to Orca's own
OpenCode installation detector. Do not press Install if you already have
DevEco; the command override is what the chat uses. The model picker should
populate after the chat opens.

## Quick start on macOS/Linux

```sh
chmod +x bin/orca-deveco
mkdir -p "$HOME/.local/bin"
cp bin/orca-deveco "$HOME/.local/bin/orca-deveco"
```

Set the Orca OpenCode command to the absolute path of `~/.local/bin/orca-deveco`.
The POSIX wrapper resolves DevEco from `DEVECO_CLI_PATH`, then
`~/.local/bin/deveco`, then `PATH`:

```sh
export DEVECO_CLI_PATH="/absolute/path/to/deveco"
```

If DevEco is installed as `deveco.app` or another non-PATH location, set
`DEVECO_CLI_PATH` to the actual executable that accepts `acp`.

## Verify the bridge

```powershell
# Must print the OpenCode compatibility version, not DevEco's 0.2.6
& "$HOME\.local\bin\orca-deveco.exe" --version

# Must forward to DevEco and print its verbose model list
& "$HOME\.local\bin\orca-deveco.exe" models --verbose

# Optional end-to-end ACP check (uses a real DevEco login)
node .\test\acp-smoke.mjs .\dist\orca-deveco.exe
```

Execute the optional ACP check from the repository root so its test script is
available. Expected results:

1. `--version` → `1.18.31`
2. `models --verbose` → DevEco providers/models, including `deveco/...`
3. ACP smoke test → `PASS initialize`, `PASS session/new`, `PASS session/prompt`

## How it works

```text
Orca OpenCode chat
        │  ACP over stdio, using the OpenCode integration
        ▼
orca-deveco.exe
        ├── sole --version / -v probe  → print 1.18.31
        └── everything else            → spawn deveco & byte-pump stdio
                                              │
                                              ▼
                                        deveco acp
```

The version is only for Orca's OpenCode minimum-version gate. At the tested
Orca version that minimum was OpenCode 1.18.30; the bridge reports 1.18.31.
The same bridge can also be used for other OpenCode-compatible ACP CLIs, but it
has only been exercised with DevEco Code.

## Changing the compatibility version

An Orca update may raise its OpenCode minimum version and make the chat show a
"too old" error again. Update the value in both places:

- `src/OrcaDevEcoBridge.cs` → `CompatibilityVersion`
- `bin/orca-deveco` → the `printf` value

Then rebuild and reinstall. Keep the value above Orca's minimum; do not
blindly copy DevEco's own version.

## Troubleshooting

### The chat says DevEco is too old

Check that Orca's OpenCode **Command** points at the wrapper, not directly at
`deveco.exe`. A direct `deveco --version` prints `0.2.x` and is supposed to be
rejected by Orca. Run:

```powershell
& "$HOME\.local\bin\orca-deveco.exe" --version
```

If it does not print `1.18.31`, the command points at the wrong executable.

### The model list is empty

- Make sure DevEco itself is logged in (`deveco` interactive session works).
- Run `orca-deveco.exe models --verbose` and confirm it returns models.
- Start a **new** chat after changing the command.
- Check that Orca is using the OpenCode slot whose command you edited.

### "DevEco CLI not found"

Set `DEVECO_CLI_PATH` in the Orca environment fields or the system environment:

```powershell
$env:DEVECO_CLI_PATH = 'C:\Users\<you>\.local\bin\deveco.exe'
```

The wrapper also checks `%USERPROFILE%\.local\bin\deveco.exe` and `PATH`.

### DevEco still starts a plain terminal

Turn on **Chat** for the OpenCode row and use the chat's launch button. The
terminal mode intentionally remains ordinary DevEco Code.

### Install button / detector

The OpenCode detector still looks for an `opencode` installation and may show
"not installed". That detector does not drive the command override. Ignore the
badge after setting the command.

## Uninstall

In Orca, clear the OpenCode **Command** override (or restore the original
`opencode` command). Then remove the installed wrapper:

```powershell
Remove-Item "$HOME\.local\bin\orca-deveco.exe"
```

Removing the wrapper does not touch DevEco, Orca settings, or user data.

## Tested versions

| Component | Version |
|---|---|
| Orca | 1.4.309 |
| DevEco Code | 0.2.6 |
| OpenCode compatibility probe | 1.18.31 (minimum required by Orca at test time: 1.18.30) |
| ACP protocol | 1 |

Observed with DevEco 0.2.6 on Windows: `initialize` returned protocol version 1
and agent info; `session/new` returned model config options and modes;
`session/prompt` completed with `stopReason: end_turn`; a follow-up prompt in
the same session also completed.

## Development

```powershell
# Build only
pwsh ./scripts/build.ps1

# Version probe + real DevEco passthrough when DevEco is installed
pwsh ./test/version-probe.test.ps1

# ACP end-to-end check; set DEVECO_ACP_PROMPT to change the prompt
node ./test/acp-smoke.mjs ./dist/orca-deveco.exe
```

Files:

- `src/OrcaDevEcoBridge.cs` — Windows wrapper (C#, .NET Framework 4.x)
- `bin/orca-deveco` — POSIX wrapper
- `scripts/build.ps1`, `scripts/install.ps1` — Windows build/install
- `test/version-probe.test.ps1`, `test/acp-smoke.mjs` — checks
- `.github/workflows/ci.yml` — probe and argument-passing CI

## Upstream

Orca already has open requests covering native DevEco Code support and generic
ACP agents:

- [#60574 — Add DevEco Code / DevEco CLI as a supported agent](https://github.com/stablyai/orca/issues/60574)
- [#38083 — Allow user-defined ACP agents in Chat UI](https://github.com/stablyai/orca/issues/38083)

This repository is meant to make the current OpenCode slot useful today while
those integrations are decided upstream.

## License

MIT. See [LICENSE](LICENSE).
