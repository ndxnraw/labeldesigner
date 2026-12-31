# Testing — Pre-release

From the checkout root:

```powershell
.\scripts\test.cmd
```

This rebuilds ZXing, shared Core and the app, compiles and runs all 32 registered suites. Each must exit
successfully and produce `passed.txt`. Failures return a nonzero status. Test binaries
go to `build/sdk-bin/RegressionTests/`. Timestamped reports, screenshots and exports go to
`build/sdk-test-results/net10.0-windows10.0.17763.0/`.

`tests/regression/` covers UI, rotation, GS1, symbols, startup preferences, rendering
and compatibility. `tests/integration/` covers import and output formats.
`BatchImportTests` checks physical CSV line numbers across quoted line breaks,
multiple findings for one record, opt-in duplicates and migration of existing
mappings. `BackgroundBatchTests` opens the issues list, navigates to the
corresponding partial preview and verifies that excluding the erroneous
record enables printing the valid selection.
Batch preset tests reorder columns containing valid codes, check duplicate
and missing headers, preserve quantity and uniqueness mappings, round-trip
saved presets and verify that deleting an element remaps surviving bindings.
The batch dialog test saves multiple presets, checks actual sample values and
verifies positional confirmation, cancellation and invalidation.
`BackgroundBatchTests` also exercises file drop, keyboard column search,
inline examples with leading zeros, physical CSV lines, preview resizing,
error, warning and selection filters and the scope of the header checkbox.
It verifies that preparing a batch preserves canvas multi-selection, mapping
edits survive undo, redo and saving, and preparing the same mapping again
leaves the saved template unchanged.
It captures the three steps at 1024 × 640 and the minimum 760 × 540 and checks
layouts with fonts scaled to 100%, 150% and 200%. `BatchImportTests` checks
the routed preview on an XLSX sheet with gaps before the first record.

To measure the batch UI separately, run the following in PowerShell.

```powershell
try {
    $env:LABELDESIGNER_BATCH_TIMING = '1'
    .\scripts\test-sdk.ps1 -Suites BackgroundBatchTests
} finally {
    Remove-Item Env:LABELDESIGNER_BATCH_TIMING -ErrorAction SilentlyContinue
}
```

In this mode only the timing scenario runs. Read `BackgroundBatchTests/batch-timing.csv`
in the latest results directory. A ten-row warm-up precedes three runs per size
(100, 1,000 and 10,000 rows). Compare medians on the same machine. ImportMs includes
opening the generated CSV, mapping the code and text columns and refreshing the
mapping view. PrepareMs ends with the first refresh of the review grid and does
not wait for the background image. Toggle1000Ms measures 1,000 programmatic
checkbox changes with a final refresh. These are elapsed times, with no fixed
pass threshold for different hosts.

Batch comparison tests cover reordered headers and records, exact identifiers,
missing and duplicate keys, sparse sheets, conflicting columns, numeric
quantities and cancellation. `BackgroundBatchTests` compares a prepared CSV
with a reference CSV using a different delimiter and an XLSX workbook with
multiple sheets. It verifies old and new values, navigation to the current
physical CSV line and retention of the current batch and print selection.
The same suite exercises bulk and individual print selection from comparison,
live totals from current quantities, cancellation and output planning after
confirmation. It also verifies that erroneous rows and a selection over the
output limit prevent confirmation.
Saved-reference tests verify projection to mapped columns, project round trips,
mapping and identifier compatibility, preview, comparison, and confirmed or
declined replacement and removal. The ZPL round-trip test preserves preset
mapping while keeping reference values in the project.
The portable workspace tests verify ZIP inventory, offline transfer of a
template with a saved batch preset, multiple media profiles and calibration,
printer reassignment, default conflict handling, checkpoint backup, stale
preview detection and rollback when a later write fails.
Batch backup tests restore on an empty installation, compare closure CSV IDs,
repeat the import, exercise per-batch choices in the dialog and reject stale
previews. The mixed restore case locks a live result file and verifies rollback
of the template written before that failure.
Quick template printing tests cover selection persistence and remapping,
field errors, invariant layout, literal values and the real preview handoff
with exactly 20 labels. The tests leave the saved template unchanged.
Revision301Tests checks canvas placement with and without snapping, including
an Alt override while the pointer is stationary. It exercises rotated group
bounds at fit and scrolled zoom, edge measurements in project units, ruler
hit testing, undo and persistence of the canvas preferences.
It also checks horizontal and vertical gap matching, hidden neighbours, the
Shift axis constraint, Ctrl selection and copy previews, cancellation, single
undo on drop, locked groups, object toolbar navigation and the small-window
layout at 200% font size.

