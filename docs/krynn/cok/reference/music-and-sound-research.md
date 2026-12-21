# Music and sound research

How *Champions of Krynn* makes music and sound under DOS, what the port
already does with it, and a research plan for getting the rest out of the
original files. This is a research document. It tracks no routine status:
that stays in [pascal-routine-mapping.csv](../pascal-routine-mapping.csv) and
[port-status.md](../pending/port-status.md).

Facts below cite the Pascal and assembly source. Statements marked
**Hypothesis** come from looking at the decoded data and still need proof.

## Summary

The game has two separate audio systems:

| System | Units | Data | Used for | Devices |
|---|---|---|---|---|
| Sound effects | `sounddrv.pas`, `sounddrv.asm` | Scripts compiled into `sounddrv.asm` itself | Every in-game sound: hits, misses, spells, damage, doors | PC speaker, Tandy SN76496 |
| Title music | `sndload.pas`, `sndload.asm` | `MIDI.DAX` (5 drivers), `SOUND.DAX` (1 score) | The title screen and credits only | CMS, Roland, AdLib, Tandy, PC speaker |

The sound effects are well understood and the PC-speaker half is already
ported. The title music is not: the score format and the driver are
undocumented code by Electronic Arts, linked in as a binary from `MIDI.DAX`.
Most of the open research is there.

## Where the audio lives

### Sound-mode selection

`gameboot.pas:194-201` reads the second line of `KRYNN.CFG` into
`GDVars.soundMode`:

| Letter | Constant | Value | `MIDI.DAX` block (`soundMode + 1`) |
|---|---|---|---|
| `C` | `GameBoot.SOUND_CMS` | 0 | 1 |
| `R` | `GameBoot.SOUND_ROLAND` | 1 | 2 |
| `A` | `GameBoot.SOUND_ADLIB` | 2 | 3 |
| `T` | `C_Sound.TANDY` | 3 | 4 |
| `P` | `C_Sound.SPEAKER` | 4 | 5 |
| other | `C_Sound.OFF` | 5 | none |

The shipped `KRYNN.CFG` selects `T`.

In-game effects only have two outputs. `SoundCommand`
(`sounddrv.pas:52-74`) plays commands 2-12 on the Tandy voices in Tandy mode
and on the PC speaker in **every other mode**, so a player who picks CMS,
Roland or AdLib hears the title music on that card and the PC speaker for
the rest of the game.

### Sound effects: `sounddrv`

- `sounddrv.asm:1-12` describes the driver. It speeds the PIT up to about 237
  ticks a second (reload `13B1h`, line 414) and plays two banks of four
  voices: bank A on the PC speaker through PIT channel 2 and port `61h`,
  bank B on the Tandy chip at port `C0h`.
- A sound is one script per voice: notes and opcodes, a pitch slide, vibrato
  from the `waves` table, and a volume envelope. The tables are `soundsA`,
  `soundsB`, `freqTableB`, `waves` and `scripts` (`sounddrv.asm:161-260`).
- The command numbers are in `gdconsts.pas:455-468`: `sndSilence` 0,
  `sndOutputOn` 1, `defaultSpellSound` 2, `damageSnd` 3, `soundIds` 4-14,
  `sndStop` 255.
- Callers: `cbtacts.pas`, `cbtmap.pas`, `charhlp.pas:1269-1271`,
  `explore.pas`, `eclvm.pas` (ECL sound opcodes near lines 923-992,
  1743-1746, 2137), and the silence/output-on bracket around picture loads in
  `daxio.pas:340-363`.

Because the scripts are source, extracting them needs no reverse
engineering. `tools/decode_sound_scripts.py` already parses the data out of
`sounddrv.asm`.

### Title music: `sndload`

`intro.pas:99-104` is the only place that plays music:

```pascal
if GDVars.soundMode <> C_Sound.OFF then begin
  SndLoad.LoadMidiDriver(GDVars.soundMode);   { MIDI.DAX block soundMode + 1 }
  SndLoad.InstallTimer;
  SndLoad.LoadSound(1, 2);                    { SOUND.DAX block 1 into slot 2 }
  SndLoad.PlaySound(2);
end;
```

