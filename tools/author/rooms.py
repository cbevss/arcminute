# Writes data/audio/rooms/*.json, the environments used by audio training. Metres, x right, y up, z ahead.
import json, os, random
OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'data', 'audio', 'rooms')
class Env:
    def __init__(s, id, name, about, amb='indoor', noise=-46, light=1.0, outdoor=False):
        s.d = dict(schema='arcminute.room/1', id=id, name=name, about=about, ambience=amb, noise=noise, light=light, outdoor=outdoor, rooms=[], doors=[], stairs=[], props=[], stands=[])
    def room(s, id, name, x0, x1, z0, z1, y=0.0, h=2.8, wall='plaster', floor='wood', ceil='plaster', open=(), patches=()):
        s.d['rooms'].append(dict(id=id, name=name, box=[x0, y, z0, x1, round(y + h, 3), z1], wall=wall, floor=floor, ceil=ceil, open=list(open), patches=[dict(box=list(p[:4]), mat=p[4]) for p in patches])); return s
    def door(s, id, name, a, b, x, z, n, y=0.0, w=1.0, h=2.1, kind='door', open=1.0, leaf='wood', walk=True):
        s.d['doors'].append(dict(id=id, name=name, kind=kind, at=[x, y, z], n=n, w=w, h=h, a=a, b=b, open=open, leaf=leaf, walk=walk)); return s
    def stairs(s, id, a, b, x, y, z, yaw, run, w=1.2, mat='woodstair'):
        s.d['stairs'].append(dict(id=id, a=a, b=b, at=[x, y, z], yaw=yaw, run=run, w=w, mat=mat)); return s
    def prop(s, x, z, sx, sy, sz, mat='wood', y=0.0, p='box'):
        s.d['props'].append(dict(p=p, at=[round(x, 2), y, round(z, 2)], s=[sx, sy, sz], mat=mat)); return s
    def stand(s, id, x, z, yaw=0, y=0.0): s.d['stands'].append(dict(id=id, at=[x, y, z], yaw=yaw)); return s
    def save(s):
        os.makedirs(OUT, exist_ok=True)
        with open(os.path.join(OUT, s.d['id'] + '.json'), 'w', encoding='utf-8', newline='\n') as f: json.dump(s.d, f, indent=1, ensure_ascii=False); f.write('\n')
OPEN = ('x0', 'x1', 'z0', 'z1', 'top')
import math

Env('calibration', 'Calibration room', 'An empty, quiet room for checking your headphones.', 'none', -70).room('room', 'Room', -7, 7, -7, 7, h=4, floor='carpet', ceil='foam').stand('mid', 0, 0).save()

e = Env('ring', 'Listening ring', 'Open ground with evenly spaced posts, so nothing on it gives a direction away.', 'none', -60, outdoor=True)
e.room('field', 'Field', -130, 130, -130, 130, h=30, floor='rubber', open=OPEN)
for i in range(24):
    a = math.radians(i * 15 + 7.5); e.prop(24 * math.sin(a), 24 * math.cos(a), .35, 3.2, .35, 'plastic')
e.stand('mid', 0, 0).save()

