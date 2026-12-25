# Packs every finished model that has not been packed yet into /content/done.tgz
import subprocess, glob, os
os.chdir('/content/job/out'); names = sorted(f[:-4] for f in glob.glob('*.npz') if not f.endswith(('_full.npz', '_part.npz')) and os.path.exists(f[:-4] + '_shape.ply') and os.path.getmtime(f[:-4] + '_shape.ply') >= os.path.getmtime(f))
subprocess.run(['tar', 'czf', '/content/done.tgz'] + [n + e for n in names for e in ('.npz', '_color.png', '_mask.png', '_normal.png')], check=True); print('packed', *names)