`FinishIntroduction` (`intro.pas:41-51`) stops it with `DriverCommand` and
`ShutdownSound`; `gameio.pas:63-70` does the same on exit.

The calling convention is in `sndload.asm`:

| Call | Registers | Meaning |
|---|---|---|
| Timer tick (`timerHandler`) | `AH = 0` | Run one driver tick |
| `DriverDispatch(seg)` | `AH = 1`, `CX = score segment` | Start the score at `seg:0000` |
| `DriverCommand` | `AH = 2` | Stop |

All three make a far call to `driverEntryPtr`, offset 0 of the loaded driver.
`InstallTimer` sets PIT channel 0 to a reload of `5555h`, about 54.6 Hz
(1,193,182 / 21,845), and chains the BIOS handler every third tick.
`inDriverTick` keeps a slow tick from being re-entered. The driver loads at
a paragraph boundary (`sndload.pas:72-80`) and the score likewise at offset 0
of its own segment (`sndload.pas:94-106`), so both use segment-relative
offsets.

The credits name the composer and the driver's author (`intro.pas:82-85`):
"Musical Score: John Halbleib", "Musical Driver: Electronic Arts".

## What the data files contain

Decoded with the same RLE as `DaxArchiveCodec`, from a read-only copy of
the shipped files:

| Entry | Decoded bytes | Notes |
|---|---|---|
| `MIDI.DAX` 1 (CMS) | 2,045 | |
| `MIDI.DAX` 2 (Roland) | 889 | Contains `*ELECTRONIC ARTS*` |
| `MIDI.DAX` 3 (AdLib) | 2,151 | |
| `MIDI.DAX` 4 (Tandy) | 1,617 | Descending word table from offset 26 (`03FA, 03C0, 038A, ...`) |
| `MIDI.DAX` 5 (Speaker) | 1,066 | |
| `SOUND.DAX` 1 | 14,064 | The title score; the archive holds no other entry |

Every driver starts with six near jumps (`E9 xx xx`). Since `sndload.asm`
only calls offset 0, entry 0 is presumably the `AH` dispatcher.

**Hypotheses to confirm:**

- The score in `SOUND.DAX` 1 does not depend on the device: one file feeds
  all five drivers, and each driver maps its voices and notes to its own
  hardware.
- The Roland driver's `*ELECTRONIC ARTS*` string is MT-32 display text sent by
  SysEx, as in other EA titles of the period.
- The descending word table in the Tandy driver is a note-divisor table, as
  `freqTableB` is in `sounddrv.asm`.
- The driver is EA's in-house music driver, not Miles AIL. The
  *Dark Queen of Krynn* tree under `origin source/` uses AIL2, so its code
  cannot be assumed to explain these files.

## What the port already has

| Piece | Where | State |
|---|---|---|
| DAX extraction of drivers and the score | `DaxAudioCatalog` (`src/ChampionsOfKrynn.Formats/Presentation/`) | Bytes only |
| Command gating and active state | `SoundCommandSession`, `ISoundCommandSink` (`src/ModernGoldBox.Emulation/Audio/Effects/`) | Partial |
| Effect-script interpreter to PCM | `SoundDriverPlayer`, `SoundDriverImage` (`src/ModernGoldBox.Emulation/Audio/Effects/`); the game's scripts in `KrynnSoundDriverData` (`src/ChampionsOfKrynn.Audio/`) | Bank A on `PcSpeakerDevice`, bank B on `TandySoundDevice`; not yet compared with the original |
| Sound-card choice | `SoundCard` (`src/ChampionsOfKrynn.Audio/`) | CMS, AdLib, Tandy, PC speaker, Off |
| MonoGame output | `MonoGameSoundCommandSink` | Plays commands 2-12 from an 8-second PCM render |
| Original game with audio capture | `tools/run_original_game.py --audio-capture` | Raw SDL PCM, 44.1 kHz stereo |

