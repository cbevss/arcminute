# Helpers for writing the original training maps in data/maps. Metres, x right, y up, z ahead.
# A map is rooms that share walls. Doors find their own wall, furniture is placed against walls, and stairs get their railings.
import json, os, math
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'data', 'maps')
SIZE = dict(table=(1.6, .75, .8), shelf=(1.2, 2, .4), chair=(.46, .9, .48), sofa=(2, .85, .9), bed=(1.6, 1.1, 2.05), desk=(1.4, .74, .7), counter=(2.4, .92, .62), car=(1.8, 1.45, 4.4), van=(2, 2.3, 5.2), barrel=(.6, .9, .6), locker=(.9, 1.9, .45), bench=(1.8, .46, .42), stool=(.36, .66, .36), rack=(2.7, 3.2, 1), machine=(1.4, 1.8, 1.1), sandbag=(1.8, .9, .5), screen=(1.6, 1.5, .06), pallet=(1.2, .15, .8), cabinet=(1, 2.1, .6), fridge=(.8, 1.85, .7), crate=(1, 1, 1), low=(1.2, .8, .4), armchair=(.95, .85, .9), stove=(.6, .92, .62), safe=(.7, 1, .7), wardrobe=(1.4, 2.1, .6), tub=(1.7, .56, .75), toilet=(.4, .8, .65), sink=(.6, .86, .48), planter=(1, .7, .5), pillar=(.5, 3, .5), container=(2.44, 2.6, 6.06), bin=(.6, 1.05, .7), tv=(1.4, .5, .4), server=(.6, 2, 1), drum=(.6, .9, .6), stack=(1.2, 1.2, 1), cart=(.9, 1, .55), bar=(3, 1.1, .6), rail=(2, 1.05, .06), wall=(2, 2.4, .2), half=(2, 1.1, .2), hedge=(3, 1.2, .8), tree=(.4, 5, .4), steps=(1.6, .54, .9), ramp=(1.6, .6, 3), box=(1, 1, 1))
KIND = dict(cabinet='box', fridge='box', crate='box', low='box', armchair='sofa', stove='box', safe='box', wardrobe='box', tub='box', toilet='box', sink='box', planter='box', pillar='box', container='box', bin='box', tv='box', server='box', drum='barrel', stack='box', cart='box', bar='counter', wall='box', half='box', hedge='box')
MAT = dict(sofa='carpet', armchair='carpet', bed='carpet', fridge='metal', stove='metal', safe='metal', car='metal', van='metal', barrel='metal', drum='metal', locker='metal', rack='metal', machine='metal', sandbag='sand', tub='tile', toilet='tile', sink='tile', planter='concrete', pillar='concrete', container='metal', bin='plastic', tv='plastic', server='metal', cart='metal', rail='metal', wall='concrete', half='concrete', hedge='grass', screen='wood', ramp='concrete', steps='concrete', chair='plastic')
NAME = dict(cabinet='Cabinet', fridge='Refrigerator', crate='Crate', low='Low cabinet', armchair='Armchair', stove='Cooker', safe='Safe', wardrobe='Wardrobe', tub='Bathtub', toilet='Toilet', sink='Sink', planter='Planter', pillar='Pillar', container='Container', bin='Bin', tv='Television', server='Server rack', drum='Barrel', stack='Stacked boxes', cart='Trolley', bar='Bar', wall='Wall', half='Low wall', hedge='Hedge')
SKY = ('top',)
r2 = lambda v: round(v + 0.0, 3)

