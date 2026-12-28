# <img src="https://raw.githubusercontent.com/HSU-YU-MING/cornhsu-xamla11y/main/icon.png" width="28" alt=""/> XamlA11y

**Static accessibility audit for WPF, WinUI/UWP, Avalonia and .NET MAUI XAML. Finds controls a screen reader cannot name and things a keyboard cannot reach — without launching the app — and fails CI on new ones.**

[![NuGet](https://img.shields.io/nuget/v/Cornhsu.XamlA11y)](https://www.nuget.org/packages/Cornhsu.XamlA11y)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/HSU-YU-MING/cornhsu-xamla11y/blob/main/LICENSE)

[繁體中文](https://github.com/HSU-YU-MING/cornhsu-xamla11y/blob/main/README.zh-Hant.md)

```bash
dotnet tool install -g Cornhsu.XamlA11y

xamla11y audit ./src                                    # look at what is there
xamla11y audit ./src --write-baseline a11y-baseline.json   # accept today's findings
xamla11y audit ./src --baseline a11y-baseline.json         # from now on, fail only on new ones

xamla11y fix ./src                                      # what it can name for you (--write does it)
xamla11y walk ./src/Views/Main.xaml                     # where Tab stops, in order, and what is read there
```

> Requires the **.NET 10 runtime**. Reads XML, not WPF: it runs on Linux, Windows and macOS.
> The tool is **0.x**: pin the version, a release can change which findings you get.
>
> **WPF, and the groups that were measured on WinUI/UWP, on Avalonia and on .NET MAUI (Windows only).** Xamarin.Forms files are recognised and reported as *not checked*.

**On an existing project, the second line comes before CI.** Most WPF projects have never named a single input, so the
first run can list dozens of findings. A gate that is red from day one gets switched off; the baseline
lets you stop the number from growing and pay it down when you touch each view.

---

## What it finds

### Not read out

| Finding | WCAG 2.2 (level) | Default | |
|---|---|---|---|
| `missing-name` | 4.1.2 (A), 1.1.1 (A) | fail | A button, check box, tab, menu item… that has no name for a screen reader to say. **A ToolTip is not a name** — WPF exposes it as the help text. |
| `text-not-in-name` | 4.1.2 (A), 2.5.3 (A) | fail | It *shows* text, but the text is inside a `StackPanel`, `Border` or `AccessText`. WPF only takes the name from a string, a `TextBlock` or a `ContentControl`. A tab or list item is read as its type name, a hyperlink as nothing. |
| `meaningless-name` | 4.1.2 (A), 1.1.1 (A) | fail | The name is an icon-font character, white space, `System.Windows.Controls.TabItem`, or geometry path data. |
| `input-no-name` | 4.1.2 (A), 1.3.1 (A) | fail | A `TextBox`, `PasswordBox`, `RichTextBox`, `ComboBox`, `Slider` or `DatePicker` nothing names. **`<Label Target=…>` does not name it** — see below. |
| `list-no-name` | 4.1.2 (A), 1.3.1 (A) | warn | A `ListBox`, `ListView`, `TreeView` or `DataGrid` nothing names. The `GroupBox` around it does not. |
| `widget-no-name` | 4.1.2 (A) | warn | The same for a `ProgressBar` or a `Calendar` (a `Menu` or `ToolBar`: info). |
| `item-type-name` | 4.1.2 (A) | warn | Items made from data are read as `MyApp.Models.Note`: the class has no `ToString()` and no container style sets the name. **`DisplayMemberPath` does not name them.** |
| `silent-tab-stop` | 4.1.2 (A) | warn | Tab stops there and a screen reader says nothing: a `ContentControl` without `Focusable="False"`, or your own control without an AutomationPeer. |
| `name-differs` | 2.5.3 (A) | warn | It shows "Save" and is named "Store the document". People who use speech say what they see. |
| `recorded-missing-name` | 4.1.2 (A) | warn | Recording entry. A successful accessibility tree read returned an empty name for this interactive node. |
| `symbol-name` | 1.1.1 (A) | info | Named only `×`, `…` or an emoji. |
| `same-name` | 2.4.6 (AA) | info | Controls side by side with the same name that do different things. |

### Out of reach of the keyboard

| Finding | WCAG 2.2 (level) | Default | |
|---|---|---|---|
| `mouse-only` | 2.1.1 (A) | fail | A `Border`, `Image`, `TextBlock`… with a click handler (in the XAML, or added in its code-behind) and no keyboard way in. |
| `not-in-tab-order` | 2.1.1 (A) | warn | `IsTabStop="False"` or `Focusable="False"` on a control with no access key, `IsDefault`/`IsCancel` or other visible way in. |
| `task-node-unreachable` | 2.1.1 (A) | warn | Recording entry. The complete keyboard sequence never focused a node required by the task. |
| `dialog-focus-not-restored` | 2.4.3 (A) | warn | Recording entry. Focus was observed before and after closing, and it did not return to the control that opened the dialog. |

### Focus not visible

| Finding | WCAG 2.2 (level) | Default | |
|---|---|---|---|
| `focus-not-visible` | 2.4.7 (AA) | fail | `FocusVisualStyle` removed, and neither the template nor any style draws focus instead. Reported once, at the setter. |

### Too small

| Finding | WCAG 2.2 (level) | Default | |
|---|---|---|---|
| `small-target` | 2.5.8 (AA) | warn | A size *you set* under 24 DIP, too close to its neighbour for the spacing exception. |

`xamla11y rules` (or `xamla11y --rules`, to match the other three tools) prints the same list with the fix for each; before and after for every one: [docs/fixes.md](https://github.com/HSU-YU-MING/cornhsu-xamla11y/blob/main/docs/fixes.md).

The three recording rules bring the total to 18 and also cover dialog focus order. Run `xamla11y recording <screen.json> <expected-fingerprint.json> <expectations.json>` on an existing recording. The three rules warn by default. Capture failures return exit 3. [Format, usage and examples](https://github.com/HSU-YU-MING/cornhsu-xamla11y/blob/main/docs/recordings.md)

The standard is **WCAG 2.2, levels A and AA**: nine of its 55 criteria across both entries, eight in static XAML alone, read for desktop software as
[WCAG2ICT](https://www.w3.org/TR/wcag2ict-22/) says. Why each finding is that criterion, when it is not a violation, how
EN 301 549, Section 508 and Taiwan's rules differ, and what a person still has to check:
[docs/standards.md](https://github.com/HSU-YU-MING/cornhsu-xamla11y/blob/main/docs/standards.md). `--standard` and `--level` choose another one (WCAG 2.1 or 2.0, EN 301 549, Section 508); the
HTML, JSON and SARIF reports also carry the clause numbers of EN 301 549 and Section 508.

This is **not** a claim of WCAG, EN 301 549 or European Accessibility Act conformance. A static tool
sees part of what those ask for, and only part of that is decided by XAML.

## `Label.Target` does not label anything

This is the most common surprise, so it gets its own heading. In WPF

```xml
<Label Content="_Name" Target="{Binding ElementName=NameBox}"/>
<TextBox x:Name="NameBox"/>
```

gives the access key a target and **gives the TextBox no accessible name**. Measured with a UI Automation
client on .NET Framework 4.8 and .NET 8, 9, 10 and 11; Axe-Windows reports it too. Write this instead:

```xml
<Label x:Name="NameLabel" Content="_Name" Target="{Binding ElementName=NameBox}"/>
<TextBox x:Name="NameBox" AutomationProperties.LabeledBy="{Binding ElementName=NameLabel}"/>
```

Watermarks do not name a field either (MahApps.Metro 2.4, HandyControl 3.5, WPF-UI 4.3) — with one
exception: MaterialDesignThemes 5.3 turns `HintAssist.Hint` into the name, and the tool knows that.

## Example

`samples/demo` is broken on purpose:

```
xamla11y audit — 1 XAML file(s), WCAG 2.2 A + AA
  6 fail, 8 warn, 2 info
    not read out: 11 (missing-name 1, text-not-in-name 1, meaningless-name 1, input-no-name 1, list-no-name 1, widget-no-name 1, item-type-name 1, silent-tab-stop 1, name-differs 1, symbol-name 1, same-name 1)
    out of reach of the keyboard: 2 (mouse-only 1, not-in-tab-order 1)
    focus not visible: 1 (focus-not-visible 1)
    too small: 2 (small-target 2)
  resolution 94.1%: 16 of 17 names, inputs, focus and mouse places could be judged
  all checks: 26 judged, 1 unknown, 1 left out
  accepted with xamla11y-ignore: 1

  fail focus-not-visible  MainWindow.xaml:11
       The style 'FlatButton' removes FocusVisualStyle and nothing else shows keyboard focus: its template has no focus trigger and no Focused state
  fail missing-name       MainWindow.xaml:26   NVDA: button, Delete
       <Button> has no accessible name: its content is <Path>, which gives no text; its ToolTip is the help text, not the name
  fail text-not-in-name   MainWindow.xaml:31   NVDA: button
       <Button> shows "Save" but has no accessible name: the text is inside <StackPanel>; WPF only takes the name from a string, a TextBlock or a ContentControl
  fail meaningless-name   MainWindow.xaml:39
       <Button> has an unreadable accessible name (U+E74D): its name is an icon-font character from the private use area
  fail input-no-name      MainWindow.xaml:46   NVDA: edit
       <TextBox> has no accessible name; <Label Target> at line 45 does not give it one (use AutomationProperties.LabeledBy)
  fail mouse-only         MainWindow.xaml:49
       <Border> reacts to MouseLeftButtonUp (OnOpen) but the keyboard cannot reach it
  … then warn, info, what it could not judge and the checks a person has to do
```

## Fixing what already has a name

```bash
xamla11y fix ./src            # shows the changes, writes nothing
xamla11y fix ./src --write    # makes them: commit first, then read the diff
```

It connects what is already there: the `Label` that points at the field (`LabeledBy`), the one text the button shows, its short
`ToolTip`. Only attributes are added; formatting, encoding and line ends stay. Every change is audited again in memory first, and one that does not
help, or causes something else, is dropped. What it is not sure of it leaves alone: a text that code or a trigger changes, two texts, a sentence, a shortcut.
`--guess` also takes the text in front of a field and bound texts: read the diff.
`fix` changes **WPF files only**; on WinUI, Avalonia and .NET MAUI files it makes no change, and those findings stay in
"left for a person". When it reads no XAML at all, or none it can parse, it exits 3 with the same reason `audit` gives.

## Walking a window

`xamla11y walk Views/Main.xaml` lists where Tab stops, in order: the line, the name, what NVDA reads, what is wrong there, and
where Tab goes in and does not come out. The order was compared with real WPF windows, case by case. What templates, code and data add
is not in it; what depends on them is marked `?`. `walk` reads **WPF files only**: a WinUI, Avalonia or .NET MAUI file gives
exit 2 (`not WPF`).

## Which frameworks it reads

```bash
xamla11y --rules      # the frameworks section is in here, next to what it looks for
```

| | |
|---|---|
| **reads** | WPF |
| **reads, the groups measured on WinUI** | WinUI/UWP |
| **reads, the groups measured on Avalonia** | Avalonia |
| **reads, every group, measured on .NET MAUI (Windows only)** | .NET MAUI |
| **found, named, not audited** | Xamarin.Forms |

Both `.xaml` and `.axaml` are scanned. `.axaml` is Avalonia's own extension. A tool that never
looks at `.axaml` tells an Avalonia project `no .xaml files found`, which reads exactly like *you
gave me the wrong path*. Pointing it at a single `.axaml` file works too, and gets the same answer.

The naming rules here were checked against real WPF windows, UI Automation, Axe-Windows and NVDA.
**Claiming a framework without checking it is worse than not supporting it**, so a framework that
has not been checked is named rather than guessed at; only what was measured gets judged.

WinUI naming really was measured against WinUI, not ported from WPF. *Which control types get a
name from their content* differs by default `AutomationPeer` — WinUI does not flatten nested
content into one string and WPF does, so the icon-plus-label button inside a `StackPanel` that is
everywhere in real WinUI apps genuinely has no accessible name. That took a real WinUI window with
its UI Automation tree read from outside, frozen in `prototype/WinUiOracle/facts/winui-names.txt`
(`xamla11y --rules` prints how many probes, and which groups run — both counted, not typed).

**On WinUI files the name groups, target size, the three keyboard groups and visible focus run.** Each needed its
own measurement, because the answers differ from WPF:

- **Target size**: WinUI's default styles raise some controls to a minimum size and WPF's do not —
  a `<CheckBox Width="20"/>` really is 20 wide in WPF, and lays out at **120** wide in WinUI.
- **Keyboard** (mouse-only, tab order, silent tab stops): real Tab, Enter and Space key presses in
  that window. A `UserControl` is **not** a tab stop by default in WinUI, and an
  `AutomationProperties.Name` **does** put a `ContentControl` into the UI Automation tree — both
  the opposite of WPF. A `ContentControl` that only hosts other controls still takes a tab stop of
  its own, before them, and a screen reader says nothing there.
- **Visible focus**: the window took a picture of each control's cell before and after keyboard
  focus moved in. WinUI draws its focus ring *outside* the control, so replacing a control's
  template does **not** remove it (in WPF the focus visual goes with the style). What does remove
  it is `UseSystemFocusVisuals="False"` or an outer ring (`FocusVisualPrimaryBrush`) that is
  transparent or 0 thick — except on `TextBox`, `PasswordBox` and `ComboBox`, which still show
  focus by themselves.

Every rule group now runs on WinUI files, and they count toward the share of the project this tool
analyses, the same as WPF files. A project whose judged share is below `--min-coverage` (default 60%)
still gives exit 3, with that as the reason.

**Every rule group runs on Avalonia files too**, measured on Avalonia itself: a headless Avalonia 12 with
FluentTheme, asking each control's `AutomationPeer` for its name and where Tab stops. Avalonia
flattens nested content into one string the way WPF does, but an `Expander`'s focus stops on its
header button (a name on the `Expander` itself does not reach it), a `TreeViewItem`'s `Header` is
not its name, a `MenuItem` only takes a string `Header`, and `Label.Target`, `Watermark` and
`ToolTip.Tip` give no name. Target size has its own measurement, because FluentTheme raises some controls and
not others — and not the same ones as WinUI: a `<CheckBox Height="20"/>` lays out 32 high, a `TextBox` at
least 64×32, while a `RadioButton` written 20 wide stays 20 (on WinUI it becomes 120). Visible text and same names
read the text Avalonia really draws: `Content="_Save"` is drawn as *Save* while the accessible name keeps the
underscore (a `RepeatButton` draws it as written), and real Tab presses decide which controls can be reached.
The keyboard groups come from real Tab, Enter and Space presses too, and two answers differ from WPF: a
`ContentControl` or `UserControl` is **not** a Tab stop until it says `Focusable="True"`, and a focusable
`Border` or `ContentControl` stays out of the automation tree **even with an `AutomationProperties.Name`**
(`AutomationProperties.AccessibilityView="Control"` puts it back). `IsTabStop="False"` does not take a
`NumericUpDown` or `ListBox` out of the Tab order — its text box or items still stop — so those are not reported. What was measured is the `AutomationPeer` layer; how Avalonia hands it to
UIA, AT-SPI or NSAccessibility was not. Names, sizes and mouse-only controls are only judged under an `App.axaml` that applies
`FluentTheme`, `SimpleTheme`, `SemiTheme`, `FluentAvaloniaTheme` or `SukiTheme` — another theme, or no `App.axaml` above the file (a control library), is reported as
*not judged*, not guessed. Every probe was measured again under `SimpleTheme`: names, the keyboard and drawn text came out
the same, but sizes and focus did not — `SimpleTheme` gives a `CheckBox`, `ComboBox` or `TextBox` no minimum size (only a
`Slider` grows to 40 wide and a `SplitButton` to 24 high), draws focus as a thin dashed line, and a `ComboBox` with
`FocusAdorner="{x:Null}"` shows no focus at all, so those two groups use their own tables. `SemiTheme` (Semi.Avalonia
12.0.1, 12.1.0.1 and 12.2.0 measured the same) differs in more places, each with its own table: a `TabItem`'s `Header` is
not its name (its text `Content` is, even next to a `Header`), a `SplitButton` never takes focus itself (Tab stops on its inner buttons, so `IsTabStop="False"` does not
take it out of the Tab order and a name written on it is not judged), a `RepeatButton`'s access key works, and buttons
and input boxes grow to 32 high while a `CheckBox` and a `TextBox`'s width do not grow at all. `FluentAvaloniaTheme` (FluentAvaloniaUI 3.1.0) and `SukiTheme`
(SukiUI 7.0.1, the same on top of `FluentTheme`) were measured too, each with its own tables for sizes, the keyboard,
focus and drawn text; under `SukiTheme` a `TabItem` is named by its `Content`, as under `SemiTheme`. Semi's companion
themes (`UrsaSemiTheme`, `AvaloniaEditSemiTheme`, the DataGrid and ColorPicker includes) and `DialogHostStyles`
measured the same when stacked; `UrsaSemiTheme` restyles controls inside its `ToolBar` and `ButtonGroup`, and those are not judged. Visible focus compares the pixels before and after focus arrives:
`FocusAdorner="{x:Null}"` leaves a `Button`, `CheckBox` or `Slider` with no visible focus, while a `TextBox`,
`ComboBox`, `NumericUpDown` or `ListBox` still recolours its own border, and `FocusAdorner` is not
inherited from a container. Avalonia files under one of those five themes count toward the share of the project this
tool analyses, the same as WPF and WinUI files; files under another theme, or with no `App.axaml` above them,
do not, so a project whose `App.axaml` applies another theme or pulls in styles from outside the scanned files still gives exit 3. A project whose judged share is
below `--min-coverage` (default 60%) still gives exit 3, with that as the reason.

.NET MAUI naming was measured **on Windows only**: MAUI controls hosted in a WinUI 3 window, the UI Automation
tree read from outside. `SemanticProperties.Description` wins over everything (an empty one counts as unset);
the old `AutomationProperties.Name` and `LabeledBy` do nothing there, `ToolTipProperties.Text` is not a name and
`SemanticProperties.Hint` is only help text. An `Entry` or `Editor` takes its `Placeholder`, a `Picker` its `Title`,
a `RadioButton` a string or a single `Label` as content; a `CheckBox`, `Switch`, `Slider`, `ImageButton` or
`DatePicker` has only its `Description`. Every item of a `CollectionView` or `CarouselView` with an `ItemTemplate`
reads as the type name `Microsoft.Maui.Controls.Platform.ItemTemplateContext` unless the template's root has a
`Description`. A `ToolbarItem` or a menu item (`MenuFlyoutItem`, `MenuBarItem`) is named only by its `Text` —
`Description` does nothing on them. In a `TableView` every cell reads its own type name (`Microsoft.Maui.Controls.TextCell`, …)
whatever it sets, and a `SwipeItem` never reaches the UI Automation tree.
The other seven groups were measured the same way (`prototype/MauiOracle/facts/maui-measure.txt`). An explicit
`WidthRequest`/`HeightRequest` is what gets laid out, except that the theme stretches a `CheckBox` to 120×32, a
`RadioButton` to 120 wide and an `Entry` or `Editor` to 64×32 — unless the page sets `MinimumWidthRequest`/`MinimumHeightRequest`;
a `StackLayout`'s `Spacing` is 0 unless set, and margins add up. A `Label`, `Image`, `Border`, `Grid` or any other
layout with a `TapGestureRecognizer` or `PointerGestureRecognizer` is never a Tab stop: the keyboard cannot reach
it. .NET MAUI 10 has no `IsTabStop`, `TabIndex` or switch that turns the focus visual off, so those groups find
almost nothing to check. A `Button` whose `Description` differs from the `Text` it draws is `name-differs`.
Every group runs on MAUI files, but they were measured on Windows only, so MAUI files count toward the share of the
project this tool analyses only when the project file above them targets Windows (a `-windows` target framework, as
the MAUI template writes it): a MAUI project that targets only Android and iOS still gives exit 3.
On Android (TalkBack), iOS and Mac Catalyst (VoiceOver) MAUI uses other handlers, which this machine cannot measure —
every MAUI finding says *on Windows*.

## How far to trust it

- **Every rule was compared with the real thing.** Some 21,000 answers, against real WPF windows, a UI Automation client, pixels,
  Axe-Windows and NVDA: no contradictions. The recorded answers ship with the tests, so CI checks them on every change.
- **It says how much it could see.** *Resolution* is the share of elements it could judge, of those that should get an answer. Below `--min-coverage`
  (60) the run exits 3, *not trustworthy*, rather than 0. Of 55 public projects and 3 apps, 41 are above 85% without
  any configuration; controls of a library nobody has told it about stay unknown until you declare them with
  [`treatAs`](https://github.com/HSU-YU-MING/cornhsu-xamla11y/blob/main/docs/config-schema.md).
- **"NVDA says" is only written for what was run.** Narrator was run only on the Avalonia probes; the reports have no "Narrator says" line (only the Avalonia Expander message mentions what it speaks); JAWS was not run.

The numbers, project by project: [docs/verification.md](https://github.com/HSU-YU-MING/cornhsu-xamla11y/blob/main/docs/verification.md).

**What it cannot see**

- Controls built in C#, and handlers added to them: they are counted and reported, not checked. It reads a XAML file's *own* code-behind, only to notice that
  it sets a control's name or content (the control is then unknown, not missing), opens something hidden, or adds a click to a named element.
- Implicit styles that reach into a `UserControl` from the resources of the window that hosts it.
- Names from data. Of items generated from `ItemsSource` it sees whether anything names them, not what the name is.
- Reading order, live regions, high contrast, whether a name is a *good* name, whether an image is decorative.
- An `ItemsControl` without a name (Axe-Windows reports it; it is mostly layout). Commercial control libraries (Telerik, DevExpress,
  Syncfusion…): nothing of theirs was measured, so they are unknown.
- Target size where the size or the neighbours are decided at run time: not judged.

## Options

| | |
|---|---|
| `--html <file>` | one page for people, without scripts or external files: what, why, how to fix, what NVDA says, the clause numbers, and the checks a person has to do |
| `--json`, `--sarif`, `--md <file>` | full report, code scanning, Markdown for a PR comment |
| `--standard <id>`, `--level A\|AA` | `wcag22` (default), `wcag21`, `wcag20`, `en301549` (V3.2.1), `en301549-v4`, `section508` — [what changes](https://github.com/HSU-YU-MING/cornhsu-xamla11y/blob/main/docs/standards.md#choosing-one) |
| `--lang en\|zh-Hant` | language of the console, Markdown and HTML reports. JSON, SARIF, MSBuild and messages about a wrong option stay English |
| `--title <text>` | heading of the HTML report; the default is the name of the folder |
| `--only <file\|folder>` | report only these; a `.xaml` in place of the folder does the same. Styles and resources are still read from the whole project |
| `--msbuild` | MSBuild diagnostics for the Visual Studio error list: `XA0001` gated, `XA0002` not gated, `XA0003` not trustworthy |
| `--baseline`, `--write-baseline <file>` | only fail on new findings. Keys contain no line numbers. `--baseline` reads at most 1 MiB (about 5,000 findings) |
| `--prune-baseline` | drop what is no longer found from the baseline. Writing it again would also accept what is new |
| `--fail-on fail\|warn` | lowest severity that fails the run |
| `--min-coverage <0-100>` | exit 3 below this resolution |
| `--config <file>` | default `xamla11y.config.json` in the root — [schema](https://github.com/HSU-YU-MING/cornhsu-xamla11y/blob/main/docs/config-schema.md) |
| `--exclude <text>` | skip paths that contain this |

`--config` and `--baseline` are not read through a symbolic link or junction that sits inside the folder being checked, the current folder or the git checkout (exit 2, naming the link): there a pull request could swap the file for a link. A link outside all three is followed. The config file in the root is never read through a link.

Exit codes: **0** pass · **1** findings at or above `--fail-on` · **2** usage, config or input error ·
**3** result not trustworthy.

To accept one element, put a comment with a reason right before it. The reason is in the reports. Other comments may sit in
between; another element or text may not. Without a reason, in front of text or a commented-out element, or with no
element after it at all, it does nothing and the run says so; so does one with nothing left to accept:

```xml
<!-- xamla11y-ignore: the whole row is the control, this check box only mirrors it -->
<CheckBox IsChecked="{Binding IsSelected}"/>
```

## GitHub Action

```yaml
permissions:
  contents: read
  pull-requests: write     # for the PR comment
  # security-events: write # for sarif: true

steps:
  - uses: actions/checkout@v7
  - uses: HSU-YU-MING/cornhsu-xamla11y@v0.10.0
    with:
      root: src
      version: 0.10.0
      baseline: a11y-baseline.json
```

Findings are annotated on their lines (GitHub shows the first ten or so per step; the report has all of them), the Markdown report becomes one PR comment that is updated in
place, the JSON, Markdown and HTML reports are uploaded as an artifact, and the job fails last, after all of that is out.

| Input | Default | |
|---|---|---|
| `root` | `.` | folder to scan |
| `working-directory` | `.` | `root`, `config` and `baseline` are relative to it; not entered through a symbolic link or junction inside the checkout, and checked before the step enters it (exit 2) |
| `version` | the tool released with this action version | tool version to install; a newer tool can change the verdict, so the default does not follow NuGet |
| `config` | file in root | `xamla11y.config.json`; not read through a symbolic link inside the checkout (exit 2) |
| `baseline` | | committed baseline file; not read through a symbolic link inside the checkout (exit 2) |
| `fail-on` | `fail` | `fail` or `warn` |
| `min-coverage` | config, else `60` | |
| `comment` | `true` | post the report on the PR |
| `upload-report` | `true` | upload JSON, Markdown and HTML as an artifact |
| `sarif` | `false` | upload to code scanning |
| `artifact-name` | `xamla11y-report` | also keys the PR comment |

## With XamlContrast, XamlKeys and XamlFit

| | asks |
|---|---|
| [XamlContrast](https://github.com/HSU-YU-MING/cornhsu-xamlcontrast) | can you see it? (colour contrast) |
| [XamlKeys](https://github.com/HSU-YU-MING/cornhsu-xamlkeys) | can it be found? (resource keys) |
| [XamlFit](https://github.com/HSU-YU-MING/cornhsu-xamlfit) | does it fit? (text width) |
| **XamlA11y** | can you reach it, and can it be read out? |

Same exit codes; the action inputs they share (`root`, `working-directory`, `version`, `baseline`, `fail-on`,
`min-coverage`, `comment`, `upload-report`, `sarif`, `artifact-name`) mean the same thing in all four. They are not
identical sets: XamlContrast has no `config` input (it reads the file inside `root`) and adds `strict-palette` and
`share-stats`; XamlFit adds `resx`, `pseudo`, `metrics` and `export-fonts`. Report files, artifacts, PR comments and
SARIF tools are separate, so the four can run in one job: [docs/four-tools.md](https://github.com/HSU-YU-MING/cornhsu-xamla11y/blob/main/docs/four-tools.md), or in
one step: [cornhsu-xaml-audit](https://github.com/HSU-YU-MING/cornhsu-xaml-audit). A missing `{StaticResource}` behind an
`AutomationProperties.Name` is XamlKeys' finding; XamlA11y treats the name as present.

## Compared with

- **Accessibility Insights for Windows, Visual Studio's Accessibility Checker** — both run Axe-Windows on a
  *running* app, so they see what static analysis cannot (data, code, real sizes) and only the screens
  somebody opened. Use both.
- **[Bennewitz.Ninja.XamlQuality](https://github.com/JanusMael/Bennewitz.Ninja.Inspections)** — rules you
  call from a test project, mainly for Avalonia. It asks for an explicit `AutomationProperties.Name` on
  every interactive control; XamlA11y follows how WPF computes names, so a button with text is fine as it is.

## License

MIT. See [THIRD-PARTY-NOTICES.md](https://github.com/HSU-YU-MING/cornhsu-xamla11y/blob/main/THIRD-PARTY-NOTICES.md).
