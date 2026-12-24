"""Scene engine: signed-distance solids on the GPU -> id/depth map -> contours as Beziers; 3D lines cut by the depth map."""
import numpy as np, moderngl, math
from scipy import ndimage as ndi
W,H=1280,720
def v(*a): return np.array(a,float)
def norm(a): return a/np.linalg.norm(a)

class Cam:
    def __init__(s,pos,look,fov_px,cx=640,cy=360):
        s.pos=np.array(pos,float); s.f=fov_px; s.cx,s.cy=cx,cy
        s.fw=norm(np.array(look,float)-s.pos); s.rt=norm(np.cross(s.fw,[0,0,1])); s.up=np.cross(s.rt,s.fw)
    def proj(s,P):
        d=np.atleast_2d(P)-s.pos; z=d@s.fw
        return np.stack([s.cx+s.f*(d@s.rt)/z, s.cy-s.f*(d@s.up)/z, z],1)

HEAD='''#version 330
uniform vec3 pos,fw,rt,up; uniform float f; uniform vec2 c; uniform vec4 rect; uniform vec2 res; out vec4 o;
float el(vec3 p,vec3 c,vec3 r){p-=c;float k0=length(p/r),k1=length(p/(r*r));return k1<1e-6?-min(r.x,min(r.y,r.z)):k0*(k0-1.)/k1;}
float cap(vec3 p,vec3 a,vec3 b,float r){vec3 q=p-a,d=b-a;return length(q-d*clamp(dot(q,d)/dot(d,d),0.,1.))-r;}
float rc(vec3 p,vec3 a,vec3 b,float r1,float r2){vec3 ba=b-a;float l2=dot(ba,ba),rr=r1-r2,a2=l2-rr*rr,il2=1./l2;vec3 pa=p-a;float y=dot(pa,ba),z=y-l2;
 vec3 xx=pa*l2-ba*y;float x2=dot(xx,xx),y2=y*y*l2,z2=z*z*l2,k=sign(rr)*rr*rr*x2;
 if(sign(z)*a2*z2>k)return sqrt(x2+z2)*il2-r2; if(sign(y)*a2*y2<k)return sqrt(x2+y2)*il2-r1; return (sqrt(x2*a2*il2)+y*rr)*il2-r1;}
// flat-ended cone
float cc(vec3 p,vec3 a,vec3 b,float ra,float rb){float rba=rb-ra,baba=dot(b-a,b-a),papa=dot(p-a,p-a),paba=dot(p-a,b-a)/baba;float x=sqrt(max(papa-paba*paba*baba,0.));
 float cax=max(0.,x-((paba<.5)?ra:rb)),cay=abs(paba-.5)-.5,k=rba*rba+baba,ff=clamp((rba*(x-ra)+paba*baba)/k,0.,1.),cbx=x-ra-ff*rba,cby=paba-ff;
 float s=(cbx<0.&&cay<0.)?-1.:1.;return s*sqrt(min(cax*cax+cay*cay*baba,cbx*cbx+cby*cby*baba));}
float bx(vec3 p,vec3 c,vec3 h,float r){vec3 q=abs(p-c)-h+r;return length(max(q,0.))+min(max(q.x,max(q.y,q.z)),0.)-r;}
float sm(float a,float b,float k){float h=max(k-abs(a-b),0.)/k;return min(a,b)-h*h*k*.25;}
float smx(float a,float b,float k){return -sm(-a,-b,k);}
vec3 rx(vec3 p,float a){float s=sin(a),c=cos(a);return vec3(p.x,c*p.y-s*p.z,s*p.y+c*p.z);}
vec3 ry(vec3 p,float a){float s=sin(a),c=cos(a);return vec3(c*p.x+s*p.z,p.y,-s*p.x+c*p.z);}
vec3 rz(vec3 p,float a){float s=sin(a),c=cos(a);return vec3(c*p.x-s*p.y,s*p.x+c*p.y,p.z);}
float B,I;
void u(float d,float i){if(d<B){B=d;I=i;}}
'''
MAIN='''
void main(){vec2 px=rect.xy+(gl_FragCoord.xy/res)*(rect.zw-rect.xy);px.y=rect.y+rect.w-px.y;
 vec3 d=normalize(fw*f+rt*(px.x-c.x)-up*(px.y-c.y));float t=.5;bool hit=false;
 for(int i=0;i<400;i++){vec3 p=pos+d*t;map(p);if(B<.0003){hit=true;break;}t+=B*.6;if(t>FAR)break;}
 o=hit?vec4(paint(pos+d*t,I),t*dot(d,fw),0,1):vec4(0,1e3,0,1);}
'''
_ctx=None
def trace(body,cam,ss=3,far=12.,rect=(0,0,W,H)):
    """body must define map(vec3) that fills B,I and float paint(vec3,float). Returns id map and depth at ss x."""
    global _ctx
    _ctx=_ctx or moderngl.create_standalone_context()
    w,h=int((rect[2]-rect[0])*ss),int((rect[3]-rect[1])*ss)
    pr=_ctx.program(vertex_shader='#version 330\nin vec2 p;void main(){gl_Position=vec4(p,0,1);}',fragment_shader=HEAD+body+MAIN.replace('FAR',f'{far:.1f}'))
    for k,val in dict(pos=tuple(cam.pos),fw=tuple(cam.fw),rt=tuple(cam.rt),up=tuple(cam.up),f=cam.f,c=(cam.cx,cam.cy),rect=rect,res=(w,h)).items():
        if k in pr: pr[k].value=val
    vb=_ctx.buffer(np.array([-1,-1,1,-1,-1,1,1,1],'f4')); va=_ctx.vertex_array(pr,vb,'p')
    fb=_ctx.framebuffer([_ctx.texture((w,h),4,dtype='f4')]); fb.use(); va.render(moderngl.TRIANGLE_STRIP)
    a=np.frombuffer(fb.read(components=4,dtype='f4'),'f4').reshape(h,w,4)[::-1]
    return a[...,0].round().astype(int),a[...,1].copy()