`UiPerf` writes `canvas-timings.csv` in its test results folder. The test
measures pointer hit testing and a drag frame including snapping, scene
translation and painting on a 960 × 680 canvas. Each measurement uses 24
warm-up iterations and 120 samples. It records median times and the 95th
percentile for drag frames in milliseconds. There is no physical display
refresh, printer or document load in the timed loop. The 100-element case
combines two 50-text vector scenes on the same panel for stress testing.
The project limits remain 50 text fields, 20 symbols and one primary barcode.
To compare earlier code, run the same `tests/regression/UiPerf.cs` against
both source trees on the same Windows computer with
`./scripts/test-sdk.ps1 -Suites UiPerf`. Compare runs on an idle system.

Local comparison with commit `81295aa` using the same measurement code.
Times are milliseconds per pointer message or per painted frame. The figures
describe this Windows machine and are not pass thresholds for hosted runners.

| Elements | Median hover before → after | Median drag and paint before → after | 95th percentile drag and paint before → after |
|---:|---:|---:|---:|
| 10 | 2.425 → 0.088 | 4.93 → 4.18 | 8.18 → 5.00 |
| 50 | 5.365 → 0.082 | 11.39 → 6.40 | 19.85 → 7.42 |
| 100 | 10.011 → 0.089 | 18.37 → 7.56 | 34.09 → 8.87 |

SymbolTests exercises native shape insertion and editing, thin rotated lines,
hollow and filled rectangles, and barcode quiet-zone and overlap checks.
It compares the editor artwork, vector print preview, Windows print drawing,
and decoded graphics from single-label ZPL and the direct Zebra print path
without a physical printer. It also checks vector output in PDF, SVG, and Word.
`PrintPreviewTests` chooses an original batch row and sheet position in the
proof print dialog. It checks the media and calibration through Microsoft
Print to PDF and captures the single-label ZPL job with its selected darkness.
The production preview, report and prepared quantity remain available.
The compact layout tests exercise print settings at the minimum window size
and 200% font, including keyboard navigation, conditional Zebra options and
footer visibility. The sheet settings test covers a collapsed grid, overflow
in the expanded grid, paired fields, Enter to apply and Escape to cancel.
The font portability checks cover direct and named font references, missing
font warnings, scenario-specific line breaks and overflow, and Unicode glyph
coverage including supplementary characters. `WorkspaceUiTests` exercises
preview cancellation, confirmation and undo. `OutputTests` compares the
replacement artwork in preview, Microsoft Print to PDF, PDF and ZPL.
EditorRefinementTests verifies the fixed-field controls, saved font sizes,
wrapping and minimum-size warnings. It compares fitted artwork between rapid
template entry, batch data, print and PDF/SVG/Word/ZPL output.
BackgroundBatchTests verifies that the quick-print form displays overflow at
the editable field and allows the user to continue to output review.

`WorkspaceUiTests` checks the template gallery, compact list and recent projects,
including invalid files, deferred thumbnails, accent-insensitive filtering,
pinning across restarts, keyboard navigation and quick fill. It exercises
1024 × 640 and the minimum dialog sizes at 100%, 150% and 200% font sizes.
It checks the fixed quantity and actions separately from the scrollable fields.
The test writes screenshots and `WorkspaceUiTests/library-open.csv`.
After a one-template warm-up, it times three openings each with 100 and 500
local sample labels. Compare medians on the same machine. FirstPaintMs includes
opening the dialog and displaying all names in the list model. FirstPreviewMs
measures from the same start until the first thumbnail is drawn. Neither waits
for every thumbnail. Timing is diagnostic, not a machine-specific pass threshold.