e = Env('bungalow', 'Bungalow', 'A one-storey home with a hall down the middle and a garden behind.')
e.room('hall', 'Hall', -1, 1, -5, 5, h=2.7).room('living', 'Living room', -7, -1, -5, 1, h=2.7, patches=[(-5.4, -3.6, -2.6, -1, 'carpet')]).room('study', 'Study', -7, -1, 1, 5, h=2.7, floor='carpet').room('kitchen', 'Kitchen', 1, 7, -5, 0, h=2.7, floor='tile', wall='tile').room('bath', 'Bathroom', 1, 4, 0, 5, h=2.7, floor='tile', wall='tile').room('bedroom', 'Bedroom', 4, 7, 0, 5, h=2.7, floor='carpet')
e.room('garden', 'Garden', -7, 7, 5, 13, h=8, floor='grass', wall='brick', open=('x0', 'x1', 'z1', 'top'), patches=[(-1.2, 5, 1.2, 13, 'gravel')])
e.door('hall_living', 'Living room door', 'hall', 'living', -1, -2.5, 'x').door('living_study', 'Study arch', 'living', 'study', -4.5, 1, 'z', w=1.4).door('hall_study', 'Study door', 'hall', 'study', -1, 3.2, 'x').door('hall_kitchen', 'Kitchen door', 'hall', 'kitchen', 1, -2.5, 'x').door('hall_bath', 'Bathroom door', 'hall', 'bath', 1, 2.5, 'x', w=.9).door('kitchen_bedroom', 'Bedroom door', 'kitchen', 'bedroom', 5.5, 0, 'z').door('back', 'Back door', 'hall', 'garden', 0, 5, 'z')
e.door('study_window', 'Study window', 'study', 'garden', -4, 5, 'z', y=.9, w=1.6, h=1.2, kind='window', open=.5, leaf='glass', walk=False).door('bed_window', 'Bedroom window', 'bedroom', 'garden', 5.5, 5, 'z', y=.9, w=1.4, h=1.2, kind='window', open=0, leaf='glass', walk=False)
e.prop(-6.4, -2.4, .8, .8, 2, 'carpet').prop(-4, -4.6, 1.8, .5, .4).prop(4, -4.6, 3, .9, .6, 'plastic').prop(4.2, -2, 1.4, .75, .8, 'wood', p='table').prop(-6.5, 3.4, .5, 2, 1.6, 'wood', p='shelf').prop(6.2, 2.6, 1.4, .5, 2, 'carpet')
e.stand('hall', 0, .4).stand('living', -3, -1, 60).stand('kitchen', 2.4, -1.2, -90).save()

def townhouse(e):
    e.room('lounge', 'Lounge', -6, 0, -5, .5, patches=[(-5, -4, -2, -.8, 'carpet')]).room('kitchen', 'Kitchen', -6, 0, .5, 5, floor='tile').room('stairhall', 'Stair hall', 0, 4, -5, 5).room('garage', 'Garage', 4, 8.5, -5, 0, floor='concrete', wall='brick').room('pantry', 'Store room', 4, 8.5, 0, 5, floor='hollow')
    e.room('front', 'Front bedroom', -6, 0, -5, .5, y=3, floor='carpet').room('back', 'Back bedroom', -6, 0, .5, 5, y=3).room('landing', 'Landing', 0, 4, -5, 5, y=3).room('bath', 'Bathroom', 4, 8.5, -5, 0, y=3, floor='tile', wall='tile').room('loft', 'Box room', 4, 8.5, 0, 5, y=3, floor='hollow')
    e.room('workshop', 'Workshop', -6, 0, -5, 5, y=-3, floor='concrete', wall='brick', patches=[(-5.5, 1, -2.5, 4.5, 'debris')]).room('cellar', 'Cellar', 0, 4, -5, 5, y=-3, floor='concrete', wall='brick').room('boiler', 'Boiler room', 4, 8.5, -5, 5, y=-3, floor='metal', wall='concrete')
    for y, r, names in ((0, ('lounge', 'kitchen', 'stairhall', 'garage', 'pantry'), ('Lounge door', 'Kitchen door', 'Lounge arch', 'Garage door', 'Store room door')), (3, ('front', 'back', 'landing', 'bath', 'loft'), ('Front bedroom door', 'Back bedroom door', 'Bedroom link', 'Bathroom door', 'Box room door'))):
        e.door(f'd{y}a', names[0], r[0], r[2], 0, -3.6, 'x', y=y).door(f'd{y}b', names[1], r[1], r[2], 0, 3.2 if y else 2.6, 'x', y=y).door(f'd{y}c', names[2], r[0], r[1], -3.4, .5, 'z', y=y, w=1.3).door(f'd{y}d', names[3], r[3], r[2], 4, -4, 'x', y=y).door(f'd{y}e', names[4], r[4], r[2], 4, 3.4, 'x', y=y)
    e.door('dba', 'Workshop door', 'workshop', 'cellar', 0, -2.5, 'x', y=-3).door('dbb', 'Boiler room door', 'boiler', 'cellar', 4, -3, 'x', y=-3, leaf='metal')
    e.stairs('up', 'stairhall', 'landing', 3.35, 0, -2.4, 0, 4.4).stairs('down', 'cellar', 'stairhall', .75, -3, 4.3, 180, 4.0, w=1.1, mat='metalstair')
    e.prop(-5.4, -2.4, .8, .8, 2, 'carpet').prop(-3, 4.5, 3.4, .9, .6, 'plastic').prop(-3, 2.5, 1.4, .75, .8, p='table').prop(6.6, -2.4, 1.7, 1.3, 3.2, 'metal').prop(8, 2.6, .5, 2, 2.4, p='shelf').prop(-4.9, -3, 2, .5, 1.6, 'carpet', y=3).prop(-5, 3.6, 1.6, .5, 2, 'carpet', y=3).prop(7.8, -4.2, 1, .6, 1.4, 'tile', y=3).prop(-5.4, -3.4, .9, .9, 2.4, y=-3).prop(7, 2.6, 1.6, 2.1, 1.6, 'metal', y=-3)
    return e.stand('hall', 2, -4, 0).stand('lounge', -2.6, -3.2, 20).stand('landing', 1.6, -4, 0, y=3).stand('kitchen', -1.4, 1.6, -60).stand('pantry', 5, 1.4, -90)
