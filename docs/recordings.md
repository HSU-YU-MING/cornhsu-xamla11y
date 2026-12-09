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
| `controls` | Each control supplies `id` and at least one measurement. `accessibility`, `resourceLookups`, `focus` and the foreground and background colours are each optional: an absent section means the producer does not measure it (shared format 1.9), not that a capture failed. An `observed` accessibility result has the platform name and normalized role. An observed empty name is `""`. An unavailable read uses `readFailed` or `notObserved` and omits name and role. The reader selects interactive roles and controls required by the scenario for name checks. |
| `controls[].focus` | An observed image includes its capture, a visible positive control, and the wait condition and time. Screenshot paths are relative to the evidence directory. Unavailable image evidence uses `readFailed` or `notObserved`. Point-in-time keyboard focus IDs have their own observations in the operation. |
| `operation` | Ordered steps have an ID, key, and action. The four actions are `navigate`, `activate`, `open-dialog`, and `close-dialog`. Observed steps carry `succeeded`. Activation and dialog steps also supply a target, and dialog steps use one instance ID to pair an open and a close. The open target is the opener. Focus observations use `observed` with `focusedControl`, `noFocus` for observed absence of focus, or `readFailed` / `notObserved` for missing evidence. |
| `operation.wait` and step waits | Record `condition`, `elapsedMs` when a wait was attempted, and `satisfied` when observed. Use `complete` when the full sequence and its waits were observed and the conditions were satisfied. An omitted or incomplete sequence cannot establish unreachability. Wait for theme animations to settle before capturing focus images. |
| Scenario expectations | Supply `scenario` and the `requiredControls` ID array in the separate file. A required control can be absent from the observed screen. The screen and its operation reject producer-supplied `requiredControls`, `requiredNodes`, `requiredRules`, and `policy`. |

Record a failed action as `succeeded: false` only when the expected effect was observed to be absent after waiting. A focused button that does nothing on Enter still passes reachability. Capture failures identify the affected control or step when available and count separately from the resolution denominator.

Keep native role and name observations separate from spoken output. For NVDA or VoiceOver review, record the actual utterance, platform, test date, and reviewer in a separate observation. The command does not derive speech from the platform name.

## Exporting a screen from a real project

On Windows, the prototype exporter writes screen data for every window of a real WPF project:

```sh
dotnet run -c Release --project prototype/UiaOracle -- export-screen <project folder> <manifest.json> <output folder>
```

The manifest supplies what cannot be measured: `tools` with the four versions and dirty states, and optionally `appCommit`
(the project's git HEAD otherwise) and `exporterVersion`. The exporter computes `fingerprint.inputs` itself from the XAML it read, so a
screen cannot claim a revision other than the one it measured. It exits 2 on a manifest or project it cannot use, 1 when a
screen it wrote fails the shared schema, and 3 when it wrote no screen or measured no control.

It writes `accessibility` only. Text measurement, resource lookups, colours and focus images have no producer yet, so those
sections are absent rather than empty — shared format 1.9. Every exported screen therefore returns exit 3 from `recording`,
because no operation was recorded; the findings in it are still real.

The exporter loads other people's XAML through the same sandbox as `check-windows`, which rewrites the markup. Two consequences
for the data:

- A name that comes from a binding, an `x:Static` reference or a resource the sandbox cannot load is replaced with a literal.
  When the platform name read back is that literal, the control reports `notObserved`: a substituted name is not a measurement.
  A name from any other source is reported as observed, an observed empty name included — a `TextBox` whose `Text` was
  substituted still has a genuinely empty accessible name, and hiding it would hide a real finding.
- A control the sandbox touched (a style that could not be applied, a template that was removed) reports `notObserved`.

The exported denominator is the set of elements the static audit judged for `control-names`, `input-names` and `list-names`,
so the two sides can be reconciled. `uiaoracle check-windows <same folder>` classifies the same elements and must report no
WRONG. Control IDs are the element's `x:Name` when it has one and a positional `n<index>` otherwise; positional IDs move when
the XAML moves, which is what `fingerprint.inputs` is for. The scenario name comes from the file path.

`uiaoracle check-export` runs the exporter on the fixed cases in [fixtures/names](../prototype/UiaOracle/fixtures/names) and
compares the result with [facts/export-names.txt](../prototype/UiaOracle/facts/export-names.txt), one line per name source. Run it
after any change to how the sandbox rewrites markup.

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
