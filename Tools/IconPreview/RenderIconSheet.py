"""Draws every build toolbar icon to a PNG sheet, straight from BuildIcons.cs, so the set can be looked over without Unity.

Run from the repository root (needs Pillow):
    python3 Tools/IconPreview/RenderIconSheet.py Assets/Scripts/Simulation/Blueprints/BuildIcons.cs LookTests/m4-art/ToolbarIconsPreview.png
It mirrors how Hud.Palette.cs paints the shapes; the game itself does not use this file.
"""
import re, sys
from PIL import Image, ImageDraw, ImageFont
src = open(sys.argv[1]).read()
out = sys.argv[2]
consts = dict(re.findall(r'public const string (\w+) = "([^"]+)";', src))
icons = {}
for k, v in re.findall(r'\{ ("[^"]+"|\w+), "([^"]+)" \},', src):
    icons[k.strip('"') if k.startswith('"') else consts[k]] = v
PAL = dict(W=(240,242,247), w=(184,191,205), g=(128,137,156), d=(72,80,100), R=(234,88,86), r=(176,58,64), O=(244,150,66),
           Y=(250,212,86), G=(112,204,112), n=(58,140,82), B=(96,166,240), b=(56,108,186), C=(150,220,242), T=(214,164,108),
           t=(150,102,64), P=(176,132,232), K=(24,28,40))
INK = PAL['K']; IDLE = (51,56,69); PANEL=(20,23,31); OUT = 1.3
def colour(key, accent, locked):
    if key == 'A': c = accent
    elif key == 'a': c = (int(accent[0]*.68), int(accent[1]*.68), int(accent[2]*.72))
    else: c = PAL[key]
    if locked and key != 'K':
        g = 0.3*c[0] + 0.59*c[1] + 0.11*c[2]
        v = int(g*0.55 + 38); c = (v, v, int(v*1.06))
    return c
def line(d, pts, w, col):
    d.line(pts, fill=col, width=max(1, round(w)), joint='curve')
    for x, y in (pts[0], pts[-1]) + tuple(pts): d.ellipse([x-w/2, y-w/2, x+w/2, y+w/2], fill=col)
def draw_icon(spec, accent, px, locked=False, bg=IDLE):
    S = 4; n = px*S; k = n/32.0
    im = Image.new('RGB', (n, n), bg); d = ImageDraw.Draw(im)
    for part in spec.split(';'):
        t = part.replace(',', ' ').split()
        if not t: continue
        op, key, nums = t[0], t[1], [float(x) for x in t[2:]]
        col = colour(key, accent, locked); ink = INK
        if op in 'Rr':
            x, y, w, h = nums; nums = [x, y, x+w, y, x+w, y+h, x, y+h]; op = 'P' if op == 'R' else 'p'
        if op in 'Pp':
            pts = [(nums[i]*k, nums[i+1]*k) for i in range(0, len(nums), 2)]
            d.polygon(pts, fill=col)
            if op == 'P': line(d, pts + [pts[0]], OUT*k, ink)
        elif op in 'Cc':
            x, y, r = [v*k for v in nums]
            if op == 'C': d.ellipse([x-r-OUT*k/2, y-r-OUT*k/2, x+r+OUT*k/2, y+r+OUT*k/2], fill=ink); r -= OUT*k/2
            d.ellipse([x-r, y-r, x+r, y+r], fill=col)
        elif op == 'L':
            pts = [(nums[i]*k, nums[i+1]*k) for i in range(1, len(nums), 2)]
            line(d, pts, nums[0]*k, col)
    if locked:
        # flask badge, lower right
        cx, cy, r = 25.5*k, 25.5*k, 6.2*k
        d.ellipse([cx-r, cy-r, cx+r, cy+r], fill=PANEL)
        tint = (158,168,189)
        f = lambda *p: [(cx+p[i]*k, cy+p[i+1]*k) for i in range(0, len(p), 2)]
        line(d, f(-1.2,-3.6, -1.2,-1, -3.4,3, 3.4,3, 1.2,-1, 1.2,-3.6), 1.0*k, tint)
        line(d, f(-2.2,-3.6, 2.2,-3.6), 1.0*k, tint)
        d.polygon(f(-2.4,1.2, 2.4,1.2, 3.4,3, -3.4,3), fill=tint)
    return im.resize((px, px), Image.LANCZOS)
