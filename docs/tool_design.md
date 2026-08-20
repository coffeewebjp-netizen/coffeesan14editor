# San14 Officer Tool Design

## Why C# / WPF

C# WPF is the preferred implementation for this tool because the target data
is local Windows game data:

- Direct access to Steam userdata and OneDrive Documents paths.
- Native file/folder dialogs.
- Easy DataGrid editing for fixed-width records.
- WPF image preview for decoded face CG.
- Simple timestamped backup/restore.
- No external packages are required for the current MVP.

MainWindow の UI 入口は `MainWindow.xaml.cs`。バンク/適用は `MainWindow.Banks.cs`、武将編集は `MainWindow.Officers.cs`、CSV は `MainWindow.Csv.cs`、AI は `MainWindow.Ai.cs`、顔は `MainWindow.Faces.cs`、フィルタは `MainWindow.Filters.cs`。

## MVP Scope

The first version focuses on reliable editing of `editdataex.s14` and safe
workflow around unknown binary fields.

Implemented/targeted:

- Auto-detect default Steam userdata and ADD_FACE paths.
- Load all 150 custom officer records.
- Show occupied/empty records.
- Show known fields: names, readings, face slot, provisional stats, biography.
- Show raw record hex so every byte can be inspected and edited.
- Preview custom face slots from `EDIT_KAO_S`.
- Save with timestamped backup.
- Restore from backups.
- Delete records by replacing them with an empty template.
- Add one record by cloning a selected template.
- Batch-add records from CSV.
- AI biography helper that creates a prompt and an offline fallback biography.

## CSV Batch Add Format

Recommended columns:

```csv
TemplateIndex,FamilyName,GivenName,ExtraName,Reading1,Reading2,Reading3,FaceSlot,FaceNo,Leadership,War,Intelligence,Politics,Charm,Biography
```

Short aliases accepted by the importer:

```text
Sei, Mei, Yomi, FaceId, FaceName, Bio, Tou, Bu, Chi, SeiJi, Charm
```

If `FaceSlot` is set, the tool writes:

```text
faceId = 0x1B58 + FaceSlot
```

If `FaceId` is set, the raw face ID is used directly. `FaceSlot` is the internal ADD_FACE file suffix; the official S14FaceTool list number is one-based, so `FaceNo = FaceSlot + 1`. CSV import accepts either `FaceSlot` or `FaceNo`.

Relation fields are stored as officer IDs. CSV import can resolve `FatherName`, `MotherName`, `SpouseName`, `SwornSiblingName`, and `Relation1Name` after all rows are added, so names may reference officers created in the same batch. Trait/tactic/policy/formation display names are accepted only when the name is present in the built-in lookup tables or `lookups\san14_lookup.tsv`; otherwise numeric IDs remain the source of truth.

Plain BMP/JPEG face conversion is intentionally not enabled as a safe default
in the first MVP. Use the official `S14FaceTool.exe` to import faces first, then
reference their `FaceSlot` in CSV, or use `FaceNo` when copying the displayed number from S14FaceTool.

## AI Biography Workflow

The tool has an AI biography panel that:

1. Exports the selected ADD_FACE preview to a temporary PNG when possible.
2. Builds a prompt from name, face slot, face PNG path, stats, traits, tactics,
   formations, policy, voice, resolved relation names, and current biography. Raw IDs, face management names, slot numbers, and `#123` lookup placeholders are filtered out before prompting.
3. Adds random creative seeds for personality, face impression, relationships,
   fictional achievements, flaws/rumors, motifs, and writing tone.
4. Calls a local AIAGENT command first when configured.
5. Falls back to an OpenAI-compatible endpoint when configured.
6. Falls back to a local generator when no external AI is available.

AIAGENT environment variables:

```text
SAN14_AI_AGENT_COMMAND=C:\path\to\agent.exe
SAN14_AI_AGENT_ARGS=--prompt-file {promptFile} --image {imageFile} --output-file {outputFile}
SAN14_AI_AGENT_TIMEOUT_SEC=120
```

If `SAN14_AI_AGENT_ARGS` is omitted, the tool sends the prompt to stdin and reads
stdout. If args are set, `{promptFile}`, `{imageFile}`, and `{outputFile}` are
replaced before launching the process without a shell.

OpenAI-compatible fallback variables:

```text
SAN14_AI_ENDPOINT=https://...
SAN14_AI_API_KEY=...
SAN14_AI_MODEL=...
```

The agent or endpoint should return only the biography body. The tool trims
labels/Markdown/newlines and caps the result to the 120-character game field.

## Known Limitations

- Many offsets after `0x0042` are not labeled yet.
- `edithpdataex.s14` is backed up but not edited.
- Face image creation from BMP/JPEG to `GT1G0600` is experimental and deferred.
- Preview decoding is best-effort for custom face slots.
