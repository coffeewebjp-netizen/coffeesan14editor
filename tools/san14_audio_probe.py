#!/usr/bin/env python3
"""Read-only probes for San14 RDB/IDRK/KTSR audio resources.

The script decodes IDRK entries used by RTK14/San14 and searches for likely
audio containers. It intentionally writes only reports/extracts under the
workspace output directory.
"""

from __future__ import annotations

import argparse
import json
import re
import struct
import zlib
from dataclasses import dataclass
from pathlib import Path
from typing import Iterable


IDRK_MAGIC = b"IDRK0000"
TEXTURE_MAGICS = (b"GT1G", b"GT1T", b"G1TG", b"G1A_", b"G1M_")
AUDIO_START_MAGICS = {
    b"@UTF": "cri_utf",
    b"AFS2": "cri_afs2",
    b"HCA\x00": "cri_hca",
    b"BKHD": "wwise_bnk",
    b"RIFF": "riff_wave_or_wem",
    b"OggS": "ogg",
}
AUDIO_SCAN_PATTERNS = {
    b"@UTF": "cri_utf",
    b"AFS2": "cri_afs2",
    b"HCA\x00": "cri_hca",
    b"BKHD": "wwise_bnk",
    b"DIDX": "wwise_didx",
    b"DATA": "wwise_data",
    b"WEM": "wwise_wem_text",
    b"RIFF": "riff",
    b"OggS": "ogg",
}


@dataclass(frozen=True)
class IdrkEntry:
    source: Path
    offset: int
    total_size: int
    stored_size: int
    raw_size: int
    flags: int
    id1: int
    id2: int
    id3: int
    body: bytes


@dataclass(frozen=True)
class KtsrClip:
    source: Path
    offset: int
    record_size: int
    tag: int
    clip_id: int
    ktac_size: int
    sample_rate: int
    sample_count: int
    channels: int
    ktac: bytes


@dataclass(frozen=True)
class KtsrTableEntry:
    source: Path
    offset: int
    record_size: int
    tag: int
    clip_id: int
    header_size: int
    ktac_size: int


def iter_idrk_entries(path: Path) -> Iterable[IdrkEntry]:
    data = path.read_bytes()
    pos = 0
    while True:
        pos = data.find(IDRK_MAGIC, pos)
        if pos < 0:
            break
        if pos + 0x38 > len(data):
            break
        try:
            total_size = struct.unpack_from("<Q", data, pos + 0x08)[0]
            stored_size = struct.unpack_from("<Q", data, pos + 0x10)[0]
            raw_size = struct.unpack_from("<Q", data, pos + 0x18)[0]
            flags = struct.unpack_from("<I", data, pos + 0x20)[0]
            id1 = struct.unpack_from("<I", data, pos + 0x24)[0]
            id2 = struct.unpack_from("<Q", data, pos + 0x28)[0]
            id3 = struct.unpack_from("<Q", data, pos + 0x30)[0]
        except struct.error:
            pos += 8
            continue
        if total_size < 0x38 or pos + total_size > len(data):
            pos += 8
            continue
        body = data[pos : pos + total_size]
        yield IdrkEntry(path, pos, total_size, stored_size, raw_size, flags, id1, id2, id3, body)
        pos += max(8, total_size)


def decode_idrk(entry: IdrkEntry) -> tuple[bytes, str]:
    body = entry.body
    raw_size = entry.raw_size
    if raw_size == 0:
        return b"", "empty"
    if len(body) - 0x38 == raw_size:
        return body[0x38:], "plain_0x38"

    # Small single-stream entries: u32 compressed size at 0x38, zlib at 0x3c.
    if len(body) >= 0x3E and body[0x3C:0x3E] in (b"\x78\x01", b"\x78\x9c", b"\x78\xda"):
        csize = struct.unpack_from("<I", body, 0x38)[0]
        try:
            return zlib.decompress(body[0x3C : 0x3C + csize])[:raw_size], "zlib_single_0x3c"
        except zlib.error:
            pass

    # Large chunked entries: repeated u32 compressed size + zlib stream,
    # first chunk size at 0x58 and first stream at 0x5c.
    if len(body) >= 0x5E and body[0x5C:0x5E] in (b"\x78\x01", b"\x78\x9c", b"\x78\xda"):
        out = bytearray()
        pos = 0x58
        chunk_count = 0
        try:
            while pos + 6 <= len(body) and len(out) < raw_size:
                csize = struct.unpack_from("<I", body, pos)[0]
                pos += 4
                if csize <= 0 or pos + csize > len(body):
                    break
                out.extend(zlib.decompress(body[pos : pos + csize]))
                pos += csize
                chunk_count += 1
            if len(out) >= raw_size:
                return bytes(out[:raw_size]), f"zlib_chunks_0x5c:{chunk_count}"
        except zlib.error:
            pass

    return b"", "unknown"


