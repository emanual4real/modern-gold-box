# Original Sound Script Decoding

## Scope

This pass ports the embedded PC-speaker script table in `sounddrv.asm` to a
deterministic native tick model. It does not execute the original DOS driver and
does not reinterpret `MIDI.DAX` or `SOUND.DAX` driver payloads as native audio.

## Reproduce

```sh
python3 tools/decode_sound_scripts.py --sound 1
```

For the full PC-speaker and Tandy tables:

```sh
python3 tools/decode_sound_scripts.py
```

Regenerate the native driver-image constant after changing the reference
assembly:

```sh
python3 tools/decode_sound_scripts.py \
  --driver-object "origin source/champions-of-krynn/obj/SOUNDDRV.OBJ" \
  --emit-csharp src/ChampionsOfKrynn.Presentation/Audio/KrynnSoundDriverData.cs
```

The assembled 5,728-byte image is bounded generated source data. It contains
the PC-speaker/Tandy script region plus the code tail referenced by some script
envelope and control fields; native execution never calls DOS interrupt code.

The original archives were identified without copying them:

- `MIDI.DAX`:
  `5a06d9fc975ab9423d43f63d5cbdb0b02b1658cb5391baf54238ab1e9b1579bd`
- `SOUND.DAX`:
  `7df3bde460feacf8372e01a282b99691d61dfa0a832f2cfd06ce5f39cd4246a5`

## Decoded static observations

- The reconstructed source segment places the embedded script data at
  offset `0x07F8`. The earlier `0x0828` result counted the 48-byte `TVoice`
  structure declaration before the `CODE` segment.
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
- `SoundDriverPlayer` models the 237 Hz tick, voice fields, script opcodes,
  chord notes, calls, loops, envelopes, and vibrato, then emits 16-bit mono PCM.
- MonoGame consumes PC-speaker commands through `DynamicSoundEffectInstance`.
- Successful 3D movement and ECL sound calls now dispatch source commands 10
  and 11 through that path.

## Conflicts and unverified behavior

The PC-speaker source has an audible idle-voice defect. The auxiliary zero-time
scripts execute after voice zero starts an effect and clear voice zero's
duration. The native player preserves this when
`preserveSpeakerIdleVoiceDefect` is enabled, but skips only those exact idle
scripts by default so movement effects produce PCM.

The native interpreter can read the Tandy bank's linked code-tail addresses,
but its production wave/voice behavior still lacks an original-runtime voice
capture. Production playback is therefore intentionally PC-speaker-only rather
than exposing an unverified Tandy mode.

The next controlled original-runtime comparison should:

1. Trigger one known sound command.
2. Capture the selected script address and a few timer-handler voice states.
3. Compare them with `decode_sound_scripts.py --sound <id>`.
4. Repeat for one PC-speaker effect and one Tandy effect.

## Confidence

- **High:** opcode meanings, 237 Hz scheduling, static PC-speaker data
  extraction, source command routing, and completion of commands 1-11.
- **Medium:** the native waveform/envelope result is source-derived but has not
  been compared with captured original audio or voice states.
- **Low/unverified:** Tandy envelope relocation and audible equivalence.

## Smallest next implementation

The next implementation slice is Tandy relocation and PCM validation, followed
by wiring remaining title, camp, and combat call sites. Keep DOS driver
execution isolated; native playback consumes the decoded script semantics
rather than loading or executing the DOS driver.
