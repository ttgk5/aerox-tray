# Pre-publication audit

Audit date: 2026-12-06. This is a point-in-time engineering review, not a legal opinion or a guarantee that no sensitive material exists.

## Scope

Before the preparation changes, the local and advertised remote repository refs each had a single `main` branch, no tags, and two reachable commits (`ddbc295` and `4a7d37f`). The reachable files and commit metadata were reviewed for credential patterns, personal data, and machine-specific paths. Unreachable local blobs were also searched. No credential-like strings or user-specific paths were found in the scanned files; pattern searches cannot establish their absence. GitHub hidden refs, caches, forks, and external copies were outside the review. Commit author and committer metadata identifies a GitHub account and uses that account's GitHub noreply address. The owner should decide whether that attribution is appropriate for public history.

`4a7d37f` added `dist/AeroxTray.exe`, a 40,448-byte unsigned executable. It was built for this project during development; no SteelSeries binary is included in the current source tree. The preparation removes the executable from the current tracked tree and configures release builds from source. The historical executable **remains reachable in Git history**. Removing it from prior commits would require rewriting history and coordinating any existing clones. The old executable's reproducibility and signature have not been verified.

## Third-party material

The TrueMove Air DPI table was copied from rivalcfg, whose original table is licensed under WTFPL-2.0; its source and original license are identified in a code comment. The project is distributed under Apache-2.0. The protocol documentation and driver in GPL-2.0-only alloyctl were consulted as references. A source comparison did not find verbatim alloyctl implementation code, but similarity of protocol behavior and constants is expected, and the review cannot establish a legal conclusion about all possible derivative works.

## HID and validation

The supported collection is restricted to the specified vendor/product IDs, usage page `FFC0`, usage `0001`, and 65-byte input/output reports including report ID. The collection is rechecked after opening. More than one matching receiver disables writes instead of choosing one silently. A present receiver does not prove that the mouse is awake. Timeout handling reports potentially partial or saved changes; it cannot establish that a command was not applied. DPI and button changes can replace existing settings. DPI and button writes can block the UI during retries. Other software, including SteelSeries GG, may compete with the application.

The 1038:1838 receiver was observed reporting battery and acknowledging a DPI setting and save command on one Windows PC. The receiver's `FFC0:0001` usage and report lengths were checked again during preparation. Button mapping, lighting writes, charging-state decoding, persistence across power cycles, and the 1038:1878 receiver were not verified on hardware. Acknowledgements do not prove the requested final or persisted state. Automated tests use fake transports and do not cover physical HID behavior.

The Windows workflows are prepared for CI and version-tag releases. Publishing a matching `v*` tag will run the release workflow and may create a GitHub Release; review the workflow and choose the tag only when a release is intended. The generated ZIP includes the executable, Apache-2.0 license and both READMEs, with a SHA-256 checksum. Checksums detect corruption but do not authenticate an unsigned release.