`SoundMode` in the port has only `Off`, `PcSpeaker` and `Tandy`.

## Research plan

Work in this order. Each step gives evidence for the next.

### 1. Reference recordings from the original game

Goal: hear exactly what each device should produce before writing any
playback code.

1. Run the original through `tools/run_original_game.py` with each
   `KRYNN.CFG` sound letter (`P`, `T`, `A`, `R`, `C`) on a disposable copy
   of the game.
2. Record the title music and a fixed set of in-game effects for each mode.
   Use `--audio-capture` for mixed PCM.
3. Use DOSBox-X's device-level captures where they exist:
   - Roland mode writes MIDI to the MPU-401. DOSBox-X can record MIDI output
     to a `.mid` file, which yields the music as **MIDI events**, not audio.
     This is likely the shortest way to get a readable transcription.
   - AdLib mode writes OPL registers. DOSBox-X can record OPL output
     (`.dro`), giving the exact register stream to replay through an OPL
     emulator.
   - Check whether the DOSBox-X version in the devcontainer can log Tandy
     SN76496 writes (for example to VGM). If not, the PCM capture is the
     reference.
4. Keep all recordings outside the repository; they are derived from
   copyrighted data. Record in `evidence/` only the commands, settings,
   hashes and observations needed to reproduce them.

#### Results, 2026-12-19 (DOSBox-X 2026.10.01, headless)

On a scratch copy of the game with line 2 of `KRYNN.CFG` changed, run as:

```sh
SDL_VIDEODRIVER=dummy SDL_AUDIODRIVER=dummy dosbox-x -noconfig -noautoexec \
  -nopromptfolder -nomenu -fastlaunch -time-limit 180 \
  -set "dosbox captures=<outside the repo>" -set "mixer rate=44100" \
  -c "mount c <scratch copy>/GAME" -c "c:" -c "cd \COK" \
  -c "dx-capture /O /A START.EXE"
```

- **AdLib (`A`): works.** `DX-CAPTURE /O /A` wrote a DRO v2 OPL log
  (2,815 register writes over 42,270 ms) and a WAV. The title music plays
  from about 3 s to 46 s after launch; from about 89 s, square-wave bursts
  follow, consistent with the in-game PC-speaker effects that
  `sounddrv.pas:66-70` selects in AdLib mode.
- **Roland (`R`) as a `.mid`: not possible headless.** `DX-CAPTURE` has no
  MIDI switch, the Z: drive has no capture command, and there is no
  setting that starts recording at launch. Raw MIDI capture is only the
  `mapper_caprawmidi` hotkey or the Capture menu ("Record MIDI output"),
  which needs a display and a launch without `-nomenu`.
- **Roland through FluidSynth: not captured.** With `mididevice=fluidsynth`
  DOSBox-X's FluidSynth plays through its own PulseAudio output, not the
  DOSBox-X mixer, so the WAV capture was silent.

Open questions this answers: tempo and length of the title piece; whether
it loops; whether all five drivers play the same notes; what in-game
effects sound like in CMS/Roland/AdLib mode (expected: PC speaker).

### 2. Tandy sound effects

Goal: close the remaining in-game effect gap, which needs no reverse
engineering.

1. Read `updateTandy` and `ProgramTandyVoices` in `sounddrv.asm`
   (from line 584 and line 948) and `freqTableB`.
2. Implement SN76496 tone and attenuation output in `SoundDriverPlayer`
   (an emulation of the chip's three tone channels and noise channel, written
   from its documented behavior).
3. Compare with the step 1 Tandy recordings.

Done 2026-12-19, except step 3 (see "Tandy" below).

### 3. Reverse engineer the music driver and score

Goal: a written specification of the `SOUND.DAX` score format.

1. Disassemble each driver from offset 0 with `ndisasm -b16`, which is in the
   devcontainer. Keep the disassembly outside the repository; record findings
   in prose and with offsets.
