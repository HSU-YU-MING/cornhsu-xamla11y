# Native macOS observation cases

Run `swift dialog.swift <case>` from this directory to open the AppKit fixture and print its PID. The opener, Apply, Close and the other owner control have the accessibility identifiers `open`, `primary`, `cancel` and `other`. Run `swift observe.swift <app-pid> primary` while the dialog is open and `swift observe.swift <app-pid> open` after closing. Save native AX observations separately and preserve null and empty native attribute values. Export the shared screen format with `combination.platform` set to `macos` and the matching scenario. Map `AXButton` to `button` and resolve the effective name before writing `controls[].accessibility` as `observed`. Use `readFailed` or `notObserved` without a name or role when unavailable. Record keyboard steps under `operation` with focus observations, dialog instance IDs and wait timing. Keep required control IDs in the separate scenario expectations file. Use `focus.state: "notObserved"` for controls without focus indicator evidence.

| Case | Observation to record |
|---|---|
| Normal | Apply has role `AXButton` and an accessible label. Tab reaches it with keyboard navigation enabled. Focus returns to `open` after closing. |
| Missing name | Keep role `AXButton`, clear the icon button's accessible text, and record title and description separately. |
| Unreachable | Record the full keyboard sequence and check that focus never reaches `primary`. Verify the mouse action separately. |
| Capture disabled | Skip the observer, mark the operation incomplete, and mark unavailable accessibility observations as `notObserved`. |
| Activation failed | Record focus on `primary` and the absence of its expected effect after Return. |
| Wrong return | Record focus on `cancel` before closing and `other` after closing. |

Record VoiceOver utterances separately with platform, date and reviewer. These cases require a macOS session with Accessibility access for the observer and keyboard navigation configured for the test. The cases and observer have not been run on macOS.
