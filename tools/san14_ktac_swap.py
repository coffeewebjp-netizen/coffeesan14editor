#!/usr/bin/env python3
"""Size-preserving KTAC marker swaps for San14 audio packs.

This tool does not encode WAV. It copies an existing KTAC clip into another
KTSR slot while preserving the outer file size. By default it writes only to an
explicit output path; in-place writes require --apply and --backup-dir.
"""

from __future__ import annotations

import argparse
import shutil
import struct
from dataclasses import dataclass
from datetime import datetime
from pathlib import Path


IDRK_MAGIC = b"IDRK0000"


@dataclass(frozen=True)
class Record:
    index: int
    record_pos: int
    record_size: int
    tag: int
    clip_id: int
    header_size: int
    ktac_size: int
    ktac_pos: int
    capacity: int
    sample_rate: int
    sample_count: int
    channels: int

    @property
    def duration_sec(self) -> float:
        return self.sample_count / self.sample_rate if self.sample_rate else 0.0


def parse_plain_idrk(data: bytes) -> tuple[int, int]:
    if not data.startswith(IDRK_MAGIC):
        raise ValueError("file does not start with IDRK0000")
    if len(data) < 0x38:
        raise ValueError("IDRK header is truncated")
    raw_size = struct.unpack_from("<Q", data, 0x18)[0]
    if len(data) - 0x38 != raw_size:
        raise ValueError("only plain, uncompressed IDRK .file payloads are supported")
    payload_start = 0x38
    payload_end = payload_start + raw_size
    if data[payload_start : payload_start + 4] != b"TSRS":
        raise ValueError("IDRK payload is not a TSRS pack")
    return payload_start, payload_end


def parse_records(data: bytes) -> list[Record]:
    payload_start, payload_end = parse_plain_idrk(data)
    pos = payload_start + 0x50
    records: list[Record] = []
    index = 0
    while pos + 0x24 <= payload_end:
        tag = struct.unpack_from("<I", data, pos)[0]
        record_size = struct.unpack_from("<I", data, pos + 0x04)[0]
        clip_id = struct.unpack_from("<I", data, pos + 0x08)[0]
        header_size = struct.unpack_from("<I", data, pos + 0x0C)[0]
        ktac_size = struct.unpack_from("<I", data, pos + 0x10)[0]
        ktac_pos = pos + header_size
        capacity = record_size - header_size

        if record_size == 0:
            break
        if header_size < 0x20 or capacity <= 0:
            break
        if ktac_pos + min(ktac_size, capacity) > payload_end:
            break
        if data[ktac_pos : ktac_pos + 4] != b"KTAC":
            break

        sample_rate = struct.unpack_from("<I", data, ktac_pos + 0x18)[0]
        sample_count = struct.unpack_from("<I", data, ktac_pos + 0x1C)[0]
        channels = struct.unpack_from("<I", data, ktac_pos + 0x20)[0] & 0xFF
        records.append(
            Record(
                index=index,
                record_pos=pos,
                record_size=record_size,
                tag=tag,
                clip_id=clip_id,
                header_size=header_size,
                ktac_size=ktac_size,
                ktac_pos=ktac_pos,
                capacity=capacity,
                sample_rate=sample_rate,
                sample_count=sample_count,
                channels=channels,
            )
        )
        pos += record_size
        index += 1
    return records


def load_record(path: Path, index: int) -> tuple[bytes, list[Record], Record]:
    data = path.read_bytes()
    records = parse_records(data)
    if index < 0 or index >= len(records):
        raise IndexError(f"record index {index} is out of range; file has {len(records)} records")
    return data, records, records[index]


def list_records(path: Path) -> None:
    data = path.read_bytes()
    records = parse_records(data)
    print("index\tclip_id\tduration_sec\tchannels\tktac_size\tcapacity")
    for record in records:
        print(
            f"{record.index}\t0x{record.clip_id:08x}\t{record.duration_sec:.3f}\t"
            f"{record.channels}\t{record.ktac_size}\t{record.capacity}"
        )


def backup_target(target: Path, backup_dir: Path) -> Path:
    backup_dir.mkdir(parents=True, exist_ok=True)
    stamp = datetime.now().strftime("%Y%m%d_%H%M%S")
    backup_path = backup_dir / f"{target.name}.{stamp}.bak"
    shutil.copy2(target, backup_path)
    return backup_path


def swap_clip(source: Path, source_index: int, target: Path, target_index: int, out: Path | None, apply: bool, backup_dir: Path | None) -> None:
    source_data, _source_records, source_record = load_record(source, source_index)
    target_data, _target_records, target_record = load_record(target, target_index)

    source_ktac = source_data[source_record.ktac_pos : source_record.ktac_pos + source_record.ktac_size]
    if len(source_ktac) > target_record.capacity:
        raise ValueError(
            "source KTAC is larger than the target slot capacity: "
            f"source={len(source_ktac)} target_capacity={target_record.capacity}"
        )

    if apply:
        if out is not None:
            raise ValueError("--out cannot be used together with --apply")
        if backup_dir is None:
            raise ValueError("--backup-dir is required with --apply")
        destination = target
        backup_path = backup_target(target, backup_dir)
        print(f"backup\t{backup_path}")
    else:
        if out is None:
            raise ValueError("--out is required unless --apply is specified")
        destination = out
        destination.parent.mkdir(parents=True, exist_ok=True)

    patched = bytearray(target_data)
    struct.pack_into("<I", patched, target_record.record_pos + 0x10, len(source_ktac))
    patched[target_record.ktac_pos : target_record.ktac_pos + len(source_ktac)] = source_ktac
    pad_start = target_record.ktac_pos + len(source_ktac)
    pad_end = target_record.ktac_pos + target_record.capacity
    patched[pad_start:pad_end] = b"\x00" * (pad_end - pad_start)

    destination.write_bytes(patched)
    print("source\t{}\t{}\t0x{:08x}\t{:.3f}s\t{} bytes".format(source, source_index, source_record.clip_id, source_record.duration_sec, source_record.ktac_size))
    print("target\t{}\t{}\t0x{:08x}\t{:.3f}s\t{} bytes capacity {}".format(target, target_index, target_record.clip_id, target_record.duration_sec, target_record.ktac_size, target_record.capacity))
    print(f"written\t{destination}")


def main() -> int:
    parser = argparse.ArgumentParser()
    subparsers = parser.add_subparsers(dest="command", required=True)

    list_parser = subparsers.add_parser("list")
    list_parser.add_argument("--file", required=True, type=Path)

    swap_parser = subparsers.add_parser("swap")
    swap_parser.add_argument("--source", required=True, type=Path)
    swap_parser.add_argument("--source-index", required=True, type=int)
    swap_parser.add_argument("--target", required=True, type=Path)
    swap_parser.add_argument("--target-index", required=True, type=int)
    swap_parser.add_argument("--out", type=Path)
    swap_parser.add_argument("--apply", action="store_true")
    swap_parser.add_argument("--backup-dir", type=Path)

    args = parser.parse_args()
    if args.command == "list":
        list_records(args.file)
    elif args.command == "swap":
        swap_clip(args.source, args.source_index, args.target, args.target_index, args.out, args.apply, args.backup_dir)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())