EditorRefinementTests opens the unified editor at 1024 × 640 and checks the
toolbar, layer tabs, property layout and canvas controls at 100%, 150% and
200% font sizes. It verifies full layer names in tooltips, the hidden empty
scenario picker and alignment choices. It uses arrow keys in the element
list, panel tabs, scenario picker and text alignment, plus zoom shortcuts,
F4, F8, Shift+F10, Enter and the accessible pressed state after Ctrl+I.
The adaptive workspace checks also reproduce the hosted runner's 38 px
line height with a saved scenario. They verify the full picker bounds as
the toolbar wraps and unwraps, direct mm/cm selection without changing
physical dimensions, paper fields for label, A4 and custom formats, and
keyboard access to the last margin. Mouse drags, arrows, Shift+arrows,
Enter and F11 exercise panel sizing and restoration, including the bottom
table and previously hidden panels. AccessibilityUiTests checks that an
existing F11 assignment still takes priority. The font changes are
synthetic and do not switch monitors.

EditorRefinementTests also exercises mixed bold and italic spans, repeated
variable substitutions, edits and undo, fitting, the print preview and
PDF, SVG, Word and ZPL export. UpdateTests exercises managed package cleanup
with isolated builds and verifies that rollback and the startup shortcut
continue to resolve to retained installations.
`BarcodeZebraTests` checks exact queue matching for concurrent jobs, missing
and inaccessible queues, preservation of the last observation, the timeout
for a stalled provider, and status refresh in the actual history dialog.
The same suite checks recovery of one archived copy, preservation of positions
for individual labels, empty selection, preview and history navigation to the
source attempt. A test transport captures the submitted copy count.
Manual print result checks cover per-row totals across copies, metadata-only
attempts, old archives, concurrent edits, bounds, cleanup and a recovery
proposal through the actual history and print preview.

`EditorRefinementTests` verifies stored language variants, missing translations
and explicit fallback, original CSV diagnostics, XLSX mapping, column heading
presets, variable substitution, fixed geometry and fitting, editor and quick print
previews, and PDF/SVG/Word and per-record ZPL output.

`EditorRefinementTests` verifies an embedded PNG/JPEG reference survives
project reopening, editor opacity and position, locking, hiding and undo.
Comparison of output with and without a reference covers Windows print and
preview rendering, PDF, SVG, Word, and the ZPL raster and embedded XML.

`EditorRefinementTests` verifies named bindings for text, main and placed
linear codes, QR and GS1, live preview, quick fill, leading zeros in CSV
and XLSX, physical source rows, template persistence and reusable blocks.

`EditorRefinementTests` covers local product catalog mapping, duplicate and
missing codes with original CSV/XLSX rows, leading zeros, searches, the quick
fill dialog and preview, project persistence, catalog undo and redo, and the
exclusion of the catalog from print snapshots and editable ZPL metadata.

`BatchImportTests` covers exact catalog code lookup, leading zeros in CSV and
XLSX, direct input overrides, saved presets with reordered columns, and
physical row diagnostics. It also opens the batch review, checks the rendered
label, and follows a catalog lookup error back to the original record.

`BatchImportTests` covers a shared local catalog used by two saved templates,
their independent input mappings, update previews, stale updates, and print
jobs prepared before and after confirmation. It exercises the CSV import and
mapping dialogs, typed XLSX values after removing the source file, rendered
quick and batch previews, and ZIP restore into a clean workspace.

Partial catalog update coverage checks selected fields, skipped blanks,
unchanged items, padded CSV and XLSX codes, physical source rows in errors,
and reuse of saved values by linked templates. It opens the mapping and
change preview dialogs and checks cancellation and the empty preview.

The same suite checks mixed-template batches from CSV and XLSX, saved routing
rules, heading reorder, physical row diagnostics, per-template catalog mappings,
and grouping by document dimensions and media. It opens the real batch review
and media selection dialog without submitting a physical print job.

Catalog-first quick print tests save settings from the catalog library, search
by padded code and name, verify preset routing and manual fallback, and check
prefilled inputs, required values, quantities and the real print panel handoff.

Multi-item catalog print tests verify independent values and quantities for the
same code, incomplete input review with row preview, profile snapshot grouping,
and the grouped print dialog. A simulated submission verifies closing guards and
keeps sent rows out of the remaining jobs without a physical printer.

`EditorRefinementTests` verifies named inputs, their type and required
validation, stable identity in presets and formulas, scenario overrides,
typed XLSX dates, CSV/XLSX source diagnostics, and reusable blocks.

`EditorRefinementTests` verifies calculated fields in template XML, the
calculation dialog, quick-print and scenario values, typed worksheet cells,
CSV/XLSX source rows, chained calculations, cycles and missing operands.

