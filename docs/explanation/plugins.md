# Plugins: git-style `app-<name>` commands

*This page is a design, not a feature. Nothing here is built.* It sketches how a separate, opt-in package (call it `Flap.Plugins`) could let `app foo` run an executable named `app-foo` from the PATH, the way `git foo` runs `git-foo` and `kubectl foo` runs `kubectl-foo`, and how those plugins could show up in help and shell completions.

## The part that exists

Flap already does the **parsing half**. `Command.allowExternalSubcommands` accepts a subcommand name nobody declared, and passes the rest of the command line along verbatim (`Matches.externalArgs`). With [handlers](../how-to/handlers-and-dispatch.md) the command that allows it receives the name and the tokens in `ctx.External`. A declared subcommand always wins over an external one, so a plugin can never shadow a built-in command.

What is missing is everything after that: finding the executable, running it, listing it, and telling help and completions about it.

## Why a separate package, and why out of process

- **Out of process.** Flap is Native AOT and Fable compatible, and AOT cannot load assemblies at run time. Starting another program has no such limit, works for plugins written in any language, and keeps a plugin's crash or version conflicts out of the host.
- **A separate package.** Starting processes and reading the PATH is .NET only and not needed by most apps. `Flap` stays free of it; `Flap.Plugins` depends on `Flap` and nothing else. It would not compile under Fable, and it has no meaning there.
- **Opt-in.** Without `Plugins.attach` an app behaves exactly as today.

## Finding plugins

For an app called `app`, a plugin `foo` is an executable file named `app-foo` (`app-foo.exe`, `.cmd` or `.bat` on Windows) in a directory on the PATH, or in extra directories the app names.

```fsharp
let options = Plugins.defaults "app"                    // prefix "app-", the PATH
let root = Command.create "app" |> Plugins.attach options
```

Rules, chosen to be predictable:

- the first match on the PATH wins, as a shell would run it, and later ones are reported as shadowed (`app plugins list`);
- only the **first** word selects a plugin (`app foo bar` runs `app-foo bar`), as git does; a plugin owns its own sub-commands;
- a name must look like `[a-z0-9][a-z0-9_-]*`; a file that does not is ignored;
- the file must be executable;
- scanning is lazy: only when a command line names an unknown subcommand, or when help or completions are asked for, never for a normal built-in command.

The scan takes the PATH lookup and a directory lister as inputs (a small `PluginEnv` record, like the `FileSystem` record that `Value.existingFile` takes), so tests supply a fake file system and no PATH is touched.

## Running one

`Plugins.attach` gives the root a handler for external subcommands:

1. look the name up; if there is no plugin, report the usual `unrecognized subcommand 'foo'` error, with the did-you-mean tip drawn from built-ins and plugins together (exit 2);
2. start `app-foo` with the remaining tokens, inheriting stdin, stdout and stderr;
3. set a few environment variables: `APP_PLUGIN_API=1`, `APP_BIN` (the host's own path, so a plugin can call back), and the colour decision as `NO_COLOR` / `CLICOLOR_FORCE` so output matches the host's;
4. wait, and return the plugin's exit code (a plugin killed by a signal gives `128 + signal`).

A .NET process cannot replace itself the way `exec` does, so the host stays alive as a thin parent. Ctrl+C reaches both through the terminal's process group; the host should not cancel anything of its own while a plugin runs, and just waits for the exit code. A plugin that cannot be started (permission, bad interpreter) is an `error:` with exit code 126, and one that was found on the PATH but vanished is 127, the shell's codes.

## Showing plugins in help and completions: the `describe` contract

To list a plugin with a description, and to complete its arguments, the host has to know what it accepts. A plugin opts in by answering:

```
app-foo --flap-describe
```

with **one JSON document on stdout**, exit code 0, in at most two seconds. The document is the [`Docs.spec`](../reference/docs.md) command tree (schema version 1) of the plugin, plus an envelope:

```json
{
  "flapPluginApi": 1,
  "name": "foo",
  "about": "Deploy things",
  "version": "0.3.1",
  "command": { "name": "foo", "about": "Deploy things", "args": [ ... ], "commands": [ ... ] }
}
```

A plugin written with Flap produces it with `Docs.spec` and a one-line check in `main`; one written in anything else can print the same JSON by hand. The host:

- runs describe **once per plugin**, with a timeout, and treats any failure (not JSON, a wrong API version, no answer) as "this plugin does not describe itself": it is still runnable, and is listed without a description;
- caches the answer in `Dirs.cacheDir`, keyed by the plugin's path, size and modification time, so a normal run never starts a plugin only to list it;
- **never runs describe for a plain `app foo` invocation**, only when help or a completion script needs the listing.

With a description in hand, `Plugins.attach` adds a real, handler-backed `Command` stub for each plugin under a `Plugins:` heading (`Command.helpHeading`), built from the `command` tree. Help, man pages, the JSON spec and the static completion scripts then show it with no special cases, and so does `Command.check`. A plugin without a description is listed by name only.

**Dynamic completions** reuse the protocol that already exists. For `app foo --pro<TAB>`, the host sets `FOO_COMPLETE=<shell>` and calls `app-foo` with the words typed so far, which is exactly what a Flap app's own generated script does, and returns its answer. A plugin that does not speak it is simply not completed beyond its static description.

## Managing plugins

A small built-in subcommand, opt-in like the plugin support itself, keeps this discoverable: `app plugins list` (name, path, version, whether it describes itself, shadowed copies) and `app plugins describe foo` (the JSON). It is a normal subcommand, so it is documented and completed like any other.

## Trust

Running something found on the PATH is as trusted as the PATH, which is also true of git. Still:

- plugins run with the user's privileges and nothing is sandboxed: say so in the docs;
- describe is the only thing run during help or completion, with a timeout and with stdin closed;
- an app can restrict discovery to named directories (`Plugins.inDirectories`), or turn plugins off by a flag or environment variable (`APP_NO_PLUGINS=1`);
- a plugin never receives secrets the host holds: only the environment it already had.

## Alternatives considered

- **Load assemblies in process** (MEF, `AssemblyLoadContext`). Ruled out by Native AOT, and it would tie plugins to .NET and to the host's dependency versions.
- **A long-lived plugin host over a socket or stdio (JSON-RPC, as language servers do).** More power (streaming, callbacks), much more to build and to get wrong; not needed for "run a command".
- **WebAssembly components.** Sandboxed and portable, but the tooling is still young and a plugin author needs a toolchain; worth revisiting.
- **Declared aliases in a config file** (`app alias foo = "bar baz"`). Cheap and safe, but it is not a plugin system. It could be built on the same `Command` stubs.

## Open questions

- Windows: `.cmd` and `.bat` shims, and quoting the tokens correctly when a script runs them.
- Whether a plugin can be several words long (`app-foo-bar` for `app foo bar`, as `git` does not, and `cargo` does not either).
- A stable, versioned `describe` schema, and whether `Docs.spec` version 1 is enough or needs a plugin-specific subset.
- What `Command.check` should say about a plugin stub whose flags clash with a global arg of the host.
