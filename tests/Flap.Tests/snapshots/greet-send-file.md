# greet send

Parent: [`greet`](greet.md)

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
