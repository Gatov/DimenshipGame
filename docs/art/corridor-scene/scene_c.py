"""Picture C, the one the game ships: where the camera, the room, Ruta, her cart and the mop stand."""
from picture import *

def scene():
    p=Pose(); p.front=(.075,.20,.088); p.back=(-.07,-.27,.150); p.bpitch=-.5; p.headyaw=.12; p.hem=.50; p.skirt=True
    a=math.radians(37); cam=Cam((-1.0,0,2.4),(-1.0+4*math.sin(a),4*math.cos(a),.98),960,cx=640,cy=365)
    return Comp(cam,-2.2,2.6,Yend=14,Zc=2.55,door=(3.1,4.5),org=(1.26,3.24),head=70,swing=104,pose=p,ext=.6,mop=(1.32,.60,(-.17,-.545),1.0))
