# Audit a keyboard recording

The `recording` command reads an exported trace and its accessibility tree. It does not launch the application or send input.

```sh
xamla11y recording samples/demo/recordings/normal.json samples/demo/recordings/expected-fingerprint.json samples/demo/recordings/expectations.json
```

The same three inputs can be given as flags, the spelling all four XAML tools share:

```sh
xamla11y --screen samples/demo/recordings/normal.json --expect-fingerprint samples/demo/recordings/expected-fingerprint.json --expectations samples/demo/recordings/expectations.json
```

The two spellings cannot be mixed (exit 2). `--screen` can be given more than once, one file per combination of the same scenario (a theme, a language): each screen is judged on its own against the same fingerprint and expectations, printed under its file name, and the run exits with the worst result (3 over 1 over 0). Two screens that record the same combination are refused (exit 2): it usually means the exporter did not switch the theme, and the run would claim both themes were recorded. With more than one screen `--json` is refused (exit 2), because the JSON report holds one recording. Baselines work across screens: a recording finding's key carries its whole combination (`recording:<scenario>@<platform>/<language>/<theme>/<controlState>/<translationMode>/<scale>/<width>x<height>`), so `--write-baseline` writes the findings of every screen into one file, `--baseline` matches each screen against its own combination, and `--prune-baseline` only clears the combinations recorded in this run.

The config file (`xamla11y.config.json`) is looked up in **the screen file's folder**, not the current folder, unless `--config <file>` names one. When several screens sit in different folders and any of them has a config file, give `--config` (otherwise exit 2), so every screen is judged with the same settings. Of the config file this entry uses `rules`, `standard`, `level` and `language`; `minCoverage`, `exclude`, `treatAs` and `themeShowsFocus` are about XAML files and are ignored here. `--config` and `--baseline` are refused (exit 2) when the file or a folder on the way to it is a symbolic link or junction inside a screen file's folder, the current folder or the git checkout, as in `audit`; `--json`, `--write-baseline` and the pruned baseline are not written into a folder reached through a link below the current folder.

Use `--json <file>` for a report with stable rule slugs and evidence. The console also supports `--lang zh-Hant`. The three rules warn by default. `--fail-on warn` gates warnings and a verified activation failure. The `rules` map in `--config <file>` can override a rule's severity. Exit 3 takes precedence whenever evidence is incomplete, even if a rule found a problem in the available evidence. Exit 2 means the command, file or schema version could not be read.

Use a dedicated baseline per entry. `--write-baseline <file>` records known findings. `--baseline <file> --prune-baseline` removes stale findings only for the recorded combinations and enabled rules. A baseline written before 0.7 (keys of the form `recording:<scenario>`, without the combination) is refused with exit 2; rewrite it with `--write-baseline`. An untrustworthy run leaves the baseline intact: `--write-baseline` then prints the reason and `baseline not written` and exits 3; a written one says how many findings it recorded and where. Recording findings use scenario and node identifiers and have no XAML source location.

## Shared screen input, version 1