`EditorRefinementTests` verifies vertical stack geometry and order, barcode
dimensions, conditional gaps, wrapped translations, row-specific batch
layout, overflow navigation, undo and reusable blocks. It compares the
resolved artwork with Windows print, print preview, PDF, Word, SVG and ZPL.

`EditorRefinementTests` verifies persisted template scenarios, CSV/XLSX
sample mapping and language overrides, editor preview switching, navigation
to the original element, and isolation from regular output.

`EditorRefinementTests` verifies safety margins and named zones, edge
snapping and rotated-frame geometry, hidden elements, preflight issue
identity, drawing and highlighting on the canvas, and unmarked PDF, SVG and ZPL.

`EditorRefinementTests` checks block capture, library previews, insertion,
independent copies, preserved translations and local rule dependencies.

`EditorRefinementTests` verifies resize anchors, unchanged code dimensions,
locked objects, sheet limits, multilingual overflow, template round trips and
the resize dialog's paired previews and issue selection.

`BatchImportTests` verifies typed XLSX cells, configured CSV and XLSX text
formats, preserved code zeros, exact source rows, quick print and the editor
and mapping preview dialogs.

`EditorRefinementTests` covers embedded PNG/SVG image mappings without the
original files, frame geometry, generated values, original CSV issue positions,
the three missing-value policies, editor and quick print rendering, PDF/SVG/Word,
batch ZPL export and the Zebra raster path.

`EditorRefinementTests` exercises visibility rules after field substitution,
group copying, missing data sources, fixed geometry, conditional artwork in
the editor, quick print, batches, preflight and PDF/SVG/Word/ZPL output. It
also verifies that toolbar icons preserve accessible command names.

`EditorRefinementTests` checks that named text styles survive project reload
and apply to selected unlocked fields in the editor. It exercises scenario
review and navigation before saving, undo, retained bold and italic spans,
quick print and batch preparation, a matching outline in PDF, and matching
raster dots in ZPL.

Conditional style coverage checks ordered matches, the base style,
rule sources from named inputs, remapping after element removal, input
references, XML round trips, scenario overflow and navigation in the editor.
Quick print and batch tests compare the selected style in PDF outlines and ZPL
raster output.

`EditorRefinementTests` checks persistence and remapping of variant geometry,
shared content and barcode dimensions, selecting a variant and checking
scenario overflow at the canvas, passing the selected format and media to
quick and batch print windows, and PDF page and ZPL raster dimensions.

`SymbolTests` covers image paste from Windows clipboard data and preserving
alpha, existing element paste priority and undo. `EditorRefinementTests`
uses canvas mouse gestures on a rotated image and verifies the live preview,
frame-preserving reset and replacement, Windows print rendering and the crop
in the exported PDF and ZPL.

`Revision304Tests` captures the splash and the welcome page in both themes,
including an empty list and 200% text. It checks cancel, new label, template
library access, recent projects, missing paths, recovery, keyboard navigation,
live language and theme changes in Settings, the update caption in all four
languages and saving preferences after closing the last label without
changing the default size or units. It also checks
button focus and the borderless toolbar. It checks the last tab's save,
discard and cancel paths, return to the welcome page, and the difference
between a blank draft and content hidden by rules. The hover test records
invalidation counts in `hover.txt` for 100 simulated moves between recent
projects and a final mouse leave. Only the affected rows should repaint.
The suite also checks working-area calculations with offset monitors and
a taskbar. The timing in `launch.txt` is diagnostic and includes test setup.
To check a physical display, launch the application at 125% scale with a
visible taskbar. Move the pointer rapidly between recent projects and check
for flicker while the tooltip appears. Open a project and verify that the
editor status bar remains above the taskbar.

`Revision304Tests` opens the format picker from the tab strip and checks
Ctrl+N, the five built-in label sizes, live numeric edits, safety and DPI limits, sheet
overflow, grid fitting, saved sizes, favorites, recent sizes, media profiles
and recovery with an unreadable local library. At the minimum 780 × 470
window size and simulated 200% font it checks keyboard focus, Tab, Shift+Tab,
Enter, Escape and localized actions. It saves `format-*.png` screenshots,
renders an A4 print page in memory and checks PDF and ZPL dimensions.
These checks do not require a printer or network connection.