def iter_ktsr_table_entries(path: Path, payload: bytes) -> Iterable[KtsrTableEntry]:
    if not payload.startswith(b"TSRS"):
        return

    pos = 0x50
    payload_len = len(payload)
    while pos + 0x24 <= payload_len:
        tag = struct.unpack_from("<I", payload, pos)[0]
        record_size = struct.unpack_from("<I", payload, pos + 0x04)[0]
        clip_id = struct.unpack_from("<I", payload, pos + 0x08)[0]
        header_size = struct.unpack_from("<I", payload, pos + 0x0C)[0]
        ktac_size = struct.unpack_from("<I", payload, pos + 0x10)[0]
        ktac_pos = pos + header_size

        if record_size == 0:
            break
        if header_size < 0x20 or ktac_pos + 0x28 > payload_len or ktac_pos + ktac_size > payload_len:
            break
        if payload[ktac_pos : ktac_pos + 4] != b"KTAC":
            break

        yield KtsrTableEntry(path, ktac_pos, record_size, tag, clip_id, header_size, ktac_size)
        pos += record_size


def iter_ktsr_clips_from_payload(path: Path, payload: bytes) -> Iterable[KtsrClip]:
    for entry in iter_ktsr_table_entries(path, payload):
        ktac = payload[entry.offset : entry.offset + entry.ktac_size]
        sample_rate = struct.unpack_from("<I", ktac, 0x18)[0]
        sample_count = struct.unpack_from("<I", ktac, 0x1C)[0]
        channels_word = struct.unpack_from("<I", ktac, 0x20)[0]
        channels = channels_word & 0xFF
        yield KtsrClip(
            entry.source,
            entry.offset,
            entry.record_size,
            entry.tag,
            entry.clip_id,
            entry.ktac_size,
            sample_rate,
            sample_count,
            channels,
            ktac,
        )


def iter_ktsr_clips(path: Path) -> Iterable[KtsrClip]:
    for entry in iter_idrk_entries(path):
        decoded, _method = decode_idrk(entry)
        yield from iter_ktsr_clips_from_payload(path, decoded)


def classify(decoded: bytes) -> tuple[str, list[dict[str, int | str]]]:
    start = decoded[:16]
    start_kind = "unknown"
    for magic, kind in AUDIO_START_MAGICS.items():
        if start.startswith(magic):
            start_kind = kind
            break
    if any(start.startswith(magic) for magic in TEXTURE_MAGICS):
        start_kind = "texture"

    hits: list[dict[str, int | str]] = []
    for magic, kind in AUDIO_SCAN_PATTERNS.items():
        pos = decoded.find(magic)
        if pos >= 0:
            hits.append({"kind": kind, "offset": pos})
    return start_kind, hits


def printable_strings(data: bytes, min_len: int = 5) -> list[str]:
    found = []
    for match in re.finditer(rb"[\x20-\x7e]{%d,}" % min_len, data):
        text = match.group(0).decode("ascii", errors="ignore")
        found.append(text)
    return found


