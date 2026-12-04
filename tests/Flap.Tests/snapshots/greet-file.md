# greet

**Version:** `1.2.0`

Greets people

Says hello to everyone you name.

Second paragraph with a back\\slash and a 'quote'.
.not a macro

**Usage:** `greet --name <NAME> [OPTIONS] [<FILE>]... [COMMAND]`

**Subcommands:**

| Command | Description |
| --- | --- |
| [`send`](greet-send.md) (alias `s`) | Send a greeting |

**Arguments:**

- `<FILE>...` — Files to greet

**Options:**

- `-n, --name <NAME>` — Who to greet. *Required.* Env: `GREET_NAME`.
- `--style <STYLE>` — Output style. Default: `plain`.
  - `plain`: Plain text (aliases: `p`)
  - `fancy`: Boxed output
- `--[no-]colour, --[no-]color` — Colour the output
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