townhouse(Env('townhouse', 'Townhouse', 'Three floors of rooms joined by two stairs, with plaster, brick, tile, carpet and bare boards.')).save()

e = Env('warehouse', 'Warehouse', 'A tall concrete hall with metal racks, a row of offices and a walkway above them.', 'machine', -48)
e.room('hall', 'Main hall', -18, 14, -11, 11, h=8, wall='metal', floor='concrete', ceil='metal', patches=[(-18, -11, -13, 11, 'metal')]).room('office', 'Dispatch office', 14, 21, -11, -3, floor='carpet').room('dock', 'Loading dock', 14, 21, -3, 11, h=2.8, wall='concrete', floor='rubber').room('walkway', 'Upper walkway', 14, 21, -11, 11, y=3, h=4.6, wall='metal', floor='metal', ceil='metal')
e.door('office_door', 'Office door', 'hall', 'office', 14, -7, 'x').door('dock_door', 'Dock shutter', 'hall', 'dock', 14, 5, 'x', w=3, h=2.6, kind='opening').door('office_dock', 'Inner door', 'office', 'dock', 17.5, -3, 'z').door('rail', 'Walkway edge', 'hall', 'walkway', 14, 0, 'x', y=3, w=16, h=3.6, kind='opening', walk=False)
e.stairs('stairs', 'dock', 'walkway', 20.2, 0, 10, 180, 5, mat='metalstair')
for x in (-9.5, -4.5, .5, 5.5): 
    for z in (-6.2, 1.2, 7.4): e.prop(x, z, 1, 3.6, 4.6 if z != 1.2 else 3.6, 'metal', p='shelf')
e.prop(10, -8.6, 1.6, 1.4, 1.6).prop(10.6, 8.6, 2.2, 1.8, 1.4, 'plastic').prop(-15.6, 8, 2.4, 2, 2.4, 'metal').prop(19, -9, 1.6, .75, .8, p='table')
e.stand('floor', -2, -1.8, 90).stand('aisle', 3, 3.6, 0).stand('walkway', 16, 0, -90, y=3).stand('dock', 16.5, 1.5, -90).save()

