#!/usr/bin/env python3
"""Trace the observed Demo command 0x24 path and screen/resource changes."""

import argparse
import hashlib
from pathlib import Path
import shutil
import struct
import sys
import tempfile
import time
from unittest.mock import patch
import zlib


ROOT = Path(__file__).resolve().parents[1] / "archive" / "COK_Native"
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "native" / "tools"))
from archives import trace_cok_demo_completion as completion
import compare_title_memory as title
import dosboxx_write_probe as probe


CALL_SITES = (0x22e4, 0x22f5, 0x231a, 0x233d, 0x237b, 0x238c, 0x23b1,
              0x23d4, 0x23f7, 0x2408, 0x2429, 0x244c, 0x2470, 0x2475,
              0x247a, 0x247f, 0x2484, 0x2489, 0x24a6, 0x24ca, 0x24df,
              0x24e4, 0x2511, 0x2525, 0x253c, 0x25a2, 0x25c6)
CHECKPOINTS = {0x2288, 0x2460, 0x2559, 0x25cb, 0x4489}
CHECKPOINTS.update(CALL_SITES)
CHECKPOINTS.update(site + 5 for site in CALL_SITES)


def structure_word(debugger, ds, pointer_offset, member_offset):
    pointer = debugger.memory(ds, pointer_offset, 4)
    offset = int.from_bytes(pointer[:2], "little")
    segment = int.from_bytes(pointer[2:], "little")
    address = offset + member_offset
    if (not offset and not segment) or address > 0xfffe or segment * 16 + address + 2 > 0xa0000:
        raise RuntimeError("Demo 0x24 structure pointer is invalid")
    return int.from_bytes(debugger.memory(segment, address, 2), "little")


def branch_state(debugger, ds):
    return {
        "flag_8851": debugger.memory(ds, 0x8851, 1)[0],
        "flag_883e": debugger.memory(ds, 0x883e, 1)[0],
        "field_6d8": structure_word(debugger, ds, 0x4b2c, 0x6d8),
        "field_5c4": structure_word(debugger, ds, 0x4b2c, 0x5c4),
        "field_1cc": structure_word(debugger, ds, 0x4b28, 0x1cc),
        "script_index": int.from_bytes(debugger.memory(ds, 0x4b43, 2), "little"),
    }


def dos_open_stop(debugger, state):
    return (state["ax"] >> 8 == 0x3d and state["ip"] < 0xffff and
            debugger.memory(state["cs"], state["ip"], 2) == b"\xcd\x21")


def describe_call(debugger, state, overlay, image, caller_cs):
    call = debugger.memory(state["cs"], state["ip"], 5)
    if call[:3] != b"\x9a\x25\x00":
        raise RuntimeError("Demo 0x24ca call differs from the observed far call")
    stub_segment = int.from_bytes(call[3:5], "little")
    stub_offset = int.from_bytes(call[1:3], "little")
    stub = debugger.memory(stub_segment, stub_offset, 5)
    result = {"stub": f"{stub_segment:04X}:{stub_offset:04X}",
              "stub_opcode": stub[0], "stub_sha256": hashlib.sha256(stub).hexdigest()}
    target_address = None
    if stub[0] == 0xea:
        target_offset = int.from_bytes(stub[1:3], "little")
        target_segment = int.from_bytes(stub[3:5], "little")
        target_address = target_segment * 16 + target_offset
        if target_address >= 0xa0000:
            raise RuntimeError("Demo 0x24ca target lies outside conventional memory")
        code = debugger.memory(target_segment, target_offset, min(48, 0x10000 - target_offset))
        result.update(target=f"{target_segment:04X}:{target_offset:04X}",
                      target_sha256=hashlib.sha256(code).hexdigest(),
                      overlay_mapping=title.locate_overlay(overlay, code, target_offset),
                      image_mapping=title.locate_overlay(image, code, target_offset))
    elif stub[:2] == b"\xcd\x3f":
        descriptor_offset = 0xa00 + (stub_segment - caller_cs) * 16
        if descriptor_offset < 0 or descriptor_offset + stub_offset + 5 > len(image):
            raise RuntimeError("Demo 0x24ca descriptor lies outside the analysis image")
        descriptor = debugger.memory(stub_segment, 4, 10)
        if (descriptor != image[descriptor_offset + 4:descriptor_offset + 14] or
                stub != image[descriptor_offset + stub_offset:descriptor_offset + stub_offset + 5]):
            raise RuntimeError("Demo 0x24ca overlay descriptor differs from the analysis image")
        file_offset = int.from_bytes(descriptor[:4], "little")
        payload_length = int.from_bytes(descriptor[4:6], "little")
        entry_offset = int.from_bytes(stub[2:4], "little")
        if entry_offset + 11 > payload_length or file_offset + payload_length > len(overlay):
            raise RuntimeError("Demo 0x24ca overlay entry lies outside its payload")
        result.update(descriptor_segment=stub_segment, descriptor_image_offset=descriptor_offset,
                      payload_file_offset=file_offset, payload_length=payload_length,
                      entry_offset=entry_offset, entry_file_offset=file_offset + entry_offset)
    return result, target_address


