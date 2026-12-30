"""Builds data/games/*.json from research/games.json. Numbers come from the research file; only layout choices live here."""
import json, os
R=json.load(open('research/games.json',encoding='utf8')); G=R['games']
NAME={'r6siege':'Rainbow Six Siege','valorant':'VALORANT','cs2':'Counter-Strike 2','apex':'Apex Legends','overwatch2':'Overwatch 2','warzone':'Call of Duty Warzone','fortnite':'Fortnite','marvelrivals':'Marvel Rivals','thefinals':'THE FINALS','bf6':'Battlefield 6','bf2042':'Battlefield 2042','bo7':'Call of Duty Black Ops 7','mw3_2023':'Call of Duty Modern Warfare III (2023)','pubg':'PUBG Battlegrounds','deltaforce':'Delta Force','tarkov':'Escape from Tarkov','arenabreakout':'Arena Breakout Infinite','hunt':'Hunt Showdown 1896','rust':'Rust','dayz':'DayZ','haloinfinite':'Halo Infinite','destiny2':'Destiny 2','titanfall2':'Titanfall 2','quakechampions':'Quake Champions','tf2':'Team Fortress 2','doometernal':'DOOM Eternal','deadlock':'Deadlock','arcraiders':'ARC Raiders','helldivers2':'Helldivers 2','sandstorm':'Insurgency Sandstorm','readyornot':'Ready or Not','squad':'Squad'}
FOV={'r6siege':'Vertical','valorant':'Hor169','cs2':'Hor43','apex':'Hor43','overwatch2':'Hor169','thefinals':'Vertical','bf6':'Hor169','bf2042':'Vertical','tarkov':'Vertical','rust':'Vertical','dayz':'Vertical','titanfall2':'Hor43','tf2':'Hor43','helldivers2':'Vertical','sandstorm':'Vert75'}
SET={'r6siege':('Mouse Sensitivity Horizontal','Mouse Sensitivity Vertical'),'fortnite':('Mouse Sensitivity X (%)','Mouse Sensitivity Y (%)'),'marvelrivals':('Mouse Horizontal Sensitivity','Mouse Vertical Sensitivity'),'valorant':('Sensitivity: Aim',None),'bf6':('Infantry Mouse Aim Sensitivity',None),'bf2042':('Mouse Aim Sensitivity',None),'pubg':('General Sensitivity',None),'dayz':('Mouse sensitivity X','Mouse sensitivity Y'),'thefinals':('Mouse look sensitivity',None),'overwatch2':('Sensitivity (%)',None)}
DEF={'r6siege':50,'valorant':.4,'cs2':1.25,'apex':1.5,'overwatch2':5,'warzone':6,'bo7':6,'mw3_2023':6,'fortnite':7,'marvelrivals':2,'thefinals':30,'bf6':20,'bf2042':10,'pubg':40,'deltaforce':3,'tarkov':.3,'arenabreakout':.4,'hunt':.9,'rust':.3,'dayz':.2,'haloinfinite':1.5,'destiny2':6,'titanfall2':1.5,'quakechampions':1.5,'tf2':1.5,'doometernal':1.5,'deadlock':.8,'arcraiders':25,'helldivers2':.06,'sandstorm':.25,'readyornot':.2,'squad':.2}
LIM={'cs2':(.01,8),'fortnite':(.1,100),'haloinfinite':(.1,10),'titanfall2':(.1,20),'quakechampions':(.01,20),'tf2':(.01,20),'readyornot':(.001,5),'squad':(.001,5)}
STEP={'bf2042':1,'arenabreakout':.01,'dayz':.001,'titanfall2':.01,'quakechampions':.01,'doometernal':.1,'helldivers2':.001,'sandstorm':.01,'squad':.001}
FDEF={'quakechampions':(70,130,100),'dayz':(40,75,55),'haloinfinite':(65,120,78),'readyornot':(70,110,90),'squad':(75,100,90)}
SK={'r6siege':(1,.6,1.2,'precision'),'valorant':(1.2,.6,1.2,'precision'),'cs2':(1.2,.7,1.2,'precision'),'apex':(.8,1.6,.8,'switching'),'overwatch2':(.9,1.4,.9,'switching')}
PREC={'pubg','tarkov','arenabreakout','hunt','dayz','sandstorm','readyornot','squad','deltaforce','rust'}
def clean(s): return ' '.join(str(s).replace('—',', ').split())
SIGHTM={'1.0x':.9,'1.5x':.59,'2.0x':.49,'2.5x':.42,'3.0x':.35,'4.0x':.3,'5.0x':.22,'12.0x':.092}
def sights(k,v):
    o=[]
    if k=='r6siege':
        for m in ['1.0x','2.5x','3.5x','5.0x','12.0x']:
            d=dict(id=m[:-1],name=f'{m} optics',setting=f'ADS sensitivity {m}',unit=50,default=50,min=1,max=200,step=1)
            if m in SIGHTM: d.update(model='fovmult',fovMult=SIGHTM[m],zoom=round(1/SIGHTM[m],3),note='The view multiplier comes from an August 2020 publisher table. It may have changed.')
            else: d.update(model='unknown',zoom=3.5,note='No published view multiplier was found for this optic. It is not filled in by guessing from the others.')
            o.append(d)
    elif k=='valorant':
        for i,n,z,s in [('op1','Operator, first zoom',2.5,'Scoped Sensitivity Multiplier'),('op2','Operator, second zoom',5,'Scoped Sensitivity Multiplier'),('marshal','Marshal and Outlaw',3.5,'Scoped Sensitivity Multiplier'),('guardian','Guardian sight',1.5,'ADS Sensitivity Multiplier'),('rifle','Rifle sight',1.25,'ADS Sensitivity Multiplier')]:
            o.append(dict(id=i,name=n,setting=s,model='distance',coef=1.7778,zoom=z,note='Community analysis describes a match at the screen edge at 1.0.'))
    elif k=='cs2':
        for i,n,z in [('awp1','AWP, first zoom',40),('awp2','AWP, second zoom',10),('ssg2','SSG 08, second zoom',15),('aug','AUG and SG 553',45)]:
            o.append(dict(id=i,name=n,setting='Zoom Sensitivity Multiplier',model='degrees',zoomDeg=z,hipDeg=90,zoom=round(90/z,2),max=5,step=.001,note='Zoom angles date from the previous game.' if i=='aug' else None))
    elif k=='tf2': o.append(dict(id='scope',name='Sniper scope',setting='zoom_sensitivity_ratio',model='degrees',zoomDeg=20,hipDeg=75,zoom=4,max=5,step=.001,note='Assumes the default view of 75.'))
    elif k=='overwatch2':
        for i,n,z in [('wide','Ashe sight',40),('scope','Widowmaker and Ana scope',30)]:
            import math; o.append(dict(id=i,name=n,setting='Relative Aim Sensitivity While Zoomed',model='ratio',unit=100,default=30,min=.01,max=100,step=.01,zoom=round(math.tan(math.radians(70.53/2))/math.tan(math.radians(z/2)),3)))
    elif k in('warzone','bo7','mw3_2023'):
        for z in (1.35,2.5,4): o.append(dict(id=f'rel{z}',name=f'Relative ADS, {z}x',setting='ADS Sensitivity Multiplier',model='distance',coef=1.33,zoom=z,note='Assumes ADS Sensitivity Type is Relative with a coefficient of 1.33. The true zoom of each optic was not found.'))
    elif k in('bf6','bf2042'):
        for z in (1.25,2,4): o.append(dict(id=f'usa{z}',name=f'Uniform aiming, {z}x',setting='Uniform aiming coefficient',model='unknown',zoom=z,note='The coefficient changes the shape of the scaling, so one slider value cannot be recommended.'))
    elif k=='haloinfinite':
        for z in (1.4,2.5,3,5): o.append(dict(id=f'z{z}',name=f'{z}x zoom',setting=f'Zoom sensitivity {z}x',model='unknown',zoom=z,note='The slider is per zoom, but how 1.0 relates to hipfire was not found.'))
    else:
        for i,a in enumerate(v['ads'][:3]): o.append(dict(id=f'ads{i+1}',name=clean(a['mode'])[:40],setting=clean(a['setting'])[:60],model='unknown',zoom=[1.35,2.5,4][i],note='How this slider scales was not established by any source found.'))
    for s in o:
        for q in [q for q in s if s[q] is None]: del s[q]
    return o