class Map:
    def __init__(s, id, name, about, games, setting, amb='indoor', noise=-46, light=1.0, body=(1.65, 1.1, .3)):
        s.d = dict(schema='arcminute.room/1', id=id, name=name, about=about, ambience=amb, noise=noise, light=light, outdoor=False, rooms=[], doors=[], stairs=[], props=[], stands=[],
                   map=dict(games=list(games), setting=setting, v=1, by='Arcminute', licence='MIT, original work', source='Designed for Arcminute. Not a copy of any game map.', scale=dict(status='original', unit='m', perUnit=1, note='Designed in metres from ordinary building sizes. It does not represent a map from any game.', checks=[]), body=list(body)), lights=[], routes=[])
        s.r = {}; s.zone = None; s.n = 0
    def level(s, zone, y=0.0, h=3.0, wall='plaster', floor='wood', ceil='plaster', t=.1): s.zone, s.y, s.h, s.w, s.f, s.c, s.t = zone, y, h, wall, floor, ceil, t; return s
    def room(s, id, name, x0, x1, z0, z1, floor=None, wall=None, ceil=None, h=None, y=None, open=(), patches=(), t=None, light=True):
        y = s.y if y is None else y; h = s.h if h is None else h
        q = dict(id=id, name=name, box=[r2(x0), r2(y), r2(z0), r2(x1), r2(y + h), r2(z1)], wall=wall or s.w, floor=floor or s.f, ceil=ceil or s.c, open=list(open), patches=[dict(box=[r2(v) for v in p[:4]], mat=p[4]) for p in patches], t=s.t if t is None else t, zone=s.zone); s.d['rooms'].append(q); s.r[id] = q
        if light and 'top' not in open: s.d['lights'].append(dict(at=[r2((x0 + x1) / 2), r2(y + h - .3), r2((z0 + z1) / 2)], power=1, reach=r2(max(4, math.hypot(x1 - x0, z1 - z0) * .75))))
        return s
    def shared(s, a, b, at=None):
        A, B = s.r[a]['box'], s.r[b]['box']
        for ax in (0, 2):
            o = 2 - ax
            for p in (A[ax], A[ax + 3]):
                for q in (B[ax], B[ax + 3]):
                    if abs(p - q) < .16:
                        lo, hi = max(A[o], B[o]), min(A[o + 3], B[o + 3])
                        if hi - lo > .5 and (at is None or lo <= at <= hi): return ('x' if ax == 0 else 'z'), p, lo, hi
        raise ValueError(f"{s.d['id']}: {a} and {b} share no wall" + (f' at {at}' if at is not None else ''))
    def door(s, a, b, at=None, w=.95, h=2.1, kind='door', open=1.0, leaf='wood', y=None, name=None, id=None, walk=None):
        n, plane, lo, hi = s.shared(a, b, at); at = (lo + hi) / 2 if at is None else at; ya = max(s.r[a]['box'][1], s.r[b]['box'][1]) if y is None else y
        nm = name or {'door': f"{s.r[b]['name']} door", 'opening': f"{s.r[a]['name']} to {s.r[b]['name']}", 'window': f"{s.r[a]['name']} window", 'panel': f"{s.r[a]['name']} soft wall"}[kind]; i = id or f"{a}_{b}"; k = 2
        while any(q['id'] == i for q in s.d['doors']): i = f"{id or a + '_' + b}{k}"; k += 1
        s.d['doors'].append(dict(id=i, name=nm, kind=kind, at=[r2(plane), r2(ya), r2(at)] if n == 'x' else [r2(at), r2(ya), r2(plane)], n=n, w=w, h=h, a=a, b=b, open=open, leaf=leaf, walk=(kind in ('door', 'opening')) if walk is None else walk)); return s
    def arch(s, a, b, at=None, w=1.6, h=2.4, **k): return s.door(a, b, at, w, h, 'opening', **k)
    def wide(s, a, b, h=None, **k):
        n, plane, lo, hi = s.shared(a, b, k.pop('at', None)); A, B = s.r[a]['box'], s.r[b]['box']; top = min(A[4], B[4]); y = max(A[1], B[1]); return s.door(a, b, (lo + hi) / 2, r2(hi - lo), h or r2(top - y), 'opening', **k)
    def window(s, a, b, at=None, w=1.4, h=1.2, sill=.9, open=0.0, **k): return s.door(a, b, at, w, h, 'window', open=open, leaf=k.pop('leaf', 'glass'), y=max(s.r[a]['box'][1], s.r[b]['box'][1]) + sill if 'y' not in k else k.pop('y') + sill, **k)
    def soft(s, a, b, at=None, w=1.8, h=2.3, **k): return s.door(a, b, at, w, h, 'panel', open=0.0, leaf='plaster', **k)
    def hatch(s, below, above, x, z, w=1.2, open=0.0, name=None):
        s.d['doors'].append(dict(id=f'hatch_{below}', name=name or f"{s.r[above]['name']} hatch", kind='hatch', at=[r2(x), s.r[above]['box'][1], r2(z)], n='z', w=w, h=w, a=below, b=above, open=open, leaf='wood', walk=False)); return s
    def stairs(s, a, b, x, z, yaw, w=1.3, run=None, mat='woodstair', rail=True, id=None):
        A, B = s.r[a]['box'], s.r[b]['box']; rise = B[1] - A[1]; n = max(2, math.ceil(rise / .2 - 1e-9)); run = run or r2(n * .28); i = id or f'{a}_{b}'
        s.d['stairs'].append(dict(id=i, a=a, b=b, at=[r2(x), A[1], r2(z)], yaw=yaw, run=run, w=w, mat=mat))
        if rail:  # Railings upstairs along the open sides and the low end of the hole, unless a wall is already there.
            fx, fz = math.sin(math.radians(yaw)), math.cos(math.radians(yaw)); mx, mz = x + fx * run / 2, z + fz * run / 2
            for sg in (1, -1):
                px, pz = mx + fz * sg * (w / 2 + .06), mz - fx * sg * (w / 2 + .06)
                if s._in(B, px, pz, .16): s.raw('rail', px, pz, (run, 1.05, .05), yaw + 90, y=B[1], name='Stair railing')
            px, pz = x - fx * .06, z - fz * .06
            if s._in(B, px, pz, .16): s.raw('rail', px, pz, (w, 1.05, .05), yaw, y=B[1], name='Stair railing')
        return s
    @staticmethod
    def _in(B, x, z, m): return B[0] + m < x < B[3] - m and B[2] + m < z < B[5] - m
    def raw(s, kind, x, z, size=None, yaw=0, y=None, mat=None, name=None, group='', stop=1.0):
        sz = list(size or SIZE[kind]); p = dict(p=KIND.get(kind, kind), at=[r2(x), r2(s.y if y is None else y), r2(z)], s=[r2(v) for v in sz], mat=mat or MAT.get(kind, 'wood'), yaw=(yaw + 180) % 360 - 180)
        if stop != 1: p['stop'] = stop
        nm = name or NAME.get(kind)
        if nm: p['name'] = nm
        if group: p['group'] = group
        s.d['props'].append(p); return s
    def by(s, room, side, at, kind, size=None, gap=.0, **k):
        """Against a wall, facing into the room. at is metres along the wall from its low end."""
        B = s.r[room]['box']; t = s.r[room]['t'] + gap + .005; w, h, d = size or SIZE[kind]; y = k.pop('y', B[1])
        x, z, yaw = {'z1': (B[0] + at, B[5] - t - d / 2, 0), 'z0': (B[0] + at, B[2] + t + d / 2, 180), 'x1': (B[3] - t - d / 2, B[2] + at, 90), 'x0': (B[0] + t + d / 2, B[2] + at, 270)}[side]
        return s.raw(kind, x, z, (w, h, d), yaw, y, **k)
    def at(s, room, fx, fz, kind, size=None, yaw=0, **k):
        """At a share of the way across the room, left to right and near to far."""
        B = s.r[room]['box']; return s.raw(kind, B[0] + (B[3] - B[0]) * fx, B[2] + (B[5] - B[2]) * fz, size, yaw, k.pop('y', B[1]), **k)
    def dine(s, x, z, w=1.8, d=.9, seats=4, yaw=0, y=None, mat='wood'):
        s.raw('table', x, z, (w, .75, d), yaw, y, mat=mat); c, q = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        for i in range(seats):
            sg = 1 if i % 2 else -1; m = seats // 2; lx = (i // 2 - (m - 1) / 2) * (w / m); lz = sg * (d / 2 + .3); s.raw('chair', x + lx * c + lz * q, z - lx * q + lz * c, None, yaw + (0 if sg > 0 else 180), y)
        return s
    def work(s, x, z, yaw=0, w=1.4, y=None):
        """A desk with its chair on the open side."""
        s.raw('desk', x, z, (w, .74, .7), yaw, y); c, q = math.cos(math.radians(yaw)), math.sin(math.radians(yaw)); s.raw('chair', x - .62 * q, z - .62 * c, None, yaw + 180, y); return s
    def fence(s, x0, z0, x1, z1, h=1.05, kind='rail', y=None, **k):
        l = math.hypot(x1 - x0, z1 - z0); yaw = math.degrees(math.atan2(-(z1 - z0), x1 - x0)); size = (l, h, .05) if kind == 'rail' else (l, h, k.pop('t', .2)); return s.raw(kind, (x0 + x1) / 2, (z0 + z1) / 2, size, yaw, y, **k)
    def yard(s, x0, x1, z0, z1, bx0, bx1, bz0, bz1, h, names=('North yard', 'South yard', 'West yard', 'East yard'), floors=('concrete',) * 4, wall='brick', edge=2.8, y=0.0, edges='nswe'):
        """Open ground on all four sides of a building, with a boundary wall."""
        s.level('Outside', y, h, wall, t=.15); N, S, W, E = names; k = dict(wall=wall)
        s.room('north', N, x0, x1, bz1, z1, floor=floors[0], open=('top', 'x0', 'x1', 'z1'), **k).room('south', S, x0, x1, z0, bz0, floor=floors[1], open=('top', 'x0', 'x1', 'z0'), **k).room('west', W, x0, bx0, bz0, bz1, floor=floors[2], open=('top', 'x0'), **k).room('east', E, bx1, x1, bz0, bz1, floor=floors[3], open=('top', 'x1'), **k)
        for a, b in (('west', 'north'), ('west', 'south'), ('east', 'north'), ('east', 'south')): s.wide(b, a, name=f"{s.r[b]['name']} corner")
        for c, l in (('n', (x0 + .1, z1 - .1, x1 - .1, z1 - .1)), ('s', (x0 + .1, z0 + .1, x1 - .1, z0 + .1)), ('w', (x0 + .1, z0 + .2, x0 + .1, z1 - .2)), ('e', (x1 - .1, z0 + .2, x1 - .1, z1 - .2))):
            if c in edges: s.fence(*l, h=edge, kind='wall', y=y, name='Boundary wall')
        return s
    def area(s, id, name, x0, x1, z0, z1, y=0.0, top=5.6, floor=None, wall=None, open=(), patches=()):
        """Open ground with walls up to one common height."""
        return s.room(id, name, x0, x1, z0, z1, floor=floor, wall=wall, y=y, h=top - y, open=('top',) + tuple(open), patches=patches, t=.15)
    def link(s, a, b, at=None, w=3.0, h=None, **k):
        """A gap between two places. With different floor heights, steps are built on the low side."""
        A, B = s.r[a]['box'], s.r[b]['box']; y = max(A[1], B[1]); n, plane, lo, hi = s.shared(a, b, at); at = (lo + hi) / 2 if at is None else at; steps = k.pop('steps', True); s.arch(a, b, at, w, r2(min(h or 99, min(A[4], B[4]) - y)), **k); d = abs(A[1] - B[1])
        if d > .3 and steps:
            low = a if A[1] < B[1] else b; q = s.r[low]['box']; side = ('x' if n == 'x' else 'z') + ('1' if abs(q[3 if n == 'x' else 5] - plane) < .16 else '0'); cnt = math.ceil(d / .185); s.by(low, side, at - (q[2] if n == 'x' else q[0]), 'steps', (min(w, 3.4), d, r2(cnt * .3)), name='Steps')
        return s
    def hut(s, x0, x1, z0, z1, h=2.8, gaps=(), y=0.0, roof=True, mat='concrete', t=.2, name='Building', windows=()):
        """A small building made of walls, with door gaps and window gaps, standing in open ground."""
        g = f'hut{len(s.d["props"])}'; at = lambda side, a, b, y0, y1: s.raw('wall', (a + b) / 2 if side[0] == 'z' else (x0 + t / 2 if side == 'x0' else x1 - t / 2), (a + b) / 2 if side[0] == 'x' else (z0 + t / 2 if side == 'z0' else z1 - t / 2), (b - a, y1 - y0, t), 0 if side[0] == 'z' else 90, y=y + y0, mat=mat, group=g if y0 < .1 else 'hang', name=name + ' wall') if b - a > .02 and y1 - y0 > .02 else None
        for side in ('x0', 'x1', 'z0', 'z1'):
            lo, hi = (x0, x1) if side[0] == 'z' else (z0 + t, z1 - t); cut = sorted([(a, w, 0, 2.2) for q, a, w in gaps if q == side] + [(a, w, 1.0, 2.2) for q, a, w in windows if q == side]); u = lo
            for a, w, y0, y1 in cut: at(side, u, a - w / 2, 0, h); at(side, a - w / 2, a + w / 2, 0, y0); at(side, a - w / 2, a + w / 2, y1, h); u = a + w / 2
            at(side, u, hi, 0, h)
        if roof: s.raw('box', (x0 + x1) / 2, (z0 + z1) / 2, (x1 - x0, .2, z1 - z0), y=y + h, mat=mat, group=g, name=name + ' roof')
        return s
    def stand(s, id, x, z, yaw=0, y=None): s.d['stands'].append(dict(id=id, at=[r2(x), r2(s.y if y is None else y), r2(z)], yaw=yaw)); return s
    def route(s, id, name, *pts): s.d['routes'].append(dict(id=id, name=name, points=[[r2(v) for v in p] for p in pts])); return s
    def save(s):
        os.makedirs(OUT, exist_ok=True)
        with open(os.path.join(OUT, s.d['id'] + '.json'), 'w', encoding='utf-8', newline='\n') as f:
            f.write('{\n'); keys = list(s.d)
            for i, k in enumerate(keys):
                v = s.d[k]; end = ',\n' if i < len(keys) - 1 else '\n'
                if isinstance(v, list) and v: f.write(f' {json.dumps(k)}: [\n' + ',\n'.join('  ' + json.dumps(q, ensure_ascii=False) for q in v) + '\n ]' + end)
                else: f.write(f' {json.dumps(k)}: {json.dumps(v, ensure_ascii=False)}' + end)
            f.write('}\n')
        return s
