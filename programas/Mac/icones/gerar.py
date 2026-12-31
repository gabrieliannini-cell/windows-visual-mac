"""Gera os 17 ícones do dock (SVG desenhado aqui -> PNG 192 px pelo Inkscape).

Só biblioteca padrão. Uso: python gerar.py
"""
import math
import os
import subprocess
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

HERE = Path(__file__).resolve().parent
INKSCAPE = r"C:\Program Files\Inkscape\bin\inkscape.exe"
CX, CY, HALF = 128, 132, 118  # base: x 10..246, y 14..250


def squircle_d(steps=180, n=5.0):
    pts = []
    for i in range(steps):
        t = 2 * math.pi * i / steps
        c, s = math.cos(t), math.sin(t)
        x = CX + HALF * math.copysign(abs(c) ** (2 / n), c)
        y = CY + HALF * math.copysign(abs(s) ** (2 / n), s)
        pts.append((x, y))
    xs, ys = [p[0] for p in pts], [p[1] for p in pts]
    assert abs(min(xs) - 10) < 0.5 and abs(max(xs) - 246) < 0.5, "base x fora de 10..246"
    assert abs(min(ys) - 14) < 0.5 and abs(max(ys) - 250) < 0.5, "base y fora de 14..250"
    return "M" + " L".join(f"{x:.2f},{y:.2f}" for x, y in pts) + " Z"


SQ_D = squircle_d()


def _stops(stops):
    out = ""
    for st in stops:
        op = st[2] if len(st) > 2 else 1
        out += f'<stop offset="{st[0]}" stop-color="{st[1]}" stop-opacity="{op}"/>'
    return out


def lg(i, stops, x1=0, y1=0, x2=0, y2=1):
    return f'<linearGradient id="{i}" x1="{x1}" y1="{y1}" x2="{x2}" y2="{y2}">{_stops(stops)}</linearGradient>'


def rg(i, stops, cx=0.5, cy=0.5, r=0.5):
    return f'<radialGradient id="{i}" cx="{cx}" cy="{cy}" r="{r}">{_stops(stops)}</radialGradient>'


def circle_sub(cx, cy, r):
    return f"M{cx - r},{cy} a{r},{r} 0 1,0 {2 * r},0 a{r},{r} 0 1,0 {-2 * r},0 Z"


def S(k, body):
    """Símbolo centrado em (128,132) na base, em escala k."""
    return f'<g transform="translate(128 132) scale({k}) translate(-128 -128)">{body}</g>'


def base_defs(cols):
    c1, c2, c3 = cols
    return (
        lg("bg", [(0, c1), (0.6, c2), (1, c3)], 0, 0, 0.3, 1)
        + rg("hi", [(0, "#ffffff", 0.2), (1, "#ffffff", 0)])
        + lg("dk", [(0.55, "#000000", 0), (1, "#000000", 0.09)])
        + lg("rim", [(0, "#ffffff", 0.9), (1, "#ffffff", 0)], 0, 0, 0, 0.5)
        + f'<clipPath id="clip"><path d="{SQ_D}"/></clipPath>'
        + '<filter id="sh" x="-30%" y="-30%" width="160%" height="170%">'
        '<feGaussianBlur in="SourceAlpha" stdDeviation="4"/><feOffset dy="6"/>'
        '<feComponentTransfer><feFuncA type="linear" slope="0.35"/></feComponentTransfer>'
        '<feMerge><feMergeNode/><feMergeNode in="SourceGraphic"/></feMerge></filter>'
    )


def icon_svg(cols, defs, body):
    return (
        '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256" width="256" height="256">'
        f"<defs>{base_defs(cols)}{defs}</defs>"
        f'<path d="{SQ_D}" fill="url(#bg)"/>'
        '<g clip-path="url(#clip)">'
        '<ellipse cx="128" cy="30" rx="120" ry="70" fill="url(#hi)"/>'
        '<rect width="256" height="256" fill="url(#dk)"/>'
        f'<path d="{SQ_D}" fill="none" stroke="url(#rim)" stroke-width="3"/>'
        "</g>"
        f'<g filter="url(#sh)">{body}</g>'
        "</svg>"
    )


