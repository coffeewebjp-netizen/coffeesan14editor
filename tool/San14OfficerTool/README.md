# San14 Officer Tool

Windows/WPF tool for inspecting and editing Romance of the Three Kingdoms XIV / 三國志14 custom officer data.

## Build

```powershell
dotnet build .\tool\San14OfficerTool\San14OfficerTool.csproj -c Release -p:RestoreIgnoreFailedSources=true
```

Output:

```text
tool\San14OfficerTool\bin\Release\net8.0-windows\San14OfficerTool.exe
```

## Installers

Two installer styles are generated:

```text
dist\San14OfficerToolInstaller\San14OfficerTool.msi
dist\San14OfficerToolInstaller\San14OfficerToolSetup.exe
```

The MSI is a per-user Windows Installer package. It installs to `%LOCALAPPDATA%\Programs\San14OfficerTool` and creates Desktop / Start Menu shortcuts. The EXE setup is kept as a simple self-contained fallback.
## Safe Use

1. Close San14 before applying a deck.
2. `GAME DATA` is the live `editdataex.s14` view and is always read-only.
3. On first launch, `Deck 1 - Original` is created once from the live data and kept read-only.
4. Create `Deck 2` or later with `+ Deck`, then edit and save that deck.
5. Press `Apply to Game` only when you explicitly want to replace the live data. A backup is created first.

Decks are stored under `%USERPROFILE%\Documents\KoeiTecmo\SAN14\San14OfficerTool_Banks` and backups under `%USERPROFILE%\Documents\KoeiTecmo\SAN14\San14OfficerTool_Backups`.

Use `GAME DATA` to return to the live read-only view, and use `Restore` to roll back a selected backup.

## What The Tool Edits

The tool edits:

```text
C:\Program Files (x86)\Steam\userdata\<steam-user-id>\872410\remote\editdataex.s14
```

It backs up the sibling `edithpdataex.s14` when present, but does not edit that file yet.

## Current Features

- Prototype `Family / Deck Lab`:
  - Copy or move an officer to another saved bank, with a target-bank backup and relationship remapping by name and birth year.
  - Edit father, mother, spouse, sworn sibling, and relation 1 by officer name instead of raw IDs.
  - View a compact family summary containing parents, siblings, spouse, and children.
  - Batch-create daughters or sons from a selected parent and template with birth-year spacing, stat variance, trait/tactic mutation, sequential FACE slots, AIAGENT names, random family relations, and optional biographies.
  - Choose the generated family name from the parent or template, or enter it manually; family yomi is combined with each given-name yomi.
  - Randomize VOICE within the selected sex, and vary biography openings/roles across a generated sibling group.

- Move officers up or down, move to a specified ID, or swap two IDs while remapping relationship references.
- Load original custom individuality names from `editpersonality.s14` (trait IDs 256-355).
- Load all 150 custom officer records.
- Display occupied and empty records.
- Edit mapped fields:
  - Dropdown selectors are available for gender, voice, traits, tactics, doctrine, and policy when their IDs are known in the lookup tables.
  - Formation uses a checklist because multiple formations can be enabled at once.
  - Foreign-tribe-only tactics and the 四夷 formation are not offered for custom officers because the game rejects or filters them.
  - Unknown formation bits already present in a record are preserved when editing the supported formations.
  - ID / flag
  - family name, given name, extra name
  - three reading fields
  - face ID / ADD_FACE slot
  - gender, voice/tone, birth year, death year
  - family/relation ID candidates: father, mother, spouse, sworn sibling, relation slot 1
  - stats: leadership, war, intelligence, politics, charm
  - traits / individualities 1-5
  - tactics 1-10
  - formation mask
  - doctrine, policy, policy level
  - biography
