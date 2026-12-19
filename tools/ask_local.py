#!/usr/bin/env python3
"""Send one bounded task to the local Ollama model and print its answer.

The local model sees only the prompt and the files passed with --file; it
cannot read the repository or run tools. Its answer is a draft for a reviewer,
not a change to apply unread.

Examples:
    python3 tools/ask_local.py "Summarize this unit's public routines." \
        -f "origin source/champions-of-krynn/src/ITEMS.PAS"
    python3 tools/ask_local.py "Translate DoThing to C#." -f SRC.PAS:120-180
    git diff | python3 tools/ask_local.py "Review this diff for bugs." --stdin

Exit status: 0 complete answer, 2 usage or input error, 3 answer cut off at
--max-tokens, 4 Ollama unreachable or failed.
"""

import argparse
import json
import os
from pathlib import Path
import re
import sys
import time
import urllib.error
import urllib.request

ROOT = Path(__file__).resolve().parents[1]
DEFAULT_MODEL = "local-coder:latest"
DEFAULT_MAX_TOKENS = 1024
CANDIDATE_HOSTS = (
    "http://host.docker.internal:11434",
    "http://localhost:11434",
    "http://172.17.0.1:11434",
)
# Rough figure for code and English; used only to warn before the context
# window overflows, which makes Ollama silently drop the start of the prompt.
CHARS_PER_TOKEN = 3.5

SYSTEM_PROMPT = """\
You are a careful assistant working on a C# (.NET 10) port of the Pascal
source of the 1990 DOS game Champions of Krynn. Answer only what is asked.
Be concise: no preamble, no restating the task, no closing summary. When asked
for code, return only the code in one fenced block unless asked to explain.
If the input does not contain what you need, say so in one line instead of
guessing."""

class InputError(Exception):
    """A --file or --stdin input that cannot be used."""


FILE_SPEC_RE = re.compile(r"^(?P<path>.+?):(?P<start>\d+)(?:-(?P<end>\d+))?$")


def parse_args(argv):
    parser = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter
    )
    parser.add_argument("prompt", nargs="?", default="", help="The task.")
    parser.add_argument(
        "-f",
        "--file",
        action="append",
        default=[],
        metavar="PATH[:START[-END]]",
        help="Attach a file, or a 1-based inclusive line range of it. Repeatable.",
    )
    parser.add_argument(
        "--stdin", action="store_true", help="Attach standard input as context."
    )
    parser.add_argument("-m", "--model", default=os.environ.get("ASK_LOCAL_MODEL", DEFAULT_MODEL))
    parser.add_argument(
        "-n",
        "--max-tokens",
        type=int,
        default=DEFAULT_MAX_TOKENS,
        help=f"Cap on answer length in tokens (default {DEFAULT_MAX_TOKENS}).",
    )
    parser.add_argument("-t", "--temperature", type=float, default=0.2)
    parser.add_argument("--system", help="Replace the default system prompt.")
    parser.add_argument(
        "--think",
        action="store_true",
        help="Let a thinking model (such as qwen3:8b) reason first. Its reasoning is not printed.",
    )
    parser.add_argument("--host", default=os.environ.get("OLLAMA_HOST"), help="Ollama base URL.")
    parser.add_argument("--timeout", type=float, default=600, help="Seconds to wait for the answer.")
    parser.add_argument("-q", "--quiet", action="store_true", help="Do not print stats to stderr.")
    args = parser.parse_args(argv)
    if not args.prompt and not args.stdin:
        parser.error("give a prompt, --stdin, or both")
    if args.max_tokens < 1:
        parser.error("--max-tokens must be positive")
    return args


def read_file_spec(spec):
    path_text, start, end = spec, None, None
    match = FILE_SPEC_RE.match(spec)
    if match and not Path(spec).exists():
        path_text = match["path"]
        start = int(match["start"])
        end = int(match["end"]) if match["end"] else start
    path = Path(path_text)
    if not path.is_absolute():
        path = Path.cwd() / path
    try:
        # Pascal sources are DOS code page text; latin-1 never fails to decode.
        text = path.read_bytes().decode("utf-8", errors="strict")
    except UnicodeDecodeError:
        text = path.read_bytes().decode("latin-1")
    except OSError as error:
        raise InputError(f"cannot read {path_text}: {error.strerror}") from None
    label = display_path(path)
    if start is not None:
        lines = text.splitlines()
        if start < 1 or end < start or start > len(lines):
            raise InputError(f"bad line range in {spec} (file has {len(lines)} lines)")
        end = min(end, len(lines))
        text = "\n".join(lines[start - 1 : end])
        label = f"{label} lines {start}-{end}"
    return label, text