2. Start with the simplest drivers, the PC speaker (block 5) and Tandy
   (block 4): their port writes (`42h`/`61h`, `C0h`) are already familiar
   from `sounddrv.asm`. Find:
   - the `AH` dispatcher at entry 0;
   - how function 1 stores `CX` and starts reading the score;
   - the tick routine (function 0): how it advances time, reads events and
     turns them into notes.
3. From the score reader, write down the format of `SOUND.DAX` 1: header,
   tracks or voices, the event encoding, delta times, loop and end markers.
   The first bytes (`7D 00 00 01 01 01 01 01 ...`) look like a header with
   per-voice values.
4. Check the format against the AdLib and Roland drivers: the same reader
   with different output code supports the device-independent hypothesis.
5. Write a small synthetic score for `fixtures/` (no original data) that
   exercises each event type, for tests.

#### Running the original driver (2026-12-19)

By the user's decision, the port runs the original driver from `MIDI.DAX`
rather than waiting for a native score player. This is emulation, not a
native implementation (see [cok-dkk-comparison.md](../../dkk/cok-dkk-comparison.md),
music and sound row), so it lives in `ModernGoldBox.Emulation`:

- `Cpu8086`: a real-mode 8086 interpreter with ports sent to an `IPortBus`.
  BCD adjustment, interrupts, HLT, WAIT and the coprocessor escapes fault
  instead of running; none of them is on the AdLib driver's code path.
- `ResidentSoundDriver`: the `SndLoad` convention. The driver goes at offset
  0 of its own segment, each sound at offset 0 of its slot's segment, and
  every call is a far call to offset 0 with `AH` = 0 (tick), 1 (play,
  `CX` = sound segment) or 2 (stop). The caller calls `Tick` at
  `TicksPerSecond`, 54.62 Hz; there is no INT 8.
- `OplPortRecorder`: latches the register at `388h` and records each value
  written to `389h` with its tick.

What the AdLib driver (block 3) does, read from its code:

- Entry 0 at `035Bh` dispatches on `AH` through a three-word table at
  `0355h`: tick `03EEh`, play `0376h`, stop `03E3h`.
- Play saves the sound segment, reads a start offset from the score's first
  word (stored as both the read position and the loop point), copies nine
  channel bytes from score offset 22h, silences the chip and sets
  instruments.
- The score is a MIDI-like stream: status bytes `80h` (note off), `90h` (note
  on, velocity 0 = off), `C0h` (program), `E0h` (pitch bend), running status,
  a delay byte after each event in ticks, and `FC` *n*: `FC 80` loops to the
  start, any other *n* ends playback. `SOUND.DAX` 1 ends with `FC 81`, so the
  title piece plays once.
- The driver writes only ports `388h`/`389h`, uses busy-wait loops for the
  AdLib's write delays, and makes no BIOS or DOS calls.

Comparison with the step 1 AdLib capture (scratch program, data kept outside
the repository):

- The emulated register file equals DOSBox-X's opening register snapshot
  (70 registers) after the driver's initialisation.
- After that, **1,872 consecutive register changes match exactly** in
  register and value, ending where the capture shows the driver's stop
  routine (`FinishIntroduction` ending the title sequence at 42.3 s). DOSBox-X
  omits writes that do not change a register, so the comparison drops those
  on the emulated side too.
- Timing: every matched write is within 5.7 ms of the capture, under one
  18.3 ms driver tick.
- Left to run, the score lasts about 144 s (7,861 ticks) before `FC 81`.

Tests (`tests/ModernGoldBox.Emulation.Tests`) use hand-assembled 8086 code
and a synthetic driver; they contain no game data.

#### OPL2 synthesis and playback (2026-12-19)

The title music now plays in the MonoGame shell:

