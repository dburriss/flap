# Flap.Tui changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- New package `Flap.Tui` (not packable yet), depending on `Flap.Console` and not on `Flap`.
- `KeyPress` (a `KeyCode` plus Ctrl, Alt and Shift) and `Event` (`Key`, `Paste`), with `KeyPress.ofKey` and `KeyPress.toKey` to convert to and from `Flap.Console.Key`.
- `Decoder`: a pure state machine from input bytes to events. Handles several keys per read, UTF-8 split across reads, CSI and SS3 sequences with modifiers (arrows, Home, End, Insert, Delete, PageUp, PageDown, F1-F12, Shift+Tab), bracketed paste as one `Paste`, and a lone Escape through an explicit `Timeout` input. Unknown or malformed sequences are dropped without swallowing the keys after them.
- `InputSource`, `InputSource.scripted` and `EventReader.create`: read events from any byte source with an escape timeout; the scripted source needs no terminal or clock.
- .NET only: `Stdin.source` (reads fd 0 directly, with a timeout read) and `RawMode.enter` (Unix termios raw mode with an idempotent restore that also runs on an unhandled exception).
