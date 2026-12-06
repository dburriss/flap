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
