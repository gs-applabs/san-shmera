"""Validate PNG dimensions and physical DPI metadata, without third-party dependencies."""
import pathlib
import struct
import sys

def read_png(path):
    with path.open("rb") as f:
        assert f.read(8) == b"\x89PNG\r\n\x1a\n", path
        width = height = None
        density = None
        while True:
            header = f.read(8)
            if not header:
                break
            length, kind = struct.unpack(">I4s", header)
            if kind == b"IHDR":
                width, height = struct.unpack(">II", f.read(8))
                f.seek(length - 8 + 4, 1)
            elif kind == b"pHYs":
                density = struct.unpack(">IIB", f.read(length))
                f.seek(4, 1)
            elif kind == b"IEND":
                break
            else:
                f.seek(length + 4, 1)
        return width, height, density

root = pathlib.Path(sys.argv[1])
for theme in ("heritage-dark", "heritage-light"):
    dims = []
    for dpi in (120, 144, 192):
        p = root / f"wpf-scale-{theme}-{dpi}.png"
        w, h, density = read_png(p)
        assert w and h and density, f"Missing PNG metadata: {p}"
        assert density[2] == 1 and abs(density[0] * .0254 - dpi) < 1 and abs(density[1] * .0254 - dpi) < 1, (p, density)
        dims.append((w / (dpi / 96), h / (dpi / 96)))
    assert all(abs(w-dims[0][0]) < 2 and abs(h-dims[0][1]) < 2 for w,h in dims), dims
    print(f"PASS: {theme}, 125/150/200% render dimensions and DPI metadata")

# Large virtual viewport; not physical monitor certification.
for theme in ("heritage-dark", "heritage-light"):
    p = root / f"wpf-large-{theme}-192.png"
    w,h,density = read_png(p)
    assert w and h and density and density[2] == 1, p
    assert abs(density[0]*.0254-192)<1 and abs(density[1]*.0254-192)<1, p
    assert abs(w-3840)<=2 and abs(h-2160)<=2, (p,w,h)
    print(f"PASS: {theme}, large virtual viewport {w}x{h} at 200%; physical monitor not certified")

# Startup splash and existing Appearance card: actual WPF visuals, rendered at virtual DPI.
for theme in ("heritage-dark", "heritage-light"):
    for language in ("el", "en"):
        for surface in ("splash", "settings"):
            dims = []
            for dpi in (96, 192):
                p = root / f"wpf-startup-{surface}-{theme}-{language}-{dpi}.png"
                w,h,density = read_png(p)
                assert w and h and density and density[2] == 1, p
                assert abs(density[0]*.0254-dpi)<1 and abs(density[1]*.0254-dpi)<1, (p,density)
                dims.append((w/(dpi/96),h/(dpi/96)))
            assert all(abs(w-dims[0][0])<2 and abs(h-dims[0][1])<2 for w,h in dims), dims
            print(f"PASS: startup {surface}, {theme}/{language}, 100/200% virtual DPI")

# Calendar tools explicit layout at the narrow and wide viewport.
for theme in ("heritage-dark", "heritage-light"):
    for label, expected in (("compact", (810, 580)), ("wide", (1240, 780))):
        for section in ("top", "bottom"):
            p = root / f"wpf-tools-{theme}-{label}-{section}.png"
            w, h, density = read_png(p)
            assert w and h and density and density[2] == 1, p
            assert abs(density[0] * .0254 - 96) < 1 and abs(density[1] * .0254 - 96) < 1, p
            assert abs(w - expected[0]) <= 2 and abs(h - expected[1]) <= 2, (p, w, h)
        print(f"PASS: Calendar tools {theme}/{label}, top/bottom explicit viewport")