# ---- curve fitting (Schneider) ----
def bez(c,t):
    t=np.asarray(t)[:,None]; return (1-t)**3*c[0]+3*(1-t)**2*t*c[1]+3*(1-t)*t*t*c[2]+t**3*c[3]
def fit(P,err,t0=None,t1=None,out=None,depth=0):
    out=[] if out is None else out; n=len(P)
    def tang(i,j):
        d=P[j]-P[i]; l=np.linalg.norm(d); return d/l if l>1e-9 else v(1,0)
    k=min(max(2,n//6),6,n-1)
    if t0 is None:t0=tang(0,k)
    if t1 is None:t1=tang(-1,-1-k)
    L=np.linalg.norm(P[-1]-P[0])
    if n<=3: out.append(np.array([P[0],P[0]+t0*L/3,P[-1]+t1*L/3,P[-1]])); return out
    u=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))]; u/=max(u[-1],1e-9)
    for it in range(6):
        b0,b1,b2,b3=(1-u)**3,3*u*(1-u)**2,3*u*u*(1-u),u**3
        A1,A2=b1[:,None]*t0,b2[:,None]*t1; T=P-(b0+b1)[:,None]*P[0]-(b2+b3)[:,None]*P[-1]
        c00,c01,c11=(A1*A1).sum(),(A1*A2).sum(),(A2*A2).sum(); x0,x1=(A1*T).sum(),(A2*T).sum(); det=c00*c11-c01*c01
        al,ar=((x0*c11-x1*c01)/det,(c00*x1-c01*x0)/det) if abs(det)>1e-9 else (0,0)
        S=np.linalg.norm(P[-1]-P[0])
        if al<1e-3*S or ar<1e-3*S or al>4*S+20 or ar>4*S+20: al=ar=S/3
        c=np.array([P[0],P[0]+t0*al,P[-1]+t1*ar,P[-1]]); q=bez(c,u); e=np.linalg.norm(q-P,axis=1); m=e.argmax()
        if e[m]<err: out.append(c); return out
        d1=3*((1-u)**2)[:,None]*(c[1]-c[0])+6*((1-u)*u)[:,None]*(c[2]-c[1])+3*(u*u)[:,None]*(c[3]-c[2])
        d2=6*(1-u)[:,None]*(c[2]-2*c[1]+c[0])+6*u[:,None]*(c[3]-2*c[2]+c[1])
        nu=((q-P)*d1).sum(1); de=(d1*d1).sum(1)+((q-P)*d2).sum(1); u=np.clip(np.where(abs(de)>1e-9,u-nu/de,u),0,1); u=np.maximum.accumulate(u)
    m=min(max(m,2),n-3)
    if n<6: out.append(c); return out
    kk=min(4,m,n-1-m); tc=P[m-kk]-P[m+kk]; l=np.linalg.norm(tc); tc=tc/l if l>1e-9 else t0
    fit(P[:m+1],err,t0,tc,out); fit(P[m:],err,-tc,t1,out); return out
def corners(P,ang=50,k=5):
    n=len(P); r=[0]
    if n>2*k+2:
        a=P[k:-k]-P[:-2*k]; b=P[2*k:]-P[k:-k]
        c=(a*b).sum(1)/np.maximum(np.linalg.norm(a,axis=1)*np.linalg.norm(b,axis=1),1e-9); an=np.degrees(np.arccos(np.clip(c,-1,1)))
        i=0
        while i<len(an):
            if an[i]>ang:
                j=i
                while j+1<len(an) and an[j+1]>ang:j+=1
                r.append(i+an[i:j+1].argmax()+k); i=j
            i+=1
    return r+[n-1]
def resample(P,step=1.):
    s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))]; n=max(int(s[-1]/step),2); t=np.linspace(0,s[-1],n+1)
    return np.stack([np.interp(t,s,P[:,0]),np.interp(t,s,P[:,1])],1)
def f1(x):
    s=f'{x:.1f}'; return s[:-2] if s.endswith('.0') else s
