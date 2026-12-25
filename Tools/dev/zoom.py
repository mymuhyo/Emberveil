"""Puts large crops of the Maw pictures on one sheet: uv run --no-project --with pillow python Tools/dev/zoom.py"""
import os
from PIL import Image
D = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'shots/')
o = lambda n: Image.open(D + f'maw_{n}.png').convert('RGB')
s = Image.new('RGB', (1600, 1580)); b = (330, 20, 1270, 680)
s.paste(o('day').crop(b).resize((1600, 1123)), (0, 0))
s.paste(o('night').crop(b).resize((651, 457)), (0, 1123))
s.paste(o('west').crop((500, 200, 1164, 657)).resize((664, 457)), (651, 1123)); s.paste(o('south').crop((60, 60, 345, 517)), (1315, 1123))
s.save(D + 'maw_zoom.png')
