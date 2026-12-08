# Audit a keyboard recording

The `recording` command reads an exported trace and its accessibility tree. It does not launch the application or send input.

```sh
xamla11y recording samples/demo/recordings/normal.json samples/demo/recordings/expected-fingerprint.json samples/demo/recordings/expectations.json
```

Use `--json <file>` for a report with stable rule slugs and evidence. The console also supports `--lang zh-Hant`. The three rules warn by default. `--fail-on warn` gates warnings and a verified activation failure. The `rules` map in `--config <file>` can override a rule's severity. Exit 3 takes precedence whenever evidence is incomplete, even if a rule found a problem in the available evidence. Exit 2 means the command, file or schema version could not be read.

Use a dedicated baseline per entry. `--write-baseline <file>` records known findings. `--baseline <file> --prune-baseline` removes stale findings only for the recorded scenario and enabled rules. An untrustworthy run leaves the baseline intact. Recording findings use scenario and node identifiers and have no XAML source location.

## Shared screen input, version 1

The three positional files are the screen recording, an independently supplied expected fingerprint, and the version-controlled scenario expectations. The reader validates the screen against the [byte-identical copy of XamlAudit's schema](../schemas/screen.schema.json). The [complete and interrupted XamlAudit samples](../samples/shared-recordings) use the same reader.

| Input | Contract |
|---|---|
| Screen identity | `screenFormatVersion: 1`, `runId` and `combination` identify the screen and scenario. The scenario must match the expectations file. A mismatch returns exit 2. |
| `fingerprint` | Match `appCommit`, `exporterVersion`, all input paths and their recorded SHA-256 strings, and the version and dirty state of `XamlContrast`, `XamlKeys`, `XamlFit`, and `XamlA11y`. Supply the expected fingerprint independently from the build and toolchain. Input order is immaterial. A mismatch between valid fingerprints returns exit 3. |
| `controls` | Each control supplies `id`, `accessibility`, `resourceLookups`, and `focus`. An `observed` accessibility result has the platform name and normalized role. An observed empty name is `""`. An unavailable read uses `readFailed` or `notObserved` and omits name and role. The reader selects interactive roles and controls required by the scenario for name checks. |
| `controls[].focus` | An observed image includes its capture, a visible positive control, and the wait condition and time. Screenshot paths are relative to the evidence directory. Unavailable image evidence uses `readFailed` or `notObserved`. Point-in-time keyboard focus IDs have their own observations in the operation. |
| `operation` | Ordered steps have an ID, key, and action. The four actions are `navigate`, `activate`, `open-dialog`, and `close-dialog`. Observed steps carry `succeeded`. Activation and dialog steps also supply a target, and dialog steps use one instance ID to pair an open and a close. The open target is the opener. Focus observations use `observed` with `focusedControl`, `noFocus` for observed absence of focus, or `readFailed` / `notObserved` for missing evidence. |
| `operation.wait` and step waits | Record `condition`, `elapsedMs` when a wait was attempted, and `satisfied` when observed. Use `complete` when the full sequence and its waits were observed and the conditions were satisfied. An omitted or incomplete sequence cannot establish unreachability. Wait for theme animations to settle before capturing focus images. |
| Scenario expectations | Supply `scenario` and the `requiredControls` ID array in the separate file. A required control can be absent from the observed screen. The screen and its operation reject producer-supplied `requiredControls`, `requiredNodes`, `requiredRules`, and `policy`. |

Record a failed action as `succeeded: false` only when the expected effect was observed to be absent after waiting. A focused button that does nothing on Enter still passes reachability. Capture failures identify the affected control or step when available and count separately from the resolution denominator.

Keep native role and name observations separate from spoken output. For NVDA or VoiceOver review, record the actual utterance, platform, test date, and reviewer in a separate observation. The command does not derive speech from the platform name.

## Demo cases and native checks

The six JSON inputs in [samples/demo/recordings](../samples/demo/recordings) are synthetic versions of the same Settings dialog. Run them with the same [expected fingerprint](../samples/demo/recordings/expected-fingerprint.json) and [scenario expectations](../samples/demo/recordings/expectations.json). The platform expectations below are case specifications to verify interactively.

| Recording | Expected outcome | Native case |
|---|---|---|
| [normal.json](../samples/demo/recordings/normal.json) | Pass | Read the primary button's name and role, Tab to it, press Enter, close the dialog, verify focus on the opener. |
| [missing-name.json](../samples/demo/recordings/missing-name.json) | `recorded-missing-name` | Read the empty platform name on the icon button. |
| [unreachable.json](../samples/demo/recordings/unreachable.json) | `task-node-unreachable` | Complete the Tab sequence, observe that it skips Apply, and verify Apply still responds to a mouse click separately. |
| [capture-disabled.json](../samples/demo/recordings/capture-disabled.json) | `CaptureFailed`, exit 3 | Disable the accessibility capture and interrupt the trace. |
| [activation-failed.json](../samples/demo/recordings/activation-failed.json) | Activation warning | Tab to Apply and verify Enter has no effect. |
| [wrong-return.json](../samples/demo/recordings/wrong-return.json) | `dialog-focus-not-restored` | Close the dialog and observe focus on the other control. |

Native name and role expectations are in [recorded-name.txt](../prototype/UiaOracle/facts/recorded-name.txt). The reachability and activation expectations are in [recorded-keys.txt](../prototype/UiaOracle/facts/recorded-keys.txt). Dialog focus expectations are in [recorded-focus.txt](../prototype/UiaOracle/facts/recorded-focus.txt). Facts describe expected results pending native verification.

On Windows, run `dotnet run -c Release --project prototype/UiaOracle -- record-dialog <case> <fingerprint.json> <new-output.json>`. Use the keys printed by the window, wait for the console observation after each key, and finish with F12 on the owner window. For the mouse-only case, verify the click in a separate run so the keyboard trace contains only keyboard input. The fingerprint file must describe the native run. The dialog oracle records keyboard focus IDs and accessible names. Its control focus indicator images are `notObserved`, which the recording command counts as missing evidence. For macOS, see the [native AX observer cases](../prototype/MacOracle/cases.md).