# ---------------------------------------------------------------- símbolos
# Cada função devolve (defs, corpo). Corpo desenhado em torno de (128,128).

def explorador():
    d = (lg("ea", [(0, "#7cc8ff"), (1, "#1d6fd6")])
         + lg("eb", [(0, "#2f7fe0"), (1, "#0f4aa0")])
         + lg("ep", [(0, "#ffffff"), (1, "#dce8f7")]))
    body = S(1.02,
        '<path d="M50 84 Q50 74 60 74 H104 L122 92 H196 Q206 92 206 102 V192 Q206 202 196 202 H60 Q50 202 50 192 Z" fill="url(#eb)"/>'
        '<rect x="68" y="58" width="120" height="116" rx="8" fill="url(#ep)"/>'
        '<path d="M84 76 H172 M84 90 H150" stroke="#b8cde8" stroke-width="4" stroke-linecap="round"/>'
        '<path d="M44 112 Q44 102 54 102 H202 Q212 102 212 112 V192 Q212 202 202 202 H54 Q44 202 44 192 Z" fill="url(#ea)"/>'
        '<path d="M50 116 H206" stroke="#ffffff" stroke-opacity=".55" stroke-width="3"/>')
    return d, body


def configuracoes():
    st = 2 * math.pi / 8
    pts = []
    for i in range(8):
        a = i * st - math.pi / 2
        for off, r in ((-0.30, 62), (-0.15, 76), (0.15, 76), (0.30, 62)):
            t = a + off * st
            pts.append((128 + r * math.cos(t), 128 + r * math.sin(t)))
    gear = "M" + " L".join(f"{x:.2f},{y:.2f}" for x, y in pts) + " Z " + circle_sub(128, 128, 44)
    d = (lg("gm", [(0, "#ffffff"), (0.45, "#aab3c0"), (1, "#4c5562")], 0, 0, 1, 1)
         + rg("gi", [(0, "#eef1f5"), (1, "#7d8796")], 0.4, 0.35, 0.7))
    body = S(1.0,
        f'<path d="{gear}" fill="url(#gm)" fill-rule="evenodd"/>'
        '<circle cx="128" cy="128" r="44" fill="none" stroke="#1c2027" stroke-opacity=".5" stroke-width="2"/>'
        '<circle cx="128" cy="128" r="33" fill="url(#gi)"/>'
        '<circle cx="128" cy="128" r="12" fill="#3a424d"/>')
    return d, body


def notas():
    d = (lg("np", [(0, "#ffffff"), (1, "#efe9d8")])
         + lg("nw", [(0, "#ffe07a"), (1, "#e09a12")])
         + lg("ne", [(0, "#ffc0cf"), (1, "#e0607f")]))
    lines = "".join(
        f'<path d="M82 {y} H{x2}" stroke="#c4bca6" stroke-width="4" stroke-linecap="round"/>'
        for y, x2 in [(80, 170), (102, 170), (124, 160), (146, 168)])
    pencil = (
        '<g transform="translate(140 176) rotate(-45) scale(0.7)">'
        '<rect x="-8" y="-10" width="110" height="20" rx="4" fill="url(#nw)"/>'
        '<rect x="-16" y="-10" width="10" height="20" rx="4" fill="#f08aa0"/>'
        '<rect x="100" y="-10" width="10" height="20" fill="#cfd6dd"/>'
        '<polygon points="110,-10 130,0 110,10" fill="#f2d2b0"/>'
        '<polygon points="124,-4 130,0 124,4" fill="#333"/></g>')
    body = S(1.0,
        '<rect x="58" y="40" width="136" height="176" rx="12" fill="url(#np)" stroke="#cfc6ae" stroke-width="2"/>'
        '<rect x="88" y="32" width="80" height="20" rx="8" fill="#e5a23a"/>'
        + lines + pencil)
    return d, body


