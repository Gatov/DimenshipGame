"""Meshes picture C's solids into a .glb: one named object a part, with the room and the bot's camera."""
import json, math, pathlib, struct, sys
import fast_simplification, moderngl, numpy as np
from skimage.measure import marching_cubes
import engine as eng
from scene_c import scene

NAMES={1:'Ruta face and neck',2:'Ruta hair',3:'Ruta cap',4:'Ruta cap band',6:'Ruta dress',7:'Ruta apron',8:'Ruta apron tie',24:'Ruta collar',29:'Ruta hair tie'}
for ids,n in (((9,10),'sleeves'),((11,12),'arms'),((13,14,25,26),'gloves'),((15,16),'legs'),((19,20,21,22),'shoes'),((27,31,32,33,34),'apron bow')):
    for i in ids: NAMES[i]='Ruta '+n
def part(i):
    if i in NAMES: return NAMES[i]
    for a,b,n in ((100,130,'Cart frame'),(130,140,'Cart castors'),(140,150,'Cart bucket'),(150,160,'Cart rolls'),(160,185,'Cart bottles and cloths'),(185,186,'Cart hanging cloth'),
                  (203,204,'Stairwell door pane'),(204,205,'Stairwell door pane frame'),(200,208,'Stairwell door'),(210,230,'Mop'),(230,260,'Stairs'),(260,261,'Stair rail'),(270,274,'Fire extinguisher')):
        if a<=i<b: return n
    raise SystemExit(f'no name for part {i}')