- Inspect the full raw 1159-byte record as hex.
- Preview custom ADD_FACE small portraits from `EDIT_KAO_S`, with exact slot name/path and quick Face -1 / Face +1 adjustment.
- Select custom ADD_FACE portraits from a searchable list with preview.
- Generate lore-flavored random names with `Random Family`, `Random Given`, `AI Given`, or `Random Name`; AIAGENT is used when configured, otherwise the tool falls back to local ninja, samurai, yokai, legend, flower, and seasonal name seeds.
- Randomize bond candidates with `Random Bonds`; the known relation slot 1 is updated, sworn sibling may be added at low probability, and father, mother, spouse, and hate slots are not touched. Additional affinity slots are not mapped yet.
- Create a new officer from a searchable template list, with optional name/reading override.
- Add a record by cloning an existing template.
- Delete a record by replacing it with the observed empty template.
- Import batch records from CSV.
- Create an import-friendly CSV template from the selected officer.
- Export all records to CSV.
- Generate a fictional biography draft from name, face name, stats, traits, tactics, and policy data.
- Load display-name overrides from `lookups\\san14_lookup.tsv` for traits, tactics, policies, formations, and other lookup tables.
- Save and switch full 150-slot officer banks through the `Banks` controls.

## Officer Banks

The deck bar manages complete 150-slot snapshots without writing to the live game file while you edit.

- `GAME DATA`: fixed, read-only live view.
- `Deck 1 - Original`: one-time protected snapshot of the live data. It is never overwritten automatically.
- `+ Deck`: creates an empty editable deck named `Deck 2`, `Deck 3`, and so on.
- `Save Current Deck`: saves only the active work deck.
- `Apply to Game`: saves the work deck, backs up the live files, and explicitly writes the selected deck to `editdataex.s14`.

Existing `.s14bank` files are preserved and continue to appear as deck tabs. Switching tabs never applies a deck to the game automatically.

Bank files are stored under:

```text
%USERPROFILE%\Documents\KoeiTecmo\SAN14\San14OfficerTool_Banks
```

A bank is the full fixed 150-record image of `editdataex.s14`, not an unlimited in-game extension. Use separate banks for factions, themed armies, or test rosters, then apply the set you want active in-game.

## CSV Import

Export CSV writes UTF-8 with BOM so Japanese text opens correctly in Excel. Older exported CSV files without a BOM can look garbled in Excel even when the underlying data is valid.

Use `Patch CSV` when you want to update existing officers instead of creating new ones. Patch rows must include `RecordIndex` or `Id`; only columns present with non-empty values are applied, so a small CSV such as `RecordIndex,FamilyName,GivenName` changes only those fields. `Import CSV` remains the batch-add flow and creates new officers from templates.
Use Create CSV to generate a batch template from the currently selected officer. The template keeps both human-readable fields and numeric fallback fields, including FaceNo, relation IDs/names, traits, tactics, formation, policy, and voice. This is the recommended starting point for mass-producing similar officers.

Recommended minimal columns:

```csv
TemplateIndex,FamilyName,GivenName,ExtraName,Yomi,FaceSlot,FaceNo,GenderCode,BirthYear,DeathYear,Leadership,War,Intelligence,Politics,Charm,Trait1,Trait2,Trait3,Trait4,Trait5,FormationMask,Tactic1,Tactic2,Tactic3,Tactic4,Tactic5,Tactic6,DoctrineCode,PolicyId,PolicyLevel,VoiceTone,Biography
```

`TemplateIndex` is optional. If omitted, the selected record is used as the clone source. `FaceSlot` is the internal ADD_FACE file slot and is converted to `faceId = 0x1B58 + FaceSlot`. The official S14FaceTool list number is one-based, so `FaceNo = FaceSlot + 1`; CSV import also accepts `FaceNo` / `OfficialFaceNo`.

Several fields are stored as IDs even when the game displays names. CSV import therefore supports both numeric ID columns and name columns where the tool can resolve them:

```csv
FamilyName,GivenName,MotherName,SpouseName,TraitsText,TacticsText,FormationText,PolicyText
原紫,睦月,卍楓魔,,奸雄/飛将/伏龍/共鳴/無双,矢嵐/魏武の強/治療,魚鱗/鋒矢/雁行,先従隗始
```

`FatherName`, `MotherName`, `SpouseName`, `SwornSiblingName`, and `Relation1Name` are resolved after all CSV rows have been added, so they can refer to officers created earlier or later in the same import. If a name is ambiguous or missing, use the numeric ID column instead.