def scan(game_root: Path, out_dir: Path, max_raw_mb: int, extract: bool) -> None:
    out_dir.mkdir(parents=True, exist_ok=True)
    candidates = sorted((game_root / "0002").glob("*.rdb.bin*"))
    candidates += sorted((game_root / "0002" / "data").glob("*.file"))

    report_path = out_dir / "audio_candidates.jsonl"
    strings_path = out_dir / "audio_candidate_strings.jsonl"
    extract_dir = out_dir / "audio_candidates"
    if extract:
        extract_dir.mkdir(parents=True, exist_ok=True)

    max_raw = max_raw_mb * 1024 * 1024
    count = 0
    with report_path.open("w", encoding="utf-8") as report, strings_path.open("w", encoding="utf-8") as strings_out:
        for path in candidates:
            for entry in iter_idrk_entries(path):
                if entry.raw_size > max_raw:
                    continue
                decoded, method = decode_idrk(entry)
                if not decoded:
                    continue
                start_kind, hits = classify(decoded)
                if start_kind == "texture" and not any(h["offset"] == 0 for h in hits):
                    continue
                if start_kind == "unknown" and not hits:
                    continue
                if start_kind == "texture":
                    # Texture blobs commonly contain accidental byte signatures.
                    continue

                row = {
                    "source": str(path),
                    "offset": entry.offset,
                    "total_size": entry.total_size,
                    "stored_size": entry.stored_size,
                    "raw_size": entry.raw_size,
                    "flags": entry.flags,
                    "id1_hex": f"0x{entry.id1:08x}",
                    "id2_hex": f"0x{entry.id2:016x}",
                    "id3_hex": f"0x{entry.id3:016x}",
                    "decode": method,
                    "start_hex": decoded[:32].hex(),
                    "start_ascii": decoded[:32].decode("ascii", errors="replace"),
                    "start_kind": start_kind,
                    "hits": hits,
                }
                report.write(json.dumps(row, ensure_ascii=False) + "\n")

                terms = [
                    s
                    for s in printable_strings(decoded[:2_000_000])
                    if re.search(r"voice|vo_|bgm|se_|sound|hca|awb|acb", s, re.I)
                ]
                if terms:
                    strings_out.write(
                        json.dumps(
                            {
                                "source": str(path),
                                "offset": entry.offset,
                                "id1_hex": f"0x{entry.id1:08x}",
                                "start_kind": start_kind,
                                "strings": terms[:80],
                            },
                            ensure_ascii=False,
                        )
                        + "\n"
                    )

                if extract and (start_kind != "unknown" or any(h["offset"] == 0 for h in hits)):
                    suffix = {
                        "cri_utf": ".acb_or_utf",
                        "cri_afs2": ".awb",
                        "cri_hca": ".hca",
                        "wwise_bnk": ".bnk",
                        "riff_wave_or_wem": ".riff",
                        "ogg": ".ogg",
                    }.get(start_kind, ".bin")
                    out_name = f"{count:05d}_{path.stem}_0x{entry.offset:x}_{entry.id1:08x}{suffix}"
                    (extract_dir / out_name).write_bytes(decoded)
                count += 1


def scan_ktsr(game_root: Path, out_dir: Path, extract_first: int) -> None:
    out_dir.mkdir(parents=True, exist_ok=True)
    data_paths = sorted((game_root / "0002" / "data").glob("*.file"))
    report_path = out_dir / "ktsr_ktac_clips.jsonl"
    summary_path = out_dir / "ktsr_ktac_summary.tsv"
    extract_dir = out_dir / "ktac_samples"
    if extract_first:
        extract_dir.mkdir(parents=True, exist_ok=True)

    by_source: dict[str, dict[str, int | float]] = {}
    extracted = 0
    with report_path.open("w", encoding="utf-8") as report:
        for path in data_paths:
            for index, clip in enumerate(iter_ktsr_clips(path)):
                duration = clip.sample_count / clip.sample_rate if clip.sample_rate else 0
                row = {
                    "source": str(path),
                    "index": index,
                    "offset": clip.offset,
                    "record_size": clip.record_size,
                    "tag_hex": f"0x{clip.tag:08x}",
                    "clip_id_hex": f"0x{clip.clip_id:08x}",
                    "ktac_size": clip.ktac_size,
                    "sample_rate": clip.sample_rate,
                    "sample_count": clip.sample_count,
                    "duration_sec": round(duration, 3),
                    "channels": clip.channels,
                    "header_hex": clip.ktac[:0x80].hex(),
                }
                report.write(json.dumps(row, ensure_ascii=False) + "\n")

                key = str(path)
                stats = by_source.setdefault(
                    key,
                    {
                        "clips": 0,
                        "mono": 0,
                        "stereo": 0,
                        "sixch": 0,
                        "duration_total": 0.0,
                        "duration_min": 10**9,
                        "duration_max": 0.0,
                        "bytes_total": 0,
                    },
                )
                stats["clips"] = int(stats["clips"]) + 1
                stats["duration_total"] = float(stats["duration_total"]) + duration
                stats["duration_min"] = min(float(stats["duration_min"]), duration)
                stats["duration_max"] = max(float(stats["duration_max"]), duration)
                stats["bytes_total"] = int(stats["bytes_total"]) + clip.ktac_size
                if clip.channels == 1:
                    stats["mono"] = int(stats["mono"]) + 1
                elif clip.channels == 2:
                    stats["stereo"] = int(stats["stereo"]) + 1
                elif clip.channels == 6:
                    stats["sixch"] = int(stats["sixch"]) + 1

                if extract_first and extracted < extract_first:
                    out_name = f"{extracted:04d}_{path.stem}_{index:05d}_{clip.clip_id:08x}_{clip.channels}ch.ktac"
                    (extract_dir / out_name).write_bytes(clip.ktac)
                    extracted += 1

    with summary_path.open("w", encoding="utf-8") as summary:
        summary.write("source\tclips\tmono\tstereo\tsixch\tduration_total_sec\tduration_min_sec\tduration_max_sec\tbytes_total\n")
        for source, stats in sorted(by_source.items()):
            min_duration = 0 if int(stats["clips"]) == 0 else float(stats["duration_min"])
            summary.write(
                "\t".join(
                    [
                        source,
                        str(stats["clips"]),
                        str(stats["mono"]),
                        str(stats["stereo"]),
                        str(stats["sixch"]),
                        f"{float(stats['duration_total']):.3f}",
                        f"{min_duration:.3f}",
                        f"{float(stats['duration_max']):.3f}",
                        str(stats["bytes_total"]),
                    ]
                )
                + "\n"
            )


