"""Ruta: her proportions, her pose and her clothes, as signed-distance solids in metres (x right, y forward, z up)."""
import numpy as np, math
from engine import *
from scipy.interpolate import PchipInterpolator
def g(a): return 'vec3('+','.join(f'{x:.5f}' for x in a)+')'
def ik(a,b,l1,l2,pole):
    d=b-a; L=min(np.linalg.norm(d),(l1+l2)*.999); d=norm(d); b=a+d*L
    x=(l1*l1-l2*l2+L*L)/(2*L); h=math.sqrt(max(l1*l1-x*x,0)); p=pole-d*(pole@d); return a+d*x+norm(p)*h,b
def loft(name,rows):
    """smooth interpolation of a value over z, as GLSL"""
    z=np.array([r[0] for r in rows]); y=np.array([r[1] for r in rows]); s=PchipInterpolator(z,y).derivative()(z)
    n=len(z); A=lambda q:'float[%d](%s)'%(n,','.join(f'{x:.5f}' for x in q))
    return f'''float {name}(float z){{float Z[{n}]={A(z)};float Y[{n}]={A(y)};float M[{n}]={A(s)};
 if(z<=Z[0])return Y[0];for(int i=0;i<{n-1};i++)if(z<Z[i+1]){{float h=Z[i+1]-Z[i],t=(z-Z[i])/h,q=t*t,c=q*t;return (2.*c-3.*q+1.)*Y[i]+(c-2.*q+t)*h*M[i]+(3.*q-2.*c)*Y[i+1]+(c-q)*h*M[i+1];}}return Y[{n-1}];}}\n'''
# ids
SKIN,HAIR,CAPT,BAND,BUN,TUN,APR,WAIST,SLR,SLL,ARMR,ARML,GLR,GLL,LGR,LGL,ANR,ANL,SHR,SHL,SOR,SOL,EAR,COL,CUFR,CUFL,BOWI,EYE=range(1,29)
class Pose:
    hands=((.125,.405,.965),(-.125,.405,.965)); hem=.66; skirt=False; headyaw=0.; headpitch=.12
    front=(-.075,.24,.088); back=(.075,-.36,.165); fpitch=.12; bpitch=-.55; lean=.16; hipz=.865; sleeve=.62; hs=.94; pole=(.8,-.35,-.6)
