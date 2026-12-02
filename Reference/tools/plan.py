"""Render campus_local.json to an SVG plan (optionally over an imagery URL for checking).

usage: python -I -X utf8 plan.py <campus_local.json> <out.svg> [background_image_url] [px_per_m]
"""
import sys, json, html
src, out = sys.argv[1], sys.argv[2]
bg = sys.argv[3] if len(sys.argv) > 3 and sys.argv[3] != '-' else None
S = float(sys.argv[4]) if len(sys.argv) > 4 else 4.0
d = json.load(open(src, encoding='utf-8'))
X0, X1, Z0, Z1 = -140, 140, -150, 135
W, H = (X1 - X0) * S, (Z1 - Z0) * S


def P(x, z):
    return f'{(x - X0) * S:.1f},{(Z1 - z) * S:.1f}'


o = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{W:.0f}" height="{H:.0f}" viewBox="0 0 {W:.0f} {H:.0f}" font-family="sans-serif">']
if bg:
    o.append(f'<image href="{html.escape(bg)}" x="0" y="0" width="{W:.0f}" height="{H:.0f}" preserveAspectRatio="none"/>')
else:
    o.append(f'<rect width="{W:.0f}" height="{H:.0f}" fill="#f6f6f2"/>')
fillop = '0' if bg else '0.6'
for a in d['areas']:
    col = {'campus_boundary': '#d22', }.get(a['role'], '#6a6')
    if a['tags'].get('leisure') == 'pitch':
        col = '#2a2'
    o.append(f'<polygon points="{" ".join(P(*p) for p in a["footprint_xz"])}" fill="{col}" fill-opacity="{0 if a["role"]=="campus_boundary" else 0.15}" stroke="{col}" stroke-width="2" stroke-dasharray="{"8,4" if a["role"]=="campus_boundary" else ""}"/>')
for l in d['lines']:
    hw = l['tags'].get('highway')
    col = '#999' if hw in ('footway', 'path', 'steps') else '#555'
    o.append(f'<polyline points="{" ".join(P(*p) for p in l["points_xz"])}" fill="none" stroke="{col}" stroke-width="{1.5 if col=="#999" else 3}" stroke-opacity="0.8"/>')
for b in d['context_buildings']:
    o.append(f'<polygon points="{" ".join(P(*p) for p in b["footprint_xz"])}" fill="#bbb" fill-opacity="{fillop}" stroke="#888" stroke-width="1.5"/>')
for b in d['buildings']:
    col = '#36c' if b['map_no'] else '#e80'
    o.append(f'<polygon points="{" ".join(P(*p) for p in b["footprint_xz"])}" fill="{col}" fill-opacity="{0.15 if bg else 0.45}" stroke="{col}" stroke-width="2.5"/>')
    cx, cz = b['centroid_xz']
    lab = f'{b["map_no"] or "?"} {b["name"].split("(")[0]}'
    x, y = P(cx, cz).split(',')
    o.append(f'<text x="{x}" y="{y}" font-size="{3.5*S:.0f}" text-anchor="middle" fill="#fff" stroke="#000" stroke-width="3" paint-order="stroke">{html.escape(lab)}</text>')
for p in d['points']:
    if p.get('source'):
        x, y = P(*p['xz']).split(',')
        o.append(f'<circle cx="{x}" cy="{y}" r="5" fill="#f0f" stroke="#000"/><text x="{float(x)+7}" y="{float(y)-4}" font-size="{2.6*S:.0f}" fill="#f0f" stroke="#000" stroke-width="2" paint-order="stroke">{html.escape(p["tags"]["name"])}</text>')
    elif 'entrance' in p['tags']:
        x, y = P(*p['xz']).split(',')
        o.append(f'<rect x="{float(x)-3}" y="{float(y)-3}" width="6" height="6" fill="#ff0" stroke="#000"/>')
# grid every 50 m + origin + north arrow
for gx in range(-100, 141, 50):
    x = (gx - X0) * S
    o.append(f'<line x1="{x}" y1="0" x2="{x}" y2="{H}" stroke="#09f" stroke-opacity="0.35"/><text x="{x+2}" y="{H-4}" font-size="11" fill="#09f">x={gx}</text>')
for gz in range(-150, 136, 50):
    y = (Z1 - gz) * S
    o.append(f'<line x1="0" y1="{y}" x2="{W}" y2="{y}" stroke="#09f" stroke-opacity="0.35"/><text x="2" y="{y-2}" font-size="11" fill="#09f">z={gz}</text>')
ox, oy = P(0, 0).split(',')
o.append(f'<circle cx="{ox}" cy="{oy}" r="6" fill="none" stroke="#09f" stroke-width="2"/>')
o.append(f'<text x="{W-40}" y="30" font-size="22" font-weight="bold" fill="#000" stroke="#fff" stroke-width="3" paint-order="stroke">N ↑</text>')
o.append(f'<text x="8" y="20" font-size="12" fill="#000" stroke="#fff" stroke-width="3" paint-order="stroke">Local plan, 1 unit = 1 m, origin {d["meta"]["origin"]["lat"]},{d["meta"]["origin"]["lon"]}. Data (c) OpenStreetMap contributors (ODbL). Magenta = seoil.ac.kr markers, yellow = OSM entrances.</text>')
o.append('</svg>')
open(out, 'w', encoding='utf-8').write('\n'.join(o))
lonmin = d['meta']['origin']['lon'] + X0 / d['meta']['KX_m_per_deg_lon']
lonmax = d['meta']['origin']['lon'] + X1 / d['meta']['KX_m_per_deg_lon']
latmin = d['meta']['origin']['lat'] + Z0 / d['meta']['KZ_m_per_deg_lat']
latmax = d['meta']['origin']['lat'] + Z1 / d['meta']['KZ_m_per_deg_lat']
print(f'bbox {lonmin:.7f},{latmin:.7f},{lonmax:.7f},{latmax:.7f} size {W:.0f}x{H:.0f}')