Trait, tactic, policy, doctrine, voice, gender, and formation names are resolved through built-in tables plus `lookups\san14_lookup.tsv`. Unknown original/DLC names still need numeric IDs. The safest workflow is to create or load one sample officer in-game, `Export CSV`, then reuse its numeric IDs in your batch file.

Plain BMP/JPEG to San14 face CG conversion is not enabled in this MVP. Import faces with the official `S14FaceTool.exe` first, then reference the resulting ADD_FACE slot in CSV. If you copy the number from S14FaceTool, use `FaceNo` or subtract 1 for `FaceSlot`.

## AI Name Generation

`Random Family`, `Random Given`, `AI Given`, `AI Name`, and `Random Name` generate and apply names for the selected officer. `Random Family` keeps the current given name, `Random Given` keeps the current family name, `AI Given` keeps the current family name but asks AIAGENT for a much freer one-off given name, `AI Name` asks AIAGENT for a freer full name, and `Random Name` changes both through the normal route; all name buttons update the reading fields for the final full name. The prompt asks for short San14-compatible names: family name 1-2 characters, given name 1-2 characters, and a katakana reading up to 12 characters. The given name is biased toward rare, feminine, old-fashioned seasonal or floral names, while the family name can draw from fictional clans, ninja, samurai, yokai, myth, and legend motifs. Existing loaded officer names are included so the AI can avoid duplicates.

The button uses the same AI configuration as biography generation: `SAN14_AI_AGENT_COMMAND`, optional `SAN14_AI_AGENT_ARGS`, and optional OpenAI-compatible endpoint variables. If no AI is configured or parsing fails, an offline fallback chooses from expanded built-in name seeds such as `八咫烏 睦月`, `不知火 花霞`, `望月 桔梗`, and similar patterns. Given names also use composited old-style motifs such as flower, moon, snow, mist, sound, color, water, and yokai-like fragments so `Random Given` does not collapse into only month-name variants. Use `AI Given` or `AI Name` when you want the name to leave the local seed list and drift into a more fully random AIAGENT world. The editable `Name Prompt` box is sent as-is when it already contains text; `Build Name Prompt` regenerates the default prompt for the current name mode, and `Copy Name Prompt` copies it for external editing.
## AI Biography

`AI Generate Bio` builds an AIAGENT prompt in a San14-style chronicle voice rather than a generic character intro. Bio title generation now randomizes titles such as pillars, ten blades, five staves, faction heads, and occasional four-heavenly-king style labels instead of forcing one pattern. It avoids openings like `Name は`, strips meta phrases such as `架空の士`, and uses stats, traits, tactics, formations, policy, voice, face impression, blood/relation fields, same-family officers, nearby generations, and high-charm officers as material for faction tension, recommendations, rivalries, achievements, and titles such as `四天王の一人`. Internal face names, raw relation IDs, slot numbers, and `#123` lookup placeholders are not passed as biography material.

If `SAN14_AI_AGENT_COMMAND` is set, the button calls that local AIAGENT first. When `SAN14_AI_AGENT_ARGS` is omitted, the prompt is sent to stdin and stdout is treated as the biography. When args are set, these placeholders are supported:

```text
SAN14_AI_AGENT_COMMAND=C:\path\to\agent.exe
SAN14_AI_AGENT_ARGS=--prompt-file {promptFile} --image {imageFile} --output-file {outputFile}
SAN14_AI_AGENT_TIMEOUT_SEC=120
```

`{promptFile}` is a UTF-8 temp file containing the prompt. `{imageFile}` is a PNG exported from the selected ADD_FACE preview when available. `{outputFile}` is an optional UTF-8 file the agent can write; stdout is used if it is absent.

If no AIAGENT is configured, the tool falls back to an OpenAI-compatible chat endpoint when these variables are set:

```text
SAN14_AI_ENDPOINT
SAN14_AI_API_KEY
SAN14_AI_MODEL
```

If neither AIAGENT nor endpoint is configured, the tool creates a local fallback biography. `Copy Prompt` copies the generated prompt so AI_AGENT/Codex can write or refine the biography outside the app.

## Format Notes

See:

```text
docs\san14_custom_officer_format.md
docs\tool_design.md
```