e = Env('office', 'Office floors', 'Two carpeted floors with glass meeting rooms and hollow raised flooring in the corridors.', 'vent', -45)
for y, t in ((0, 'Ground'), (3.2, 'First')):
    e.room(f'cor{y}', f'{t} corridor', -14, 14, -1.3, 1.3, y=y, h=3, floor='hollow').room(f'open{y}', f'{t} open plan', -14, -2, 1.3, 10, y=y, h=3, floor='carpet').room(f'meet{y}', f'{t} meeting room', -2, 5, 1.3, 7, y=y, h=3, wall='glass', floor='carpet').room(f'kit{y}', f'{t} kitchen', 5, 14, 1.3, 7, y=y, h=3, floor='tile').room(f'cells{y}', f'{t} small offices', -14, -4, -8, -1.3, y=y, h=3, floor='carpet').room(f'core{y}', f'{t} stairwell', -4, 4, -8, -1.3, y=y, h=3, wall='concrete', floor='concrete', ceil='concrete').room(f'server{y}', f'{t} server room', 4, 14, -8, -1.3, y=y, h=3, floor='metal')
    a = f'{y}'.replace('.', '_'); e.door('open' + a, 'Open plan door', f'cor{y}', f'open{y}', -9, 1.3, 'z', y=y, w=1.4, leaf='glass').door('meet' + a, 'Meeting room door', f'cor{y}', f'meet{y}', 1.5, 1.3, 'z', y=y, leaf='glass').door('kit' + a, 'Kitchen door', f'cor{y}', f'kit{y}', 9, 1.3, 'z', y=y).door('cells' + a, 'Small office door', f'cor{y}', f'cells{y}', -9.5, -1.3, 'z', y=y).door('core' + a, 'Stairwell door', f'cor{y}', f'core{y}', 0, -1.3, 'z', y=y, w=1.2).door('server' + a, 'Server room door', f'cor{y}', f'server{y}', 9, -1.3, 'z', y=y, leaf='metal').door('om' + a, 'Glass door', f'open{y}', f'meet{y}', -2, 4, 'x', y=y, leaf='glass')
    for x in (-12, -8.4, -5): e.prop(x, 7, 1.6, .75, 2.4, y=y, p='table')
    e.prop(1.5, 4.4, 3, .75, 1.2, y=y, p='table').prop(12.6, 6.4, 2.4, .9, .6, 'plastic', y=y).prop(-11, -6, 1.6, .75, .8, y=y, p='table')
    for z in (-6.4, -4.2): e.prop(9, z, 6, 2, .8, 'metal', y=y)
e.stairs('core', 'core0', 'core3.2', -2.6, 0, -7.2, 0, 4.8, w=1.3, mat='concrete')
e.stand('corridor', 0, 0, 0).stand('open', -8, 3.6, 0).stand('corridor_up', -4, 0, 90, y=3.2).stand('meeting', 3.6, 2.4, -60).save()

