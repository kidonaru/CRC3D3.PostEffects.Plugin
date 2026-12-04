"""空のグラデーションの段差（バンディング）と、2 枚の画像の差を測る。

使い方:
    python tools/banding-metrics.py <png> [--rect x,y,w,h]
        矩形の中の G・B の mean run と最大ジャンプを 1 行で出す
    python tools/banding-metrics.py <png-a> <png-b> [--rect x,y,w,h]
        2 枚それぞれの上の 1 行に加えて、最大差・DIFF_THRESHOLD 超過画素数・黒白画素数の変化を出す
    python tools/banding-metrics.py --audit <dir> [--baseline none]
        tools/precision-audit.md の手順で撮った画像を、行ごとの揺れと 32bit↔64bit の差の表 (Markdown) にする。
        比較セルは「最大差 / DIFF_THRESHOLD 超過画素数 / 基準行の最大差を超える画素数」

指標の定義は docs/superpowers/plans/2026-12-05-banding-dither.md の Global Constraints に固定してある。
値はすべて 0〜255 の 8bit 値で扱う。--rect を省くと画像全体を矩形にする。
画素の差は矩形の中だけで数え、黒・白の画素は画像全体で数える。
"""

import argparse
import re
import sys
from pathlib import Path

import numpy as np
from PIL import Image

CHANNELS = {"R": 0, "G": 1, "B": 2}
REPORTED_CHANNELS = ("G", "B")
DIFF_THRESHOLD = 2


def load_rgb(path):
    """PNG を (高さ, 幅, 3) の int32 配列で読む。"""
    return np.asarray(Image.open(path).convert("RGB"), dtype=np.int32)


def parse_rect(text, width, height):
    """'x,y,w,h' を (x, y, w, h) にする。省略なら画像全体。画像の外へはみ出す矩形はエラーにする。"""
    if text is None:
        return 0, 0, width, height
    try:
        x, y, w, h = (int(v) for v in text.split(","))
    except ValueError:
        raise SystemExit(f"--rect は x,y,w,h の 4 つの整数で指定してください: {text}")
    if w <= 0 or h <= 0 or x < 0 or y < 0 or x + w > width or y + h > height:
        raise SystemExit(f"--rect が画像 ({width}x{height}) の外にはみ出しています: {text}")
    return x, y, w, h


def crop(image, rect):
    x, y, w, h = rect
    return image[y:y + h, x:x + w]


def mean_run(channel):
    """各列で縦に同じ値が続く長さの平均を取り、それを全列で平均する。channel は (高さ, 幅)。"""
    height = channel.shape[0]
    changes = np.count_nonzero(np.diff(channel, axis=0) != 0, axis=0)
    runs_per_column = changes + 1
    return float(np.mean(height / runs_per_column))


def max_jump(channel):
    """各行の平均値を縦に並べたプロファイルで、隣り合う行の差の絶対値の最大。"""
    profile = channel.mean(axis=1)
    if profile.size < 2:
        return 0.0
    return float(np.max(np.abs(np.diff(profile))))


def banding_line(path, image, rect):
    region = crop(image, rect)
    parts = []
    for name in REPORTED_CHANNELS:
        channel = region[:, :, CHANNELS[name]]
        parts.append(f"{name} meanRun {mean_run(channel):.2f} maxJump {max_jump(channel):.3f}")
    return f"{path}: " + " | ".join(parts)


def pixel_diff(a, b):
    """画素ごとの R・G・B の差の絶対値の最大。2 枚の大きさが違えば終了する。"""
    # NumPy のブロードキャストに任せる案は採らない。大きさの違う 2 枚でもエラーにならず、別の領域の差が出る
    if a.shape != b.shape:
        raise SystemExit(f"2 枚の大きさが違います: {a.shape[1::-1]} と {b.shape[1::-1]}")
    return np.max(np.abs(a - b), axis=2)


def count_black_white(image):
    black = int(np.count_nonzero(np.all(image == 0, axis=2)))
    white = int(np.count_nonzero(np.all(image == 255, axis=2)))
    return black, white


def compare_line(a, b, rect):
    diff = pixel_diff(crop(a, rect), crop(b, rect))
    black_a, white_a = count_black_white(a)
    black_b, white_b = count_black_white(b)
    total = a.shape[0] * a.shape[1]
    return (
        f"diff max {int(diff.max())} pixels>{DIFF_THRESHOLD} {int(np.count_nonzero(diff > DIFF_THRESHOLD))} | "
        f"black {black_a}->{black_b} ({(black_b - black_a) / total * 100:+.4f}%) | "
        f"white {white_a}->{white_b} ({(white_b - white_a) / total * 100:+.4f}%)"
    )