def loaded_call_target(debugger, details, overlay):
    segment = int.from_bytes(debugger.memory(details["descriptor_segment"], 0x10, 2), "little")
    offset = details["entry_offset"]
    address = segment * 16 + offset
    expected = overlay[details["entry_file_offset"]:details["entry_file_offset"] + 11]
    if not segment or address + len(expected) > 0xa0000 or len(expected) != 11:
        raise RuntimeError("Demo 0x24ca loaded target is out of bounds")
    actual = debugger.memory(segment, offset, len(expected))
    if actual != expected:
        raise RuntimeError(f"Demo 0x24ca loaded target {segment:04X}:{offset:04X} "
                           f"differs from the overlay (sha256 {hashlib.sha256(actual).hexdigest()})")
    return segment, address


def snapshot_combatants(debugger, ds):
    pointer = debugger.memory(ds, 0x609a, 4)
    seen = set()
    result = []
    while pointer != b"\0" * 4 and len(result) < 72:
        offset = int.from_bytes(pointer[:2], "little")
        segment = int.from_bytes(pointer[2:], "little")
        if offset > 0x10000 - 409 or (segment, offset) in seen:
            raise RuntimeError("battle character list has invalid or cyclic pointer")

        seen.add((segment, offset))
        record = debugger.memory(segment, offset, 409)
        combat_pointer = record[0x183:0x187]
        combat = None
        if combat_pointer != b"\0" * 4:
            combat_offset = int.from_bytes(combat_pointer[:2], "little")
            combat_segment = int.from_bytes(combat_pointer[2:], "little")
            if combat_offset > 0x10000 - 22:
                raise RuntimeError("battle combat record pointer is invalid")

            combat = debugger.memory(
                combat_segment,
                combat_offset,
                22)
        hostile = record[0x18A]
        if hostile >= 128:
            hostile -= 256
        result.append({
            "record_address": f"{segment:04X}:{offset:04X}",
            "record_sha256": hashlib.sha256(record).hexdigest(),
            "creature_id": record[0x115],
            "class": record[0x5B],
            "status": record[0x188],
            "in_play": record[0x189],
            "hostile": hostile,
            "hp": record[0x197],
            "max_hp": record[0x62],
            "front_ac": record[0x18D],
            "rear_ac": record[0x18E],
            "thac0": record[0x18C],
            "movement": record[0x198],
            "combat": None if combat is None else {
                "initiative": struct.unpack("<b", combat[3:4])[0],
                "attack_phase": combat[4],
                "movement": combat[6],
                "made_attack": combat[8],
                "facing": combat[9],
                "overkill": combat[14],
                "flank_count": combat[15],
                "turned": combat[16],
                "turn_uses": combat[17],
                "flank_spread": combat[18],
                "non_party_member": combat[19],
                "fleeing": combat[20],
                "ai_stance": combat[21],
            },
        })
        pointer = record[0x17F:0x183]

    if pointer != b"\0" * 4:
        raise RuntimeError("battle character list exceeds 72 records")

    return result