- `Ym3812` (`ModernGoldBox.Emulation/Audio/Opl/`) is a C# port of the OPL2
  parts of [ymfm](https://github.com/aaronsgiles/ymfm) by Aaron Giles, at
  commit `7c14828`, under its BSD 3-Clause licence: the notice is in the
  source file and in `YMFM-LICENSE.txt` beside it. Only the YM3812 is kept;
  its timers, IRQ and CSM key-on are not emulated, which the music driver
  does not use. It runs at the AdLib clock over 72, 49,716 Hz.
- `AdLibPortBus` connects the driver's `OUT 388h/389h` to the chip, and
  `AdLibDevice` presents both as an `IMusicDevice`. `MusicDriverPlayer`
  ticks the driver every device rate / 54.62 samples (about 910.2 for the
  OPL2) and resamples linearly to the output rate.
- `MonoGameTitleMusic` streams it at 44.1 kHz. `MonoGameTitleSequence`
  starts it with the introduction and on every restart, and stops it where
  `FinishIntroduction` would (`intro.pas:44-46`). `Program.cs` loads
  `MIDI.DAX` block soundMode + 1 (3 for AdLib) and `SOUND.DAX` entry 1 from
  the `--title-archive` folder.

Rendering speed: 150 s of music in about 4.5 s on the devcontainer.

Compared with the DOSBox-X AdLib recording from step 1 (DOSBox-X uses its
own OPL emulator, not ymfm, so this checks the result, not bit-exactness):
the 20 ms loudness envelope correlates at 0.933 over 40 s, and the strongest
pitch in each 100 ms window is in the same FFT bin in 297 of 399 windows,
an octave apart in 10 more.

Still missing:

1. The exit path (`gameio.pas:63-70`) has no music to stop: the port's title
   sequence always ends through `FinishIntroduction`'s equivalent first.
2. `KRYNN.CFG` sound letters are not read; the card comes from the
   `sound.device` setting instead (below). The Roland music driver still
   needs its own device model and capture.
3. Listening on real AdLib hardware, or a recording of one, to confirm the
   chip emulation by ear.

### 4. Native music playback

Goal: play the title music in the MonoGame shell without executing original
code.

1. Add a score parser in `ChampionsOfKrynn.Formats`, bounded like
   `DaxArchiveCodec`, with round-trip tests on synthetic fixtures.
2. Add a deterministic score sequencer, ticking at the source's 54.6 Hz,
   that produces device-neutral note events.
3. Back ends, best first:
   - **AdLib/OPL2**: render the driver's register writes through an OPL
     emulator. Closest to how most players heard it. Check the emulator's
     licence before adopting it.
   - **General MIDI / Roland**: send events to a software synthesizer with a
     SoundFont. MT-32 accuracy needs an MT-32 emulator and the user's own
     ROMs; treat that as optional.
   - **PC speaker and Tandy**: reuse the synthesis in `SoundDriverPlayer`.
4. Add the matching `SoundMode` values and map `KRYNN.CFG` letters as
   `gameboot.pas:194-201` does.
5. Comment any difference from the driver's timing or voice allocation as a
   `PORT DEFECT` with the driver offset, as the source has no Pascal lines
   for it.

#### PC-speaker music (2026-12-19)

`MIDI.DAX` block 5 is the speaker driver. It uses only PIT channel 2 and
port 61h: control word `B6h` (channel 2, low then high byte, mode 3), the
note's count on port 42h, and bits 0 and 1 of port 61h. It plays one voice
and rests by loading a count of 1, a tone far above hearing.

`PcSpeakerDevice` (`ModernGoldBox.Emulation/Audio/Speaker/`) models that:
a square wave of 1,193,182 / count Hz while both bits are set, averaged over
each output sample, then a 20 Hz DC-blocking high-pass, as a speaker cone
cannot hold a steady offset. It runs at the output rate, so the player does
not resample. Control words for channels 0 and 1, and PIT modes other than
the square wave and rate generator, are not modelled; the driver does not
use them.

The real driver ran the whole score without a fault; 150 s render in 0.24 s.
Compared with DOSBox-X recording the game with `P` in `KRYNN.CFG` (70 s,
aligned at a 3.56 s offset): the loudness envelope correlates at 0.827, and
the strongest pitch is in the same FFT bin in 352 of 379 windows, an octave
apart in 1 more. The port is 1.74 times louder; the level is a free choice
(`amplitude`, default 20,000).

#### Choosing the card

`sound.device` in `appsettings.json`, or `--sound-device` on the command
line, picks the card as `KRYNN.CFG` line 2 does (`gameboot.pas:194-201`):

| Value | `soundMode` | Music driver | Effects |
|---|---|---|---|
| `AdLib` (default) | 2 | `MIDI.DAX` block 3, `Ym3812` | PC speaker |
| `Cms` | 0 | `MIDI.DAX` block 1, `CmsDevice` | PC speaker |
| `Tandy` | 3 | `MIDI.DAX` block 4, `TandySoundDevice` | Tandy |
| `PcSpeaker` | 4 | `MIDI.DAX` block 5, `PcSpeakerDevice` | PC speaker |
| `Off` | 5 | none | none |

Effects go to the speaker in every mode but Tandy (`sounddrv.pas:66-70`).
`Roland` is a known name but is refused as not implemented yet.

#### Tandy (2026-12-19)

`TandySoundDevice` (`ModernGoldBox.Emulation/Audio/Tandy/`) models the
Tandy 1000's SN76496 at port C0h: three square-wave tone channels of
3,579,545 / (32 N) Hz and a noise channel, each with a four-bit attenuation
in 2 dB steps. Like the speaker it averages over each output sample and then
removes DC with a 20 Hz high-pass. The noise shift register's length and
taps follow MAME's SN76496 model; MAME's NCR 8496 settings render the title
music identically, so the music does not tell them apart.

`MIDI.DAX` block 4, the Tandy music driver, writes only to port C0h and
runs unchanged on the 8086 host. Compared with DOSBox-X recording the game
with `T` in `KRYNN.CFG` and `speaker tandy=on` (70 s, 3.56 s offset): the
loudness envelope correlates at 0.813 and the strongest pitch is in the same
FFT bin in 366 of 392 windows, an octave apart in 1. The port is 0.81 times
as loud. 150 s render in about 1 s.

The in-game effects play bank B of `sounddrv.asm` on the same device,
following `updateTandy` (lines 584-649): each tick sends every voice's
divisor bits 6-15 as the count and the inverted top four bits of its level
as the attenuation. They have not been compared with the original.

Writing the Tandy path found that the effects player had been reading
`sounddrv.asm`'s scripts at the wrong addresses. The tables and scripts hold
linked addresses, 120h past the object's first byte (the SoundDrv unit's own
code comes first in the segment), and the player read them as object
offsets: it played envelope tables as scripts, so six of the eleven speaker
effects were silent and the rest wrong. The earlier "idle-voice source
defect" was a product of that misreading; the real idle script sets only its
own voice's level and ticks, and the option that worked around it is gone.
The interpreter now also follows the asm in the details listed in the
`ProgramSpeakerVoices` row of `docs/krynn/cok/pascal-routine-mapping.csv`.