The three positional files are the screen recording, an independently supplied expected fingerprint, and the version-controlled scenario expectations. The reader validates the screen against the [byte-identical copy of XamlAudit's schema](../schemas/screen.schema.json). The [complete and interrupted XamlAudit samples](../samples/shared-screens) use the same reader.

| Input | Contract |
|---|---|
| Screen identity | `screenFormatVersion: 1`, `runId` and `combination` identify the screen and scenario. The scenario must match the expectations file. A mismatch returns exit 2. |
| `fingerprint` | Match `appCommit`, `exporterVersion`, all input paths and their recorded SHA-256 strings, and the version and dirty state of `XamlContrast`, `XamlKeys`, `XamlFit`, and `XamlA11y`. Supply the expected fingerprint independently from the build and toolchain. Input order is immaterial. A mismatch between valid fingerprints returns exit 3. |
| `controls` | Each control supplies `id` and at least one measurement. `accessibility`, `resourceLookups`, `focus`, `colourMeasurement` and the foreground and background colours are each optional: an absent section means the producer does not measure it (shared format 1.9), not that a capture failed. This reader does not read `colourMeasurement` (shared format 1.10) and skips it, which is what 1.7 promises an existing reader may do; two tests in `RecordingTests` hold that promise to the new section. An `observed` accessibility result has the platform name and normalized role. An observed empty name is `""`. An unavailable read uses `readFailed` or `notObserved` and omits name and role. The reader selects interactive roles and controls required by the scenario for name checks. |
| `controls[].focus` | An observed image includes its capture, a visible positive control, and the wait condition and time. Screenshot paths are relative to the evidence directory. Unavailable image evidence uses `readFailed` or `notObserved`. Point-in-time keyboard focus IDs have their own observations in the operation. |
| `operation` | Ordered steps have an ID, key, and action. The four actions are `navigate`, `activate`, `open-dialog`, and `close-dialog`. Observed steps carry `succeeded`. Activation and dialog steps also supply a target, and dialog steps use one instance ID to pair an open and a close. The open target is the opener. Focus observations use `observed` with `focusedControl`, `noFocus` for observed absence of focus, or `readFailed` / `notObserved` for missing evidence. |
| `operation.wait` and step waits | Record `condition`, `elapsedMs` when a wait was attempted, and `satisfied` when observed. Use `complete` when the full sequence and its waits were observed and the conditions were satisfied. An omitted or incomplete sequence cannot establish unreachability. Wait for theme animations to settle before capturing focus images. |
| Scenario expectations | Supply `scenarioFormatVersion: 1`, `scenario` and the `requiredControls` ID array in the separate file ([XamlAudit's scenario schema](../schemas/scenario.schema.json)). A missing or different version, or no `requiredControls`, returns exit 2. `requiredRules.XamlA11y` may name the recording rules (`recorded-missing-name`, `task-node-unreachable`, `dialog-focus-not-restored`); any other name, a static rule included, returns exit 2. When the list is present and names no keyboard rule (neither `task-node-unreachable` nor `dialog-focus-not-restored`), the scenario is names only: a missing or incomplete keyboard sequence is not a capture failure, the keyboard half is skipped, and the console and the JSON report (`summary.keyboardNotRequired`) say so — a skipped half is not a clean keyboard. A complete sequence is still judged. With no `requiredRules.XamlA11y`, every rule is required and an incomplete sequence stays a capture failure. The other tools' `requiredRules` lists and their `controls` fields are not read, so one file serves all four tools. A required control can be absent from the observed screen. The screen and its operation reject producer-supplied `requiredControls`, `requiredNodes`, `requiredRules`, and `policy`. |

Record a failed action as `succeeded: false` only when the expected effect was observed to be absent after waiting. A focused button that does nothing on Enter still passes reachability. Capture failures identify the affected control or step when available and count separately from the resolution denominator.

Keep native role and name observations separate from spoken output. For NVDA or VoiceOver review, record the actual utterance, platform, test date, and reviewer in a separate observation. The command does not derive speech from the platform name.

## Exporting a screen from a real project

On Windows, the prototype exporter writes screen data for every window of a real WPF project:

```sh
dotnet run -c Release --project prototype/UiaOracle -- export-screen <project folder> <manifest.json> <output folder> [--focus] [--colours] [--text] [--lookups]
```

The manifest supplies what cannot be measured: `tools` with the four versions and dirty states, and optionally `appCommit`
(the project's git HEAD otherwise) and `exporterVersion`. The exporter computes `fingerprint.inputs` itself from the XAML it read, so a
screen cannot claim a revision other than the one it measured. It exits 2 on a manifest or project it cannot use, 1 when a
screen it wrote fails the shared schema, and 3 when it wrote no screen or measured no control.

It writes `accessibility`, the keyboard trace, with `--focus` the focus images, with `--colours` the composited
colours, with `--text` the text measurements and with `--lookups` the resource lookups. Every optional section of
shared format 1 now has a producer.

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

### The keyboard trace

The exporter records `operation` by driving WPF's own focus traversal — `MoveFocus`, which is what `KeyboardNavigation` runs
when Tab is pressed — from the window's first tab stop until focus returns to a stop it already visited. It does not inject key
events: that needs the window in the foreground, which would take the keyboard away from whoever is building. A control that
handles Tab in its own `KeyDown` (a `TextBox` with `AcceptsTab`, a `DataGrid`) therefore behaves differently in the real app
than in this trace, and that is a blind spot of this section.

Every step is `navigate`. **No `activate` and no dialog steps, on purpose**: the sandbox loads cleaned XAML with no code-behind,
no commands and no event handlers, so pressing Space here cannot do anything. Recording `activate` with `succeeded: false`
would make the consumer report "The focused node did not activate" about an app where it does activate — a fabricated finding,
which is worse than a missing one. Neither omission turns into a pass: `DialogFocusRule` produces no decision at all when there
are no dialog steps.

`operation.state` is `complete` only when the focus cycle closed. Two things leave it `incomplete`, and the consumer then
refuses to judge keyboard reachability for that screen:

- Focus never landed, the traversal hit a dead end, or it ran past 200 stops.
- The screen carries a `DataTemplate`. The sandbox hoists every template into a synthetic host so the names inside it can be
  measured, so those controls' names are real but **their position in the Tab order is the sandbox's, not the project's** — in
  the real app they appear with the data, zero times or fifty. Claiming a complete cycle there would hand the consumer a Tab
  order that does not exist.

Focus is read from `Keyboard.FocusedElement` while the window holds keyboard focus, and from the window's own focus scope
otherwise; when neither can be read the step records `readFailed`, not `noFocus`. A `Menu` or a `ToolBar` is its own focus
scope, so asking only the window returns nothing while focus is really inside the menu. When focus lands on a template part —
an editable `ComboBox` puts it on `PART_EditableTextBox` — the step names the control that owns the part, because that is where
the user and the screen reader consider focus to be. A stop the static audit never judged keeps its `x:Name`, or gets a
positional `f<index>`; it appears in the trace but not in `controls`, which only carries measurements.

Each run prints how the recorded order compares with the static Tab walk (`TabWalk`), restricted to the elements both sides
name. The static walk reports when it is knowingly partial — the traversal was cut, it stopped at a focus trap, some stops
start hidden, some are in popups, some it is unsure about — and those screens are counted as not compared rather than as
disagreements: a disagreement there would dress "I did not see it" up as "I saw something different". Across Cornea, Kindling
and QuillNest (41 screens, 637 steps) 8 screens were comparable and all 8 agreed.

### Recorded resource lookups

`--lookups` adds the `resourceLookups` section. A static scan can see that a key is referenced and whether the
dictionaries it can find define it; this records what a lookup resolved to on a screen that really rendered.

**This section is unlike the other three: it has a state that fails a build.** XamlKeys turns `NotFound` into a
`RecordedViolation`, which gates; `Found` and `Unknown` are only counted. So the dangerous mistake here is not missing
a broken key — it is inventing one. A fabricated `NotFound` turns a green build red, and the reason would be that this
sandbox was missing a dictionary.

**So `NotFound` is only written when the resource environment can be shown to be complete.** Three things can make it
incomplete, and each was found by looking rather than by reasoning:

- **A dictionary this sandbox could not load.** `Cleaner.LoadDictionary` used to walk straight past a `Source` it could
  not resolve in the project (another assembly, a generated file), with no record at all, and a theme that failed to
  parse only printed a line under `ORACLE_VERBOSE`. Both now go into `Cleaner.UnloadedDictionaries`.
- **Code that touches resources.** Theme switching is almost always done in code-behind, and the sandbox does not run
  code-behind, so those keys are invisible to it. Any `.cs` or `.vb` in the project that mentions `MergedDictionaries`,
  `SetResourceReference`, `.Resources[`, `FindResource` or `Application.LoadComponent` is enough. A mention in a comment
  counts too: over-counting pushes results toward `Unknown`, which is the safe direction.
- **Hoisted templates.** WPF resolves a key by walking up the tree, and hoisting moves a template to a synthetic host
  (note 78), so the path up is not the app's.

When any of these holds, every lookup on that screen is `Unknown` and the exporter prints why — it does not go quiet:

```
resource lookups: 10 decided (10 found, 0 not found), 2 unknown (of those, 0 on controls that were not in the tree); 0 control(s) reached no lookup
  1 screen(s) could not be asked whether a key is missing — Theme.cs uses MergedDictionaries, so code adds or replaces resources this sandbox never runs
```

The positive control is built into the fixtures rather than asserted in a comment: `fixtures/lookups` and
`fixtures/lookups-code` hold **the same XAML, byte for byte**, and differ only by one `.cs` file that calls
`MergedDictionaries.Add`. In the first, `NoSuchBrush` is `NotFound`; in the second the same key is `Unknown`.
`check-export` runs both. Reverting the fix that made this work (comparing the absolute path instead of the
project-relative one when skipping `obj`/`bin`) makes `lookups-code` write two `NotFound`s and the check exits 2.

**What counts as a lookup of a control** is its own attributes plus the `Setter` values of the style chain applied to
it and its custom template. The first version recorded only the element's own attributes, and on Cornea that produced
61 controls and **zero lookups** — real apps put their brushes in styles. With the style half included, QuillNest
yields 1009. But the style half stops at a line: when `StyleIndex.ChainsOf` returns more than one chain, or the chain
reaches outside the project, whether this control looks that key up is itself uncertain, so only the element's own
attributes are recorded and the count is printed. Property-element form
(`<Button.Background><StaticResource …/></Button.Background>`) is still not read. Recording less does not lie: a key
that never appears is `key-never-observed` on the XamlKeys side — a gap, not a failure.

Fed a real QuillNest screen, XamlKeys reports 14 lookups decided, all found, and 131 keys the static scan knows about
that this run never reached — keys used only in dialogs nobody opened. Exit 0.

### Measured text

`--text` adds the `text` section. A static scan computes how wide a string *should* be from a font metrics table; this
measures how it was actually laid out on this screen — and XamlFit has had the reading half (`xamlfit screen`) since
2026-12-09 without a single real recording to read.

Four things here are deliberate, and each one is deliberate because the obvious alternative lies:

**The declared font has to reach the window.** The `Cleaner` used to drop every `*FontFamily` attribute, on the
reasoning that a font has nothing to do with an accessible name — true, while names were all this exporter wrote. The
fixture declares `Segoe UI`, `Consolas` and `NoSuchFontFamily`; before the fix all three loaded as
`Microsoft JhengHei UI`, this machine's system default. Measuring that would put a width from the wrong font into
every row, and the consumer would recompute with the same wrong font, agree with itself, and report that the text fits.
A family list is now carried through; a declaration that cannot be carried (a path, a `pack://` uri) goes into
`DroppedFonts` and no text on that screen is measured at all — same rule as `DroppedColours`, for the same reason.

**"Clipped" is observed, not inferred.** This WPF has no `IsTextTrimmed` to ask (checked: only `TextTrimming`). What is
observable is that the glyphs drawn do not spell the whole string — the fixture's `cut` draws six characters and an
ellipsis for a fifteen-character string. Inferring it from "required width exceeds available width" would be a different
claim, and it is the consumer's to make: text can overflow its box without being cut, and that still has to be
reported (XamlFit's own note 72). The fixture pins both: `cut` is `clipped: true`, `narrow` is `clipped: false` with
a required width well over the available one.

**Available width is the intersection of the ancestors, not the element's own width.** Three ways of measuring it each
fail a different row: the element's own `ActualWidth` reads 97.5 for `narrow`, which is the width it overflowed to;
the layout slot reads 345.6 for `cut`, which is the panel's width. Walking up and intersecting each ancestor's box
is the only one right in all six measured rows.

**`resolvedFontRuns` describes the string, not the pixels.** The format enforces in code that the runs partition the
text exactly (`ScreenSchema.CheckFontRuns`), and the ellipsis a trimmed run draws is not a character of the string, so
reading the runs off the real render cannot add up. They come from a second render with trimming and wrapping off —
the same trick the colour capture uses when it hides the text to read the background. Widths, line count and available
width still come from the real render; only the families and their character counts come from the second one. The
exporter's own schema check caught this and wrote no screen at all, which is what that check is for.

A control whose text this exporter cannot describe honestly gets no `text` section: more than one text under one id, a
`TextBlock` built from inlines (its `.Text` is the empty string, so a width would be 0 and the control would fit
forever), a literal the Cleaner substituted, a line break the format's `singleLineText` cannot carry, or runs that do
not cover the string. The fixture (`fixtures/text` → `facts/export-text.txt`) holds all of it, and `check-export` runs
it for real.

Fed to the consumer, the fixture's eight controls come back as: `cut` → `text-clipped`, `narrow` → `text-overflows`,
`fits`/`mixed`/`wrapped` decided and passing, `fallback` → `unverified-fit` (the declared family is not in the metrics
file, so nothing can cross-check it — counted, never a pass), `runs`/`twotexts` → `no-text-section`. Exit 1.

### Composited colours

`--colours` adds the `colourMeasurement` section (shared format 1.10). What a static scan can read is the colour a style
declares; what this measures is the colour that ends up on the screen. Those differ, and the difference is the whole
point: an external trial user reported a screen on 2026-11-25 where XamlContrast passed all 757 pairs while the running app showed
black text on a purple field at 2.66:1. The tool had not miscalculated — it was grading a colour that never got painted.

The background is read from a capture taken with the text hidden, sampled inside the text's own bounds. Hiding means
setting `Foreground` to `Transparent`, not collapsing the element, so the layout cannot move and the sample box still
describes the same piece of screen; across 40 screens of three projects the layout never moved. The bounds carry no
margin: the focus section adds 8 pixels because a focus ring is drawn outside the element, and reusing that margin here
pulled the control's own border into the sample and dropped the share of text sitting on a single colour from 87% to 45%.
Sampling the colour at the edge of drawn glyphs is what the format's `backgroundFromTextHiddenCapture` exists to rule
out: those pixels are antialiasing, a blend that is neither the text nor the background.

The foreground is the live `Foreground` brush — after styles, themes and triggers — composited over the measured
background through its own alpha and the opacity chain above it. Of 955 rendered text runs, every single foreground was
an opaque solid brush, so the compositing step rarely changes anything; it is still done, because what the format
guarantees is that the value has been composited.

**Nothing is published that the picture does not confirm.** Every pixel in the box, composited over the measured
background, has to fall between the two measured colours, and at least one pixel has to reach the foreground end. Three
things fail that test, all of them found by running it:

- Text the same colour as its background. The segment collapses to a point, so there is nothing to verify, and "this app
  really draws invisible text" cannot be told from "the sandbox did not paint this screen the way the app does". The
  second really happens: QuillNest's `CalendarView` has 55 controls whose `Tag="Active"` trigger sets `Foreground` to
  `White` and `Background` to a `DynamicResource` that resolves to `#00FFFFFF` — fully transparent. The white text
  survives, the field behind it does not, and the pair measures as white on white at 1.00:1. Fabricating 55 findings is
  worse than missing one.
- A colour emoji. `📅` and `⚙️` are not drawn in the foreground brush at all, so their pixels are nowhere near the
  segment.
- A neighbour's text in the same box. Text bounds overlap, and a neighbour's glyphs are usually a different colour.

Glyph pixels in a `RenderTargetBitmap` are premultiplied and not fully opaque — in one 229×15 run, 932 of its pixels
carried an alpha below 255 while the background around them was 255. They have to be composited back over the background
before they can be compared; without that step a whole screen of ordinary text fails the check, which is how this was
found.

A screen that references a paint resource the sandbox could not find reports `readFailed` for every control on it,
including the ones whose colours are written out literally. A dropped `DynamicResource` leaves the property at its
default, so what was drawn is ours and not the project's, and picking which controls on that screen are still usable
would be a guess.

Across Cornea, Kindling and QuillNest: 164 controls measured, 305 unresolved, and 541 rendered text runs that belong to
no exported control — the section's unit is the control, and half the text on a screen sits in something the exporter
does not export. Of the 164 measured pairs, six fall below 4.5:1, and no pair measures 1.00:1. Four of the six are one
Kindling view whose text declares `#A0A0A0` on `#272727` — 5.3:1 on paper — and draws `#6d6d6d` on `#272727`, 2.89:1,
because an opacity above it dims the text and not the field behind it. That is the case a static scan cannot reach.

When an opacity sits above the element that paints the background, both colours are dimmed and the foreground cannot be
recovered: the screen shows `opacity × text + (1 − opacity) × whatever is further back`, and what is further back is not
in the capture. Two unknowns, one equation. Those report `readFailed` rather than a computed guess.

### Resource lookups: why this exporter does not record them

Neither exporter emits `resourceLookups`, and that is a property of how they load a screen, not an
oversight to fill in later.

`ScreenExport` does not run the app. It loads **one XAML document on its own** through `SafeMarkup`,
with no `App.xaml` and none of the application's merged dictionaries, and when the document uses a
resource it cannot find, `TryLoad` records the key and **removes the attribute that used it**, then
retries. So in that sandbox a key the real app resolves perfectly comes up missing, and the reference
is deleted rather than observed. A lookup result read there would say nothing about the application —
the same reason `CaptureColours` returns `readFailed` for every control once `DroppedColours` is not
empty (landmine 9).

`RecordedDialog` builds its windows in C# (`new Button`, `new TextBlock`). There is no XAML and no
resource dictionary, and nothing in it ever asks what a lookup returned.

It used to write `"resourceLookups": []` anyway. An empty array is a claim — "I looked at this
control's lookups and this run reached none" — and nobody had looked. Omitting the section says the
true thing instead: this producer does not measure it (shared format 1.9). XamlKeys' `--screen` entry
keeps those two apart as `no-lookup-section` and `no-lookup-reached`, so the empty array was a lie
told to a consumer that cares about the difference. Worse, it was a lie that would have survived
someone adding a `{DynamicResource}` to that dialog, with nothing going red.
`RecordingTests.A_recording_never_claims_to_have_looked_at_lookups_it_did_not` holds the committed
recordings to this.

A producer that can fill the section has to **run the application**, with its own `App.xaml` and
merged dictionaries in scope, and then either observe the framework's own lookups or probe each
element's live resource reference in the real tree. That is a different kind of producer from either
of these two, and it is the one the shared format is still waiting for.

### Focus indicators

`--focus` adds the `focus` section. It is off by default because it renders the window once per control and writes one
PNG per control into the output folder — real pixels from the project's own screens, which end up in CI artifacts.

The measurement is a pixel comparison. Focus is cleared, the window is rendered, and then for each control focus is moved
to it, the window is rendered again, and the two are compared inside the control's bounds plus 8 pixels, because a focus
ring is drawn just outside the control. `indicatorVisible` is true when any pixel changed. The screenshot stored is that
crop, not the whole window: what has to be judged is whether the focus indicator can be seen, and the crop is enough for
that while keeping the project's other content out of the artifact.

Focus is moved with `Keyboard.Focus`, not by pressing Tab, because `Diag.ShowFocusVisuals` sets
`KeyboardNavigation.AlwaysShowFocusVisual`, which removes the "the last input device was the keyboard" condition that
otherwise leaves the ring undrawn (the trap that made the first focus measurement read zero everywhere). This section
does **not** take the keyboard: an off-screen window that was never activated measures the same 485 pixels on a plain
button as an activated one.

Three things keep it honest, and each has a fixed case in [fixtures/focus](../prototype/UiaOracle/fixtures/focus):

- **A screen with no positive control reports `readFailed` for every control on it.** The positive control is the control
  on that same screen whose indicator changed the most pixels; it proves that this window can draw a focus ring and that
  the capture can see it. If nothing on the screen showed an indicator, "no pixel changed" cannot be told apart from "we
  could not see it", and a broken sandbox would otherwise report a whole application as having no visible focus. The
  shared format requires a positive control for every observed focus section, which is this rule written into the format.
- **A text entry whose capture shows no change reports `readFailed`, not `indicatorVisible: false`.** A caret is drawn
  outside the retained visual tree, so `RenderTargetBitmap` never captures it. Measured on real projects: of seven
  controls first reported as drawing no indicator, five were text entries — Cornea's two editable `ComboBox`es (focus
  lands on `PART_EditableTextBox`) and three of Kindling's `TextBox`es. Reporting those as findings would be fabrication;
  the two that remain are real.
- **A control that was not rendered, cannot take focus, or did not receive it has no `focus` section at all.** The
  consumer treats any state other than `observed` as a capture failure and stops trusting the screen, so a control that
  was never in scope must not carry one — an absent section is how the format says "the producer did not measure this"
  (shared format 1.9).

Across Cornea, Kindling and QuillNest: 529 controls measured, 3 drawing no focus indicator, 221 without a section, 21 not
read because of the caret, and no screen without a positive control. 550 screenshots, 2.1 MB in total.

**No rule reads `indicatorVisible` yet, on purpose.** The consumer currently only checks that the section's state is
`observed`. A gate on the boolean would be built on "any pixel changed", and the plain WPF controls measure 485 pixels
for a `Button`, 530 for a `CheckBox`, 205 for a `TextBox`, 119 for a closed `ComboBox` and 15 for an editable one — so
the difference between a clear ring and almost nothing is a difference the boolean cannot carry. Whether an indicator is
large or contrasty enough to count is a size and contrast judgment, which is XamlFit's and XamlContrast's territory, and
the shared format has no field for the amount. The data is recorded so that the rule can be written on evidence rather
than on a guess.

`uiaoracle check-export` runs the exporter on seven fixed cases and compares the result with a frozen file,
one line per name source, step or control: [fixtures/names](../prototype/UiaOracle/fixtures/names) against
[facts/export-names.txt](../prototype/UiaOracle/facts/export-names.txt),
[fixtures/walk](../prototype/UiaOracle/fixtures/walk) against [facts/export-walk.txt](../prototype/UiaOracle/facts/export-walk.txt),
[fixtures/focus](../prototype/UiaOracle/fixtures/focus) against [facts/export-focus.txt](../prototype/UiaOracle/facts/export-focus.txt),
[fixtures/colour](../prototype/UiaOracle/fixtures/colour) against [facts/export-colour.txt](../prototype/UiaOracle/facts/export-colour.txt),
[fixtures/text](../prototype/UiaOracle/fixtures/text) against [facts/export-text.txt](../prototype/UiaOracle/facts/export-text.txt), and
[fixtures/lookups](../prototype/UiaOracle/fixtures/lookups) and [fixtures/lookups-code](../prototype/UiaOracle/fixtures/lookups-code)
against [facts/export-lookups.txt](../prototype/UiaOracle/facts/export-lookups.txt) and
[facts/export-lookups-code.txt](../prototype/UiaOracle/facts/export-lookups-code.txt). Run it after any change to
how the sandbox rewrites markup, or to how focus, colour, text or a lookup is read.

Naming cases runs only those: `check-export lookups lookups-code`. A name that is not a case is an error, not an
empty run — a run of nothing green looks exactly like all seven passing. CI runs all seven on a Windows runner,
which is what keeps `NotFound` honest: it is the only lookup state that stops a build, and until then nothing
outside this machine checked when the exporter dares to write it.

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