def calculadora():
    d = (lg("cb", [(0, "#5b6470"), (1, "#2a2f37")])
         + lg("ck", [(0, "#ffffff"), (1, "#bcc4cf")])
         + lg("co", [(0, "#ffb457"), (1, "#e8701a")])
         + lg("cd", [(0, "#2f4a3c"), (1, "#101c16")]))
    keys = ""
    for r, y in enumerate([116, 138, 160, 182]):
        for c, x in enumerate([82, 106, 130, 154]):
            fill = "co" if c == 3 else "ck"
            keys += (f'<rect x="{x}" y="{y + 2}" width="20" height="18" rx="6" fill="#0b0d10" opacity=".5"/>'
                     f'<rect x="{x}" y="{y}" width="20" height="18" rx="6" fill="url(#{fill})"/>')
    body = S(1.0,
        '<rect x="66" y="40" width="124" height="176" rx="20" fill="url(#cb)"/>'
        '<rect x="66.5" y="40.5" width="123" height="175" rx="20" fill="none" stroke="#ffffff" stroke-opacity=".25" stroke-width="2"/>'
        '<rect x="82" y="56" width="92" height="46" rx="8" fill="url(#cd)"/>'
        '<rect x="92" y="70" width="64" height="8" rx="3" fill="#7fe0a8" opacity=".85"/>'
        '<rect x="92" y="84" width="38" height="8" rx="3" fill="#7fe0a8" opacity=".55"/>'
        + keys)
    return d, body


def camera():
    d = (lg("ca", [(0, "#f2f4f7"), (1, "#7d8593")])
         + lg("cbd", [(0, "#596170"), (1, "#22262d")])
         + rg("cg", [(0, "#3d6ea8"), (0.7, "#11233d"), (1, "#060d18")])
         + rg("ci", [(0, "#24518a"), (1, "#081426")]))
    body = S(1.0,
        '<rect x="48" y="76" width="160" height="124" rx="28" fill="url(#cbd)"/>'
        '<rect x="104" y="58" width="48" height="24" rx="7" fill="#3b424d"/>'
        '<rect x="180" y="92" width="16" height="10" rx="3" fill="#e8a33d"/>'
        '<circle cx="128" cy="138" r="54" fill="url(#ca)"/>'
        '<circle cx="128" cy="138" r="44" fill="url(#cg)"/>'
        '<circle cx="128" cy="138" r="20" fill="url(#ci)"/>'
        '<circle cx="116" cy="124" r="7" fill="#ffffff" opacity=".9"/>'
        '<path d="M100 150 A34 34 0 0 1 116 110" stroke="#ffffff" stroke-opacity=".35" stroke-width="4" fill="none" stroke-linecap="round"/>')
    return d, body


def captura():
    d = lg("qs", [(0, "#ffffff", 0.22), (1, "#ffffff", 0.06)])
    body = S(1.0,
        '<g fill="none" stroke="#ffffff" stroke-width="16" stroke-linecap="round" stroke-linejoin="round">'
        '<path d="M60 104 V72 Q60 60 72 60 H104"/>'
        '<path d="M152 60 H184 Q196 60 196 72 V104"/>'
        '<path d="M196 152 V184 Q196 196 184 196 H152"/>'
        '<path d="M104 196 H72 Q60 196 60 184 V152"/></g>'
        '<rect x="86" y="86" width="84" height="84" rx="8" fill="url(#qs)" stroke="#ffffff" stroke-opacity=".8" stroke-width="3" stroke-dasharray="8 6"/>'
        '<path d="M118 128 H138 M128 118 V138" stroke="#ffffff" stroke-width="6" stroke-linecap="round"/>')
    return d, body


def relogio():
    d = rg("rw", [(0, "#ffffff"), (1, "#d9dfe7")], 0.45, 0.4, 0.6)
    parts = []
    for i in range(12):
        a = math.radians(i * 30)
        big = i % 3 == 0
        r1, r2 = (58, 70) if big else (62, 70)
        w = 6 if big else 3
        parts.append(f'<line x1="{128 + r1 * math.sin(a):.1f}" y1="{128 - r1 * math.cos(a):.1f}" '
                     f'x2="{128 + r2 * math.sin(a):.1f}" y2="{128 - r2 * math.cos(a):.1f}" '
                     f'stroke="#1b1f26" stroke-width="{w}" stroke-linecap="round"/>')

    def hand(deg, length):
        a = math.radians(deg)
        return 128 + length * math.sin(a), 128 - length * math.cos(a)

    hx, hy = hand(-60, 40)  # 10h
    mx, my = hand(60, 56)  # 10 min -> 2h
    sx, sy = hand(150, 60)
    body = S(1.0,
        '<circle cx="128" cy="128" r="80" fill="url(#rw)"/>' + "".join(parts) +
        f'<line x1="128" y1="128" x2="{hx:.1f}" y2="{hy:.1f}" stroke="#1b1f26" stroke-width="12" stroke-linecap="round"/>'
        f'<line x1="128" y1="128" x2="{mx:.1f}" y2="{my:.1f}" stroke="#1b1f26" stroke-width="8" stroke-linecap="round"/>'
        f'<line x1="128" y1="128" x2="{sx:.1f}" y2="{sy:.1f}" stroke="#e5484d" stroke-width="3" stroke-linecap="round"/>'
        '<circle cx="128" cy="128" r="8" fill="#1b1f26"/>')
    return d, body