def _range_text(values: Iterable[int]) -> str:
    sorted_values = sorted(set(values))
    if not sorted_values:
        return ""

    ranges: list[str] = []
    start = previous = sorted_values[0]
    for value in sorted_values[1:]:
        if value == previous + 1:
            previous = value
            continue
        ranges.append(str(start) if start == previous else f"{start}-{previous}")
        start = previous = value
    ranges.append(str(start) if start == previous else f"{start}-{previous}")
    return ",".join(ranges)


def scan_relationships(game_root: Path, out_dir: Path, exe_ref: Path | None) -> None:
    out_dir.mkdir(parents=True, exist_ok=True)
    data_paths = sorted((game_root / "0002" / "data").glob("*.file"))

    packs: dict[str, list[dict[str, int | float | str]]] = {}
    for path in data_paths:
        rows: list[dict[str, int | float | str]] = []
        for index, clip in enumerate(iter_ktsr_clips(path)):
            duration = clip.sample_count / clip.sample_rate if clip.sample_rate else 0.0
            rows.append(
                {
                    "source": str(path),
                    "source_name": path.name,
                    "index": index,
                    "clip_id": clip.clip_id,
                    "clip_id_hex": f"0x{clip.clip_id:08x}",
                    "duration_sec": duration,
                    "ktac_size": clip.ktac_size,
                    "channels": clip.channels,
                }
            )
        if rows:
            packs[path.name] = rows

    overlap_summary_path = out_dir / "ktsr_overlap_summary.tsv"
    overlap_detail_path = out_dir / "ktsr_overlap_detail.tsv"
    with overlap_summary_path.open("w", encoding="utf-8", newline="") as summary, overlap_detail_path.open(
        "w", encoding="utf-8", newline=""
    ) as detail:
        summary.write("source_a\tsource_b\toverlap_count\tpreview_a_to_b\n")
        detail.write("source_a\tindex_a\tsource_b\tindex_b\tclip_id_hex\n")
        names = sorted(packs)
        for i, name_a in enumerate(names):
            ids_a = {int(row["clip_id"]): int(row["index"]) for row in packs[name_a]}
            for name_b in names[i + 1 :]:
                ids_b = {int(row["clip_id"]): int(row["index"]) for row in packs[name_b]}
                shared = sorted(set(ids_a) & set(ids_b), key=lambda clip_id: ids_a[clip_id])
                if not shared:
                    continue
                preview = ", ".join(f"{ids_a[clip_id]}->{ids_b[clip_id]}" for clip_id in shared[:24])
                summary.write(f"{name_a}\t{name_b}\t{len(shared)}\t{preview}\n")
                for clip_id in shared:
                    detail.write(f"{name_a}\t{ids_a[clip_id]}\t{name_b}\t{ids_b[clip_id]}\t0x{clip_id:08x}\n")

    chunk_stats_path = out_dir / "ktsr_chunk_stats.tsv"
    chunk_sizes = (20, 25, 30, 50, 75, 100, 150)
    with chunk_stats_path.open("w", encoding="utf-8", newline="") as out:
        out.write("source\tchunk_size\tgroup_count\tgroup_index\tstart_index\tend_index\tduration_total_sec\n")
        for source, rows in sorted(packs.items()):
            for chunk_size in chunk_sizes:
                if len(rows) % chunk_size:
                    continue
                group_count = len(rows) // chunk_size
                for group_index in range(group_count):
                    start = group_index * chunk_size
                    chunk = rows[start : start + chunk_size]
                    duration_total = sum(float(row["duration_sec"]) for row in chunk)
                    out.write(
                        f"{source}\t{chunk_size}\t{group_count}\t{group_index}\t{start}\t"
                        f"{start + chunk_size - 1}\t{duration_total:.3f}\n"
                    )

    if exe_ref is None:
        return

    exe_data = exe_ref.read_bytes()
    wanted: dict[int, list[tuple[str, int]]] = {}
    for source, rows in packs.items():
        for row in rows:
            wanted.setdefault(int(row["clip_id"]), []).append((source, int(row["index"])))

    # Clip IDs in SAN14PK.exe audio tables are 32-bit aligned. Aligned scanning
    # avoids many random byte-level collisions and is fast enough for repeated use.
    refs: dict[tuple[str, int], list[int]] = {}
    for offset in range(0, len(exe_data) - 3, 4):
        value = struct.unpack_from("<I", exe_data, offset)[0]
        for source, index in wanted.get(value, []):
            refs.setdefault((source, index), []).append(offset)

    exe_refs_path = out_dir / "ktsr_exe_refs.tsv"
    exe_summary_path = out_dir / "ktsr_exe_ref_summary.tsv"
    with exe_refs_path.open("w", encoding="utf-8", newline="") as out:
        out.write("exe\tsource\tindex\tclip_id_hex\toffset_hex\n")
        for source, rows in sorted(packs.items()):
            clip_id_by_index = {int(row["index"]): int(row["clip_id"]) for row in rows}
            for index in sorted(clip_id_by_index):
                for offset in refs.get((source, index), []):
                    out.write(f"{exe_ref.name}\t{source}\t{index}\t0x{clip_id_by_index[index]:08x}\t0x{offset:x}\n")

    with exe_summary_path.open("w", encoding="utf-8", newline="") as out:
        out.write("exe\tsource\tclips\treferenced\treferenced_ranges\tmissing_ranges\n")
        for source, rows in sorted(packs.items()):
            indices = [int(row["index"]) for row in rows]
            referenced = sorted({index for source_name, index in refs if source_name == source})
            missing = sorted(set(indices) - set(referenced))
            out.write(
                f"{exe_ref.name}\t{source}\t{len(rows)}\t{len(referenced)}\t"
                f"{_range_text(referenced)}\t{_range_text(missing)}\n"
            )

