# Second list: waits for the first one, links the repaints (<name>_s<seed>) to their pictures and shapes, then runs run_all.sh with jobs2.txt.
import subprocess, os, glob, signal
# A list that is still waiting is replaced by the new one.
for d in glob.glob('/proc/[0-9]*'):
    try: c = open(d + '/cmdline').read()
    except OSError: continue
    if c.startswith('bash\0-c\0') and 'until [ -f state_b3 ]' in c: os.kill(int(d[6:]), signal.SIGKILL); print('replaced the waiting list')
subprocess.run(['tar', 'xzf', '/content/more2.tgz', '-C', '/content/job'], check=True); os.chdir('/content/job'); jobs = open('jobs2.txt').read().split()
for j in jobs[1:]:
    n = j.split(':')[0]; b, _, s = n.rpartition('_s')
    if s.isdigit() and b:
        for a, c in ((f'{b}.png', f'in/{n}.png'), (f'{b}_full.npz', f'out/{n}_full.npz')):
            if not os.path.lexists(c): os.symlink(a, c)
subprocess.Popen(['bash', '-c', 'cd /content/job; ' + ('until [ -f state_b3 ]; do sleep 2; done; mkdir -p old; cp *.log old/; ' if os.path.exists('rest.sh') else '') + 'nohup bash run_all.sh ' + ' '.join(jobs) + ' > run_all.log 2>&1'], start_new_session=True); print('queued', len(jobs) - 1)