`Revision304Tests` checks that menu actions have icons and are searchable,
navigates the header by keyboard, and exercises aliases, pinning, order,
cancel, reset and restart. It checks that new and reset toolbars have no
pins and that saved pins survive a restart. It tests a 1024 × 640 window
with 100%, 150% and 200% header fonts in all four languages. It checks overflow access,
search footer captions and list width. The test saves `navigation-200.png`,
`search.png` and `search-200.png`. Font scaling is simulated. Moving the
window between monitors with different DPI settings remains a manual check.

`EditorRefinementTests` exercises Ctrl+K, accent-insensitive matching,
keyboard result selection, command availability, assigning and running an
alias, and keeping editing-side shortcuts in text inputs. Checking occupied
keys, cancelling, saving and reading local shortcuts are covered by
`AccessibilityUiTests`.

`EditorRefinementTests` records the properties panel in `inspector-scroll.csv`.
The first three measurements are the minimum downward scroll in pixels needed
to see the bottom of both font controls, both text dimensions and both barcode
dimensions, respectively. Each measurement starts at the top of the panel
with a default label and the initial section states. The two range columns
measure total scrollable overflow. Tests set the Windows Forms control fonts
to 100%, 150% and 200% in three window sizes, independently of monitor DPI.
They check overlap, horizontal scrolling, caption wrapping, keyboard focus
and section state across different selections. Screenshots include all four
interface languages at 200%.

The following measurements compare the same Slovak editor on the same machine
before (commit `1d90bba4d803`) and after the properties panel changes.

| Window | Font | Font controls (px) | Text dimensions (px) | Barcode dimensions (px) |
|---|---:|---:|---:|---:|
| 1024 × 640 | 100% | 73 → 0 | 368 → 0 | 0 → 0 |
| 1024 × 640 | 150% | 457 → 0 | 919 → 291 | 318 → 213 |
| 1024 × 640 | 200% | 686 → 0 | 1439 → 601 | 859 → 554 |
| 1366 × 768 | 100% | 0 → 0 | 240 → 0 | 0 → 0 |
| 1366 × 768 | 150% | 329 → 0 | 791 → 163 | 190 → 85 |
| 1366 × 768 | 200% | 558 → 0 | 1311 → 473 | 731 → 426 |
| 1920 × 1080 | 100% | 0 → 0 | 0 → 0 | 0 → 0 |
| 1920 × 1080 | 150% | 17 → 0 | 479 → 0 | 0 → 0 |
| 1920 × 1080 | 200% | 246 → 0 | 999 → 161 | 419 → 114 |

`WorkspaceUiTests.CanvasTypography` checks the on-canvas editor and font picker,
including CRLF offsets, emphasis, Tab, Shift+Enter, undo/redo within a field,
commit and cancel, fallback actions in small windows, 200% fonts, fitting,
frame growth and missing characters. It renders a Windows print page in memory
and exports the edited text to PDF, DOCX, SVG and ZPL without sending a print job.

