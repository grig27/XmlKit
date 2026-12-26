# Verification — 0.1.0-alpha.2 AXAML — 2026-12-26

Working environment: Linux x64; .NET SDK 10.0.405, target net10.0,
Avalonia 11.3.24, AvaloniaEdit 11.3.0.

| Operation | Result |
|---|---|
| Restore | Success; no NuGet audit warnings |
| Debug solution build | 0 warnings, 0 errors |
| Debug tests | 21 core + 5 Avalonia headless = 26 passed, 0 failed |
| Release solution build | 0 warnings, 0 errors |
| Release tests | 21 core + 5 Avalonia headless = 26 passed, 0 failed |
| win-x64 self-contained publish | Success; PE32+ GUI x86-64 executable |

Tests cover include/import, inherited attrs, raw/compiled distinction, groups,
enumerations, annotations, recursive paths, namespace ambiguity, navigation,
Windows-1251, XML validation, DTD, network/outside-path/missing resource
rejection, size limits, cancellation and symlink rejection on Linux.
UI tests exercise lazy expansion, switching modes, inspector selection,
AvaloniaEdit XML highlighting, diagram, opening multiple documents and
headless rendering. New checks verify AXAML data templates, compiled two-way
bindings, path navigation, inspector values, and MVVM commands (opening,
validating, reloading and closing) with an injected dialog service.

The test runner reports a nonfatal VSTEST_ARTIFACTS_DIRECTORY environment
notice and uses a temporary directory. It does not affect test results.

Not tested: execution of the Windows executable, native system dialogs,
visual appearance with the Windows font renderer, real Rosreestr schemas,
Native AOT or trimming. The headless image uses a stub font manager; visual
validation on Windows is still necessary. This release is intentionally
a prototype rather than a production-ready XSD editor.

No commit or push was performed. Delphi reference files were not included.

The alpha.1 source was retained unchanged. Core/Schema source files and
core tests are identical to the alpha.1 baseline.
