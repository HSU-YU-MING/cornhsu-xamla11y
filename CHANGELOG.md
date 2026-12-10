# Changelog

All notable changes to this project are documented here.
This project follows [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added
- **`.axaml` is scanned.** It is Avalonia's own file extension, and this tool reads WPF only — so
  scanning it is not about auditing it, it is about **being able to see it**. Before, a real Avalonia
  project was `no .xaml files found` to this tool, and that sentence reads exactly like *you gave me
  the wrong path*. Now those files go down the path that already existed: found, named, not audited,
  and not trustworthy if that is all there is. Passing a single `.axaml` file as the target used to
  be rejected as `not a folder, project or XAML file`; it is now accepted and named.

  A WPF project has no `.axaml`, so its file list is byte-identical and its results cannot change.

- **`rules` / `--rules` now says which frameworks it reads**, in both languages, in the same place it
  says what it looks for: `WPF` under *reads*, and `WinUI/UWP, Avalonia, .NET MAUI, Xamarin.Forms`
  under *found, named, not audited*. The naming rules here were checked against real WPF windows, UI
  Automation, Axe-Windows and NVDA; **claiming a framework without checking it is worse than not
  supporting it**, so those files are named rather than guessed at.

  The section also records what WinUI would actually take: the same UI Automation, so the rules would
  port — but which control types get a name from their content differs by default `AutomationPeer`,
  and that has to be checked against WinUI before the support can be claimed.
- **`--rules` as an alias for the `rules` subcommand.** Byte-identical output; `--lang` works on both,
  and the usage message now names whichever one you typed instead of always saying `rules`.

  The other three tools in the set can only take this as a flag — a bare `rules` keyword would be
  ambiguous with a folder of that name, and for XamlContrast 1.x the command syntax is frozen. The
  subcommand came first here and is not going away, so this is an addition, not a rename.

- **The screen exporter records resource lookups.** `uiaoracle export-screen --lookups` writes the shared format's
  `resourceLookups` section. With this, every optional section of shared format 1 has a producer.

  Unlike the colour and text sections, this one has a state that fails a build: XamlKeys turns `NotFound` into a
  recorded violation. So the dangerous mistake is not missing a broken key but inventing one — a fabricated `NotFound`
  turns a green build red because *this sandbox* was missing a dictionary. `NotFound` is therefore written only when
  the resource environment can be shown to be complete: no dictionary this sandbox failed to load, no hoisted
  templates, and no source file in the project that touches resources from code (theme switching almost always does,
  and the sandbox does not run code-behind). Otherwise every lookup on that screen is `Unknown`, and the exporter says
  why rather than going quiet.

  The positive control is in the fixtures, not in a comment: `fixtures/lookups` and `fixtures/lookups-code` hold the
  same XAML byte for byte and differ only by one `.cs` file calling `MergedDictionaries.Add`. The first reports
  `NotFound` for the dangling key; the second reports `Unknown` for it.

  Two things came out of running it rather than reasoning about it:

  - `Cleaner.LoadDictionary` walked straight past a `Source` it could not resolve, keeping no record, so "this key is
    missing" could not be told apart from "we never loaded the dictionary that defines it".
  - Recording only the element's own attributes gave Cornea 61 controls and zero lookups — real apps put their
    brushes in styles. Including the style chain's setters and the custom template brings QuillNest to 1009.

  *簡單說：查找那一段補上了，四個入口全部有產出端；會擋版的 NotFound 只在證明得了環境完整時才寫。*

- **The screen exporter measures text.** `uiaoracle export-screen --text` writes the shared format's `text` section,
  which until now had no producer at all: XamlFit's reading half (`xamlfit screen`) had never read a real recording.
  Fed the new fixture, it answers `text-clipped` for text that was really cut, `text-overflows` for text wider than its
  box that was not cut, `unverified-fit` for a font it cannot cross-check, and `no-text-section` for the controls this
  exporter will not describe.

  Four findings from building it, each one a thing the obvious implementation gets wrong:

  - The `Cleaner` dropped every `*FontFamily` attribute — correct while accessible names were all this exporter wrote,
    wrong the moment widths matter. The fixture declares `Segoe UI`, `Consolas` and `NoSuchFontFamily`; all three
    loaded as this machine's system default. A family list is now carried through, and a declaration that cannot be
    (a path, a `pack://` uri) marks the whole screen unmeasurable rather than quietly becoming another font.
  - "Clipped" is read off the glyphs drawn, not inferred from the widths: this WPF has no `IsTextTrimmed`, and
    "wider than its box" is a different claim that the consumer has to make separately.
  - Available width is the intersection of every ancestor's box. The element's own width and the layout slot each
    get a different row of the fixture wrong.
  - `resolvedFontRuns` has to partition the string, so it is read from a second render with trimming off — a trimmed
    render draws an ellipsis, which is not a character of the string. The exporter's own schema check caught this.

  *簡單說：匯出端現在會量文字寬度，XamlFit 的畫面入口第一次有真資料可以讀。*

- The package page and SARIF link to https://cornhsu.com/xaml-audit/xamla11y.
- All seven shared samples from XamlAudit are now vendored and checked for drift, and a test asserts this
  tool's verdict for each of its three rules against `expectations.json`'s own columns. `pass.json`,
  `violation.json` and `missing.json` were missing before, which is to say the three samples that carry a
  real pass, a real violation and a real "not measured" for `recorded-missing-name` were the ones not being
  run. The table's answers match this tool on all seven; when upstream changes the table or a sample, the
  test goes red instead of the gap sitting there quietly.
- Add `xamla11y recording` for existing accessibility trees and keyboard traces. XamlA11y now has eighteen kinds of finding across the two entries.
  The three recording rules warn by default. Failed or incomplete capture returns exit 3 and cannot prune a baseline.

- `recording` accepts screen data from a producer that only measured part of a screen. A control without an accessibility
  or focus section is out of scope rather than a capture failure; a screen with no accessibility measurement at all is
  reported once and still returns exit 3, because nothing was judged.
- `scripts/verify-shared-format.sh` checks in CI that the vendored copies of XamlAudit's screen format are byte-identical
  to the upstream originals.
- The screen exporter no longer writes an empty `resourceLookups` for a control. An empty array claims the producer
  looked at that control's resource lookups and this run reached none; neither exporter observes lookups at all, so the
  section is now absent, which is what shared format 1.9 means by it. The committed demo recordings lost that field with
  nothing else changed, and a test holds them to it.

### Changed
- The untrustworthy reason for an empty scan now names both extensions (`no .xaml or .axaml files
  found`). Saying only `.xaml` left an Avalonia user unable to tell *the tool did not look* from
  *the tool looked and there is nothing there* — two situations with completely different next steps.

### Upgrading

- Use a separate baseline for each entry. A recording also needs an independently supplied expected capture fingerprint.

## [0.1.0] - 2026-11-25

First version.

- `xamla11y audit <root>`: fifteen kinds of finding in four groups — names of controls, inputs and lists (WCAG 4.1.2,
  1.1.1, 1.3.1, 2.5.3), items read as their type name and silent tab stops (4.1.2), controls that sound alike (2.4.6), names that differ from the visible text (2.5.3),
  visible focus (2.4.7), mouse-only elements (2.1.1), tab order (2.1.1), target size (2.5.8).
- Every finding names its WCAG 2.2 criteria with their level; `docs/standards.md` says why, when it is not a violation, how
  EN 301 549, Section 508 and Taiwan's rules differ, and what a person still has to check. `--standard` and `--level` choose
  WCAG 2.2, 2.1 or 2.0, EN 301 549 V3.2.1 or V4.1.1, or Section 508; HTML, JSON and SARIF carry the clause numbers.
- `--html`: one self-contained page with why, how to fix, what NVDA says (only where it was run), the clauses and the checks a
  person has to do. `docs/fixes.md`: before and after for
  every finding, linked from SARIF and HTML. `--lang zh-Hant` for the console, Markdown and HTML reports.
- Names follow what WPF does, measured with a UI Automation client on .NET Framework 4.8 and .NET 8–11 and
  checked against Axe-Windows and against what NVDA says: `Label.Target` gives no name, a ToolTip gives no name, text inside a panel
  gives no name, template text gives no name, `MaterialDesignThemes` 5.3's `HintAssist.Hint` does.
- Focus under MahApps.Metro 2.4, MaterialDesignThemes 5.3, HandyControl 3.5 and WPF-UI 4.3 was measured in
  real windows; other themes and versions are unknown unless `themeShowsFocus` vouches for them.
- Subclasses are followed through the project's own C# (`class ExtendedButton : Button`); `treatAs` declares the rest.
- `xamla11y fix`: connects the label, text or ToolTip that is already there, checks every change in memory first, writes only with `--write`.
  `xamla11y walk`: the Tab stops of one file in order, with the name and what NVDA reads, compared with real WPF windows and with NVDA.
- A `.csproj`, `.sln` or single `.xaml` in place of the folder; `--only`. `--prune-baseline` drops what is fixed and accepts nothing new.
- The reports say what was accepted with `xamla11y-ignore` and why, which of those comments are no longer needed, and how many controls are built in C# (not checked).
- JSON, SARIF, Markdown, MSBuild output, baseline without line numbers, resolution gate (exit 3), and a
  GitHub Action with the same inputs as XamlContrast, XamlKeys and XamlFit.
