"""sheet.py out.png columns width name... : puts pictures from Tools/dev/shots side by side"""
import sys, pathlib
from PIL import Image
S = pathlib.Path(__file__).resolve().parent / 'shots'
out, columns, width, names = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]), sys.argv[4:]
height = width * 864 // 1920
s = Image.new('RGB', (columns * width, height * ((len(names) + columns - 1) // columns)))
for i, n in enumerate(names): s.paste(Image.open(S / f'{n}.png').convert('RGB').resize((width, height), 3), (i % columns * width, i // columns * height))
s.save(S / out)