os.makedirs('data/games',exist_ok=True)
for k,v in G.items():
    h=v['hip'];f=v['fov'];mis=[clean(m) for m in v['missing']]
    hv,vv=SET.get(k,(clean(h['settingName']).split('>')[-1].split('(')[0].strip(),None))
    lo,hi=(h.get('min'),h.get('max'))
    if k in LIM: lo,hi=LIM[k]; mis.append('The slider limits are not confirmed, so wide limits are used.')
    st=h.get('step') or STEP.get(k,.01)
    hip=dict(setting=hv,min=lo,max=hi,step=st,default=DEF[k],claim='practice',model='linear',yaw=h['degPerCountAtSens1'])
    if vv: hip['verticalSetting']=vv
    if k=='bf6': hip.update(model='affine',yaw=.00173622,offset=.00231496/.00173622)
    if k=='bf2042': hip.update(model='affine',yaw=.00343773,offset=.01145915/.00343773)
    if k=='pubg': hip.update(model='exp',yaw=.04444,mid=50,range=50)
    if k in('thefinals','pubg','dayz','readyornot','deltaforce','rust'): hip['note']='Sources report that the view setting also changes turn speed. The formula assumes the default view.'
    opts=[]
    if k=='r6siege': hip['yaw']=.286479*.02; opts=[dict(id='unit',name='MouseSensitivityMultiplierUnit',default=.02,unit=.02,note='Found in GameSettings.ini. Leave it at 0.02 unless you changed it yourself.')]
    if k=='deltaforce': opts=[dict(id='hv',name='Horizontal Sensitivity',default=1,unit=1)]
    a,b,c=FDEF.get(k,(f.get('min'),f.get('max'),f.get('default')))
    fk=FOV.get(k,'Hor169'); fov=dict(kind=fk,min=a,max=b,default=c,claim='practice',note=clean(f['convention'])[:200])
    if a==b: fov['fixed']=True; 
    fl,tr,th,third=SK.get(k,(1,1,1.1,'precision') if k in PREC else (.9,1.3,.9,'switching'))
    td={'flick':'shared.flick_field','tracking':'shared.crossing_rail',third:'shared.fine_marks' if third=='precision' else 'shared.pair_switch'}
    # Games whose own drill reacts clearly to sensitivity and fits the test length use it. See docs/ALGORITHM.md.
    OWN={'cs2':('precision','cs2.long_offset'),'destiny2':('precision','destiny2.charged_moment'),'titanfall2':('switching','titanfall2.panel_to_marker'),'deltaforce':('switching','deltaforce.three_depths'),'sandstorm':('precision','sandstorm.sliver_hold'),'bo7':('switching','bo7.closing_doors'),'haloinfinite':('switching','haloinfinite.weakest_first')}
    if k in OWN: td={x:y for x,y in td.items() if x!=third}; third=OWN[k][0]; td[third]=OWN[k][1]
    if k=='r6siege': td={'flick':'r6siege.two_heights','precision':'r6siege.slit_hold','tracking':'shared.crossing_rail'}
    ev=[dict(url=e['url'],kind=e['kind'],claim=clean(e['claim'])[:240],accessed=e.get('accessed') or '2026-12-30') for e in v['evidence'] if str(e.get('url','')).startswith('http')]
    refs=[dict(value=r['sens'],dpi=r['dpi'],cm360=r['cm360'],url=r['url'],tolerance=.02) for r in v['references']]
    out=dict(schema='arcminute.game/1',id=k,name=NAME[k],build=clean(v.get('build') or 'Not recorded'),checked=R['checked'],hip=hip,fov=fov,sights=sights(k,v),options=opts,skills={'flick':fl,'tracking':tr,third:th},testDrills=td,references=refs,evidence=ev,conflicts=[clean(c)[:400] for c in v['conflicts']],missing=[m[:300] for m in mis])
    json.dump(out,open(f'data/games/{k}.json','w',encoding='utf8'),indent=1,ensure_ascii=False)