def arm_combat_watches(debugger, ds):
    pointer = debugger.memory(ds, 0x609a, 4)
    seen = set()
    fields_by_segment = {}
    records_by_field = {}
    while pointer != b"\0" * 4:
        offset = int.from_bytes(pointer[:2], "little")
        segment = int.from_bytes(pointer[2:], "little")
        if offset > 0x10000 - 409 or (segment, offset) in seen:
            raise RuntimeError("battle list is invalid while arming watchpoints")

        seen.add((segment, offset))
        record = debugger.memory(segment, offset, 409)
        fields = fields_by_segment.setdefault(segment, [])
        for field_offset in (0x188, 0x189, 0x197):
            address = offset + field_offset
            fields.append((address, record[field_offset]))
            records_by_field[(segment, address)] = {
                "creature_id": record[0x115],
                "class": record[0x5B],
                "field_offset": field_offset,
            }
        pointer = record[0x17F:0x183]

    if pointer != b"\0" * 4 or not fields_by_segment:
        raise RuntimeError("battle list exceeds bounded watch capacity")

    record_segment, fields = max(
        fields_by_segment.items(),
        key=lambda item: len(item[1]))
    debugger.watch_memory_fields(record_segment, fields)
    probe.emit(
        "demo_24_mechanics_watch_armed",
        fields=len(fields),
        segment=f"{record_segment:04X}",
        segments=len(fields_by_segment),
        records=[
            {
                "address": f"{record_segment:04X}:{offset:04X}",
                **records_by_field[(record_segment, offset)],
            }
            for offset, _ in fields
        ])
    return record_segment, fields


def validate_target_code(details, code, overlay):
    offset = details.get("entry_file_offset")
    if offset is not None and code[:11] != overlay[offset:offset + 11]:
        raise RuntimeError("Demo 0x24ca target breakpoint no longer matches the overlay")


def write_sample(path, planes):
    if len(planes) != 4 or any(len(plane) != 8000 for plane in planes):
        raise ValueError("expected four 8000-byte VGA planes")
    palette = ((0, 0, 0), (0, 0, 170), (0, 170, 0), (0, 170, 170),
               (170, 0, 0), (170, 0, 170), (170, 85, 0), (170, 170, 170),
               (85, 85, 85), (85, 85, 255), (85, 255, 85), (85, 255, 255),
               (255, 85, 85), (255, 85, 255), (255, 255, 85), (255, 255, 255))
    rows = bytearray()
    for y in range(200):
        rows.append(0)
        for x in range(320):
            offset, mask = y * 40 + x // 8, 0x80 >> (x % 8)
            index = sum((1 << plane) for plane in range(4) if planes[plane][offset] & mask)
            rows.extend(palette[index])

    def chunk(kind, data):
        return (struct.pack(">I", len(data)) + kind + data +
                struct.pack(">I", zlib.crc32(kind + data)))

    png = (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", 320, 200, 8, 2, 0, 0, 0)) +
           chunk(b"IDAT", zlib.compress(bytes(rows))) + chunk(b"IEND", b""))
    with path.open("xb") as output:
        output.write(png)


