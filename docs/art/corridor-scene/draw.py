"""Draws picture C and writes the game's drawing: python draw.py ../../../dimenship/assets/demo/corridor.svg"""
import sys
from scene_c import *

c=scene().run()
c.corridor(joints=(1.2,2.4,3.6,4.8,6,7.2,8.4,9.6,10.8,12)); c.folds(); c.hair(); c.collect()
G=c.G; ln=lambda q:np.hypot(*np.diff(np.asarray(q)[:,:2],axis=0).T).sum()
HEAD='''<svg xmlns="http://www.w3.org/2000/svg" width="1280" height="720" viewBox="0 0 1280 720" fill="none" stroke="#ffffff" stroke-width="4" stroke-linecap="round" stroke-linejoin="round">
  <!-- The recording: the corridor outside Varn's lab at night, looking west and a little to the right from the
       ceiling, where the bot hung as one more light. It is the mission scene's corridor (native_day_behind) in
       perspective: the lab is behind the bot, and the door ahead on the right is the stairwell's. Ruta Lind, the
       night cleaner, is pushing her cart through it, alone. Line art only: colour and glow are the shader's. No
       text: the time and what she saw are the owner's sentence beside it.
       Nothing here is filled, so nothing hides what is behind it: every line stops where something stands in
       front of it, and moving her, the cart, the mop or the door means cutting those lines again. -->
  <!-- The viewfinder: corner brackets, the recording lamp and the time bar, its digits dashes. -->
  <path d="M60 110 V60 H110 M1170 60 H1220 V110 M1220 610 V660 H1170 M110 660 H60 V610"/>
  <circle cx="104" cy="104" r="10" stroke-width="2"/>
  <path d="M130 104 H250" stroke-width="2" stroke-dasharray="22 8 22 14 22 8 22"/>'''
SEC={
'corridor':{3:"The corridor: the foot of its walls and its far corner.",2:"The rail and the skirting, broken by the stairwell door.",1.5:"The floor's tiles, thin, so that they lie under her."},
'door':{3:"The stairwell door: its frame, the leaf hinged on the far side and standing open into the corridor, and the\n       fire extinguisher on the wall this side of it.",2:"The leaf's pane, handle and hinges, and the stairs and their rail through the doorway."},
'mop':{3:"Her mop, holding the leaf open: the handle braced under the door's own, the head out on the floor against its\n       swing and clear of her way. It is the mission scene's mop (cleaner_mop.svg), so redraw the two together. In the\n       forged clip a man holds this door; here nobody does.",2:"Its strands."},
'cart':{3:"Her cart, going through first: the handle, the tray and the deck, the bucket, and the cloth hung over the side.",2:"What it carries: bottles, folded cloths and rolls, and the edges of its tray and deck."},
'ruta':{4:"Ruta, seen from behind and above as she walks: a cap over tied hair, a work dress, rubber gloves and flat shoes.\n       Her face is turned away, because it is still the owner's to decide.",2.5:"Her cap's band, collar and sleeves, and her apron with its bow at the back.",2:"The strands of her hair, the folds of the dress and the fingers of her gloves."}}
o=[HEAD]
for gr,it in G.items():
    ks={}
    for w,d,Q,k in it: ks.setdefault(w,[]).append(Q)
    assert set(ks)<=set(SEC[gr]),(gr,set(ks))
    for w in sorted(ks,reverse=True):
        qs=[np.asarray(q) for q in ks[w]]
        # the frame's outer line runs out of the picture over the door: end it at the side, not in a stub along the top
        if gr=='door': qs=[q[q[:,1]>=76] if q[:,0].min()>820 and q[:,1].min()<76 else q for q in qs]
        if gr!='corridor': qs.sort(key=lambda q:-ln(q))
        ds=[pathd(q,c.err if gr=='ruta' else .45) for q in qs]
        o.append(f'  <!-- {SEC[gr][w]} -->'); a='' if w==4 else f' stroke-width="{w:g}"'
        for i in range(0,len(ds),12): o.append(f'  <path d="{" ".join(ds[i:i+12])}"{a}/>')
o.append('</svg>\n'); s='\n'.join(o)
open(sys.argv[1],'w',encoding='utf8',newline='\n').write(s)
