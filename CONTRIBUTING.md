# Contributing

Build on Windows with `src/build.ps1 -Force`. Run `src/build.ps1 -Test -Force` before submitting a pull request. Use the native C# 5 compiler and framework assemblies. Keep developer tooling separate from runtime dependencies.

Describe user-visible changes and supply hardware-free regression coverage for changes to state, timing or device policy. Record manual test conditions using the hardware-report template. Keep receiver captures synthetic or scrub identifying data. Use clear device-specific evidence before adding an ID or claiming compatibility. See [testing](docs/TESTING.md) and [security reporting](SECURITY.md).
