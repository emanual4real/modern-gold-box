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
    in_code = False
    for raw_line in path.read_text(encoding="utf-8").splitlines():
        line = raw_line.split(";", 1)[0].strip()
        if not in_code:
            if re.match(
                r"^CODE\s+SEGMENT\b",
                line,
                re.IGNORECASE,
            ):
                in_code = True
            continue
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

def parse_omf_ledata(path):
    data = path.read_bytes()
    segments = bytearray()
    offset = 0
    while offset < len(data):
        if offset + 3 > len(data):
            raise ValueError("truncated OMF record header")
        record_type = data[offset]
        length = data[offset + 1] | data[offset + 2] << 8
        end = offset + 3 + length
        if end > len(data):
            raise ValueError("truncated OMF record")
        payload = data[offset + 3:end - 1]
        if record_type == 0xA0:
            segment_index = payload[0]
            if segment_index != 1:
                raise ValueError(
                    f"unexpected LEDATA segment index {segment_index}"
                )
            data_offset = payload[1] | payload[2] << 8
            encoded = payload[3:]
            required = data_offset + len(encoded)
            if required > 65535:
                raise ValueError("OMF code segment exceeds 64 KiB")
            if required > len(segments):
                segments.extend([0] * (required - len(segments)))
            segments[data_offset:required] = encoded
        offset = end
    if not segments:
        raise ValueError("sound object contains no LEDATA records")
    return bytes(segments)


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
            chord_voice = opcode
            while True:
                if cursor + 1 >= len(script_data):
                    return events, cursor + absolute_base
                semitone_byte = script_data[cursor]
                semitone = semitone_byte & 0x7F
                last = bool(semitone_byte & 0x80)
                length = script_data[cursor + 1]
                cursor += 2
                events.append(
                    {
                        "kind": "note",
                        "voice": chord_voice >> 5,
                        "semitone": (
                            None if semitone == 0x7F
                            else semitone
                        ),
                        "length": length,
                    }
                )
                if last:
                    return events, cursor + absolute_base
                chord_voice = script_data[cursor]
                cursor += 1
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
    parser.add_argument(
        "--emit-csharp",
        type=Path,
        help="write the parsed driver image as KrynnSoundDriverData C#",
    )
    parser.add_argument(
        "--driver-object",
        type=Path,
        help="use LEDATA from the assembled TASM object for the full driver image",
    )
    args = parser.parse_args()
    labels, data = parse_data(Path(args.source))
    if args.emit_csharp is not None:
        if args.driver_object is not None:
            image = parse_omf_ledata(args.driver_object)
        else:
            length = max(
                labels[name] + len(payload)
                for name, payload in data.items()
            )
            image = bytearray(length)
            for name, payload in data.items():
                start = labels[name]
                image[start:start + len(payload)] = payload
        values = [f"0x{value:02X}" for value in image]
        rows = [
            "        " + ", ".join(values[index:index + 12]) + ","
            for index in range(0, len(values), 12)
        ]
        output = (
            "namespace ChampionsOfKrynn.Presentation.Audio;\n\n"
            "internal static class KrynnSoundDriverData\n"
            "{\n"
            f"    internal const ushort SpeakerTableOffset = "
            f"0x{labels['soundsA']:04X};\n"
            f"    internal const ushort TandyTableOffset = "
            f"0x{labels['soundsB']:04X};\n"
            f"    internal const ushort SpeakerFrequencyTableOffset = "
            f"0x{labels['freqTableA']:04X};\n"
            f"    internal const ushort TandyFrequencyTableOffset = "
            f"0x{labels['freqTableB']:04X};\n"
            f"    internal const ushort WaveTableOffset = "
            f"0x{labels['waves']:04X};\n\n"
            "    internal static readonly byte[] Image =\n"
            "    [\n"
            + "\n".join(rows)
            + "\n    ];\n}\n"
        )
        args.emit_csharp.parent.mkdir(
            parents=True,
            exist_ok=True,
        )
        args.emit_csharp.write_text(
            output,
            encoding="utf-8",
        )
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
