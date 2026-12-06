#!/usr/bin/env python3
import argparse
import json
import re
from pathlib import Path


def parse_data(path):
    offset = 0
    labels = {}
    data = {}
    current = None
    for raw_line in path.read_text(encoding="utf-8").splitlines():
        line = raw_line.split(";", 1)[0].strip()
        if not line:
            continue
        label_match = re.match(
            r"^([A-Za-z]\w*)\s+(db|dw)\s+(.*)$",
            line,
            re.IGNORECASE,
        )
        if label_match:
            name = label_match.group(1)
            kind = label_match.group(2).lower()
            payload = label_match.group(3)
            labels[name] = offset
            current = name
        else:
            continuation = re.match(
                r"^(db|dw)\s+(.*)$", line, re.IGNORECASE
            )
            if not continuation:
                if line.startswith("InstallSoundTimer:"):
                    break
                continue
            kind = continuation.group(1).lower()
            payload = continuation.group(2)
            name = current

        values = []
        for token in payload.split(","):
            token = token.strip()
            repeated = re.match(
                r"^(\d+)\s+dup\s*\(\?\)$",
                token,
                re.IGNORECASE,
            )
            if repeated:
                values.extend([0] * int(repeated.group(1)))
            elif token == "?":
                values.append(0)
            elif re.match(r"^[0-9A-F]+h$", token, re.IGNORECASE):
                values.append(int(token[:-1], 16))
            elif re.match(
                r"^SIZE\s+TVoice$", token, re.IGNORECASE
            ):
                values.append(48)
            elif token.lower().startswith("offset "):
                values.append(0)
            else:
                raise ValueError(
                    f"Unsupported sound data token: {token}"
                )

        encoded = []
        if kind == "db":
            encoded.extend(value & 0xFF for value in values)
        else:
            for value in values:
                encoded.extend(
                    [value & 0xFF, (value >> 8) & 0xFF]
                )
        data.setdefault(name, []).extend(encoded)
        offset += len(encoded)
    return labels, data


def pointers(values):
    return [
        values[index] | values[index + 1] << 8
        for index in range(0, len(values), 2)
    ]


def decode_first_step(script_data, start, absolute_base):
    cursor = start - absolute_base
    events = []
    steps = 0
    fields = {}
    current_voice_offset = 0
    return_address = None
    while 0 <= cursor < len(script_data) and steps < 64:
        opcode = script_data[cursor]
        cursor += 1
        steps += 1
        if opcode < 0xFA:
            if cursor + 1 >= len(script_data):
                break
            semitone = script_data[cursor] & 0x7F
            last = bool(script_data[cursor] & 0x80)
            length = script_data[cursor + 1]
            cursor += 2
            events.append(
                {
                    "kind": "note",
                    "voice": opcode >> 5,
                    "semitone": (
                        None if semitone == 0x7F
                        else semitone
                    ),
                    "length": length,
                }
            )
            if last:
                return events, cursor + absolute_base
            continue

        if opcode == 0xFA:
            fields.clear()
            events.append({"kind": "clear"})
        elif opcode == 0xFB:
            events.append({"kind": "return"})
            if return_address is None:
                return events, cursor + absolute_base
            cursor = return_address - absolute_base
            return_address = None
        elif opcode == 0xFC:
            if cursor + 1 >= len(script_data):
                break
            resume_address = (
                absolute_base + cursor + 2
            )
            target = (
                script_data[cursor]
                | script_data[cursor + 1] << 8
            )
            cursor = target - absolute_base
            return_address = resume_address
            events.append(
                {"kind": "call", "target": target}
            )
        elif opcode == 0xFD:
            if cursor + 1 >= len(script_data):
                break
            offset = (
                script_data[cursor]
                | script_data[cursor + 1] << 8
            )
            cursor += 2
            current_voice_offset = offset
            fields.clear()
            events.append(
                {"kind": "voice", "offset": offset}
            )
        elif opcode == 0xFE:
            if cursor + 2 >= len(script_data):
                break
            field = script_data[cursor]
            target = (
                script_data[cursor + 1]
                | script_data[cursor + 2] << 8
            )
            cursor += 3
            value_at_field = fields.get(field, 0)
            events.append(
                {
                    "kind": "loop",
                    "field": field,
                    "target": target,
                }
            )
            if value_at_field == 0:
                cursor = target - absolute_base
            else:
                value_at_field -= 1
                fields[field] = value_at_field
                if value_at_field != 0:
                    cursor = target - absolute_base
        elif opcode == 0xFF:
            if cursor + 2 >= len(script_data):
                break
            field = script_data[cursor]
            value = (
                script_data[cursor + 1]
                | script_data[cursor + 2] << 8
            )
            cursor += 3
            fields[field] = value
            events.append(
                {
                    "kind": "set",
                    "field": field,
                    "value": value,
                }
            )
            if field == 0:
                return events, cursor + absolute_base
    return events, cursor + absolute_base


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "source",
        nargs="?",
        default=(
            "origin source/champions-of-krynn/"
            "src/sounddrv.asm"
        ),
    )
    parser.add_argument(
        "--sound",
        type=int,
        choices=range(0, 21),
    )
    args = parser.parse_args()
    labels, data = parse_data(Path(args.source))
    script = data["scripts"]
    base = labels["scripts"]
    result = {
        "script_base": base,
        "script_bytes": len(script),
        "banks": {},
    }
    for bank in ("soundsA", "soundsB"):
        table = pointers(data[bank])
        decoded = []
        sound_ids = (
            [args.sound]
            if args.sound is not None
            else range(len(table) // 4)
        )
        for sound_id in sound_ids:
            voices = []
            for voice in range(4):
                address = table[sound_id * 4 + voice]
                if address == 0:
                    voices.append(None)
                    continue
                events, resume = decode_first_step(
                    script,
                    address,
                    base,
                )
                voices.append(
                    {
                        "address": address,
                        "resume": resume,
                        "events": events,
                    }
                )
            decoded.append(
                {
                    "sound": sound_id,
                    "voices": voices,
                }
            )
        result["banks"][bank] = decoded
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