e = Env('tunnels', 'Service tunnels', 'Concrete tunnels with standing water, a pump room and a metal deck. Long echoes.', 'underground', -44, .85)
C = dict(wall='concrete', ceil='concrete')
e.room('main', 'Main tunnel', -2.2, 2.2, -18, 18, h=3, floor='concrete', patches=[(-2.2, 4, 2.2, 11, 'water')], **C).room('pump', 'Pump room', -12, -2.2, -8, 2, h=3.6, floor='metal', **C).room('store', 'Dry store', -12, -2.2, 4, 12, h=3, floor='debris', **C).room('sump', 'Flooded chamber', 2.2, 11, -4, 6, h=3.6, floor='water', **C).room('side', 'Side tunnel', 2.2, 11, 8.5, 12, h=2.6, floor='gravel', **C).room('control', 'Control room', 2.2, 9, -14, -7, h=2.8, floor='rubber', **C).room('deck', 'Lower deck', -12, -2.2, -8, 2, y=-3.2, h=3, floor='metalstair', **C)
e.door('pump_door', 'Pump room door', 'main', 'pump', -2.2, -3, 'x', leaf='metal', w=1.2).door('store_door', 'Store doorway', 'main', 'store', -2.2, 8, 'x', w=1.4, kind='opening').door('sump_door', 'Chamber opening', 'main', 'sump', 2.2, 1, 'x', w=2, h=2.4, kind='opening').door('side_door', 'Side tunnel mouth', 'main', 'side', 2.2, 10.2, 'x', w=2.4, h=2.4, kind='opening').door('control_door', 'Control room door', 'main', 'control', 2.2, -10.5, 'x', leaf='metal')
e.stairs('ladder', 'deck', 'pump', -10.8, -3.2, 1.2, 180, 4.6, mat='metalstair')
e.prop(-6.5, -5.4, 2, 1.8, 1.4, 'metal').prop(-5, -.4, 1.2, 1.4, 1.2, 'metal').prop(6.6, -8, 2.6, .9, .7, 'metal').prop(-9, 10.6, 3, 1.2, 1, 'debris').prop(-6, -5, 1.4, 1.6, 1.4, 'metal', y=-3.2)
e.stand('main', 0, -.6, 0).stand('north', 0, 13.6, 180).stand('pump', -4, -3, -90).stand('control', 3.6, -10.5, -90).save()

e = Env('yard', 'Training yard', 'An outdoor course with lanes of gravel, sand, dirt and grass, low walls and a timber shed.', 'outdoor', -46, outdoor=True)
e.room('yard', 'Yard', -32, 32, -26, 26, h=14, wall='brick', floor='dirt', open=('top',), patches=[(-32, -26, -16, 26, 'gravel'), (16, -26, 32, 26, 'sand'), (-16, 8, 16, 26, 'grass')]).room('shed', 'Timber shed', 32, 41, -5, 5, h=3, wall='wood', floor='hollow', ceil='wood')
e.door('shed_door', 'Shed door', 'yard', 'shed', 32, 0, 'x', w=1.6)
for x, z, sx, sz, h, m in ((-9, 6, 3.4, .3, 1.5, 'concrete'), (9, 6, 3.4, .3, 2.4, 'wood'), (-20, -9, .3, 5, 2.4, 'metal'), (21, -8, .3, 5, 1.6, 'concrete'), (0, 15, 5, .3, 2.6, 'brick'), (-24, 13, 2.6, 2.6, 2.6, 'metal'), (24, 14, 2.6, 2.6, 2.6, 'wood'), (-7, -14, 2.4, .8, 1.2, 'wood'), (8, -15, 4, .3, 2.4, 'metal'), (-13, -20, 2, 2, 2, 'plastic')): e.prop(x, z, sx, h, sz, m)
e.stand('mid', 0, 0).stand('west', -14, 2, 90).stand('south', 2, -20, 0).save()

