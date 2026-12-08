# Audit a keyboard recording

The `recording` command reads an exported trace and its accessibility tree. It does not launch the application or send input.

```sh
xamla11y recording samples/demo/recordings/normal.json samples/demo/recordings/expected-fingerprint.json
```

Use `--json <file>` for a report with stable rule slugs and evidence. The console also supports `--lang zh-Hant`. The three rules warn by default. `--fail-on warn` gates warnings and a verified activation failure. The `rules` map in `--config <file>` can override a rule's severity. Exit 3 takes precedence whenever evidence is incomplete, even if a rule found a problem in the available evidence. Exit 2 means the command, file or schema version could not be read.

Use a dedicated baseline per entry. `--write-baseline <file>` records known findings. `--baseline <file> --prune-baseline` removes stale findings only for the recorded scenario and enabled rules. An untrustworthy run leaves the baseline intact. Recording findings use scenario and node identifiers and have no XAML source location.

## Normalized input contract, version 1

This contract is exercised by the samples in this repository. Its correspondence to the shared XamlAudit screen schema still needs verification against that schema.

| Input | Contract |
|---|---|
| `schemaVersion` | Integer `1`. |
| `scenario` | Stable, nonblank identifier for one task and its fixed coverage. Use the same identifier only for comparable runs. |
| `fingerprint` | Full commit hash, `exporter` and `exporterVersion`, Boolean `dirty`, and `tools` with exactly four version strings under `xamla11y`, `xamlcontrast`, `xamlfit`, and `xamlkeys`. Supply the second CLI argument independently from the expected build and toolchain. All values must match. |
| `treeStatus`, `nodes` | A successful read has `treeStatus: "captured"` and a nonempty list of uniquely identified nodes. A node contains `id`, normalized `role`, Boolean `interactive`, and the platform-read `name`. `name: ""` records an observed empty name. A missing or null name on an interactive node is missing evidence. Noninteractive nodes may omit the name. |
| `requiredNodes` | Nonempty list of unique IDs authored with the task. An ID can be absent from the observed tree. |
| `operationStatus`, `steps` | Use `"complete"` only when the full planned keyboard sequence was captured. Each step has a unique `id`, the keyboard `key`, an `action` (`navigate`, `activate`, `open-dialog` or `close-dialog`), Boolean `succeeded`, and `focusBefore` and `focusAfter` IDs. An empty focus ID records an observed absence of focus. A null or missing ID means there is no observation. An activation needs a `target` and an observed action outcome. Each open and close needs a `target` and matching `dialog` instance ID. The open target is the focused opener. |
| `wait` | Record the operation's wait `condition`, whether it was `satisfied`, and the observed `elapsedMilliseconds`. An interrupted operation or unsatisfied wait cannot establish that a node was unreachable. |
| `focusMeasurement` | Optional screenshot evidence requires a visible positive control (`positiveControlVisible: true`) and a completed `settle` wait with condition, satisfaction and elapsed milliseconds. With simulated keys on WPF, prove that the focus visual actually rendered before interpreting an image. Wait for theme animations to settle. These three rules do not infer focus visibility from screenshots. |

Exporters supply the normalized roles, focus IDs, and keyboard outcomes. Record an action as failed only when its expected effect was observed to be absent at the end of the wait. A focused button that does nothing on Enter is an activation failure, and the reachability check for that node passes.

Keep native role and name observations separate from spoken output. For NVDA or VoiceOver review, record the actual utterance, platform, test date, and reviewer in a separate observation. The command does not derive speech from the platform name.

## Demo cases and native checks

The six JSON inputs in [samples/demo/recordings](../samples/demo/recordings) are synthetic versions of the same Settings dialog. Run them with the same [expected fingerprint](../samples/demo/recordings/expected-fingerprint.json). The platform expectations below are case specifications to verify interactively.

| Recording | Expected outcome | Native case |
|---|---|---|
| [normal.json](../samples/demo/recordings/normal.json) | Pass | Read the primary button's name and role, Tab to it, press Enter, close the dialog, verify focus on the opener. |
| [missing-name.json](../samples/demo/recordings/missing-name.json) | `recorded-missing-name` | Read the empty platform name on the icon button. |
| [unreachable.json](../samples/demo/recordings/unreachable.json) | `task-node-unreachable` | Complete the Tab sequence, observe that it skips Apply, and verify Apply still responds to a mouse click separately. |
| [capture-disabled.json](../samples/demo/recordings/capture-disabled.json) | `CaptureFailed`, exit 3 | Disable the accessibility capture and interrupt the trace. |
| [activation-failed.json](../samples/demo/recordings/activation-failed.json) | Activation warning | Tab to Apply and verify Enter has no effect. |
| [wrong-return.json](../samples/demo/recordings/wrong-return.json) | `dialog-focus-not-restored` | Close the dialog and observe focus on the other control. |

Native name and role expectations are in [recorded-name.txt](../prototype/UiaOracle/facts/recorded-name.txt). The reachability and activation expectations are in [recorded-keys.txt](../prototype/UiaOracle/facts/recorded-keys.txt). Dialog focus expectations are in [recorded-focus.txt](../prototype/UiaOracle/facts/recorded-focus.txt). Facts describe expected results pending native verification.

On Windows, run `dotnet run -c Release --project prototype/UiaOracle -- record-dialog <case> <fingerprint.json> <new-output.json>`. Use the keys printed by the window, wait for the console observation after each key, and finish with F12 on the owner window. For the mouse-only case, verify the click in a separate run so the keyboard trace contains only keyboard input. The fingerprint file must describe the native run. For macOS, see the [native AX observer cases](../prototype/MacOracle/cases.md).