`EditorRefinementTests` covers the six user PDF proposals: opt-in text dimensions,
legacy geometry and captions, batch expansion, focused live inspector edits,
actual Enter/Escape command routing, grouped undo, cancellation/clean state,
autosave without losing inline focus, resize cancellation and all four print
sections. Screenshots cover the styled print window and minimum window size.
The menu tests check that child items inherit readable colors and the same
renderer as the parent menu. `BarcodeZebraTests` uses a fake sender to check
logging only after approval, optional content retention, persisted printer
settings, range selection with unchanged sheet positions and fresh confirmation
before repeating a saved job.
It also checks the balance across linked partial reprints, corrected and repeated
confirmations, unconfirmed reprint warning cancellation, stale proposals, and
manual reprints from an intact archive with a damaged result file.
Batch closure checks cover pending reprint acknowledgment, the required reason
when labels remain, stale approval, reopening, retained snapshots and CSV
export after the source history entry is removed. The dialog tests exercise
closing, viewing a saved closure and confirming reopening.
The durable batch tests cover a removed intermediate reprint, automatic history
trimming, continued credits from retained attempts, legacy links, correction in
retained history, stable CSV batch IDs and opening a batch from an empty history.
They also exercise interrupted cleanup, damaged retained data and row-plan
preservation when the size limit evicts an older print archive.
It also tests deliberate numeric wheel editing through both managed events and
native child-window messages: hover and keyboard focus, click activation, focus
loss, readonly values, bounds, spinner buttons and enclosing-panel scrolling.
Translated tab captions are checked at 100%, 150% and 200% font sizes; the
standalone review button is absent while `PreflightUiTests` verifies approval.
The same suite covers native wheel routing for list-only and editable dropdowns,
focus-only versus click activation, focus loss, keyboard selection, open lists,
parent scrolling, expanded item lists and current-value tooltips. Combo rows must
grow and shrink with fonts. Print captions, checkbox wrapping, inline explanations
and both footer actions are measured in all four languages at 100/150/200% fonts
using the actual 980x680 outer minimum window size. This synthetic font-size test
does not represent a physical monitor DPI transition. Accessible setting descriptions
must have matching inline text and all four translations.
PDF workspace checks also cover grouped icon menus, removed toolbar actions,
contextual/locked centering, repeated panel hide/show without horizontal overflow,
remembered logical widths across restart and legacy four-line layout files.
Guided GS1 tests cover working-copy cancel, ordering/data, duplicate prevention,
date day 00, invalid dates/checksums, catalogue search, rebuild theming and minimum
viewport/footer containment at 100/150/200% fonts in all four languages.
`Revision22Tests` retains its payload/FNC1/checksum/XML/ZPL/PRN/rendering assertions
and exercises editing/order/cancel through the guided fields instead of the old grid.
`BarcodeCatalogTests` checks the offline catalogue, including actual
decoded content and GS1 FNC1 metadata, percent/field separators, capacity boundaries,
checksums, invalid data, Unicode 2D content, PDF417 geometry/preflight, XML and
clipboard round trips and real modal chooser actions in four languages.
The dialog tests wait for live artwork for all 21 types, clear invalid previews,
and export each edited sample to PDF, SVG and ZPL. They exercise keyboard
selection, a 760 × 540 window with 100%, 150% and 200% fonts, favorite and
recent types, named inputs, variable preservation, and GS1 field correction.
The generated files and UI captures are diagnostics, not physical scan results.
Plessey uses a known zero-data/CRC vector because the vendored reader lacks this
format. See [BARCODE_CATALOG](BARCODE_CATALOG.md) for limits and local ZXing changes.
The same suite verifies offline print-raster decoding for EAN-13, ITF-14,
GS1-128, QR and Data Matrix, including calibrated geometry, clipping,
quiet-zone obstruction, batch record and sheet positions, scan limits and
cancellation. `BarcodeZebraTests` selects a finding and verifies the highlight
on the correct preview page. See [BARCODE_READABILITY](BARCODE_READABILITY.md).
`BarcodeZebraTests` covers larger new captions with legacy XML defaults preserved,
GTIN-14 GS1-128 decoding/FNC1/AI (01) separately from old ITF-14 bearer bars,
bounded ZPL rendering and unit resets, invariant/default/zero darkness, partial
writes, cancellation/failure disposal, whole-job repetitions, profile persistence,
UI approval invalidation, correct early printer selection and locked calibration
settings. Native RAW printer APIs are not invoked: both the transport and UI send
are replaced with test doubles. DPI/darkness diagnostics contain no label content.
Physical darkness/readability still require a user-controlled trial on the Zebra.
`AccessibilityUiTests` covers wrapped accessible tabs, arrow/Home/End and section
navigation, localized field names, focus repaint, safe tiny bounds, scrollable
keyboard-reachable messages, DPI-aware preferences/text dialogs and actionable
errors retaining diagnostic detail. It exercises four languages, both themes and
100/125/150/200% synthetic bounds/font scaling. The application management
dialog tests keyboard access to all three pages, a pinned Close action, and
the system palette in the high-contrast rendering branch. Physical monitor
transitions, screen readers and Windows contrast themes require manual verification.
See [ACCESSIBILITY](ACCESSIBILITY.md).
`UpdateTests` clicks Check for updates on the welcome page with a simulated
release and an offline connection. Opening the page makes no requests. One
click fetches only the release metadata and index, and closing the result
leaves the welcome page usable. The suite also covers bounded package validation, fake GitHub transport, offline
operation, cancellation, exact inventories, settings backup, activation/rollback,
failed-launch recovery and explicit consent, including unsaved-document cancellation
in the real editor. The dialog tests a trusted local ZIP, an offline recheck
that preserves the prepared update, and declining activation via the default
confirmation choice. No production update is activated. After packaging,
run `scripts/test-update-packages.ps1` to validate the actual ZIP/index through the
production preparer and run the extracted program's self-test. Reports are under
`build/update-package-results/`; self-tests disable installed-runtime lookup.
The additional suites cover CSV/XLSX batch data, workspace dialogs, undo/redo,
recovery, embedded images, QR/Data Matrix decoding and multipage export.
`PrintMediaTests` covers nonblocking media mismatch, independent vector previews,
optional application clipping (preserving device clipping), physical dimensions,
legacy profile migration, manual paper selection and separate per-device storage.
It uses Microsoft Print to PDF capabilities and bitmap rendering; no print job is submitted.
`PrintCalibrationTests` covers measured baseline recovery, adaptive crosshair targets,
legacy scale defaults, validation and independent profiles, corrected raster geometry
and hard-margin order, output-approval invalidation, size-specific device corrections,
wizard confirmation/invalid measurement behavior, scrolling at 100/125/150/200%
synthetic layout scales in all four languages, diagnostic privacy, invariant numeric
output, bounded rotation and failure-safe logging. Synthetic layout scaling is not a
physical monitor DPI transition. No physical print job is submitted.
`PrintPreviewTests` checks the two-tab print window at 980 × 680 and 200% font,
keyboard access, fixed actions, Windows/ZPL switching, DPI presets and synchronized
darkness controls including zero and disabled override. It also checks bounded session artwork/geometry reuse, five-second
expiry, printer refresh and opaque driver-property invalidation, independent image
ownership, exact cached/uncached raster equivalence, plan recalculation and mutable
external plans, allocation-failure fallback, UI heartbeat under a blocked driver,
stale delivery and closing during driver work. Actual-submit checks bypass cached
driver facts; a changed hard margin invalidates consent before any print job.
`DraftJobTests` covers editable invalid projects, atomic saving and backup rotation,
retention of a readable backup after corruption, failed-save preservation, recovery,
strict output validation, frozen job dates and serial ranges, midnight transitions,
fixed-date offsets, variable template persistence, and print-window recalculation.
Dates are controlled in tests; the computer clock is never changed.
`BackgroundBatchTests` exercises cooperative cancellation of CSV/XLSX and record
preparation, cancellation of PDF/DOCX/SVG/ZPL export with atomic target preservation,
progress delivery, STA execution and UI heartbeat, close and commit races, a 2,000-record
virtual grid and cancelled re-preparation, and bounded diagnostics that exclude exception
messages and paths. Synthetic diagnostic failures use a test-local directory.
`PreflightUiTests` covers shared print/export rules, explicit warning consent,
blocking errors hidden by filters, stale print approval rejected before submission,
direct file saving for clean single, sheet and batch exports, label detail and
slot changes without page re-rendering, keyboard repair navigation,
source row/page navigation, counts across partially filled sheets and whole-job
repetitions, synchronized layer selection, group locks, protected multi-selection
properties, layer undo, keyboard panel access, export cancellation, and batch gates.
It captures the minimum-size editor, both themes and the review in all four languages.
No print job is submitted; preview/media capabilities use Microsoft Print to PDF.
`BackgroundBatchTests` follows the Source, Mapping and Review steps for generated
records and imported data. The tests check CSV and XLSX settings, direct
preparation with a matching preset and navigation from a problem to its row.
They also launch quick print from the template library and verify that the
entered values leave the template and current editor document intact.
`PlatformMigrationTests` verifies a core without dependencies on the app or Windows
Forms, old XML and variable-template round trips, frozen job values, Windows-1250
CSV, fresh-process CP850 ZPL import, shared PDF/DOCX/SVG/ZPL outputs with exact page
dimensions, minimum editor size and a contained properties panel. The suite
also reads a project and library template from the existing XML format and an
existing Zebra media profile, then verifies their on-disk content stays intact.
`ImportTests` checks editable ZPL/PRN conversion, physical dimensions at two
source resolutions, origin offsets, line thickness, graphics, leading zeros,
and PDF page size and ZPL output. It also checks unsupported commands and
verifies that conversion and export preserve the source file contents.
It also imports PDF crops from A4 and a rotated page and checks the physical
dimensions and artwork in the Windows print renderer and exported PDF.
`EditorRefinementTests` opens the PDF import dialog, selects a page and crop,
and checks opening in the editor and saving both a project and a template.
`WorkspaceUiTests` checks keyboard switching across open projects, undo
and redo scoped to the current tab, element transfer, the active print
rendering and PDF/ZPL exports, tab closing, and recovery of multiple
unsaved projects. It opens 20 projects at 1024 × 640, checks the active tab
and toolbar at 200% font size, and exercises drag reordering, middle click,
per-tab closing, keyboard commands and return from Home. It verifies
independent duplication, bulk saves, a locked file, cancellation and selective
saving on close. The dialog must keep the list and the longer discard action
visible at minimum size after Space clears all checkboxes at 200% font size.
The suite also opens the shared print sheet from two tabs, changes
quantities and available slots, verifies the PDF page dimensions and tests the
Windows print renderer against a bitmap for the same partially used sheet.
It also checks the cut contour dialog, editor guides, issue navigation and
undo. The shared-sheet PDF matches an export of the same artwork with the
cut contour settings removed.
`Revision310Tests` checks independent recovery leases, legacy recovery files,
retry after a failed recovery, sheet capacity and physical slot geometry in PDF.
`scripts/test-suites.json` is the list of standard .NET 10 suites.

