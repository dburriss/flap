# app reference

The host

**Version:** `2.0.0`

## Commands

| Command | Description |
| --- | --- |
| [`app`](#app) | The host |
| [`app build`](#app-build) | Build it |
| [`app remote`](#app-remote) | Manage remotes |
| [`app remote add`](#app-remote-add) | Add one |
| [`app plugin`](#app-plugin) | Manage plugins |
| [`app plugin list`](#app-plugin-list) | List the plugins that were found |
| [`app plugin describe`](#app-plugin-describe) | Show what a plugin says about itself |
| [`app plugin exec`](#app-plugin-exec) | Run a plugin, even when a built-in command has the same name |
| [`app plugin install`](#app-plugin-install) | Install a plugin into the managed folder |
| [`app plugin upgrade`](#app-plugin-upgrade) | Fetch installed plugins again from where they came from |
| [`app plugin uninstall`](#app-plugin-uninstall) | Remove an installed plugin |
| [`app bare`](#app-bare) |  |
| [`app foo`](#app-foo) | Deploy things |
| [`app foo deploy`](#app-foo-deploy) | Deploy now |

## app

The host

**Usage:** `app [OPTIONS] [COMMAND]`

**Subcommands:**

| Command | Description |
| --- | --- |
| [`build`](#app-build) | Build it |
| [`remote`](#app-remote) | Manage remotes |
| [`plugin`](#app-plugin) | Manage plugins |
| [`bare`](#app-bare) |  |
| [`foo`](#app-foo) | Deploy things |

**Options:**

- `-v, --verbose` — Print more
- `-h, --help` — Print help
- `-V, --version` — Print version

## app build

Build it

**Usage:** `app build [OPTIONS]`

**Options:**

- `-h, --help` — Print help

**Inherited options:**

- `-v, --verbose` — Print more

## app remote

Manage remotes

**Usage:** `app remote [OPTIONS] [COMMAND]`

**Subcommands:**

| Command | Description |
| --- | --- |
| [`add`](#app-remote-add) | Add one |

**Options:**

- `-h, --help` — Print help

**Inherited options:**

- `-v, --verbose` — Print more

## app remote add

Add one

**Usage:** `app remote add [OPTIONS]`

**Options:**

- `-h, --help` — Print help

**Inherited options:**

- `-v, --verbose` — Print more

## app plugin

Manage plugins

**Usage:** `app plugin [OPTIONS] <COMMAND>`

**Subcommands:**

| Command | Description |
| --- | --- |
| [`list`](#app-plugin-list) | List the plugins that were found |
| [`describe`](#app-plugin-describe) | Show what a plugin says about itself |
| [`exec`](#app-plugin-exec) | Run a plugin, even when a built-in command has the same name |
| [`install`](#app-plugin-install) | Install a plugin into the managed folder |
| [`upgrade`](#app-plugin-upgrade) | Fetch installed plugins again from where they came from |
| [`uninstall`](#app-plugin-uninstall) (alias `remove`) | Remove an installed plugin |

**Options:**

- `-h, --help` — Print help

**Inherited options:**

- `-v, --verbose` — Print more

## app plugin list

List the plugins that were found

**Usage:** `app plugin list [OPTIONS]`

**Options:**

- `-o, --output <FORMAT>` — How to print the list. Default: `table`. Possible values: `table`, `json`, `yaml`, `csv`, `tsv`, `markdown`.
- `-h, --help` — Print help

**Inherited options:**

- `-v, --verbose` — Print more

## app plugin describe

Show what a plugin says about itself

**Usage:** `app plugin describe [OPTIONS] <NAME>`

**Arguments:**

- `<NAME>` — The name of the plugin. *Required.*

**Options:**

- `--refresh` — Ask the plugin to describe itself again and keep the answer
- `-h, --help` — Print help

**Inherited options:**

- `-v, --verbose` — Print more

## app plugin exec

Run a plugin, even when a built-in command has the same name

**Usage:** `app plugin exec [OPTIONS] <NAME> [<ARGS>]...`

**Arguments:**

- `<NAME>` — The name of the plugin. *Required.*
- `<ARGS>...` — The arguments to pass to the plugin

**Options:**

- `-h, --help` — Print help

**Inherited options:**

- `-v, --verbose` — Print more

## app plugin install

Install a plugin into the managed folder

**Usage:** `app plugin install [OPTIONS] <SOURCE>`

**Arguments:**

- `<SOURCE>` — Where the plugin comes from, such as the path of a file. *Required.*

**Options:**

- `--pin <REF>` — Install this version or reference
- `--name <NAME>` — Install it under this plugin name instead of the one the source stands for
- `--force` — Replace a plugin that is already installed
- `-h, --help` — Print help

**Inherited options:**

- `-v, --verbose` — Print more

## app plugin upgrade

Fetch installed plugins again from where they came from

**Usage:** `app plugin upgrade [OPTIONS] [<NAME>]`

**Arguments:**

- `<NAME>` — The name of the plugin

**Options:**

- `--all` — Upgrade every installed plugin
- `-h, --help` — Print help

**Inherited options:**

- `-v, --verbose` — Print more

## app plugin uninstall

Remove an installed plugin

**Usage:** `app plugin uninstall [OPTIONS] <NAME>`

**Aliases:** `remove`

**Arguments:**

- `<NAME>` — The name of the plugin. *Required.*

**Options:**

- `-h, --help` — Print help

**Inherited options:**

- `-v, --verbose` — Print more

## app bare

**Usage:** `app bare`

## app foo

Deploy things

**Usage:** `app foo [OPTIONS] [COMMAND]`

**Subcommands:**

| Command | Description |
| --- | --- |
| [`deploy`](#app-foo-deploy) | Deploy now |

**Options:**

- `-h, --help` — Print help
- `-V, --version` — Print version

## app foo deploy

Deploy now

**Usage:** `app foo deploy [OPTIONS] <TARGET>`

**Arguments:**

- `<TARGET>` — *Required.*

**Options:**

- `-h, --help` — Print help
