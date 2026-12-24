"""The cart, and the helper that puts solids and painted faces together."""
import math, numpy as np
from engine import *; import figure as sc; from figure import g, Pose
from scipy import ndimage as ndi
class Obj:
    """solids in one frame"""
    def __init__(s): s.m='';s.p='';
    def solid(s,i,expr): s.m+=f'u({expr},{i}.);\n'
    def box(s,i,c,h,r=.004,inner=None):
        c,h=v(*c),v(*h); e=f'bx(p,{g(c)},{g(h)},{r})'
        if inner is not None:
            ic,ih=v(*inner[0]),v(*inner[1]); e=f'max({e},-bx(p,{g(ic)},{g(ih)},.004))'
        s.m+=f'u({e},{i}.);\n'
        s.p+=f'if(i=={i}.){{vec3 q=p-{g(c)};vec3 a=abs(q)-{g(h)};'
        if inner is not None: s.p+=f'vec3 b=abs(p-{g(ic)})-{g(ih)};if(max(b.x,max(b.y,b.z))<.002){{if(-b.z<min(-b.x,-b.y)&&p.z<{ic[2]:.4f})return {i+3}.;return b.x>b.y?{i+4}.:{i+5}.;}}'
        s.p+=f'if(a.z>a.x&&a.z>a.y)return {i+2}.;return a.x>a.y?{i}.:{i+1}.;}}\n'
    def cyl(s,i,a,b,ra,rb,r=.003):
        s.solid(i,f'cc(p,{g(a)},{g(b)},{ra},{rb})-{r}'); s.p+=f'if(i=={i}.&&p.z>{b[2]:.4f}){{return {i+1}.;}}\n'
def cart(y0=.585,x=.0,items=True):
    o=Obj(); w=.225; y1=y0+.72; ym=(y0+y1)/2; hl=(y1-y0)/2
    hz=.965; hy=.405
    # the handle and its arms
    bar=[v(x-w,hy+.03,hz),v(x-w,hy,hz),v(x+w,hy,hz),v(x+w,hy+.03,hz)]
    o.solid(100,f'cap(p,{g(v(x-w,hy,hz))},{g(v(x+w,hy,hz))},.013)')
    for sd in(-1,1): o.solid(100,f'sm(cap(p,{g(v(x+sd*w,hy,hz))},{g(v(x+sd*w,y0+.03,.90))},.013),cap(p,{g(v(x+sd*w,y0+.03,.90))},{g(v(x+sd*w,y0+.03,.16))},.013),.01)')
    for sd in(-1,1): o.solid(101,f'cap(p,{g(v(x+sd*w,y1-.03,.86))},{g(v(x+sd*w,y1-.03,.16))},.013)')
    # the top tray, a middle shelf and the deck
    o.box(110,(x,ym,.835),(w+.012,hl,.055),.012,((x,ym,.87),(w-.010,hl-.022,.055)))
    o.box(120,(x,ym,.165),(w+.012,hl,.035),.010,((x,ym,.19),(w-.010,hl-.022,.035)))
    # castors
    for k,(sx,yy) in enumerate(((-1,y0+.07),(1,y0+.07),(-1,y1-.07),(1,y1-.07))):
        c=v(x+sx*(w-.02),yy,.052); o.solid(130+2*k,f'cc(p,{g(c-v(.014,0,0))},{g(c+v(.014,0,0))},.048,.048)-.003')
    # the bucket below, a wringer lip, water-less
    b=v(x,y0+.24,.20); o.solid(140,f'max(cc(p,{g(b)},{g(b+v(0,0,.30))},.125,.165)-.003,-cc(p,{g(b+v(0,0,.02))},{g(b+v(0,0,.34))},.115,.158))')
    o.p+=f'if(i==140.){{if(p.z>{b[2]+.297:.3f})return 141.;if(length(p.xy-{g(b)}.xy)<.118+.04*(p.z-{b[2]:.3f})/.30)return 142.;}}\n'
    # a box of rolls on the deck, ahead of the bucket
    for k,(dx,dy,z) in enumerate(((-.10,.53,.20),(.10,.53,.20),(0,.53,.315))):
        c=v(x+dx,y0+dy,z); o.cyl(150+2*k,c,c+v(0,0,.105),.058,.058)
    if items:
        T=.83
        # spray bottle
        a=v(x+.12,y0+.17,T); o.solid(160,f'sm(cc(p,{g(a)},{g(a+v(0,0,.145))},.040,.038)-.004,cc(p,{g(a+v(0,0,.14))},{g(a+v(0,0,.20))},.026,.013),.03)')
        o.solid(161,f'min(bx(p,{g(a+v(0,.012,.232))},vec3(.013,.046,.017),.006),min(cc(p,{g(a+v(0,0,.198))},{g(a+v(0,0,.222))},.017,.017),rc(p,{g(a+v(0,.034,.222))},{g(a+v(0,.030,.175))},.007,.006)))')
        # a tall bottle and a jug
        a=v(x-.09,y0+.33,T); o.solid(162,f'sm(cc(p,{g(a)},{g(a+v(0,0,.17))},.043,.043)-.004,cc(p,{g(a+v(0,0,.17))},{g(a+v(0,0,.215))},.030,.016),.04)'); o.solid(163,f'cc(p,{g(a+v(0,0,.215))},{g(a+v(0,0,.245))},.019,.019)-.002')
        a=v(x+.10,y0+.44,T); o.box(164,a+v(0,0,.085),(.055,.075,.085),.025); o.solid(170,f'cc(p,{g(a+v(0,-.03,.165))},{g(a+v(0,-.03,.20))},.022,.022)')
        # folded cloths
        a=v(x-.02,y0+.61,T); 
        for j in range(3): o.box(172+3*j,a+v(.004*j,0,.045+.034*j),(.12,.072,.016),.014)
        # the cloth hung over the side
        for sd in ((1,)):
            X=x+sd*(w+.012)
            o.m+=f'{{vec3 q=p;q.x-=.007*sin(q.y*62.)*smoothstep(.90,.66,q.z);u(min(bx(q,{g(v(X+.008,y0+.30,.775))},vec3(.006,.105,.120),.005),bx(p,{g(v(X-.010,y0+.30,.893))},vec3(.024,.105,.005),.004)),185.);}}\n'
    return o