AUDIT_NAME = re.compile(r"^(?P<row>.+)_(?P<bits>32|64)_(?P<shot>\d+)\.png$")


def diff_stats(diff, over):
    """(最大差, DIFF_THRESHOLD 超過画素数, over 超過画素数) を返す。"""
    return int(diff.max()), int(np.count_nonzero(diff > DIFF_THRESHOLD)), int(np.count_nonzero(diff > over))


def variation(images, over):
    """同じ条件で撮った複数枚の自然な変動。全ての組の diff_stats を項目ごとに最大を取ったもの。"""
    worst = (0, 0, 0)
    for i in range(len(images)):
        for j in range(i + 1, len(images)):
            stats = diff_stats(pixel_diff(images[i], images[j]), over)
            worst = tuple(max(w, s) for w, s in zip(worst, stats))
    return worst


def audit(directory, baseline):
    """<行>_<32|64>_<番号>.png を行ごとの監査表にする。

    比較セルは最大差・DIFF_THRESHOLD 超過画素数・基準行の 32↔64 の最大差を超える画素数。
    """
    shots = {}
    for path in sorted(Path(directory).glob("*.png"), key=lambda p: p.stat().st_mtime):
        match = AUDIT_NAME.match(path.name)
        if match:
            row = shots.setdefault(match["row"], {"32": {}, "64": {}})
            row[match["bits"]][int(match["shot"])] = path
    if baseline not in shots or not shots[baseline]["32"] or not shots[baseline]["64"]:
        raise SystemExit(f"基準の行 {baseline} の 32bit と 64bit の画像が揃っていません: {directory}")

    def first(row, bits):
        return load_rgb(shots[row][bits][min(shots[row][bits])])

    base_max = int(pixel_diff(first(baseline, "32"), first(baseline, "64")).max())
    print(f"各セルは「最大値 / 差が {DIFF_THRESHOLD} を超える画素 / 差が {base_max} (基準の行の 32↔64 の最大) を超える画素」")
    print()
    print("| 行 | 32bit の揺れ | 64bit の揺れ | 32↔64 の差 | 差の平均 |")
    print("|---|---|---|---|---|")
    for row, bits in shots.items():
        if not bits["32"] or not bits["64"]:
            print(f"| {row} | 32bit か 64bit の画像が欠けている | | | |")
            continue
        low = [load_rgb(bits["32"][k]) for k in sorted(bits["32"])]
        high = [load_rgb(bits["64"][k]) for k in sorted(bits["64"])]
        diff = pixel_diff(low[0], high[0])
        stats = (variation(low, base_max), variation(high, base_max), diff_stats(diff, base_max))
        cells = [" / ".join(str(v) for v in s) for s in stats] + [f"{diff.mean():.2f}"]
        print(f"| {row} | " + " | ".join(cells) + " |")


def main(argv):
    parser = argparse.ArgumentParser(description="空の段差と 2 枚の画像の差を測る")
    parser.add_argument("images", nargs="*", help="PNG を 1 枚か 2 枚")
    parser.add_argument("--rect", help="測る矩形 x,y,w,h（左上原点・px）。省略で画像全体")
    parser.add_argument("--audit", metavar="DIR", help="精度の監査で撮った画像のフォルダ。行ごとの表を出す")
    parser.add_argument("--baseline", default="none", help="--audit の基準の行 (エフェクトなし) の名前")
    args = parser.parse_args(argv)

    if args.audit:
        audit(args.audit, args.baseline)
        return
    if not 1 <= len(args.images) <= 2:
        raise SystemExit("画像は 1 枚か 2 枚で指定してください")

    images = [load_rgb(path) for path in args.images]
    height, width = images[0].shape[:2]
    if len(images) == 2 and images[1].shape != images[0].shape:
        raise SystemExit(f"2 枚の大きさが違います: {images[0].shape[1::-1]} と {images[1].shape[1::-1]}")
    rect = parse_rect(args.rect, width, height)

    for path, image in zip(args.images, images):
        print(banding_line(path, image, rect))
    if len(images) == 2:
        print(compare_line(images[0], images[1], rect))


if __name__ == "__main__":
    # 端末の既定の文字コードに任せる形は採らない。Windows の cp932 では Git Bash に日本語が化けて出る
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    main(sys.argv[1:])
