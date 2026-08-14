# SAN14 Specialty / Item Notes

These notes are based on read-only inspection of the local Steam install and user data on 2026-07-04.

## Relevant Files

User data folder:

``text
C:\Program Files (x86)\Steam\userdata\1601395456\872410\remote
``

Observed files:

``text
editnidata.s14   9200 bytes   likely 100 records * 92 bytes, custom/original specialty definitions
edithidata.s14   2010 bytes   likely 201 records * 10 bytes, historical specialty edit/image state
editdataex.s14 173850 bytes   custom officer registration data
``

Official tool paths in the game install:

``text
D:\SteamLibrary\steamapps\common\Romance_of_the_Three_Kingdoms_14\S14FaceTool.exe
D:\SteamLibrary\steamapps\common\Romance_of_the_Three_Kingdoms_14\S14PKSpecialtyTool.exe
``

## Official Specialty CG Tool

S14PKSpecialtyTool.exe is a Specialty CG Edit Tool. Its README says it saves image management data under:

``text
Documents\KoeiTecmo\San14\ADD_IMAGE\ManageData.s14
Documents\KoeiTecmo\San14\ADD_IMAGE\EDIT_IMAGE\EDIT_IMAGE_*.s14.zp
Documents\KoeiTecmo\San14\ADD_IMAGE\NameSetting.txt
``

This is image data only. It does not appear to define specialty stats, effects, or owners by itself. In-game specialty editing then selects those images through the official UI.

## editnidata.s14

editnidata.s14 contains the custom specialty/item definition text. The current local file has one populated 92-byte record:

``text
record 0 offset 0x0000
name    offset 0x000A UTF-16LE: 骨食藤次郎
reading offset 0x0018 UTF-16LE: ホネグイトウジロウ
head bytes: 02 97 00 01 02 0A 01 00 1E 0B
``

The visible in-game row for this record is:

``text
骨食藤次郎 / ホネグイトウジロウ / 刀剣 / 武力+10 / 退却確実 / 価値 30
``

Preliminary field hypothesis for the first 10 bytes:

``text
0x04 or nearby: specialty kind, e.g. 刀剣
0x05 or nearby: ability amount, e.g. +10
0x06 or nearby: effect id, e.g. 退却確実
0x08: value, e.g. 0x1E = 30
``

This needs controlled diffs with several newly created specialties before the field map is safe enough for editing.

## Ownership / Pre-Owned Items

No custom specialty name was found in editdataex.s14, edithpdataex.s14, configS.s14, prdataN.s14, or existing saves during the quick UTF-16LE search. This suggests that custom officer registration data does not embed item ownership by name.

The custom officer editor UI also has no specialty/item ownership tab. Therefore, pre-owning a weapon such as a custom 青龍偃月刀 equivalent is probably not an editdataex.s14 field.

Most likely ownership lives in scenario/save state as an item-owner ID relation. Supporting this safely would require a separate scenario/save diff workflow:

1. Back up the target save.
2. Create or load a save before the item is granted.
3. Grant/transfer one known item in-game.
4. Save again.
5. Diff the two saves to locate item owner fields and item IDs.
6. Repeat with a custom specialty from editnidata.s14.

Until that diff is done, the safe conclusion is:

- Creating/editing custom specialty definitions looks feasible.
- Editing specialty CG can be delegated to the official S14PKSpecialtyTool.exe.
- Giving a custom officer a pre-owned custom weapon at registration time is not confirmed and is likely higher risk than officer editing.
- A save/scenario editor could become possible later, but it should be treated as a separate, backup-heavy feature.

## Face Tool Merge Feasibility

The official S14FaceTool.exe writes:

``text
Documents\KoeiTecmo\San14\ADD_FACE\ManageData.s14
Documents\KoeiTecmo\San14\ADD_FACE\EDIT_KAO_*\EDIT_KAO_*_*.s14.zp
Documents\KoeiTecmo\San14\ADD_FACE\NameSetting.txt
``

Current San14OfficerTool can already read management names and decode/preview existing small face images well enough for slot mapping.

Full merge difficulty:

- Low: add a launcher button for the official face tool.
- Medium: manage names/slots and preview existing official outputs inside this tool.
- High: replace the official importer completely, because that requires reliable BMP/JPEG import, crop/alpha handling, L/M/S image generation, BC1/BC3 texture encoding, GT1G headers, and zp repacking.

Recommended near-term approach: keep using the official tool for image creation, and use San14OfficerTool for officer data, slot verification, CSV generation, and bulk registration.