Run `scripts/test-sdk.ps1 -Suites UpdateTests,PlatformMigrationTests` for the
update and data-migration checks. The tests use a small STA host with the
application's DPI mode and locate fixtures independently of binary-directory depth.
Run `tests/tools/TestPublishedUpdate.ps1` for the publication identity checks and
`scripts/test-update-packages.ps1` after packaging for the single-offer index,
verified extraction and self-test. No test requires a physical print job.
`tests/fixtures/` contains committed legacy input documents; the `work` segment
inside fixture paths is historical fixture organization, not an external workspace.
Revision-number class names identify old regression cases, not product releases.

Windows Forms tests open off-screen windows. Run in a Windows desktop session.
Enable Windows' **Microsoft Print to PDF** printer and the Print Spooler service;
the print-preview suite uses its A5 paper capabilities. No physical printing occurs.
The print-preview stress suite opens many windows and may take several minutes.
Do not run competing test suites in the same output directory.

For the print station, `PlatformMigrationTests` checks Windows shortcut creation
and launch arguments. `Revision310Tests` checks pin setup and media identities.
`WorkspaceUiTests` exercises the station window, catalog search, leading zeros,
preview, and the final number of labels with the pinned media. The test stops at
the print dialog and compares the saved template with its original contents.

For native colors, `WorkspaceUiTests` checks the palette, undo, project and
template persistence. `OutputTests` checks RGB values in PDF, SVG and the
Windows Microsoft Print to PDF driver. `BarcodeZebraTests` compares the raw
ZPL dots with the monochrome preview and checks code readability after the
conversion. `PrintPreviewTests` checks switching between Windows and Zebra.

