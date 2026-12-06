# Original Sound Script Decoding

## Scope

This first pass decodes the script table embedded in
`sounddrv.asm`. It does not execute the original DOS driver and does not
reinterpret `MIDI.DAX` or `SOUND.DAX` driver payloads as native audio.

## Reproduce

```sh
python3 tools/decode_sound_scripts.py --sound 1
```

For the full PC-speaker and Tandy tables:

```sh
python3 tools/decode_sound_scripts.py
```

The original archives were identified without copying them:

- `MIDI.DAX`:
  `5a06d9fc975ab9423d43f63d5cbdb0b02b1658cb5391baf54238ab1e9b1579bd`
- `SOUND.DAX`:
  `7df3bde460feacf8372e01a282b99691d61dfa0a832f2cfd06ce5f39cd4246a5`

## Decoded static observations

- The reconstructed source segment places the embedded script data at
  offset `0x0828`.
- The script region is 2,473 bytes.
- Each bank contains 21 four-voice pointer groups, for 84 voice-script
  pointers per bank.
- Commands 1 through 11 correspond to the live sound-ID rows selected by
  `SoundDrv.ProgramSpeakerVoices` and `ProgramTandyVoices`.
- Script opcodes are recognized as:
  - `0x00..0xF9`: note/chord entry;
  - `0xFA`: clear voice;
  - `0xFB`: return;
  - `0xFC`: call;
  - `0xFD`: select another voice;
  - `0xFE`: loop a voice-field counter;
  - `0xFF`: set a voice field, with field zero ending the tick step.
- The analyzer emits typed first-step events and resume addresses for each
  voice of a selected command.

## Conflicts and unverified behavior

The static table is decodable, but pointer-derived sequences contain unusual
large field offsets and zero-length/control streams. That is expected only in
part because the original routines intentionally reuse the voice structure as
scratch. Before synthesis, the analyzer's addresses need one runtime anchor.

The blocked next experiment is a controlled original-runtime capture:

1. Trigger one known sound command.
2. Capture the selected script address and a few timer-handler voice states.
3. Compare them with `decode_sound_scripts.py --sound <id>`.
4. Repeat for one PC-speaker effect and one Tandy effect.

## Confidence

- **High:** opcode meanings from `sounddrv.asm`, static data extraction, and
  pointer-table structure.
- **Medium:** first-step sequence extraction.
- **Low/unverified:** exact runtime address relocation, envelope/wave table
  execution across repeated ticks, and audible equivalence.

## Smallest next implementation

After the runtime anchor, implement a deterministic `SoundVoice` tick model
and emit PCM sample blocks for MonoGame. Keep DOS driver execution isolated;
load the original DAX payloads through bounded format readers and use the
decoded script semantics rather than executing them.
