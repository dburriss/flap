# greet reference

Greets people

**Version:** `1.2.0`

## Commands

| Command | Description |
| --- | --- |
| [`greet`](#greet) | Greets people |
| [`greet send`](#greet-send) | Send a greeting |
| [`greet debug`](#greet-debug) | Internal |

## greet

Greets people

Says hello to everyone you name.

Second paragraph with a back\\slash and a 'quote'.
.not a macro

**Usage:** `greet --name <NAME> [OPTIONS] [<FILE>]... [COMMAND]`

**Subcommands:**

| Command | Description |
| --- | --- |
| [`send`](#greet-send) (alias `s`) | Send a greeting |
| [`debug`](#greet-debug) | Internal *(hidden)* |

**Arguments:**

- `<FILE>...` — Files to greet

**Options:**

- `-n, --name <NAME>` — Who to greet. *Required.* Env: `GREET_NAME`.
- `--style <STYLE>` — Output style. Default: `plain`.
  - `plain`: Plain text (aliases: `p`)
  - `fancy`: Boxed output
  - `secret`: Not for you *(hidden)*
- `--[no-]colour, --[no-]color` — Colour the output
- `--trace` — Trace everything. *Hidden.*
- `-v, --verbose` — Print more
- `-h, --help` — Print help
- `-V, --version` — Print version

**Tuning:**

- `--mode <MODE>` — Speed, as a \| b \*c\* \`d\` \<e\>. Possible values: `fast`, `slow`.

**Examples:**

```
# Greet Ada.
greet --name Ada
greet --name 'it''s' -v
```

## greet send

Send a greeting

**Usage:** `greet send --to <ADDR> <--by-post|--by-mail> [OPTIONS]`

**Aliases:** `s`

**Options:**

- `--to <ADDR>` — Where to send it. *Required.*
- `--by-post`
- `--by-mail`
- `-h, --help` — Print help

**Inherited options:**

- `-v, --verbose` — Print more

**Examples:**

```
# Post it.
greet send --to bob --by-post
```

## greet debug

*Hidden command.*

Internal

**Usage:** `greet debug [OPTIONS]`

**Options:**

- `-h, --help` — Print help

**Inherited options:**

- `-v, --verbose` — Print more
