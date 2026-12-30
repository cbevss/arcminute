import json,sys,os
OUT=os.environ.get('ARC_PACKS','.')
def c(v): return [round(float(x),3) if float(x)!=int(x) else int(x) for x in v]
def B(x,y,z,w,h,d,**k): return dict(p='box',at=c((x,y,z)),s=c((w,h,d)),**k)
def P(kind,x,y,z,w,h,d,**k): return dict(p=kind,at=c((x,y,z)),s=c((w,h,d)),**k)
def two(x,y,z,w,h,d,kind='box',**k): return [P(kind,-x,y,z,w,h,d,**k),P(kind,x,y,z,w,h,d,**k)]
def mv(k,axis,**o): return dict(k=k,axis=c(axis),**o)
def st(x,y,z): return dict(at=c((x,y,z)))
def pa(k,a,b=None,sp=None,**o):
    d=dict(k=k,at=c(a))
    if b is not None: d['to']=c(b)
    if sp is not None: d['speed']=sp if isinstance(sp,(int,float)) else list(sp)
    for q,v in o.items(): d[q]=list(v) if isinstance(v,tuple) else v
    if 'pts' in d: d['pts']=[c(x) for x in d['pts']]
    return d
def T(path,w=.4,h=.5,**k): return dict(s=[w,h],**fx(k),path=path)
def O(path,r=.2,**k): return dict(shape='orb',s=[r],**fx(k),path=path)
def L(path,r=.22,h=1.2,**k): return dict(shape='pill',s=[r,h],**fx(k),path=path)
def fx(k): return {('on' if a=='on_' else a):(list(v) if isinstance(v,tuple) else v) for a,v in k.items()}
def W(win,*t,m=1,**k):
    d={}
    if 'tag' in k: d['tag']=k.pop('tag')
    if m: d['mirror']=True
    d['window']=win
    for a,v in k.items(): d[a]=list(v) if isinstance(v,tuple) else v
    d['t']=list(t); return d
def D(id,name,skill,trains,cue,success,fail,why,arena,waves,task=None,rig=None,wp=None,approx=None,**k):
    d=dict(id=id,name=name,skill=skill,trains=trains,cue=cue,success=success,fail=fail,why=why)
    if approx: d['approx']=approx
    d['arena']=arena
    if rig: d['rig']=rig
    if wp: d['weapons']=wp if isinstance(wp,list) else [wp]
    t=dict(count=20,short=6); t.update({a:(list(v) if isinstance(v,tuple) else v) for a,v in (task or {}).items()}); d['task']=t; d['waves']=waves; d.update(k); return d
def pack(id,name,style,*ds):
    for x in ds: x['id']=id+'.'+x['id']
    assert len(ds)==6,(id,len(ds))
    j=lambda o: json.dumps(o,separators=(',',':'),ensure_ascii=False)
    out=['{"id":%s,"game":%s,"name":%s,"style":%s,"drills":['%(j(id),j(id),j(name),j(style))]
    b=[]
    for d in ds:
        w=d.pop('waves'); head=j(d)[:-1]; b.append(head+',"waves":[\n '+',\n '.join(j(x) for x in w)+']}')
    out.append(',\n'.join(b)); out.append(']}\n')
    open(f'{OUT}/{id}.json','w',encoding='utf-8',newline='').write('\n'.join(out))
SEMI=lambda n='Single',**k: dict(name=n,**k)
AUTO=lambda n='Rapid',rpm=600,**k: dict(name=n,mode='auto',rpm=rpm,**k)