def trace_command(debugger, cs, frame_return_ip, overlay, image, caller_cs, caller_ds,
                  seconds, scan_seconds, max_events, fileio_log=None, capture_dir=None):
    descriptor, manager = completion.manager_checkpoints(debugger, caller_cs, image)
    base = cs * 16 + frame_return_ip - 0x39e0
    mappings = [base]
    started = time.monotonic()
    deadline = started + seconds
    next_scan = started + scan_seconds
    active = False
    complete = False
    last_planes = None
    samples = 0
    calls = 0
    opens = 0
    manager_matches = 0
    armed = None
    target_address = None
    target_details = None
    target_seen = False
    within_call = False
    mechanics_watch = None
    for _ in range(max_events):
        if time.monotonic() >= deadline:
            break
        offsets = CHECKPOINTS if active else {0x2288}
        addresses = {address + offset: offset for address in mappings for offset in offsets}
        menu_address = caller_cs * 16 + 0x347
        if (menu_address in addresses or menu_address in manager or
                any(address in addresses for address in manager) or
                (target_address is not None and
                 (target_address in addresses or target_address in manager or target_address == menu_address))):
            raise RuntimeError("0x24, manager and menu checkpoints overlap")
        extras = () if target_address is None else (target_address,)
        requested = (tuple(sorted((*addresses, *manager, menu_address, *extras))), active)
        if requested != armed:
            if debugger.watch is not None:
                debugger.clear_watch()
            title.clear_breakpoints(debugger)
            for address in requested[0]:
                completion.physical_breakpoint(debugger, address)
            if active:
                result = debugger.execute("BPINT 21 3D")
                if "AH=3D" not in result.upper():
                    raise RuntimeError("DOS open breakpoint is unavailable")
            if mechanics_watch is not None and within_call:
                segment, fields = mechanics_watch
                debugger.watch_memory_fields(segment, [
                    (offset, debugger.memory(segment, offset, 1)[0])
                    for offset, _ in fields
                ])
            armed = requested
        debugger.execute("RUN")

        def candidate(state):
            address = state["cs"] * 16 + state["ip"]
            return (address in addresses or address in manager or address == menu_address or
                    address == target_address or
                    (active and dos_open_stop(debugger, state)))

        try:
            state = debugger.stop_candidate(
                candidate, timeout=max(0.1, min(deadline, next_scan) - time.monotonic()))
        except TimeoutError:
            debugger.request("BREAK")
            state = debugger.registers()
            if not candidate(state):
                if active:
                    planes = title.read_vga_planes(debugger)
                    samples += 1
                    code = debugger.memory(state["cs"], state["ip"],
                                           min(48, 0x10000 - state["ip"]))
                    probe.emit("demo_24_screen_sample", sequence=samples,
                               host_elapsed_seconds=round(time.monotonic() - started, 3),
                               instruction=f'{state["cs"]:04X}:{state["ip"]:04X}',
                               overlay_mapping=title.locate_overlay(overlay, code, state["ip"]),
                               image_mapping=title.locate_overlay(image, code, state["ip"]),
                               video=title.summarize_vga_changes(last_planes, planes))
                    if samples <= 2:
                        probe.emit(
                            "demo_24_combat_snapshot",
                            sequence=samples,
                            combatants=snapshot_combatants(debugger, caller_ds))
                    if within_call and capture_dir is not None:
                        write_sample(capture_dir / f"demo-24-sample-{samples:03d}.png", planes)
                    last_planes = planes
                mappings = completion.sample_mappings(debugger, overlay)
                probe.emit("demo_24_mapping_scan", physical_bases=mappings,
                           host_elapsed_seconds=round(time.monotonic() - started, 3))
                next_scan = time.monotonic() + scan_seconds
                continue
        address = state["cs"] * 16 + state["ip"]
        if address in manager:
            if state["es"] == descriptor:
                segment, base = completion.manager_mapping(debugger, descriptor, overlay)
                mappings = [base]
                manager_matches += 1
                if active:
                    probe.emit("demo_24_manager", manager_offset=manager[address],
                               loaded_segment=segment, physical_base=base,
                               host_elapsed_seconds=round(time.monotonic() - started, 3))
            if (within_call and target_details and not target_seen and
                    state["es"] == target_details.get("descriptor_segment")):
                segment, target_address = loaded_call_target(debugger, target_details, overlay)
                probe.emit("demo_24_target_loader", manager_offset=manager[address],
                           loaded_segment=segment, target_physical_address=target_address,
                           host_elapsed_seconds=round(time.monotonic() - started, 3))
            continue
        if address == menu_address:
            raise RuntimeError("reached return-menu call before command 0x24 completed")
        if target_address is not None and address == target_address:
            code = debugger.memory(state["cs"], state["ip"], min(48, 0x10000 - state["ip"]))
            validate_target_code(target_details, code, overlay)
            probe.emit("demo_24_call_target", instruction=f'{state["cs"]:04X}:{state["ip"]:04X}',
                       code_sha256=hashlib.sha256(code).hexdigest(),
                       overlay_mapping=title.locate_overlay(overlay, code, state["ip"]),
                       image_mapping=title.locate_overlay(image, code, state["ip"]),
                       host_elapsed_seconds=round(time.monotonic() - started, 3))
            probe.emit(
                "demo_24_combat_snapshot",
                sequence=0,
                combatants=snapshot_combatants(debugger, caller_ds))
            mechanics_watch = arm_combat_watches(
                debugger,
                caller_ds)
            target_seen = True
            target_address = None
            continue
        if active and dos_open_stop(debugger, state):
            path = debugger.pathname(state["ds"], state["dx"])
            opens += 1
            probe.emit("demo_24_dos_open", sequence=opens,
                       basename=path.replace("/", "\\").split("\\")[-1].upper(),
                       path_sha256=hashlib.sha256(path.encode("cp437")).hexdigest(),
                       access_mode=state["ax"] & 255,
                       host_elapsed_seconds=round(time.monotonic() - started, 3))
            continue
        offset = addresses[address]
        length = 8 if offset == 0x2288 else 3
        actual = debugger.memory(state["cs"], state["ip"], length)
        if actual != overlay[offset:offset + length]:
            probe.emit("demo_24_mapping_invalidated", physical_base=address - offset,
                       overlay_offset=offset, observed_sha256=hashlib.sha256(actual).hexdigest())
            mappings = completion.sample_mappings(debugger, overlay)
            next_scan = time.monotonic() + scan_seconds
            continue
        if state["ds"] != caller_ds:
            raise RuntimeError("Demo 0x24 data segment changed")
        if offset == 0x2288:
            if active or debugger.memory(caller_ds, 0x72e7, 1) != b"\x24":
                raise RuntimeError("unexpected nested or non-0x24 handler entry")
            active = True
            last_planes = title.read_vga_planes(debugger)
            probe.emit("demo_24_entry", branch_state=branch_state(debugger, caller_ds),
                       instruction=f'{state["cs"]:04X}:{state["ip"]:04X}',
                       host_elapsed_seconds=round(time.monotonic() - started, 3),
                       video=title.summarize_vga_changes(last_planes, last_planes))
            continue
        if not active:
            raise RuntimeError("Demo 0x24 checkpoint reached before handler entry")
        if offset == 0x4489 and debugger.memory(caller_ds, 0x72e7, 1) != b"\x24":
            raise RuntimeError("another command returned before 0x24 completion")
        if offset == 0x24ca:
            if within_call:
                raise RuntimeError("nested Demo 0x24ca call")
            within_call = True
            target_details, target_address = describe_call(debugger, state, overlay, image, caller_cs)
            probe.emit("demo_24_call_entry", **target_details,
                       fileio_log_offset=fileio_log.stat().st_size if fileio_log else None,
                       host_elapsed_seconds=round(time.monotonic() - started, 3))
        elif offset == 0x24cf:
            if not within_call:
                raise RuntimeError("Demo 0x24ca returned without its entry checkpoint")
            within_call = False
            target_address = None
            if debugger.watch is not None:
                debugger.clear_watch()
            mechanics_watch = None
            probe.emit("demo_24_call_return",
                       fileio_log_offset=fileio_log.stat().st_size if fileio_log else None,
                       host_elapsed_seconds=round(time.monotonic() - started, 3))
        planes = title.read_vga_planes(debugger)
        calls += 1
        probe.emit("demo_24_checkpoint", sequence=calls, overlay_offset=offset,
                   instruction=f'{state["cs"]:04X}:{state["ip"]:04X}',
                   script_index=int.from_bytes(debugger.memory(caller_ds, 0x4b43, 2), "little"),
                   host_elapsed_seconds=round(time.monotonic() - started, 3),
                   video=title.summarize_vga_changes(last_planes, planes))
        last_planes = planes
        if offset == 0x4489:
            complete = True
            break
    probe.emit("demo_24_end", entered=active, complete=complete, checkpoints=calls,
               dos_opens=opens, screen_samples=samples, manager_matches=manager_matches,
               call_target_seen=target_seen,
               host_elapsed_seconds=round(time.monotonic() - started, 3),
               limitation="DOS open attempts and sampled VGA changes do not identify every resource "
                          "or prove the screen depicts battle; debugger pauses perturb timing.")
    if not complete:
        raise RuntimeError("Demo command 0x24 did not reach its return checkpoint")


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game_dir", type=Path, help="GAME directory containing COK")
    parser.add_argument("--time-limit", type=int, default=1500)
    parser.add_argument("--watch-seconds", type=int, default=1200)
    parser.add_argument("--scan-seconds", type=int, default=20)
    parser.add_argument("--max-events", type=int, default=20000)
    parser.add_argument("--fileio-log", type=Path, help="new local DOSBox-X file-I/O log")
    parser.add_argument("--capture-samples", type=Path,
                        help="existing external directory for temporary scene PNGs")
    args = parser.parse_args(argv)
    if not (1 <= args.time_limit <= 1800 and 1 <= args.watch_seconds <= 1500 and
            1 <= args.scan_seconds <= 300 and 1 <= args.max_events <= 20000):
        parser.error("limits are out of range")
    source = args.game_dir.resolve()
    names = ("START.EXE", "GAME.OVR", "TITLE.DAX", "PIC2.DAX", "ECL2.DAX")
    if not source.is_dir() or not all((source / "COK" / name).is_file() for name in names):
        parser.error("GAME directory is missing a required COK input file")
    fileio_log = args.fileio_log.resolve() if args.fileio_log else None
    capture_dir = args.capture_samples.resolve() if args.capture_samples else None
    for path in (fileio_log, capture_dir):
        if path is not None and (path.is_relative_to(ROOT.parent) or path.is_relative_to(source)):
            parser.error("logs and temporary captures must be outside the repository and game directory")
    if fileio_log is not None and fileio_log.exists():
        parser.error("file I/O log must not already exist")
    if capture_dir is not None and not capture_dir.is_dir():
        parser.error("capture directory must already exist")
    try:
        inputs = {name: (source / "COK" / name).read_bytes() for name in names}
        image = (ROOT / "evidence" / "static" / "START-unpacked-analysis.exe").read_bytes()
        probe.emit("demo_24_input_identity",
                   sha256={name: hashlib.sha256(data).hexdigest() for name, data in inputs.items()},
                   analysis_image_sha256=hashlib.sha256(image).hexdigest(),
                   modification="none; only Demo key injected")
        context = {}
        original_graphics = title.trace_first_demo_graphics
        original_post_skip_poll = title.trace_post_skip_poll
        original_first_wait = title.trace_first_wait

        def graphics(debugger, caller_cs, caller_ds, *rest, **kwargs):
            context.update(caller_cs=caller_cs, caller_ds=caller_ds)
            return original_graphics(debugger, caller_cs, caller_ds, *rest, **kwargs)

        def handler(debugger, cs, frame_return_ip, initial_planes, overlay, **unused):
            trace_command(debugger, cs, frame_return_ip, overlay, image,
                          context["caller_cs"], context["caller_ds"],
                          args.watch_seconds, args.scan_seconds, args.max_events,
                          fileio_log=fileio_log, capture_dir=capture_dir)
            context["complete"] = True

        def post_skip_to_demo(debugger, overlay, image):
            state, frames, planes, head, tail = original_post_skip_poll(
                debugger,
                overlay,
                image)
            caller_cs, caller_ip = title.post_skip_menu_caller(
                debugger,
                state,
                frames,
                head,
                tail)
            title.inject_bios_key(debugger, 0x2064)
            title.clear_breakpoints(debugger)
            debugger.execute(f"BP {caller_cs:04X}:{caller_ip:04X}")
            debugger.execute("RUN")
            selected = debugger.stop_candidate(
                lambda value:
                    (value["cs"], value["ip"]) ==
                    (caller_cs, caller_ip),
                timeout=30)
            if selected["ax"] & 0xFF != 0x44:
                raise RuntimeError(
                    "post-skip menu did not return Demo selection")

            frame_cs = context["title_cs"]
            graphics_call = debugger.memory(frame_cs, 0x794, 5)
            if graphics_call[:3] != b"\x9a\xe7\x10":
                raise RuntimeError(
                    "post-skip Demo graphics call differs: " +
                    graphics_call.hex())

            graphics_cs, graphics_ip = title.far_call_target(
                graphics_call)
            context["caller_cs"] = caller_cs
            context["caller_ds"] = selected["ds"]
            original_graphics(
                debugger,
                caller_cs,
                selected["ds"],
                graphics_cs,
                graphics_ip,
                overlay,
                image,
                copy / "COK",
                capture_frame=True,
                trace_script=True)
            return state, frames, planes, head, tail

        def first_wait(debugger, frame_cs, frame_ip, condition, image):
            context["title_cs"] = frame_cs
            return original_first_wait(
                debugger,
                frame_cs,
                frame_ip,
                condition,
                image)

        with tempfile.TemporaryDirectory(prefix="cok-demo-24-") as directory:
            copy = Path(directory) / "GAME"
            shutil.copytree(source, copy)
            if any((copy / "COK" / name).read_bytes() != data for name, data in inputs.items()):
                raise RuntimeError("temporary copy differs from observed inputs")
            with patch.object(title, "trace_first_demo_graphics", graphics), \
                 patch.object(title, "trace_demo_script", handler), \
                 patch.object(title, "trace_post_skip_poll", post_skip_to_demo), \
                 patch.object(title, "trace_first_wait", first_wait):
                probe.run(copy, ["cd \\COK", "START.EXE"], time_limit=args.time_limit,
                          trace_fn=lambda debugger, target_name, offset, metrics: title.trace_title(
                              debugger, title.decode_candidates(inputs["TITLE.DAX"]), [],
                              overlay=inputs["GAME.OVR"], image=image,
                              trace_consumer=True,
                              trace_wait="bios-enter", trace_post_skip=True,
                              game_copy=copy), fileio_log=fileio_log)
        if not context.get("complete"):
            raise RuntimeError("guest exited before the Demo 0x24 trace completed")
    except (OSError, ValueError, RuntimeError, ConnectionError, TimeoutError) as error:
        print(f"COK Demo 0x24 trace failed: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
