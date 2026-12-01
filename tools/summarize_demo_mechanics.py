#!/usr/bin/env python3
"""Summarize bounded Demo combat snapshots without retaining original assets."""

import argparse
import json
from pathlib import Path


def summarize(path):
    snapshots = []
    end = None
    with path.open(encoding="utf-8") as source:
        for line in source:
            event = json.loads(line)
            if event.get("event") == "demo_24_combat_snapshot":
                snapshots.append({
                    "sequence": event["sequence"],
                    "combatant_count": len(event["combatants"]),
                    "party": sum(
                        combatant["hostile"] == 0
                        for combatant in event["combatants"]),
                    "enemies": sum(
                        combatant["hostile"] != 0
                        for combatant in event["combatants"]),
                    "in_play": sum(
                        combatant["in_play"] != 0
                        for combatant in event["combatants"]),
                    "dead": sum(
                        combatant["status"] == 6
                        for combatant in event["combatants"]),
                    "combatants": [
                        {
                            key: combatant[key]
                            for key in (
                                "creature_id",
                                "class",
                                "status",
                                "in_play",
                                "hostile",
                                "hp",
                                "max_hp",
                                "front_ac",
                                "rear_ac",
                                "thac0",
                                "movement",
                                "combat",
                            )
                        }
                        for combatant in event["combatants"]
                    ],
                })
            elif event.get("event") == "demo_24_end":
                end = {
                    "complete": event["complete"],
                    "checkpoints": event["checkpoints"],
                    "dos_opens": event["dos_opens"],
                    "screen_samples": event["screen_samples"],
                    "call_target_seen": event["call_target_seen"],
                }
    return {"snapshots": snapshots, "end": end}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("trace", type=Path)
    args = parser.parse_args()
    print(json.dumps(
        summarize(args.trace),
        indent=2,
        sort_keys=True))


if __name__ == "__main__":
    main()
