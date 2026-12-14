#!/usr/bin/env python3
"""Build compact gzipped Chinese word-segmentation (Jieba) and Cantonese Jyutping dictionaries."""
import gzip
import os
import re
import struct
import zlib

OUT_DIR = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "StrmAssistant", "Resources")
os.makedirs(OUT_DIR, exist_ok=True)


def is_cjk(ch: str) -> bool:
    cp = ord(ch)
    return (0x4E00 <= cp <= 0x9FFF) or (0x3400 <= cp <= 0x4DBF) or (0xF900 <= cp <= 0xFAFF)


def build_jieba_dict(src_path: str, dst_path: str) -> None:
    entries = {}
    with open(src_path, "r", encoding="utf-8") as f:
        for line in f:
            parts = line.strip().split()
            if len(parts) < 2:
                continue
            word = parts[0]
            try:
                freq = int(parts[1])
            except ValueError:
                continue
            # Keep CJK words of length 2..8 (single chars are always handled by unigram/bigram fallback)
            if 2 <= len(word) <= 8 and all(is_cjk(c) for c in word):
                if word not in entries or freq > entries[word]:
                    entries[word] = freq

    lines = [f"{w} {freq}" for w, freq in sorted(entries.items())]
    payload = ("\n".join(lines) + "\n").encode("utf-8")
    with gzip.open(dst_path, "wb", compresslevel=9) as gz:
        gz.write(payload)
    print(f"jieba_dict: {len(entries)} words -> {os.path.getsize(dst_path):,} bytes ({dst_path})")


def build_jyutping_dict(src_path: str, dst_path: str) -> None:
    # Map char -> { toneless_jyutping: max_weight }
    # In Rime jyut6ping3, omitted weight column means primary reading (100%).
    mapping: dict[str, dict[str, float]] = {}
    in_body = False
    tone_re = re.compile(r"[1-6]+$")
    with open(src_path, "r", encoding="utf-8") as f:
        for raw in f:
            line = raw.strip()
            if line == "...":
                in_body = True
                continue
            if not in_body or not line or line.startswith("#"):
                continue
            parts = line.split("\t")
            if len(parts) < 2:
                continue
            ch = parts[0].strip()
            if len(ch) != 1 or not is_cjk(ch):
                continue
            jp = tone_re.sub("", parts[1].strip().lower())
            if not jp or not jp.isalpha():
                continue
            weight = 100.0
            if len(parts) >= 3:
                w_str = parts[2].strip().rstrip("%")
                try:
                    weight = float(w_str)
                except ValueError:
                    weight = 10.0
            d = mapping.setdefault(ch, {})
            if jp not in d or weight > d[jp]:
                d[jp] = weight

    lines = []
    for ch, d in sorted(mapping.items()):
        ordered = sorted(d.items(), key=lambda kv: (-kv[1], kv[0]))
        max_w = ordered[0][1]
        # Keep readings with weight > 0 when a positive-weight reading exists; cap at top 3
        kept = [k for k, w in ordered if (w > 0 or max_w == 0)][:3]
        lines.append(f"{ch}\t{','.join(kept)}")
    payload = ("\n".join(lines) + "\n").encode("utf-8")
    with gzip.open(dst_path, "wb", compresslevel=9) as gz:
        gz.write(payload)
    print(f"jyutping: {len(mapping)} chars -> {os.path.getsize(dst_path):,} bytes ({dst_path})")


def build_thumb_png(dst_path: str) -> None:
    """Generate a crisp 256x256 Emby-green themed icon PNG without external deps."""
    w = h = 256
    rows = []
    cx, cy = w / 2.0, h / 2.0
    for y in range(h):
        row = bytearray([0])  # filter type 0
        for x in range(w):
            # Rounded square background (#52B54B -> #2E8B57 gradient)
            dx = max(abs(x - cx) - 88, 0)
            dy = max(abs(y - cy) - 88, 0)
            dist = (dx * dx + dy * dy) ** 0.5
            if dist > 32:
                row.extend((0, 0, 0, 0))
                continue
            t = (x + y) / (w + h)
            r = int(82 * (1 - t) + 38 * t)
            g = int(181 * (1 - t) + 140 * t)
            b = int(75 * (1 - t) + 88 * t)
            a = 255 if dist <= 30 else int(255 * max(0.0, (32 - dist) / 2.0))

            # Draw stylized magnifying glass + skip arrow in white
            # Circle ring centered at (112, 114), radius 44..56
            md = ((x - 112) ** 2 + (y - 114) ** 2) ** 0.5
            in_ring = 38 <= md <= 52
            # Handle from (146, 148) to (188, 190)
            hx = x - 146
            hy = y - 148
            in_handle = 0 <= hx <= 46 and 0 <= hy <= 46 and abs(hx - hy) <= 10
            # Play/skip triangle inside ring
            in_tri = (98 <= x <= 130) and (abs(y - 114) <= (130 - x) * 0.65)
            if in_ring or in_handle or in_tri:
                row.extend((255, 255, 255, a))
            else:
                row.extend((r, g, b, a))
        rows.append(bytes(row))

    raw_data = b"".join(rows)

    def chunk(tag: bytes, data: bytes) -> bytes:
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", zlib.compress(raw_data, 9)) + chunk(b"IEND", b"")
    with open(dst_path, "wb") as f:
        f.write(png)
    print(f"thumb.png: {len(png):,} bytes ({dst_path})")


if __name__ == "__main__":
    build_jieba_dict("/tmp/dict.txt.big", os.path.join(OUT_DIR, "jieba_dict.txt.gz"))
    build_jyutping_dict("/tmp/jyutping.yaml", os.path.join(OUT_DIR, "jyutping.txt.gz"))
    build_thumb_png(os.path.join(OUT_DIR, "thumb.png"))