e = Env('street', 'Side street', 'A road between buildings with open shop doors, an alley and hard echoes.', 'city', -42, outdoor=True)
e.room('road', 'Road', -5, 5, -34, 34, h=16, wall='brick', floor='concrete', open=('z0', 'z1', 'top'), patches=[(-5, -34, -2.8, 34, 'tile'), (2.8, -34, 5, 34, 'tile')])
for i, (id, n, z0, z1, f) in enumerate((('cafe', 'Cafe', -12, -3, 'tile'), ('shop', 'Shop', -3, 8, 'wood'), ('garage', 'Workshop', 10.6, 22, 'concrete'))): e.room(id, n, -15, -5, z0, z1, h=3.4, wall='brick', floor=f)
for id, n, z0, z1, f in (('lobby', 'Lobby', -14, -4, 'tile'), ('store', 'Store', -1.4, 9, 'carpet'), ('gym', 'Gym', 9, 20, 'rubber')): e.room(id, n, 5, 15, z0, z1, h=3.4, wall='brick', floor=f)
e.room('alley', 'Alley', 5, 26, -4, -1.4, h=12, wall='brick', floor='gravel', open=('x1', 'top')).room('passage', 'Passage', -24, -5, 8, 10.6, h=12, wall='brick', floor='debris', open=('x0', 'top')).room('flat', 'First floor flat', 5, 15, -14, -4, y=3.6, h=2.8, wall='brick')
for id, n, r, x, z in (('cafe_door', 'Cafe door', 'cafe', -5, -7), ('shop_door', 'Shop door', 'shop', -5, 2), ('garage_door', 'Workshop shutter', 'garage', -5, 16), ('lobby_door', 'Lobby door', 'lobby', 5, -9), ('store_door', 'Store door', 'store', 5, 4), ('gym_door', 'Gym door', 'gym', 5, 14)): e.door(id, n, 'road', r, x, z, 'x', w=2.6 if 'shutter' in n else 1.3, h=2.6 if 'shutter' in n else 2.2, leaf='glass')
e.door('alley_mouth', 'Alley mouth', 'road', 'alley', 5, -2.7, 'x', w=2.4, h=11, kind='opening').door('passage_mouth', 'Passage mouth', 'road', 'passage', -5, 9.3, 'x', w=2.4, h=11, kind='opening').door('flat_window', 'Flat window', 'road', 'flat', 5, -9, 'x', y=4.4, w=1.6, h=1.3, kind='window', walk=False).stairs('flat_stairs', 'lobby', 'flat', 13.9, 0, -5.2, 180, 5.4, mat='concrete')
e.prop(-3.9, -16, 1.8, 1.4, 4.2, 'metal').prop(3.8, 24, 1.8, 1.4, 4.2, 'metal').prop(-4, 25, .8, 1.1, .8, 'plastic').prop(3.9, -20, 1.8, 1.4, 4.2, 'metal').prop(-10, -4.4, 4, 1, .7).prop(-10, 5, .6, 1.8, 3.4, p='shelf').prop(10, 6.6, 3.6, 1.8, .6, p='shelf')
e.stand('road', 0, 0).stand('south', -1, -14, 10).stand('shop', -7, 1, 90).stand('north', 1, 12, 180).save()

e = Env('woods', 'Woodland', 'Trees on grass with a dirt track, a stream and a patch of snow. Quiet and almost without echoes.', 'forest', -47, outdoor=True)
e.room('woods', 'Woodland', -60, 60, -60, 60, h=24, floor='grass', open=OPEN, patches=[(-3, -60, 3, 60, 'dirt'), (-60, 16, 60, 20, 'water'), (24, -40, 60, 0, 'snow'), (-60, -34, -26, -10, 'mud')])
r = random.Random(4); n = 0; spots = []
while n < 90:
    x, z = r.uniform(-56, 56), r.uniform(-56, 56)
    if x * x + z * z < 25 or abs(x) < 3.5 or 15 < z < 21 or any((x - a) ** 2 + (z - b) ** 2 < 12 for a, b in spots): continue
    spots.append((x, z)); w = round(r.uniform(.35, .7), 2); e.prop(x, z, w, 9, w, 'wood', p='tree'); n += 1
e.stand('track', 0, 0).stand('stream', 8, 10, 0).save()

e = Env('carpark', 'Car park', 'Three low concrete levels joined by a stair tower and a ramp. Hard surfaces and long echoes.', 'indoor', -45, .9)
for i, y in enumerate((-2.9, 0, 2.9)):
    t = ('Lower', 'Middle', 'Upper')[i]; e.room(f'deck{i}', f'{t} level', -16, 12, -11, 11, y=y, h=2.7, floor='concrete', patches=[(-16, 6, 12, 11, 'metal')] if i == 2 else [], **C).room(f'tower{i}', f'{t} stair tower', 12, 18, -4, 4, y=y, h=2.7, floor='concrete', **C)
    e.door(f'tower_door{i}', f'{t} tower door', f'deck{i}', f'tower{i}', 12, 0, 'x', y=y, w=1.2, leaf='metal')
    for x in (-10, -3, 5):
        for z in (-5, 5): e.prop(x, z, .5, 2.7, .5, 'concrete', y=y)
    e.prop(-12.6, -8 if i != 1 else 8, 1.8, 1.4, 4, 'metal', y=y).prop(1, 8.4 if i != 1 else -8.4, 1.8, 1.4, 4, 'metal', y=y)
