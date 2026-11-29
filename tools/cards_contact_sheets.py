#!/usr/bin/env python3
"""Собирает скриншоты карточек оперативников в 3 контактных листа.

Используется после tools/cards_smoke.ps1: листы удобно отдавать
суб-агентам по одному (не больше трёх изображений за раз).
"""

from __future__ import annotations

import argparse
import json
import math
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


def load_font(size: int):
    for name in ("arial.ttf", "segoeui.ttf", "DejaVuSans.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default()


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--manifest", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--per-sheet", type=int, default=10)
    args = parser.parse_args()

    manifest = json.loads(Path(args.manifest).read_text(encoding="utf-8"))
    items = [item for item in manifest if item.get("ok")]
    out_dir = Path(args.out)
    out_dir.mkdir(parents=True, exist_ok=True)

    font = load_font(16)
    columns = 3
    cell_w = 440
    cell_h = 390
    label_h = 24
    sheets = []

    for sheet_index in range(0, len(items), args.per_sheet):
        batch = items[sheet_index : sheet_index + args.per_sheet]
        rows = math.ceil(len(batch) / columns)
        sheet = Image.new("RGB", (columns * cell_w, rows * (cell_h + label_h)), "#121212")
        draw = ImageDraw.Draw(sheet)
        for index, item in enumerate(batch):
            column = index % columns
            row = index // columns
            x = column * cell_w
            y = row * (cell_h + label_h)
            draw.text((x + 8, y + 3), item.get("name", ""), fill="#F2F2F2", font=font)
            try:
                image = Image.open(item["path"]).convert("RGB")
            except Exception:
                continue
            image = image.resize((cell_w - 16, cell_h - 8), Image.Resampling.LANCZOS)
            sheet.paste(image, (x + 8, y + label_h))
        target = out_dir / f"sheet-{len(sheets) + 1}.png"
        sheet.save(target)
        sheets.append(str(target))

    print("\n".join(sheets))


if __name__ == "__main__":
    main()
