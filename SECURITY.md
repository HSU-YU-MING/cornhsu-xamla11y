# Security

XamlA11y **reads** `.xaml` files, class declarations in `.cs` files, each XAML file's own code-behind, project files
(for package versions) and `xamla11y.config.json`, and writes the reports you name. It loads no assemblies, instantiates
no XAML and runs nothing from the project it scans. **It makes no network requests.** It creates no directories.

What is left is that it parses input it does not trust: people run it in CI, on pull requests from strangers.

| | |
|---|---|
| External entities, entity expansion | DTDs are refused; such a file is a parse error |
| Deep nesting, cyclic styles, cyclic resources, cyclic `LabeledBy` | depth limits; a file nested more than 512 levels is a parse error |
| Symlinks and junctions | inside the scanned folder: not followed, neither directories nor single files (the scanned root itself, `xamla11y.config.json` in it, project files, `.git`). Paths you name: `--config` and `--baseline` (the Action's `config` and `baseline`) stop the run with exit 2 when the file, or a folder on the way to it, is a link inside the scanned folder, the current folder or the git checkout; a link outside all three is followed. The Action's `working-directory` stops the run with exit 2 when it goes through a link inside the checkout, and the Action checks this before it enters the folder. Outputs (reports, `--write-baseline`, `fix --write`, the pruned baseline, `recording --json`) are not written into a folder reached through a link below the current folder, and a link at the output path itself is replaced, not written through |
| Input size | `xamla11y.config.json` and an `audit --baseline` are read up to 1 MiB, recording inputs up to 8 MiB; larger is exit 2 |
| Text from XAML in a CI log | control characters, Unicode line separators and bidirectional overrides are escaped; `##vso[` and `##[` are defused. In the action the output is also inside `::stop-commands::` |
| Text from XAML in a PR comment | always inside a code span, so links, images, mentions and HTML stay text. The comment is cut at whole lines |
| Regular expressions over repository text | fixed patterns with a time limit where they read code; names taken from XAML are escaped before use |
| Action inputs | reach the shell only through environment variables and are validated before anything is installed |

`xamla11y.config.json` and the baseline are **part of the pull request** when they live in the repository: they can turn the
gate off. Review changes to them like changes to the workflow, or pass `--config` from somewhere the author cannot reach.

## Network paths: what is refused and what is not

**Refused:** nothing, because nothing needs it. `xamla11y.config.json` names no files, so nothing in the scanned branch can point the tool at another machine.
If a future config field names a file, it gets the same check the other three tools have (a value that
starts with two slashes or backslashes, or a slash and `?`, is exit 2).

**Not refused:** a path you give on the command line or as an Action input — the folder to scan,
`--config`, `--baseline`, `--screen`, `--expect-fingerprint`, `--expectations`, and the report outputs
(`--json`, `--sarif`, `--md`, `--html`, `--write-baseline`). Those come from whoever runs the tool, not from the branch being scanned: a pull request that
can change them can already change the workflow itself. Scanning a project on a network share is a
normal thing to do, so refusing them would only get in the way. "It makes no network requests" above means requests of its own: a network path you hand it is read like any other path, and on Windows that read is a connection to that host. If your workflow builds one of these
paths from something an outside contributor controls (a branch name, a pull request title), check it
there.

Report a vulnerability through GitHub's private vulnerability reporting on this repository.