#### CMS / Game Blaster (2026-12-19)

`CmsDevice` (`ModernGoldBox.Emulation/Audio/Cms/`) is the Creative Music
System card: two Philips SAA1099 chips (`Saa1099`) at 220h-223h, data then
address for each chip, clocked at 7,159,090 Hz. A channel with frequency N
and octave O sounds clock × 2^O / (512 × (511 − N)) Hz. The chip model is
written from the datasheet; the details it leaves open (how noise mixes
into a channel, the envelope's step sequence, the noise polynomial) follow
MAME's `saa1099.cpp`. The card is stereo and is summed to mono.

`MIDI.DAX` block 1 writes only to 220h-223h and never reads. It uses
amplitudes, frequencies, octaves, the tone and noise enables, the noise
settings and register 1Ch (1 to start, 2 to reset on stop); it never uses
the envelope generators, which are modelled but checked only by synthetic
tests. Compared with DOSBox-X recording the game with `C` in `KRYNN.CFG`
and `sblaster sbtype=gb` (70 s, 3.56 s offset; table below): the loudness
envelope matches, and where the strongest pitch differs it is mostly another
note of the same chord, a fourth or a fifth away; in 66 of those 89 windows
the two notes are within 3 dB of each other in both recordings. 150 s render
in about 5 s.

#### Comparison of all four cards

DOSBox-X's output keeps the constant offset of its unipolar square waves,
which the port removes with its 20 Hz high-pass, as an amplifier's coupling
capacitor does. That offset moves with every note and made the first
comparisons above understate the speaker and Tandy matches. Applying the
same high-pass to both recordings and ignoring pitches below 43 Hz gives:

| Card | Envelope correlation | Same strongest pitch | Octave apart | Level, port / DOSBox |
|---|---|---|---|---|
| AdLib | 0.933 | 293 / 399 | 10 | 0.71 |
| PC speaker | 0.992 | 369 / 375 | 1 | 2.02 |
| Tandy | 0.980 | 374 / 391 | 2 | 0.96 |
| CMS | 0.975 | 310 / 399 | 5 | 1.05 |

AdLib's DOSBox-X recording uses a different OPL emulator from the port's
ymfm, which accounts for most of its difference.


### 5. Shortcut: use the captures directly

If steps 3-4 are not worth their cost, the MIDI recorded in step 1 can play
the title music through a synthesizer. Drawbacks: the capture would come from
the user's own game at runtime or from a setup tool, never from the
repository; it reproduces one device's rendering, not the score; and it loses
whatever the driver does beyond note events. It is acceptable as an interim
step if recorded as a `PORT DEFECT`.

## Constraints

- `original content/` and `origin source/` are read-only. Extract to the
  scratchpad or a disposable copy.
- Do not commit extracted drivers, scores, disassemblies or recordings. Tests
  use synthetic fixtures; optional validation reads the user's own files
  read-only.
- `ModernGoldBox.Engine` and `ChampionsOfKrynn.Core` stay free of audio.
  Parsing goes in Formats, sequencing and synthesis in Presentation, device
  output in MonoGame.
- *Death Knights of Krynn* uses a different design (`music.pas`,
  `musdrv.pas`, `MUSIC.DAX`); see
  [cok-dkk-comparison.md](../../dkk/cok-dkk-comparison.md). Share interfaces, not
  format assumptions.

## Open questions

- Does the title music loop, and does pressing a key during the title
  (`intro.pas`, `DelayOrKey`) only stop it through `FinishIntroduction`?
- What do the five jump-table entries after the first do? `sndload.asm` never
  calls them.
- Does `ShutdownSound` (`sndload.pas:83-90`) free slots the intro never
  loaded? Only slot 2 is ever filled, and the slots are cleared to `nil` in
  `LoadMidiDriver`, so the loop is safe, but this should be confirmed.
- Is there anything in `SOUND.DAX` 1 after the score proper, such as padding
  or a second piece?

#### Roland MT-32 (not implemented)

`sound.device` refuses `Roland`. Findings for whoever implements it:

- `MIDI.DAX` block 2 talks to an MPU-401 at 330h/331h in intelligent mode,
  not UART mode: it writes commands to 331h (FFh reset, D0h before channel
  data, DFh before a SysEx), waits for status bit 6 to clear before each
  write, and waits for the FEh acknowledgement on 330h after each command.
  An interface model must answer those reads.
- Run on the title score, it sends 3,779 messages: two SysEx at the start
  and again on stop, `F0 41 10 16 12 7F 00 00 01 F7` (MT-32 reset) and a
  system-area write at 10 00 01 (reverb time and level, partial reserve and
  the MIDI channel of each part); all notes off, sustain off and channel
  volumes on every channel; then notes on channels 2-6 only, with program
  changes to the MT-32's built-in timbres 48, 93, 86, 112, 90 and 107, some
  pitch bends, and no drums. It uploads no custom timbres.
- The sound itself needs outside data: a General MIDI SoundFont with an
  MT-32-to-GM timbre map (a SoundFont player written here, or a library such
  as MeltySynth), or an MT-32 emulator (Munt) with the user's own MT-32
  ROMs. No MT-32 ROMs are available here, and DOSBox-X's headless capture
  cannot record its MIDI output (step 1), so either way the comparison would
  need a recording made elsewhere.

