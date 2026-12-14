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
