"""Writes data/mapsounds: which listening and combined exercises each map has, where they are played and what they are called."""
import json, os
ROOT = os.path.join(os.path.dirname(__file__), '..', '..')
A = {
 'industrial': ('r6siege', 'room spine Rooms off the Spine|stair tunnel Tunnel Stairs|partition lab Laboratory Walls|blocked break Break Room Leaks|door hall Production Hall Doors|gear bay Loading Bay Clatter',
   'enter bay Bay Ambush|above gallery Gallery Stack|knock office Office Knock|trail spine Spine Shadow'),
 'rural': ('r6siege', 'whichfloor landing Four Storeys|room hall Farmhouse Rooms|levels kitchen Through the Ceiling|follow cellar Cellar Prowler|count living Living Room Headcount|door master Bedroom Break-in',
   'sight drive Front Drive Crack|knock hall Hallway Doors|noise kitchen Kitchen Racket|above nursery Nursery Drop'),
 'mountain': ('r6siege', 'stair hall Lodge Stairs|partition library Library Wall|exit hall Entrance Hall Entries|ground spa Spa Floors|heading loft Loft Passers-by|routes kitchen Busy Lodge',
   'compete great Fireside Clues|enter suite Suite Corners|trail great Great Room Stalker|sight slope Slope Snap'),
 'resort': ('r6siege', 'levels corridor Guest Floor Noises|room back Back of House|blocked kitchen Kitchen Partition|signal atrium Lobby Bustle|order reef Reef Sequence|whichfloor lobby Lobby Levels',
   'knock corridor Room Service|above atrium Balcony Call|noise terrace Terrace Party|compete restaurant Table Talk'),
 'financial': ('r6siege', 'partition tellers Behind the Counter|exit banking Banking Hall Entries|stair rear Rear Stairs|gear vault Vault Toolbox|heading gallery Gallery Drift|count traders Trading Floor Headcount',
   'enter rear Rear Corridor Read|trail parking Parking Pursuit|sight banking Banking Hall Crack|noise traders Trading Floor Racket'),
 'customs': ('r6siege', 'door passport Border Doors|room ops Upstairs Search|ground cargo Cargo Footing|levels hallway Under the Hall|routes baggage Baggage Crowd|nearfar tunnel Tunnel Range',
   'compete cargo Cargo Clues|knock passport Passport Knock|enter walk Walkway Read|trail lanes Lane Shadow'),
 'sandstone': ('cs2', 'heading mid Middle Traffic|nearfar long Long Range Ear|count siteb B Rush Count|locate ct Rotation Ear', 'enter sitea A Site Read|noise mid Middle Patience|trail tunnel Tunnel Shadow'),
 'canal': ('cs2', 'ground mid Street Surfaces|signal sitea A Site Bustle|follow flat Flat Above the Street|partition books Bookshop Walls', 'sight plaza Fountain Snap|compete siteb B Site Clues|enter work Workshop Read'),
 'depot': ('cs2', 'exit connector Connector Entries|door signal Signal House Doors|order upper Stores Sequence|routes sitea A Site Crowd', 'trail connector Connector Shadow|noise lane Fence Lane Patience|compete dyard Coal Yard Clues'),
 'gardens': ('valorant', 'locate mid Garden Ear|ground tea Tea House Footing|heading alobby Lobby Traffic|signal sitea Garden Bustle', 'enter siteb B Garden Read|sight court Court Snap|noise gallery Gallery Patience'),
 'observatory': ('valorant', 'partition cave Cave Echoes|count siteb Cliffside Count|nearfar dome Dome Distance|order green Greenhouse Sequence', 'trail mid Stairs Shadow|compete sitea Summit Clues|enter terrace Terrace Read'),
 'market': ('valorant', 'blocked ware Warehouse Leaks|follow ware Warehouse Prowler|exit hall Fish Hall Entries|gear stalls Market Clatter', 'knock stalls Stall Gate Knock|sight quay Quay Snap|trail nets Net Lane Shadow'),
 'geothermal': ('apex', 'locate ridge Ridge Ear|follow station Power Station Prowler|count landing Squad Count|nearfar slope Slope Distance', 'sight flats Ash Snap|trail turbine Turbine Shadow|compete hangar Hangar Clues'),
 'skyport': ('apex', 'heading garden Terrace Traffic|signal apron Apron Bustle|gear hall Arrivals Clatter|routes garden Two Squads', 'enter hall Arrivals Read|noise freight Freight Patience|sight far Apron Snap'),
 'scrapyard': ('cod', 'room garage Garage Search|stair centre Yard Stairs|locate cars Car Lane Ear|ground south Scrap Footing', 'enter north North Yard Read|knock paint Paint Shop Knock|compete platform Crane Clues'),
 'oldtown': ('cod', 'whichfloor tavern Tavern Levels|door square Village Doors|levels up_shop Under the Boards|heading street Street Traffic', 'sight square Chapel Snap|trail barn Barn Shadow|above tavern Tavern Drop'),
 'freighter': ('cod', 'gear mess Canteen Clatter|partition stores Rope Store Walls|order deck Dock Sequence|count control Crew Count', 'enter stern Stern Read|noise bow Bow Patience|knock plan Planning Office Knock'),
 'pottery': ('fortnite', "whichfloor drying Kiln Tower Floors|levels studio Over the Painter's House|count court Kiln Court Headcount", 'above glaze Tower Drop|sight street Upper Street Snap'),
 'tramway': ('overwatch2', 'follow crossing Tram Crossing Prowler|heading court Fountain Court Traffic|signal avenue Tram Avenue Bustle', 'trail court Fountain Shadow|compete start Tram Stop Clues'),
 'sawmill': ('hunt', 'ground pen Marsh Footing|nearfar timber Timber Yard Distance|locate millyard Mill Yard Ear', 'sight field Back Field Snap|noise track Cart Track Patience'),
 'laundry': ('tarkov', 'gear dry Drying Hall Clatter|nearfar coalyard Coal Yard Distance|blocked corridor Behind Laundry Walls', 'trail press Pressing Room Shadow|enter wash Wash Hall Read'),
}
def rows(s, seen):
    for x in s.split('|'):
        k, st, name = x.split(' ', 2); i = 'hear-' + k if k not in seen else f'hear-{k}-{st}'; seen.add(k); yield dict(id=i, name=name, kind=k, stand=st)
os.makedirs(os.path.join(ROOT, 'data', 'mapsounds'), exist_ok=True); names = set(); n = 0
for env, (game, a, b) in A.items():
    seen = set(); d = dict(env=env, game=game, audio=list(rows(a, seen)), both=list(rows(b, seen)))
    for x in d['audio'] + d['both']:
        assert x['name'] not in names, x['name']; names.add(x['name']); n += 1
    json.dump(d, open(os.path.join(ROOT, 'data', 'mapsounds', env + '.json'), 'w', encoding='utf-8', newline='\n'), indent=1)
print(n, 'exercises')
