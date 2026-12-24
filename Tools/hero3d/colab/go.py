import subprocess, os, glob, signal
def cmd(p):
    try: return open(f'/proc/{p}/cmdline').read().replace('\0', ' ')
    except OSError: return ''
for d in glob.glob('/proc/[0-9]*'):
    p = int(d[6:]); c = cmd(p)
    if c.startswith(('bash run.sh 7', 'bash setup.sh', 'nohup bash run.sh')) or (c.startswith('uv pip install') and './cumesh' not in c):
        try: os.kill(p, signal.SIGKILL)
        except OSError: pass
os.chdir('/content'); subprocess.run(['tar', 'xzf', '/content/job.tgz', '-C', '/content'], check=True)
if os.path.exists('/content/job/state'): os.remove('/content/job/state')
# The other five start now; cumesh keeps its own build and is only installed again if that one failed.
subprocess.Popen('cd /content/job; nohup bash run.sh 7 > run.log 2>&1 &', shell=True, start_new_session=True); print('restarted')