For two-column label tables, `WorkspaceUiTests` checks row editing, frame
dimensions, input selection, preview, saved projects and undo. `BatchImportTests`
checks named input resolution and the original source row on overflow.
`OutputTests` checks the fixed cell geometry, Windows rendering and exports
to PDF, SVG and ZPL.

## Preview performance comparison

`scripts/measure-preview.ps1 -Results build/preview-modern` runs the optional
.NET 10 benchmark against Microsoft Print to PDF without submitting a job.
`-Executable` runs a previously built .NET 10 benchmark. Reports include
stage timings, UI tick gaps and whole-process resource observations.
Use the same benchmark source, machine and driver and run it separately from
the regression suites. See [PREVIEW_PERFORMANCE](PREVIEW_PERFORMANCE.md) for the
baseline instrumentation and the historical seventh-package comparison.

Optional independent raster comparisons in `tests/export/` require Python with
Pillow and numpy, Node.js with sharp, and Poppler's `pdftoppm` on PATH. These tools
are not needed for the standard automated export tests (`OutputTests`, `RotationTests`).
See [export instructions](../tests/export/README.txt).

After a fresh clone, run build, test and package, then `git status --short`.
No tracked or untracked output should appear. Hardware printer behavior, visual
review in Word and optional raster comparisons are separate manual checks.