TINT = dict(select=(140,191,255), infrastructure=(204,204,217), transport=(242,204,102), homes=(153,230,153), offices=(153,204,255),
            shops=(255,179,128), services=(255,153,166), utilities=(255,230,89), demolish=(255,128,128))
def name(i): return i.split('.',1)[1].replace('office_','').replace('shop_','').replace('elevator_','').replace('_station','').replace('_',' ') if 'elevated' in i else i.split('.',1)[1].replace('office_','').replace('shop_','').replace('elevator_','').replace('_',' ')
groups = [
 ('Toolbar categories', None, ['toolbar.select','toolbar.infrastructure','toolbar.transport','toolbar.homes','toolbar.offices','toolbar.shops','toolbar.services','toolbar.utilities','toolbar.demolish']),
 ('Infrastructure', 'infrastructure', ['toolbar.floor','room.lobby','room.sky_lobby','room.parking_garage','room.transit_station']),
 ('Transport', 'transport', ['transport.stairs','transport.escalator','transport.elevator_standard','transport.elevator_express','transport.elevator_service','transport.elevator_freight']),
 ('Homes', 'homes', ['room.apartment_small','room.crew_quarters','room.technician_studio','room.professional_suite','room.research_residence']),
 ('Offices', 'offices', ['room.office_small','room.office_construction','room.office_civil_engineering','room.office_software','room.office_repair','room.office_marketing','room.lab','room.office_medical_devices','room.office_automotive','room.bank_branch','room.brokerage','room.investment_house','room.office_systems_ops']),
 ('Shops', 'shops', ['room.food_counter','room.shop_provisions','room.lounge','room.shop_pharmacy','room.market_hall','room.shop_outfitter','room.shop_books','room.restaurant','room.club','room.gym','room.theatre']),
 ('Services', 'services', ['room.garden','room.security_post','room.clinic','room.maintenance_bay','room.hydroponics','room.kitchen','room.sanitation','room.storage','room.loading_dock','room.docking_port','room.skybridge','room.owners_residence','room.gallery','room.vault','room.data_hall','room.data_relay']),
 ('Utilities', 'utilities', ['room.power_plant','room.water_plant']),
 ('Ready for rooms still being built', 'services', ['room.school','room.university','room.elevated_rail_station','room.air_taxi_deck']),
 ('Locked by research (grey, with the flask)', 'offices', ['L:room.office_marketing','L:room.office_automotive','L:room.clinic','L:room.docking_port','L:transport.elevator_express','L:room.lounge']),
]
listed = set(i.replace('L:','') for _,_,ids in groups for i in ids)
missing = set(icons) - listed
assert not missing, missing
try: font = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf', 13); bold = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', 17); small = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf', 12)
except Exception: font = bold = small = ImageFont.load_default()
BIG, CELL, PER = 88, 152, 8
rows = sum(1 + 0 for _ in groups)
H = 30 + sum(40 + ((len(ids)+PER-1)//PER) * (BIG + 64) for _,_,ids in groups)
W = 40 + PER*CELL
sheet = Image.new('RGB', (W, H), PANEL); d = ImageDraw.Draw(sheet)
y = 20
for title, tint, ids in groups:
    d.text((20, y), title, fill=(230,233,240), font=bold); y += 34
    for n, i in enumerate(ids):
        locked = i.startswith('L:'); i = i.replace('L:','')
        cat = i.split('.')[1] if tint is None else tint
        acc = (158,168,189) if locked else TINT[cat]
        x = 20 + (n % PER)*CELL; yy = y + (n // PER)*(BIG+64)
        sheet.paste(draw_icon(icons[i], acc, BIG, locked), (x, yy))
        sheet.paste(draw_icon(icons[i], acc, 44, locked), (x + BIG + 4, yy + BIG - 44))  # true button size
        label = name(i); words = label.split(' '); l1 = label; l2 = ''
        if d.textlength(label, font=small) > CELL - 8 and len(words) > 1: l1 = ' '.join(words[:-1]); l2 = words[-1]
        d.text((x, yy + BIG + 5), l1, fill=(200,205,216), font=small); d.text((x, yy + BIG + 20), l2, fill=(200,205,216), font=small)
    y += ((len(ids)+PER-1)//PER) * (BIG + 64) + 6
sheet = sheet.crop((0, 0, W, y + 10)); sheet.save(out)
print(len(icons), 'icons', sheet.size)