def figure(P):
    s=''; m=''
    T=[ # z  a  front back
      (P.hem,.196,.165,.180),(.76,.194,.142,.165),(.87,.190,.122,.158),(.96,.164,.110,.126),(1.05,.110,.086,.086),(1.12,.121,.093,.090),(1.21,.146,.108,.106),(1.30,.152,.098,.102),(1.355,.128,.078,.085),(1.39,.082,.058,.066),(1.435,.056,.050,.056)]
    if P.skirt: T=[(P.hem,.225,.235,.265),(.62,.208,.18,.205)]+T[1:]
    s+=loft('ta',[(t[0],t[1]) for t in T])+loft('tf',[(t[0],t[2]) for t in T])+loft('tb',[(t[0],t[3]) for t in T])
    k=P.lean/.16
    s+=loft('ty',[(P.hem,-.03 if not P.skirt else -.03),(.75,-.012),(.87,0),(.96,.008*k),(1.05,.028*k),(1.21,.058*k),(1.36,.085*k),(1.44,.105*k)])
    yc=lambda z:np.interp(z,[.87,.96,1.05,1.21,1.36,1.44,1.6],[0,.008*k,.028*k,.058*k,.085*k,.105*k,.17*k])
    # arms
    L={}
    for sd,hand in ((1,P.hands[0]),(-1,P.hands[1])):
        sh=v(sd*.150,yc(1.335)-.005,1.330); hd=v(*hand); wr=hd+v(sd*.0,-.055,.045)
        el_,wr=ik(sh,wr,.275,.245,v(sd*P.pole[0],P.pole[1],P.pole[2])); L[sd]=(sh,el_,wr,hd)
        r=sd>0; SL,AR,GL,CF=(SLR,ARMR,GLR,CUFR) if r else (SLL,ARML,GLL,CUFL)
        ue=sh+(el_-sh)*P.sleeve
        m+=f'u(sm(cc(p,{g(sh)},{g(ue)},.047,.054)-.003,el(p,{g(sh+v(-sd*.010,0,-.012))},vec3(.054,.056,.054)),.05),{SL}.);\n'
        m+=f'u(sm(rc(p,{g(sh+(el_-sh)*.45)},{g(el_)},.040,.036),rc(p,{g(el_)},{g(wr)},.038,.025),.02),{AR}.);\n'
        cu=el_+(wr-el_)*.56; cu2=el_+(wr-el_)*.66
        m+=f'u(cc(p,{g(cu)},{g(wr)},.040,.029)-.003,{GL}.);u(cc(p,{g(cu)},{g(cu2)},.043,.041)-.004,{CF}.);\n'
        kn=hd+v(0,-.012,.014)
        m+=f'u(sm(rc(p,{g(wr)},{g(kn+v(0,-.012,.004))},.028,.028),bx(p,{g(kn)},vec3(.044,.030,.026),.020),.02),{GL}.);\n'
        for i in range(4):
            x=(i-1.5)*.0225; a=hd+v(x,-.022,.034); a2=hd+v(x,.016,.034); b=hd+v(x,.038,.008); c=hd+v(x,.024,-.022)
            m+=f'u(min(min(rc(p,{g(a)},{g(a2)},.011,.0135),rc(p,{g(a2)},{g(b)},.0135,.013)),rc(p,{g(b)},{g(c)},.013,.012)),{GL}.);\n'
        th=hd+v(-sd*.052,.004,-.012); m+=f'u(rc(p,{g(wr+v(-sd*.018,.02,-.005))},{g(th)},.018,.013),{GL}.);\n'
    # legs
    for sd,ank,pit in ((-1,P.front,P.fpitch),(1,P.back,P.bpitch)) if P.front[0]<0 else ((1,P.front,P.fpitch),(-1,P.back,P.bpitch)):
        r=sd>0; LG,AN,SH,SO=(LGR,ANR,SHR,SOR) if r else (LGL,ANL,SHL,SOL)
        hp=v(sd*.088,-.005,P.hipz); an=v(*ank); kn,an=ik(hp,an,.395,.385,v(sd*.08,1,0)); L[(sd,'leg')]=(hp,kn,an)
        cal=kn+(an-kn)*.32+v(0,-.012,0)
        if P.skirt:
            m+=f'u(sm(sm(rc(p,{g(hp)},{g(kn)},.080,.049),rc(p,{g(kn)},{g(cal)},.048,.053),.02),rc(p,{g(cal)},{g(an)},.053,.033),.02),{LG}.);\n'
        else:
            hm=kn+(an-kn)*.90
            m+=f'u(sm(rc(p,{g(hp)},{g(kn)},.081,.056),cc(p,{g(kn-(an-kn)*.10)},{g(hm)},.056,.047)-.004,.09),{LG}.);\n'
            m+=f'u(rc(p,{g(kn)},{g(an)},.034,.032),{AN}.);\n'
        # the shoe, in the foot's own frame: ankle at the origin, toe to +y
        m+=f'{{vec3 q=rx(p-{g(an)},{-pit:.4f});q.x-=0.;float d=sm(rc(q,vec3(0,-.030,-.050),vec3(0,.075,-.058),.034,.038),rc(q,vec3(0,.075,-.058),vec3(0,.135,-.066),.038,.026),.02);d=sm(d,rc(q,vec3(0,-.012,-.03),vec3(0,-.004,.012),.040,.037),.02);d=smx(d,-(q.z+.088),.006);u(d,{SH}.);}}\n'
    # tunic
    m+='{float z=clamp(p.z,%.3f,1.435);float yy=p.y-ty(z);float a=ta(z),b=yy>0.?tf(z):tb(z);vec2 q=vec2(p.x/a,yy/b);float r=length(q);float d=(r-1.)*min(a,b);'%P.hem
    if P.skirt: m+='float an=atan(p.x,yy);d-=.010*smoothstep(.80,%.3f,z)*cos(an*9.+.6);'%P.hem
    m+='d*=.8;d=max(d,max(%.3f-p.z,p.z-1.435));'%P.hem
    yb=yc(1.215)+.055
    m+=f'float bu=min(el(p,vec3(.066,{yb:.4f},1.212),vec3(.062,.066,.066)),el(p,vec3(-.066,{yb:.4f},1.212),vec3(.062,.066,.066)));d=sm(d,bu,.05);u(d,{TUN}.);}}\n'
    # the apron's bow and its tails, at the back of the waist
    by=yc(1.05)-.088-.012
    for sd in(-1,1):
        m+=f'u(sm(rc(p,{g(v(sd*.012,by-.006,1.052))},{g(v(sd*.058,by-.016,1.066))},.010,.024),rc(p,{g(v(sd*.058,by-.016,1.066))},{g(v(sd*.066,by-.012,1.040))},.024,.016),.01),{BOWI if sd>0 else BOWI+4}.);\n'
        m+=f'u(rc(p,{g(v(sd*.008,by-.006,1.04))},{g(v(sd*.040+.01,by-.060,.90))},.009,.015),{BOWI+5 if sd>0 else BOWI+6}.);\n'
    m+=f'u(el(p,{g(v(0,by-.014,1.052))},vec3(.016,.016,.019)),{BOWI+7}.);\n'
    # neck and head
    nb=v(0,yc(1.38)-.002,1.38); hc=v(0,yc(1.44)+.052,1.578)
    m+=f'{{float n=rc(p,{g(nb)},{g(hc+v(0,-.022,-.05))},.047,.041);vec3 q=rx(rz(p-{g(hc)},{P.headyaw:.4f}),{P.headpitch:.4f})/{P.hs};'
    m+='''float f=sm(el(q,vec3(0,-.004,.022),vec3(.071,.088,.092)),el(q,vec3(0,.036,-.040),vec3(.052,.052,.072)),.05);f=sm(f,rc(q,vec3(0,.086,.004),vec3(0,.101,-.020),.007,.011),.018);f=sm(f,el(q,vec3(0,.083,-.052),vec3(.022,.013,.016)),.012);
 u(sm(f*HS,n,.02),%d.);
 float h=el(q,vec3(0,-.018,.012),vec3(.086,.098,.102));h=smx(h,(q.y*.93-q.z*.36)-.022,.012);h=sm(h,rc(q,vec3(0,-.060,-.025),vec3(0,-.095,-.025),.045,.024),.04);u(h*HS,%d.);
 float tl=sm(rc(q,vec3(0,-.108,-.018),vec3(0,-.150,-.040),.020,.031),rc(q,vec3(0,-.150,-.040),vec3(-.004,-.176,-.125),.031,.037),.03);
 tl=sm(tl,rc(q,vec3(-.004,-.176,-.125),vec3(-.008,-.165,-.255),.037,.008),.04);u(tl*HS,%d.);u(rc(q,vec3(0,-.112,-.016),vec3(0,-.122,-.021),.029,.029)*HS,29.);
 float c=el(q,vec3(0,-.012,.050),vec3(.092,.106,.078));c=sm(c,el(q,vec3(0,-.045,.080),vec3(.082,.080,.056)),.04);float pl=q.z-.058-.24*q.y;c=smx(c,-pl,.004);u(c*HS,%d.);
 u(min(el(ry(rx(q-vec3(.077,-.004,-.012),.25),.0),vec3(0),vec3(.002,.002,.002)),el(rx(q-vec3(-.077,-.004,-.012),.25),vec3(0),vec3(.002,.002,.002)))*HS,%d.);}
'''.replace('HS',str(P.hs))%(SKIN,HAIR,BUN,CAPT,EAR)
    paint=f'''
 if(i=={BUN}.)return {HAIR}.;
 if(i=={TUN}.){{float yy=p.y-ty(p.z);float an=abs(atan(p.x,yy));float zw=1.052+.0*yy;
  if(p.z>1.398)return {COL}.; if(abs(p.z-zw)<.019)return {WAIST}.;
  if(p.z<zw&&an<APA&&p.z>{P.hem+.045:.3f})return {APR}.;}}
 if(i=={CAPT}.){{vec3 q=rx(rz(p-{g(hc)},{P.headyaw:.4f}),{P.headpitch:.4f})/{P.hs};if(q.z-.058-.24*q.y<.026)return {BAND}.;}}
'''.replace('APA','1.75' if not P.skirt else '1.85')
    for LR,SH,SO in ((1,SHR,SOR),(-1,SHL,SOL)):
        hp,kn,an=L[(LR,'leg')]; pit=P.fpitch if (P.front[0]>0)==(LR>0) else P.bpitch
        paint+=f' if(i=={SH}.){{vec3 q=rx(p-{g(an)},{-pit:.4f});if(q.z<-.068-.012*step(.02,q.y))return {SO}.;}}\n'
    tab={k:PchipInterpolator([t[0] for t in T],[t[n] for t in T]) for n,k in((1,'a'),(2,'f'),(3,'b'))}
    ty=PchipInterpolator([P.hem,.75,.87,.96,1.05,1.21,1.36,1.44],[-.03,-.012,0,.008*k,.028*k,.058*k,.085*k,.105*k])
    def surf(az,z,out=.004): # a point on the tunic: azimuth from the front, clockwise from above, in degrees
        az=np.radians(az); x,y=np.sin(az),np.cos(az); a=tab['a'](z); b=np.where(y>0,tab['f'](z),tab['b'](z)); r=1/np.hypot(x/a,y/b)+out; return np.stack([x*r,y*r+ty(z),z+0*x],-1)
    def head(q):
        q=np.atleast_2d(q)*P.hs; c,n=math.cos(P.headpitch),math.sin(P.headpitch); y,z=c*q[:,1]+n*q[:,2],-n*q[:,1]+c*q[:,2]; x=q[:,0]
        c,n=math.cos(P.headyaw),math.sin(P.headyaw); return np.stack([c*x+n*y,-n*x+c*y,z],1)+hc
    return s,m,paint,dict(L=L,hc=hc,yc=yc,surf=surf,head=head,hands=P.hands)
