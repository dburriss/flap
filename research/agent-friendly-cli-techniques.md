# Agent-friendly CLI techniques

Researched 2026-12-14. Most sources are community blog posts, skill files and unofficial specs, not standards. They agree on the broad ideas but not on flag names. Poehnelt's post was not opened in full. Alpic chose not to offer JSON output for now.

## Techniques

### 1. Never block on input
- Every parameter can be set with a flag, and the tool never prompts once the required flags are given.
- Confirmation bypasses such as `--yes`, `--force` or `--non-interactive` are common.
- Claude Code's `-p` mode and Gemini's `--non-interactive` are cited as precedents.

### 2. Structured output
- JSON or NDJSON goes to stdout and human diagnostics go to stderr.
- Some guides want a consistent JSON envelope on every command.
- `--fields`, `--limit` and `--quiet` cut token use.
- Human-friendly output stays the default for people.

### 3. Structured, actionable errors
- The same JSON error shape for every subcommand.
- Each error carries a machine-readable code, a human sentence and a concrete suggested fix.
- Non-zero exit codes with defined meanings, for example 2 for usage errors. `--help` and `--version` exit 0.
- Exit codes are documented in `--help`.

### 4. Safe previews
- `--dry-run` on every mutating command, returning the planned changes as structured output, ideally a JSON diff.

### 5. Machine-readable introspection
- A `--help-json`, `schema`, `describe` or `commands --json` surface lists commands, flags, types and required fields.
- Agents can then discover the CLI without docs pre-loaded in context.
- One rubric scores this from bare `--help` up to full JSON introspection. Poehnelt's essay argues that agents can't afford to search docs and burn their token budget.

### 6. Knowledge files shipped with the tool
- `AGENTS.md` holds rules and gotchas.
- `SKILL.md` holds activation triggers and workflows. It is more reliable than `--help`, which agents try first.
- `llms.txt` is a minimal orientation file.

### 7. Fewer turns
- One post argues that agent-first CLIs are about reducing turns, not about JSON. That means one call returning what the agent needs, and errors that say what to do next.

### 8. Specs and rubrics
- A 98-rule "AI-native CLI" spec with certification levels.
- A 0-3 scoring rubric (`agent-cli`).
- `agent-dx-cli-scale`.

## Relevance to Flap

Flap already has: the pure `tryParse*` returning `Result`, `Flap.Testing` snapshots of help and errors, `skills/flap/SKILL.md`, completions, and generated docs. Not yet checked: JSON help or schema output, structured errors, a `--dry-run` convention, an `--output json` mode. Those are the likely gaps.

## Shipping skills with the tool: packslip

Packslip is a spec for a signed release manifest that mise supports as a backend. It ships agent skills, man pages and completions with a tool's release, so they match the installed version. Read: the announcement post and the mise resources page. Not read: the packslip spec or repo.

### Publisher side
- The manifest is a Sigstore bundle uploaded as a release asset named `packslip.sigstore.json`. It is an in-toto statement listing artifacts (os, arch, url, bin) and `resources`.
- A skill is a directory with `SKILL.md` plus supporting files. The manifest points at it in the repo at the release commit, for example `skill/hk-configure=repo:skills/hk-configure`.
- A GitHub Action (`jdx/packslip@v1`) computes checksums and signs the manifest with the workflow's identity. There is no signing key to manage.
- The CLI spec is a `cli-spec` resource generated from the built binary (`hk usage > hk.usage.kdl`).

### User side
- `mise use -g packslip:github.com/jdx/hk` fetches the skills into the tool's install directory. This does not run the tool.
- `mise skills sync --dir .agents/skills` symlinks the skills into an agent's skill directory, and by default adds those links to `.git/info/exclude`. Linking is opt-in: `skills.auto_sync` is off by default.
- mise runs nothing from a skill, does not mark skill files executable, and excludes symlinks and submodules.
- A verified signature shows who released the skill, not that its instructions suit your project.

### Man pages and completions
- Completions prefer a vendor-supplied file, then a static usage spec, then a generator command.
- Man pages must be real `.1`/`.N` files. mise will not generate them from a spec.

### Relevance to Flap
- Flap already generates help, completions and docs from the command definition, so it could also emit a skill and man pages at release time. Packslip needs these as static files, signed at release.
- `skills/flap/SKILL.md` is for users of the library. The idea here is different: the CLI built with Flap ships its own skill.
- Flap could generate a `SKILL.md` from the command tree, similar to `Docs`. This is an inference; no source describes a parser library doing it.
- The only machine-readable format the sources name is the usage KDL spec. Flap would need to emit it for packslip-style `cli-spec` and completions.
- An `exec` resource that prints a `SKILL.md` needs the user to enable `packslip.exec`. It is unsandboxed, with a 5-second limit and a 4 MiB output cap. Static files avoid that.

## Sources
- [AI Agent CLI (InfoQ)](https://www.infoq.com/articles/ai-agent-cli)
- [Writing CLI tools that AI agents actually want to use](https://dev.to/uenyioha/writing-cli-tools-that-ai-agents-actually-want-to-use-39no)
- [Agentic CLI design: 7 principles](https://dev.to/tumf/agentic-cli-design-7-principles-for-designing-cli-as-a-protocol-for-ai-agents-2c10)
- [Building an AI-agent-friendly CLI: lessons from deployhq-cli](https://dev.to/martakar/building-an-ai-agent-friendly-cli-lessons-from-deployhq-cli-5p3)
- [Designing a CLI for both humans and agents (Alpic)](https://dev.to/alpic/designing-a-cli-for-both-humans-and-agents-4069)
- [Agent-first CLIs are about reducing turns, not JSON](https://dev.to/keyboards_down/agent-first-clis-are-about-reducing-turns-not-json-3ahi)
- [Rewrite your CLI for AI agents (Poehnelt)](https://justin.poehnelt.com/posts/rewrite-your-cli-for-ai-agents/)
- [agent-dx-cli-scale](https://cli-agent-spec.github.io/research/jpoehnelt-skills/)
- [ai-native-cli spec (tessl)](https://tessl.io/registry/skills/github/administrakt0r/AI-Agents-Safe-Coding-Skills/ai-native-cli)
- [agent-cli rubric (tessl)](https://tessl.io/registry/wagneripjr/agent-cli)
- [Agent-Friendly CLI Design (rararulab)](https://rararulab.github.io/yaya/dev/agent-friendly-cli/)
- [CLI design best practices (a2acli)](https://raw.githubusercontent.com/ghchinoy/a2acli/main/docs/CLI_DESIGN_BEST_PRACTICES.md)
- [Top CLI tools for AI agents (Apidog)](https://apidog.com/blog/top-cli-tools-for-ai-agents/)
- [Introducing packslip](https://jdx.dev/posts/2026-09-05-introducing-packslip/)
- [Man pages, completions, and skills (mise)](https://mise.jdx.dev/dev-tools/packslip-resources.html)
- [packslip backend (mise)](https://mise.jdx.dev/dev-tools/backends/packslip.html)