def display_path(path):
    try:
        return str(path.resolve().relative_to(ROOT))
    except ValueError:
        return str(path)


def build_user_message(args):
    parts = []
    for spec in args.file:
        label, text = read_file_spec(spec)
        parts.append(f"=== {label} ===\n{text.rstrip()}\n=== end {label} ===")
    if args.stdin:
        parts.append(f"=== stdin ===\n{sys.stdin.read().rstrip()}\n=== end stdin ===")
    if args.prompt:
        parts.append(args.prompt)
    return "\n\n".join(parts)


def request_json(url, payload=None, timeout=5):
    data = None if payload is None else json.dumps(payload).encode()
    request = urllib.request.Request(
        url, data=data, headers={"Content-Type": "application/json"}
    )
    with urllib.request.urlopen(request, timeout=timeout) as response:
        return json.load(response)


def find_host(explicit):
    hosts = [explicit] if explicit else list(CANDIDATE_HOSTS)
    for host in hosts:
        host = host if host.startswith("http") else f"http://{host}"
        host = host.rstrip("/")
        try:
            request_json(f"{host}/api/version", timeout=3)
            return host
        except (urllib.error.URLError, OSError, ValueError):
            continue
    raise ConnectionError("Ollama is not reachable at " + ", ".join(hosts))


def context_length(host, model):
    try:
        info = request_json(f"{host}/api/show", {"model": model}, timeout=10)
    except urllib.error.HTTPError as error:
        if error.code == 404:
            raise ValueError(f"model {model} is not installed") from None
        raise
    match = re.search(r"^num_ctx\s+(\d+)", info.get("parameters", ""), re.MULTILINE)
    if match:
        return int(match[1])
    for key, value in info.get("model_info", {}).items():
        if key.endswith(".context_length"):
            return int(value)
    return None


def main(argv=None):
    args = parse_args(argv)
    try:
        user_message = build_user_message(args)
    except InputError as error:
        print(f"ask_local: {error}", file=sys.stderr)
        return 2
    system_prompt = args.system if args.system is not None else SYSTEM_PROMPT

    try:
        host = find_host(args.host)
        limit = context_length(host, args.model)
    except (ConnectionError, ValueError, urllib.error.URLError, OSError) as error:
        print(f"ask_local: {error}", file=sys.stderr)
        return 4

    estimate = int((len(system_prompt) + len(user_message)) / CHARS_PER_TOKEN)
    if limit and estimate + args.max_tokens > limit:
        print(
            f"ask_local: prompt is about {estimate} tokens; with --max-tokens "
            f"{args.max_tokens} it exceeds the {limit}-token context of {args.model}. "
            "Send less, such as a line range.",
            file=sys.stderr,
        )
        return 2

    payload = {
        "model": args.model,
        "messages": [
            {"role": "system", "content": system_prompt},
            {"role": "user", "content": user_message},
        ],
        "stream": False,
        "options": {"num_predict": args.max_tokens, "temperature": args.temperature},
    }
    if args.think:
        payload["think"] = True

    started = time.monotonic()
    try:
        result = request_json(f"{host}/api/chat", payload, timeout=args.timeout)
    except urllib.error.HTTPError as error:
        detail = error.read().decode(errors="replace").strip()
        print(f"ask_local: Ollama returned {error.code}: {detail}", file=sys.stderr)
        return 4
    except (urllib.error.URLError, OSError) as error:
        print(f"ask_local: request failed: {error}", file=sys.stderr)
        return 4

    answer = result.get("message", {}).get("content", "")
    print(answer.strip())

    truncated = result.get("done_reason") == "length"
    if not args.quiet:
        print(
            f"[ask_local] {args.model} at {host}: {result.get('prompt_eval_count', '?')} "
            f"prompt tokens, {result.get('eval_count', '?')} answer tokens, "
            f"{time.monotonic() - started:.1f}s",
            file=sys.stderr,
        )
    if truncated:
        print(
            f"[ask_local] answer cut off at {args.max_tokens} tokens; "
            "narrow the task or raise --max-tokens",
            file=sys.stderr,
        )
        return 3
    return 0


if __name__ == "__main__":
    sys.exit(main())