def loja():
    d = lg("lb", [(0, "#ffffff"), (1, "#c9d7ea")])
    body = S(0.88,
        '<path d="M94 98 V74 Q94 48 128 48 Q162 48 162 74 V98" fill="none" stroke="#e6edf7" stroke-width="12" stroke-linecap="round"/>'
        '<path d="M60 94 H196 L204 214 Q205 222 196 222 H60 Q51 222 52 214 Z" fill="url(#lb)"/>'
        '<path d="M66 108 H190" stroke="#2c74e6" stroke-opacity=".25" stroke-width="3"/>'
        '<circle cx="128" cy="150" r="14" fill="#2c74e6" opacity=".35"/>')
    return d, body


def paint():
    d = (lg("pw", [(0, "#d9a06a"), (1, "#8a5a32")])
         + lg("pa", [(0, "#f3d9ae"), (1, "#c99a5b")]))
    holes = [(88, 116), (116, 96), (150, 100), (92, 156)]
    cols = ["#ef4f5a", "#ffc93c", "#3fbf6b", "#3b82f6"]
    palette = ("M44 136 A84 72 0 1 0 212 136 A84 72 0 1 0 44 136 Z "
               + " ".join(circle_sub(x, y, 11) for x, y in holes)
               + " " + circle_sub(146, 172, 14))
    dots = "".join(f'<circle cx="{x}" cy="{y}" r="11" fill="{c}"/>' for (x, y), c in zip(holes, cols))
    body = S(1.04,
        f'<path d="{palette}" fill="url(#pa)" fill-rule="evenodd"/>'
        + dots +
        '<g transform="translate(186 80) rotate(35)">'
        '<rect x="-6" y="-56" width="12" height="96" rx="6" fill="url(#pw)"/>'
        '<rect x="-8" y="34" width="16" height="18" rx="3" fill="#d7dde5"/>'
        '<path d="M-8 52 Q-8 74 0 84 Q8 74 8 52 Z" fill="#3b82f6"/></g>')
    return d, body


def terminal():
    d = lg("tw", [(0, "#2a3038"), (1, "#15181e")])
    body = S(0.86,
        '<rect x="42" y="58" width="172" height="140" rx="16" fill="url(#tw)" stroke="#4a525e" stroke-width="2"/>'
        '<rect x="42" y="58" width="172" height="30" rx="16" fill="#3a414c"/>'
        '<rect x="42" y="74" width="172" height="14" fill="#3a414c"/>'
        '<circle cx="60" cy="73" r="4.5" fill="#6b7480"/><circle cx="74" cy="73" r="4.5" fill="#6b7480"/>'
        '<circle cx="88" cy="73" r="4.5" fill="#6b7480"/>'
        '<polyline points="74,116 98,134 74,152" fill="none" stroke="#5ee6a8" stroke-width="13" stroke-linecap="round" stroke-linejoin="round"/>'
        '<rect x="112" y="146" width="46" height="11" rx="5" fill="#5ee6a8"/>')
    return d, body


def fotos():
    d = (lg("fm", [(0, "#ffffff"), (1, "#e7ebf1")])
         + lg("fs", [(0, "#ffe2a8"), (1, "#ff9f7a")]))
    body = S(1.0,
        '<rect x="48" y="56" width="160" height="144" rx="16" fill="url(#fm)"/>'
        '<rect x="60" y="68" width="136" height="120" rx="8" fill="url(#fs)"/>'
        '<circle cx="160" cy="104" r="14" fill="#fff4cf"/>'
        '<path d="M60 188 L108 124 L140 160 L160 136 L196 188 Z" fill="#7a5cc9"/>'
        '<path d="M60 188 L94 152 L120 176 L138 164 L196 188 Z" fill="#3b2f7a"/>')
    return d, body