def pathd(P,err=.7,ang=50):
    P=resample(np.asarray(P)[:,:2]); cs=corners(P,ang); d=f'M{f1(P[0][0])} {f1(P[0][1])}'
    for a,b in zip(cs,cs[1:]):
        if b-a<1: continue
        for c in fit(P[a:b+1],err):
            ch=np.linalg.norm(c[3]-c[0]); 
            dv=max(abs((c[3]-c[0])[0]*(q-c[0])[1]-(c[3]-c[0])[1]*(q-c[0])[0]) for q in c[1:3])/max(ch,1e-6) if ch>1e-6 else 9
            if dv<.35: d+=f' L{f1(c[3][0])} {f1(c[3][1])}'
            else: d+=' C'+' '.join(f'{f1(q[0])} {f1(q[1])}' for q in c[1:])
    return d

# ---- contours of the id map ----
def contours(ids,dep,ss,rect,organic,cls,minlen=4):
    """Boundaries between regions, each once, split where three meet. Only where the nearer side is organic."""
    h,w=ids.shape; adj={}; near={}
    def add(a,b,key,nr): near[frozenset((a,b))]=nr; adj.setdefault(a,[]).append((b,key)); adj.setdefault(b,[]).append((a,key))
    org=np.isin(ids,list(organic))
    ys,xs=np.nonzero(ids[:,1:]!=ids[:,:-1])
    for y,x in zip(ys,xs):
        a,b=(y,x),(y,x+1); n=a if dep[a]<dep[b] else b
        if org[n] or (org[a] and org[b]): add((x+1,y),(x+1,y+1),tuple(sorted((ids[a],ids[b]))),ids[n])
    ys,xs=np.nonzero(ids[1:]!=ids[:-1])
    for y,x in zip(ys,xs):
        a,b=(y,x),(y+1,x); n=a if dep[a]<dep[b] else b
        if org[n] or (org[a] and org[b]): add((x,y+1),(x+1,y+1),tuple(sorted((ids[a],ids[b]))),ids[n])
    used=set(); out=[]
    def isnode(p): 
        e=adj[p]; return len(e)!=2 or e[0][1]!=e[1][1]
    def walk(p,q,key):
        ch=[p,q]; used.add(frozenset((p,q)))
        while not isnode(ch[-1]):
            nx=[r for r,_ in adj[ch[-1]] if frozenset((ch[-1],r)) not in used]
            if not nx: break
            used.add(frozenset((ch[-1],nx[0]))); ch.append(nx[0])
        return ch
    for p in list(adj):
        if isnode(p):
            for q,k in adj[p]:
                if frozenset((p,q)) not in used: out.append((k,walk(p,q,k)))
    for p in list(adj):
        for q,k in adj[p]:
            if frozenset((p,q)) not in used: out.append((k,walk(p,q,k)))
    # a chain's class (group, weight, smoothing) and the merging of the straightest pair at every junction
    C=[]
    for k,ch in out:
        nn=[near[frozenset(e)] for e in list(zip(ch,ch[1:]))[::3]]; nr=max(set(nn),key=nn.count); c=cls(k,nr)
        if c: C.append([c,ch])
    def dirn(ch,end):
        m=min(len(ch)-1,int(6*ss)); a,b=(ch[0],ch[m]) if end==0 else (ch[-1],ch[-1-m]); return norm(np.array(b,float)-np.array(a,float))
    while True:
        nodes={}
        for n,(c,ch) in enumerate(C):
            if ch[0]!=ch[-1]: nodes.setdefault((ch[0],c),[]).append((n,0)); nodes.setdefault((ch[-1],c),[]).append((n,1))
        best=None; done=set(); pairs=[]
        for (p,c),L in nodes.items():
            for a in range(len(L)):
                for b in range(a+1,len(L)):
                    if L[a][0]==L[b][0]: continue
                    dd=-dirn(C[L[a][0]][1],L[a][1])@dirn(C[L[b][0]][1],L[b][1]); pairs.append((dd,p,c,L[a],L[b]))
        pairs.sort(key=lambda e:-e[0]); touched=set(); merged=False; dead=set()
        for dd,p,c,a,b in pairs:
            if dd<.55: break
            if a[0] in touched or b[0] in touched: continue
            A=C[a[0]][1] if a[1] else C[a[0]][1][::-1]; Bc=C[b[0]][1] if b[1]==0 else C[b[0]][1][::-1]
            C[a[0]]=[c,A+Bc[1:]]; dead.add(b[0]); touched|={a[0],b[0]}; merged=True
        C=[x for n,x in enumerate(C) if n not in dead]
        if not merged: break
    res=[]
    for c,ch in C:
        P=np.array(ch,float)/ss+v(rect[0],rect[1])
        if len(P)/ss<minlen*1.2: continue
        closed=ch[0]==ch[-1]; s=c[2]*ss
        if closed: Q=ndi.gaussian_filter1d(P[:-1],s,axis=0,mode='wrap'); Q=np.vstack([Q,Q[:1]])
        else:
            m=min(len(P)-1,int(4*s)); A=2*P[0]-P[m:0:-1]; Bc=2*P[-1]-P[-2:-m-2:-1]; Q=ndi.gaussian_filter1d(np.vstack([A,P,Bc]),s,axis=0)[m:m+len(P)]
        res.append((c,Q))
    return res
