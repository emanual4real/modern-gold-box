# Local Agent: Claude Code on Ollama

How to run a separate Claude Code session that uses a local Ollama model
instead of Anthropic's hosted models. Your normal Claude Code session (VS Code
extension or terminal) is not affected.

## What you need

- Ollama 0.14 or later, which serves an Anthropic-compatible
  `/v1/messages` endpoint. Checked with Ollama 0.40.19.
- A model that supports tool calling. Installed models that do:

  | Model                | Base               | Context |
  | -------------------- | ------------------ | ------- |
  | `local-coder:latest` | qwen2.5-coder 14B  | 32k     |
  | `qwen2.5-coder:14b`  | qwen2.5-coder 14B  | 32k     |
  | `qwen3:8b`           | qwen3 8B, thinking | 40k     |

- The Claude Code CLI in the shell you will use. The VS Code extension bundles
  its own copy, which is not on the `PATH`, so install the CLI once:

  ```bash
  npm install -g @anthropic-ai/claude-code
  claude --version
  ```

## 1. Find the Ollama address

Ollama runs on the host, not in the dev container. From inside the container
use `host.docker.internal`; `localhost` does not reach it.

```bash
curl -s http://host.docker.internal:11434/api/version
```

On the host itself, use `http://localhost:11434`.

## 2. Start the session

Set the variables for this one command only, so other Claude Code sessions
keep using Anthropic:

```bash
cd /workspaces/modern-gold-box

ANTHROPIC_BASE_URL=http://host.docker.internal:11434 \
ANTHROPIC_AUTH_TOKEN=ollama \
ANTHROPIC_API_KEY="" \
ANTHROPIC_MODEL=local-coder:latest \
ANTHROPIC_DEFAULT_HAIKU_MODEL=local-coder:latest \
CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC=1 \
claude
```

| Variable | Why |
| --- | --- |
| `ANTHROPIC_BASE_URL` | Sends API requests to Ollama. |
| `ANTHROPIC_AUTH_TOKEN` | Ollama ignores the value, but Claude Code needs one. |
| `ANTHROPIC_API_KEY=""` | Stops a real key in your environment from being used instead. |
| `ANTHROPIC_MODEL` | The main model. |
| `ANTHROPIC_DEFAULT_HAIKU_MODEL` | The model for background tasks, such as titles and summaries. Without it Claude Code asks Ollama for a Haiku model it doesn't have. |
| `CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC` | Turns off telemetry and update checks that would fail or leave the machine. |

To avoid retyping, add an alias to `~/.bashrc`:

```bash
alias claude-local='ANTHROPIC_BASE_URL=http://host.docker.internal:11434 \
  ANTHROPIC_AUTH_TOKEN=ollama ANTHROPIC_API_KEY="" \
  ANTHROPIC_MODEL=local-coder:latest \
  ANTHROPIC_DEFAULT_HAIKU_MODEL=local-coder:latest \
  CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC=1 claude'
```

Do **not** put these variables in `.claude/settings.json` or
`.claude/settings.local.json`. Their `env` block applies to every Claude Code
session in this repository, including the VS Code extension.

## 3. Check it works

In the new session, run `/status` and check that the model is
`local-coder:latest` and the base URL is the Ollama address. Then ask a small
question about the repository, such as "list the projects under src".

You can test the endpoint without Claude Code:

```bash
curl -s http://host.docker.internal:11434/v1/messages \
  -H 'content-type: application/json' \
  -H 'x-api-key: ollama' \
  -H 'anthropic-version: 2023-06-01' \
  -d '{"model":"local-coder:latest","max_tokens":20,
       "messages":[{"role":"user","content":"Reply with exactly: ready"}]}'
```

## Context size

Claude Code's system prompt, tool definitions and `CLAUDE.md` use a large part
of a 32k window before any file is read. Long sessions are compacted often and
lose detail. If the host has the memory, make a variant with a larger window:

```bash
# On the host
cat > Modelfile <<'EOF'
FROM local-coder:latest
PARAMETER num_ctx 65536
EOF
ollama create local-coder-64k -f Modelfile
```

Then use `ANTHROPIC_MODEL=local-coder-64k`. Going past the base model's
trained context can lower quality.

## What to expect

- A 14B quantized model follows multi-step tool use much less reliably than
  hosted Claude models. Give it small, single-file tasks.
- It often skips this project's rules: the `// PORT DEFECT:`,
  `// Unimplemented:` and `// SOURCE DEFECT:` comments with Pascal file and
  line numbers, the tracker step, and tests based on the Pascal source. Review
  its changes before you commit them.
- Hosted-only features, such as web search, artifacts and cloud sessions, do
  not work.

## Delegating from your main session

Your main Claude Code session can also hand small tasks to the local model
without a separate session, using [tools/ask_local.py](tools/ask_local.py).
The model sees only the prompt and the files you attach, and its answer is
printed for the calling session to review.

```bash
# A task with a file, or a 1-based inclusive line range of one
python3 tools/ask_local.py "Translate LoadPic to C#." \
  -f "origin source/champions-of-krynn/src/blit.pas:45-56"

# Standard input as context
git diff | python3 tools/ask_local.py "Review this diff for bugs." --stdin

# Another model, with thinking
python3 tools/ask_local.py "Explain this formula." -f notes.txt -m qwen3:8b --think
```

| Option | Default | Meaning |
| --- | --- | --- |
| `-f PATH[:START[-END]]` | | Attach a file or a line range. Repeatable. |
| `--stdin` | off | Attach standard input. |
| `-m MODEL` | `local-coder:latest`, or `ASK_LOCAL_MODEL` | Model to use. |
| `-n TOKENS` | 1024 | Cap on answer length. |
| `--think` | off | Let a thinking model reason first. Slower: about 35 s for a one-line answer on `qwen3:8b`. |
| `--host URL` | `OLLAMA_HOST`, else tries `host.docker.internal`, `localhost`, `172.17.0.1` | Ollama address. |
| `--system TEXT` | a short "be concise" prompt about this port | Replace the system prompt. |
| `-q` | off | Hide the token and timing line on stderr. |

Exit status: 0 complete answer, 2 bad input or the prompt would overflow the
model's context, 3 answer cut off at the token cap, 4 Ollama unreachable or
failed.

`.claude/settings.json` allows `python3 tools/ask_local.py` to run without a
permission prompt. Claude still asks before compound commands whose other
parts are not allowed.

## Switching back

Close the session. Running plain `claude`, or using the VS Code extension,
uses Anthropic again, because the variables were set only for that one
command.