ctx=None
def sample(body,P):
    """distance and painted id at each point, off the same shader the picture is drawn with"""
    global ctx; ctx=ctx or moderngl.create_standalone_context()
    n=len(P); w=2048; h=-(-n//w); buf=np.zeros((h*w,4),'f4'); buf[:n,:3]=P
    pr=ctx.program(vertex_shader='#version 330\nin vec2 p;void main(){gl_Position=vec4(p,0,1);}',fragment_shader=eng.HEAD+body+
        '\nuniform sampler2D pts;void main(){vec3 p=texelFetch(pts,ivec2(gl_FragCoord.xy),0).xyz;map(p);o=vec4(B,paint(p,I),0,1);}')
    tx=ctx.texture((w,h),4,buf.tobytes(),dtype='f4'); tx.use(0); pr['pts'].value=0
    fb=ctx.framebuffer([ctx.texture((w,h),4,dtype='f4')]); fb.use()
    ctx.vertex_array(pr,ctx.buffer(np.array([-1,-1,1,-1,-1,1,1,1],'f4')),'p').render(moderngl.TRIANGLE_STRIP)
    a=np.frombuffer(fb.read(components=4,dtype='f4'),'f4').reshape(-1,4)[:n]; tx.release(); return a[:,0],a[:,1].round().astype(int)

def main(out):
    c=scene(); body=c.solids; parts={}
    fx,fy=c.org
    boxes=[((fx-.7,fy-.75,-.01),(fx+1.35,fy+.95,1.75),.005),                                   # Ruta and the cart
           ((c.XR-1.6,c.door[1]-.95,-.01),(c.XR+.05,c.door[1]+.35,2.15),.006),                  # the leaf and the mop
           ((c.XR+.14,c.door[0]+.8,-.01),(c.XR+1.75,c.door[0]+4.7,3.6),.014),                   # the stairs
           ((c.XR-.25,c.door[0]-.8,.45),(c.XR+.02,c.door[0]-.4,1.15),.004)]                     # the extinguisher
    own=[lambda i:i<200,lambda i:200<=i<230,lambda i:230<=i<270,lambda i:i>=270]
    for (lo,hi,s),mine in zip(boxes,own):
        ax=[np.arange(l,u+s,s,dtype='f4') for l,u in zip(lo,hi)]; dim=[len(a) for a in ax]; g=np.empty(dim,'f4')
        for x0 in range(0,dim[0],40):
            m=np.stack(np.meshgrid(ax[0][x0:x0+40],ax[1],ax[2],indexing='ij'),-1); g[x0:x0+40]=sample(body,m.reshape(-1,3))[0].reshape(m.shape[:3])
        V,F,_,_=marching_cubes(g,0,spacing=(s,)*3); V=V+np.array(lo); _,ids=sample(body,V[F].mean(1))
        for i in np.unique(ids):
            if i<=0 or not mine(i): continue
            f=F[ids==i]; u,inv=np.unique(f,return_inverse=True); parts.setdefault(part(i),[]).append((V[u],inv.reshape(-1,3)))
    def box(n,lo,hi):
        p=np.array([[(lo,hi)[k>>a&1][a] for a in range(3)] for k in range(8)],float)
        q=[(0,2,3,1),(4,5,7,6),(0,1,5,4),(2,6,7,3),(0,4,6,2),(1,3,7,5)]; parts.setdefault(n,[]).append((p,np.array([t for a,b,c_,d in q for t in((a,b,c_),(a,c_,d))])))
    L,R,E,Z,(d0,d1)=c.XL,c.XR,c.Yend,c.Zc,c.door
    box('Room floor',(L,0,-.05),(R+4,E,0)); box('Room left wall',(L-.14,0,0),(L,E,Z)); box('Room far wall',(L,E,0),(R,E+.14,Z)); box('Room ceiling',(L,0,Z),(R,E,Z+.05))
    box('Room right wall',(R,0,0),(R+.14,d0,Z)); box('Room right wall',(R,d1,0),(R+.14,E,Z)); box('Room right wall',(R,d0,2.12),(R+.14,d1,Z))
    # glTF is y up: x stays, z becomes y, and y becomes -z
    turn=lambda P:np.stack([P[:,0],P[:,2],-P[:,1]],1)
    bin_=b''; J=dict(asset=dict(version='2.0',generator='corridor-scene/export_glb.py'),scene=0,scenes=[dict(nodes=[])],nodes=[],meshes=[],accessors=[],bufferViews=[],
        materials=[dict(name='projection',doubleSided=True,pbrMetallicRoughness=dict(baseColorFactor=[.61,.90,.95,1],metallicFactor=0,roughnessFactor=.9)),
                   dict(name='room',doubleSided=True,pbrMetallicRoughness=dict(baseColorFactor=[.10,.15,.18,1],metallicFactor=0,roughnessFactor=1))])
    def put(a,target):
        nonlocal bin_; J['bufferViews'].append(dict(buffer=0,byteOffset=len(bin_),byteLength=a.nbytes,target=target)); bin_+=a.tobytes(); bin_+=b'\0'*(-len(bin_)%4); return len(J['bufferViews'])-1
    for n,ms in sorted(parts.items()):
        k=0;Vs=[];Fs=[]
        for V,F in ms: Vs.append(V);Fs.append(F+k);k+=len(V)
        V,F=np.vstack(Vs).astype('f4'),np.vstack(Fs).astype('i4')
        if len(F)>2000: V,F=fast_simplification.simplify(V,F,target_reduction=.96 if n in('Stairwell door','Stairs','Cart frame') else .80)
        V=turn(V).astype('<f4'); F=F.astype('<u4')
        N=np.zeros_like(V); T=V[F]; fn=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0])
        room=n.startswith('Room')
        if not room:
            for a in range(3): np.add.at(N,F[:,a],fn)
            N/=np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-12); N[np.linalg.norm(N,axis=1)<.5]=(0,1,0)
        at=dict(POSITION=len(J['accessors'])); J['accessors'].append(dict(bufferView=put(V,34962),componentType=5126,count=len(V),type='VEC3',min=V.min(0).tolist(),max=V.max(0).tolist()))
        if not room: at['NORMAL']=len(J['accessors']); J['accessors'].append(dict(bufferView=put(N.astype('<f4'),34962),componentType=5126,count=len(V),type='VEC3'))
        ix=len(J['accessors']); J['accessors'].append(dict(bufferView=put(F.reshape(-1),34963),componentType=5125,count=F.size,type='SCALAR'))
        J['meshes'].append(dict(name=n,primitives=[dict(attributes=at,indices=ix,material=int(room))])); J['nodes'].append(dict(name=n,mesh=len(J['meshes'])-1))
    cam=c.cam; M=np.eye(4); M[:3,0],M[:3,1],M[:3,2]=[turn(q[None])[0] for q in(cam.rt,cam.up,-cam.fw)]; M[:3,3]=turn(cam.pos[None])[0]
    J['cameras']=[dict(name='The bot',type='perspective',perspective=dict(yfov=2*math.atan(360/cam.f),aspectRatio=1280/720,znear=.05,zfar=60))]
    J['nodes'].append(dict(name='The bot (camera)',camera=0,matrix=M.T.reshape(-1).tolist())); J['scenes'][0]['nodes']=list(range(len(J['nodes']))); J['buffers']=[dict(byteLength=len(bin_))]
    j=json.dumps(J,separators=(',',':')).encode(); j+=b' '*(-len(j)%4)
    open(out,'wb').write(struct.pack('<III',0x46546C67,2,28+len(j)+len(bin_))+struct.pack('<II',len(j),0x4E4F534A)+j+struct.pack('<II',len(bin_),0x004E4942)+bin_)
    print(pathlib.Path(out).name,round((28+len(j)+len(bin_))/1e6,1),'MB'); [print('  ',m['name'],J['accessors'][m['primitives'][0]['indices']]['count']//3) for m in J['meshes']]
if __name__=='__main__': main(sys.argv[1] if len(sys.argv)>1 else pathlib.Path(__file__).with_name('corridor.glb'))
