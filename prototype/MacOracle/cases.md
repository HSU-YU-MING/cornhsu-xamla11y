# Native macOS observation cases

Run `swift dialog.swift <case>` from this directory to open the AppKit fixture and print its PID. The opener, Apply, Close and the other owner control have the accessibility identifiers `open`, `primary`, `cancel` and `other`. Run `swift observe.swift <app-pid> primary` while the dialog is open and `swift observe.swift <app-pid> open` after closing. Save the native observations separately from the normalized trace. Preserve null and empty attribute values as returned. Resolve the effective accessible name in the macOS exporter before writing the normalized `name` field. For the capture-disabled case, skip the observer.

| Case | Observation to record |
|---|---|
| Normal | Apply has role `AXButton` and an accessible label. Tab reaches it with keyboard navigation enabled. Focus returns to `open` after closing. |
| Missing name | Keep role `AXButton`, clear the icon button's accessible text, and record title and description separately. |
| Unreachable | Record the full keyboard sequence and check that focus never reaches `primary`. Verify the mouse action separately. |
| Capture disabled | Record an interrupted run and a failed tree read. |
| Activation failed | Record focus on `primary` and the absence of its expected effect after Return. |
| Wrong return | Record focus on `cancel` before closing and `other` after closing. |

Record VoiceOver utterances separately with platform, date and reviewer. These cases require a macOS session with Accessibility access for the observer and keyboard navigation configured for the test. The cases and observer have not been run on macOS.