def scan_indexes(game_root: Path, out_dir: Path) -> None:
    out_dir.mkdir(parents=True, exist_ok=True)
    out_path = out_dir / "rdb_index_audio_strings.jsonl"
    patterns = re.compile(r"voice|vo_|bgm|music|sound|se_|hca|awb|acb|wem|bnk", re.I)
    with out_path.open("w", encoding="utf-8") as out:
        for path in sorted((game_root / "0002").glob("*.rdb")):
            data = path.read_bytes()
            terms = [s for s in printable_strings(data) if patterns.search(s)]
            if terms:
                out.write(json.dumps({"source": str(path), "strings": terms[:200]}, ensure_ascii=False) + "\n")


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--game-root", required=True, type=Path)
    parser.add_argument("--out-dir", default=Path("analysis_tmp_san14/audio_probe"), type=Path)
    parser.add_argument("--max-raw-mb", default=160, type=int)
    parser.add_argument("--extract", action="store_true")
    parser.add_argument("--skip-idrk-scan", action="store_true")
    parser.add_argument("--ktsr", action="store_true")
    parser.add_argument("--extract-first-ktac", default=0, type=int)
    parser.add_argument("--relationships", action="store_true")
    parser.add_argument("--exe-ref", type=Path)
    args = parser.parse_args()

    if not args.skip_idrk_scan:
        scan(args.game_root, args.out_dir, args.max_raw_mb, args.extract)
        scan_indexes(args.game_root, args.out_dir)
    if args.ktsr:
        scan_ktsr(args.game_root, args.out_dir, args.extract_first_ktac)
    if args.relationships:
        scan_relationships(args.game_root, args.out_dir, args.exe_ref)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())