def midia():
    d = lg("mg", [(0, "#ffffff", 0.95), (1, "#ffffff", 0.45)])
    body = S(0.9,
        '<g transform="translate(-31 0)">'
        '<path d="M80 62 L178 128 L80 194 Z" fill="url(#mg)" stroke="#ffffff" stroke-width="16" stroke-linejoin="round"/>'
        '<path d="M196 92 Q212 128 196 164" fill="none" stroke="#ffffff" stroke-opacity=".75" stroke-width="9" stroke-linecap="round"/>'
        '<path d="M212 78 Q238 128 212 178" fill="none" stroke="#ffffff" stroke-opacity=".75" stroke-width="9" stroke-linecap="round"/></g>')
    return d, body


def gravador():
    d = (lg("gmic", [(0, "#ffffff"), (1, "#9aa3ae")])
         + lg("gy", [(0, "#ffffff"), (1, "#c3cad3")]))
    grille = "".join(f'<path d="M112 {y} H144" stroke="#7b8490" stroke-width="3" stroke-opacity=".6"/>'
                     for y in (66, 78, 90, 102))
    body = S(0.9,
        '<rect x="100" y="36" width="56" height="108" rx="28" fill="url(#gmic)"/>'
        + grille +
        '<path d="M74 116 V140 Q74 186 128 186 Q182 186 182 140 V116" fill="none" stroke="url(#gy)" stroke-width="12" stroke-linecap="round"/>'
        '<path d="M128 186 V214 M96 218 H160" stroke="#ffffff" stroke-width="12" stroke-linecap="round"/>')
    return d, body


def tarefas():
    d = lg("tg", [(0, "#3ddc84", 0.4), (1, "#3ddc84", 0)])
    pts = [(66, 180), (98, 150), (124, 164), (156, 108), (186, 96)]
    line = " ".join(f"{x},{y}" for x, y in pts)
    grid = "".join(f'<path d="M66 {y} H190" stroke="#ffffff" stroke-opacity=".12" stroke-width="2"/>'
                   for y in (80, 120, 160))
    body = S(1.0,
        '<rect x="52" y="52" width="152" height="152" rx="22" fill="#ffffff" fill-opacity=".06" stroke="#ffffff" stroke-opacity=".2" stroke-width="2"/>'
        + grid +
        f'<polygon points="66,200 {line} 186,200" fill="url(#tg)"/>'
        f'<polyline points="{line}" fill="none" stroke="#3ddc84" stroke-width="9" stroke-linecap="round" stroke-linejoin="round"/>'
        '<circle cx="186" cy="96" r="9" fill="#3ddc84" stroke="#ffffff" stroke-width="3"/>')
    return d, body


def seguranca():
    d = (lg("sg", [(0, "#f2fdff"), (0.5, "#8fe0ea"), (1, "#2aa3b5")])
         + lg("sk", [(0, "#0f5f6b"), (1, "#0a4650")]))
    body = S(0.94,
        '<path d="M128 42 L192 66 V120 Q192 182 128 216 Q64 182 64 120 V66 Z" fill="url(#sg)"/>'
        '<path d="M128 54 L184 74 V120 Q184 170 128 200 Q72 170 72 120 V74 Z" fill="none" stroke="#ffffff" stroke-opacity=".5" stroke-width="3"/>'
        '<polyline points="96,130 120,154 162,108" fill="none" stroke="url(#sk)" stroke-width="16" stroke-linecap="round" stroke-linejoin="round"/>')
    return d, body


