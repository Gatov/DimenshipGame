# The corridor's 3D scene

The scene behind `dimenship/assets/demo/corridor.svg`, the evidence recording on the demo's lead plate. Ruta, her cart, the
mop, the door and the room are solids in metres, seen by one camera where the bot hangs, so walls, door, cart and figure
share one perspective. The drawing is the outlines of what that camera sees, fitted with smooth curves.

`corridor.glb` is the same scene as a mesh, for Blender or any viewer that reads glTF: one named object a part, the
room's walls apart, and the bot's camera. Hide `Room ceiling` to look in from above. It is an export. The scripts are the source, so a
change made in the mesh does not reach the drawing.

| File | What it holds |
| --- | --- |
| `scene_c.py` | Where everything stands: the camera, the room, the door, Ruta's place and pose, and the mop. Start here. |
| `figure.py` | Ruta: proportions, pose, clothes and hair. |
| `cart.py` | The cart and what it carries. |
| `picture.py` | The room, door, mop and stairs, the folds and strands, and which lines are drawn at which weight. |
| `engine.py` | Solids to a depth map on the graphics card, outlines to curves. |
| `draw.py` | Writes the SVG. |
| `export_glb.py` | Writes `corridor.glb`. |

To run them, from this folder, with Python 3 and a graphics card that has OpenGL 3.3:

```bash
pip install numpy scipy moderngl scikit-image fast-simplification
python draw.py ../../../dimenship/assets/demo/corridor.svg
python export_glb.py
```

After `draw.py`, run the `SvgStrokes` tests, which refuse a drawing the laser cannot trace.
