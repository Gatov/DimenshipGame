"""A picture: the room, the door, the mop and the figure in one scene, seen by one camera, and the lines it gives."""
from cart import *
from scipy.interpolate import PchipInterpolator
def clean(ids,amin):
    """regions too small to draw go to their neighbour"""
    bad=np.zeros(ids.shape,bool)
    for i in np.unique(ids):
        if i==0: continue
        l,n=ndi.label(ids==i); a=np.bincount(l.ravel()); sm=np.nonzero(a<amin)[0]; sm=sm[sm>0]; bad|=np.isin(l,sm)
    ix=ndi.distance_transform_edt(bad,return_distances=False,return_indices=True); return ids[ix[0],ix[1]]
def inside(Q,r):
    ok=(Q[:,0]>=r[0])&(Q[:,0]<=r[2])&(Q[:,1]>=r[1])&(Q[:,1]<=r[3]); out=[];cur=[]
    for o,q in zip(ok,Q):
        if o:cur.append(q)
        elif cur:out.append(np.array(cur));cur=[]
    if cur:out.append(np.array(cur))
    return [c for c in out if len(c)>9]
class Comp:
    def __init__(s,cam,XL,XR,Y0=0,Yend=16,Zc=3.0,door=(5.3,6.4),swing=95,org=(0,4),head=35,pose=None,cart_kw={},ext=None,mop=None,ss=3,cartoff=0,cartframe=None):
        s.cam=cam;s.XL,s.XR,s.Yend,s.Zc=XL,XR,Yend,Zc;s.door=door;s.ss=ss;s.org=org;s.th=math.radians(head);s.P=pose or Pose()
        fs,fm,fp,s.info=sc.figure(s.P); c=cart(**cart_kw); s.swing=math.radians(swing)
        # leaf frame: hinge at the far jamb, x along the leaf, y its thickness; shut it runs back towards the camera (-Y)
        s.hinge=v(XR,door[1]-.03); s.lw=door[1]-door[0]-.05
        ld=Obj(); ld.box(200,(s.lw/2,0,1.045),(s.lw/2,.022,1.035),.003)
        ld.p=f'if(i==200.){{vec2 q=vec2(p.x,p.z);vec2 a=abs(q-vec2({s.lw/2+.03:.3f},1.52))-vec2(.24,.28);float e=max(a.x,a.y);if(e<0.)return e>-.03?204.:203.;}}\n'+ld.p
        hx=s.lw-.09; 
        for y in(-1,1): ld.solid(206,f'min(cap(p,{g(v(hx,y*.02,1.02))},{g(v(hx,y*.06,1.02))},.012),cap(p,{g(v(hx,y*.06,1.02))},{g(v(hx-.13,y*.06,1.02))},.011))'); 
        for z in(.28,1.05,1.82): ld.solid(207,f'cap(p,{g(v(.012,.030,z-.05))},{g(v(.012,.030,z+.05))},.016)')
        mp=Obj(); near=1 if True else -1
        # mop in the leaf's frame, on its near face
        mx,my,lean,hz=(mop or (s.lw-.62,.62,(.44,-.565),1.0)); ft=v(mx,my,.125); top=v(mx+lean[0],my+lean[1],hz)
        ax=norm(top-ft); s.mop=(ft,top,ax)
        mp.solid(210,f'cap(p,{g(ft)},{g(top)},.0135)')
        mp.solid(211,f'sm(cap(p,{g(ft+v(-.075,0,.03))},{g(ft+v(.075,0,.03))},.024),cap(p,{g(ft+ax*.02)},{g(ft+ax*.11)},.022),.02)')
        n=9
        for j in range(n):
            t=(j/(n-1)-.5)*2; a=ft+v(t*.07,0,.025); b=ft+v(t*.150,.04+.05*math.cos(t*1.5)+.012*(j%2),-.055); c2=ft+v(t*.185,.08+.10*math.cos(t*1.4)+.035*(j%2),-.092)
            mp.solid(212+(j%3),f'sm(rc(p,{g(a)},{g(b)},.018,.029),rc(p,{g(b)},{g(c2)},.029,.030),.01)')
        # what is behind the door: steps going up, away from the corridor, and the rail
        st=Obj(); y0,y1=door[0]-.1,door[1]+.0
        for k in range(9): st.box(230+3*k,(XR+.95,door[0]+1.0+.27*k+1.5,.085+.17*k),(.75,1.5,.085),.002)
        a=v(XR+.30,door[0]+.95,.95);b=a+v(0,2.2,2.2*.17/.27); st.solid(260,f'min(cap(p,{g(a)},{g(b)},.02),cap(p,{g(a)},{g(a-v(0,0,.95))},.016))')
        # a fire extinguisher on the wall, on the near side of the door
        ey=door[0]-(ext or .62); ea=v(XR-.095,ey,.52)
        if ext: 
            st.solid(270,f'sm(cc(p,{g(ea)},{g(ea+v(0,0,.36))},.066,.066)-.006,cc(p,{g(ea+v(0,0,.36))},{g(ea+v(0,0,.44))},.05,.022),.03)')
            st.solid(271,f'min(cap(p,{g(ea+v(0,0,.45))},{g(ea+v(0,0,.485))},.018),cap(p,{g(ea+v(0,.03,.50))},{g(ea+v(0,-.09,.52))},.010))')
            st.solid(272,f'min(cap(p,{g(ea+v(0,.03,.47))},{g(ea+v(-.02,.10,.36))},.010),cap(p,{g(ea+v(-.02,.10,.36))},{g(ea+v(-.02,.085,.10))},.012))')
            st.solid(273,f'cc(p,{g(ea+v(0,0,.17))},{g(ea+v(0,0,.28))},.0735,.0735)')
        D=door
        wall=f'''{{float d=min(p.z,min({Zc}-p.z,min(p.x-({XL}),{Yend}-p.y)));
 float r=max(max({XR}-p.x,p.x-{XR+.14}),-max(max({D[0]}-p.y,p.y-{D[1]}),p.z-2.12));d=min(d,min(r,{XR+4.}-p.x));u(d,90.);}}\n'''
        s.fmap=f'''{fs}
void map(vec3 w){{B=1e9;I=0.;vec3 p=w;{wall}
 {{float bd=length(w-{g(v(XR+1.,(y0+y1)/2+1.5,1.))})-3.6;if(bd>.2)u(bd,0.);else{{{st.m}}}}}
 p=w-{g(v(org[0],org[1],0))};p=rz(p,{s.th:.5f});
 {{float bd=length(p-vec3(0,.35,.8))-1.35;if(bd>.2)u(bd,0.);else{{{fm}{c.m}}}}}
 p=w-{g(v(s.hinge[0],s.hinge[1],0))};p=vec3(dot(p.xy,vec2({-math.sin(s.swing):.5f},{-math.cos(s.swing):.5f})),dot(p.xy,vec2({math.cos(s.swing):.5f},{-math.sin(s.swing):.5f})),p.z);
 {{float bd=length(p-vec3(.5,0,1.))-1.4;if(bd>.2)u(bd,0.);else{{{ld.m}{mp.m}}}}}}}
float paint(vec3 w,float i){{vec3 p=w;if(i==90.)return 0.;{st.p}
 p=w-{g(v(org[0],org[1],0))};p=rz(p,{s.th:.5f});{fp}{c.p}
 p=w-{g(v(s.hinge[0],s.hinge[1],0))};p=vec3(dot(p.xy,vec2({-math.sin(s.swing):.5f},{-math.cos(s.swing):.5f})),dot(p.xy,vec2({math.cos(s.swing):.5f},{-math.sin(s.swing):.5f})),p.z);{ld.p}{mp.p}return i;}}
'''
        s.solids=s.fmap.replace(wall,'')
    def world(s,p): # figure frame to world
        c,n=math.cos(s.th),math.sin(s.th); p=np.atleast_2d(p); return np.stack([c*p[:,0]+n*p[:,1]+s.org[0],-n*p[:,0]+c*p[:,1]+s.org[1],p[:,2]],1)
    def run(s):
        s.ids,s.dep=trace(s.fmap,s.cam,s.ss,far=30); s.ids=clean(s.ids,int(14*s.ss**2)); s.raw=s.dep.copy(); s.d2=np.where(s.ids>0,s.dep,1e3); s.dm=ndi.minimum_filter(s.d2[::2,::2],int(5*s.ss)); s.lines=[]; return s
    def line(s,P3,w=2,dash=None,grp='corridor',halo=True,tol=.05,ht=.25):
        P3=np.asarray(P3,float); q=s.cam.proj(P3)
        # keep to what is before the camera
        for run in s.vis(P3,tol,ht if halo else None): s.lines.append((grp,w,dash,run))
    def vis(s,P3,tol,ht):
        fw=s.cam.fw; pts=[]
        for a,b in zip(P3,P3[1:]):
            da,db=(a-s.cam.pos)@fw,(b-s.cam.pos)@fw
            if da<.4 and db<.4: continue
            if da<.4:a=a+(b-a)*(.4-da)/(db-da)
            if db<.4:b=b+(a-b)*(.4-db)/(da-db)
            A,Bb=s.cam.proj(a)[0],s.cam.proj(b)[0]; n=int(min(max(np.hypot(*(Bb-A)[:2]),2),6000)); t=np.linspace(0,1,n+1)
            z=1/((1-t)/A[2]+t/Bb[2]); pts+=[(A[0]+(Bb[0]-A[0])*u_,A[1]+(Bb[1]-A[1])*u_,zz) for u_,zz in zip(t,z)]
        out=[];cur=[]; h,w=s.dep.shape
        for x,y,z in pts:
            i,j=int(y*s.ss),int(x*s.ss); ok=s.R[0]<=x<=s.R[2] and s.R[1]<=y<=s.R[3] and not(x<268 and y<130)
            if ok:
                ok=(s.d2 if ht is not None else s.raw)[max(i-2,0):i+3,max(j-2,0):j+3].max()>z-tol
                if ok and ht is not None: ok=s.dm[min(i//2,s.dm.shape[0]-1),min(j//2,s.dm.shape[1]-1)]>z-ht
            if ok:cur.append((x,y))
            elif cur:out.append(np.array(cur));cur=[]
        if cur:out.append(np.array(cur))
        return [o for o in out if len(o)>(6 if ht is None else 14)]
    sag=5; tile=1.5; tiles=(-1.0,.2,1.4); R=(72,72,1208,648); sig=2.6;err=.8

    def corridor(s,lights=(),joints=(),rail=True,far=True):
        XL,XR,Z,E=s.XL,s.XR,s.Zc,s.Yend; D=s.door; L=s.line
        L([(XL,0,0),(XL,E,0)],3);L([(XR,0,0),(XR,D[0]-.06,0)],3);L([(XR,D[1]+.06,0),(XR,E,0)],3)
        L([(XL,0,Z),(XL,E,Z)],3);L([(XR,0,Z),(XR,E,Z)],3)
        L([(XL,E,0),(XL,E,Z),(XR,E,Z),(XR,E,0),(XL,E,0)],3)
        L([(XL,0,.12),(XL,E,.12)],2);L([(XR,0,.12),(XR,D[0]-.06,.12)],2);L([(XR,D[1]+.06,.12),(XR,E,.12)],2)
        if rail:
            for z in(.92,1.04): L([(XL,0,z),(XL,E,z)],2);L([(XR,0,z),(XR,D[0]-.06,z)],2);L([(XR,D[1]+.06,z),(XR,E,z)],2)
        t=np.linspace(0,2*np.pi,73)
        for x,y in lights:
            for r,z in((.24,Z),(.24,Z-.03),(.12,Z-.10)): L(np.stack([x+r*np.cos(t),y+r*np.sin(t),0*t+z],1),2,halo=False,tol=.3)
        for y in joints: L([(XL,y,0),(XR,y,0)],s.tile)
        for x in s.tiles: L([(x,0,0),(x,E,0)],s.tile)
        # the stairwell's door frame, and the lamp over it
        for o,w in((.0,3),(.07,2)): L([(XR,D[0]-o,0),(XR,D[0]-o,2.12+o),(XR,D[1]+o,2.12+o),(XR,D[1]+o,0)],w,None,'door')
        L([(XR+.14,D[1],0),(XR+.14,D[1],2.12),(XR,D[1],2.12)],2,None,'door',halo=False); L([(XR,D[1],0),(XR+3,D[1],0)],2,None,'door',halo=False)
        yy=(D[0]+D[1])/2; b=.24; L([(XR-.02,yy-b,2.30),(XR-.02,yy+b,2.30),(XR-.02,yy+b,2.46),(XR-.02,yy-b,2.46),(XR-.02,yy-b,2.30)],2,None,'door')
    def local(s,P3,w=2.5,grp='ruta',tol=.02):
        for r in s.vis(s.world(P3),tol,None): s.lines.append((grp,w,None,r))
    def hair(s):
        hd=s.info['head']
        def on(c,r,az,el):
            az,el=np.radians(az),np.radians(el); return np.array(c)+np.stack([np.sin(az)*np.cos(el),np.cos(az)*np.cos(el),np.sin(el)],1)*np.array(r)*1.02
        t=np.linspace(0,1,16)
        for a0,e0,a1,e1 in s.strands: s.local(hd(on((0,-.018,.012),(.086,.098,.102),a0+(a1-a0)*t,e0+(e1-e0)*t+s.sag*np.sin(np.pi*t))),2,tol=.03)
        for r0,r1,p0,p1 in s.swirl:
            p=np.radians(p0+(p1-p0)*t); r=r0+(r1-r0)*t; x,z=r*np.cos(p),r*np.sin(p); y=-np.sqrt(np.maximum(1-x*x-z*z,0)); s.local(hd(np.stack([x*.047,-.132+y*.037,-.046+z*.043],1)),2,tol=.03)
        for az,el in s.gathers: s.local(hd(on((0,-.012,.050),(.092,.104,.080),az+4*t[:12],el-22*(1-t[:12]))),2,tol=.012)
        for h in s.info['hands']:
            for i in(-1,0,1): s.local([(h[0]+i*.0225,h[1]+y,h[2]+z) for y,z in((-.012,.047),(.004,.050),(.020,.049),(.036,.034),(.050,.012),(.051,-.006))],2,tol=.022)
        for w in s.wisps:
            w=np.array(w); s.local(hd(PchipInterpolator(np.linspace(0,1,len(w)),w)(t)),2,tol=.03)
    strands=()
    gathers=()
    swirl=()
    wisps=(((.034,-.158,-.055),(.034,-.176,-.11),(.022,-.180,-.17),(.0,-.168,-.23)),((.012,-.186,-.060),(.014,-.212,-.12),(.004,-.198,-.19)))
    def folds(s):
        S=s.info['surf']; h=s.P.hem
        def fold(a0,a1,z0,z1,bend=6):
            t=np.linspace(0,1,14); s.local(S(a0+(a1-a0)*t+bend*np.sin(np.pi*t),z0+(z1-z0)*t),2)
        for q in s.foldset: fold(*q)
    foldset=((150,138,.92,.70),(196,206,.90,.72),(172,170,.86,.76),(128,140,1.13,1.08),(215,205,1.14,1.085),(205,190,1.30,1.22))
    def clock(s,c,ax,r=.2):
        c,ax=v(*c),v(*ax); up=v(0,0,1); q=lambda a,k:c+ax*(k*r*math.sin(a))+up*(k*r*math.cos(a)); t=np.linspace(0,2*np.pi,61)
        s.line([q(a,1) for a in t],2.5,halo=False,tol=.3); m=math.radians
        s.line([c,q(m(67),.5)],2.5,halo=False,tol=.3); s.line([c,q(m(84),.78)],2,halo=False,tol=.3)
        for a in range(0,360,90): s.line([q(m(a),.8),q(m(a),.92)],2)
    def door_at(s,x,y,z):
        u,n=v(-math.sin(s.swing),-math.cos(s.swing)),v(math.cos(s.swing),-math.sin(s.swing)); q=s.hinge+u*x+n*y; return (q[0],q[1],z)
    def collect(s):
        """every line of the picture, by group, as (weight, dash, points, key)"""
        org=set(range(1,90))|set(range(100,274)); G={k:[] for k in('corridor','door','mop','cart','ruta')}
        def grp(i): return 'ruta' if i<90 else 'cart' if i<200 else 'door' if i<210 or i>=230 else 'mop'
        def cls(k,nr):
            a,b=grp(k[0]) if k[0] else '',grp(k[1]); w=s.weight(k,nr,a!=b or (nr>=270 and 0 in k)); soft=nr<90 or 210<=nr<230 or nr==185
            return (grp(nr),w,(1.3 if nr in(1,2,3,4,5,13,14,23,29,60,61) else 1.7 if nr in range(17,23) else s.sig) if soft else 1.0) if w else None
        for c,Q in contours(s.ids,s.dep,s.ss,(0,0,W,H),org,cls):
            for q in inside(Q,s.R): G[c[0]].append((c[1],None,q,c))
        for gr,w,d,Q in s.lines: G[gr].append((w,d,Q,(0,0)))
        s.G=G; return G
    def weight(s,k,nr,outer):
        a,b=k
        if nr<90: 
            if outer: return 4
            return 2.5
        if 212<=a<=214 and 212<=b<=214: return 2
        if 230<=nr<262 or nr>=270 and not outer: return 2
        if outer: return 3
        return 2