e.stairs('low', 'tower0', 'tower1', 13, -2.9, -3.2, 0, 4.4, w=1.3, mat='metalstair').stairs('high', 'tower1', 'tower2', 17, 0, 3.2, 180, 4.4, w=1.3, mat='metalstair').stairs('ramp', 'deck0', 'deck1', -6.5, -2.9, -9.4, 90, 6.5, w=2.4, mat='concrete')
e.stand('middle', -1, 0, 0).stand('tower', 9, 0, 90).stand('lower', -6, 1, 0, y=-2.9).save()

e = Env('kit', 'Kit house', 'A plywood training house. One tall room with doors on every side, a balcony and a window, and corridors all round.', 'none', -52)
W = dict(wall='wood', ceil='wood')
e.room('pit', 'Main room', -4, 4, -4, 4, h=5.8, floor='concrete', **W).room('north', 'North corridor', -9, 9, 4, 8, floor='wood', **W).room('south', 'South corridor', -9, 9, -8, -4, floor='concrete', **W).room('west', 'West room', -9, -4, -4, 4, floor='metal', **W).room('east', 'East room', 4, 9, -4, 4, floor='hollow', **W)
e.room('gallery', 'North gallery', -9, 9, 4, 8, y=3, floor='metal', **W).room('perch', 'East perch', 4, 9, -8, 4, y=3, floor='wood', **W)
e.door('nw', 'North door, left', 'pit', 'north', -2.3, 4, 'z').door('ne', 'North door, right', 'pit', 'north', 2.3, 4, 'z').door('w', 'West door', 'pit', 'west', -4, .6, 'x').door('e', 'East door', 'pit', 'east', 4, 1.2, 'x').door('s', 'South door', 'pit', 'south', 0, -4, 'z', w=1.2)
e.door('balcony', 'Balcony', 'pit', 'gallery', 0, 4, 'z', y=3, w=2.6, h=2.2, kind='opening', walk=False).door('window', 'Upper window', 'pit', 'perch', 4, -1.6, 'x', y=3.7, w=1.5, h=1.2, kind='window', walk=False)
e.door('nwc', 'North-west gap', 'north', 'west', -6.8, 4, 'z', w=1.3, kind='opening').door('nec', 'North-east gap', 'north', 'east', 6.8, 4, 'z', w=1.3, kind='opening').door('swc', 'South-west gap', 'south', 'west', -6.8, -4, 'z', w=1.3, kind='opening').door('sec', 'South-east gap', 'south', 'east', 6.8, -4, 'z', w=1.3, kind='opening').door('gp', 'Gallery corner', 'gallery', 'perch', 6.8, 4, 'z', y=3, w=1.4, kind='opening')
e.stairs('stairs', 'north', 'gallery', -8.0, 0, 7.2, 90, 4.5, w=1.2, mat='woodstair')
e.prop(-7.8, -1.8, 1, 1.1, 1.6).prop(7.9, 2.8, 1, 1.4, 1).prop(-2.6, -2.6, 1, 1, 1).prop(3, -7.2, 1.6, 1.1, .8, 'plastic')
e.stand('pit', 0, -2.6, 0).stand('pit_mid', 0, -.4, 0).stand('south', -3, -6, 0).stand('west', -5.4, -.6, 90).save()
print('environments', len(os.listdir(OUT)))