def navegador():
    d = (rg("nb", [(0, "#a8ecff"), (0.6, "#2a8ce8"), (1, "#0d3f96")], 0.35, 0.3, 0.75)
         + '<clipPath id="nc"><circle cx="128" cy="128" r="78"/></clipPath>')
    body = S(1.0,
        '<circle cx="128" cy="128" r="78" fill="url(#nb)"/>'
        '<g clip-path="url(#nc)">'
        '<path d="M74 84 Q96 66 118 80 Q128 96 116 110 Q122 130 108 150 Q96 168 86 146 Q72 124 74 84 Z" fill="#5fd38a"/>'
        '<path d="M140 70 Q170 60 196 76 Q206 96 190 110 Q168 116 152 104 Q138 92 140 70 Z" fill="#5fd38a"/>'
        '<path d="M150 128 Q170 124 180 140 Q176 160 158 158 Q146 146 150 128 Z" fill="#5fd38a"/>'
        '<ellipse cx="128" cy="128" rx="36" ry="78" fill="none" stroke="#ffffff" stroke-opacity=".45" stroke-width="3"/>'
        '<path d="M50 128 H206 M56 96 H200 M56 160 H200" stroke="#ffffff" stroke-opacity=".4" stroke-width="3"/>'
        '</g>'
        '<circle cx="128" cy="128" r="78" fill="none" stroke="#ffffff" stroke-opacity=".35" stroke-width="3"/>'
        '<ellipse cx="98" cy="92" rx="34" ry="18" transform="rotate(-30 98 92)" fill="#ffffff" fill-opacity=".35"/>')
    return d, body


def email():
    d = lg("ew", [(0, "#ffffff"), (1, "#e6edf7")])
    body = S(0.9,
        '<rect x="44" y="70" width="168" height="124" rx="16" fill="url(#ew)"/>'
        '<path d="M50 80 L128 140 L206 80" fill="none" stroke="#9fb6d6" stroke-width="7" stroke-linecap="round" stroke-linejoin="round"/>'
        '<path d="M50 190 L112 134 M206 190 L144 134" stroke="#c9d7ec" stroke-width="5" stroke-linecap="round"/>')
    return d, body


ICONS = [
    ("explorador", ("#f7fafe", "#dfe9f5", "#c3d3e8"), explorador),
    ("configuracoes", ("#5b626c", "#2f343c", "#16191e"), configuracoes),
    ("notas", ("#fff6d6", "#f7e7b0", "#e8cd7a"), notas),
    ("calculadora", ("#4a505a", "#2b3038", "#14171c"), calculadora),
    ("camera", ("#f5f6f8", "#d7dbe2", "#aeb5c0"), camera),
    ("captura", ("#a78bfa", "#6d4fe0", "#3f22a6"), captura),
    ("relogio", ("#3a3d44", "#15171b", "#050506"), relogio),
    ("loja", ("#6cb8ff", "#2c74e6", "#1747b0"), loja),
    ("paint", ("#ffffff", "#f0f2f5", "#d3d9e1"), paint),
    ("terminal", ("#3b424c", "#1a1d23", "#0b0c0f"), terminal),
    ("fotos", ("#ffb36b", "#ff5f7e", "#7a3fb8"), fotos),
    ("midia", ("#ffa64a", "#ff4f74", "#b81f78"), midia),
    ("gravador", ("#ff6a6a", "#e0313c", "#8f1828"), gravador),
    ("tarefas", ("#334050", "#1a212b", "#0a0d12"), tarefas),
    ("seguranca", ("#2c8f9b", "#17606b", "#0b3c45"), seguranca),
    ("navegador", ("#41c0c8", "#2373d6", "#123f8f"), navegador),
    ("email", ("#5cb0ff", "#2368e0", "#153fa6"), email),
]


def export(name, svg):
    fd, tmp = tempfile.mkstemp(suffix=".svg")
    with os.fdopen(fd, "w", encoding="utf-8") as f:
        f.write(svg)
    try:
        subprocess.run(
            [INKSCAPE, tmp, "--export-type=png",
             f"--export-filename={HERE / (name + '.png')}", "-w", "192", "-h", "192",
             "--export-background-opacity=0"],
            check=True, capture_output=True)
    finally:
        os.remove(tmp)


def main():
    assert len(ICONS) == 17
    with ThreadPoolExecutor(4) as pool:
        list(pool.map(lambda i: export(i[0], icon_svg(i[1], *i[2]())), ICONS))
    print("ok", len(ICONS))


if __name__ == "__main__":
    main()
